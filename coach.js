(() => {
  const game = document.getElementById('game');
  const key = 'granny.coach.seen';
  const tip = document.createElement('div');
  tip.id = 'coach-tip';
  tip.hidden = true;
  tip.setAttribute('role', 'status');
  document.body.append(tip);

  // Keep working for this page when storage is unavailable.
  let seen = false;
  function remember(value) {
    seen = value;
    try {
      if (value) localStorage.setItem(key, '1');
      else localStorage.removeItem(key);
    } catch {}
  }

  const again = document.createElement('button');
  again.type = 'button';
  again.id = 'coach-again';
  again.textContent = 'Show tips again';
  again.onclick = () => {
    remember(false);
    again.textContent = 'Tips on for next round';
  };
  document.querySelector('dialog#help #help-basics .lead').after(again);

  const canvas = document.getElementById('unity-canvas');
  const teams = document.getElementById('teams');
  function placeTip() {
    if (tip.hidden) return;
    tip.classList.toggle('in-gutter', game.classList.contains('with-pads') &&
      (canvas.getBoundingClientRect().top < 28 || teams.matches('.hud:not([hidden])')));
  }
  const layout = new ResizeObserver(placeTip);
  layout.observe(canvas);
  layout.observe(teams);
  layout.observe(game);

  let timer;
  function update() {
    if (game.dataset.view !== 'play') {
      clearTimeout(timer);
      tip.hidden = true;
      return;
    }
    try { seen = localStorage.getItem(key) === '1'; } catch {}
    if (seen) return;
    remember(true);
    again.textContent = 'Show tips again';

    // Guests use the active room rules, regardless of their own menu.
    const extended = game.classList.contains('extended-play') ||
      (!game.dataset.player && document.querySelector('input[name="rules"]:checked')?.value === 'extended');
    const messages = ['Tap to step', 'Watch the cars',
      'Throw when the arrow points at your rival', 'Hit = back to start'];
    if (extended) messages.push('Grab badges for powers', 'Curses hit your rival');

    function next() {
      tip.hidden = !messages.length;
      if (tip.hidden) return;
      tip.textContent = messages.shift();
      placeTip();
      timer = setTimeout(next, 3500);
    }
    next();
  }

  new MutationObserver(update).observe(game, { attributes: true, attributeFilter: ['data-view'] });
  update();
})();
