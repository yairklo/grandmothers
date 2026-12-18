// Run with Playwright and Chromium installed: node Tests/Coach.cjs
// Load the real template offline, substituting only the generated Unity loader.
const { chromium, devices } = require('playwright');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const assert = require('node:assert/strict');
const test = require('node:test');

const root = join(__dirname, '../Assets/WebGLTemplates/GrannyOnline');
const bridge = ['GrannyPeer', 'GrannyBot'].map(name =>
    readFileSync(join(__dirname, '../Assets/Plugins/WebGL/' + name + '.jslib'), 'utf8')).join('\n');
const html = readFileSync(join(root, 'index.html'), 'utf8')
    .replace('{{{ LOADER_FILENAME }}}', 'loader.js')
    .replace(/\{\{\{ JSON.stringify\(.+?\) \}\}\}/g, '"test"')
    .replace(/\{\{\{ .*? \}\}\}/g, 'test');

async function loadTemplate(t, width, height) {
    const browser = await chromium.launch({ executablePath: process.env.CHROMIUM_PATH });
    t.after(() => browser.close());
    const touch = width < 1000;
    const page = await browser.newPage({
        viewport: { width, height }, hasTouch: touch, isMobile: touch,
        userAgent: touch ? devices['Pixel 5'].userAgent : undefined,
        reducedMotion: 'reduce'
    });
    page.setDefaultTimeout(4000);
    await page.clock.install();
    const base = '/';
    await page.route('**/*', route => {
        const path = new URL(route.request().url()).pathname;
        if (path === base) return route.fulfill({ body: html, contentType: 'text/html' });
        if (path === base + 'Build/loader.js') return route.fulfill({
            contentType: 'application/javascript',
            body: 'var LibraryManager = {library:{}}, mergeInto = Object.assign, UTF8ToString = s => s,\n' +
                'lengthBytesUTF8 = s => s.length, _malloc = () => [], stringToUTF8 = (s, p) => p.push(s);\n' + bridge +
                '\nwindow.showMenu = text => { LibraryManager.library.Granny_Screen("menu", text); LibraryManager.library.Granny_BotMenu(); };' +
                '\nwindow.createUnityInstance = async () => showMenu("");'
        });
        if (path.startsWith(base) && /^(coach\.(js|css)|analytics\.js|room\.(js|css)|manifest\.webmanifest|(apple-touch-icon|icon-192|icon-512|Controls|Cards|Grannies|Pickups)\.png)$/.test(path.slice(base.length)))
            return route.fulfill({ path: join(root, path.slice(base.length)) });
        return route.abort();
    });
    await page.goto('https://granny.test/');
    const screen = (view, detail = '') => page.evaluate(([v, d]) =>
        LibraryManager.library.Granny_Screen(v, d), [view, detail]);
    return { page, screen, tip: page.locator('#coach-tip') };
}

const classic = ['Tap to step', 'Watch the cars',
    'Throw when the arrow points at your rival', 'Hit = back to start'];

for (const [width, height, guest] of [[844, 390, true], [667, 375, false], [1280, 720, false]]) {
    test('First round and opt-in replay at ' + width, async t => {
        const { page, screen, tip } = await loadTemplate(t, width, height);
        const play = () => guest ? screen('play', '2,0,0,extended') : screen('local', 'play,classic');
        assert.ok(await tip.isHidden());
        await play();
        if (guest) {
            await page.locator('[data-key="1"]:visible').tap();
            assert.equal(await page.evaluate(() => LibraryManager.library.Granny_Pad(2)), 1);
        }
        const messages = guest ? [...classic, 'Grab badges for powers', 'Curses hit your rival'] : classic;
        for (const message of messages) {
            assert.ok(await tip.isVisible());
            assert.equal(await tip.textContent(), message);
            assert.ok(await tip.evaluate(el => {
                const rect = el.getBoundingClientRect();
                return getComputedStyle(el).pointerEvents === 'none' &&
                    document.elementFromPoint(innerWidth / 2, rect.top + 10) !== el &&
                    rect.bottom <= document.querySelector('#unity-canvas').getBoundingClientRect().top &&
                    el.scrollHeight <= el.clientHeight &&
                    [...document.querySelectorAll('#pad button')].every(button =>
                        button.hidden || !button.offsetWidth || button.getBoundingClientRect().top >= rect.bottom);
            }));
            await page.clock.fastForward(3500);
        }
        assert.ok(await tip.isHidden());
        await screen('menu');
        await play();
        assert.ok(await tip.isHidden());
        await page.reload();
        await play();
        assert.ok(await tip.isHidden());
        await page.evaluate(() => showMenu(''));
        await page.click('#help-menu');
        await page.getByRole('button', { name: /show tips again/i }).click();
        await page.keyboard.press('Escape');
        await play();
        assert.equal(await tip.textContent(), classic[0]);
        await screen('menu');
        await page.clock.fastForward(4000);
        assert.ok(await tip.isHidden());
        await play();
        assert.ok(await tip.isHidden());
    });
}
