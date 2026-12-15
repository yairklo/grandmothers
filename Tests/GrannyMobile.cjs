// Run with Playwright and Chromium installed: node Tests/GrannyMobile.cjs
// Load the real template offline, substituting only the generated Unity loader.
const { chromium, devices } = require('playwright');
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

async function loadTemplate(t, touch, { isMobile = touch, userAgent, pointers } = {}) {
    const browser = await chromium.launch({ executablePath: process.env.CHROMIUM_PATH });
    t.after(() => browser.close());
    const page = await browser.newPage({
        viewport: { width: 844, height: 390 }, hasTouch: touch, isMobile,
        userAgent: userAgent || (isMobile ? devices['Pixel 5'].userAgent : undefined)
    });
    page.setDefaultTimeout(4000);
    const errors = [];
    page.on('pageerror', e => errors.push(e));
    t.after(() => assert.deepEqual(errors, []));
    if (pointers) await page.addInitScript(initial => {
        // Emulate a touchscreen laptop or a tablet gaining/losing a trackpad.
        // Keep the browser's real orientation and viewport queries.
        const original = window.matchMedia.bind(window);
        const queries = new Map();
        window.matchMedia = query => queries.get(query) || original(query);
        window.setPointers = ({ coarse, fine, hover }) => {
            for (const [name, matches] of [['(pointer: coarse)', coarse], ['(any-pointer: fine)', fine], ['(hover: hover)', hover]]) {
                if (!queries.has(name)) queries.set(name, new EventTarget());
                const query = queries.get(name);
                query.matches = matches;
                query.dispatchEvent(new Event('change'));
            }
        };
        window.setPointers(initial);
    }, pointers);
    await page.route('**/*', route => {
        const path = new URL(route.request().url()).pathname;
        if (path === '/online/') return route.fulfill({ body: html, contentType: 'text/html' });
        if (path === '/online/Build/loader.js') return route.fulfill({
            contentType: 'application/javascript',
            body: 'var LibraryManager = {library:{}}, mergeInto = Object.assign, UTF8ToString = s => s;\n' +
                bridge + '\nwindow.createUnityInstance = async () => GrannyUI.screen("menu", "");'
        });
        if (/^\/online\/(room\.(js|css)|manifest\.webmanifest|(apple-touch-icon|icon-192|icon-512)\.png)$/.test(path))
            return route.fulfill({ path: join(root, path.slice('/online/'.length)) });
        return route.abort();
    });
    await page.goto('https://granny.test/online/');
    const screen = (view, detail = '') => page.evaluate(([v, d]) => LibraryManager.library.Granny_Screen(v, d), [view, detail]);
    const action = () => page.evaluate(() => GrannyUI.action());
    const pad = player => page.evaluate(id => LibraryManager.library.Granny_Pad(id), Number(player));
    return { page, screen, action, pad };
}

async function checkToggle(page, enabled) {
    const toggle = page.getByRole('button', { name: 'Touch controls' });
    assert.equal(await toggle.getAttribute('aria-pressed'), String(enabled));
    // On touch screens the pressed style can outlast the tap by a few frames.
    await page.waitForFunction(() => !document.querySelector('#page-tools button:active'));
    const touch = await toggle.boundingBox();
    const fullscreen = await page.getByRole('button', { name: 'Fullscreen' }).boundingBox();
    assert.equal(fullscreen.y, touch.y);
    assert.ok(fullscreen.x >= touch.x + touch.width && fullscreen.x <= touch.x + touch.width + 8);
    const overlaps = await page.locator('#page-tools').evaluate(button => {
        const rect = button.getBoundingClientRect();
        return [...document.querySelectorAll('canvas, #game button')].some(element => {
            if (!element.getClientRects().length) return false;
            const other = element.getBoundingClientRect();
            return rect.left < other.right && rect.right > other.left &&
                   rect.top < other.bottom && rect.bottom > other.top;
        });
    });
    assert.ok(!overlaps, 'corner controls must stay outside the canvas and other buttons');
}

async function checkGutters(page, local) {
    await checkToggle(page, true);
    const { canvas, buttons, width, height } = await page.evaluate(() => ({
        canvas: document.querySelector('canvas').getBoundingClientRect().toJSON(),
        buttons: [...document.querySelectorAll('#game button')].filter(b => b.getClientRects().length).map(b => ({
            ...b.getBoundingClientRect().toJSON(),
            player: b.closest('.controls')?.dataset.player,
            direction: !!b.closest('.directions')
        })),
        width: innerWidth, height: innerHeight
    }));
    assert.ok(canvas.width > 0 && Math.abs(canvas.width * 9 / 16 - canvas.height) < .1);
    assert.ok(Math.abs(canvas.left + canvas.right - width) < .1);
    assert.ok(canvas.top >= 0 && canvas.bottom <= height);
    assert.equal(buttons.length, local ? 10 : 6); // includes Leave online
    for (const [index, button] of buttons.entries()) {
        const left = local ? button.player === '1' : button.direction;
        assert.ok(left ? button.right <= canvas.left : button.left >= canvas.right, 'button in the correct gutter');
        assert.ok(button.width >= 56 && button.height >= 56, 'touch target size');
        assert.ok(button.left >= 0 && button.right <= width && button.top >= 0 && button.bottom <= height);
        for (const other of buttons.slice(0, index))
            assert.ok(button.right <= other.left || button.left >= other.right ||
                      button.bottom <= other.top || button.top >= other.bottom, 'buttons must not overlap');
    }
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
        await checkGutters(page, false);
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
        await checkGutters(page, true);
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
        assert.equal(await page.locator('#game button:visible').count(), 0);
        await checkToggle(page, false);
    }
});

test('keyboard hides both kinds of pads immediately and touch restores them', async t => {
    const { page, screen, pad } = await loadTemplate(t, true);
    for (const local of [true, false]) {
        if (local) await screen('local', 'play');
        else await screen('play', '2,0,0');
        await page.tap('.controls:visible [data-key="8"]');
        const before = await page.locator('canvas').boundingBox();
        await page.keyboard.down('w');
        assert.ok(!await page.isVisible('#pad'));
        assert.equal(await pad(local ? 1 : 2), 0);
        await page.keyboard.up('w');
        assert.ok((await page.locator('canvas').boundingBox()).width > before.width);
        await page.touchscreen.tap(422, 195);
        await checkGutters(page, local);
    }
});

test('touchscreen laptops stay keyboard-only unless explicitly enabled', async t => {
    const { page, screen } = await loadTemplate(t, true, {
        isMobile: false,
        userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64)',
        pointers: { coarse: true, fine: true, hover: false }
    });
    assert.ok(await page.evaluate(() => navigator.maxTouchPoints > 0));
    await screen('local', 'play');
    assert.ok(!await page.isVisible('#pad'));
    await page.keyboard.press('ArrowLeft');
    await page.touchscreen.tap(422, 195);
    assert.ok(!await page.isVisible('#pad'));
    await screen('play', '1,0,0');
    await page.evaluate(() => setPointers({ coarse: true, fine: false, hover: true }));
    assert.ok(!await page.isVisible('#pad'));
    await page.evaluate(() => setPointers({ coarse: true, fine: false, hover: false }));
    assert.ok(!await page.isVisible('#pad'));
    await page.tap('#touch-toggle');
    await checkGutters(page, false);
    await page.evaluate(() => setPointers({ coarse: false, fine: true, hover: true }));
    await page.keyboard.press('w');
    await checkGutters(page, false);
    await page.reload();
    await checkToggle(page, true);
    await screen('local', 'play');
    await checkGutters(page, true);
    await page.click('#touch-toggle');
    await checkToggle(page, false);
    assert.ok(!await page.isVisible('#pad'));
});

test('phone opt-out survives reload and touch, including after changing modes', async t => {
    const { page, screen, pad } = await loadTemplate(t, true);
    await screen('local', 'play');
    await page.tap('.controls[data-player="1"] .fire');
    await page.tap('#touch-toggle');
    assert.equal(await pad(1), 0);
    await checkToggle(page, false);
    await page.reload();
    await screen('play', '2,0,0');
    await page.touchscreen.tap(422, 195);
    await checkToggle(page, false);
    assert.ok(!await page.isVisible('#pad'));
    await page.tap('#touch-toggle');
    await checkGutters(page, false);
    await page.keyboard.press('ArrowLeft');
    await checkGutters(page, false);
    await page.tap('.controls:visible .fire');
    assert.equal(await pad(2), 16);
});

test('manual control still works when storage is blocked', async t => {
    const { page, screen } = await loadTemplate(t, false);
    await page.addInitScript(() => Object.defineProperty(window, 'localStorage', {
        get() { throw new DOMException('Storage disabled', 'SecurityError'); }
    }));
    await page.reload();
    await page.click('#touch-toggle');
    await screen('local', 'play');
    await checkGutters(page, true);
    await page.click('#touch-toggle');
    await checkToggle(page, false);
});

test('mobile UA fallback, tablet and short landscape layouts, and portrait during play', async t => {
    const { page, screen } = await loadTemplate(t, true, {
        userAgent: 'Mozilla/5.0 (iPad; CPU OS 17_0 like Mac OS X) Mobile/15E148',
        pointers: { coarse: false, fine: false, hover: false }
    });
    for (const [width, height] of [[1024, 768], [568, 248], [932, 430], [1280, 480]]) {
        await page.setViewportSize({ width, height });
        await screen('menu');
        await checkToggle(page, true);
        await screen('local', 'play');
        await checkGutters(page, true);
        await screen('play', '2,0,0');
        await checkGutters(page, false);
    }
    await page.setViewportSize({ width: 390, height: 844 });
    await page.waitForSelector('#rotate');
    await page.waitForSelector('#pad', { state: 'hidden' });
    await page.setViewportSize({ width: 844, height: 390 });
    await page.waitForSelector('#pad');
    await checkGutters(page, false);
});

async function checkFullscreen(page, active) {
    await page.waitForSelector(`#fullscreen-toggle[aria-pressed="${active}"]`);
    assert.equal(await page.isVisible('#fullscreen-toggle .expand'), !active);
    assert.equal(await page.isVisible('#fullscreen-toggle .collapse'), active);
    const root = await page.evaluate(() => (document.fullscreenElement || document.webkitFullscreenElement)?.tagName);
    assert.equal(root, active ? 'HTML' : undefined);
}

test('desktop fullscreen follows browser exit and keeps keyboard play', async t => {
    const { page, screen } = await loadTemplate(t, false);
    await screen('local', 'play');
    await checkFullscreen(page, false);
    await page.click('#fullscreen-toggle');
    await checkFullscreen(page, true);
    await checkToggle(page, false);
    assert.ok(!await page.isVisible('#pad'));
    await page.evaluate(() => document.exitFullscreen());
    await checkFullscreen(page, false);
    await checkToggle(page, false);
});

test('phone fullscreen keeps both layouts usable even if orientation locking is denied', async t => {
    const { page, screen, pad } = await loadTemplate(t, true);
    await page.evaluate(() => {
        window.orientationCalls = [];
        window.screen.orientation.lock = async mode => {
            window.orientationCalls.push(mode);
            throw new Error('Lock unavailable');
        };
        window.screen.orientation.unlock = () => window.orientationCalls.push('unlock');
    });
    await screen('local', 'play');
    await page.tap('#fullscreen-toggle');
    await checkFullscreen(page, true);
    await page.setViewportSize({ width: 932, height: 430 });
    await checkGutters(page, true);
    await page.tap('.controls[data-player="1"] [data-key="4"]');
    assert.equal(await pad(1), 4);
    await screen('play', '2,0,0');
    await checkGutters(page, false);
    await page.tap('.controls:visible .fire');
    assert.equal(await pad(2), 16);
    await page.tap('#fullscreen-toggle');
    await checkFullscreen(page, false);
    await page.setViewportSize({ width: 844, height: 390 });
    await checkGutters(page, false);
    assert.deepEqual(await page.evaluate(() => window.orientationCalls), ['landscape', 'unlock']);
});

test('WebKit-prefixed fullscreen entry, change and exit', async t => {
    const { page, screen } = await loadTemplate(t, false);
    await page.addInitScript(() => {
        Element.prototype.requestFullscreen = undefined;
        Document.prototype.exitFullscreen = undefined;
        let active = null;
        Object.defineProperty(document, 'webkitFullscreenElement', { get: () => active });
        Element.prototype.webkitRequestFullscreen = function () {
            active = this;
            document.dispatchEvent(new Event('webkitfullscreenchange'));
        };
        document.webkitExitFullscreen = () => {
            active = null;
            document.dispatchEvent(new Event('webkitfullscreenchange'));
        };
    });
    await page.reload();
    await screen('play', '1,0,0');
    await page.click('#fullscreen-toggle');
    await checkFullscreen(page, true);
    await page.click('#fullscreen-toggle');
    await checkFullscreen(page, false);
});

test('iPhone fallback and home-screen assets resolve under the hosted subdirectory', async t => {
    const { page } = await loadTemplate(t, true, { userAgent: devices['iPhone 13'].userAgent });
    await page.addInitScript(() => {
        Element.prototype.requestFullscreen = undefined;
        Element.prototype.webkitRequestFullscreen = undefined;
    });
    await page.reload();
    await page.tap('#fullscreen-toggle');
    assert.match(await page.innerText('#fullscreen-hint'), /Share.*Add to Home Screen/);
    await checkFullscreen(page, false);
    const manifest = await page.evaluate(async () => {
        const url = document.querySelector('link[rel="manifest"]').href;
        const data = await (await fetch(url)).json();
        const apple = document.querySelector('link[rel="apple-touch-icon"]');
        const sizes = [];
        for (const icon of [...data.icons, { src: apple.href }]) {
            const image = new Image();
            image.src = new URL(icon.src, url);
            await image.decode();
            sizes.push([image.naturalWidth, image.naturalHeight]);
        }
        return { data, sizes, start: new URL(data.start_url, url).pathname, scope: new URL(data.scope, url).pathname };
    });
    assert.equal(manifest.data.name, 'Granny Crossing');
    assert.equal(manifest.data.display, 'fullscreen');
    assert.equal(manifest.data.orientation, 'landscape');
    assert.equal(manifest.start, '/online/');
    assert.equal(manifest.scope, '/online/');
    assert.deepEqual(manifest.sizes, [[192, 192], [512, 512], [180, 180]]);
    assert.equal(await page.getAttribute('meta[name="apple-mobile-web-app-capable"]', 'content'), 'yes');
});

test('team rooms: mode menu, lobby side picks, mid-game picker, HUD and the winning team', async t => {
    const { page, screen, action, pad } = await loadTemplate(t, true);
    const team = info => page.evaluate(i => LibraryManager.library.Granny_Team(JSON.stringify(i)),
        { mode: 'choose', code: 'HG7UE2', picks: [], host: false, ready: true, winner: 0, ...info });
    const visible = selector => page.locator(selector).filter({ visible: true }).count();
    await page.tap('#team-open');
    assert.ok(await page.isVisible('#team-menu') && !await page.isVisible('#menu'));
    await page.tap('#team-back');
    assert.ok(await page.isVisible('#menu') && !await page.isVisible('#team-menu'));
    await page.tap('#team-open');
    await page.tap('#team-choose');
    assert.equal(await action(), 'team:choose');
    await page.tap('#team-random');
    assert.equal(await action(), 'team:random');

    // Host lobby: Start waits for both sides.
    await screen('title', '1,0,0');
    assert.ok(!await page.isVisible('#team-menu'));
    await team({ you: 0, mask: 1, picks: [2], host: true, ready: false });
    const lobby = await page.innerText('#teams');
    assert.match(lobby, /HG7UE2/);
    assert.match(lobby, /Purple 1\/4/i);
    assert.match(lobby, /Yellow 0\/4/i);
    assert.match(lobby, /both teams/i);
    assert.ok(await page.isDisabled('#advance'));
    await page.tap('#advance', { force: true });
    assert.equal(await action(), null);
    await page.getByRole('button', { name: 'Join Yellow' }).tap();
    assert.equal(await action(), 'pick:2');
    await team({ you: 1, mask: 3, host: true });
    assert.ok(!await page.isDisabled('#advance'));
    assert.match(await page.textContent('#advance'), /Start.*Y1 Yellow/);
    await page.tap('#advance');
    assert.equal(await action(), 'start');

    // A guest joining mid-round without a side: picker, no pad, no Continue.
    await screen('play', '0,0,0');
    await team({ you: -1, mask: 3, picks: [1, 2] });
    assert.ok(!await page.isVisible('#pad'));
    assert.match(await page.innerText('#teams'), /Pick a side/i);
    await page.getByRole('button', { name: 'Join Purple' }).tap();
    assert.equal(await action(), 'pick:1');

    // Seated: the side's own pad and a HUD without buttons.
    await screen('play', '1,0,0');
    await team({ you: 2, mask: 7 });
    assert.equal(await page.getAttribute('#teams', 'class'), 'hud');
    assert.match(await page.innerText('#teams'), /Purple 2.*You: P2 Purple.*1 Yellow/is);
    await checkGutters(page, false);
    await page.tap('.controls:visible [data-key="1"]');
    assert.equal(await pad(1), 1);

    // End of round: the winning team, Continue for the host only.
    await screen('win', '1,2,1');
    await team({ you: 2, mask: 7, winner: 2 });
    assert.match(await page.innerText('#teams'), /Yellow team wins/i);
    assert.match(await page.innerText('#teams'), /Waiting for the host/i);
    assert.equal(await visible('#advance'), 0);
    await team({ you: 0, mask: 7, winner: 1, host: true });
    assert.match(await page.textContent('#advance'), /Purple 2 - 1 Yellow/);

    // Leaving drops the team state; free-for-all screens never show it.
    await screen('menu');
    assert.ok(!await page.isVisible('#teams'));
    await screen('title', '2,0,0');
    assert.ok(!await page.isVisible('#teams'));
    assert.match(await page.textContent('#advance'), /P2  Yellow/);
});
