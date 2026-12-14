(function () {
  'use strict';
  const byId = id => document.getElementById(id);
  const game = byId('game');
  const code = byId('code');
  const canvas = byId('unity-canvas');
  const coarse = matchMedia('(pointer: coarse)');
  const fine = matchMedia('(any-pointer: fine)');
  const hover = matchMedia('(hover: hover)');
  const landscape = matchMedia('(orientation: landscape)');
  const mobileHint = (navigator.userAgentData && navigator.userAgentData.mobile) ||
    /Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent);
  // iPadOS can request a desktop site and identify itself as a Mac.
  const iPad = navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1;
  const desktop = !mobileHint && !iPad && /Windows NT|Macintosh|X11|CrOS/i.test(navigator.userAgent);
  const pageTools = byId('page-tools');
  const toggle = byId('touch-toggle');
  const preferenceKey = 'granny-crossing.touch-controls';
  let manual = null;
  try {
    const saved = localStorage.getItem(preferenceKey);
    if (saved === 'on' || saved === 'off') manual = saved === 'on';
  } catch { /* Storage may be disabled. Keep the choice for this page. */ }
  let usingKeyboard = false;
  let action = null;
  const pad = byId('pad');
  const first = pad.querySelector('.controls');
  const controls = [first, pad.appendChild(first.cloneNode(true))];
  const queues = { 1: [], 2: [] };
  controls.forEach((group, index) => {
    group.dataset.player = index + 1;
    group.setAttribute('aria-label', 'Player ' + (index + 1));
  });

  function clearPads() {
    queues[1].length = queues[2].length = 0;
  }

  function updateControls() {
    const mobile = !desktop && !fine.matches && !hover.matches && (coarse.matches || mobileHint || iPad);
    const phase = game.dataset.view;
    const enabled = manual ?? (mobile && !usingKeyboard);
    const show = enabled && landscape.matches && phase === 'play';
    toggle.setAttribute('aria-pressed', String(enabled));
    toggle.title = enabled ? 'Hide touch controls' : 'Show touch controls';
    document.body.classList.toggle('touch', mobile);
    game.classList.toggle('with-pads', show);
    pad.hidden = !show;
    if (!show) clearPads();
    byId('advance').hidden = (pad.classList.contains('dual') && !(manual ?? mobile)) ||
      (phase !== 'title' && phase !== 'win');
  }

  toggle.addEventListener('click', () => {
    manual = toggle.getAttribute('aria-pressed') !== 'true';
    try {
      localStorage.setItem(preferenceKey, manual ? 'on' : 'off');
    } catch { /* Keep the in-memory override. */ }
    updateControls();
    canvas.focus({ preventScroll: true });
  });

  for (const query of [coarse, fine, hover, landscape]) {
    if (query.addEventListener) query.addEventListener('change', updateControls);
    else query.addListener(updateControls);
  }
  // Capture input before Unity handles it, without swallowing game keys or touches.
  window.addEventListener('keydown', event => {
    if (manual !== null || usingKeyboard || event.composedPath().includes(pageTools)) return;
    usingKeyboard = true;
    updateControls();
  }, true);
  window.addEventListener('touchstart', event => {
    if (manual !== null || !usingKeyboard || event.composedPath().includes(pageTools)) return;
    usingKeyboard = false;
    updateControls();
  }, { capture: true, passive: true });
  updateControls();

  function notify(message) {
    byId('notice').textContent = message;
    byId('notice').hidden = !message;
  }

  function request(command) {
    if (action && command !== 'leave') return;
    action = command;
    code.blur();
    canvas.focus({ preventScroll: true });
  }

  byId('local').onclick = () => request('local');
  byId('create').onclick = () => request('create');
  byId('leave').onclick = byId('cancel').onclick = () => request('leave');
  code.oninput = () => {
    code.value = code.value.toUpperCase().replace(/[^A-Z0-9]/g, '').slice(0, 6);
    notify('');
  };
  byId('menu').onsubmit = event => {
    event.preventDefault();
    if (code.value.length !== 6) {
      notify('Enter the six-character room code');
      code.focus();
      return;
    }
    request('join:' + code.value);
  };

  // Keep the input within the visible area above the mobile keyboard.
  function fit() {
    const viewport = window.visualViewport;
    const keyboardOpen = viewport && viewport.height < window.innerHeight - 1;
    pageTools.hidden = keyboardOpen && document.activeElement === code;
    if (pageTools.hidden) {
      game.style.top = viewport.offsetTop + viewport.height / 2 + 'px';
    } else {
      game.style.top = '';
    }
  }
  code.onfocus = code.onblur = fit;
  if (window.visualViewport) window.visualViewport.addEventListener('resize', fit);

  // The page root keeps Unity, the pads and both corner buttons in fullscreen.
  const page = document.documentElement;
  const fullscreen = byId('fullscreen-toggle');
  const enter = page.requestFullscreen || page.webkitRequestFullscreen;
  const exit = document.exitFullscreen || document.webkitExitFullscreen;
  const isFullscreen = () => (document.fullscreenElement || document.webkitFullscreenElement) === page;
  const iOS = iPad || /iPhone|iPad|iPod/i.test(navigator.userAgent);
  const hint = byId('fullscreen-hint');
  let hintTimeout;

  function fullscreenUnavailable() {
    hint.textContent = iOS ? 'Tap Share, then Add to Home Screen.' : 'Fullscreen is unavailable in this browser.';
    hint.hidden = false;
    clearTimeout(hintTimeout);
    hintTimeout = setTimeout(() => { hint.hidden = true; }, 4500);
  }

  async function fullscreenChanged() {
    const active = isFullscreen();
    if (active === (fullscreen.getAttribute('aria-pressed') === 'true')) return;
    fullscreen.setAttribute('aria-pressed', String(active));
    fullscreen.title = active ? 'Exit fullscreen' : 'Enter fullscreen';
    hint.hidden = true;
    // Let the viewport units and safe-area insets settle before refreshing the layout.
    requestAnimationFrame(() => { fit(); updateControls(); });
    if (!desktop && window.screen.orientation) {
      try {
        if (active) await window.screen.orientation.lock('landscape');
        else window.screen.orientation.unlock();
      } catch { /* Orientation locking is optional on mobile browsers. */ }
    }
  }

  fullscreen.hidden = iOS && navigator.standalone === true;
  fullscreen.addEventListener('click', async () => {
    canvas.focus({ preventScroll: true });
    if (!enter || !exit) return fullscreenUnavailable();
    try {
      if (isFullscreen()) await exit.call(document);
      else await enter.call(page);
    } catch { fullscreenUnavailable(); }
  });
  document.addEventListener('fullscreenchange', fullscreenChanged);
  document.addEventListener('webkitfullscreenchange', fullscreenChanged);
  document.addEventListener('fullscreenerror', fullscreenUnavailable);
  document.addEventListener('webkitfullscreenerror', fullscreenUnavailable);

  function advance() {
    if (byId('advance').hidden) return;
    if (game.dataset.view === 'title') request('start');
    if (game.dataset.view === 'win') request('restart');
  }
  byId('advance').onclick = advance;
  canvas.addEventListener('pointerdown', advance);

  // Buttons use the same bits as GrannyButtons. A held finger never repeats.
  // OR simultaneous direction + throw into one key-down frame.
  for (const button of document.querySelectorAll('[data-key]')) {
    const presses = queues[button.closest('.controls').dataset.player];
    button.addEventListener('pointerdown', event => {
      event.preventDefault();
      if (event.button !== 0) return;
      const key = Number(button.dataset.key);
      const previous = presses.length - 1;
      // Keep separate taps even when the next Unity frame is late.
      if (key === 16 && previous >= 0 && !(presses[previous] & 16)) presses[previous] |= key;
      else if (previous >= 0 && presses[previous] === 16 && key !== 16) presses[previous] |= key;
      else if (presses.length < 16) presses.push(key);
    });
  }
  window.addEventListener('blur', clearPads);
  game.addEventListener('contextmenu', event => {
    if (event.target !== code) event.preventDefault();
  });

  window.GrannyUI = {
    action() { const result = action; action = null; return result; },
    pad(player) { return queues[player].shift() || 0; },
    screen(view, detail) {
      const [player, p1, p2] = detail.split(',');
      const local = view === 'local';
      const phase = local ? detail : view;
      const online = view === 'play' || view === 'title' || view === 'win';
      clearPads();
      action = null;
      game.dataset.view = phase;
      game.dataset.player = online ? player : '';
      byId('menu').hidden = view !== 'menu';
      byId('waiting').hidden = view !== 'waiting';
      byId('leave').hidden = !online;
      pad.classList.toggle('dual', local);
      for (const group of controls) group.hidden = !local && group.dataset.player !== player;
      updateControls();
      notify(view === 'menu' ? detail : '');
      if (view === 'menu') code.value = '';
      if (view === 'waiting') byId('status').textContent = detail ? 'Room code  ' + detail : 'Connecting...';
      if (local) byId('advance').textContent = phase === 'title' ? 'Start' : 'Continue';
      if (view === 'title') byId('advance').textContent =
        (player === '1' ? 'P1  Purple' : 'P2  Yellow') + '  /  Start';
      if (view === 'win') byId('advance').textContent = 'P1 ' + p1 + ' - ' + p2 + ' P2  /  Continue';
    }
  };
})();
