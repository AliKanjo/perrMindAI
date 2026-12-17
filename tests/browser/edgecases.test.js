// Edge cases and unusual input (final version review). Checks that the application handles them
// safely and with a clear message, never with a crash ("Something went wrong") or broken page:
// - text that is too long and numbers out of range (also with the browser checks switched off, so the
//   server-side validation is tested on its own),
// - Turkish and other special characters, and HTML/script in names (must be shown as text, never run),
// - nonexistent, invalid, negative and huge ids in the address bar, and other users' pages,
// - submitting a form twice quickly,
// - an expired or cleared log-in while a form is open.
// Needs a freshly imported database (see README.md in this folder).
const { chromium } = require('playwright');
const BASE = process.env.BASE_URL || 'http://localhost:5055';
const results = [];
const check = (name, ok, extra = '') => { results.push([ok, name, extra]); console.log(ok ? 'PASS' : 'FAIL', name, extra); };

const SUBMIT = 'main button[type=submit], .authBox button[type=submit]';
const XSS = '<img src=x onerror="window.__xss=1"><script>window.__xss=1</script>';

async function login(page, email) {
    await page.context().clearCookies();
    await page.goto(BASE + '/Account/Login');
    await page.fill('#Email', email); await page.fill('#Password', 'Demo@12345');
    await page.locator('.authBox button[type=submit]').click(); await page.waitForLoadState('networkidle');
}

// switches off the browser-side checks of a form, so that only the server decides
const serverOnly = (page, selector) => page.$eval(selector, form => { form.removeAttribute('data-validate'); form.noValidate = true;
    form.querySelectorAll('[maxlength],[min],[max],[required]').forEach(i => { i.removeAttribute('maxlength'); i.removeAttribute('min'); i.removeAttribute('max'); i.removeAttribute('required'); }); });

const crashed = async page => (await page.locator('h1:has-text("Something went wrong")').count()) > 0;
const errorText = async (page, field) => (await page.locator(`[data-valmsg-for="${field}"]`).first().textContent() || '').trim();

(async () => {
    const browser = await chromium.launch(process.env.BROWSER_CHANNEL ? { channel: process.env.BROWSER_CHANNEL } : {});
    const ctx = await browser.newContext({ viewport: { width: 1366, height: 850 } });
    const page = await ctx.newPage();
    const jsErrors = [];
    page.on('pageerror', e => jsErrors.push(e.message));
    page.on('dialog', d => d.accept());

    // ---------- 1. long text and out-of-range numbers (server-side validation) ----------
    await login(page, 'aylin.kaya@university.edu');
    await page.goto(BASE + '/Account/Profile');
    const originalName = await page.inputValue('#FullName');
    await serverOnly(page, 'form[action$="/Profile"]');
    await page.fill('#FullName', 'A'.repeat(500));
    await page.locator('form[action$="/Profile"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    check('profile: a 500-character name is refused by the server with a message',
        !(await crashed(page)) && (await errorText(page, 'FullName')).includes('3 to 120'), await errorText(page, 'FullName'));
    await page.goto(BASE + '/Account/Profile');
    check('profile: the refused name was not saved', (await page.inputValue('#FullName')) === originalName);

    await serverOnly(page, 'form[action$="/Profile"]');
    await page.fill('#Phone', "0555'; DROP TABLE users;--");
    await page.locator('form[action$="/Profile"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    check('profile: letters and SQL in the phone number are refused', (await errorText(page, 'Phone')).includes('digits'), await errorText(page, 'Phone'));

    await login(page, 'elif.demir@university.edu');
    for (const [rate, label] of [['-5', 'negative'], ['500.4', 'slightly too high'], ['99999999999', 'huge'], ['abc', 'non-numeric']]) {
        await page.goto(BASE + '/tutor/profile');
        await serverOnly(page, 'form[action="/tutor/profile"]');
        await page.$eval('#HourlyRate', (i, v) => { i.type = 'text'; i.value = v; }, rate);
        await page.locator('form[action="/tutor/profile"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
        const msg = await errorText(page, 'HourlyRate');
        check(`tutor profile: a ${label} hourly rate (${rate}) is refused with a message`, !(await crashed(page)) && msg.length > 5, msg);
    }
    await page.goto(BASE + '/tutor/profile');
    await serverOnly(page, 'form[action="/tutor/profile"]');
    await page.fill('#Bio', 'x'.repeat(5000));
    await page.locator('form[action="/tutor/profile"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    check('tutor profile: a 5000-character bio is refused', (await errorText(page, 'Bio')).includes('1000'), await errorText(page, 'Bio'));

    // ---------- 2. Turkish characters, apostrophes and HTML/script in names ----------
    await login(page, 'aylin.kaya@university.edu');
    const turkish = "Çağla Öztürk-Şahin O'Neil İğdır";
    await page.goto(BASE + '/Account/Profile');
    await page.fill('#FullName', turkish);
    await page.locator('form[action$="/Profile"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    await page.goto(BASE + '/Account/Profile');
    check('profile: Turkish characters and an apostrophe are saved exactly', (await page.inputValue('#FullName')) === turkish, await page.inputValue('#FullName'));
    await page.goto(BASE + '/student');
    check('dashboard: the Turkish name is shown correctly', (await page.content()).includes('Çağla'));
    const search = await page.goto(BASE + '/tutors/search?q=' + encodeURIComponent('Işık ğüşöç %_\'";'));
    check('tutor search: Turkish and special characters in the search do not fail', search.status() === 200, String(search.status()));

    await page.goto(BASE + '/Account/Profile');
    await page.fill('#FullName', 'Aylin ' + XSS);
    await page.locator('form[action$="/Profile"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    await page.goto(BASE + '/student'); await page.waitForTimeout(300);
    check('dashboard: HTML in the own name is shown as text and not run',
        (await page.evaluate(() => window.__xss)) === undefined && (await page.locator('img[src="x"]').count()) === 0);

    // the tutor's headline is shown in the tutor search, which is drawn by JavaScript (Fetch)
    await login(page, 'elif.demir@university.edu');
    await page.goto(BASE + '/tutor/profile');
    await page.fill('#Headline', 'Databases ' + XSS.slice(0, 100));
    await page.locator('form[action="/tutor/profile"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    await login(page, 'aylin.kaya@university.edu');
    await page.goto(BASE + '/tutors', { waitUntil: 'networkidle' }); await page.waitForTimeout(500);
    check('tutor search (Fetch): HTML in a headline is shown as text and not run',
        (await page.evaluate(() => window.__xss)) === undefined && (await page.locator('img[src="x"]').count()) === 0 &&
        (await page.content()).includes('&lt;img'));

    await login(page, 'dana@peermind.ai');
    await page.goto(BASE + '/admin/users'); await page.waitForTimeout(300);
    check('admin users: HTML in a user name is shown as text and not run',
        (await page.evaluate(() => window.__xss)) === undefined && (await page.locator('img[src="x"]').count()) === 0);

    // ---------- 3. nonexistent, invalid, negative and huge ids ----------
    const tryUrls = async (role, email, urls) => {
        await login(page, email);
        for (const url of urls) {
            const response = await page.goto(BASE + url);
            const status = response ? response.status() : 0;
            // "access denied" is a redirect to the friendly page /Home/Status/403
            const refused = [403, 404].includes(status) || page.url().includes('/Home/Status/403');
            check(`${role}: ${url} answers ${page.url().includes('Status/403') ? 'access denied' : status} with a friendly page (no crash)`,
                refused && !(await crashed(page)) && (await page.locator('a[href="/"], a.btn').count()) > 0, String(status));
        }
    };
    await tryUrls('student', 'aylin.kaya@university.edu', [
        '/bookings/999999', '/bookings/abc', '/bookings/-1', '/bookings/99999999999',
        '/tutors/999999', '/quizzes/results/999999', '/quizzes/attempts/0', '/roadmap/999999', '/roadmap/sections/999999',
        '/this-page-does-not-exist', '/admin/users/1'
    ]);
    await tryUrls('admin', 'dana@peermind.ai', ['/admin/users/999999', '/admin/courses/999999/edit']);

    // ---------- 4. double submit ----------
    await page.context().clearCookies();
    await page.goto(BASE + '/Account/Register');
    const email = `double${Date.now()}@university.edu`;
    await page.fill('#FullName', 'Double Click'); await page.fill('#Email', email);
    await page.fill('#Password', 'Strong@Pass123'); await page.fill('#ConfirmPassword', 'Strong@Pass123');
    await page.check('#AcceptTerms');
    const button = page.locator('.authBox button[type=submit]');
    await button.click();
    await button.click({ force: true, noWaitAfter: true }).catch(() => {});
    await page.waitForLoadState('networkidle');
    check('register: a double click creates the account once and does not show an error', page.url().includes('VerifyEmail') && !(await crashed(page)), page.url());
    await login(page, 'dana@peermind.ai');
    await page.goto(BASE + '/admin/users?q=' + encodeURIComponent(email));
    check('register: only one account exists after the double click', (await page.locator(`text=${email}`).count()) === 1);

    // ---------- 5. expired or cleared log-in ----------
    await login(page, 'aylin.kaya@university.edu');
    await page.goto(BASE + '/Account/Profile');
    await page.context().clearCookies();               // the log-in runs out while the form is open
    await page.fill('#FullName', 'After Logout');
    await page.locator('form[action$="/Profile"] button[type=submit]').click(); await page.waitForLoadState('networkidle');
    check('expired log-in: saving a form afterwards is refused without a crash, and nothing changes',
        !(await crashed(page)) && (page.url().includes('/Account/Login') || (await page.locator('h1').first().textContent()).length > 0), page.url());
    const after = await page.goto(BASE + '/student');
    check('expired log-in: a private page sends the visitor to the log-in page and back afterwards',
        page.url().includes('/Account/Login') && page.url().includes('ReturnUrl'), page.url());
    await page.fill('#Email', 'aylin.kaya@university.edu'); await page.fill('#Password', 'Demo@12345');
    await page.locator('.authBox button[type=submit]').click(); await page.waitForLoadState('networkidle');
    check('expired log-in: after logging in again the student is back on the page they wanted', page.url().endsWith('/student'), page.url());
    await page.goto(BASE + '/Account/Profile');
    check('expired log-in: the form sent while logged out changed nothing', (await page.inputValue('#FullName')) !== 'After Logout');

    // an outside site cannot post a form for a logged-in user (anti-forgery token, NFR-04)
    const forged = await page.evaluate(async () => (await fetch('/Account/Profile', { method: 'POST',
        headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, body: 'FullName=Forged+Name' })).status);
    check('a form posted without the anti-forgery token is refused (400)', forged === 400, String(forged));

    check('no JavaScript errors on any page', jsErrors.length === 0, jsErrors.join(' | '));

    await browser.close();
    const failed = results.filter(r => !r[0]).length;
    console.log(`\n${results.length - failed}/${results.length} passed`);
    process.exit(failed ? 1 : 0);
})().catch(e => { console.error('CRASH', e); process.exit(2); });
