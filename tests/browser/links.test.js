// Visits every page that can be reached by links, as a visitor and as each role, and checks that
// - every page opens without an error status, a JavaScript error or a broken image,
// - every form posts to an action that exists (posted WITHOUT the anti-forgery token, so nothing is
//   changed: an existing action answers 400, a missing one 404 or 405),
// - no page scrolls sideways on a phone or a tablet.
// Needs a freshly imported database (see README.md in this folder).
const { chromium, devices } = require('playwright');
const BASE = process.env.BASE_URL || 'http://localhost:5055';
const results = [];
const check = (name, ok, extra = '') => { results.push([ok, name, extra]); console.log(ok ? 'PASS' : 'FAIL', name, extra); };

const ROLES = [
    { name: 'visitor', start: ['/', '/Account/Login', '/Account/Register', '/Account/ForgotPassword'] },
    { name: 'student', email: 'aylin.kaya@university.edu', start: ['/student'] },
    { name: 'tutor', email: 'elif.demir@university.edu', start: ['/tutor'] },
    { name: 'admin', email: 'dana@peermind.ai', start: ['/admin'] }
];
const MAX_PAGES = 160;          // per role
const PER_PATTERN = 3;          // /bookings/1, /bookings/2, /bookings/3 ... are the same page: visit 3 of them

// /bookings/17?x=1 -> /bookings/N ; used to visit only a few pages of each kind
const pattern = url => new URL(url).pathname.replace(/\d+/g, 'N').toLowerCase();
const skip = href => !href.startsWith(BASE) || /\/(logout|download)/i.test(href) || /\.(pdf|png|jpg|zip)$/i.test(href);

async function login(page, email) {
    await page.goto(BASE + '/Account/Login');
    await page.fill('#Email', email); await page.fill('#Password', 'Demo@12345');
    await page.locator('.authBox button[type=submit]').click(); await page.waitForLoadState('networkidle');
}

(async () => {
    const browser = await chromium.launch(process.env.BROWSER_CHANNEL ? { channel: process.env.BROWSER_CHANNEL } : {});
    for (const role of ROLES) {
        const ctx = await browser.newContext({ viewport: { width: 1366, height: 850 } });
        const page = await ctx.newPage();
        const jsErrors = [];
        page.on('pageerror', e => jsErrors.push(`${page.url()}: ${e.message}`));
        page.on('dialog', d => d.dismiss());
        if (role.email) await login(page, role.email);

        const queue = role.start.map(p => BASE + p);
        const seen = new Set(), perPattern = {}, broken = [], badImages = [], forms = new Map(), visited = [];
        while (queue.length && visited.length < MAX_PAGES) {
            const url = queue.shift().split('#')[0];
            if (seen.has(url)) continue;
            seen.add(url);
            const key = pattern(url);
            perPattern[key] = (perPattern[key] || 0) + 1;
            if (perPattern[key] > PER_PATTERN) continue;

            const response = await page.goto(url, { waitUntil: 'networkidle' });
            visited.push(url);
            const status = response ? response.status() : 0;
            if (status >= 400 || page.url().includes('/Home/Status/') || (await page.locator('h1:has-text("Something went wrong")').count())) {
                broken.push(`${status} ${url.replace(BASE, '')}`);
                continue;
            }
            badImages.push(...await page.$$eval('img', imgs => imgs.filter(i => i.complete && i.naturalWidth === 0).map(i => i.src)));
            for (const form of await page.$$eval('form[method="post" i]', fs => fs.map(f => f.action))) {
                if (!forms.has(pattern(form))) forms.set(pattern(form), form);
            }
            for (const href of await page.$$eval('a[href]', as => as.map(a => a.href))) {
                if (!skip(href) && !seen.has(href.split('#')[0])) queue.push(href);
            }
        }

        check(`${role.name}: ${visited.length} pages open without an error`, broken.length === 0, broken.join(', '));
        check(`${role.name}: no JavaScript errors`, jsErrors.length === 0, jsErrors.join(' | '));
        check(`${role.name}: no broken images`, badImages.length === 0, badImages.join(', '));

        // every form posts to an action that exists (no token: an existing action answers 400 and changes nothing)
        const missing = [];
        for (const action of forms.values()) {
            const r = await page.request.post(action, { form: {}, maxRedirects: 0 });
            if (r.status() === 404 || r.status() === 405) missing.push(`${r.status()} ${action.replace(BASE, '')}`);
        }
        check(`${role.name}: all ${forms.size} kinds of forms post to an existing action`, missing.length === 0, missing.join(', '));

        // the same pages on a phone and a tablet: nothing may scroll sideways
        for (const device of ['iPhone 13', 'iPad Mini']) {
            const small = await browser.newContext({ ...devices[device], storageState: await ctx.storageState() });
            const sp = await small.newPage();
            const wide = [];
            for (const url of visited) {
                await sp.goto(url, { waitUntil: 'networkidle' });
                if (await sp.evaluate(() => document.documentElement.scrollWidth > window.innerWidth + 1)) wide.push(url.replace(BASE, ''));
            }
            check(`${role.name}: no page scrolls sideways on ${device === 'iPhone 13' ? 'a phone' : 'a tablet'} (${device})`, wide.length === 0, wide.join(', '));
            await small.close();
        }
        await ctx.close();
    }

    await browser.close();
    const failed = results.filter(r => !r[0]).length;
    console.log(`\n${results.length - failed}/${results.length} passed`);
    process.exit(failed ? 1 : 0);
})().catch(e => { console.error('CRASH', e); process.exit(2); });
