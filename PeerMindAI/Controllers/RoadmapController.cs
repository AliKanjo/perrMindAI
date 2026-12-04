using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeerMindAI.Data;
using PeerMindAI.Models;
using PeerMindAI.Services;

namespace PeerMindAI.Controllers;

/// <summary>
/// AI roadmap (student dashboard, Project #2 design): the AI splits the course materials into
/// sections; each section ends with a quiz and 75% unlocks the next section, otherwise the
/// student repeats the same section until they pass.
/// </summary>
[Authorize(Roles = Roles.Student)]
public class RoadmapController : BaseController
{
    public const int SectionQuizQuestions = 5;

    private readonly RoadmapRepository _roadmaps;
    private readonly QuizRepository _quizzes;
    private readonly AssistantRepository _assistant;
    private readonly RoadmapGenerator _generator;
    private readonly QuizGenerator _quizGenerator;
    private readonly AiClient _ai;

    public RoadmapController(RoadmapRepository roadmaps, QuizRepository quizzes, AssistantRepository assistant,
        RoadmapGenerator generator, QuizGenerator quizGenerator, AiClient ai)
    {
        _roadmaps = roadmaps;
        _quizzes = quizzes;
        _assistant = assistant;
        _generator = generator;
        _quizGenerator = quizGenerator;
        _ai = ai;
    }

    /// <summary>The student's roadmaps and the form to create one.</summary>
    [HttpGet("/roadmap")]
    public async Task<IActionResult> Index()
    {
        return View(await BuildPageAsync(new RoadmapCreateForm()));
    }

    /// <summary>Asks the AI to split the course materials into sections and stores the roadmap.</summary>
    [HttpPost("/roadmap/generate")]
    public async Task<IActionResult> Generate([Bind(Prefix = "Form")] RoadmapCreateForm form)
    {
        if (ModelState.IsValid && !await _assistant.IsAiAllowedAsync(CurrentUserId))
        {
            ModelState.AddModelError("", "The AI features are turned off for your account.");
        }
        if (ModelState.IsValid)
        {
            try
            {
                await _generator.GenerateAsync(CurrentUserId, form.CourseId!.Value, replaceExisting: false);
                Toast("Your roadmap is ready. Start with section 1!");
                return Redirect($"/roadmap/{form.CourseId}");
            }
            catch (Exception ex) when (ex is DbRuleException or AiServiceException)
            {
                // friendly message only; the AI details are in the server log
                ModelState.AddModelError("", ex.Message);
            }
        }
        return View(nameof(Index), await BuildPageAsync(form));
    }

    /// <summary>The path of one course: passed, current and locked sections.</summary>
    [HttpGet("/roadmap/{courseId:int}")]
    public async Task<IActionResult> Show(int courseId)
    {
        var roadmap = await _roadmaps.GetAsync(CurrentUserId, courseId);
        if (roadmap == null)
        {
            return NotFound();
        }
        ViewBag.AiReady = _ai.IsConfigured && await _assistant.IsAiAllowedAsync(CurrentUserId);
        return View(roadmap);
    }

    /// <summary>Builds the roadmap again from the current materials (the old sections and their quizzes are removed).</summary>
    [HttpPost("/roadmap/{courseId:int}/rebuild")]
    public async Task<IActionResult> Rebuild(int courseId)
    {
        if (!await _assistant.IsAiAllowedAsync(CurrentUserId))
        {
            Toast("The AI features are turned off for your account.", isError: true);
            return Redirect($"/roadmap/{courseId}");
        }
        try
        {
            await _generator.GenerateAsync(CurrentUserId, courseId, replaceExisting: true);
            Toast("Your roadmap was rebuilt from your current materials.");
        }
        catch (Exception ex) when (ex is DbRuleException or AiServiceException)
        {
            Toast(ex.Message, isError: true);
        }
        return Redirect($"/roadmap/{courseId}");
    }

    /// <summary>One section: its lesson, the pages it comes from and its quiz attempts.</summary>
    [HttpGet("/roadmap/sections/{sectionId:int}")]
    public async Task<IActionResult> Section(int sectionId)
    {
        var section = await _roadmaps.GetSectionAsync(CurrentUserId, sectionId);
        if (section == null)
        {
            return NotFound();
        }
        section.AiConfigured = _ai.IsConfigured;
        section.AiAllowed = await _assistant.IsAiAllowedAsync(CurrentUserId);
        return View(section);
    }

    /// <summary>Generates a new quiz for the section (fresh questions every time) and starts it.</summary>
    [HttpPost("/roadmap/sections/{sectionId:int}/quiz")]
    public async Task<IActionResult> TakeQuiz(int sectionId)
    {
        var section = await _roadmaps.GetSectionAsync(CurrentUserId, sectionId);
        if (section == null)
        {
            return NotFound();
        }
        if (!await _assistant.IsAiAllowedAsync(CurrentUserId))
        {
            Toast("The AI features are turned off for your account.", isError: true);
            return Redirect($"/roadmap/sections/{sectionId}");
        }

        try
        {
            var quizId = await _quizGenerator.GenerateForSectionAsync(CurrentUserId, section, SectionQuizQuestions);
            var attemptId = await _quizzes.StartAttemptAsync(quizId, CurrentUserId);
            Toast($"Section {section.Number} quiz is ready. You need {section.PassMark}% to unlock the next section.");
            return Redirect($"/quizzes/attempts/{attemptId}");
        }
        catch (Exception ex) when (ex is DbRuleException or AiServiceException)
        {
            Toast(ex.Message, isError: true);
            return Redirect($"/roadmap/sections/{sectionId}");
        }
    }

    private async Task<RoadmapsPage> BuildPageAsync(RoadmapCreateForm form)
    {
        var roadmaps = await _roadmaps.ListForStudentAsync(CurrentUserId);
        var withRoadmap = roadmaps.Select(r => r.CourseId).ToHashSet();
        return new RoadmapsPage
        {
            Form = form,
            Roadmaps = roadmaps,
            AvailableCourses = (await _roadmaps.GetCoursesWithMaterialsAsync(CurrentUserId))
                .Where(c => !withRoadmap.Contains(c.CourseId)).ToList(),
            AiConfigured = _ai.IsConfigured,
            AiAllowed = await _assistant.IsAiAllowedAsync(CurrentUserId)
        };
    }
}
