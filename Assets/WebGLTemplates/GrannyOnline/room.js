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
    // A laptop touchscreen can report multiple touch points alongside its trackpad.
    // A mobile UA only fills in missing coarse-pointer support.
    const mobile = !fine.matches && !hover.matches && (coarse.matches || mobileHint);
    const phase = game.dataset.view;
    const show = mobile && landscape.matches && !usingKeyboard && phase === 'play';
    document.body.classList.toggle('touch', mobile);
    game.classList.toggle('with-pads', show);
    pad.hidden = !show;
    if (!show) clearPads();
    byId('advance').hidden = (pad.classList.contains('dual') && !mobile) ||
      (phase !== 'title' && phase !== 'win');
  }

  for (const query of [coarse, fine, hover, landscape]) {
    if (query.addEventListener) query.addEventListener('change', updateControls);
    else query.addListener(updateControls);
  }
  // Capture input before Unity handles it, without swallowing game keys or touches.
  window.addEventListener('keydown', () => {
    if (usingKeyboard) return;
    usingKeyboard = true;
    updateControls();
  }, true);
  window.addEventListener('touchstart', () => {
    if (!usingKeyboard) return;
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
    if (viewport && document.activeElement === code) {
      game.style.top = viewport.offsetTop + viewport.height / 2 + 'px';
    } else {
      game.style.top = '';
    }
  }
  code.onfocus = code.onblur = fit;
  if (window.visualViewport) window.visualViewport.addEventListener('resize', fit);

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
