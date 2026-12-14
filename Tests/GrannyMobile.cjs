// Run with Playwright and Chromium installed: node Tests/GrannyMobile.cjs
// Load the real template offline, substituting only the generated Unity loader.
const { chromium } = require('playwright');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const assert = require('node:assert/strict');
const test = require('node:test');

const root = join(__dirname, '../Assets/WebGLTemplates/GrannyOnline');
const html = readFileSync(join(root, 'index.html'), 'utf8')
    .replace('{{{ LOADER_FILENAME }}}', 'loader.js')
    .replace(/\{\{\{ JSON.stringify\(.+?\) \}\}\}/g, '"test"')
    .replace(/\{\{\{ .*? \}\}\}/g, 'test');

test('phone room entry, controls for each side and rotation', async t => {
    const browser = await chromium.launch({ executablePath: process.env.CHROMIUM_PATH });
    t.after(() => browser.close());
    const page = await browser.newPage({ viewport: { width: 844, height: 390 }, hasTouch: true, isMobile: true });
    page.setDefaultTimeout(4000);
    const errors = [];
    page.on('pageerror', e => errors.push(e));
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
    const screen = (view, detail = '') => page.evaluate(([v, d]) => GrannyUI.screen(v, d), [view, detail]);
    const action = () => page.evaluate(() => GrannyUI.action());
    const pad = () => page.evaluate(() => GrannyUI.pad());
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
    await page.tap('#local');
    assert.equal(await action(), 'local');
    await screen('local');
    assert.ok(!await page.isVisible('#pad'));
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
        for (const key of [1, 2, 4, 8, 16]) {
            await page.tap('[data-key="' + key + '"]');
            assert.equal(await pad(), key);
            assert.equal(await pad(), 0);
        }
        await page.tap('[data-key="8"]');
        await page.tap('[data-key="8"]');
        await page.tap('#fire');
        assert.equal(await pad(), 8);
        assert.equal(await pad(), 8 | 16);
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
    assert.deepEqual(errors, []);
});
