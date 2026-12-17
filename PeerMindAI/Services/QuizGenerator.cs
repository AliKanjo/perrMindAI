using System.Text;
using System.Text.Json;
using PeerMindAI.Data;
using PeerMindAI.Helpers;
using PeerMindAI.Models;

namespace PeerMindAI.Services;

/// <summary>
/// Creates multiple-choice quizzes with the AI (FR-10, Scenario 3), in two kinds:
/// a practice quiz from one of the student's materials, and the quiz at the end of an AI roadmap section.
/// Both follow the same steps:
/// 1. take the text of the material or section (spread over its pages),
/// 2. ask the AI for questions as JSON, labelled with the course topics and the page they come from,
/// 3. check every question strictly (four different options, one correct answer, a real page),
/// 4. store the quiz with the stored procedures (removed again if storing fails half-way).
/// </summary>
public class QuizGenerator
{
    public const int MaxQuizzesPerHour = 10;
    private const int MaxSourceCharacters = 9000;
    private const string Feature = "QuizGenerator";
    private static readonly string[] Labels = { "A", "B", "C", "D" };

    private readonly QuizRepository _quizzes;
    private readonly RoadmapRepository _roadmaps;
    private readonly MaterialRepository _materials;
    private readonly AssistantRepository _assistant;
    private readonly AiClient _ai;
    private readonly ILogger<QuizGenerator> _logger;

    public QuizGenerator(QuizRepository quizzes, RoadmapRepository roadmaps, MaterialRepository materials,
        AssistantRepository assistant, AiClient ai, ILogger<QuizGenerator> logger)
    {
        _quizzes = quizzes;
        _roadmaps = roadmaps;
        _materials = materials;
        _assistant = assistant;
        _ai = ai;
        _logger = logger;
    }

    /// <summary>
    /// A question as checked from the AI's answer. <see cref="Reference"/> is where it comes from:
    /// the page number (practice quiz) or the excerpt number (section quiz), null if the AI gave none that exists.
    /// </summary>
    public record GeneratedQuestion(string Text, string[] Options, int Correct, string? Explanation, int? Reference, string? Topic);

    // ---------- practice quiz from one material ----------

    /// <summary>
    /// Generates and stores a practice quiz and returns its id. Throws DbRuleException (not allowed or unusable
    /// material) or AiServiceException (AI failed); nothing is stored then.
    /// </summary>
    public async Task<int> GenerateAsync(int studentId, int materialId, int questionCount)
    {
        await CheckHourlyLimitAsync(studentId);

        var material = (await _materials.ListForStudentAsync(studentId)).FirstOrDefault(m => m.MaterialId == materialId);
        if (material == null || material.ProcessingStatus != "Processed")
        {
            throw new DbRuleException("Please choose one of your processed materials.");
        }

        var chunks = await _materials.GetChunksOfMaterialAsync(studentId, materialId);
        if (chunks.Count == 0)
        {
            throw new DbRuleException("This material has no readable text to make a quiz from.");
        }

        var topics = await _quizzes.GetCourseTopicsAsync(material.CourseId);
        var pages = chunks.Where(c => c.PageNumber != null).Select(c => c.PageNumber!.Value).ToHashSet();

        var prompt = new StringBuilder();
        AppendTopics(prompt, topics);
        prompt.Append($"Excerpts from \"{material.FileName}\":\n\n");
        foreach (var chunk in SourceFinder.SpreadSelection(chunks, MaxSourceCharacters))
        {
            prompt.Append($"(page {chunk.PageNumber})\n{chunk.Content}\n\n");
        }
        prompt.Append($"Write {questionCount} questions.");

        var system = Instructions(questionCount, "\"page\": the page number of the excerpt the question is based on");
        var (aiTitle, questions) = await AskForQuestionsAsync(studentId, system, prompt.ToString(), questionCount, pages, "page");

        var title = TextHelper.Shorten(string.IsNullOrWhiteSpace(aiTitle) ? $"Quiz – {material.FileName}" : aiTitle, 150);
        var quizId = await _quizzes.CreateAsync(studentId, materialId, title);
        // the page is the question's reference; the material is the quiz's own
        await StoreQuestionsAsync(quizId, studentId, questions, topics, q => (q.Reference, null));
        return quizId;
    }

    // ---------- quiz at the end of a roadmap section ----------

    /// <summary>
    /// Generates and stores the quiz at the end of an AI roadmap section and returns its id.
    /// The questions come from the material pages the section's lesson was built from; every
    /// question keeps its own material and page. A locked section is refused (also by the database).
    /// </summary>
    public async Task<int> GenerateForSectionAsync(int studentId, SectionPage section, int questionCount)
    {
        if (section.IsLocked)
        {
            throw new DbRuleException("This section is locked. Pass the quiz of the previous section first.");
        }
        await CheckHourlyLimitAsync(studentId);

        var chunks = await _roadmaps.GetSectionChunksAsync(studentId, section.SectionId);
        if (chunks.Count == 0)
        {
            // no page references (or the material was removed): use the best matching pages of the course
            var courseChunks = await _materials.GetSearchableChunksAsync(studentId, section.CourseId);
            chunks = SourceFinder.FindRelevant($"{section.Title} {section.TopicName} {section.LessonContent}", courseChunks, 8);
        }
        if (chunks.Count == 0)
        {
            throw new DbRuleException("There is no material text for this section. Upload the course materials and rebuild the roadmap.");
        }

        var excerpts = SourceFinder.SpreadSelection(chunks, MaxSourceCharacters);
        var topics = await _quizzes.GetCourseTopicsAsync(section.CourseId);

        var prompt = new StringBuilder();
        AppendTopics(prompt, topics);
        prompt.Append($"Section {section.Number} of the student's study roadmap: \"{section.Title}\"\n");
        if (!string.IsNullOrWhiteSpace(section.LessonContent))
        {
            prompt.Append("Lesson of the section:\n").Append(section.LessonContent).Append("\n\n");
        }
        prompt.Append("Excerpts from the course materials:\n\n");
        for (var i = 0; i < excerpts.Count; i++)
        {
            prompt.Append($"(source {i + 1} – {excerpts[i].Label})\n{excerpts[i].Content}\n\n");
        }
        prompt.Append($"Write {questionCount} questions.");

        var system = Instructions(questionCount, "\"source\": the number of the excerpt the question is based on") +
            " The quiz checks whether the student understood this section well enough to move on to the next one.";
        var sources = Enumerable.Range(1, excerpts.Count).ToHashSet();
        var (_, questions) = await AskForQuestionsAsync(studentId, system, prompt.ToString(), questionCount, sources, "source");

        var quizId = await _roadmaps.CreateSectionQuizAsync(studentId, section.SectionId,
            TextHelper.Shorten($"Section {section.Number} quiz – {section.Title}", 150));
        // the reference is an excerpt number: each question keeps that excerpt's page and material
        await StoreQuestionsAsync(quizId, studentId, questions, topics, q =>
        {
            var excerpt = q.Reference is int n ? excerpts[n - 1] : null;
            return (excerpt?.PageNumber, excerpt?.MaterialId);
        });
        return quizId;
    }

    // ---------- shared steps ----------

    private async Task CheckHourlyLimitAsync(int studentId)
    {
        if (await _assistant.CountRecentQuestionsAsync(studentId, Feature) >= MaxQuizzesPerHour)
        {
            throw new DbRuleException($"You can generate up to {MaxQuizzesPerHour} quizzes per hour. Please try again later.");
        }
    }

    private static void AppendTopics(StringBuilder prompt, List<(int TopicId, string Name)> topics) =>
        prompt.Append("Course topics: ")
              .Append(topics.Count == 0 ? "(none)" : string.Join(", ", topics.Select(t => t.Name)))
              .Append("\n\n");

    /// <summary>The instructions for the AI; <paramref name="referenceField"/> describes the field that names the source.</summary>
    private static string Instructions(int questionCount, string referenceField) =>
        "You write multiple-choice practice quizzes for university students. Use ONLY the excerpts from the " +
        "student's course material. Return only a JSON object with this exact shape: " +
        "{\"title\": string, \"questions\": [{\"question\": string, \"options\": [four strings], " +
        "\"correct\": index of the correct option from 0 to 3, \"explanation\": one or two sentences explaining " +
        $"the correct answer, {referenceField}, " +
        "\"topic\": one of the listed course topics, or an empty string}]}. " +
        $"Write exactly {questionCount} questions. Every question has exactly one correct answer and four different options. " +
        "Vary the position of the correct answer.";

    /// <summary>Sends the request (logged as QuizGenerator) and checks the answer; at least 3 usable questions are needed.</summary>
    private async Task<(string? Title, List<GeneratedQuestion> Questions)> AskForQuestionsAsync(int studentId, string system,
        string prompt, int questionCount, HashSet<int> validReferences, string referenceProperty)
    {
        var answer = await _ai.AskAndLogAsync(_assistant, _logger, studentId, Feature, system, prompt,
            maxTokens: 300 + questionCount * 250, jsonOnly: true);

        var parsed = Parse(answer.Text, validReferences, referenceProperty);
        if (parsed == null || parsed.Value.Questions.Count < Math.Min(3, questionCount))
        {
            _logger.LogWarning("The AI returned an unusable quiz: {Text}", TextHelper.Shorten(answer.Text, 300));
            throw new AiServiceException("The AI could not create a usable quiz from this material. Please try again.",
                "Unusable quiz JSON");
        }
        return (parsed.Value.Title, parsed.Value.Questions.Take(questionCount).ToList());
    }

    /// <summary>
    /// Stores the questions and their options. <paramref name="source"/> gives the page and material of a question
    /// (material null = the quiz's own). If anything fails half-way, the quiz is removed again.
    /// </summary>
    private async Task StoreQuestionsAsync(int quizId, int studentId, List<GeneratedQuestion> questions,
        List<(int TopicId, string Name)> topics, Func<GeneratedQuestion, (int? Page, int? MaterialId)> source)
    {
        try
        {
            for (var i = 0; i < questions.Count; i++)
            {
                var question = questions[i];
                var topicId = topics.FirstOrDefault(t => string.Equals(t.Name, question.Topic, StringComparison.OrdinalIgnoreCase)).TopicId;
                var (page, materialId) = source(question);
                var questionId = await _quizzes.AddQuestionAsync(quizId, studentId, i + 1, question.Text, question.Explanation,
                    topicId == 0 ? null : topicId, page, materialId);
                for (var o = 0; o < 4; o++)
                {
                    await _quizzes.AddOptionAsync(questionId, Labels[o], question.Options[o], o == question.Correct);
                }
            }
        }
        catch
        {
            await _quizzes.DeleteAsync(studentId, quizId);
            throw;
        }
    }

    // ---------- reading the AI's answer ----------

    /// <summary>
    /// Reads and checks the AI's JSON. Invalid questions are skipped; null when nothing usable came back.
    /// <paramref name="referenceProperty"/> is the field that names the source; only values in
    /// <paramref name="validReferences"/> are kept.
    /// </summary>
    public static (string? Title, List<GeneratedQuestion> Questions)? Parse(string text, HashSet<int> validReferences,
        string referenceProperty = "page")
    {
        // the JSON object may be surrounded by other text or a code block
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(text[start..(end + 1)]);
            var root = document.RootElement;
            var title = root.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            if (!root.TryGetProperty("questions", out var list) || list.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var questions = new List<GeneratedQuestion>();
            foreach (var item in list.EnumerateArray())
            {
                var question = ReadQuestion(item, validReferences, referenceProperty);
                if (question != null)
                {
                    questions.Add(question);
                }
            }
            return (title, questions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static GeneratedQuestion? ReadQuestion(JsonElement item, HashSet<int> validReferences, string referenceProperty)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("question", out var q) || q.ValueKind != JsonValueKind.String
            || !item.TryGetProperty("options", out var o) || o.ValueKind != JsonValueKind.Array
            || !item.TryGetProperty("correct", out var c) || !c.TryGetInt32(out var correct))
        {
            return null;
        }

        var text = q.GetString()!.Trim();
        var options = o.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.Trim()).ToArray();

        // exactly four non-empty, different options and a valid correct index
        if (text.Length is < 5 or > 1000 || options.Length != 4 || options.Any(x => x.Length is 0 or > 500)
            || options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != 4 || correct is < 0 or > 3)
        {
            return null;
        }

        var explanation = item.TryGetProperty("explanation", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString()!.Trim() : null;
        int? reference = item.TryGetProperty(referenceProperty, out var r) && r.TryGetInt32(out var number)
                         && validReferences.Contains(number) ? number : null;
        var topic = item.TryGetProperty("topic", out var tp) && tp.ValueKind == JsonValueKind.String ? tp.GetString() : null;

        return new GeneratedQuestion(text, options, correct,
            explanation is { Length: > 0 } ? TextHelper.Shorten(explanation, 1000) : null, reference, topic);
    }
}
