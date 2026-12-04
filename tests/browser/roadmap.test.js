// AI roadmap (student dashboard, Project #2 design): the AI splits the course materials into sections,
// each section ends with a quiz and 75% unlocks the next section; otherwise the student repeats it.
// Needs a freshly imported database and the app started against fake-claude.js (see README.md in this folder).
const { chromium, devices } = require('playwright');
const fs = require('fs');
const path = require('path');
const BASE = process.env.BASE_URL || 'http://localhost:5055';
const DIR = __dirname;
const OUT = path.join(DIR, 'shots'); fs.mkdirSync(OUT, { recursive: true });
const results = [];
const check = (name, ok, extra = '') => { results.push([ok, name, extra]); console.log(ok ? 'PASS' : 'FAIL', name, extra); };
const shot = (page, name, full = true) => page.screenshot({ path: path.join(OUT, name + '.png'), fullPage: full });

async function login(page, email, password = 'Demo@12345') {
    await page.goto(BASE + '/Account/Login');
    await page.fill('#Email', email); await page.fill('#Password', password);
    await page.locator('.authBox button[type=submit]').click(); await page.waitForLoadState('networkidle');
}
async function logout(page) { await page.context().clearCookies(); }
const toast = async page => (await page.textContent('#toast')) || '';
const statuses = async page => page.$$eval('.sect', list => list.map(s => s.dataset.status).join(','));

// The fake AI marks option (question index % 4) as correct. right=true answers every question correctly;
// otherwise only questions 1 and 5 are right (2 of 5 = 40%).
async function answerQuiz(page, right) {
    const questions = page.locator('#quiz-form fieldset');
    const count = await questions.count();
    for (let i = 0; i < count; i++) {
        await questions.nth(i).locator('label.opt').nth(right ? i % 4 : 0).click();
    }
    await page.locator('#quiz-form button[type=submit]').click(); await page.waitForLoadState('networkidle');
    return count;
}
async function postWithToken(page, url) {
    const token = await page.inputValue('input[name="__RequestVerificationToken"]');
    return page.request.post(BASE + url, { form: { __RequestVerificationToken: token }, maxRedirects: 0 });
}

(async () => {
    const browser = await chromium.launch(process.env.BROWSER_CHANNEL ? { channel: process.env.BROWSER_CHANNEL } : {});
    const ctx = await browser.newContext({ viewport: { width: 1366, height: 850 } });
    const page = await ctx.newPage();
    const errors = [];
    page.on('pageerror', e => errors.push(e.message));
    page.on('console', m => { if (m.type() === 'error' && !m.text().startsWith('Failed to load resource')) errors.push(m.text()); });
    page.on('dialog', d => d.accept());

    // ================= dashboard and roadmap list =================
    await login(page, 'aylin.kaya@university.edu');
    check('dashboard: AI roadmap button', (await page.locator('#roadmap-button').getAttribute('href')) === '/roadmap');
    const card = await page.textContent('#roadmaps');
    check('dashboard: roadmap card shows the course, progress and current section',
        card.includes('Data Structures') && card.includes('40%') && card.includes('Section 3 of 5: Stacks and Queues'), card.replace(/\s+/g, ' ').trim().slice(0, 120));
    await shot(page, 'r-01-dashboard');
    check('sidebar: AI roadmap entry', (await page.locator('.side a.nav[href="/roadmap"]').count()) === 1);

    await page.goto(BASE + '/roadmap');
    check('roadmap list: Data Structures roadmap with 2 of 5 passed', (await page.textContent('[data-roadmap="1"]')).includes('2 of 5 passed'));
    const options = await page.$$eval('#Form_CourseId option', o => o.map(x => x.textContent.trim()));
    check('create form: only courses with materials and no roadmap', options.some(o => o.startsWith('Calculus II')) && !options.some(o => o.startsWith('Data Structures')), options.join(' | '));
    await shot(page, 'r-02-roadmap-list');

    // ================= the path: passed, current, locked =================
    await page.goto(BASE + '/roadmap/1');
    check('roadmap: sections 1-2 passed, 3 current, 4-5 locked', (await statuses(page)) === 'Passed,Passed,Current,Locked,Locked', await statuses(page));
    check('roadmap: locked sections have no link', (await page.locator('.sect.locked a').count()) === 0);
    check('roadmap: progress 40%', (await page.textContent('#roadmap-progress')).trim() === '40%');
    await shot(page, 'r-03-roadmap-path');

    // ================= a locked section is blocked on the server =================
    await page.goto(BASE + '/roadmap/sections/4');
    const locked = await page.textContent('main');
    check('locked section: no lesson, explains how to unlock', locked.includes('This section is locked') && !(await page.locator('#lesson').count()));
    await page.goto(BASE + '/roadmap/sections/3');
    const forced = await postWithToken(page, '/roadmap/sections/4/quiz');
    await page.goto(BASE + '/roadmap/sections/4');
    check('locked section: quiz request refused by the server', forced.status() === 302 && (await toast(page)).includes('This section is locked'), await toast(page));

    // ================= current section: lesson, sources, earlier quiz =================
    await page.goto(BASE + '/roadmap/sections/3');
    const lesson = await page.textContent('#lesson');
    check('section page: lesson and the pages it was built from', lesson.includes('Stacks (LIFO)') && lesson.includes('Lecture 5 – Stacks.pdf, p.3'));
    check('section page: earlier quiz with best score 60%', (await page.textContent('#section-quiz')).includes('best 60%'));
    await shot(page, 'r-04-section');

    // ================= below 75%: repeat the same section =================
    await page.locator('form[action="/roadmap/sections/3/quiz"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    check('section quiz: generated with 5 fresh questions', page.url().includes('/quizzes/attempts/') && (await page.locator('#quiz-form fieldset').count()) === 5);
    check('section quiz: title names the section', (await page.textContent('h1')).includes('Section 3 quiz – Stacks and Queues'));
    await answerQuiz(page, false);
    const failed = await page.textContent('main');
    check('fail (40%): section not passed, review the lesson', failed.includes('40%') && failed.includes('Section 3 is not passed yet') && failed.includes('You need 75%'));
    await shot(page, 'r-05-failed');
    await page.goto(BASE + '/roadmap/1');
    check('fail: section 3 stays current, section 4 stays locked', (await statuses(page)) === 'Passed,Passed,Current,Locked,Locked', await statuses(page));

    // ================= 75% or more: the next section unlocks =================
    await page.goto(BASE + '/roadmap/sections/3');
    await page.locator('[data-section-quiz]').first().locator('button[type=submit]').click(); await page.waitForLoadState('networkidle');
    await answerQuiz(page, true);
    const passed = await page.textContent('main');
    check('pass (100%): section 4 unlocked', passed.includes('100%') && passed.includes('Section 3 passed – section 4 is now unlocked'));
    await shot(page, 'r-06-passed');
    await page.locator('a:has-text("Continue to section 4")').click(); await page.waitForLoadState('networkidle');
    check('continue: section 4 lesson is open', (await page.textContent('#lesson')).includes('Binary trees'));
    await page.goto(BASE + '/roadmap/1');
    check('pass: sections 1-3 passed, 4 current, 5 locked, progress 60%',
        (await statuses(page)) === 'Passed,Passed,Passed,Current,Locked' && (await page.textContent('#roadmap-progress')).trim() === '60%', await statuses(page));

    // section 4 has no page references: its quiz uses the best matching pages of the course
    await page.goto(BASE + '/roadmap/sections/4');
    await page.locator('form[action="/roadmap/sections/4/quiz"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    await answerQuiz(page, true);
    check('section 4 (no references): quiz generated from matching pages and passed', (await page.textContent('main')).includes('section 5 is now unlocked'));

    // last section completes the roadmap
    await page.goto(BASE + '/roadmap/sections/5');
    await page.locator('form[action="/roadmap/sections/5/quiz"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    await answerQuiz(page, true);
    check('last section: roadmap completed', (await page.textContent('main')).includes('completed the roadmap'));
    await page.goto(BASE + '/roadmap/1');
    check('completed: all passed, progress 100%', (await statuses(page)) === 'Passed,Passed,Passed,Passed,Passed' && (await page.textContent('#roadmap-progress')).trim() === '100%');
    await page.goto(BASE + '/student');
    check('dashboard: completed roadmap at 100%', (await page.textContent('#roadmaps')).includes('100%') && (await page.textContent('#roadmaps')).includes('Completed'));
    await page.goto(BASE + '/notifications');
    check('notification: next section unlocked', (await page.textContent('main')).includes('The next roadmap section is unlocked'));

    // ================= create a roadmap with the AI =================
    await page.goto(BASE + '/roadmap');
    await page.locator('#roadmap-form button[type=submit]').click();
    check('create: course required (browser)', (await page.textContent('[data-valmsg-for="Form.CourseId"]')).includes('Please choose a course'));
    const token = await page.inputValue('#roadmap-form input[name="__RequestVerificationToken"]');
    const empty = await page.request.post(BASE + '/roadmap/generate', { form: { __RequestVerificationToken: token } });
    check('create: course required (server)', (await empty.text()).includes('Please choose a course'));
    const other = await page.request.post(BASE + '/roadmap/generate', { form: { __RequestVerificationToken: token, 'Form.CourseId': '1' } });
    check('create: second roadmap for the same course refused', (await other.text()).includes('You already have a roadmap for this course'));
    const noMaterials = await page.request.post(BASE + '/roadmap/generate', { form: { __RequestVerificationToken: token, 'Form.CourseId': '4' } });
    check('create: course without materials refused', (await noMaterials.text()).includes('Upload at least one material'));

    await page.selectOption('#Form_CourseId', { index: 1 });
    await page.locator('#roadmap-form button[type=submit]').click(); await page.waitForLoadState('networkidle');
    check('create: roadmap ready', page.url().endsWith('/roadmap/2') && (await toast(page)).includes('Your roadmap is ready'), page.url());
    const created = await statuses(page);
    check('create: invalid AI sections skipped, first section current', created === 'Current', created);
    await page.locator('.sect.current a').click(); await page.waitForLoadState('networkidle');
    const newLesson = await page.textContent('#lesson');
    check('create: lesson with key points and real page references only',
        (await page.locator('#lesson li').count()) === 2 && newLesson.includes('Integrals cheat sheet.pdf, p.1') && (await page.locator('#lesson .chip').count()) === 2, newLesson.replace(/\s+/g, ' ').slice(0, 200));
    await shot(page, 'r-07-new-section');

    // rebuild keeps one roadmap per course
    await page.goto(BASE + '/roadmap/2');
    await page.locator('form[action="/roadmap/2/rebuild"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    check('rebuild: roadmap rebuilt', (await toast(page)).includes('rebuilt') && (await statuses(page)) === 'Current');

    // unusable AI answer: friendly error, nothing stored
    const broken = path.join(DIR, 'broken-material.pdf');
    const maker = await browser.newPage();
    await maker.setContent('<h1>Processes</h1><p>A process is a program in execution. The scheduler decides which process runs next.</p>');
    await maker.pdf({ path: broken }); await maker.close();
    await page.goto(BASE + '/materials');
    await page.selectOption('#Form_CourseId', { label: 'Operating Systems' });
    await page.setInputFiles('#Form_File', broken); await page.locator('form[action="/materials"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    await page.goto(BASE + '/roadmap');
    await page.selectOption('#Form_CourseId', { label: 'Operating Systems (1 material)' });
    await page.locator('#roadmap-form button[type=submit]').click(); await page.waitForLoadState('networkidle');
    check('unusable AI roadmap: friendly error', (await page.textContent('main')).includes('could not create a usable roadmap'));
    check('unusable AI roadmap: nothing stored', (await page.locator('[data-roadmap]').count()) === 2);
    await logout(page);

    // ================= security =================
    await login(page, 'can.ozkan@university.edu');
    const foreign = await page.goto(BASE + '/roadmap/sections/3');
    check("security: another student cannot open Aylin's section", foreign.status() === 404);
    const foreignMap = await page.goto(BASE + '/roadmap/1');
    check("security: another student has no roadmap for the course", foreignMap.status() === 404);
    await page.goto(BASE + '/roadmap');
    const stolen = await postWithToken(page, '/roadmap/sections/3/quiz');
    check("security: another student cannot generate a quiz for Aylin's section", stolen.status() === 404);
    await logout(page);
    await login(page, 'elif.demir@university.edu');
    const tutor = await page.goto(BASE + '/roadmap');
    check('security: tutors cannot open the roadmap', tutor.status() === 403 || /AccessDenied|Status\/403/.test(page.url()), `${tutor.status()} ${page.url()}`);
    await logout(page);

    // ================= admin: AI usage =================
    await login(page, 'dana@peermind.ai');
    await page.goto(BASE + '/admin/ai-usage');
    check('AI usage: roadmap generator requests are logged', (await page.textContent('main')).includes('Roadmap generator'));
    await logout(page);

    // ================= phone =================
    const phone = await browser.newContext({ ...devices['iPhone 13'] });
    const mp = await phone.newPage();
    await login(mp, 'aylin.kaya@university.edu');
    const wide = [];
    for (const url of ['/roadmap', '/roadmap/1', '/roadmap/sections/3']) {
        await mp.goto(BASE + url);
        if (await mp.evaluate(() => document.documentElement.scrollWidth > window.innerWidth + 1)) wide.push(url);
    }
    await mp.goto(BASE + '/roadmap/1'); await mp.screenshot({ path: path.join(OUT, 'r-08-phone-roadmap.png'), fullPage: true });
    check('phone: roadmap pages do not scroll sideways', wide.length === 0, wide.join(', '));
    await phone.close();

    check('no browser errors', errors.length === 0, errors.join(' | '));
    await browser.close();
    const failedCount = results.filter(r => !r[0]).length;
    console.log(`\n${results.length - failedCount}/${results.length} passed`);
    process.exit(failedCount ? 1 : 0);
})().catch(e => { console.error('CRASH', e); process.exit(2); });
