# Contribution summary

PeerMind AI – SOFT3111 Project #3, Project #4 and the final version

Each member continues the area they built in Project #3. [docs/CODE_GUIDE.md](docs/CODE_GUIDE.md) explains every part class by class.

## Group members

### Ali Kanjo – 23COMP1065

- **Database design:** the relational schema in `database/01_schema.sql` (40 tables with keys, check constraints and indexes), including the unique generated column on `bookings` that prevents two active bookings on the same time slot.
- **Stored procedures and seed data:** the views, triggers and stored procedures in `database/02_procedures.sql` that hold the business rules (booking, cancellation window, reviews, tutor rating), and the demo data in `database/03_seed_data.sql`.
- **Workflow 1 – find and book a tutor:** tutor search with asynchronous filtering (Fetch + JSON), the tutor profile with free time slots, the booking request, "My bookings", booking details with notes, cancellation and review. Main files: `Controllers/TutorsController.cs`, `Controllers/BookingsController.cs`, `Data/TutorRepository.cs`, `Data/BookingRepository.cs`, `Views/Tutors/`, `Views/Bookings/`, `wwwroot/js/tutor-search.js`, `wwwroot/js/booking-form.js`.
- **Workflow 1 – tutor side of booking:** the tutor dashboard, the booking requests page where the tutor accepts or declines a request and marks a finished session as completed (both with Fetch + JSON, updating the card without a reload), and the reviews page where the tutor replies to reviews. Main files: `Controllers/TutorController.cs` (`Index`, `Requests`, `Reviews`, `Reply`), `Controllers/BookingsController.cs` (`Respond`, `Complete`), `Views/Tutor/Index.cshtml`, `Views/Tutor/Requests.cshtml`, `Views/Tutor/Reviews.cshtml`, `wwwroot/js/tutor-requests.js`.
- **Project set-up and scope:** created the GitHub repository and decided which workflows to implement for Project #3 (the AI features of the proposal were left out; reports and moderation were added).
- **Local environment and testing:** set up the database in XAMPP, imported the scripts, and ran and tested the application locally.
- **Coordination:** organised the group's documentation and the contribution summary.

**Project #4**

- **AI study assistant – materials (FR-08):** uploading PDFs under *My materials* with type, size and header checks, private storage, reading the text page by page and storing it with page numbers, switching a material on or off as an AI source (Fetch + JSON) and deleting it. Main files: `Controllers/MaterialsController.cs`, `Services/MaterialStorage.cs`, `Services/PdfTextExtractor.cs`, `Data/MaterialRepository.cs`, `Views/Materials/Index.cshtml`.
- **AI study assistant – questions and answers (FR-09):** the chat page, finding the best matching pages, sending only those pages to the AI, page references in the answer, the honest "not in your materials" answer, the limit of 30 questions per hour and usage logging. Main files: `Controllers/AssistantController.cs`, `Services/StudyAssistant.cs`, `Services/SourceFinder.cs`, `Data/AssistantRepository.cs`, `Views/Assistant/Index.cshtml`, `wwwroot/js/assistant.js`.
- **AI client and settings:** one client for Anthropic and Groq (request formats, reasoning models, time-outs, friendly errors) and reading the API key and database connection from a `.env` file. Main files: `Services/AiClient.cs`, `Helpers/DotEnvFile.cs`, `.env.example`.
- **AI roadmap (student dashboard):** the AI splits a course's materials into sections with a lesson each; section quizzes unlock the next section at 75%, otherwise the student repeats the section. Main files: `Controllers/RoadmapController.cs`, `Services/RoadmapGenerator.cs`, `Data/RoadmapRepository.cs`, `Models/RoadmapModels.cs`, `Views/Roadmap/`, `QuizGenerator.GenerateForSectionAsync`.
- **Database for Project #4:** the new stored procedures for materials, chats, quizzes, passwords, tutor courses and roadmaps (`sp_material_*`, `sp_ai_*`, `sp_quiz_*`, `sp_password_reset_*`, `sp_tutor_remove_course`, `sp_roadmap_*`, `sp_section_quiz_create`), the 75% unlocking in `sp_quiz_submit`, and the new demo data.

**Final version**

- **Database fixes:** `SET NAMES utf8mb4` at the top of every SQL file, so Turkish names import correctly from any terminal, and readable text for report decisions in the admin's activity log (`sp_report_decide`).
- **Code review of the AI roadmap and the assistant:** one method that picks excerpts spread over the materials (`SourceFinder.SpreadSelection`), one reader for material pages (`MaterialRepository.ReadChunk`), and the roadmap generator rewritten to use the shared helpers.
- **Clean installation test and README:** installed the project from a fresh clone by following only the README, and wrote the "Known limitations" and "Summary of revisions" sections.

### Ammar Azzan – 22COMP1048

- **Accounts – registration and log-in:** the registration form (restricted to university e-mail domains), the simulated e-mail verification page, log-in and log-out with a "remember me" option, and the lock-out after five failed log-ins. Main files: `Controllers/AccountController.cs`, `Services/SessionUserValidator.cs`, `Views/Account/Login.cshtml`, `Register.cshtml`, `VerifyEmail.cshtml`.
- **Profile and settings page:** the page where a user edits their name, phone, university, department and year of study, and turns notification preferences on or off. Main files: `Controllers/AccountController.cs`, `Views/Account/Profile.cshtml`, `Models/AccountModels.cs`.
- **Workflow 2 – tutor application:** the form where a student applies to become a tutor (degree, major, GPA, year of study, bio, courses to teach), with the rules for minimum GPA and minimum year, saving drafts, and re-submitting after a "more information" request. Main files: `Controllers/TutorApplicationController.cs`, `Models/ApplicationModels.cs`, `Views/TutorApplication/Apply.cshtml`.
- **Application status page and transcript upload:** the page that shows whether an application is pending, approved or rejected, and the PDF upload that checks the file type, the 5 MB size limit and the real PDF header, then stores the file in a private folder. Main files: `Services/TranscriptStorage.cs`, `Views/TutorApplication/Status.cshtml`.
- **Admin – dashboard and user management:** the admin dashboard and the user list with search and filters (role and status), the user details page, suspending or re-activating an account, and deleting an account that has no activity. Main files: `Controllers/AdminController.cs`, `Views/Admin/`.
- **Admin – reports and moderation:** the moderation page where the administrator dismisses a report, warns the user or suspends the user, the decision log, and the report pop-up that students and tutors use to send a report. Main files: `Controllers/ModerationController.cs`, `Data/ReportRepository.cs`, `Views/Moderation/Index.cshtml`, `Views/Shared/_ReportModal.cshtml`.
- **Workflow 2 – admin decision on tutor applications:** the tutor verification page where the administrator reviews pending applications, downloads the transcript (administrators only), and approves, rejects with a reason or asks for more information; approval turns the student into a tutor. Main files: `Controllers/VerificationController.cs`, `Views/Verification/Index.cshtml`, `Data/ApplicationRepository.cs` (`ListPendingAsync`, `ApproveAsync`, `RejectAsync`, `RequestInfoAsync`).

**Project #4**

- **Change password:** a separate form on the profile page that checks the current password and the password rules before saving the new one. Main files: `Controllers/AccountController.cs` (`ChangePassword`), `Views/Account/Profile.cshtml`, `Models/AccountModels.cs` (`ChangePasswordForm`, `PasswordRules`).
- **Forgot and reset password:** the "forgot password" page that gives the same answer for every e-mail, the one-time reset link valid for 30 minutes (the e-mail is simulated in the terminal), and the reset page. Main files: `Controllers/AccountController.cs` (`ForgotPassword`, `ResetPassword`), `Services/DemoEmailSender.cs`, `Views/Account/ForgotPassword.cshtml`, `ResetPassword.cshtml`, `ResetPasswordInvalid.cshtml`.
- **AI usage monitoring and AI access (FR-13):** the admin's *AI usage* page (requests, tokens, answer time and failures per day, feature and user) and the switch that turns the AI features off or on for one user. Main files: `Controllers/AdminController.cs` (`AiUsage`, `SetAiAccess`), `Data/AiUsageRepository.cs`, `Views/Admin/AiUsage.cshtml`, `Views/Admin/UserDetails.cshtml`.
- **Automated tests and test report:** the Playwright browser test scripts, the speed test, the stand-in for the AI providers, and the test report. Main files: `tests/browser/`, `docs/TEST_REPORT.md`, `docs/TEST_REPORT.pdf`.

**Final version**

- **New tests:** `tests/browser/links.test.js` (every page, link and form of each role, phone and tablet layout; 24 checks) and `tests/browser/edgecases.test.js` (long text, out-of-range numbers, Turkish characters, HTML in names, invalid ids, double submit, expired log-in; 35 checks). All 252 checks were run again in Chromium and Microsoft Edge.
- **Fixes found by the tests:** the hourly rate and GPA range checks (`Models/TutorModels.cs`, `Models/ApplicationModels.cs`), which crashed on very large numbers and let 500.4 and 4.4 through.
- **Shared AI logging:** one method that calls the AI and logs the request for all AI features (`Services/AiRequestLogging.cs`) and the text-shortening helper (`Helpers/TextHelper.cs`).
- **Test report:** the final-version test cases TC-62 to TC-69 and defects 8–12 in `docs/TEST_REPORT.md` and `.pdf`.

### Kenan Aljabi – 21COMP1073

- Admin – course library (CRUD): create, list, search, edit and delete courses; a course that is already in use is deactivated instead of deleted. Main files: `Controllers/CoursesController.cs`, `Data/CourseRepository.cs`, `Models/CourseModels.cs`, `Views/Courses/`.
- Notifications: the notification list, the bell with the unread count in the header, and "mark all as read" with Fetch. Main files: `Controllers/NotificationsController.cs`, `ViewComponents/NotificationBellViewComponent.cs`, `Views/Notifications/`, `Views/Shared/Components/NotificationBell/`.
- Error and status pages: the custom error page and the pages for status codes such as 404 and access denied. Main files: `Controllers/HomeController.cs`, `Views/Shared/Error.cshtml`.
- Tutor area – availability: the page where a tutor adds and removes free time slots, with validation of the form. Main files: `Controllers/TutorController.cs`, `Views/Tutor/Availability.cshtml`.
- Tutor area – public profile editor: the page where a tutor edits the public profile that students see. Main files: `Controllers/TutorController.cs`, `Views/Tutor/Profile.cshtml`, `Models/TutorModels.cs`.
- Shared foundation: the application start-up and configuration (`Program.cs`, `appsettings.json`), the database helper that calls the stored procedures with parameters (`Data/Database.cs`, `Data/DbRuleException.cs`, `Data/ReaderExtensions.cs`), the base controller with toasts and JSON errors (`Controllers/BaseController.cs`), the log-in identity helpers (`Helpers/UserClaims.cs`), and the view helpers (`Helpers/Ui.cs`).
- Shared layout and front-end: the sidebar and top-bar layouts (`Views/Shared/_Layout.cshtml`, `_PublicLayout.cshtml`), the stylesheet carried over from the Project #2 prototype (`wwwroot/css/site.css`), and the shared JavaScript for toasts, pop-ups, the fetch helper and client-side form validation (`wwwroot/js/site.js`).
- Landing page and student dashboard: the public home page with the top tutors from the database, and the student dashboard with upcoming sessions and sessions to review. Main files: `Controllers/HomeController.cs` (`Index`), `Controllers/StudentController.cs`, `Views/Home/Index.cshtml`, `Views/Student/Index.cshtml`.
- Testing: tested the areas above with the demo accounts, including the error cases (invalid form, duplicate course code, deleting a course that is in use, overlapping time slots).

**Project #4**

- **AI practice quizzes (FR-10):** the *Practice quizzes* page, generating a quiz from one material with the AI (JSON answer, every question checked: four different options, one correct answer, a real page), taking the quiz with a progress bar, scoring, retrying and deleting. Main files: `Controllers/QuizzesController.cs`, `Services/QuizGenerator.cs`, `Data/QuizRepository.cs`, `Models/QuizModels.cs`, `Views/Quizzes/`.
- **Study recommendations (FR-11):** the results page with explanations and page references, the recommendations (review a topic or pages, retry, find a tutor) on the results page and on the dashboard, and dismissing them with Fetch. Main files: `Views/Quizzes/Result.cshtml`, `Views/Student/Index.cshtml`, `wwwroot/js/recommendations.js`, `QuizzesController.Dismiss`.
- **Tutors manage their courses (FR-07):** the "Courses you teach" card on the tutor profile, removing a course (refused for the last course or while sessions for it are open), and applying to teach more courses. Main files: `Controllers/TutorController.cs` (`RemoveCourse`), `Views/Tutor/Profile.cshtml`, `Data/TutorRepository.cs` (`RemoveCourseAsync`), `Controllers/TutorApplicationController.cs` (re-application of approved tutors).
- **User experience on small screens:** the menu button with the slide-in sidebar on phones and tablets, and rows and tables that fit narrow screens. Main files: `Views/Shared/_Layout.cshtml`, `wwwroot/css/site.css`, `wwwroot/js/site.js`.

**Final version**

- **Quiz code review:** one copy of the AI instructions and of the code that stores questions, shared by practice quizzes and section quizzes (`Services/QuizGenerator.cs`), and one recommendation icon helper for the dashboard and the results page (`Ui.RecommendationIcon`).
- **User interface fixes:** the section quiz page highlights *AI roadmap* and links back to its section (`Views/Quizzes/Take.cshtml`); on phones the app name fills the student's top bar and list rows no longer wrap their arrow (`_Layout.cshtml`, `site.css`).
- **Clean-up:** removed 13 unused CSS rules left over from the prototype.

## Work areas in this project

| Area | Main files |
|---|---|
| Database design: tables, constraints, indexes | `database/01_schema.sql` |
| Stored procedures, views, triggers and seed data | `database/02_procedures.sql`, `database/03_seed_data.sql` |
| Database access layer | `PeerMindAI/Data/` |
| Accounts: registration, verification, log-in, roles, profile | `Controllers/AccountController.cs`, `Services/SessionUserValidator.cs`, `Views/Account/` |
| Workflow 1: tutor search (Fetch + JSON), tutor profile, booking | `Controllers/TutorsController.cs`, `Controllers/BookingsController.cs`, `Views/Tutors/`, `Views/Bookings/`, `wwwroot/js/tutor-search.js`, `wwwroot/js/booking-form.js` |
| Tutor area: requests, availability, reviews, profile | `Controllers/TutorController.cs`, `Views/Tutor/`, `wwwroot/js/tutor-requests.js` |
| Workflow 2: tutor application and transcript upload | `Controllers/TutorApplicationController.cs`, `Services/TranscriptStorage.cs`, `Views/TutorApplication/` |
| Admin: dashboard, users, tutor verification | `Controllers/AdminController.cs`, `Controllers/VerificationController.cs`, `Views/Admin/`, `Views/Verification/` |
| Admin: course library (create, read, update, delete) | `Controllers/CoursesController.cs`, `Data/CourseRepository.cs`, `Views/Courses/` |
| Admin: reports and moderation | `Controllers/ModerationController.cs`, `Data/ReportRepository.cs`, `Views/Moderation/`, `Views/Shared/_ReportModal.cshtml` |
| Shared layout, styles, client-side validation, toasts | `Views/Shared/`, `wwwroot/css/site.css`, `wwwroot/js/site.js`, `Helpers/Ui.cs` |
| Notifications and error pages | `Controllers/NotificationsController.cs`, `Controllers/HomeController.cs`, `Views/Notifications/`, `Views/Shared/Error.cshtml` |
| Testing and documentation | `README.md` |
| AI study assistant: materials, questions with page references, AI client | `Controllers/MaterialsController.cs`, `Controllers/AssistantController.cs`, `Services/`, `Views/Materials/`, `Views/Assistant/` |
| AI practice quizzes and study recommendations | `Controllers/QuizzesController.cs`, `Services/QuizGenerator.cs`, `Views/Quizzes/` |
| AI roadmap: sections unlocked by a 75% section quiz | `Controllers/RoadmapController.cs`, `Services/RoadmapGenerator.cs`, `Views/Roadmap/` |
| Change and reset password | `Controllers/AccountController.cs`, `Views/Account/` |
| AI usage monitoring and AI access | `Controllers/AdminController.cs`, `Data/AiUsageRepository.cs`, `Views/Admin/AiUsage.cshtml` |
| Automated tests and test report | `tests/browser/`, `docs/TEST_REPORT.md` |
