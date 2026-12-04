using System.ComponentModel.DataAnnotations;

namespace PeerMindAI.Models;

/// <summary>Status of a roadmap section (roadmap_sections.status).</summary>
public static class SectionStatus
{
    public const string Locked = "Locked";
    public const string Current = "Current";
    public const string Passed = "Passed";
}

/// <summary>One roadmap in the student's list (sp_roadmap_list_for_student).</summary>
public class RoadmapSummary
{
    public int RoadmapId { get; set; }
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public int ProgressPercent { get; set; }
    public DateTime GeneratedAt { get; set; }
    public int SectionCount { get; set; }
    public int PassedCount { get; set; }
    public string? CurrentTitle { get; set; }

    public bool IsCompleted => SectionCount > 0 && PassedCount == SectionCount;
}

/// <summary>A section in the roadmap path.</summary>
public class RoadmapSection
{
    public int SectionId { get; set; }
    public int Number { get; set; }
    public string Title { get; set; } = "";
    public int? EstimatedMinutes { get; set; }
    public string Status { get; set; } = SectionStatus.Locked;
    public int? BestScore { get; set; }
    public string? TopicName { get; set; }
    public int Attempts { get; set; }
}

/// <summary>The roadmap page of one course (sp_roadmap_get).</summary>
public class RoadmapPage
{
    public RoadmapSummary Roadmap { get; set; } = new();
    public List<RoadmapSection> Sections { get; set; } = new();
}

/// <summary>One section with its lesson, page references and quizzes (sp_roadmap_get_section).</summary>
public class SectionPage
{
    public int SectionId { get; set; }
    public int RoadmapId { get; set; }
    public int Number { get; set; }
    public string Title { get; set; } = "";
    public int? EstimatedMinutes { get; set; }
    public string Status { get; set; } = SectionStatus.Locked;
    public int? BestScore { get; set; }
    public string? LessonContent { get; set; }
    public string? TopicName { get; set; }
    public int CourseId { get; set; }
    public string CourseName { get; set; } = "";
    public int SectionCount { get; set; }
    public int? NextSectionId { get; set; }
    public int PassMark { get; set; }
    public List<string> References { get; set; } = new();
    public List<QuizSummary> Quizzes { get; set; } = new();

    // filled by the controller
    public bool AiConfigured { get; set; }
    public bool AiAllowed { get; set; }

    public bool IsLocked => Status == SectionStatus.Locked;
}

/// <summary>The "Create a roadmap" form.</summary>
public class RoadmapCreateForm
{
    [Required(ErrorMessage = "Please choose a course.")]
    [Display(Name = "Course")]
    public int? CourseId { get; set; }
}

/// <summary>The roadmap start page: the student's roadmaps and the form to create one.</summary>
public class RoadmapsPage
{
    public RoadmapCreateForm Form { get; set; } = new();
    public List<RoadmapSummary> Roadmaps { get; set; } = new();
    /// <summary>Courses the student has processed materials for and no roadmap yet.</summary>
    public List<(int CourseId, string Name, int Materials)> AvailableCourses { get; set; } = new();
    public bool AiConfigured { get; set; }
    public bool AiAllowed { get; set; }
}

/// <summary>Roadmap information shown on a section quiz's result page.</summary>
public class SectionResultInfo
{
    public int SectionId { get; set; }
    public int Number { get; set; }
    public string Title { get; set; } = "";
    public int CourseId { get; set; }
    public int SectionCount { get; set; }
    public int? NextSectionId { get; set; }
    public string Status { get; set; } = "";
}
