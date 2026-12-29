// Run with Playwright and Chromium installed: node Tests/GrannyMobile.cjs
// Load the real template offline, substituting only the generated Unity loader.
const { chromium, devices } = require('playwright');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const assert = require('node:assert/strict');
const test = require('node:test');

const root = join(__dirname, '../Assets/WebGLTemplates/GrannyOnline');
const bridge = ['GrannyPeer', 'GrannyBot', 'GrannyAudio'].map(name =>
    readFileSync(join(__dirname, '../Assets/Plugins/WebGL/' + name + '.jslib'), 'utf8')).join('\n');
const html = readFileSync(join(root, 'index.html'), 'utf8')
    .replace('{{{ LOADER_FILENAME }}}', 'loader.js')
    .replace(/\{\{\{ JSON.stringify\(.+?\) \}\}\}/g, '"test"')
    .replace(/\{\{\{ .*? \}\}\}/g, 'test');

async function loadTemplate(t, touch, { isMobile = touch, userAgent, pointers, url = 'https://granny.test/online/', initScript } = {}) {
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
    if (initScript) await page.addInitScript(initScript);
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
    const base = new URL(url).pathname.replace(/[^/]*$/, '');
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
        if (path.startsWith(base) && /^(analytics\.js|room\.(js|css)|manifest\.webmanifest|(apple-touch-icon|icon-192|icon-512|Controls|Cards|Grannies|Pickups)\.png)$/.test(path.slice(base.length)))
            return route.fulfill({ path: join(root, path.slice(base.length)) });
        return route.abort();
    });
    await page.goto(url);
    const screen = (view, detail = '') => page.evaluate(([v, d]) => LibraryManager.library.Granny_Screen(v, d), [view, detail]);
    // As in OnlineGame.Update: the page's command, then the vs Bot choice.
    const action = () => page.evaluate(() => GrannyUI.action());
    const bot = () => page.evaluate(() => (LibraryManager.library.Granny_BotAction() || [null])[0]);
    const pad = player => page.evaluate(id => LibraryManager.library.Granny_Pad(id), Number(player));
    return { page, screen, action, bot, pad };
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
            leave: b.id === 'leave',
            direction: !!b.closest('.directions')
        })),
        width: innerWidth, height: innerHeight
    }));
    assert.ok(canvas.width > 0 && Math.abs(canvas.width * 9 / 16 - canvas.height) < .1);
    assert.ok(Math.abs(canvas.left + canvas.right - width) < .1);
    assert.ok(canvas.top >= 0 && canvas.bottom <= height);
    assert.equal(buttons.length, local ? 11 : 6); // includes Leave
    for (const [index, button] of buttons.entries()) {
        const left = local ? button.player === '1' : button.direction;
        assert.ok(left ? button.right <= canvas.left : button.left >= canvas.right, 'button in the correct gutter');
        // The stacked pads of a shared phone leave a lower strip for Leave.
        const size = local && button.leave ? 44 : 56;
        assert.ok(button.width >= size && button.height >= size, 'touch target size');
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
    await page.tap('[data-mode="online"]');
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
    assert.ok(await page.evaluate(() => {
        const box = document.getElementById('page-tools').getBoundingClientRect();
        return !!document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2).closest('#rotate');
    }), 'the rotate screen covers the display controls');
    await page.setViewportSize({ width: 844, height: 390 });
    await page.waitForSelector('#rotate', { state: 'hidden' });
    await page.tap('#leave');
    assert.equal(await action(), 'leave');
});

test('local phone controls move and throw independently with four fingers down', async t => {
    const { page, screen, action, pad } = await loadTemplate(t, true);
    await page.tap('[data-mode="local"]');
    await page.tap('#local');
    assert.equal(await action(), 'local');
    await screen('local', 'title');
    assert.ok(!await page.isVisible('#pad'));
    await page.tap('#advance');
    assert.equal(await action(), 'start');
    await screen('local', 'play');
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
        // The "?" for How to play belongs to the screen before a round.
        assert.deepEqual(await page.locator('#game button:not(.picker button):visible').allInnerTexts(),
            phase === 'title' ? ['LEAVE', '?'] : ['LEAVE']);
        if (phase === 'play') await checkToggle(page, false);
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
    // Chromium refuses setViewportSize while fullscreen: it resizes the window too.
    const session = await page.context().newCDPSession(page);
    await session.send('Emulation.setDeviceMetricsOverride', {
        width: 932, height: 430, deviceScaleFactor: 1, mobile: true,
        screenOrientation: { type: 'landscapePrimary', angle: 90 }
    });
    await page.waitForFunction(() => innerWidth === 932 && innerHeight === 430);
    await checkFullscreen(page, true);
    await checkGutters(page, true);
    await page.tap('.controls[data-player="1"] [data-key="4"]');
    assert.equal(await pad(1), 4);
    await screen('play', '2,0,0');
    await checkGutters(page, false);
    await page.tap('.controls:visible .fire');
    assert.equal(await pad(2), 16);
    await page.tap('#fullscreen-toggle');
    await checkFullscreen(page, false);
    await session.send('Emulation.clearDeviceMetricsOverride');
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
    await page.tap('[data-mode="teams"]');
    await page.tap('#team-choose');
    assert.equal(await action(), 'team:choose:medium');
    await page.tap('#team-random');
    assert.equal(await action(), 'team:random:medium');

    // Host lobby: Start waits for both sides.
    await screen('title', '1,0,0');
    assert.ok(!await page.isVisible('#menu'));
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

const steps = ['local', 'bot', 'online', 'teams'];
const step = page => page.getAttribute('#menu', 'data-step');
const open = (page, mode) => page.click(`[data-mode="${mode}"]`);
const pickRules = (page, value) => page.locator('#rules label', { has: page.locator(`[value="${value}"]`) }).click();

async function checkRules(page, value) {
    assert.ok(await page.isVisible('#rules'));
    assert.equal(await page.isChecked(`#rules [value="${value}"]`), true);
    assert.equal(await page.isEnabled('#rules [value="extended"]'), true);
}

test('start menu: every mode and ruleset sends its command', async t => {
    const { page, screen, action, bot } = await loadTemplate(t, true);
    const starts = [
        ['local', '#local', 'local', action],
        ...['easy', 'medium', 'hard'].map(level => ['bot', `[data-bot="${level}"]`, 'bot:' + level, bot]),
        ['online', '#create', 'create', action],
        // The last bot level goes along, for the bots of the lobby.
        ...['random', 'choose', 'solo'].map(kind => ['teams', '#team-' + kind, `team:${kind}:hard`, action])
    ];
    for (const [ruleset, suffix] of [['classic', ''], ['extended', '+x']]) {
        for (const [mode, button, command, read] of starts) {
            await open(page, mode);
            await pickRules(page, ruleset);
            await checkRules(page, ruleset);
            assert.equal(await action(), null, 'picking the rules must not start anything');
            await page.tap(button);
            if (read === bot) assert.equal(await action(), null, 'the bot choice has its own channel');
            assert.equal(await read(), command + suffix);
            assert.equal(await read(), null, 'a command is sent once');
            await screen('menu');
            assert.equal(await step(page), 'home');
        }
        // Guests follow the host: a code never carries a ruleset.
        for (const mode of [null, 'online', 'teams']) {
            if (mode) await open(page, mode);
            assert.match(await page.innerText('#join-note'), /host picks the rules/i);
            await page.fill('#code', 'hg7ue2');
            await page.tap('#join');
            assert.equal(await action(), 'join:HG7UE2');
            await screen('menu');
        }
    }
    // A choice Unity never collected does not survive into the next menu.
    await open(page, 'bot');
    await page.tap('[data-bot="easy"]');
    await page.evaluate(() => showMenu(''));
    assert.equal(await bot(), null);
});

test('rooms: the waiting, title and lobby screens name the rules of the room', async t => {
    const { page, screen } = await loadTemplate(t, true);
    const tag = page.locator('#room-rules');
    const team = info => page.evaluate(i => LibraryManager.library.Granny_Team(JSON.stringify(i)),
        { mode: 'random', code: 'HG7UE2', picks: [], you: 1, mask: 3, host: false, ready: true, winner: 0, ...info });
    for (const [rules, text] of [['classic', /^Classic rules$/i], ['extended', /^Extended rules$/i]]) {
        await screen('waiting', ''); // a guest, or a host without a code yet
        assert.match(await page.textContent('#status'), /^Connecting/);
        assert.ok(!await tag.isVisible());
        await screen('waiting', 'HG7UE2,' + rules);
        assert.equal(await page.textContent('#status'), 'Room code  HG7UE2');
        assert.match(await tag.innerText(), text);
        for (const role of ['1', '2']) {
            await screen('title', role + ',3,2,' + rules);
            assert.match(await tag.innerText(), text);
            const [start, box] = [await page.locator('#advance').boundingBox(), await tag.boundingBox()];
            assert.ok(box.y >= start.y + start.height, 'the rules stay clear of Start');
            await screen('play', role + ',3,2,' + rules);
            assert.ok(!await tag.isVisible());
            await screen('win', role + ',3,2,' + rules);
            assert.ok(!await tag.isVisible());
            assert.equal(await page.textContent('#advance'), 'P1 3 - 2 P2  /  Continue');
        }
        // One device: only Extended needs saying, Classic has its own title drawing.
        await screen('local', 'title,' + rules + ',0,duel');
        assert.equal(await tag.isVisible(), rules === 'extended');
        await screen('local', 'play,' + rules + ',0,duel');
        assert.ok(!await tag.isVisible());
        // A team room says it in its own panel: in the lobby, and to a newcomer without a side.
        await screen('title', '2,0,0,' + rules);
        await team({ rules });
        assert.ok(!await tag.isVisible());
        assert.match(await page.innerText('#teams .rules'), text);
        await screen('play', '0,0,0,' + rules);
        await team({ rules, you: -1, picks: [1] });
        assert.match(await page.innerText('#teams .rules'), text);
        await screen('play', '2,0,0,' + rules);
        await team({ rules });
        assert.equal(await page.locator('#teams .rules').count(), 0);
        await screen('menu');
        assert.ok(!await tag.isVisible());
    }
    // Not for a round on this device.
    await screen('local', 'title');
    assert.ok(!await tag.isVisible());
    await screen('title', '1,0,0'); // vs Bot
    assert.ok(!await tag.isVisible());
});

test('start menu: touch sizes, no overlaps and room for the title and grannies', async t => {
    const { page, screen } = await loadTemplate(t, true);
    for (const [width, height] of [[844, 390], [667, 375], [932, 430], [568, 320], [1280, 720], [1920, 1080]]) {
        await page.setViewportSize({ width, height });
        for (const mode of ['home', ...steps]) {
            await screen('menu');
            if (mode !== 'home') await open(page, mode);
            const where = `${mode} at ${width}x${height}`;
            const { board, targets, texts, title, tools, spills } = await page.evaluate(() => {
                const rect = element => element.getBoundingClientRect().toJSON();
                const shown = selector => [...document.querySelectorAll(selector)].filter(e => e.getClientRects().length);
                return {
                    board: rect(document.querySelector('canvas')),
                    targets: shown('#menu button, #menu input').map(e => ({ name: e.id || e.value || e.textContent, ...rect(e) })),
                    texts: shown('#join-form label').map(rect),
                    title: shown('#menu-title > *').map(rect),
                    tools: shown('#page-tools button').map(rect),
                    spills: shown('#menu button, #menu input, #rules label > span, #bot-side label > span, .band')
                        .filter(e => e.scrollWidth > e.clientWidth + 1 || e.scrollHeight > e.clientHeight + 1)
                        .map(e => e.id || e.className || e.textContent.trim())
                };
            });
            assert.deepEqual(spills, [], 'text must fit: ' + where);
            // Every step has How to play: a button at home, a "?" beside the rules.
            assert.equal(targets.length, { home: 7, local: 5, bot: 9, online: 7, teams: 9 }[mode], where);
            const y = part => board.top + board.height * part;
            const x = part => board.left + board.width * part;
            for (const [index, target] of targets.entries()) {
                assert.ok(target.width >= 44 && target.height >= 44, `${target.name} is too small: ${where}`);
                assert.ok(target.left >= board.left && target.right <= board.right && target.bottom <= board.bottom, where);
                // Unity draws the title down to 27% of the canvas and the grannies from 44% to 78%.
                assert.ok(target.top >= y(.275), `${target.name} covers the title: ${where}`);
                assert.ok(height < 375 || target.bottom <= y(.445) || target.top >= y(.78), `${target.name} covers a granny: ${where}`);
                for (const other of [...targets.slice(0, index), ...texts, ...title, ...tools])
                    assert.ok(target.right <= other.left + .1 || target.left >= other.right - .1 ||
                              target.bottom <= other.top + .1 || target.top >= other.bottom - .1,
                        `${target.name} overlaps: ${where}`);
            }
            for (const line of title)
                assert.ok(line.left >= x(.4) && line.right <= x(.6), 'the mode name stays between the grannies: ' + where);
            assert.ok(!await page.isVisible('#leave'));
        }
    }
    await page.setViewportSize({ width: 390, height: 844 });
    await page.waitForSelector('#rotate');
});

test('start menu: keyboard only, with Escape and Back returning to the chosen mode', async t => {
    const { page, action, bot, screen } = await loadTemplate(t, false);
    const focused = () => page.evaluate(() => {
        const e = document.activeElement;
        return e.id || e.dataset.mode || e.dataset.bot || e.value || e.dataset.help;
    });
    const press = async (...keys) => { for (const key of keys) await page.keyboard.press(key); };
    for (const mode of steps) {
        await press('Tab');
        assert.equal(await focused(), mode);
    }
    await press('Tab');
    assert.equal(await focused(), 'help-menu');
    await press('Tab');
    assert.equal(await focused(), 'code');
    await press('Shift+Tab', 'Shift+Tab', 'Shift+Tab', 'Shift+Tab', 'Enter');
    assert.equal(await step(page), 'bot');
    assert.equal(await focused(), 'medium');
    const ring = selector => page.evaluate(s => getComputedStyle(document.querySelector(s)).outlineStyle, selector);
    assert.equal(await ring('[data-bot="medium"]'), 'solid', 'the focus is visible');
    await press('Shift+Tab', 'Shift+Tab');
    assert.equal(await focused(), 'purple');
    assert.equal(await ring('#bot-side input:checked + span'), 'solid');
    await press('Shift+Tab');
    assert.equal(await focused(), 'rules', 'How to play, beside the rules');
    await press('Shift+Tab');
    assert.equal(await focused(), 'classic');
    assert.equal(await ring('#rules input:checked + span'), 'solid');
    await press('ArrowRight');
    await checkRules(page, 'extended');
    await press('Enter');
    assert.equal(await action(), null, 'Enter on the rules starts nothing');
    await press('Escape');
    assert.equal(await step(page), 'home');
    assert.equal(await focused(), 'bot');
    await press('Escape');
    assert.equal(await step(page), 'home');

    // Holding Enter opens the step but does not start the game.
    await page.keyboard.down('Enter');
    await page.keyboard.down('Enter');
    await page.keyboard.up('Enter');
    assert.equal(await step(page), 'bot');
    assert.equal(await bot(), null);
    await press('Tab', 'Enter');
    assert.equal(await bot(), 'bot:hard+x');

    await screen('menu');
    for (const mode of steps) {
        await open(page, mode);
        await page.click('#menu-back');
        assert.equal(await step(page), 'home');
        assert.equal(await focused(), mode);
        assert.equal(await page.locator('#menu [data-mode]:visible').count(), 4);
    }
    // Escape belongs to the menu only while it is open.
    await open(page, 'teams');
    await screen('title', '1,0,0');
    await press('Escape');
    assert.ok(!await page.isVisible('#menu'));
    assert.equal(await step(page), 'teams');

    // Roles and names for screen readers.
    await screen('menu');
    await page.getByRole('group', { name: 'Game mode' }).getByRole('button', { name: /Teams/ }).click();
    await page.getByRole('group', { name: 'Teams' }).getByRole('button', { name: /Random teams/ }).waitFor();
    await page.getByRole('group', { name: 'Rules' }).getByRole('radio', { name: /Extended.*Power-ups/ }).waitFor();
    await page.getByRole('textbox', { name: 'Room code' }).waitFor();
});

test('start menu: remembers the ruleset and bot level, and ignores unknown values', async t => {
    const { page, bot } = await loadTemplate(t, true);
    const level = () => page.getAttribute('[data-bot].yellow', 'data-bot');
    await open(page, 'bot');
    await checkRules(page, 'classic');
    assert.equal(await level(), 'medium');
    await pickRules(page, 'extended');
    await page.tap('[data-bot="hard"]');
    assert.equal(await bot(), 'bot:hard+x');
    await page.reload();
    await open(page, 'local');
    await checkRules(page, 'extended');
    await page.tap('#menu-back');
    await open(page, 'bot');
    assert.equal(await level(), 'hard');
    await page.evaluate(() => {
        localStorage.setItem('granny-crossing.rules', 'chaos');
        localStorage.setItem('granny-crossing.bot-level', '"]');
    });
    await page.reload();
    await open(page, 'bot');
    await checkRules(page, 'classic');
    assert.equal(await level(), 'medium');
});

test('vs Bot: either side can be yours, and the screens follow it', async t => {
    const { page, screen, action, bot, pad } = await loadTemplate(t, true);
    const side = name => page.locator('#bot-side label', { has: page.locator(`[value="${name}"]`) }).tap();
    const chosen = () => page.locator('#bot-side input:checked').inputValue();
    await open(page, 'bot');
    assert.equal(await chosen(), 'purple');
    await side('yellow');
    assert.equal(await bot(), null, 'picking a side starts nothing');
    for (const [ruleset, suffix] of [['classic', ''], ['extended', '+x']]) for (const level of ['easy', 'medium', 'hard']) {
        await pickRules(page, ruleset);
        await page.tap(`[data-bot="${level}"]`);
        assert.equal(await bot(), 'bot:' + level + ':2' + suffix);
        assert.equal(await action(), null);
    }
    await page.reload();
    await open(page, 'bot');
    assert.equal(await chosen(), 'yellow', 'remembered');
    await side('purple');
    await page.tap('[data-bot="easy"]');
    assert.equal(await bot(), 'bot:easy+x');
    await page.evaluate(() => localStorage.setItem('granny-crossing.bot-side', 'green'));
    await page.reload();
    await open(page, 'bot');
    assert.equal(await chosen(), 'purple');
    await page.getByRole('group', { name: 'Your side' }).getByRole('radio', { name: /Yellow/ }).waitFor();

    const outcome = () => page.textContent('#outcome');
    for (const [you, mine, its, keys] of [['1', 'Purple', 'Yellow', /WASD.*G to throw/], ['2', 'Yellow', 'Purple', /Arrows.*L to throw/]]) {
        const other = String(3 - you);
        await screen('title', you + ',0,0,extended,0,bot');
        assert.equal(await outcome(), `You: ${mine} • Bot: ${its}`);
        await page.tap('#touch-toggle');
        assert.match(await page.textContent('#controls-help'), keys);
        await page.tap('#touch-toggle');
        await screen('play', you + ',0,0,extended,0,bot');
        await checkGutters(page, false);
        await page.tap('.controls:visible .fire');
        assert.deepEqual([await pad(you), await pad(other)], [16, 0]);
        await screen('win', `${you},1,0,extended,${you},bot`);
        assert.equal(await outcome(), `You won • ${mine} wins`);
        await screen('win', `${you},1,0,extended,${other},bot`);
        assert.equal(await outcome(), `You lost • Bot (${its}) wins`);
    }
});

test('start menu: choices last for the page when storage is blocked', async t => {
    const { page, screen, bot } = await loadTemplate(t, true);
    await page.addInitScript(() => Object.defineProperty(window, 'localStorage', {
        get() { throw new DOMException('Storage disabled', 'SecurityError'); }
    }));
    await page.reload();
    await open(page, 'bot');
    await checkRules(page, 'classic');
    await pickRules(page, 'extended');
    await page.tap('[data-bot="easy"]');
    assert.equal(await bot(), 'bot:easy+x');
    await screen('menu');
    await open(page, 'bot');
    await checkRules(page, 'extended');
    assert.equal(await page.getAttribute('[data-bot].yellow', 'data-bot'), 'easy');
});

test('start menu: links open a step or fill in the code once and never start a game', async t => {
    const { page, screen, action, bot } = await loadTemplate(t, true);
    for (const [query, expected, room] of [
        ['?mode=online', 'online', ''], ['?mode=teams', 'teams', ''], ['?mode=bot', 'bot', ''],
        ['?join=HG7UE2', 'home', 'HG7UE2'], ['?join=hg7ue2', 'home', 'HG7UE2'],
        ['?mode=teams&join=HG7UE2', 'teams', 'HG7UE2'], ['?mode=bot&join=HG7UE2', 'home', 'HG7UE2'],
        ['?mode=home', 'home', ''], ['?mode=constructor', 'home', ''], ['?mode=', 'home', ''],
        ['?join=HG7UE', 'home', ''], ['?join=HG7UE2X', 'home', ''], ['?join=HG7-E2', 'home', ''],
        ['?join=%3Cb%3EAB%0A', 'home', '']
    ]) {
        await page.goto('https://granny.test/online/' + query);
        assert.equal(await step(page), expected, query);
        assert.equal(await page.inputValue('#code'), room, query);
        assert.equal(await action(), null, query);
        assert.equal(await bot(), null, query);
        assert.ok(!await page.isVisible('#notice'), query);
    }
    await page.goto('https://granny.test/online/?mode=online&join=HG7UE2');
    await page.tap('#join');
    assert.equal(await action(), 'join:HG7UE2');
    await screen('menu', 'Room not found');
    assert.equal(await step(page), 'home', 'a link is followed only once');
    assert.equal(await page.inputValue('#code'), '');
});

test('the code field stays above the on-screen keyboard and Join works from there', async t => {
    const { page, action } = await loadTemplate(t, true);
    await page.addInitScript(() => {
        // Chromium cannot show a keyboard here: shrink the visual viewport as one would.
        const viewport = new EventTarget();
        Object.assign(viewport, { height: innerHeight, offsetTop: 0 });
        Object.defineProperty(window, 'visualViewport', { value: viewport });
        window.keyboard = height => {
            viewport.height = innerHeight - height;
            viewport.dispatchEvent(new Event('resize'));
        };
    });
    for (const [width, height] of [[844, 390], [667, 375]]) {
        for (const mode of [null, 'online', 'teams']) {
            await page.setViewportSize({ width, height });
            await page.reload();
            if (mode) await open(page, mode);
            const before = await page.locator('#game').boundingBox();
            await page.tap('#code');
            await page.evaluate(() => keyboard(230));
            for (const selector of ['#code', '#join']) {
                const box = await page.locator(selector).boundingBox();
                assert.ok(box.y >= 0 && box.y + box.height <= height - 230, selector + ' is hidden by the keyboard');
            }
            assert.ok(!await page.isVisible('#page-tools'));
            await page.keyboard.type('hg7');
            await page.tap('#join');
            assert.ok(await page.isVisible('#notice'));
            assert.equal(await page.evaluate(() => document.activeElement.id), 'code');
            await page.keyboard.type('ue2');
            await page.tap('#join');
            assert.equal(await action(), 'join:HG7UE2');
            await page.evaluate(() => keyboard(0));
            assert.ok(await page.isVisible('#page-tools'));
            assert.deepEqual(await page.locator('#game').boundingBox(), before);
        }
    }
});

test('local play has Leave on every screen, clear of the pads, the drawing and the canvas corners', async t => {
    for (const touch of [true, false]) {
        const { page, screen, action } = await loadTemplate(t, touch);
        for (const [width, height] of [[844, 390], [667, 375], [932, 430], [568, 320], [568, 316], [568, 248], [1280, 720], [1920, 1080]]) {
            await page.setViewportSize({ width, height });
            for (const phase of ['title', 'play', 'win']) {
                await screen('local', phase);
                const where = `${phase} at ${width}x${height}, ${touch ? 'pads' : 'keyboard'}`;
                const { canvas, leave, others } = await page.evaluate(() => {
                    const rect = element => element.getBoundingClientRect().toJSON();
                    return {
                        canvas: rect(document.querySelector('canvas')),
                        leave: rect(document.getElementById('leave')),
                        others: [...document.querySelectorAll('button:not(#leave)')].filter(b => b.getClientRects().length).map(rect)
                    };
                });
                const apart = other => leave.right <= other.left || leave.left >= other.right ||
                    leave.bottom <= other.top || leave.top >= other.bottom;
                assert.ok(leave.width > 0 && leave.left >= 0 && leave.top >= 0 && leave.right <= width && leave.bottom <= height, where);
                for (const other of others) assert.ok(apart(other), 'Leave overlaps a button: ' + where);
                if (phase === 'play') {
                    assert.equal(others.length, touch ? 13 : 3, where); // pads, and touch, fullscreen and music
                    // Extended draws each player's powers in the corners of the canvas.
                    assert.ok(apart(canvas), 'Leave covers the playfield: ' + where);
                } else {
                    // The title and win drawings start 17% down the canvas.
                    assert.ok(leave.top >= canvas.top && leave.bottom <= canvas.top + canvas.height * .17, where);
                }
                if (touch && height >= 316 && (phase === 'play' || height >= 375))
                    assert.ok(leave.width >= 44 && leave.height >= 44, 'Leave is too small: ' + where);
                await page.click('#leave');
                assert.equal(await action(), 'leave', where);
                assert.equal(await action(), null, 'Leave must not start or continue a round: ' + where);
            }
        }
        await screen('menu');
        assert.ok(!await page.isVisible('#leave'));
    }
});

test('Extended shows this round, independent of cumulative lead, and clears on replay', async t => {
    const { page, screen } = await loadTemplate(t, true);
    const result = page.locator('#outcome');
    await screen('title', '1,0,0,extended,0,bot');
    for (const [view, detail, expected] of [
        ['win', '1,4,1,extended,2,bot', 'You lost • Bot (Yellow) wins'],
        ['win', '2,4,1,extended,2,duel', 'You won • Yellow wins'],
        ['win', '1,4,1,extended,2,team', 'Your team lost • Yellow wins'],
        ['win', '0,4,1,extended,1,team', 'Purple wins'],
        ['local', 'win,extended,2,duel', 'Yellow wins']
    ]) {
        await screen(view, detail);
        assert.equal(await result.textContent(), expected);
        assert.equal(await result.isVisible(), true);
        await screen('play', '1,4,1,extended,0,duel');
        assert.equal(await result.isVisible(), false);
    }
    await screen('win', '1,4,1,classic');
    assert.equal(await result.isVisible(), false);
});

test('Extended assets load, motion follows the device and team roles agree with the outcome', async t => {
    const { page, screen } = await loadTemplate(t, true);
    for (const name of ['Cards', 'Controls']) {
        const file = name + '.png';
        assert.deepEqual(readFileSync(join(root, file)), readFileSync(join(root, '../../Resources/Art/Crossing', file)));
        await page.evaluate(async src => { const img = new Image(); img.src = src; await img.decode(); }, file);
    }
    await screen('title', '1,0,0,extended,0,bot');
    assert.equal(await page.locator('#motion').count(), 0);
    for (const on of [true, false]) {
        await page.emulateMedia({ reducedMotion: on ? 'reduce' : 'no-preference' });
        assert.equal(await page.evaluate(() => GrannyUI.reducedMotion()), on);
    }
    for (const you of [0, 1, 2, -1]) {
        await screen('win', (you < 0 ? 0 : 1 + you % 2) + ',4,2,extended,1,team');
        await page.evaluate(you => GrannyUI.team(JSON.stringify({
            rules: 'extended', mode: 'random', mask: 7, you, host: you === 0, winner: 1, picks: []
        })), you);
        const result = await page.textContent('#outcome');
        assert.equal(result, you < 0 ? 'Purple wins' : 'Your team ' + (you === 1 ? 'lost' : 'won') + ' • Purple wins');
        assert.equal(await page.isVisible('#advance'), you === 0);
        assert.match(await page.textContent('#teams h2'), /Purple 4 .* 2 Yellow/);
    }
    await screen('menu');
    assert.equal(await page.isVisible('#round-card'), false);
});

test('Extended illustrated lobby keeps the live code, side picks and host start usable', async t => {
    const { page, screen, action } = await loadTemplate(t, true);
    for (const host of [false, true]) {
        await screen('title', (host ? '1' : '0') + ',0,0,extended,0,team');
        await page.evaluate(host => GrannyUI.team(JSON.stringify({
            rules: 'extended', mode: 'choose', mask: host ? 255 : 31, you: host ? 0 : -1,
            host, ready: true, winner: 0, picks: host ? [] : [2], code: 'HG7UE2'
        })), host);
        assert.equal(await page.textContent('#teams h2'), 'Room HG7UE2');
        assert.equal(await page.locator('#teams li').count(), host ? 8 : 5);
        await page.click(host ? '#advance' : '#teams button');
        assert.equal(await action(), host ? 'start' : 'pick:2');
    }
});

test('Current touch duel reserves the illustrated Start target and restores keyboard instructions', async t => {
    const { page, screen } = await loadTemplate(t, true);
    await screen('title', '2,0,0,extended,0,duel');
    const board = await page.locator('#game.touch-card').boundingBox();
    const start = await page.locator('#advance').boundingBox();
    assert.ok(start.y > board.y + .75 * board.height && start.y + start.height <= board.y + board.height);
    await page.click('#touch-toggle');
    assert.equal(await page.locator('#game.touch-card').count(), 0);
    assert.match(await page.innerText('#controls-help'), /arrows.*L to throw/i);
    const tag = await page.locator('#room-rules').boundingBox();
    const button = await page.locator('#advance').boundingBox();
    assert.ok(tag.y >= button.y + button.height);
});

test('Extended pads show four different arrows, each on its own key', async t => {
    const { page, screen } = await loadTemplate(t, true);
    await screen('play', '1,0,0,extended,0,bot');
    await page.waitForFunction(() => !document.getElementById('pad').hidden);
    // Controls.png holds up, right, down and left in one row, 48 of its 256 pixels apart.
    const cells = await page.$$eval('.controls[data-player="1"] .directions button', buttons => Object.fromEntries(
        buttons.map(b => [b.dataset.key, Math.round(parseFloat(getComputedStyle(b).backgroundPositionX) / (48 / 208 * 100))])));
    assert.deepEqual(cells, { 1: 0, 4: 1, 2: 2, 8: 3 });
});

const names = ['Shoshana', 'Zelda', 'Rosa', 'Pnina', 'Mazal', 'Tzipora'];
const wish = (page, seat) => page.evaluate(s => GrannyUI.character(s), seat);
const plays = (page, ...list) => page.evaluate(l => GrannyUI.characters(l),
    [...list, ...Array(8).fill(-1)].slice(0, 8).join(','));
const picker = (page, side) => page.locator(`#game > .picker[data-side="${side}"]`);
const arrow = (page, side, step) => picker(page, side).locator(`[data-step="${step}"]`);
const called = (page, side) => picker(page, side).locator('strong').textContent();
const setTeam = (page, info) => page.evaluate(i => LibraryManager.library.Granny_Team(JSON.stringify(i)),
    { mode: 'random', rules: 'classic', code: 'HG7UE2', picks: [], you: 0, mask: 3, host: false, ready: true, winner: 0, ...info });
const thumb = (page, who) => page.locator('#team-picker button').nth(who);
// The title screen of every mode, as OnlineGame sends it.
const titles = {
    classic: { local: ['local', 'title'], bot: ['title', '1,0,0'], bot2: ['title', '2,0,0'], host: ['title', '1,0,0,classic'], guest: ['title', '2,0,0,classic'] },
    extended: {
        local: ['local', 'title,extended,0,duel'], bot: ['title', '1,0,0,extended,0,bot'], bot2: ['title', '2,0,0,extended,0,bot'],
        host: ['title', '1,0,0,extended,0,duel'], guest: ['title', '2,0,0,extended,0,duel']
    }
};
const onRight = mode => mode === 'guest' || mode === 'bot2'; // this device's player is yellow
// Everything that reaches the page as Unity would hear it: loaded after room.js, on the window.
const listen = page => page.evaluate(() => {
    window.heard = [];
    for (const type of ['keydown', 'keypress', 'keyup']) {
        window.addEventListener(type, e => heard.push(type + ' ' + e.key), true);
        document.addEventListener(type, e => heard.push(type + ' ' + e.key), true);
    }
    for (const type of ['mousedown', 'pointerdown', 'touchstart', 'click'])
        document.addEventListener(type, () => heard.push(type));
});
const heard = page => page.evaluate(() => heard.splice(0));
const focusedOn = page => page.evaluate(() => document.activeElement.id || document.activeElement.dataset.step ||
    document.activeElement.getAttribute('aria-label'));

test('pickers: wishes follow the arrows, stay on the device and ignore unknown values', async t => {
    const { page, screen, action, bot } = await loadTemplate(t, true);
    assert.deepEqual([await wish(page, 0), await wish(page, 1)], [0, 0]);
    await screen(...titles.classic.local);
    for (const who of [1, 2, 3, 4, 5, 0, 1]) {
        await arrow(page, 1, 1).tap();
        assert.equal(await wish(page, 0), who);
        assert.equal(await called(page, 1), names[who]);
    }
    await arrow(page, 2, -1).tap();
    assert.deepEqual([await wish(page, 0), await wish(page, 1)], [1, 5]);
    assert.equal(await called(page, 2), 'Tzipora');
    const stored = key => page.evaluate(k => localStorage.getItem('granny-crossing.' + k), key);
    assert.deepEqual([await stored('character-1'), await stored('character-2')], ['1', '5']);
    await page.reload();
    assert.deepEqual([await wish(page, 0), await wish(page, 1)], [1, 5]);
    // Every other mode uses this device's own player.
    await screen(...titles.extended.guest);
    assert.equal(await called(page, 2), 'Zelda');
    await arrow(page, 2, 1).tap();
    assert.deepEqual([await wish(page, 0), await wish(page, 1)], [2, 5]);
    assert.equal(await action(), null);
    assert.equal(await bot(), null);
    for (const value of ['6', '-1', '2.0', '', 'null', '__proto__']) {
        await page.evaluate(v => localStorage.setItem('granny-crossing.character-1', v), value);
        await page.reload();
        assert.deepEqual([await wish(page, 0), await wish(page, 1)], [0, 5], value);
    }
    // Without storage the choice lasts for the page.
    await page.addInitScript(() => Object.defineProperty(window, 'localStorage', {
        get() { throw new DOMException('Storage disabled', 'SecurityError'); }
    }));
    await page.reload();
    await screen(...titles.classic.bot);
    await arrow(page, 1, -1).tap();
    await screen('menu');
    assert.equal(await wish(page, 0), 5);
});

test('pickers: on the title of every mode, on the right side, and nowhere else', async t => {
    const { page, screen } = await loadTemplate(t, true);
    const { deepEqual } = assert;
    // For each side: a picker, a label with a name, or nothing.
    const shown = async () => {
        const result = [];
        for (const side of [1, 2]) result.push(!await picker(page, side).isVisible() ? '' :
            (await arrow(page, side, 1).isVisible() ? 'pick ' : '') + await called(page, side));
        return result;
    };
    const powers = () => page.locator('#game > .picker small:visible').allTextContents();
    for (const [rules, modes] of Object.entries(titles)) {
        const extended = rules === 'extended';
        for (const [mode, title] of Object.entries(modes)) {
            await screen('menu');
            deepEqual(await shown(), ['', ''], 'the start menu has no pickers');
            await screen(...title);
            const before = mode === 'local' ? ['pick Shoshana', 'pick Shoshana'] : onRight(mode) ? ['', 'pick Shoshana'] : ['pick Shoshana', ''];
            deepEqual(await shown(), before, mode + ' before Unity answers');
            await plays(page, ...(onRight(mode) ? [3, 0] : mode === 'local' ? [0, 0] : [0, 2]));
            const after = { local: before, bot: ['pick Shoshana', 'pick Bot: Rosa'], bot2: ['pick Bot: Pnina', 'pick Shoshana'],
                host: ['pick Shoshana', 'Rival: Rosa'], guest: ['Rival: Pnina', 'pick Shoshana'] }[mode];
            deepEqual(await shown(), after, mode);
            const power = 'Good pickups last 50% longer', random = extended ? 'Random every round' : 'Random';
            deepEqual((await powers()).sort(), [...(extended ? Array(mode === 'local' ? 2 : 1).fill(power) : []),
                ...(mode.startsWith('bot') ? [random] : [])], 'Classic characters are only looks');
            // The round, its end, and back to the title with the same choices.
            for (const view of ['play', 'win']) {
                const detail = title[1].replace('title', view).replace('extended,0', 'extended,' + (view === 'win' ? 1 : 0));
                await screen(title[0] === 'local' ? 'local' : view, detail);
                deepEqual(await shown(), ['', ''], mode + ' ' + view);
            }
            await screen(...title);
            deepEqual(await shown(), after, mode + ', next round');
        }
        await screen('waiting', 'HG7UE2,' + rules);
        deepEqual(await shown(), ['', '']);
        await screen(...modes.host);
        deepEqual(await shown(), ['pick Shoshana', ''], 'the last opponent is forgotten');

        // Teams: one picker, in the lobby panel, once you have a side.
        const tail = extended ? ',extended,0,team' : ',classic';
        const lobby = page.locator('#team-picker');
        await screen('title', '0,0,0' + tail);
        await setTeam(page, { rules, you: -1, picks: [1, 2] });
        deepEqual(await shown(), ['', '']);
        assert.ok(!await lobby.isVisible());
        await screen('title', '2,0,0' + tail);
        await setTeam(page, { rules, you: 1 });
        deepEqual(await shown(), ['', '']);
        assert.ok(await lobby.isVisible());
        assert.equal(await lobby.locator('small').isVisible(), extended);
        for (const [view, winner] of [['play', 0], ['win', 2]]) {
            await screen(view, '2,0,1' + tail);
            await setTeam(page, { rules, you: 1, winner });
            assert.ok(!await lobby.isVisible(), view);
        }
    }
});

test('team lobby: six grannies, the taken ones stay taken, and the host has the last word', async t => {
    const { page, screen, action } = await loadTemplate(t, true);
    const state = () => page.locator('#team-picker button').evaluateAll(all => all.map(b =>
        b.getAttribute('aria-checked') === 'true' ? 'me' : b.getAttribute('aria-disabled') === 'true' ? 'taken' : 'free').join(' '));
    const chosen = () => page.locator('#team-picker strong').textContent();
    await screen('title', '1,0,0,classic');
    await setTeam(page, { you: 2, mask: 31 });
    assert.equal(await state(), 'me free free free free free', 'the own wish until Unity answers');
    // Mates of slot 2 are 0 and 4. Yellow's Zelda doesn't matter.
    await plays(page, 4, 1, 0, 1, 5);
    assert.equal(await state(), 'me free free free taken taken');
    const rows = await page.locator('#teams li').allTextContents();
    assert.deepEqual(rows, ['P1 Mazal', 'P2 Shoshana (you)', 'P3 Tzipora', 'Y1 Zelda', 'Y2 Zelda']);
    assert.equal(await page.locator('#teams li .portrait').count(), 5);
    await page.getByRole('radio', { name: 'Mazal, taken' }).tap({ force: true });
    assert.equal(await wish(page, 0), 0, 'a taken granny cannot be picked');
    await thumb(page, 1).tap();
    assert.equal(await wish(page, 0), 1);
    assert.equal(await state(), 'free me free free taken taken', 'shown at once');
    await plays(page, 4, 1, 1, 1, 5);
    assert.equal(await state(), 'free me free free taken taken');

    // A mate was faster: the host refuses, the wish is remembered.
    await thumb(page, 2).tap();
    await plays(page, 2, 1, 1, 1, 5);
    assert.equal(await state(), 'free me taken free free taken');
    assert.equal(await chosen(), 'Zelda');
    assert.match(await page.locator('#teams li.you').textContent(), /Zelda/);
    assert.equal(await wish(page, 0), 2);
    await plays(page, 0, 1, 2, 1, 5);
    assert.equal(await chosen(), 'Rosa');
    // An answer that never comes: back to what Unity said last.
    await thumb(page, 3).tap();
    assert.equal(await chosen(), 'Pnina');
    await page.waitForFunction(() => document.querySelector('#team-picker strong').textContent === 'Rosa');

    // The keyboard skips the taken ones and keeps the focus when Unity answers.
    await listen(page);
    await thumb(page, 2).focus();
    await page.keyboard.press('ArrowLeft');
    assert.equal(await wish(page, 0), 1);
    await page.keyboard.press('ArrowLeft');
    assert.equal(await wish(page, 0), 4, 'past Shoshana and Tzipora');
    await plays(page, 0, 1, 4, 1, 5);
    assert.equal(await focusedOn(page), 'Mazal');
    await page.keyboard.press('ArrowRight');
    assert.equal(await wish(page, 0), 1);
    assert.deepEqual(await heard(page), []);
    assert.equal(await action(), null);
});

test('pickers: a press or a key in them never reaches the game', async t => {
    for (const touch of [true, false]) {
        const { page, screen, action, bot } = await loadTemplate(t, touch);
        const { deepEqual, equal } = assert;
        for (const rules of ['classic', 'extended']) for (const [mode, title] of Object.entries(titles[rules])) {
            const where = `${rules} ${mode} ${touch ? 'touch' : 'mouse'}`;
            await screen('menu');
            await screen(...title);
            await plays(page, 2, 3);
            await page.evaluate(() => document.getElementById('unity-canvas').focus());
            await listen(page);
            const side = onRight(mode) ? 2 : 1;
            const first = await wish(page, 0);
            // The whole box: the arrows, the portrait, the name, and the opponent's label.
            for (const part of [`[data-side="${side}"] [data-step="1"]`, `[data-side="${side}"] .portrait`,
                `[data-side="${side}"] strong`, `[data-side="${3 - side}"] .portrait`])
                await page[touch ? 'tap' : 'click']('#game > .picker' + part, { force: true });
            equal(await wish(page, 0), (first + 2) % 6, where);
            deepEqual(await heard(page), [], where);
            equal(await focusedOn(page), 'unity-canvas', 'the keyboard stays with the game: ' + where);

            // Tab leads there. Arrows change the granny, Enter and Space press, all without Unity.
            const own = await wish(page, 0);
            const inOwn = () => page.evaluate(s => !!document.activeElement.closest(`.picker[data-side="${s}"]`), side);
            while (!await inOwn()) await page.keyboard.press('Tab');
            await page.keyboard.press('ArrowRight');
            await page.keyboard.press('ArrowDown');
            await page.keyboard.press('ArrowLeft');
            equal(await wish(page, 0), (own + 1) % 6, where);
            await arrow(page, side, 1).focus();
            await page.keyboard.press('Enter');
            await page.keyboard.press('Space');
            equal(await wish(page, 0), (own + 3) % 6, where);
            for (const key of ['w', 'g', 'l', 'x']) await page.keyboard.press(key);
            deepEqual(await heard(page), [], where);
            equal(await action(), null);
            equal(await bot(), null);

            // Escape gives the keyboard back, and a key held meanwhile stays out of the game.
            await page.keyboard.down('Escape');
            equal(await focusedOn(page), 'unity-canvas');
            await page.keyboard.down('Escape');
            await page.keyboard.up('Escape');
            deepEqual(await heard(page), [], where);
            await page.keyboard.press('ArrowUp');
            assert.ok((await heard(page)).includes('keydown ArrowUp'), 'the game has its keys again: ' + where);
            equal(await wish(page, 0), (own + 3) % 6);

            // The round starts while the focus is here: the canvas gets it.
            await page.keyboard.down('w');
            await arrow(page, side, 1).focus();
            await page.keyboard.up('w');
            assert.ok((await heard(page)).includes('keyup w'), 'a key the game saw going down also comes up');
            await screen(title[0] === 'local' ? 'local' : 'play', title[1].replace('title', 'play'));
            equal(await focusedOn(page), 'unity-canvas');
            for (const key of ['Tab', 'Enter', 'ArrowLeft']) {
                await page.evaluate(() => document.getElementById('unity-canvas').focus());
                await page.keyboard.press(key);
                assert.ok((await heard(page)).includes('keydown ' + key), key + ' in a round: ' + where);
            }
        }
    }
});

test('pickers: touch sizes, and nothing overlaps at any size', async t => {
    const sizes = [[844, 390], [667, 375], [932, 430], [1180, 820], [1280, 720], [568, 320], [568, 248]];
    for (const touch of [true, false]) {
        const { page, screen } = await loadTemplate(t, touch);
        for (const [width, height] of sizes) {
            await page.setViewportSize({ width, height });
            for (const rules of ['classic', 'extended']) for (const mode of ['local', 'bot', 'bot2', 'host', 'guest', 'team']) {
                await screen('menu');
                if (mode === 'team') {
                    await screen('title', '1,0,0' + (rules === 'extended' ? ',extended,0,team' : ',classic'));
                    await setTeam(page, { rules, mode: 'choose', host: true, you: 4, mask: 63, picks: [1, 2] });
                    await plays(page, 0, 5, 3, 0, 1, 2);
                } else {
                    await screen(...titles[rules][mode]);
                    await plays(page, 3, 3);
                    // Pnina has the longest power.
                    while (await wish(page, 0) !== 3) await arrow(page, onRight(mode) ? 2 : 1, 1).click();
                }
                const where = `${rules} ${mode} at ${width}x${height}, ${touch ? 'touch' : 'keyboard'}`;
                const { board, buttons, others } = await page.evaluate(() => {
                    const rect = e => ({ name: e.id || e.className || e.textContent, ...e.getBoundingClientRect().toJSON() });
                    const all = selector => [...document.querySelectorAll(selector)].filter(e =>
                        e.getClientRects().length && getComputedStyle(e).clipPath !== 'inset(50%)').map(rect);
                    // The line boxes of the words, not their wide blocks.
                    const words = [...document.querySelectorAll('#outcome, #power-help, #controls-help, .picker small, #teams h2, #teams li')]
                        .filter(e => e.getClientRects().length && getComputedStyle(e).clipPath !== 'inset(50%)').map(e => {
                            const range = document.createRange();
                            range.selectNodeContents(e.matches('li') ? e.lastChild : e);
                            return { name: e.id || e.textContent, ...range.getBoundingClientRect().toJSON() };
                        }).filter(r => r.width);
                    return { board: rect(document.querySelector('canvas')), buttons: all('.picker button'),
                        others: [...all('#advance, #leave, #room-rules, .side button, #page-tools button, .picker strong'), ...words] };
                });
                assert.equal(buttons.length, { local: 4, bot: 4, bot2: 4, team: 6 }[mode] || 2, where);
                const everything = [...buttons, ...others];
                const least = height > 330 ? 44 : 25; // a very short window shrinks them
                for (const [index, box] of everything.entries()) {
                    if (buttons.includes(box))
                        assert.ok(box.width >= least && box.height >= least, `${box.width}x${box.height} is too small: ${where}`);
                    if (box.width && !/touch-toggle|fullscreen|music-toggle/.test(box.name) && height > 330)
                        assert.ok(box.left >= board.left - .5 && box.right <= board.right + .5 && box.bottom <= board.bottom + .5,
                            `${box.name} leaves the board: ${where}`);
                    for (const other of everything.slice(0, index))
                        assert.ok(box.right <= other.left + 1 || box.left >= other.right - 1 ||
                                  box.bottom <= other.top + 1 || box.top >= other.bottom - 1,
                            `${box.name} and ${other.name} overlap: ${where}`);
                }
            }
        }
        // No pads beside them, and in a round no pickers beside the pads.
        await page.setViewportSize({ width: 844, height: 390 });
        await screen(...titles.extended.local);
        assert.ok(!await page.isVisible('#pad'));
        await screen('local', 'play,extended,0,duel');
        assert.equal(await page.locator('.picker:visible').count(), 0);
        assert.equal(await page.isVisible('#pad'), touch);
    }
});

test('pickers: portraits load, stand still on request and have names for screen readers', async t => {
    const { page, screen } = await loadTemplate(t, true);
    const size = await page.evaluate(async () => {
        const img = new Image();
        img.src = 'Grannies.png';
        await img.decode();
        return [img.naturalWidth, img.naturalHeight];
    });
    assert.deepEqual(size, [6 * 48, 2 * 48]);
    await screen(...titles.extended.local);
    const motion = () => picker(page, 1).evaluate(e => getComputedStyle(e).animationName);
    assert.equal(await motion(), 'picker');
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.waitForSelector('#game.still');
    assert.equal(await motion(), 'none');
    for (const side of ['Purple', 'Yellow']) {
        const group = page.getByRole('group', { name: side + ': choose your granny' });
        await group.getByRole('button', { name: 'Next granny' }).waitFor();
        await group.getByRole('button', { name: 'Previous granny' }).waitFor();
    }
    // Purple faces right in the upper row, yellow left in the lower one. One column per granny.
    const cell = side => picker(page, side).locator('.portrait').evaluate(e => getComputedStyle(e).backgroundPosition.split(',')[0]);
    await arrow(page, 1, -1).tap();
    assert.deepEqual([await cell(1), await cell(2)], ['100% 0%', '0% 100%']);
    await screen('title', '2,0,0,classic');
    await setTeam(page, { you: 1 });
    const group = page.getByRole('radiogroup', { name: 'Choose your granny' });
    await group.getByRole('radio', { name: 'Tzipora', checked: true }).waitFor();
    assert.equal(await group.getByRole('radio').count(), 6);
});

test('win portraits follow the confirmed cast, side and occupied team slots', async t => {
    const { page, screen } = await loadTemplate(t, true);
    const names = () => page.locator('.winners .portrait:visible').evaluateAll(nodes =>
        nodes.map(node => node.getAttribute('aria-label')));
    await screen('local', 'win,classic,1,duel');
    await page.evaluate(() => GrannyUI.characters('4,2,1,-1,5,3,0,-1'));
    assert.deepEqual(await names(), ['Purple Mazal']);
    for (const mode of ['bot', 'duel']) {
        await screen('win', '1,0,1,extended,2,' + mode);
        assert.deepEqual(await names(), ['Yellow Rosa']);
    }
    await screen('win', '1,1,0,extended,1,team');
    await page.evaluate(() => GrannyUI.team(JSON.stringify({
        mode: 'random', rules: 'extended', you: 0, picks: [], mask: 119, winner: 1, host: true, ready: true
    })));
    assert.deepEqual(await names(), ['Purple Mazal', 'Purple Zelda', 'Purple Tzipora', 'Purple Shoshana']);
    await screen('menu');
    assert.deepEqual(await names(), []);
});

const stored = (page, key) => page.evaluate(k => localStorage.getItem('granny-crossing.' + k), key);

test('vs Bot: the bot has her own picker, with Random first, and the choice stays on the device', async t => {
    const { page, screen, action, bot } = await loadTemplate(t, true);
    const small = side => picker(page, side).locator('small').filter({ visible: true }).allTextContents();
    for (const rules of ['classic', 'extended']) for (const [mode, side] of [['bot', 2], ['bot2', 1]]) {
        const extended = rules === 'extended';
        await page.evaluate(() => localStorage.clear());
        await page.reload();
        await screen(...titles[rules][mode]);
        assert.equal(await wish(page, 1), -1, 'random unless somebody chose');
        await plays(page, 1, 1);
        assert.equal(await called(page, side), 'Bot: Zelda', 'the one Unity rolled');
        assert.deepEqual(await small(side), [extended ? 'Random every round' : 'Random']);
        for (const who of [0, 1, 2, 3, 4, 5]) {
            await arrow(page, side, 1).tap();
            assert.equal(await wish(page, 1), who);
            assert.equal(await called(page, side), 'Bot: ' + names[who], 'shown before Unity answers');
            assert.equal(await stored(page, 'bot-character'), String(who));
            assert.equal((await small(side)).length, extended ? 1 : 0, 'Classic has names only');
        }
        await arrow(page, side, 1).tap();
        assert.deepEqual([await wish(page, 1), await stored(page, 'bot-character')], [-1, 'random']);
        await arrow(page, side, -1).tap();
        await picker(page, side).locator('.portrait').tap();
        await arrow(page, side, -1).tap();
        assert.equal(await wish(page, 1), 5);
        // Yours is untouched, and only yours has your side's colour.
        assert.equal(await wish(page, 0), 0);
        assert.equal(await called(page, 3 - side), 'Shoshana');
        const colour = which => arrow(page, which, 1).evaluate(e => getComputedStyle(e).backgroundColor);
        assert.equal(await colour(side), 'rgb(255, 255, 255)');
        assert.notEqual(await colour(3 - side), 'rgb(255, 255, 255)');
        await page.getByRole('group', { name: ": choose the bot's granny" }).getByRole('button', { name: 'Next granny' }).waitFor();
        // Through the round and the next title.
        for (const view of ['play', 'win', 'title']) {
            await screen(view, titles[rules][mode][1]);
            assert.equal(await wish(page, 1), 5, view);
            assert.equal(await picker(page, side).isVisible(), view === 'title');
        }
        await page.reload();
        await screen(...titles[rules][mode]);
        assert.equal(await wish(page, 1), 5, 'remembered');
        assert.equal(await action(), null);
        assert.equal(await bot(), null);
    }
    // Everywhere else seat 1 is still the second player of a local game.
    await screen('menu');
    assert.equal(await wish(page, 1), 0);
    await screen(...titles.classic.local);
    await arrow(page, 2, 1).tap();
    assert.deepEqual([await wish(page, 1), await stored(page, 'bot-character')], [1, '5']);
    await screen(...titles.extended.host);
    assert.equal(await wish(page, 1), 1);
    for (const value of ['6', '-1', '', 'null', 'Random']) {
        await page.evaluate(v => localStorage.setItem('granny-crossing.bot-character', v), value);
        await page.reload();
        await screen(...titles.classic.bot);
        assert.equal(await wish(page, 1), -1, value);
    }
});

// A lobby as Unity sends it with bots: the title of a team game, then its state.
const full = '0,1,2,5,3,4,1,0';
const lobby = async (page, screen, rules, info, list = full) => {
    const seat = info.you < 0 ? 0 : 1 + (info.you || 0) % 2;
    await screen('title', seat + ',0,0' + (rules === 'extended' ? ',extended,0,team' : ',classic'));
    await setTeam(page, { rules, mode: 'choose', host: true, mask: 255, bots: 254, level: 'medium', solo: false, ...info });
    await plays(page, ...list.split(','));
};
const bots = page => page.locator('#teams .bots');
const row = (page, slot) => page.locator('#teams li').filter({ hasText: (slot % 2 ? 'Y' : 'P') + (Math.floor(slot / 2) + 1) });
const all = async action => { const list = []; for (let next; (next = await action()) !== null;) list.push(next); return list; };

test('team menu: playing with bots needs no room and uses the last bot level', async t => {
    const { page, action, bot } = await loadTemplate(t, true);
    for (const [level, command] of [[null, 'team:solo:medium'], ['easy', 'team:solo:easy'], ['"]', 'team:solo:medium']]) {
        if (level) await page.evaluate(v => localStorage.setItem('granny-crossing.bot-level', v), level);
        await page.reload();
        await open(page, 'teams');
        await page.getByRole('button', { name: /With bots.*No room needed/ }).tap();
        assert.equal(await action(), command);
        assert.equal(await bot(), null);
    }
});

test('team lobby: the host adds, removes, fills and changes bots', async t => {
    const { page, screen, action } = await loadTemplate(t, true);
    for (const rules of ['classic', 'extended']) {
        // Alone in a room: both ways to go on are named.
        await lobby(page, screen, rules, { mask: 1, bots: 0, ready: false, picks: [2] }, '0');
        assert.match(await page.innerText('#teams .status'), /wait for friends.*bots/i);
        assert.ok(await page.isDisabled('#advance'));
        assert.ok(await page.getByRole('button', { name: /Remove all bots/ }).isDisabled());
        await page.getByRole('button', { name: 'Add a bot to Purple' }).tap();
        assert.equal(await action(), 'bot+:1');
        await page.getByRole('button', { name: 'Add a bot to Yellow' }).tap();
        assert.equal(await action(), 'bot+:2');
        await page.getByRole('button', { name: /Fill with bots/ }).tap();
        assert.equal(await action(), 'bots:fill');
        await page.getByRole('button', { name: 'Join Yellow' }).tap();
        assert.equal(await action(), 'pick:2');

        // Two people against four bots, with gaps.
        await lobby(page, screen, rules, { mask: 0b10101111, bots: 0b10101010, level: 'hard' }, '0,1,2,5,-1,4,-1,0');
        assert.deepEqual(await page.locator('#teams li').allTextContents(),
            ['P1 Shoshana (you)', 'P2 Rosa', 'Y1 Zelda (bot)', 'Y2 Tzipora (bot)', 'Y3 Mazal (bot)', 'Y4 Shoshana (bot)']);
        assert.match(await page.innerText('#teams'), /Purple 2\/4[^]*Yellow 4\/4/i);
        assert.ok(await page.getByRole('button', { name: 'Add a bot to Yellow' }).isDisabled());
        assert.ok(await page.getByRole('button', { name: 'Add a bot to Purple' }).isEnabled());
        assert.equal(await page.locator('#teams .remove').count(), 4, 'people cannot be removed');
        assert.equal(await page.textContent('#advance'), 'Start');
        await page.getByRole('button', { name: 'Remove Y3 bot, Mazal' }).tap();
        assert.equal(await action(), 'bot-:5');
        await page.getByRole('button', { name: /Remove all bots/ }).tap();
        assert.equal(await action(), 'bots:clear');

        // One level for all of them, the same as in the vs Bot menu.
        const level = page.getByRole('group', { name: 'Bot level' });
        assert.ok(await level.getByRole('radio', { name: /hard/i }).isChecked());
        for (const name of ['easy', 'medium']) {
            await bots(page).locator('label', { hasText: name }).tap();
            assert.equal(await action(), 'bots:' + name);
            assert.equal(await stored(page, 'bot-level'), name);
        }
        await setTeam(page, { rules, host: true, mask: 3, bots: 2, level: 'easy' });
        assert.ok(await level.getByRole('radio', { name: /easy/i }).isChecked(), 'Unity has the last word');
        assert.equal(await action(), null);
    }
});

test('team lobby: the host changes a bot, people keep their grannies and take one from a bot', async t => {
    const { page, screen, action } = await loadTemplate(t, true);
    const name = slot => row(page, slot).locator('.name').textContent();
    // Purple: you Shoshana, a friend Rosa, bots Pnina and Zelda.
    await lobby(page, screen, 'classic', { bots: 0b11111010 });
    await row(page, 4).locator('.change').tap();
    assert.equal(await action(), 'bot=:4:4');
    assert.equal(await name(4), 'P3 Mazal (bot)', 'shown at once');
    await plays(page, 0, 1, 2, 5, 4, 4, 1, 0);
    await row(page, 4).locator('.change').tap();
    assert.equal(await action(), 'bot=:4:5');
    await plays(page, 0, 1, 2, 5, 5, 4, 1, 0);
    await row(page, 4).locator('.change').tap();
    assert.equal(await action(), 'bot=:4:1', 'past Shoshana, not past the other bot');
    await row(page, 4).locator('.change').tap();
    assert.equal(await action(), 'bot=:4:3', 'past Rosa, from the one that Unity has yet to confirm');
    // An answer that never comes: back to what Unity said last.
    await page.waitForFunction(() => /P3 Tzipora/.test(document.getElementById('teams').textContent));
    // Yellow has bots only, so all six are free there.
    const seen = [];
    for (let i = 0; i < 6; i++) {
        await row(page, 1).locator('.change').tap();
        seen.push(await action());
    }
    assert.deepEqual(seen, [2, 3, 4, 5, 0, 1].map(who => 'bot=:1:' + who));

    const state = () => page.locator('#team-picker button').evaluateAll(list =>
        list.map(b => b.getAttribute('aria-disabled')).join(' '));
    assert.equal(await state(), 'false false true false false false', 'only the friend holds hers');
    await page.getByRole('radio', { name: 'Zelda', exact: true }).tap();
    assert.equal(await wish(page, 0), 1);
    await plays(page, 1, 1, 2, 5, 5, 4, 0, 0);
    assert.equal(await page.locator('#team-picker strong').textContent(), 'Zelda');
});

test('team lobby: quick taps all arrive, one at a time and in order', async t => {
    const { page, screen, action } = await loadTemplate(t, true);
    const tap = (...selectors) => page.evaluate(list => list.forEach(s => document.querySelector(s).click()), selectors);
    const [add1, add2] = [1, 2].map(side => `#teams .side-${side} .add`);
    const face = '#teams .side-2 li:nth-child(1) .change';
    const level = name => `#teams .bots [value="${name}"]`;
    await lobby(page, screen, 'extended', { mask: 3, bots: 2, picks: [2] }, '0,1');
    await tap(add1, add1, add1, add2, add2);
    assert.deepEqual(await all(action), ['bot+:1', 'bot+:1', 'bot+:1', 'bot+:2', 'bot+:2']);
    // Of several choices in a row only the last one counts.
    await tap(face, face, face, add1, level('easy'), level('hard'), '#advance', '#advance');
    assert.deepEqual(await all(action), ['bot=:1:4', 'bot+:1', 'bots:hard', 'start']);
    assert.ok(await page.isChecked(level('hard')));
    // Showing the lobby again, as after a change of side, keeps them.
    await tap('#teams .side-2 .head button:first-of-type', add1);
    await screen('title', '2,0,0,extended,0,team');
    assert.deepEqual(await all(action), ['bot+:1']);
    // Everything else has one place, as before, and Leave does not wait for anybody.
    await tap('#advance', '#teams .side-2 .head button:first-of-type');
    assert.deepEqual(await all(action), ['start']);
    await tap(add1, add1, '#leave');
    assert.deepEqual(await all(action), ['leave']);
    await tap(...Array(40).fill(add1));
    assert.equal((await all(action)).length, 16);
    for (const view of ['play', 'menu']) {
        await lobby(page, screen, 'extended', { mask: 3, bots: 2 }, '0,1');
        await tap(add1, add1);
        await screen(view, view === 'play' ? '1,0,0,extended,0,team' : '');
        assert.equal(await action(), null, 'nothing is left over in ' + view);
    }
    // A finger that is down while Unity answers still hits its button.
    await lobby(page, screen, 'extended', { mask: 3, bots: 2 }, '0,1');
    const box = await page.locator(add1).boundingBox();
    await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
    await page.mouse.down();
    await setTeam(page, { rules: 'extended', host: true, mask: 7, bots: 6, level: 'medium' });
    await plays(page, 0, 1, 2);
    await page.mouse.up();
    assert.equal(await action(), 'bot+:1');
});

test('team lobby: guests see who is a bot but get no controls, and a round shows none', async t => {
    const { page, screen, action } = await loadTemplate(t, true);
    const controls = () => page.locator('#teams :is(.bots, .add, .change, .remove)').count();
    for (const rules of ['classic', 'extended']) {
        for (const you of [2, -1]) {
            await lobby(page, screen, rules, { host: false, level: '', you, bots: 0b11111010, picks: you < 0 ? [1, 2] : [2] });
            assert.equal(await controls(), 0);
            const rows = await page.locator('#teams li').allTextContents();
            assert.equal(rows.filter(text => /\(bot\)$/.test(text)).length, 6);
            assert.deepEqual([rows[0], rows[1]], ['P1 Shoshana', 'P2 Rosa' + (you < 0 ? '' : ' (you)')]);
            assert.match(await page.innerText('#teams .status'), you < 0 ? /pick a side/i : /waiting for the host/i);
            // A side full of bots still has room for a person.
            await page.getByRole('button', { name: 'Join Yellow' }).tap();
            assert.equal(await action(), 'pick:2');
        }
        const back = () => page.locator('#teams li').first().evaluate(e => getComputedStyle(e, '::before').content);
        assert.notEqual(await back(), 'none', 'people have a card of their own');
        const tail = rules === 'extended' ? ',extended,' : ',classic,';
        for (const [view, winner] of [['play', 0], ['win', 1]]) {
            await lobby(page, screen, rules, { solo: true, code: '' });
            assert.equal(await controls(), 2 + 7 + 7 + 1);
            await page.locator('#teams .change').first().focus();
            await screen(view, '1,2,1' + tail + winner + ',team');
            await setTeam(page, { rules, host: true, mask: 255, bots: 254, level: 'medium', solo: true, code: '', winner });
            assert.equal(await controls(), 0, view);
            assert.equal(await page.locator('#team-picker').isVisible(), false);
            assert.equal(await focusedOn(page), 'unity-canvas', view);
            assert.ok(!/room|undefined/i.test(await page.innerText('#teams')), view);
        }
    }
});

test('team lobby: the offline game has no code and waits for nobody', async t => {
    const { page, screen } = await loadTemplate(t, true);
    for (const rules of ['classic', 'extended']) {
        // Classic without a room names no rules, just like vs Bot.
        await screen('title', rules === 'classic' ? '1,0,0' : '1,0,0,extended,0,team');
        await setTeam(page, { rules, mode: 'choose', solo: true, code: '', host: true, mask: 255, bots: 254, level: 'easy', picks: [2] });
        await plays(page, ...full.split(','));
        assert.equal(await page.locator('#game > .picker:visible').count(), 0);
        assert.equal(await wish(page, 1), 0, 'not a vs Bot game');
        for (const ready of [true, false]) {
            await setTeam(page, { rules, mode: 'choose', solo: true, code: '', host: true, mask: ready ? 255 : 1, bots: ready ? 254 : 0, level: 'easy', ready });
            const text = await page.innerText('#teams');
            assert.ok(!/room|code|waiting|friends|null|undefined/i.test(text), text);
            assert.equal(/add a bot/i.test(text), !ready);
        }
    }
});

test('team lobby: an older Unity without bots keeps its lobby', async t => {
    const { page, screen, action } = await loadTemplate(t, true);
    for (const rules of ['classic', 'extended']) {
        await screen('title', '1,0,0' + (rules === 'extended' ? ',extended,0,team' : ',classic'));
        await setTeam(page, { rules, host: true, mask: 7, picks: [2] });
        await plays(page, 0, 1, 2);
        assert.equal(await page.locator('#teams :is(.bots, .add, .change, .remove)').count(), 0);
        assert.deepEqual(await page.locator('#teams li').allTextContents(), ['P1 Shoshana (you)', 'P2 Rosa', 'Y1 Zelda']);
        await page.tap('#advance');
        assert.equal(await action(), 'start');
    }
});

test('team lobby: the keyboard works the bot buttons, and no key or press reaches Unity', async t => {
    const { page, screen, action } = await loadTemplate(t, false);
    const label = () => page.evaluate(() => document.activeElement.getAttribute('aria-label') ||
        document.activeElement.value || document.activeElement.id || document.activeElement.textContent);
    await lobby(page, screen, 'classic', { mask: 0b1011, bots: 0b1010, picks: [2] }, '0,1,-1,2');
    await page.evaluate(() => document.getElementById('unity-canvas').focus());
    await listen(page);
    const order = [];
    while (order[order.length - 1] !== 'Removeall bots') {
        await page.keyboard.press('Tab');
        order.push(await label());
        assert.ok(order.length < 15, order.join());
    }
    assert.deepEqual(order, ['Add a bot to Purple', 'Join Yellow', 'Add a bot to Yellow', 'Y1 bot, Zelda: next granny',
        'Remove Y1 bot, Zelda', 'Y2 bot, Rosa: next granny', 'Remove Y2 bot, Rosa', 'Shoshana', 'medium', 'Fillwith bots', 'Removeall bots']);
    for (const key of ['Enter', 'Space']) {
        await page.keyboard.press(key);
        assert.equal(await action(), 'bots:clear');
    }
    await page.locator('#teams [value="medium"]').focus();
    await page.keyboard.press('ArrowRight');
    assert.deepEqual([await action(), await label()], ['bots:hard', 'hard']);
    for (const key of ['w', 'g', 'x', 'ArrowUp']) await page.keyboard.press(key);
    assert.equal(await action(), 'bots:medium');
    // The focus stays in the lobby when its bot is gone.
    await page.locator('#teams .remove').first().focus();
    await page.keyboard.press('Enter');
    assert.equal(await action(), 'bot-:1');
    await setTeam(page, { host: true, mask: 0b1001, bots: 0b1000, level: 'medium' });
    assert.equal(await label(), 'Add a bot to Yellow');
    // With the mouse the keyboard stays with the game.
    await page.click('#teams .add');
    await page.click('#teams .status');
    await page.locator('#teams .bots label', { hasText: 'easy' }).click();
    assert.equal(await focusedOn(page), 'unity-canvas');
    assert.deepEqual(await all(action), ['bot+:1', 'bots:easy']);
    // Escape would leave the room: from a button it only gives the keyboard back.
    await page.locator('#teams .add').first().focus();
    await page.keyboard.press('Escape');
    assert.equal(await focusedOn(page), 'unity-canvas');
    assert.deepEqual(await heard(page), []);
    assert.equal(await action(), null);
});

test('team lobby: eight names and every control fit, apart and big enough', async t => {
    const sizes = [[844, 390], [667, 375], [932, 430], [1180, 820], [1280, 720], [1024, 600], [1100, 640], [1920, 1080], [844, 340], [568, 320]];
    for (const touch of [true, false]) {
        const { page, screen } = await loadTemplate(t, touch);
        for (const [width, height] of sizes) {
            await page.setViewportSize({ width, height });
            for (const rules of ['classic', 'extended']) for (const who of ['solo', 'host', 'alone', 'guest', 'newcomer']) {
                const guest = who === 'guest' || who === 'newcomer';
                await lobby(page, screen, rules, {
                    solo: { solo: true, code: '', picks: [2] }, host: { bots: 0b11110000, picks: [] },
                    alone: { mask: 1, bots: 0, picks: [2], ready: false },
                    guest: { host: false, level: '', you: 2, picks: [2] }, newcomer: { host: false, level: '', you: -1, picks: [1, 2] }
                }[who], '3,0,0,0,5,0,0,0');
                const where = `${rules} ${who} at ${width}x${height}, ${touch ? 'touch' : 'keyboard'}`;
                const { board, boxes, spills, scroll } = await page.evaluate(() => {
                    const shown = selector => [...document.querySelectorAll(selector)].filter(e => e.getClientRects().length);
                    const rect = e => ({ name: e.getAttribute('aria-label') || e.id || e.className || e.textContent, button: e.matches('button, label'), ...e.getBoundingClientRect().toJSON() });
                    const words = shown('#teams :is(h2, .rules, .status, .head strong, .name, #team-picker strong, #team-picker small)').filter(e => e.textContent).map(e => {
                        const range = document.createRange();
                        range.selectNodeContents(e);
                        return { name: e.textContent, ...range.getBoundingClientRect().toJSON() };
                    });
                    const inside = (a, b) => a.left >= b.left - 1 && a.right <= b.right + 1 && a.top >= b.top - 1 && a.bottom <= b.bottom + 1;
                    return {
                        board: rect(document.querySelector('canvas')),
                        boxes: [...shown('#teams button, #teams .bots label, #advance, #leave, #page-tools button').map(rect), ...words],
                        spills: [...shown('#teams button, #teams .bots label > span, #advance').filter(e => e.scrollWidth > e.clientWidth + 1 || e.scrollHeight > e.clientHeight + 1),
                            ...shown('#teams .side').filter(side => [...side.querySelectorAll('button, .name, strong')].some(e => !inside(e.getBoundingClientRect(), side.getBoundingClientRect())))]
                            .map(e => e.className + ' ' + e.textContent),
                        scroll: shown('#teams').some(e => e.scrollHeight > e.clientHeight + 1 || e.scrollWidth > e.clientWidth + 1)
                    };
                });
                assert.deepEqual(spills, [], where);
                assert.ok(!scroll, 'no scrolling: ' + where);
                const teamButtons = boxes.filter(b => b.button && !/touch|fullscreen|music/i.test(b.name)).length;
                // Leave, Start, six grannies, three levels, fill, remove, two adds, and what each bot has.
                assert.equal(teamButtons, { solo: 15 + 14 + 1, host: 15 + 8, alone: 15 + 1, guest: 1 + 6 + 1, newcomer: 1 + 2 }[who], where);
                for (const [index, box] of boxes.entries()) {
                    if (/touch controls|fullscreen|^music$/i.test(box.name)) continue;
                    if (box.button && height >= 375) assert.ok(box.width >= 43.9 && box.height >= 43.9, `${box.name} ${box.width}x${box.height} is too small: ${where}`);
                    assert.ok(box.left >= board.left - .5 && box.right <= board.right + .5 && box.top >= board.top - .5 && box.bottom <= board.bottom + .5,
                        `${box.name} leaves the board: ${where}`);
                    for (const [other, more] of boxes.entries()) if (other !== index)
                        assert.ok(box.right <= more.left + 1 || box.left >= more.right - 1 || box.bottom <= more.top + 1 || box.top >= more.bottom - 1,
                            `${box.name} and ${more.name} overlap: ${where}`);
                }
            }
        }
    }
});

// How to play: a page over everything, from the menu, the rules and the screen before a round.
const helpOpen = page => page.evaluate(() => document.getElementById('help').open);
const focusIn = (page, selector) => page.evaluate(s => !!document.activeElement.closest(s), selector);

test('how to play: opens from the menu and the rules, and Escape or Close go back there', async t => {
    const { page, action, bot } = await loadTemplate(t, false);
    await page.click('#help-menu');
    assert.ok(await helpOpen(page));
    assert.ok(await focusIn(page, '#help'), 'the focus moves into the page');
    await listen(page);
    for (const key of ['w', 'g', 'l', 'x', 'Space', 'Enter', 'ArrowDown', 'Escape']) await page.keyboard.press(key);
    assert.deepEqual(await heard(page), [], 'no key reaches the game, Escape neither');
    assert.ok(!await helpOpen(page), 'Escape closes it');
    assert.equal(await page.evaluate(() => document.activeElement.id), 'help-menu', 'and the focus goes back');
    assert.equal(await step(page), 'home', 'the menu stays where it was');
    assert.equal(await action(), null);

    // The "?" beside the rules opens it at Classic or Extended.
    await open(page, 'bot');
    await page.click('#menu .band.top .help-open');
    assert.ok(await helpOpen(page));
    assert.equal(await page.evaluate(() => document.activeElement.id), 'help-rules-h');
    const { top, bar } = await page.evaluate(() => ({
        top: document.getElementById('help-rules').getBoundingClientRect().top,
        bar: document.querySelector('.help-bar').getBoundingClientRect().bottom
    }));
    assert.ok(Math.abs(top - bar) < 2, 'the rules are at the top');
    await page.click('#help .help-bar .help-close');
    assert.ok(!await helpOpen(page));
    assert.equal(await step(page), 'bot', 'Close only closes the page');
    assert.ok(await focusIn(page, '#menu .band.top .help-open'));

    // The other Close at the end, and a click on the dark outside.
    await page.click('#menu-back');
    await page.click('#help-menu');
    await page.locator('.help-end .help-close').click();
    assert.ok(!await helpOpen(page));
    await page.setViewportSize({ width: 1280, height: 720 });
    await page.click('#help-menu');
    await page.mouse.click(8, 360);
    assert.ok(!await helpOpen(page), 'a click outside closes it');
    assert.equal(await action(), null);
    assert.equal(await bot(), null, 'no round started');
});

test('how to play: the "?" before a round starts nothing and keeps keys, clicks and taps from the game', async t => {
    for (const touch of [false, true]) {
        const { page, screen, action, bot } = await loadTemplate(t, touch);
        for (const [rules, title] of [['classic', titles.classic.local], ['extended', titles.extended.bot]]) {
            const where = `${rules} ${touch ? 'touch' : 'mouse'}`;
            await screen(...title);
            await page.evaluate(() => document.getElementById('unity-canvas').focus());
            await listen(page);
            await page[touch ? 'tap' : 'click']('#help-title');
            assert.ok(await helpOpen(page), where);
            for (const key of ['w', 'Space', 'Enter']) await page.keyboard.press(key);
            await page[touch ? 'tap' : 'click']('.help-bar .help-close');
            assert.ok(!await helpOpen(page), where);
            assert.deepEqual(await heard(page), [], 'nothing reached the game: ' + where);
            assert.equal(await action(), null, where);
            assert.equal(await bot(), null, where);
            assert.equal(await focusedOn(page), 'unity-canvas', 'a press gives the keyboard back to the game: ' + where);
        }

        // From the keyboard: Tab there, Enter opens, Escape comes back, Escape again gives the keys to the game.
        await screen(...titles.classic.local);
        await page.evaluate(() => document.getElementById('unity-canvas').focus());
        await listen(page);
        while (await page.evaluate(() => document.activeElement.id) !== 'help-title') await page.keyboard.press('Tab');
        await page.keyboard.press('Enter');
        assert.ok(await helpOpen(page));
        await page.keyboard.press('Escape');
        assert.equal(await page.evaluate(() => document.activeElement.id), 'help-title');
        await page.keyboard.press('Escape');
        assert.equal(await focusedOn(page), 'unity-canvas');
        assert.deepEqual(await heard(page), []);
        assert.equal(await action(), null);

        // A key that went down before it opened still comes up in the game.
        await page.keyboard.down('w');
        await page.click('#help-title', { force: true });
        await page.keyboard.up('w');
        assert.ok((await heard(page)).includes('keyup w'));
        // A round that starts closes it, and there is no "?" in a round or after it.
        await screen('local', 'play');
        assert.ok(!await helpOpen(page));
        assert.equal(await focusedOn(page), 'unity-canvas');
        for (const phase of ['play', 'win']) {
            await screen('local', phase);
            assert.ok(!await page.isVisible('#help-title'), phase);
        }
    }
});

test('how to play: every pickup, curse and granny, with the numbers of the game', async t => {
    const { page } = await loadTemplate(t, false);
    // Durations as in Assets/Resources/Chaos/ChaosSettings.asset, in PowerKind order.
    const asset = readFileSync(join(__dirname, '../Assets/Resources/Chaos/ChaosSettings.asset'), 'utf8');
    const seconds = [...asset.matchAll(/- kind: (\d)\n(?:\s+\w+: .*\n)*?\s+duration: ([\d.]+)/g)]
        .sort((a, b) => a[1] - b[1]).map(m => m[2] + ' s');
    assert.equal(seconds.length, 9);
    const cards = selector => page.$$eval(selector, items => items.map(item => ({
        name: item.querySelector('strong').textContent, time: (item.querySelector('.time') || {}).textContent,
        x: item.style.getPropertyValue('--x'), y: item.style.getPropertyValue('--y')
    })));
    const powers = [...await cards('#help .powers > li'), ...await cards('#help .curses > li')];
    assert.deepEqual(powers.map(card => card.time), seconds);
    // Each badge is its own cell of Pickups.png, which is pickups_sheet.png of the game, in the same order.
    assert.deepEqual(powers.map(card => card.y * 3 + Number(card.x)), [0, 1, 2, 3, 4, 5, 6, 7, 8]);
    const sheet = readFileSync(join(__dirname, '../Assets/Resources/Art/Restyle/pickups_sheet.png'));
    assert.ok(sheet.equals(readFileSync(join(root, 'Pickups.png'))), 'the icons as the game draws them');
    assert.deepEqual(powers.map(card => card.name.toUpperCase().replace(/!$/, '')),
        ['CAR BUSTER', 'SHIELD', 'SHOTGUN PURSE', 'TURBO HOPS', 'MAGNET', 'SLOW-MO', 'FREEZE', 'WILD ARROW', 'BACKWARDS']);
    const names = await page.$$eval('#help .grannies strong', items => items.map(item => item.textContent));
    assert.deepEqual(names, ['Shoshana', 'Zelda', 'Rosa', 'Pnina', 'Mazal', 'Tzipora']);
    const loaded = await page.evaluate(() => Promise.all(['Pickups.png', 'Grannies.png'].map(src => new Promise(done => {
        const image = new Image();
        image.onload = () => done(image.naturalWidth);
        image.onerror = () => done(0);
        image.src = src;
    }))));
    assert.deepEqual(loaded, [192, 288]);
    assert.equal(await page.locator('#help [data-copy] svg').count(), 7, 'the menu and corner icons are copied in');
    assert.equal(await page.locator('#help .wave path').count(), 1);
});

test('how to play: fits, scrolls and has big targets on phones and the desktop', async t => {
    for (const [width, height, touch] of [[844, 390, true], [667, 375, true], [1280, 720, false], [568, 320, true]]) {
        const { page, screen } = await loadTemplate(t, touch);
        await page.setViewportSize({ width, height });
        const where = `${width}x${height}`;

        // The "?" before a round: big enough, on the board and clear of everything there.
        for (const title of [titles.classic.local, titles.extended.local, titles.extended.bot, titles.extended.guest]) {
            await screen('menu');
            await screen(...title);
            await plays(page, 3, 3);
            const { ask, board, others } = await page.evaluate(() => {
                const rect = e => ({ name: e.id || e.className || e.textContent, ...e.getBoundingClientRect().toJSON() });
                const shown = selector => [...document.querySelectorAll(selector)]
                    .filter(e => e.getClientRects().length && getComputedStyle(e).clipPath !== 'inset(50%)');
                // The words themselves, not their wide blocks.
                const words = shown('#outcome, #controls-help, #power-help').map(e => {
                    const range = document.createRange();
                    range.selectNodeContents(e);
                    return { name: e.id, ...range.getBoundingClientRect().toJSON() };
                }).filter(r => r.width);
                return { ask: rect(document.getElementById('help-title')), board: rect(document.querySelector('canvas')),
                    others: [...shown('#advance, #leave, .picker button, .picker strong, #page-tools button').map(rect), ...words] };
            });
            const least = height > 330 ? 44 : 30;
            assert.ok(ask.width >= least && ask.height >= least, `the "?" is ${ask.width}x${ask.height}: ${where}`);
            assert.ok(ask.left >= board.left && ask.top >= board.top, where);
            for (const other of others) assert.ok(ask.right <= other.left + 1 || ask.left >= other.right - 1 ||
                ask.bottom <= other.top + 1 || ask.top >= other.bottom - 1, `the "?" overlaps ${other.name}: ${where}`);
        }

        await screen('menu');
        await page.click('#help-menu');
        await page.waitForFunction(() => !document.getElementById('help').getAnimations().length); // it rises in
        const layout = await page.evaluate(() => {
            const help = document.getElementById('help');
            const body = help.querySelector('.help-body');
            const rect = e => e.getBoundingClientRect();
            const box = rect(body);
            const targets = [...help.querySelectorAll('button, a')].filter(e => e.getClientRects().length)
                .map(e => ({ name: e.textContent, width: rect(e).width, height: rect(e).height }));
            const outside = [...body.querySelectorAll('*')].filter(e => e.getClientRects().length && !e.closest('svg'))
                .filter(e => rect(e).left < box.left - 1 || rect(e).right > box.right + 1).map(e => e.className || e.tagName);
            const spills = [...help.querySelectorAll('.cards > li, .cards > li > div, .panel, .rules-pair > div, .facts > div, .help-bar h2, .help-bar button')]
                .filter(e => e.getClientRects().length && getComputedStyle(e).clipPath !== 'inset(50%)' && e.scrollWidth > e.clientWidth + 1)
                .map(e => e.className || e.textContent.slice(0, 20));
            // Inside a card the picture and the words stand apart, and the cards apart from each other.
            const overlaps = [];
            const cards = [...help.querySelectorAll('.cards > li')];
            const apart = (a, b) => a.right <= b.left + 1 || a.left >= b.right - 1 || a.bottom <= b.top + 1 || a.top >= b.bottom - 1;
            cards.forEach((card, index) => {
                const [picture, words] = card.children;
                if (!apart(rect(picture), rect(words))) overlaps.push(card.textContent.trim().slice(0, 20));
                for (const other of cards.slice(0, index)) if (!apart(rect(card), rect(other))) overlaps.push('cards');
            });
            const nav = help.querySelector('nav');
            return {
                view: { width: innerWidth, height: innerHeight }, dialog: rect(help).toJSON(), targets, outside, spills, overlaps,
                navFits: nav.scrollWidth <= nav.clientWidth + 1, scrolls: body.scrollHeight > body.clientHeight,
                wide: body.scrollWidth > body.clientWidth + 1, touchAction: getComputedStyle(body).touchAction
            };
        });
        assert.ok(layout.dialog.top <= 0 && layout.dialog.bottom >= layout.view.height, 'full height: ' + where);
        assert.ok(layout.dialog.left >= 0 && layout.dialog.right <= layout.view.width, where);
        assert.ok(layout.dialog.width >= Math.min(layout.view.width, 1040) - 1, 'the whole width of a phone: ' + where);
        for (const target of layout.targets)
            assert.ok(target.width >= 44 && target.height >= 44, `${target.name} is ${target.width}x${target.height}: ${where}`);
        assert.deepEqual(layout.outside, [], 'nothing sticks out: ' + where);
        assert.deepEqual(layout.spills, [], 'the words fit: ' + where);
        assert.deepEqual(layout.overlaps, [], where);
        assert.ok(layout.navFits || width < 600, 'every section is in the bar: ' + where);
        assert.ok(layout.scrolls && !layout.wide && layout.touchAction === 'pan-y', 'it scrolls up and down only: ' + where);

        // A section link scrolls there, and the last Close can be reached.
        await page.click('.help-bar a[href="#help-grannies"]');
        await page.waitForFunction(() => {
            const at = document.getElementById('help-grannies').getBoundingClientRect().top;
            return Math.abs(at - document.querySelector('.help-bar').getBoundingClientRect().bottom) < 2;
        });
        await page.locator('.help-end .help-close').scrollIntoViewIfNeeded();
        await page[touch ? 'tap' : 'click']('.help-end .help-close');
        assert.ok(!await helpOpen(page), where);
    }
});

test('analytics: every event fires once on yairklo.github.io with no personal data', async t => {
    const mock = () => {
        window.__events = [];
        window.goatcounter = { count(opts) { window.__events.push({ ...opts }); } };
    };
    const { page, screen, action } = await loadTemplate(t, false, {
        url: 'https://yairklo.github.io/grandmothers/',
        initScript: mock
    });
    const events = () => page.evaluate(() => window.__events);
    const paths = async () => (await events()).map(e => e.path);
    const team = info => page.evaluate(data => LibraryManager.library.Granny_Team(JSON.stringify(data)), info);

    // Official async GoatCounter script tag is present with the owner endpoint.
    const tag = await page.evaluate(() => {
        const s = document.querySelector('script[data-goatcounter]');
        return s ? { endpoint: s.dataset.goatcounter, src: s.getAttribute('src'), async: s.async } : null;
    });
    assert.deepEqual(tag, {
        endpoint: 'https://grannycrossing.goatcounter.com/count',
        src: '//gc.zgo.at/count.js',
        async: true
    });

    // menu-open fired once on initial load.
    assert.deepEqual(await paths(), ['menu-open']);

    // How to play shows the privacy note and counts help-open once per open.
    await page.click('#help-menu');
    assert.match(await page.textContent('#help'), /We count visits anonymously, without cookies\./);
    assert.deepEqual(await paths(), ['menu-open', 'help-open']);
    await page.click('.help-bar .help-close');

    // Local 2P Classic: mode button Back + reopen does not double-fire mode-local.
    await page.click('[data-mode="local"]');
    await page.click('#menu-back');
    await page.click('[data-mode="local"]');
    await page.click('#local');
    await action();
    await screen('local', 'title');
    await screen('local', 'play');
    await screen('local', 'win,classic,1,duel');
    // Round 2 left mid-round via Leave button: leave-mid-round fires once (not again on menu screen).
    await screen('local', 'title');
    await screen('local', 'play');
    await page.click('#leave');
    await action();
    await screen('menu', '');

    // vs Bot Extended: leaving from win screen does not fire leave-mid-round.
    await page.click('[data-mode="bot"]');
    await page.click('input[name="rules"][value="extended"]');
    await page.click('[data-bot="medium"]');
    await screen('title', '1,0,0,extended,0,bot');
    await screen('play', '1,0,0,extended,0,bot');
    await screen('win', '1,1,0,extended,1,bot');
    await page.click('#leave');
    await action();
    await screen('menu', '');

    // Online 1v1 host: room-create fires once when the room code arrives, not again on title.
    await page.click('[data-mode="online"]');
    await page.click('#create');
    await action();
    await screen('waiting', '');
    await screen('waiting', 'HG7UE2,extended');
    await screen('title', '1,0,0,extended,0,duel');
    await screen('play', '1,0,0,extended,0,duel');
    await screen('win', '1,1,0,extended,1,duel');
    await screen('menu', '');

    // Join failure, user cancel (not a fail), and join success.
    await page.fill('#code', 'BAD123');
    await page.click('#join');
    await action();
    await screen('waiting', '');
    await screen('menu', 'Room not found.');

    await page.fill('#code', 'CAN123');
    await page.click('#join');
    await action();
    await screen('waiting', '');
    await page.click('#cancel');
    await action();
    await screen('menu', '');

    await page.fill('#code', 'OK1234');
    await page.click('#join');
    await action();
    await screen('waiting', '');
    await screen('title', '2,0,0,classic');
    await screen('play', '2,0,0,classic');
    // Rival disconnect during play is neither leave-mid-round nor room-join-fail.
    await screen('menu', 'The other player left the room.');

    // Teams host: room-create fires once, duplicate play screen (seat change) does not double-fire round-start.
    await page.click('[data-mode="teams"]');
    await page.click('input[name="rules"][value="classic"]');
    await page.click('#team-choose');
    await action();
    await screen('waiting', '');
    await screen('title', '1,0,0,classic');
    await team({ mode: 'choose', rules: 'classic', code: 'TEAM99', you: 0, mask: 1, picks: [2], host: true, ready: true, winner: 0, bots: 0, level: 'medium', solo: false });
    await screen('play', '1,0,0,classic');
    await screen('play', '1,0,0,classic');
    await screen('win', '1,1,0,classic,1,team');
    await screen('menu', '');

    // Teams with bots (solo) does not fire room-create.
    await page.click('[data-mode="teams"]');
    await page.click('#team-solo');
    await action();
    await screen('title', '1,0,0,classic');
    await team({ mode: 'choose', rules: 'classic', code: '', you: 0, mask: 3, picks: [], host: true, ready: true, winner: 0, bots: 2, level: 'medium', solo: true });
    await screen('menu', '');

    // Invite hook ready for the invite button.
    await page.evaluate(() => window.GrannyAnalytics.inviteShare());

    assert.deepEqual(await paths(), [
        'menu-open',
        'help-open',
        'mode-local', 'rules-classic', 'round-start-local', 'game-local-classic',
        'round-end-local', 'round-time-local-under-30s', 'rounds-1',
        'round-start-local', 'leave-mid-round', 'game-end-local-rounds-2-3',
        'mode-bot', 'rules-extended', 'round-start-bot', 'game-bot-extended', 'bot-level-medium',
        'round-end-bot', 'round-time-bot-under-30s', 'game-end-bot-rounds-1',
        'mode-online', 'rules-extended', 'room-create', 'round-start-online', 'game-online-extended', 'room-people-2',
        'round-end-online', 'round-time-online-under-30s', 'rounds-3', 'game-end-online-rounds-1',
        'room-join-fail',
        // A guest says what the game is, but only the host counts the room.
        'room-join-ok', 'round-start-online', 'game-online-classic', 'game-end-online-rounds-1',
        'mode-teams', 'rules-classic', 'room-create', 'round-start-teams', 'game-teams-classic', 'teams-kind-choose',
        'room-people-1', 'room-bots-0', 'round-end-teams', 'round-time-teams-under-30s', 'game-end-teams-rounds-1',
        'mode-teams', 'rules-classic', 'game-end-teams-rounds-0',
        'invite-share'
    ]);

    const recorded = await events();
    for (const entry of recorded) {
        assert.deepEqual(Object.keys(entry).sort(), ['event', 'path']);
        assert.equal(entry.event, true);
        assert.doesNotMatch(entry.path, /HG7UE2|BAD123|CAN123|OK1234|TEAM99|Room not found/i);
    }
});

test('analytics: /next/ prefix, round milestones (1, 3, 10), visit length and left-at once on pagehide', async t => {
    const mockWithClockAndBeacon = () => {
        window.__now = 1000000;
        Date.now = () => window.__now;
        window.__events = [];
        window.__beacons = [];
        window.goatcounter = {
            count(opts) { window.__events.push({ via: 'count', ...opts }); },
            url(opts) { return 'https://grannycrossing.goatcounter.com/count?p=' + encodeURIComponent(opts.path) + '&e=' + opts.event; }
        };
        navigator.sendBeacon = url => { window.__beacons.push(url); return true; };
    };
    const { page, screen, action } = await loadTemplate(t, false, {
        url: 'https://yairklo.github.io/grandmothers/next/',
        initScript: mockWithClockAndBeacon
    });

    await page.click('[data-mode="local"]');
    await page.click('#local');
    await action();
    for (let round = 1; round <= 12; round++) {
        await screen('local', 'title');
        await screen('local', 'play');
        await screen('local', 'win,classic,1,duel');
    }

    const milestones = await page.evaluate(() =>
        window.__events.map(e => e.path).filter(p => /rounds-/.test(p)));
    assert.deepEqual(milestones, ['next/rounds-1', 'next/rounds-3', 'next/rounds-10']);

    // Advance 3 minutes, then trigger pagehide twice and visibilitychange to hidden: must fire once via sendBeacon.
    await page.evaluate(() => {
        window.__now += 3 * 60 * 1000;
        window.dispatchEvent(new Event('pagehide'));
        window.dispatchEvent(new Event('pagehide'));
        Object.defineProperty(document, 'visibilityState', { value: 'hidden', configurable: true });
        document.dispatchEvent(new Event('visibilitychange'));
    });

    const beacons = await page.evaluate(() => window.__beacons.map(u => new URL(u).searchParams.get('p')));
    assert.deepEqual(beacons, ['next/time-1-5m', 'next/left-at-win', 'next/left-in-local',
        'next/left-after-rounds-10-plus', 'next/played-local-1-5m', 'next/played-total-1-5m']);

    // Check all time buckets and all left-at-* screens, plus fallback to goatcounter.count when url/beacon is absent.
    const scenarios = [
        { elapsed: 30 * 1000, bucket: 'time-under-1m', screenName: 'menu', setup: async () => {} },
        { elapsed: 2 * 60 * 1000, bucket: 'time-1-5m', screenName: 'mode', setup: async ({ page }) => { await page.click('[data-mode="online"]'); } },
        { elapsed: 10 * 60 * 1000, bucket: 'time-5-15m', screenName: 'lobby', setup: async ({ screen }) => { await screen('waiting', 'ABC123,classic'); } },
        { elapsed: 20 * 60 * 1000, bucket: 'time-over-15m', screenName: 'lobby', setup: async ({ page, screen }) => {
            await screen('title', '1,0,0,classic');
            await page.evaluate(() => LibraryManager.library.Granny_Team(JSON.stringify({
                mode: 'choose', rules: 'classic', code: 'ABC123', you: 0, mask: 1, picks: [2], host: true, ready: false, winner: 0, bots: 0, level: 'medium', solo: false
            })));
        } },
        { elapsed: 10 * 1000, bucket: 'time-under-1m', screenName: 'title', setup: async ({ screen }) => { await screen('local', 'title'); } },
        { elapsed: 10 * 1000, bucket: 'time-under-1m', screenName: 'play', setup: async ({ screen }) => { await screen('local', 'title'); await screen('local', 'play'); } }
    ];
    for (const sCase of scenarios) {
        const ctx = await loadTemplate(t, false, {
            url: 'https://yairklo.github.io/grandmothers/',
            initScript: () => {
                window.__now = 2000000;
                Date.now = () => window.__now;
                window.__events = [];
                window.goatcounter = { count(opts) { window.__events.push(opts.path); } };
            }
        });
        await sCase.setup(ctx);
        const before = await ctx.page.evaluate(() => window.__events.length);
        await ctx.page.evaluate(ms => {
            window.__now += ms;
            Object.defineProperty(document, 'visibilityState', { value: 'hidden', configurable: true });
            document.dispatchEvent(new Event('visibilitychange'));
            window.dispatchEvent(new Event('pagehide'));
        }, sCase.elapsed);
        const added = await ctx.page.evaluate(start => window.__events.slice(start), before);
        assert.deepEqual(added.slice(0, 2), [sCase.bucket, 'left-at-' + sCase.screenName]);
    }
});

test('analytics: nothing fires on localhost or webgl-previews, and missing goatcounter causes no errors', async t => {
    for (const url of [
        'http://localhost:8000/',
        'http://127.0.0.1:8000/',
        'https://yairklo.github.io/grandmothers/webgl-previews/test/'
    ]) {
        const { page, screen, action } = await loadTemplate(t, false, {
            url,
            initScript: () => {
                window.__events = [];
                window.goatcounter = { count(opts) { window.__events.push(opts); } };
            }
        });
        await page.click('#help-menu');
        await page.click('.help-bar .help-close');
        await page.click('[data-mode="local"]');
        await page.click('#local');
        await action();
        await screen('local', 'title');
        await screen('local', 'play');
        await screen('local', 'win,classic,1,duel');
        await screen('local', 'title');
        await screen('local', 'play');
        await page.click('#leave');
        await action();
        await page.evaluate(() => window.dispatchEvent(new Event('pagehide')));
        assert.deepEqual(await page.evaluate(() => window.__events), [], 'no events on ' + url);
    }

    // file: protocol also sends nothing.
    {
        const browser = await chromium.launch({ executablePath: process.env.CHROMIUM_PATH });
        t.after(() => browser.close());
        const page = await browser.newPage();
        await page.addInitScript(() => {
            window.__events = [];
            window.goatcounter = { count(opts) { window.__events.push(opts); } };
        });
        const fileUrl = 'file:///' + join(root, 'index.html').replace(/\\/g, '/').replace(/^\//, '');
        await page.goto(fileUrl, { waitUntil: 'domcontentloaded' });
        await page.evaluate(() => {
            window.GrannyAnalytics.mode('local');
            window.GrannyAnalytics.helpOpen();
            window.dispatchEvent(new Event('pagehide'));
        });
        assert.deepEqual(await page.evaluate(() => window.__events), [], 'no events on file:');
    }

    // Async count.js finishing after menu-open flushes queued events once.
    {
        const browser = await chromium.launch({ executablePath: process.env.CHROMIUM_PATH });
        t.after(() => browser.close());
        const page = await browser.newPage();
        const errors = [];
        page.on('pageerror', e => errors.push(e));
        t.after(() => assert.deepEqual(errors, []));
        let releaseCountJs;
        const countJsPaused = new Promise(resolve => { releaseCountJs = resolve; });
        await page.route('**/*', async route => {
            const reqUrl = route.request().url();
            if (reqUrl.includes('gc.zgo.at/count.js')) {
                await countJsPaused;
                return route.fulfill({
                    contentType: 'application/javascript',
                    body: 'window.__events = []; window.goatcounter = { count(opts) { window.__events.push(opts.path); } };'
                });
            }
            const path = new URL(reqUrl).pathname;
            if (path === '/grandmothers/') return route.fulfill({ body: html, contentType: 'text/html' });
            if (path === '/grandmothers/Build/loader.js') return route.fulfill({
                contentType: 'application/javascript',
                body: 'var LibraryManager = {library:{}}, mergeInto = Object.assign, UTF8ToString = s => s,\n' +
                    'lengthBytesUTF8 = s => s.length, _malloc = () => [], stringToUTF8 = (s, p) => p.push(s);\n' + bridge +
                    '\nwindow.showMenu = text => { LibraryManager.library.Granny_Screen("menu", text); LibraryManager.library.Granny_BotMenu(); };' +
                    '\nwindow.createUnityInstance = async () => showMenu("");'
            });
            if (path.startsWith('/grandmothers/') && /^(analytics\.js|room\.(js|css)|manifest\.webmanifest|(apple-touch-icon|icon-192|icon-512|Controls|Cards|Grannies|Pickups)\.png)$/.test(path.slice('/grandmothers/'.length)))
                return route.fulfill({ path: join(root, path.slice('/grandmothers/'.length)) });
            return route.abort();
        });
        await page.goto('https://yairklo.github.io/grandmothers/', { waitUntil: 'domcontentloaded' });
        await page.waitForSelector('#menu:not([hidden])');
        await page.click('#help-menu');
        releaseCountJs();
        await page.waitForFunction(() => Array.isArray(window.__events) && window.__events.length === 2);
        assert.deepEqual(await page.evaluate(() => window.__events), ['menu-open', 'help-open']);
    }

    // Missing window.goatcounter (e.g. ad blocker or offline) on yairklo.github.io: game works with zero pageerrors.
    const { page, screen, action } = await loadTemplate(t, false, {
        url: 'https://yairklo.github.io/grandmothers/'
    });
    assert.equal(await page.evaluate(() => typeof window.goatcounter), 'undefined');
    await page.click('#help-menu');
    await page.click('.help-bar .help-close');
    await page.click('[data-mode="local"]');
    await page.click('#local');
    assert.equal(await action(), 'local');
    await screen('local', 'title');
    await screen('local', 'play');
    await screen('local', 'win,classic,1,duel');
    await page.evaluate(() => window.dispatchEvent(new Event('pagehide')));
});

test('music: the corner button and M turn it off and on, remembered, and the game never sees M', async t => {
    const { page } = await loadTemplate(t, false);
    await page.waitForSelector('#menu:not([hidden])');
    const music = () => page.evaluate(() => LibraryManager.library.Granny_MusicOn());
    const button = page.getByRole('button', { name: 'Music' });
    assert.equal(await music(), 1, 'on by default');
    assert.equal(await button.getAttribute('aria-pressed'), 'true');
    // Stands in for Unity, which listens on the whole page after the template.
    await page.evaluate(() => { window.gameKeys = []; window.addEventListener('keydown', e => gameKeys.push(e.code)); });

    await button.click();
    assert.equal(await music(), 0);
    assert.equal(await button.getAttribute('aria-pressed'), 'false');
    assert.equal(await button.getAttribute('title'), 'Music on (M)');
    await page.keyboard.press('m');
    assert.equal(await music(), 1, 'M turns it back on');
    await page.keyboard.press('KeyW');
    assert.deepEqual(await page.evaluate(() => gameKeys), ['KeyW'], 'M stays with the page, other keys reach the game');
    await page.keyboard.press('Control+m');
    assert.equal(await music(), 1, 'not with a modifier');

    // Typing a room code is not a music key.
    await page.click('#code');
    await page.keyboard.type('MM');
    assert.equal(await music(), 1);
    assert.equal(await page.inputValue('#code'), 'MM');

    await page.keyboard.press('Escape');
    await button.click();
    await page.reload();
    await page.waitForSelector('#menu:not([hidden])');
    assert.equal(await music(), 0, 'remembered after a reload');
    assert.equal(await page.getByRole('button', { name: 'Music' }).getAttribute('aria-pressed'), 'false');
});

test('music: works for the page even when storage is blocked', async t => {
    const { page } = await loadTemplate(t, true, { initScript: () => {
        Object.defineProperty(window, 'localStorage', { get() { throw new Error('blocked'); } });
    } });
    await page.waitForSelector('#menu:not([hidden])');
    await page.tap('#music-toggle');
    assert.equal(await page.evaluate(() => LibraryManager.library.Granny_MusicOn()), 0);
});

test('analytics: game type, round and game length, room size, and when a visit ends', async t => {
    const clock = () => {
        window.__now = 5000000;
        Date.now = () => window.__now;
        window.__events = [];
        window.goatcounter = { count(opts) { window.__events.push(opts.path); } };
    };
    const { page, screen, action } = await loadTemplate(t, false, { url: 'https://yairklo.github.io/grandmothers/', initScript: clock });
    const wait = minutes => page.evaluate(ms => { window.__now += ms; }, minutes * 60000);
    const since = async start => (await page.evaluate(() => window.__events)).slice(start);

    // vs Bot, Hard, Extended: 30 s on the title, a 2.5 min round, a 4 min round, then the menu.
    await page.click('[data-mode="bot"]');
    await page.click('input[name="rules"][value="extended"]');
    await page.click('[data-bot="hard"]');
    await screen('title', '1,0,0,extended,0,bot');
    await wait(0.5);
    await screen('play', '1,0,0,extended,0,bot');
    await wait(2.5);
    await screen('win', '1,1,0,extended,1,bot');
    await screen('title', '1,1,0,extended,0,bot');
    await screen('play', '1,1,0,extended,0,bot');
    await wait(4);
    await screen('win', '1,1,1,extended,2,bot');
    const start = (await page.evaluate(() => window.__events.length));
    await page.click('#leave');
    await action();
    await screen('menu', '');
    assert.deepEqual(await since(start), ['game-end-bot-rounds-2-3']);

    // Local Classic for 40 s, then the page closes during the round.
    await page.click('[data-mode="local"]');
    await page.click('input[name="rules"][value="classic"]');
    await page.click('#local');
    await action();
    await screen('local', 'title');
    await screen('local', 'play');
    await wait(40 / 60);
    const exit = (await page.evaluate(() => window.__events.length));
    await page.evaluate(() => window.dispatchEvent(new Event('pagehide')));
    const events = await page.evaluate(() => window.__events);
    for (const e of ['game-bot-extended', 'bot-level-hard', 'round-time-bot-2-5m', 'game-local-classic'])
        assert.ok(events.includes(e), e);
    assert.equal(events.filter(e => e === 'round-time-bot-2-5m').length, 2, 'both bot rounds were 2-5 min');
    assert.deepEqual(events.slice(exit), ['time-5-15m', 'left-at-play', 'left-in-local', 'left-after-rounds-2-3',
        'played-bot-5-15m', 'played-local-under-1m', 'played-total-5-15m']);

    // Host of a team room with two people and three bots counts the room once, at its first round.
    const host = await loadTemplate(t, false, { url: 'https://yairklo.github.io/grandmothers/', initScript: clock });
    await host.page.click('[data-mode="teams"]');
    await host.page.click('#team-random');
    await host.action();
    await host.screen('waiting', 'ROOM42,classic');
    await host.screen('title', '1,0,0,classic');
    await host.page.evaluate(() => LibraryManager.library.Granny_Team(JSON.stringify({
        mode: 'random', rules: 'classic', code: 'ROOM42', you: 0, mask: 31, picks: [], host: true, ready: true,
        winner: 0, bots: 28, level: 'easy', solo: false })));
    await host.screen('play', '1,0,0,classic');
    await host.screen('win', '1,1,0,classic,1,team');
    await host.screen('play', '1,1,0,classic');
    const teamEvents = await host.page.evaluate(() => window.__events);
    assert.deepEqual(teamEvents.filter(e => /^(room-people|room-bots|teams-kind|game-teams)/.test(e)),
        ['game-teams-classic', 'teams-kind-random', 'room-people-2', 'room-bots-3']);
    assert.ok(teamEvents.every(e => !/ROOM42/.test(e)));

    // A visit that never plays.
    const idle = await loadTemplate(t, false, { url: 'https://yairklo.github.io/grandmothers/', initScript: clock });
    await idle.page.evaluate(() => { window.__now += 20000; window.dispatchEvent(new Event('pagehide')); });
    assert.deepEqual((await idle.page.evaluate(() => window.__events)).slice(1),
        ['time-under-1m', 'left-at-menu', 'left-in-menu', 'left-after-rounds-0', 'played-none']);
});
