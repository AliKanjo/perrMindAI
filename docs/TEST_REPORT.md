---
title: "PeerMind AI – Test Report"
subtitle: "SOFT3111 Internet and Web Programming · Final version"
---

**Group:** Ali Kanjo (23COMP1065), Ammar Azzan (22COMP1048), Kenan Aljabi (21COMP1073)\
**Test date:** 17 December 2026 (final version; Project #4 tests on 28 November 2026, all run again)\
**Version tested:** `main` branch of <https://github.com/AliKanjo/perrMindAI>

## 1. Scope and approach

The tests cover the two main workflows (booking a tutor, becoming a tutor), the AI study assistant, AI practice quizzes with study recommendations, the AI roadmap, accounts and passwords, the tutor and admin features, error handling, security, small screens, speed and browser support. For the final version every page, link and form was checked again, unusual input and edge cases were added, and the application was installed from scratch by following only the README. Every test case is in one of six groups:

- **Normal operation**: a user does what the feature is meant for.
- **Invalid input**: wrong, missing or malicious data, checked in the browser *and* on the server.
- **Exceptional situations**: conflicts, failures of other systems, and rules that block an action.
- **Security**: access control and protection of data.
- **Non-functional requirements**: speed (NFR-03) and browser support (NFR-06).
- **Final version review**: every page, link and form per role, edge cases, and a clean installation.

Most test cases were run **automatically** with seven browser test scripts (Playwright driving a real browser), which click through the real application and check the result on screen and in the database. The scripts are in `tests/browser/` and can be re-run (see the README in that folder). A few cases need the environment to change (stopping the database, removing the AI key) and were run **manually** with a helper script. The database was re-imported before each script, so every run starts from the same demo data.

**Test environment:** Ubuntu 24.04, .NET SDK 8.0.134, MariaDB 10.11.14, Chromium (Playwright) and Microsoft Edge 159. Phone and tablet tests used the iPhone 13, iPad (7th gen.) and iPad Mini browser profiles. A further script, `performance.test.js`, measures response times.

**About the AI tests:** the application supports two AI providers, Anthropic (Claude) and Groq, chosen in the settings. The AI tests used a local stand-in for both (`tests/browser/fake-claude.js`). It answers in the same formats as the real APIs, rejects requests without the right key and headers, returns quiz questions and roadmaps (including a broken question, a broken section and a page that does not exist, which the application must skip), and can simulate an error, a time-out, an unusable answer and an "I cannot answer" reply. This makes the tests repeatable and free. The automated scripts did not call the real APIs, so that they need no key. Test case TC-38 was then run by hand with a real Groq key (model `openai/gpt-oss-120b`).

## 2. Summary

| Group | Test cases | Passed | Failed | Not run |
|---|---|---|---|---|
| Normal operation | 26 | 26 | 0 | 0 |
| Invalid input | 12 | 12 | 0 | 0 |
| Exceptional situations | 12 | 12 | 0 | 0 |
| Security | 8 | 8 | 0 | 0 |
| Non-functional requirements | 2 | 2 | 0 | 0 |
| Real API key (manual) | 1 | 1 | 0 | 0 |
| Final version review | 8 | 8 | 0 | 0 |
| **Total** | **69** | **69** | **0** | **0** |

The seven automated browser scripts ran **252 individual checks, and all 252 passed in Chromium and again in Microsoft Edge**: 47 for the Project #3 workflows, 20 for moderation, 48 for the first Project #4 additions, 37 for quizzes, tutor courses and AI usage, 41 for the AI roadmap, 24 for every page, link and form of each role on desktop, phone and tablet, and 35 for edge cases. The AI checks also passed with the Groq request format (11 checks, and the 41 roadmap checks again). The scripts found no JavaScript errors in the browser and no unhandled errors in the server log. Defects found while testing were fixed before this final run (see section 4; numbers 8–12 were found in the final review).

## 3. Test cases

### 3.1 Normal operation

| ID | Functionality | Input / actions | Expected result | Actual result | Result |
|---|---|---|---|---|---|
| TC-01 | Log in | Log in as `aylin.kaya@university.edu` with the correct password. | The student dashboard opens. | The student dashboard (`/student`) opened with Aylin's sessions. | Pass |
| TC-02 | Registration and e-mail verification | Register "Nil Tutor" with `…@isikun.edu.tr`, a strong password and "Tutor"; click *Verify my email*. | The account is created, verified and logged in; the tutor application opens. | Verification page shown, then `/tutor/application` opened with the user logged in. | Pass |
| TC-03 | Tutor search without page reload (Fetch + JSON) | Open *Find a tutor*; choose the course "Databases"; type "Elif". | Results update without reloading; Databases shows 2 tutors; "Elif" shows 1. | All 7 approved tutors listed; the filters updated the list in place to 2 and then 1 tutor. | Pass |
| TC-04 | Book a session | On Elif Demir's profile pick the first free slot, course "Data Structures", topic "E2E test topic"; click *Request booking*. | The booking is saved as Pending, the price is shown, the booking page opens with a message. | Total showed "$25 (60 min)"; booking PM-20019 opened with status Pending and the message "Booking request sent". | Pass |
| TC-05 | Tutor accepts a request (Fetch) | As Elif, open *Booking requests* and click *Accept* on the new request. | The status changes to Confirmed on the same page; the student is notified. | The card's badge changed to Confirmed without a reload; a toast confirmed it. | Pass |
| TC-06 | Complete a session and review it | As the tutor, click *Mark as completed* on yesterday's session. As Aylin, rate the completed session with Mei Tanaka 5 stars with a comment. | The session becomes Completed; the review is saved and shown. | The status changed to Completed in place; the booking page showed "rated 5 out of 5". | Pass |
| TC-07 | Tutor application and approval (Workflow 2) | As the new user, submit the application with GPA 3.6, the course Databases and a PDF transcript. As the admin, open it, download the transcript and click *Approve*. | The application becomes Pending, then Approved; the user gets the Tutor role and appears in the tutor search. | Status page showed "under review"; the admin downloaded the PDF; after approval the user opened `/tutor` and appeared in the Databases search. | Pass |
| TC-08 | Course library CRUD (admin) | Create course `TST…` "Test Course", edit its name, then delete it. | The course appears, its new name is shown, then it disappears. | All three changes were shown in the list with a success message each. | Pass |
| TC-09 | Change password | On the profile page enter the current password and a new strong password twice. | The password changes; the old one stops working, the new one works. | "Your password was changed."; log-in with the old password failed, with the new one succeeded. | Pass |
| TC-10 | Forgot password | On *Forgot password?* enter Aylin's e-mail; open the reset link; set a new password; log in. | A reset link is "e-mailed" (written to the terminal in this demo); the new password works. | The link appeared in the server log; the new password was saved and the log-in succeeded. | Pass |
| TC-11 | Upload course material | On *My materials* choose "Data Structures" and upload a 2-page PDF with text. | The PDF is stored privately and its text is read page by page. | "2 page(s) were read"; the file is listed as Ready and can be switched on and off as an AI source. | Pass |
| TC-12 | Ask the AI assistant | Start a new chat and ask "How are collisions resolved in a hash table?"; reload the page. | An answer appears without a reload, with references to the pages used; the chat is saved. | The answer named "Lecture 9 - Hash tables.pdf, p.1" and listed its sources; after reload the chat was still there. | Pass |
| TC-13 | Moderation (admin) | Decide three reports: dismiss one, warn Sam Rivera with a note, suspend the author of the spam review. | Each decision is recorded; the warned user is notified; the suspended user cannot log in; the reported review is hidden and the tutor's rating is recalculated. | All three appeared in the decision log; Jay Reed could no longer log in; Elif's reviews went from 4 to 3 and her rating from 4.5 to 4.7. | Pass |
| TC-39 | Generate a practice quiz (FR-10) | On *Practice quizzes* choose "Lecture 6 – Queues.pptx" and 5 questions; click *Generate quiz*. | The AI writes a quiz from the material; it is checked, stored and opened. | The quiz opened with 5 questions; the sixth question the AI sent (with only three options) was skipped by the server's checks. | Pass |
| TC-40 | Take a quiz and see the result (Scenario 3) | Answer A to every question and submit; then *Review & retry* and answer correctly. | The score and pass/fail are shown, with the correct answers, explanations and source pages; a retry is scored again. | "40% – Not quite there yet, 2 of 5 correct" with explanations and "Source: Lecture 6 – Queues.pptx, p.2"; the retry scored 100% and "You passed!". | Pass |
| TC-41 | Study recommendations (FR-11) | Look at the results page and the student dashboard; dismiss one recommendation and reload. | Suggestions to review the weak topics, retry and find a tutor; a dismissed one stays hidden. | "Review "Linked Lists"…", "You scored 40%… the pass mark is 75%", "A verified tutor can help you…" with links; after reload the dismissed one was gone. | Pass |
| TC-42 | Tutor removes a course (FR-07) | As Sara Haddad, remove "Data Structures" on *Tutor profile*. | The course is removed and students no longer find her under it. | "The course was removed from your profile."; one course left. | Pass |
| TC-43 | Tutor applies to teach more courses (FR-07) | Click *Apply to teach more courses*, choose Databases, upload a transcript; the admin approves. | Courses she already teaches are not offered; after approval Databases appears on her profile. | The form showed "Apply to teach more courses" without her current course; status "under review"; after approval Databases was listed. | Pass |
| TC-44 | AI usage page (FR-13) | As the admin open *AI usage*. | Requests, tokens, answer time and failures per day, feature and user, and the provider in use. | Totals, a 14-day chart, "AI study assistant" and "Practice quiz generator" rows, the most active users, recent failures and "Anthropic · claude-haiku-5-5". | Pass |
| TC-46 | Groq as the AI provider | Start the application with `AI:Provider = Groq`; generate and take a quiz, ask the assistant, open *AI usage*. | Every AI feature works with Groq's request format. | Quiz generated and scored, answer with page references, AI usage showed "Groq · openai/gpt-oss-120b" (11 of 11 checks). | Pass |
| TC-53 | Settings from a `.env` file | Put `GROQ_API_KEY`, `AI__BaseUrl` (the stand-in) and `DB_CONNECTION` in a `.env` file in the repository folder; start the app with no other settings; ask the assistant; open *AI usage*. | The app connects to the database and uses Groq with that key; Git ignores the file; the key is not written to the log. | The answer came back with page references; AI usage showed "Groq · openai/gpt-oss-120b"; `git status` did not list `.env`; the log did not contain the key. | Pass |
| TC-14 | Use on small screens | Open the site on a phone and a tablet; use the menu button to navigate; open every student and admin page. | A menu button replaces the sidebar; no page needs sideways scrolling. | The menu opened and navigated to *My bookings*; no student page (phone) or admin page (tablet) scrolled sideways. | Pass |
| TC-54 | Follow the AI roadmap | As Aylin click *AI roadmap* on the dashboard and open the Data Structures roadmap and its current section. | The path shows passed, current and locked sections and the progress; the section shows its lesson and the pages it was built from. | Dashboard card "Data Structures 40% · Section 3 of 5: Stacks and Queues"; sections 1–2 *Passed*, 3 *Current*, 4–5 *Locked* without links; the lesson with "Lecture 5 – Stacks.pdf, p.3" and three more pages. | Pass |
| TC-55 | Section quiz below 75%: repeat the section | On section 3 click *Take the section quiz* and answer 2 of 5 questions correctly. | The AI writes 5 new questions from the section's pages; 40% is not enough, so the student stays on section 3. | "Section 3 quiz – Stacks and Queues" with 5 questions; 40% with "Section 3 is not passed yet. You need 75%…" and *Review the lesson*; section 3 still *Current*, section 4 still *Locked*. | Pass |
| TC-56 | Section quiz 75% or more: next section unlocks | Retry the same questions and answer all correctly; continue to section 4; pass sections 4 and 5. | The next section opens after each pass; after the last one the roadmap is complete. | "Section 3 passed – section 4 is now unlocked", progress 60%; after section 5 "You passed the last section and completed the roadmap!", all *Passed*, 100% on the roadmap and the dashboard; a notification "The next roadmap section is unlocked". | Pass |
| TC-57 | Create and rebuild a roadmap | Choose "Calculus II" under *Create a roadmap*; open the new section; click *Rebuild*. | The AI splits the course's materials into sections; section 1 is current; the lesson shows key points and real page references. | "Your roadmap is ready"; section 1 *Current* with two key points and "Integrals cheat sheet.pdf, p.1" and "p.3"; after *Rebuild* "Your roadmap was rebuilt…" and still one roadmap for the course. | Pass |

### 3.2 Invalid input

| ID | Functionality | Input / actions | Expected result | Actual result | Result |
|---|---|---|---|---|---|
| TC-15 | Log in with a wrong password | Correct e-mail, wrong password. Also submit the empty form. | Log-in refused with a message that does not say which part was wrong; empty fields are flagged before sending. | "Incorrect e-mail or password."; the empty form showed "Please enter your e-mail address." | Pass |
| TC-16 | Registration with a personal e-mail | Register with `someone@gmail.com` (the browser cannot know the allowed domains). | The server refuses it. | The stored procedure refused it: "Only university e-mail addresses are accepted." | Pass |
| TC-17 | Weak or mismatched passwords | Register with "short" and a different confirmation; change the password to "weakpassword"; reset with two different passwords. | Each form explains the rule and nothing is saved. | Messages for the length, the character rule and "The two passwords do not match." were shown; no password changed. | Pass |
| TC-18 | Tutor application rule checks | GPA 2.5, no course selected, then a text file renamed to `.pdf`. | The missing course is flagged in the browser; the server rejects the low GPA and the fake PDF. | "Please select at least one course…"; then "Tutors need a GPA of at least 3.0." and "The file does not look like a real PDF document." | Pass |
| TC-19 | Duplicate course code | Create a course with the existing code `comp2112`; also submit an empty course form. | The empty form is flagged; the duplicate is refused by the database. | "Please enter the course code."; then "A course with this code already exists." | Pass |
| TC-20 | Overlapping availability | As a new tutor, add 10:00–11:00, then 10:30–11:30 on the same day. | The second slot is refused. | "This time overlaps another of your slots." | Pass |
| TC-21 | Incomplete booking and review forms | Click *Request booking* without a slot; submit a review without stars; enter a negative hourly rate. | Each form is stopped with a clear message. | "Please pick a time slot.", "Please choose a rating.", "The hourly rate must be between 0 and 500." | Pass |
| TC-22 | Invalid material uploads | Upload a `.txt` file; a text file renamed to `.pdf`; a PDF that contains only an image. | The first is stopped in the browser, the second by the server; the third is stored but marked as having no text. | "Please choose a PDF file."; "The file does not look like a real PDF document."; "No text was found in this PDF. Scanned documents … are not supported." | Pass |
| TC-23 | Invalid AI questions | Send an empty question; send a 501-character question directly to the server. | Both are refused; nothing is sent to the AI. | "Please type a question."; the server answered 400 "Questions can have at most 500 characters." | Pass |
| TC-47 | Incomplete quiz forms | Click *Generate quiz* without a material; submit a quiz with unanswered questions; post a single answer directly to the server. | Each is refused with a clear message. | "Please choose a material.", "Please choose an answer." under each open question, and the server answered "Please answer every question before submitting (missing: 2, 3, 4, 5)." | Pass |
| TC-24 | Invalid password-reset links | Open a reset link a second time; open a link with a made-up token. | Both show "This link is not valid" and allow requesting a new one. | Both showed the "not valid" page. | Pass |
| TC-58 | Invalid roadmap requests | Click *Create roadmap* without a course; post the form without a course, for Data Structures (already has a roadmap) and for Linear Algebra (no materials). | Each is refused with a clear message, in the browser and on the server. | "Please choose a course." (browser and server), "You already have a roadmap for this course.", "Upload at least one material for this course first." | Pass |

### 3.3 Exceptional situations

| ID | Functionality | Input / actions | Expected result | Actual result | Result |
|---|---|---|---|---|---|
| TC-25 | Two students book the same slot (NFR-05) | After Aylin booked a slot, Can Özkan posts a booking for the same slot. | The second booking is refused; only one booking exists. | "This time slot is no longer available. Please choose another time." (unique key and transaction in the database). | Pass |
| TC-26 | Delete a course that is in use | Delete "Data Structures", which has bookings and enrolments. | It is hidden (deactivated) instead of deleted, so history is kept. | "The course is in use, so it was hidden instead of deleted." | Pass |
| TC-27 | Delete material used by a quiz | Delete "Lecture 5 – Stacks.pdf", which a quiz refers to. | The deletion is refused with an explanation. | "This material is used by a quiz or a roadmap lesson. Turn it off as an AI source instead of deleting it." | Pass |
| TC-28 | Question not covered by the materials (Scenario 2) | Ask "What is the best pizza topping?"; ask "Who invented the queue data structure?" (matches pages, but they do not contain the answer). | The assistant says honestly that the materials do not contain the answer instead of guessing; the first question does not use the AI at all. | Both got "I could not find this in your uploaded materials…", highlighted in yellow; the stand-in API received a request only for the second question. | Pass |
| TC-29 | AI service fails or is slow | The AI service returns an error (HTTP 500); then it takes longer than the time-out. | A friendly message; the question stays in the box to try again; nothing is saved; no technical details. | "The AI service returned an error. Please try again later." and "The AI service took too long to answer."; the question was kept; the page contained no error details. | Pass |
| TC-30 | AI key not configured *(manual)* | Start the application without an API key and open the assistant. | A notice explains the assistant is not configured; the question box is disabled; materials still work. | The notice was shown and the input was disabled. | Pass |
| TC-31 | Database stopped *(manual)* | Stop MariaDB, open *Find a tutor* and call the search directly; start MariaDB again. | A friendly error page (and a JSON message for background requests) without technical details; the site works again once the database is back. | Status 503 with "The database is not available…", JSON `{"ok":false,"message":"PeerMind AI could not reach its database…"}`; no stack trace or connection details; the page loaded normally after MariaDB restarted. | Pass |
| TC-48 | The AI returns an unusable quiz | Generate a quiz from a material for which the AI answers with text instead of JSON. | A friendly error; no half-finished quiz is stored. | "The AI could not create a usable quiz from this material. Please try again."; the number of quizzes did not change. | Pass |
| TC-49 | Removing a course that is still needed | Elif removes "Data Structures" (she has upcoming sessions); Sara removes her last course. | Both are refused with an explanation. | "You have upcoming sessions for this course. Finish or cancel them before removing it." and "A tutor must teach at least one course." | Pass |
| TC-32 | Suspended account | Log in as the suspended user `sam.r@university.edu`. | Log-in refused with an explanation. | "This account is suspended. Please contact support@peermind.ai." | Pass |
| TC-59 | The AI returns an unusable roadmap | Upload a material for Operating Systems for which the AI answers with text instead of JSON, then create a roadmap; in TC-57 the AI also returns one invalid section and a page number that does not exist. | A friendly error and nothing stored; invalid sections and page numbers are skipped. | "The AI could not create a usable roadmap from your materials. Please try again."; still two roadmaps; in TC-57 only the valid section and the two real pages were stored. | Pass |
| TC-60 | Section without page references | Take the quiz of section 4 ("Trees"), which has no page references in the demo data. | The quiz is made from the best matching pages of the course instead of failing. | Quiz generated, taken and passed; section 5 unlocked. | Pass |

### 3.4 Security

| ID | Functionality | Input / actions | Expected result | Actual result | Result |
|---|---|---|---|---|---|
| TC-33 | SQL injection | Log in with e-mail `' OR '1'='1' -- @x.com` and password `' OR '1'='1`. | The log-in fails; the database is not affected. | The log-in was refused; all queries use parameters and stored procedures. | Pass |
| TC-34 | Access control between users and roles | Can Özkan opens Aylin's booking and AI chat by URL and posts a question into the chat; a student opens `/admin`; a tutor opens `/assistant`. | Other users' data is not found; pages of other roles are denied. | Booking and chat: 404; posting into the chat: 404; Can sees none of Aylin's materials; `/admin` and the tutor's `/assistant`: "Access denied". | Pass |
| TC-35 | Cross-site request forgery | Post a question to the assistant without the anti-forgery token. | The request is rejected. | HTTP 400; nothing saved. | Pass |
| TC-36 | Security headers | Request any page and inspect the headers. | Headers block framing and type-guessing and restrict where scripts come from. | `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff` and a `Content-Security-Policy` with `frame-ancestors 'none'` were present. | Pass |
| TC-45 | Admin turns AI features off for a user | The admin clicks *Turn off* for Aylin's AI features; Aylin opens the assistant and the quizzes and posts a question directly. | The pages explain that AI is off and disable the controls; the server refuses requests too. | "turned off" notice, disabled question box and *Generate quiz* button; the server answered 403. | Pass |
| TC-50 | Quizzes are private | Can Özkan opens Aylin's quiz result by URL and posts a request to start her quiz. | Both are refused. | Both answered 404. | Pass |
| TC-37 | No account discovery through "forgot password" | Request a reset for an unknown e-mail and for a registered one. | The same answer for both, so nobody can find out which e-mails have accounts. | The two pages were identical apart from the e-mail typed. | Pass |
| TC-61 | Locked sections and private roadmaps | Aylin opens locked section 4 and posts a quiz request for it directly; Can Özkan opens Aylin's section and roadmap by URL and posts a quiz request; Elif (tutor) opens */roadmap*. | Locked sections show no lesson and are refused by the server (also in the stored procedure); other users get nothing. | "This section is locked" without the lesson; the request was refused with "This section is locked. Pass the quiz of the previous section first."; Can got 404 three times; Elif got the 403 page. | Pass |

### 3.5 Non-functional requirements

| ID | Functionality | Input / actions | Expected result | Actual result | Result |
|---|---|---|---|---|---|
| TC-51 | Speed (NFR-03) | `performance.test.js`: request 23 database-backed pages as the three roles, 25 times one after another and 10 times at once each (805 requests, AI excluded). | At least 95% of the requests finish within 2 seconds. | All 805 requests succeeded; median 10 ms, 95th percentile 24 ms, slowest 33 ms: 100% within 2 seconds. | Pass |
| TC-52 | Browser support (NFR-06) | Run all seven browser test scripts in Chromium and in Microsoft Edge 159. | Every workflow works in both browsers. | 252 of 252 checks passed in Chromium and 252 of 252 in Edge. | Pass |

### 3.6 Real API key (manual)

| ID | Functionality | Input / actions | Expected result | Actual result | Result |
|---|---|---|---|---|---|
| TC-38 | AI features with a real API key | Put a real Groq or Anthropic API key in `.env` (or `appsettings.Local.json`). Ask Aylin's chat "Explain LIFO vs FIFO", then generate a 5-question quiz from "Lecture 5 – Stacks.pdf". | A plain-language answer that cites the Lecture 5 or Syllabus pages; a sensible quiz with explanations. | Run with a real Groq key (`openai/gpt-oss-120b`). The chat explained LIFO vs FIFO and BFS in plain language with clickable page references. The quiz "Stacks – Lecture 5 Practice Quiz" had 5 sensible questions (LIFO, push, pop, stack vs queue, enqueue), each with an explanation and a page source (p.3, p.8). Answering 3 of 5 correctly gave 60% "Not quite there yet" (pass mark 75%), showed the correct answers for the 2 missed questions and recommended reviewing "Stacks", asking the AI and finding a Data Structures tutor. | Pass |

### 3.7 Final version review

| ID | Functionality | Input / actions | Expected result | Actual result | Result |
|---|---|---|---|---|---|
| TC-62 | Every page and link works | `links.test.js`: as a visitor, student, tutor and admin, start on the home page or dashboard and follow every link on every page (up to 3 pages of each kind, for example 3 booking pages). | No page answers with an error or the "Something went wrong" page; no JavaScript errors; no broken images. | Visited 4 pages as a visitor, 25 as a student, 13 as a tutor and 18 as an admin: all opened, no JavaScript errors, no broken images. | Pass |
| TC-63 | Every form and button posts to a real action | The same script posts every kind of form found on those pages to its address *without* the anti-forgery token, so nothing is changed. | Each answers 400 (the action exists and refuses the missing token), never 404 or 405 (missing action). | 3, 17, 12 and 13 kinds of forms for the four roles: all exist. | Pass |
| TC-64 | Layout on phones and tablets | Open every page from TC-62 again in the iPhone 13 and the iPad Mini profiles; check the screenshots of the main pages. | No page is wider than the screen; navigation works; nothing overlaps. | No page scrolls sideways on either device. The screenshots showed two small problems, now fixed (defects 9 and 10). | Pass |
| TC-65 | Too long text and numbers out of range | `edgecases.test.js` with the browser checks switched off, so that only the server decides: a 500-character name, SQL in the phone number, an hourly rate of -5, 500.4, 99999999999 and "abc", a 5000-character bio. | Each is refused by the server with a clear message next to the field and nothing is saved. | "Your name must have 3 to 120 characters.", "Use only digits, spaces and + ( ) - in the phone number.", "The hourly rate must be between 0 and 500." (after fixing defect 11), "The value 'abc' is not valid for Hourly rate.", "The bio can have at most 1000 characters."; the old values stayed. | Pass |
| TC-66 | Turkish characters and HTML in names | Save the name "Çağla Öztürk-Şahin O'Neil İğdır"; search tutors for `Işık ğüşöç %_'";`; save a name and a tutor headline that contain `<img onerror=…>` and `<script>`, and open the dashboard, the tutor search (drawn by JavaScript) and the admin user list. | Special characters are stored and shown exactly; HTML is shown as text and never run. | The name was saved and shown exactly; the search answered normally; the HTML appeared as text on all three pages and no script ran. | Pass |
| TC-67 | Pages that do not exist or are not allowed | Open `/bookings/999999`, `/bookings/abc`, `/bookings/-1`, `/bookings/99999999999`, a missing tutor, quiz result, quiz attempt, roadmap and section, an unknown address, and (as a student) an admin page; as the admin a missing user and course. | A friendly "not found" or "access denied" page with a way back, never a crash. | 404 page for every missing or invalid id (also negative and too large ones); the student got the "access denied" page. | Pass |
| TC-68 | Double submit and an expired log-in | Double-click *Create account*; delete the log-in cookie while the profile form is open and save it; open the dashboard; log in again; post a form without the anti-forgery token. | One account only; the form sent while logged out changes nothing and leads to the log-in page, which returns to the wanted page afterwards; the token-less form is refused. | One account was created; the save was redirected to the log-in page and changed nothing; after logging in the student was back on `/student`; the token-less form got 400. | Pass |
| TC-69 | Clean installation | Clone the repository into an empty folder, create a new database and follow only the README: import the three SQL files from a terminal, put the connection in `appsettings.Local.json`, `dotnet run` without an AI key, log in with the three demo accounts, run `links.test.js` against it. | The application builds and starts; all demo accounts work; the AI pages say the AI is not configured; all pages work. | Built and started in 10 seconds; all three demo log-ins worked; "The AI assistant is not configured on this server"; 24 of 24 checks passed, no errors in the log. The first try showed Turkish names garbled (defect 12), now fixed. | Pass |

## 4. Defects found and fixed during testing

| # | Found by | Problem | Fix |
|---|---|---|---|
| 1 | Phone test | Below 1000 px the sidebar disappeared with nothing replacing it, so phones could not navigate. | Menu button with a slide-in sidebar; tables scroll inside their card. |
| 2 | Phone screenshots | On "My bookings" the text of each row was squeezed into a narrow column. | Rows wrap on phones: text beside the avatar, badge and buttons below. |
| 3 | TC-12 | The AI-access check compared a setting with text in SQL and failed with "Illegal mix of collations" when the database and connection collations differ. | The value is compared in C# instead. |
| 4 | TC-23 | When a page script handled a form itself, the shared script still showed "Please correct the highlighted fields", hiding the real message. | The shared script leaves such forms alone. |
| 5 | TC-38 | The default Groq model (`llama-3.3-70b-versatile`) was no longer offered by Groq, so every AI request failed with "404 model not found". | The default model is now `openai/gpt-oss-120b`; the model can be changed with `AI_MODEL` in `.env`. |
| 6 | TC-38 | The `gpt-oss` model writes page references as 【1】 instead of [1], so they were shown as plain text instead of links. | Both forms are turned into page links. |
| 7 | TC-56 | The notification after a quiz linked to `/quiz-results/…`, a page that does not exist. | The link now opens the quiz result (`/quizzes/results/…`). |
| 8 | TC-62 | The admin's recent activity showed the internal value "Report decided: UserSuspended". | The stored procedure writes readable text ("Report decided: user suspended"). |
| 9 | TC-62 | On a section quiz the menu highlighted *Practice quizzes* and "Back" led to the quiz list instead of the roadmap section. | The page highlights *AI roadmap* and links back to its section. |
| 10 | TC-64 | On phones the arrow at the end of a list row wrapped onto its own line, and the student's top bar was empty because the search box is hidden. | The arrow is hidden on phones (the whole row is a link); the app name is shown in the top bar. |
| 11 | TC-65 | An hourly rate of 99999999999 showed "Something went wrong", and 500.4 (or a GPA of 4.4) was accepted, because the range check turned the value into a whole number first. | The range checks compare the exact decimal value. |
| 12 | TC-69 | Importing the SQL files from a terminal whose default character set is not UTF-8 stored "Işık" as "IÅŸÄ±k". | Every SQL file starts with `SET NAMES utf8mb4`, so the import is correct with any client. |

## 5. Screenshots

::: keep
**Booking details after a successful booking (TC-04)**

![](test-screenshots/booking-details.jpg)
:::

::: keep
**Server-side validation of the tutor application (TC-18)**

![](test-screenshots/application-validation.jpg)
:::

::: keep
**AI assistant: answer with page references, honest "not in your materials" answers and a time-out message (TC-12, TC-28, TC-29)**

![](test-screenshots/ai-assistant.jpg)
:::

::: keep
**Quiz result with explanations, page references and recommendations (TC-40, TC-41)**

![](test-screenshots/quiz-result.jpg)
:::

::: keep
**AI roadmap: passed, current and locked sections (TC-54)**

![](test-screenshots/roadmap-path.jpg)
:::

::: keep
**Section quiz below 75%: the student repeats the section (TC-55)**

![](test-screenshots/roadmap-section-failed.jpg)
:::

::: keep
**AI usage monitoring for the admin (TC-44)**

![](test-screenshots/ai-usage.jpg)
:::

::: keep
**AI key not configured (TC-30)**

![](test-screenshots/ai-not-configured.jpg)
:::

::: keep
**Database stopped (TC-31)**

![](test-screenshots/db-stopped.jpg)
:::

::: keep
**Moderation decisions (TC-13)**

![](test-screenshots/moderation.jpg)
:::

::: keep
**Forgot password: same answer for every e-mail (TC-10, TC-37)**

![](test-screenshots/forgot-password.jpg)
:::

::: keep
**Phone: menu and bookings list (TC-14)**

![](test-screenshots/phone-menu.jpg){ width=45% } ![](test-screenshots/phone-bookings.jpg){ width=45% }
:::
