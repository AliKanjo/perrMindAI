using PeerMindAI.Models;

namespace PeerMindAI.Data;

/// <summary>
/// AI roadmaps: a course's materials split into sections, each ending with a quiz that must
/// be passed (75%) to unlock the next section. The unlocking itself happens in sp_quiz_submit.
/// </summary>
public class RoadmapRepository
{
    private readonly Database _db;

    public RoadmapRepository(Database db) => _db = db;

    public Task<List<RoadmapSummary>> ListForStudentAsync(int studentId) =>
        _db.QueryProcedureAsync("sp_roadmap_list_for_student", r => new RoadmapSummary
        {
            RoadmapId = r.Int("roadmap_id"),
            CourseId = r.Int("course_id"),
            CourseCode = r.Text("course_code"),
            CourseName = r.Text("course_name"),
            ProgressPercent = r.Int("progress_percent"),
            GeneratedAt = r.Date("generated_at"),
            SectionCount = r.Int("section_count"),
            PassedCount = r.Int("passed_count"),
            CurrentTitle = r.TextOrNull("current_title")
        }, Database.In("p_student_id", studentId));

    /// <summary>Courses with processed materials of the student (switched on as AI sources) and their number.</summary>
    public Task<List<(int CourseId, string Name, int Materials)>> GetCoursesWithMaterialsAsync(int studentId) =>
        _db.QuerySqlAsync(
            @"SELECT c.course_id, c.name, COUNT(*) AS materials
              FROM course_materials m JOIN courses c ON c.course_id = m.course_id
              WHERE m.uploaded_by = @student_id AND m.processing_status = 'Processed' AND m.use_as_ai_source = 1
                AND c.is_active = 1
              GROUP BY c.course_id, c.name
              ORDER BY c.name",
            r => (r.Int("course_id"), r.Text("name"), r.Int("materials")),
            Database.In("@student_id", studentId));

    /// <summary>The roadmap of one course with its sections, or null if the student has none.</summary>
    public Task<RoadmapPage?> GetAsync(int studentId, int courseId) =>
        _db.ReadProcedureAsync<RoadmapPage?>("sp_roadmap_get", async reader =>
        {
            if (!await reader.ReadAsync())
            {
                return null;
            }
            var page = new RoadmapPage
            {
                Roadmap = new RoadmapSummary
                {
                    RoadmapId = reader.Int("roadmap_id"),
                    CourseId = reader.Int("course_id"),
                    CourseCode = reader.Text("course_code"),
                    CourseName = reader.Text("course_name"),
                    ProgressPercent = reader.Int("progress_percent"),
                    GeneratedAt = reader.Date("generated_at")
                }
            };

            await reader.NextResultAsync();
            while (await reader.ReadAsync())
            {
                page.Sections.Add(new RoadmapSection
                {
                    SectionId = reader.Int("section_id"),
                    Number = reader.Int("section_number"),
                    Title = reader.Text("title"),
                    EstimatedMinutes = reader.IntOrNull("estimated_minutes"),
                    Status = reader.Text("status"),
                    BestScore = reader.IntOrNull("best_score"),
                    TopicName = reader.TextOrNull("topic_name"),
                    Attempts = reader.Int("attempts")
                });
            }
            page.Roadmap.SectionCount = page.Sections.Count;
            page.Roadmap.PassedCount = page.Sections.Count(s => s.Status == SectionStatus.Passed);
            page.Roadmap.CurrentTitle = page.Sections.FirstOrDefault(s => s.Status == SectionStatus.Current)?.Title;
            return page;
        }, Database.In("p_student_id", studentId), Database.In("p_course_id", courseId));

    /// <summary>One section of the student's roadmap (null if not found). A locked section comes without its lesson.</summary>
    public Task<SectionPage?> GetSectionAsync(int studentId, int sectionId) =>
        _db.ReadProcedureAsync<SectionPage?>("sp_roadmap_get_section", async reader =>
        {
            if (!await reader.ReadAsync())
            {
                return null;
            }
            var section = new SectionPage
            {
                SectionId = reader.Int("section_id"),
                RoadmapId = reader.Int("roadmap_id"),
                Number = reader.Int("section_number"),
                Title = reader.Text("title"),
                EstimatedMinutes = reader.IntOrNull("estimated_minutes"),
                Status = reader.Text("status"),
                BestScore = reader.IntOrNull("best_score"),
                LessonContent = reader.TextOrNull("lesson_content"),
                TopicName = reader.TextOrNull("topic_name"),
                CourseId = reader.Int("course_id"),
                CourseName = reader.Text("course_name"),
                SectionCount = reader.Int("section_count"),
                NextSectionId = reader.IntOrNull("next_section_id"),
                PassMark = reader.Int("pass_mark_percent")
            };

            await reader.NextResultAsync();
            while (await reader.ReadAsync())
            {
                var page = reader.Int("page_number");
                section.References.Add(page > 0 ? $"{reader.Text("file_name")}, p.{page}" : reader.Text("file_name"));
            }

            await reader.NextResultAsync();
            while (await reader.ReadAsync())
            {
                section.Quizzes.Add(new QuizSummary
                {
                    QuizId = reader.Int("quiz_id"),
                    Title = reader.Text("title"),
                    CreatedAt = reader.Date("created_at"),
                    QuestionCount = reader.Int("question_count"),
                    Attempts = reader.Int("attempts"),
                    BestScore = reader.IntOrNull("best_score"),
                    LastAttemptId = reader.IntOrNull("last_attempt_id"),
                    PassMark = section.PassMark,
                    IsRoadmapQuiz = true
                });
            }
            return section;
        }, Database.In("p_student_id", studentId), Database.In("p_section_id", sectionId));

    /// <summary>The text pieces a section's lesson was built from (its referenced material pages).</summary>
    public Task<List<SourceChunk>> GetSectionChunksAsync(int studentId, int sectionId) =>
        _db.QuerySqlAsync(
            @"SELECT DISTINCT ch.chunk_id, ch.material_id, m.file_name, ch.page_number, ch.content, ch.chunk_index
              FROM section_references sr
              JOIN roadmap_sections s ON s.section_id = sr.section_id
              JOIN roadmaps r         ON r.roadmap_id = s.roadmap_id
              JOIN enrollments e      ON e.enrollment_id = r.enrollment_id
              JOIN course_materials m ON m.material_id = sr.material_id AND m.uploaded_by = e.student_id
              JOIN document_chunks ch ON ch.material_id = sr.material_id
                                     AND (sr.page_number = 0 OR ch.page_number = sr.page_number)
              WHERE sr.section_id = @section_id AND e.student_id = @student_id
              ORDER BY ch.material_id, ch.chunk_index",
            r => new SourceChunk
            {
                ChunkId = r.Int("chunk_id"),
                MaterialId = r.Int("material_id"),
                FileName = r.Text("file_name"),
                PageNumber = r.IntOrNull("page_number"),
                Content = r.Text("content")
            },
            Database.In("@section_id", sectionId),
            Database.In("@student_id", studentId));

    // ---------- storing a generated roadmap ----------

    public async Task<int> CreateAsync(int studentId, int courseId)
    {
        var newId = Database.Out("p_new_roadmap_id");
        await _db.ExecuteProcedureAsync("sp_roadmap_create",
            Database.In("p_student_id", studentId), Database.In("p_course_id", courseId), newId);
        return Database.OutInt(newId);
    }

    public async Task<int> AddSectionAsync(int roadmapId, int studentId, int number, string title, string lesson,
        int? minutes, int? topicId)
    {
        var newId = Database.Out("p_new_section_id");
        await _db.ExecuteProcedureAsync("sp_roadmap_add_section",
            Database.In("p_roadmap_id", roadmapId),
            Database.In("p_student_id", studentId),
            Database.In("p_section_number", number),
            Database.In("p_title", title),
            Database.In("p_lesson_content", lesson),
            Database.In("p_estimated_minutes", minutes),
            Database.In("p_topic_id", topicId),
            newId);
        return Database.OutInt(newId);
    }

    public Task AddReferenceAsync(int sectionId, int studentId, int materialId, int? page) =>
        _db.ExecuteProcedureAsync("sp_roadmap_add_reference",
            Database.In("p_section_id", sectionId),
            Database.In("p_student_id", studentId),
            Database.In("p_material_id", materialId),
            Database.In("p_page_number", page));

    public Task DeleteAsync(int studentId, int roadmapId) =>
        _db.ExecuteProcedureAsync("sp_roadmap_delete",
            Database.In("p_student_id", studentId), Database.In("p_roadmap_id", roadmapId));

    /// <summary>Creates the (empty) quiz at the end of a section; refused for a locked section.</summary>
    public async Task<int> CreateSectionQuizAsync(int studentId, int sectionId, string title)
    {
        var newId = Database.Out("p_new_quiz_id");
        await _db.ExecuteProcedureAsync("sp_section_quiz_create",
            Database.In("p_student_id", studentId),
            Database.In("p_section_id", sectionId),
            Database.In("p_title", title),
            newId);
        return Database.OutInt(newId);
    }

    /// <summary>Roadmap information of a section quiz attempt, for its result page (null for normal quizzes).</summary>
    public async Task<SectionResultInfo?> GetAttemptSectionAsync(int attemptId, int studentId)
    {
        var rows = await _db.QuerySqlAsync(
            @"SELECT s.section_id, s.section_number, s.title, s.status, e.course_id,
                     (SELECT COUNT(*) FROM roadmap_sections x WHERE x.roadmap_id = s.roadmap_id) AS section_count,
                     (SELECT x.section_id FROM roadmap_sections x
                       WHERE x.roadmap_id = s.roadmap_id AND x.section_number = s.section_number + 1) AS next_section_id
              FROM quiz_attempts a
              JOIN quizzes q          ON q.quiz_id = a.quiz_id
              JOIN roadmap_sections s ON s.section_id = q.section_id
              JOIN roadmaps r         ON r.roadmap_id = s.roadmap_id
              JOIN enrollments e      ON e.enrollment_id = r.enrollment_id
              WHERE a.attempt_id = @attempt_id AND a.student_id = @student_id",
            r => new SectionResultInfo
            {
                SectionId = r.Int("section_id"),
                Number = r.Int("section_number"),
                Title = r.Text("title"),
                Status = r.Text("status"),
                CourseId = r.Int("course_id"),
                SectionCount = r.Int("section_count"),
                NextSectionId = r.IntOrNull("next_section_id")
            },
            Database.In("@attempt_id", attemptId), Database.In("@student_id", studentId));
        return rows.FirstOrDefault();
    }
}
