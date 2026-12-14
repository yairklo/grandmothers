// Run with Playwright and Chromium installed: node Tests/GrannyMobile.cjs
// Load the real template offline, substituting only the generated Unity loader.
const { chromium } = require('playwright');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const assert = require('node:assert/strict');
const test = require('node:test');

const root = join(__dirname, '../Assets/WebGLTemplates/GrannyOnline');
const bridge = readFileSync(join(__dirname, '../Assets/Plugins/WebGL/GrannyPeer.jslib'), 'utf8');
const html = readFileSync(join(root, 'index.html'), 'utf8')
    .replace('{{{ LOADER_FILENAME }}}', 'loader.js')
    .replace(/\{\{\{ JSON.stringify\(.+?\) \}\}\}/g, '"test"')
    .replace(/\{\{\{ .*? \}\}\}/g, 'test');

async function loadTemplate(t, touch) {
    const browser = await chromium.launch({ executablePath: process.env.CHROMIUM_PATH });
    t.after(() => browser.close());
    const page = await browser.newPage({ viewport: { width: 844, height: 390 }, hasTouch: touch, isMobile: touch });
    page.setDefaultTimeout(4000);
    const errors = [];
    page.on('pageerror', e => errors.push(e));
    t.after(() => assert.deepEqual(errors, []));
    await page.route('**/*', route => {
        const path = new URL(route.request().url()).pathname;
        if (path === '/online/') return route.fulfill({ body: html, contentType: 'text/html' });
        if (path === '/online/Build/loader.js') return route.fulfill({
            contentType: 'application/javascript',
            body: 'window.createUnityInstance = async () => GrannyUI.screen("menu", "");'
        });
        if (path === '/online/room.js' || path === '/online/room.css')
            return route.fulfill({ path: join(root, path.slice('/online/'.length)) });
        return route.abort();
    });
    await page.goto('https://granny.test/online/');
    await page.addScriptTag({ content: 'var LibraryManager = {library:{}}, mergeInto = Object.assign, UTF8ToString = s => s;\n' + bridge });
    const screen = (view, detail = '') => page.evaluate(([v, d]) => LibraryManager.library.Granny_Screen(v, d), [view, detail]);
    const action = () => page.evaluate(() => GrannyUI.action());
    const pad = player => page.evaluate(id => LibraryManager.library.Granny_Pad(id), Number(player));
    return { page, screen, action, pad };
}

test('phone room entry, controls for each side and rotation', async t => {
    const { page, screen, action, pad } = await loadTemplate(t, true);
    await page.tap('#code');
    await page.keyboard.type('hg7ue2x');
    assert.equal(await page.inputValue('#code'), 'HG7UE2');
    await page.tap('#join');
    assert.equal(await action(), 'join:HG7UE2');
    await screen('waiting', 'HG7UE2');
    assert.match(await page.textContent('#status'), /HG7UE2/);
    await page.tap('#cancel');
    assert.equal(await action(), 'leave');
    await screen('menu', 'Room not found');
    assert.ok(await page.isVisible('#notice'));
    await screen('menu');
    await page.tap('#create');
    assert.equal(await action(), 'create');
    for (const role of ['1', '2']) {
        const info = role + ',3,2';
        await screen('title', info);
        await page.tap('#advance');
        assert.equal(await action(), 'start');
        await screen('play', info);
        assert.equal(await page.getAttribute('#game', 'data-player'), role);
        assert.equal(await page.locator('[data-key]:visible').count(), 5);
        const group = page.locator('.controls:visible');
        assert.equal(await group.getAttribute('data-player'), role);
        assert.equal((await group.boundingBox()).width, 844);
        for (const key of [1, 2, 4, 8, 16]) {
            await group.locator('[data-key="' + key + '"]').tap();
            assert.equal(await pad(3 - role), 0);
            assert.equal(await pad(role), key);
            assert.equal(await pad(role), 0);
        }
        await group.locator('[data-key="8"]').tap();
        await group.locator('[data-key="8"]').tap();
        await group.locator('.fire').tap();
        assert.equal(await pad(role), 8);
        assert.equal(await pad(role), 8 | 16);
        await screen('win', info);
        assert.match(await page.textContent('#advance'), /3 - 2/);
        await page.tap('#advance');
        assert.equal(await action(), 'restart');
    }
    await page.setViewportSize({ width: 390, height: 844 });
    await page.waitForSelector('#rotate');
    await page.setViewportSize({ width: 844, height: 390 });
    await page.waitForSelector('#rotate', { state: 'hidden' });
    await page.tap('#leave');
    assert.equal(await action(), 'leave');
});

test('local phone controls move and throw independently with four fingers down', async t => {
    const { page, screen, action, pad } = await loadTemplate(t, true);
    await page.tap('#local');
    assert.equal(await action(), 'local');
    await screen('local', 'title');
    assert.ok(!await page.isVisible('#pad'));
    await page.tap('#advance');
    assert.equal(await action(), 'start');
    await screen('local', 'play');
    assert.ok(!await page.isVisible('#leave'));
    assert.equal(await page.locator('[data-key]:visible').count(), 10);
    const key = (player, bit) => page.locator(`.controls[data-player="${player}"] [data-key="${bit}"]`);
    const session = await page.context().newCDPSession(page);
    for (const [width, height] of [[844, 390], [568, 320]]) {
        await page.setViewportSize({ width, height });
        const touchPoints = [];
        for (const player of [1, 2]) {
            for (const bit of [1, 2, 4, 8, 16]) {
                const rect = await key(player, bit).boundingBox();
                assert.ok(rect.x >= (player - 1) * width / 2 && rect.x + rect.width <= player * width / 2);
                assert.ok(rect.y >= 0 && rect.y + rect.height <= height);
                if (bit === 16 || bit === (player === 1 ? 4 : 8))
                    touchPoints.push({ x: rect.x + rect.width / 2, y: rect.y + rect.height / 2, id: touchPoints.length });
            }
        }
        await session.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints });
        assert.equal(await pad(2), 8 | 16);
        assert.equal(await pad(1), 4 | 16);
        assert.equal(await pad(1), 0);
        assert.equal(await pad(2), 0);
        await session.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
    }
    await key(1, 1).tap();
    await key(2, 16).tap();
    assert.equal(await pad(1), 1);
    assert.equal(await pad(2), 16);
    await key(2, 2).tap();
    await screen('local', 'win');
    assert.equal(await pad(2), 0);
    assert.ok(!await page.isVisible('#pad'));
    await page.tap('#advance');
    assert.equal(await action(), 'restart');
});

test('desktop local play keeps the keyboard-only screens', async t => {
    const { page, screen } = await loadTemplate(t, false);
    for (const phase of ['title', 'play', 'win']) {
        await screen('local', phase);
        assert.equal(await page.locator('button:visible').count(), 0);
    }
});
