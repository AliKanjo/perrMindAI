using System.Text;
using System.Text.Json;
using PeerMindAI.Data;
using PeerMindAI.Models;

namespace PeerMindAI.Services;

/// <summary>
/// Creates the AI roadmap of one course (student dashboard, Project #2 design):
/// 1. take the text of the student's materials for the course (spread over all of it),
/// 2. ask the AI to split it into ordered sections, each with a short lesson and the excerpts it uses,
/// 3. check every section strictly (title, lesson, real excerpt numbers),
/// 4. store the roadmap with the stored procedures: section 1 is Current, the others are Locked.
/// Each section ends with a quiz (QuizGenerator.GenerateForSectionAsync); 75% unlocks the next one.
/// </summary>
public class RoadmapGenerator
{
    public const int MaxRoadmapsPerHour = 5;
    public const int MaxSections = 8;
    private const int MaxSourceCharacters = 14000;
    private const int MaxExcerptCharacters = 1200;

    private readonly RoadmapRepository _roadmaps;
    private readonly MaterialRepository _materials;
    private readonly QuizRepository _quizzes;
    private readonly AssistantRepository _assistant;
    private readonly AiClient _ai;
    private readonly ILogger<RoadmapGenerator> _logger;

    public RoadmapGenerator(RoadmapRepository roadmaps, MaterialRepository materials, QuizRepository quizzes,
        AssistantRepository assistant, AiClient ai, ILogger<RoadmapGenerator> logger)
    {
        _roadmaps = roadmaps;
        _materials = materials;
        _quizzes = quizzes;
        _assistant = assistant;
        _ai = ai;
        _logger = logger;
    }

    /// <summary>A section as checked from the AI's answer. Sources are excerpt numbers (1-based).</summary>
    public record GeneratedSection(string Title, string Lesson, int Minutes, string? Topic, List<int> Sources);

    /// <summary>
    /// Generates and stores the roadmap of a course and returns its id. With <paramref name="replaceExisting"/>
    /// an existing roadmap is replaced (only after the AI answered successfully). Throws DbRuleException
    /// (not allowed, no materials) or AiServiceException (AI failed); nothing is changed then.
    /// </summary>
    public async Task<int> GenerateAsync(int studentId, int courseId, bool replaceExisting)
    {
        if (await _assistant.CountRecentQuestionsAsync(studentId, "RoadmapGenerator") >= MaxRoadmapsPerHour)
        {
            throw new DbRuleException($"You can generate up to {MaxRoadmapsPerHour} roadmaps per hour. Please try again later.");
        }

        var existing = await _roadmaps.GetAsync(studentId, courseId);
        if (existing != null && !replaceExisting)
        {
            throw new DbRuleException("You already have a roadmap for this course.");
        }

        var chunks = await _materials.GetSearchableChunksAsync(studentId, courseId);
        if (chunks.Count == 0)
        {
            throw new DbRuleException("Upload at least one material for this course first.");
        }

        var excerpts = SelectExcerpts(chunks);
        var topics = await _quizzes.GetCourseTopicsAsync(courseId);
        var sections = await AskAiAsync(studentId, excerpts, topics.Select(t => t.Name).ToList());

        // the AI answered: now the old roadmap (and its section quizzes) can be replaced
        if (existing != null)
        {
            await _roadmaps.DeleteAsync(studentId, existing.Roadmap.RoadmapId);
        }

        var roadmapId = await _roadmaps.CreateAsync(studentId, courseId);
        try
        {
            for (var i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                var topicId = topics.FirstOrDefault(t => string.Equals(t.Name, section.Topic, StringComparison.OrdinalIgnoreCase)).TopicId;
                var sectionId = await _roadmaps.AddSectionAsync(roadmapId, studentId, i + 1, section.Title, section.Lesson,
                    section.Minutes, topicId == 0 ? null : topicId);

                foreach (var source in section.Sources.Select(n => excerpts[n - 1])
                             .Select(c => (c.MaterialId, Page: c.PageNumber ?? 0)).Distinct())
                {
                    await _roadmaps.AddReferenceAsync(sectionId, studentId, source.MaterialId, source.Page);
                }
            }
        }
        catch
        {
            await _roadmaps.DeleteAsync(studentId, roadmapId);
            throw;
        }
        return roadmapId;
    }

    private async Task<List<GeneratedSection>> AskAiAsync(int studentId, List<SourceChunk> excerpts, List<string> topics)
    {
        var system =
            "You design study roadmaps for university students. Split the excerpts from the student's course " +
            $"materials into between 3 and {MaxSections} sections in a sensible learning order (basics first). " +
            "Use ONLY the excerpts. Return only a JSON object with this exact shape: " +
            "{\"sections\": [{\"title\": a short section title, " +
            "\"lesson\": a clear lesson of 120 to 250 words in plain language that teaches the main ideas of the section " +
            "(plain text, no Markdown; separate paragraphs with a blank line; key points may be lines starting with \"- \"), " +
            "\"minutes\": the estimated study time in minutes, " +
            "\"topic\": one of the listed course topics, or an empty string, " +
            "\"sources\": [the numbers of the excerpts the section is based on]}]}. " +
            "Every section needs at least one source. If the material is short, fewer sections are fine.";

        var prompt = new StringBuilder();
        prompt.Append("Course topics: ").Append(topics.Count == 0 ? "(none)" : string.Join(", ", topics)).Append("\n\n");
        prompt.Append("Excerpts from the course materials:\n\n");
        for (var i = 0; i < excerpts.Count; i++)
        {
            prompt.Append($"[{i + 1}] ({excerpts[i].Label})\n{excerpts[i].Content}\n\n");
        }
        prompt.Append("Create the roadmap.");

        AiClient.Answer answer;
        try
        {
            answer = await _ai.AskAsync(system, prompt.ToString(), maxTokens: 400 + MaxSections * 450, jsonOnly: true);
            await _assistant.LogUsageAsync(studentId, _ai.Model, answer.InputTokens, answer.OutputTokens, answer.LatencyMs,
                succeeded: true, error: null, feature: "RoadmapGenerator");
        }
        catch (AiServiceException ex)
        {
            _logger.LogWarning("Roadmap generation failed: {Details}", ex.TechnicalDetails);
            await _assistant.LogUsageAsync(studentId, _ai.Model, 0, 0, 0, succeeded: false, error: ex.TechnicalDetails,
                feature: "RoadmapGenerator");
            throw;
        }

        var sections = Parse(answer.Text, excerpts.Count);
        if (sections == null || sections.Count == 0)
        {
            _logger.LogWarning("The AI returned an unusable roadmap: {Text}", answer.Text.Length > 300 ? answer.Text[..300] : answer.Text);
            throw new AiServiceException("The AI could not create a usable roadmap from your materials. Please try again.",
                "Unusable roadmap JSON");
        }
        return sections;
    }

    /// <summary>Takes excerpts spread evenly over all materials until the size limit is reached.</summary>
    private static List<SourceChunk> SelectExcerpts(List<SourceChunk> chunks)
    {
        var total = chunks.Sum(c => Math.Min(c.Content.Length, MaxExcerptCharacters));
        var step = total <= MaxSourceCharacters ? 1 : (int)Math.Ceiling((double)total / MaxSourceCharacters);

        var selected = new List<SourceChunk>();
        var size = 0;
        for (var i = 0; i < chunks.Count && size < MaxSourceCharacters; i += step)
        {
            var chunk = chunks[i];
            var content = chunk.Content.Length <= MaxExcerptCharacters ? chunk.Content : chunk.Content[..MaxExcerptCharacters];
            selected.Add(new SourceChunk
            {
                ChunkId = chunk.ChunkId,
                MaterialId = chunk.MaterialId,
                FileName = chunk.FileName,
                PageNumber = chunk.PageNumber,
                Content = content
            });
            size += content.Length;
        }
        return selected;
    }

    /// <summary>Reads and checks the AI's JSON. Invalid sections are skipped; null when nothing usable came back.</summary>
    public static List<GeneratedSection>? Parse(string text, int excerptCount)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(text[start..(end + 1)]);
            if (!document.RootElement.TryGetProperty("sections", out var list) || list.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var sections = new List<GeneratedSection>();
            foreach (var item in list.EnumerateArray())
            {
                var section = ReadSection(item, excerptCount);
                if (section != null && sections.Count < MaxSections)
                {
                    sections.Add(section);
                }
            }
            return sections;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static GeneratedSection? ReadSection(JsonElement item, int excerptCount)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("title", out var t) || t.ValueKind != JsonValueKind.String
            || !item.TryGetProperty("lesson", out var l) || l.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var title = t.GetString()!.Trim();
        var lesson = l.GetString()!.Replace("**", "").Trim();
        if (title.Length < 3 || lesson.Length < 40)
        {
            return null;
        }

        // only real excerpt numbers, each once
        var sources = new List<int>();
        if (item.TryGetProperty("sources", out var s) && s.ValueKind == JsonValueKind.Array)
        {
            sources = s.EnumerateArray()
                .Where(x => x.TryGetInt32(out var n) && n >= 1 && n <= excerptCount)
                .Select(x => x.GetInt32()).Distinct().ToList();
        }

        // the estimated time: the AI's value within 5–180 minutes, otherwise from the length of the lesson
        var minutes = item.TryGetProperty("minutes", out var m) && m.TryGetInt32(out var value) ? value
                    : lesson.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length / 20 + 10;
        var topic = item.TryGetProperty("topic", out var tp) && tp.ValueKind == JsonValueKind.String ? tp.GetString() : null;

        return new GeneratedSection(Shorten(title, 150), Shorten(lesson, 6000), Math.Clamp(minutes, 5, 180), topic, sources);
    }

    private static string Shorten(string text, int length) => text.Length <= length ? text : text[..(length - 1)].TrimEnd() + "…";
}
