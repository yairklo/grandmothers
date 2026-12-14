(function () {
  'use strict';
  const byId = id => document.getElementById(id);
  const game = byId('game');
  const code = byId('code');
  const canvas = byId('unity-canvas');
  const touch = navigator.maxTouchPoints > 0 || 'ontouchstart' in window;
  document.body.classList.toggle('touch', touch);
  let action = null;
  const presses = [];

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
    if (game.dataset.view === 'title') request('start');
    if (game.dataset.view === 'win') request('restart');
  }
  byId('advance').onclick = advance;
  canvas.addEventListener('pointerdown', advance);

  // Buttons use the same bits as GrannyButtons. A held finger never repeats.
  // OR simultaneous direction + throw into one key-down frame.
  for (const button of document.querySelectorAll('[data-key]')) {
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
  window.addEventListener('blur', () => { presses.length = 0; });
  game.addEventListener('contextmenu', event => {
    if (event.target !== code) event.preventDefault();
  });

  window.GrannyUI = {
    action() { const result = action; action = null; return result; },
    pad() { return presses.shift() || 0; },
    screen(view, detail) {
      const [player, p1, p2] = detail.split(',');
      const online = view === 'play' || view === 'title' || view === 'win';
      presses.length = 0;
      action = null;
      game.dataset.view = view;
      game.dataset.player = online ? player : '';
      byId('menu').hidden = view !== 'menu';
      byId('waiting').hidden = view !== 'waiting';
      byId('leave').hidden = !online;
      byId('pad').hidden = !touch || view !== 'play';
      byId('advance').hidden = view !== 'title' && view !== 'win';
      notify(view === 'menu' ? detail : '');
      if (view === 'menu') code.value = '';
      if (view === 'waiting') byId('status').textContent = detail ? 'Room code  ' + detail : 'Connecting...';
      if (view === 'title') byId('advance').textContent =
        (player === '1' ? 'P1  Purple' : 'P2  Yellow') + '  /  Start';
      if (view === 'win') byId('advance').textContent = 'P1 ' + p1 + ' - ' + p2 + ' P2  /  Continue';
    }
  };
})();
