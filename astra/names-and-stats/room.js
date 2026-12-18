(function () {
  'use strict';
  const byId = id => document.getElementById(id);
  const game = byId('game');
  const teams = byId('teams');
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
  let botAction = null; // the vs Bot choice, which Unity reads with Granny_BotAction
  let roomTag = ''; // the rules to show on the waiting and title screens of a room
  let team = null; // team room state from Unity, see renderTeams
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

  // Less motion only follows the device's own setting.
  const calm = matchMedia('(prefers-reduced-motion: reduce)');
  const showMotion = () => game.classList.toggle('still', calm.matches);
  calm.addEventListener('change', showMotion);
  showMotion();

  function updateControls() {
    const mobile = !desktop && !fine.matches && !hover.matches && (coarse.matches || mobileHint || iPad);
    const phase = game.dataset.view;
    const enabled = manual ?? (mobile && !usingKeyboard);
    // A team player without a side yet has no pad.
    const show = enabled && landscape.matches && phase === 'play' && game.dataset.player !== '0';
    const side = game.dataset.player;
    game.classList.toggle('touch-card', enabled && phase === 'title' &&
      game.classList.contains('extended-card') && ['duel', 'bot'].includes(game.dataset.match));
    byId('controls-help').textContent = enabled
      ? 'Tap arrows to hop • Tap the bag to throw'
      : side === '1' ? 'WASD to hop • G to throw'
      : side === '2' ? 'Arrows to hop • L to throw'
      : 'Purple: WASD + G • Yellow: Arrows + L';
    toggle.setAttribute('aria-pressed', String(enabled));
    toggle.title = enabled ? 'Hide touch controls' : 'Show touch controls';
    document.body.classList.toggle('touch', mobile);
    game.classList.toggle('with-pads', show);
    pad.hidden = !show;
    if (!show) clearPads();
    byId('advance').hidden = (!game.classList.contains('extended-card') && !game.classList.contains('has-stats') &&
      pad.classList.contains('dual') && !(manual ?? mobile)) ||
      (phase !== 'title' && phase !== 'win') || (team !== null && !team.host);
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

  // How to play. Unity listens on the whole page: it starts a Classic round on any key or click
  // and leaves a room on Escape. While the page is open none of that reaches it, and a key that
  // went down before it opened still reports its release. Registered before every other key
  // listener, so that it comes first.
  const help = byId('help');
  const helpBody = help.querySelector('.help-body');
  const helpKeys = new Set();
  let helpReturn = null;
  for (const type of ['keydown', 'keypress', 'keyup']) window.addEventListener(type, event => {
    const key = event.code || event.key;
    if (help.open && type === 'keydown') helpKeys.add(key);
    if (!helpKeys.has(key)) return;
    event.stopImmediatePropagation();
    if (type === 'keyup') helpKeys.delete(key);
    if (help.open && type === 'keydown' && event.key === 'Escape') {
      event.preventDefault();
      closeHelp();
    }
  }, true);
  window.addEventListener('blur', () => helpKeys.clear());

  function openHelp(at, opener, byKeyboard) {
    if (help.open) return;
    // The keyboard goes back where it came from, or to the game.
    helpReturn = opener && (byKeyboard || opener.closest('#menu')) ? opener : canvas;
    if (help.showModal) help.showModal();
    else help.setAttribute('open', '');
    const section = at && byId('help-' + at);
    helpBody.scrollTop = section ? section.offsetTop - helpBody.offsetTop : 0;
    (section ? section.querySelector('h3') : helpBody).focus({ preventScroll: true });
    markSection();
  }

  // The focus goes back at once: the dialog's own close event comes later than the next key.
  function closeHelp() {
    if (!help.open) return;
    if (help.close) help.close();
    else help.removeAttribute('open');
    const back = helpReturn && helpReturn.getClientRects().length ? helpReturn : canvas;
    helpReturn = null;
    back.focus({ preventScroll: true });
  }
  // A press in the page is never a press on the game. One outside it, on the dark backdrop, closes it.
  for (const type of ['pointerdown', 'pointerup', 'mousedown', 'mouseup', 'touchstart', 'touchend', 'click'])
    help.addEventListener(type, event => event.stopPropagation());
  help.addEventListener('click', event => { if (event.target === help) closeHelp(); });
  for (const button of help.querySelectorAll('.help-close')) button.onclick = closeHelp;
  for (const link of help.querySelectorAll('nav a')) link.onclick = event => {
    event.preventDefault();
    const section = document.querySelector(link.getAttribute('href'));
    helpBody.scrollTo({ top: section.offsetTop - helpBody.offsetTop, behavior: calm.matches ? 'auto' : 'smooth' });
    section.querySelector('h3').focus({ preventScroll: true });
  };
  // The bar shows where the reader is.
  function markSection() {
    const links = [...help.querySelectorAll('nav a')];
    const end = helpBody.scrollTop + helpBody.clientHeight >= helpBody.scrollHeight - 2;
    let current = links[0];
    if (end) current = links[links.length - 1];
    else for (const link of links)
      if (document.querySelector(link.getAttribute('href')).offsetTop - helpBody.offsetTop <= helpBody.scrollTop + 40) current = link;
    for (const link of links) link.toggleAttribute('aria-current', link === current);
  }
  helpBody.addEventListener('scroll', markSection, { passive: true });

  for (const opener of document.querySelectorAll('.help-open')) {
    opener.addEventListener('click', event => openHelp(opener.dataset.help, opener, event.detail === 0));
    if (!game.contains(opener) || opener.closest('#menu')) continue;
    // The "?" before a round is no press on the game either, and leaves the keyboard with it.
    for (const type of ['pointerdown', 'pointerup', 'mousedown', 'mouseup', 'touchstart', 'touchend', 'click'])
      opener.addEventListener(type, event => event.stopPropagation());
    opener.addEventListener('mousedown', event => event.preventDefault());
  }

  // Pictures the page already draws: the mode icons of the menu and the two corner buttons.
  for (const spot of help.querySelectorAll('[data-copy]')) {
    const source = document.querySelector(`[data-mode="${spot.dataset.copy}"] svg, #${spot.dataset.copy} svg`);
    if (source) spot.append(source.cloneNode(true));
  }

  // One wave of traffic, from ChaosMath.TrafficWave with the numbers of ChaosSettings.asset.
  (function drawWave() {
    const delay = 20, rise = 140, hold = 8, fall = 40, rest = 42, span = 270;
    const smooth = (x, length) => { const t = Math.min(1, Math.max(0, x / length)); return t * t * (3 - 2 * t); };
    const level = time => {
      let x = time - delay;
      if (x <= 0) return 0;
      x %= rise + hold + fall + rest;
      const up = x < rise + hold ? smooth(x, rise) : 1 - smooth(x - rise - hold, fall);
      return up * up;
    };
    let path = 'M0 44';
    for (let time = 0; time < span; time += 3) path += `V${(44 - 40 * level(time + 1.5)).toFixed(1)}H${time + 3}`;
    const shape = document.createElementNS('http://www.w3.org/2000/svg', 'path');
    shape.setAttribute('d', path + 'V44Z');
    help.querySelector('.wave').append(shape);
  })();

  function notify(message) {
    byId('notice').textContent = message;
    byId('notice').hidden = !message;
  }

  // The host's bot buttons in a team lobby are tapped quickly: their commands wait in line,
  // one for each time Unity asks. Everything else has one place, and comes after them.
  const taps = [];
  const choice = command => (/^bot=:\d|^bots:(?=easy|medium|hard)/.exec(command) || [])[0];

  function tap(command) {
    // Only the last of several choices in a row for the same thing matters.
    if (taps.length && choice(command) && choice(command) === choice(taps[taps.length - 1])) taps.pop();
    if (taps.length < 16) taps.push(command);
  }

  function request(command) {
    if (/^bot[-+=]:|^bots:/.test(command)) return tap(command);
    if ((action || botAction) && command !== 'leave') return;
    if (command === 'leave') taps.length = 0;
    if (command.startsWith('bot:')) botAction = command;
    else action = command;
    code.blur();
    for (const input of nameInputs) input.blur();
    canvas.focus({ preventScroll: true });
  }

  // Choosing a granny. Same order as GrannyCharacter in Unity and the columns of Grannies.png.
  const grannies = [
    { name: 'Shoshana', power: 'Good pickups last 50% longer' },
    { name: 'Zelda', power: 'A double hop every 8 seconds' },
    { name: 'Rosa', power: 'Aim arrow slows near a rival' },
    { name: 'Pnina', power: 'Every third throw is a pair, slower reload' },
    { name: 'Mazal', power: 'Helmet blocks a car, new after every fall' },
    { name: 'Tzipora', power: 'Back on her feet 40% sooner' }
  ];
  // What this device asks for: its player, and the second player of a local game.
  const wishes = [1, 2].map(player =>
    Number(recall('character-' + player, grannies.map((_, index) => String(index)), '0')));
  let playing = []; // who each slot really plays, from Unity. -1 or missing: nobody, or not known yet
  let rival = ''; // what to call the other side
  let botGame = false; // the last screen may be one of vs Bot, see versus
  let botWho = Number(recall('bot-character', grannies.map((_, index) => String(index)), '-1')); // -1: random
  let asking = 0; // team rooms: a new wish shows at once, until the host had time to answer
  const picker = game.querySelector('.picker');
  const pickers = [picker, picker.cloneNode(true)];
  picker.after(pickers[1]);
  pickers[1].dataset.side = 2;
  const teamPicker = byId('team-picker');
  const thumbs = grannies.map((granny, who) => {
    const thumb = element('button', '', 'portrait');
    thumb.type = 'button';
    thumb.setAttribute('role', 'radio');
    thumb.style.setProperty('--who', who);
    thumb.onclick = () => choose(0, who);
    teamPicker.firstElementChild.append(thumb);
    return thumb;
  });

  const known = who => who >= 0 && who < grannies.length;
  // An offline team game starts with the same screen as vs Bot. Its team state tells them apart.
  const versus = () => botGame && team === null;
  const isBot = slot => team !== null && (team.bots >> slot & 1) === 1;
  // A bot gives way to a person, so only people hold their granny.
  const takenBy = slot => playing.filter((who, mate) => mate !== slot && mate % 2 === slot % 2 && known(who) && !isBot(mate));
  // Two on one team never play the same granny, so there the host has the last word.
  const mine = () => !asking && known(playing[team.you]) ? playing[team.you] : wishes[0];

  function choose(seat, who) {
    if (team && takenBy(team.you).includes(who)) return;
    wishes[seat] = who;
    remember('character-' + (seat + 1), String(who));
    clearTimeout(asking);
    asking = team ? setTimeout(answered, 2000) : 0;
    renderCharacters();
  }

  function answered() {
    clearTimeout(asking);
    asking = 0;
    renderCharacters();
  }

  function chooseBot(step) {
    const places = grannies.length + 1; // Random comes before the first one
    botWho = (botWho + 1 + step + places) % places - 1;
    remember('bot-character', botWho < 0 ? 'random' : String(botWho));
    renderCharacters();
  }

  // The host changes a team's bot. Her new granny shows at once, like the player's own.
  const botAsks = new Map();
  let botTimer = 0;
  const botPlays = slot => botAsks.has(slot) ? botAsks.get(slot) : playing[slot];

  function nextGranny(slot) {
    const held = takenBy(slot);
    let who = known(botPlays(slot)) ? botPlays(slot) : -1;
    do who = (who + 1) % grannies.length; while (held.includes(who));
    botAsks.set(slot, who);
    clearTimeout(botTimer);
    botTimer = setTimeout(() => { botAsks.clear(); renderCharacters(); }, 2000);
    request('bot=:' + slot + ':' + who);
    renderCharacters();
  }

  function write(node, text) {
    if (node.textContent !== text) node.textContent = text;
  }

  function describe(box, text, who, note) {
    const [name, power] = box.querySelector('p').children;
    write(name, text);
    write(power, note || grannies[who].power);
  }

  // On the title screen each side shows its granny: the ones chosen here with arrows (the
  // bot's too), an opponent's as a label. A team room has one picker, inside its lobby.
  function renderPickers() {
    const title = game.dataset.view === 'title';
    const you = Number(game.dataset.player); // 1 or 2, 0 in local play
    const focused = document.activeElement;
    pickers.forEach((box, slot) => {
      const own = !you || you === slot + 1;
      const seat = you ? 0 : slot;
      const bot = !own && versus();
      const random = bot && botWho < 0;
      const who = own ? wishes[seat] : bot && !random ? botWho : playing[slot];
      box.hidden = !title || team !== null || game.dataset.player === '0' || !known(who);
      if (box.hidden) return;
      box.classList.toggle('label', !own && !bot);
      box.classList.toggle('bot', bot);
      box.classList.toggle('random', random);
      box.setAttribute('aria-label', sideName(slot + 1) + (own ? ': choose your granny' : bot ? ": choose the bot's granny" : ''));
      for (const button of box.querySelectorAll('button')) {
        const step = Number(button.dataset.step);
        button.hidden = !own && !bot;
        button.onclick = () => bot ? chooseBot(step) : choose(seat, (wishes[seat] + step + grannies.length) % grannies.length);
      }
      box.querySelector('.portrait').onclick = own || bot ? () => box.querySelector('[data-step="1"]').click() : null;
      box.style.setProperty('--who', who);
      // Classic has room for one line only.
      const onlineRival = !own && !bot && slotNames[slot] ? slotNames[slot] + ': ' : rival;
      describe(box, (own ? '' : onlineRival) + grannies[who].name, who,
        random && (game.classList.contains('extended-card') ? 'Random every round' : 'Random'));
    });
    teamPicker.hidden = !title || team === null || team.you < 0;
    if (!teamPicker.hidden) {
      const who = mine();
      const taken = takenBy(team.you);
      teamPicker.dataset.side = team.you % 2 + 1;
      thumbs.forEach((thumb, index) => {
        const gone = index !== who && taken.includes(index);
        thumb.setAttribute('aria-checked', String(index === who));
        thumb.setAttribute('aria-disabled', String(gone));
        thumb.setAttribute('aria-label', grannies[index].name + (gone ? ', taken' : ''));
        thumb.tabIndex = index === who ? 0 : -1;
      });
      describe(teamPicker, grannies[who].name, who);
    }
    if (focused && focused.closest('.picker') && !focused.getClientRects().length) canvas.focus({ preventScroll: true });
  }

  // Screen, roster and cast can arrive in separate callbacks. Use the actual
  // cast (including the bot and team substitutions), never the picker wishes.
  const champion = element('div', '', 'champion');
  byId('round-card').after(champion);

  function winners(side, slots) {
    const row = element('div', '', 'winners');
    for (const slot of slots) {
      const who = playing[slot];
      if (!known(who)) continue;
      const face = element('span', '', 'portrait');
      face.dataset.side = side;
      face.style.setProperty('--who', who);
      face.setAttribute('role', 'img');
      face.setAttribute('aria-label', sideName(side) + ' ' + grannies[who].name);
      row.append(face);
    }
    return row;
  }

  function renderCharacters() {
    const side = Number(game.dataset.champion);
    champion.hidden = !side || !known(playing[side - 1]);
    if (!champion.hidden) {
      champion.dataset.side = side;
      champion.replaceChildren(winners(side, [side - 1]));
    }
    renderPickers();
    renderTeams();
  }

  // Keys belong to the picker or the team lobby while the focus is in it. Unity listens on the
  // whole page, starts a Classic round on any key and leaves a room on Escape, so they must
  // not get there, and neither must the Tab that leads there. A key that went to Unity still reports its release to it.
  const kept = new Set();
  function keepKeys(event) {
    const key = event.code || event.key;
    const box = event.target.closest && event.target.closest('.picker, #teams, #help-title, #stats-screen');
    if (event.type === 'keydown') {
      const choosing = [...game.querySelectorAll('.picker button, #teams button, #help-title, #stats-screen button')].some(one => one.getClientRects().length);
      if (box || (event.key === 'Tab' && choosing) || (event.repeat && kept.has(key))) kept.add(key);
      else kept.delete(key);
    }
    if (!kept.has(key)) return;
    event.stopImmediatePropagation();
    if (event.type === 'keyup') kept.delete(key);
    if (event.type !== 'keydown' || !box) return;
    if (event.key === 'Escape') canvas.focus({ preventScroll: true });
    const step = { ArrowLeft: -1, ArrowUp: -1, ArrowRight: 1, ArrowDown: 1 }[event.key];
    // The bot level is a set of radio buttons, which know the arrows themselves.
    const own = event.target.closest('.picker');
    if (!step || !own) return;
    event.preventDefault();
    if (own !== teamPicker) return own.querySelector(`[data-step="${step}"]`).click();
    const taken = takenBy(team.you);
    let who = mine();
    do who = (who + step + grannies.length) % grannies.length; while (taken.includes(who));
    choose(0, who);
    thumbs[who].focus({ preventScroll: true });
  }
  for (const type of ['keydown', 'keypress', 'keyup']) window.addEventListener(type, keepKeys, true);
  window.addEventListener('blur', () => kept.clear());

  // A press on a picker, the lobby or the stats card is never a press on the game, and leaves the keyboard with the game.
  const statsScreen = byId('stats-screen');
  for (const box of [...pickers, teams, statsScreen]) {
    for (const type of ['pointerdown', 'pointerup', 'mousedown', 'mouseup', 'touchstart', 'touchend', 'click'])
      box.addEventListener(type, event => event.stopPropagation());
    box.addEventListener('mousedown', event => event.preventDefault());
    box.addEventListener('click', event => {
      if (event.detail && box.contains(document.activeElement)) canvas.focus({ preventScroll: true });
    });
  }

  // Player names: max 12 characters, trimmed, no control characters, saved in localStorage.
  const defaultGrannyNames = [
    'Savta Bea', 'Nana Dot', 'Bibi Ruth', 'Gigi Lou',
    'Yaya Mae', 'Oma Ada', 'Nonna Ida', 'Grammy Jo',
    'Mimi Fay', 'Bubbe Riv', 'Mema Eve', 'Abuela Sol'
  ];
  const nameInputs = [byId('player-name'), byId('player2-name')];
  let slotNames = [];

  function sanitizeName(raw) {
    return String(raw || '')
      .replace(/[\u0000-\u001F\u007F-\u009F]/g, c => /[\t\r\n]/.test(c) ? ' ' : '')
      .replace(/\s+/g, ' ')
      .trim()
      .slice(0, 12)
      .trim();
  }

  function randomGrannyName(avoid) {
    const pool = defaultGrannyNames.filter(n => n !== avoid);
    return pool[Math.floor(Math.random() * pool.length)];
  }

  function loadPlayerName(seat, avoid) {
    try {
      const saved = sanitizeName(localStorage.getItem('granny-crossing.name-' + (seat + 1)));
      if (saved) return saved;
    } catch { /* Storage may be disabled. */ }
    const picked = randomGrannyName(avoid);
    remember('name-' + (seat + 1), picked);
    return picked;
  }

  const playerNameValues = [];
  playerNameValues[0] = loadPlayerName(0, '');
  playerNameValues[1] = loadPlayerName(1, playerNameValues[0]);
  nameInputs.forEach((input, seat) => {
    input.value = playerNameValues[seat];
    input.addEventListener('input', () => {
      const stripped = input.value.replace(/[\u0000-\u001F\u007F-\u009F]/g, c => /[\t\r\n]/.test(c) ? ' ' : '').slice(0, 12);
      if (input.value !== stripped) input.value = stripped;
      const clean = sanitizeName(stripped);
      if (clean) {
        playerNameValues[seat] = clean;
        remember('name-' + (seat + 1), clean);
      }
    });
    input.addEventListener('blur', () => {
      const clean = sanitizeName(input.value) || randomGrannyName(playerNameValues[1 - seat]);
      playerNameValues[seat] = clean;
      input.value = clean;
      remember('name-' + (seat + 1), clean);
    });
  });

  // The start menu: pick a mode, then its options. Every step has the rules
  // above and the buttons that start or open the game below.
  const menu = byId('menu');
  const modes = {
    local: { title: 'Local 2P', hint: 'Two players, one device', focus: () => byId('local') },
    bot: { title: 'vs Bot', hint: 'Pick your side, then a level to start', focus: () => menu.querySelector(`[data-bot="${botLevel}"]`) },
    online: { title: 'Online', hint: 'Create a room or join one', focus: () => byId('create') },
    teams: { title: 'Teams', hint: 'With friends, with bots, or both', focus: () => byId('team-random') }
  };
  const rules = [...document.getElementsByName('rules')];
  let ruleset = recall('rules', ['classic', 'extended'], 'classic');
  const botSides = [...document.getElementsByName('bot-side')];
  let botSide = recall('bot-side', ['purple', 'yellow'], 'purple');
  let botLevel = recall('bot-level', ['easy', 'medium', 'hard'], 'medium');

  function recall(key, allowed, fallback) {
    try {
      const saved = localStorage.getItem('granny-crossing.' + key);
      if (allowed.includes(saved)) return saved;
    } catch { /* Storage may be disabled. */ }
    return fallback;
  }

  function remember(key, value) {
    try {
      localStorage.setItem('granny-crossing.' + key, value);
    } catch { /* Keep the choice for this page. */ }
  }

  const withRules = command => command + (ruleset === 'extended' ? '+x' : '');

  // step is 'home' or a mode.
  function showStep(step) {
    menu.dataset.step = step;
    for (const part of menu.querySelectorAll('[data-steps]'))
      part.hidden = !part.dataset.steps.split(' ').includes(step);
    const mode = modes[step];
    if (!mode) return;
    byId('menu-mode').textContent = mode.title;
    byId('menu-hint').textContent = mode.hint;
    for (const rule of rules) rule.checked = rule.value === ruleset;
    for (const side of botSides) side.checked = side.value === botSide;
    for (const level of menu.querySelectorAll('[data-bot]'))
      level.classList.toggle('yellow', level.dataset.bot === botLevel);
  }

  function back() {
    const from = menu.dataset.step;
    notify('');
    showStep('home');
    menu.querySelector(`[data-mode="${from}"]`).focus({ preventScroll: true });
  }

  for (const button of menu.querySelectorAll('[data-mode]')) button.onclick = () => {
    notify('');
    showStep(button.dataset.mode);
    modes[button.dataset.mode].focus().focus({ preventScroll: true });
  };
  for (const rule of rules) rule.onchange = () => remember('rules', ruleset = rule.value);
  for (const side of botSides) side.onchange = () => remember('bot-side', botSide = side.value);
  for (const level of menu.querySelectorAll('[data-bot]')) level.onclick = () => {
    remember('bot-level', botLevel = level.dataset.bot);
    request(withRules('bot:' + botLevel + (botSide === 'yellow' ? ':2' : '')));
  };
  byId('menu-back').onclick = back;
  byId('local').onclick = () => request(withRules('local'));
  byId('create').onclick = () => request(withRules('create'));
  // Team rooms: the host picks Random (auto-balanced) or Choose (players pick a side).
  // Solo needs no room: Unity opens the same lobby offline, with bots in the other places.
  // All three carry the last bot level, for the bots of that lobby.
  for (const kind of ['random', 'choose', 'solo'])
    byId('team-' + kind).onclick = () => request(withRules('team:' + kind + ':' + botLevel));
  window.addEventListener('keydown', event => {
    if (menu.hidden) return;
    if (event.key === 'Escape' && menu.dataset.step !== 'home') back();
    // A held Enter must not run through the next step's focused button.
    else if (event.key === 'Enter' && event.repeat) event.preventDefault();
  });

  // Links such as ?mode=teams or ?join=HG7UE2 open a step or fill in the code
  // once, when the menu first appears. They never start a game.
  const link = new URLSearchParams(location.search);
  let linked = false;
  function followLink() {
    if (linked) return;
    linked = true;
    const mode = link.get('mode');
    const room = (link.get('join') || '').toUpperCase();
    if (modes.hasOwnProperty(mode)) showStep(mode);
    if (!/^[A-Z0-9]{6}$/.test(room)) return;
    if (byId('join-form').hidden) showStep('home');
    code.value = room;
    byId('join').focus({ preventScroll: true });
  }

  byId('leave').onclick = byId('cancel').onclick = () => request('leave');
  code.oninput = () => {
    code.value = code.value.toUpperCase().replace(/[^A-Z0-9]/g, '').slice(0, 6);
    notify('');
  };
  byId('join-form').onsubmit = event => {
    event.preventDefault();
    if (code.value.length !== 6) {
      notify('Enter the six-character room code');
      code.focus();
      return;
    }
    request('join:' + code.value);
  };

  // Keep the code field focused while Join is pressed: blurring it would move
  // the page (see fit) between the press and the click.
  byId('join').addEventListener('mousedown', event => event.preventDefault());

  // Centre the active text input in the visible area above the mobile keyboard.
  const textInputs = [code, ...nameInputs];
  function fit() {
    const viewport = window.visualViewport;
    const keyboardOpen = viewport && viewport.height < window.innerHeight - 1;
    const active = textInputs.includes(document.activeElement) ? document.activeElement : null;
    pageTools.hidden = Boolean(keyboardOpen && active);
    if (pageTools.hidden) {
      const field = active.getBoundingClientRect();
      const board = game.getBoundingClientRect();
      const offset = field.top + field.height / 2 - board.top - board.height / 2;
      game.style.top = viewport.offsetTop + viewport.height / 2 - offset + 'px';
    } else {
      game.style.top = '';
    }
  }
  for (const input of textInputs) input.addEventListener('focus', fit);
  for (const input of textInputs) input.addEventListener('blur', fit);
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
    if (byId('advance').hidden || byId('advance').disabled) return;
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
    if (!textInputs.includes(event.target)) event.preventDefault();
  });

  const rulesName = name => name === 'extended' ? 'Extended rules' : 'Classic rules';
  const sideName = side => side === 1 ? 'Purple' : 'Yellow';
  const slotName = slot => (slot % 2 ? 'Y' : 'P') + (Math.floor(slot / 2) + 1);

  function element(tag, text, className) {
    const node = document.createElement(tag);
    if (text) node.textContent = text;
    if (className) node.className = className;
    return node;
  }

  function press(text, name, action, className) {
    const button = element('button', text, className);
    button.type = 'button';
    if (name) button.setAttribute('aria-label', name);
    button.onclick = action;
    return button;
  }

  // The lobby of a team room, also the side picker of a newcomer during a round. Its parts stay
  // in place between updates: one may hold the focus, or be under a finger that is still down.
  const lobby = {
    names: element('div', '', 'names'), title: element('h2'), rules: element('p', '', 'rules'),
    status: element('p', '', 'status'), sides: element('div', '', 'sides'), bar: element('div', '', 'bots')
  };
  lobby.names.append(lobby.title, lobby.rules);
  const columns = [1, 2].map(side => {
    const box = element('div', '', 'side side-' + side);
    const head = element('div', '', 'head');
    const count = element('strong');
    const join = press('Join', 'Join ' + sideName(side), () => request('pick:' + side));
    const add = press('+ Bot', 'Add a bot to ' + sideName(side), () => request('bot+:' + side), 'add');
    const list = element('ol');
    head.append(count);
    box.append(head, list);
    lobby.sides.append(box);
    return { side, head, count, join, add, list };
  });
  const rows = Array.from({ length: 8 }, (_, slot) => {
    const row = element('li');
    const face = element('span', '', 'portrait');
    const change = press('', '', () => nextGranny(slot), 'change');
    const name = element('span', '', 'name');
    const remove = press('', '', () => request('bot-:' + slot), 'remove');
    face.dataset.side = slot % 2 + 1;
    face.setAttribute('aria-hidden', 'true');
    row.style.gridRow = Math.floor(slot / 2) + 1;
    return { row, face, change, name, remove };
  });
  const fill = press('Fill', '', () => request('bots:fill'));
  fill.append(element('small', 'with bots'));
  const clear = press('Remove', '', () => request('bots:clear'));
  clear.append(element('small', 'all bots'));
  const levels = element('fieldset', '', 'pair');
  levels.append(element('legend', 'Bot level'));
  for (const level of ['easy', 'medium', 'hard']) {
    const label = element('label');
    const radio = element('input');
    const text = element('span', level);
    radio.type = 'radio';
    radio.name = 'lobby-level';
    radio.value = level;
    radio.onchange = () => {
      remember('bot-level', botLevel = level);
      request('bots:' + level);
    };
    text.append(element('small', 'bots'));
    label.append(radio, text);
    levels.append(label);
  }
  lobby.bar.setAttribute('role', 'group');
  lobby.bar.setAttribute('aria-label', 'Bots');
  lobby.bar.append(levels, fill, clear);

  // Makes these the children of the box, without moving the ones already in place.
  function arrange(box, nodes) {
    for (const node of [...box.children]) if (!nodes.includes(node)) node.remove();
    nodes.forEach((node, index) => {
      if (box.children[index] !== node) box.insertBefore(node, box.children[index] || null);
    });
  }

  // The granny to show for a slot: in the lobby with the changes made here.
  const castOf = slot => game.dataset.view !== 'title' ? playing[slot] :
    slot === team.you ? mine() : isBot(slot) ? botPlays(slot) : playing[slot];
  const resolvedName = slot => slotNames[slot] || (team && team.names && team.names[slot]) || '';
  const seatText = slot => {
    const custom = resolvedName(slot);
    if (custom) return custom + (slot === team.you ? ' (you)' : '');
    return slotName(slot) + (known(castOf(slot)) ? ' ' + grannies[castOf(slot)].name : '') +
      (slot === team.you ? ' (you)' : isBot(slot) ? ' (bot)' : '');
  };

  function lobbyStatus(controls, people) {
    if (team.you < 0) return 'Pick a side to join';
    if (!team.host) return 'Waiting for the host to start';
    if (!controls) return team.ready ? '' : 'Waiting for players on both teams';
    if (!team.ready) return team.solo ? 'Both teams need a player: add a bot'
      : people > 1 ? 'Both teams need a player: wait for friends or add a bot'
      : 'Wait for friends, or fill both teams with bots';
    if (!team.solo && people === 1) return 'Friends can still join with the code';
    return team.bots ? 'Tap a bot to change her' : '';
  }

  function renderLobby(sides) {
    // Only the host hears the level. An older Unity never sends one and knows no bots.
    const controls = team.host && team.level !== '' && game.dataset.view === 'title';
    const card = game.classList.contains('extended-card');
    const focused = teams.contains(document.activeElement) ? document.activeElement : null;
    arrange(teams, [lobby.names, lobby.status, lobby.sides, teamPicker, ...(controls ? [lobby.bar] : [])]);
    write(lobby.title, team.solo ? 'Teams with bots' : card ? 'Room ' + team.code :
      'Team room ' + team.code + ' / ' + (team.mode === 'choose' ? 'Choose teams' : 'Random teams'));
    write(lobby.rules, rulesName(team.rules));
    const people = sides[1].concat(sides[2]).filter(slot => !isBot(slot)).length;
    write(lobby.status, lobbyStatus(controls, people));
    for (const { side, head, count, join, add, list } of columns) {
      write(count, sideName(side) + ' ' + sides[side].length + '/4');
      arrange(head, [count, ...(team.picks.includes(side) ? [join] : []), ...(controls ? [add] : [])]);
      add.disabled = sides[side].length === 4;
      arrange(list, sides[side].map(slot => rows[slot].row));
      for (const slot of sides[side]) {
        const { row, face, change, name, remove } = rows[slot];
        const who = castOf(slot);
        row.className = slot === team.you ? 'you' : isBot(slot) ? 'bot' : '';
        write(name, seatText(slot));
        face.hidden = !known(who);
        face.style.setProperty('--who', who);
        if (controls && isBot(slot)) {
          const bot = slotName(slot) + ' bot' + (known(who) ? ', ' + grannies[who].name : '');
          change.setAttribute('aria-label', bot + ': next granny');
          remove.setAttribute('aria-label', 'Remove ' + bot);
          arrange(change, [face]);
          arrange(row, [change, remove, name]);
        } else arrange(row, [face, name]);
      }
    }
    fill.disabled = sides[1].length + sides[2].length === 8;
    clear.disabled = !team.bots;
    // A choice still on its way to Unity stays chosen.
    if (!taps.some(command => /^bots:[emh]/.test(command)))
      for (const radio of levels.querySelectorAll('input')) radio.checked = radio.value === team.level;
    game.classList.toggle('hosting', controls);
    // The focused button is gone with its bot, or has nothing left to do: stay nearby.
    if (focused && (!focused.isConnected || focused.disabled)) {
      const row = rows.findIndex(({ change, remove }) => focused === change || focused === remove);
      const next = [row >= 0 ? columns[row % 2].add : null, focused === fill ? clear : fill]
        .find(button => button && button.isConnected && !button.disabled);
      (next || canvas).focus({ preventScroll: true });
    }
  }

  // The winning team at the end of a round.
  function renderWin(sides) {
    const parts = [];
    if (team.winner && team.rules === 'extended') {
      const [, purple, yellow] = game.dataset.score.split(',');
      parts.push(element('h2', 'Purple ' + purple + ' – ' + yellow + ' Yellow'));
    } else if (team.winner) parts.push(element('h2', sideName(team.winner) + ' team wins', 'side-' + team.winner));
    const podium = team.winner && winners(team.winner, sides[team.winner]);
    if (podium && podium.childElementCount) parts.push(podium);
    else {
      const lists = element('div', '', 'sides');
      for (const side of [1, 2]) {
        const column = element('div', '', 'side side-' + side);
        const list = element('ol');
        for (const slot of sides[side]) list.append(element('li', seatText(slot), slot === team.you ? 'you' : ''));
        column.append(element('strong', sideName(side) + ' ' + sides[side].length + '/4'), list);
        lists.append(column);
      }
      parts.push(lists);
    }
    if (!team.host) parts.push(element('p', 'Waiting for the host to continue'));
    teamPicker.before(...parts);
  }

  // Lobby (title), side picker for a newcomer, a compact HUD during play and
  // the winning team at the end of a round. Unity sends the state as JSON.
  function renderTeams() {
    const view = game.dataset.view;
    const shown = team !== null && (view === 'title' || view === 'play' || view === 'win');
    const hud = shown && view === 'play' && team.you >= 0;
    const choosing = shown && !hud && view !== 'win';
    byId('room-rules').textContent = rulesName(roomTag);
    byId('room-rules').hidden = shown || !roomTag; // the lobby names them itself
    game.classList.toggle('teams', shown);
    game.classList.toggle('lobby', choosing);
    game.classList.remove('hosting');
    teams.hidden = !shown;
    if (!choosing) {
      const held = teams.contains(document.activeElement);
      for (const part of [...teams.children]) if (part !== teamPicker) part.remove();
      if (held) canvas.focus({ preventScroll: true });
    }
    if (!shown) return;
    const sides = { 1: [], 2: [] };
    for (let slot = 0; slot < 8; slot++)
      if (team.mask & (1 << slot)) sides[slot % 2 ? 2 : 1].push(slot);
    const you = team.you >= 0 ? (resolvedName(team.you) || slotName(team.you) + ' ' + sideName(team.you % 2 ? 2 : 1)) : 'no side yet';
    teams.className = hud ? 'hud' : choosing ? 'room' : 'panel';
    teams.classList.toggle('host', team.host);
    teams.classList.toggle('extended', team.rules === 'extended');
    if (hud) teamPicker.before(element('span', sideName(1) + ' ' + sides[1].length, 'side-1'), element('span', 'You: ' + you),
      element('span', sides[2].length + ' ' + sideName(2), 'side-2'));
    else if (choosing) renderLobby(sides);
    else renderWin(sides);
    const button = byId('advance');
    button.disabled = team.host && view === 'title' && !team.ready;
    if (team.host && view === 'title') button.textContent = game.classList.contains('hosting') ? 'Start' :
      game.classList.contains('extended-card') ? 'Start room' : 'Start  /  You: ' + you;
    if (team.host && view === 'win') {
      const [, p1, p2] = (game.dataset.score || '').split(',');
      button.textContent = game.classList.contains('has-stats') ? 'Continue'
        : sideName(1) + ' ' + p1 + ' - ' + p2 + ' ' + sideName(2) + '  /  Continue';
    }
  }

  // End-of-round stats screen: compact table, portrait, awards and This round / All rounds toggle.
  let roundStats = null;
  let statsScope = 'round';
  const statsScopeButtons = [...byId('stats-scope').querySelectorAll('button')];
  for (const button of statsScopeButtons) {
    button.onclick = () => {
      statsScope = button.dataset.scope;
      renderStats();
    };
  }

  function formatTenths(tenths) {
    if (!tenths || tenths <= 0) return '—';
    const whole = Math.floor(tenths / 10);
    const frac = tenths % 10;
    if (whole >= 60) {
      const mins = Math.floor(whole / 60);
      const secs = whole % 60;
      return `${mins}:${secs < 10 ? '0' : ''}${secs}.${frac}`;
    }
    return `${whole}.${frac}s`;
  }

  function makeCell(tag, text, className) {
    const cell = element(tag, '', className);
    cell.textContent = text;
    return cell;
  }

  function renderStats() {
    const show = Boolean(roundStats && game.dataset.view === 'win');
    game.classList.toggle('has-stats', show);
    statsScreen.hidden = !show;
    if (!show) {
      updateControls();
      return;
    }

    const s = roundStats;
    const isTotal = statsScope === 'total';
    const ext = Boolean(s.extended);
    for (const button of statsScopeButtons) {
      button.setAttribute('aria-pressed', String(button.dataset.scope === statsScope));
    }

    const winner = (s.players || []).find(p => p.slot === s.winnerSlot);
    const winnerName = winner ? (slotNames[winner.slot] || winner.name) : sideName(s.winnerTeam || 1);
    const youTeam = s.you >= 0 ? (s.you % 2 ? 2 : 1) : 0;
    const outcomeText = s.teams
      ? (youTeam ? (youTeam === s.winnerTeam ? 'Your team won' : 'Your team lost') + ' • ' : '') + sideName(s.winnerTeam) + ' wins'
      : (youTeam ? (youTeam === s.winnerTeam ? 'You won' : 'You lost') + ' • ' : '') + winnerName + ' wins';
    byId('stats-outcome').textContent = outcomeText;
    byId('stats-sub').textContent = `Round ${s.round} • ${winnerName} crossed in ${formatTenths(s.crossTime)} • ${ext ? 'Extended' : 'Classic'}`;

    const scoreBox = byId('stats-score');
    scoreBox.replaceChildren(
      element('span', `Purple ${s.purpleWins}`, 'chip side-1'),
      element('span', '–', 'dash'),
      element('span', `${s.yellowWins} Yellow`, 'chip side-2')
    );

    // Awards strip: only awards that someone actually earned.
    const awardsBox = byId('stats-awards');
    const awards = Array.isArray(s.awards) ? s.awards : [];
    awardsBox.hidden = awards.length === 0;
    awardsBox.replaceChildren(...awards.map(a => {
      const pill = element('div', '', 'award side-' + a.team);
      const name = slotNames[a.slot] || a.name;
      pill.append(
        element('strong', a.title),
        element('span', `${name}${a.detail ? ' · ' + a.detail : ''}`)
      );
      return pill;
    }));

    // Stats table
    const table = byId('stats-table');
    const thead = table.tHead;
    const tbody = table.tBodies[0];
    const tfoot = table.tFoot;

    const headers = isTotal
      ? ['Player', 'Wins', 'Best', 'Hits', 'KO', 'Cars', ...(ext ? ['Pck', 'Cur'] : [])]
      : ['Player', 'Time', 'Hits', 'KO', 'Cars', ...(ext ? ['Pck', 'Cur'] : [])];
    const titlesMap = {
      Player: 'Player', Time: 'Time to cross', Wins: 'Rounds won', Best: 'Fastest cross',
      Hits: 'Throws that knocked a rival back', KO: 'Times knocked back by a throw',
      Cars: 'Times hit by a car', Pck: 'Pickups collected', Cur: 'Curses cast'
    };
    const headRow = element('tr');
    for (const label of headers) {
      const th = makeCell('th', label, label === 'Player' ? 'col-player' : 'col-num');
      th.scope = 'col';
      if (titlesMap[label]) th.title = titlesMap[label];
      headRow.append(th);
    }
    thead.replaceChildren(headRow);

    const visiblePlayers = (s.players || [])
      .filter(p => isTotal || p.inRound)
      .slice()
      .sort((a, b) => (a.team - b.team) || (a.slot - b.slot));
    statsScreen.classList.toggle('dense', visiblePlayers.length > 4);
    statsScreen.classList.toggle('extended', ext);

    const bodyRows = visiblePlayers.map(p => {
      const tr = element('tr', '', 'side-' + p.team + (p.slot === s.you ? ' you' : '') + (!isTotal && p.slot === s.winnerSlot ? ' winner' : ''));
      const playerCell = element('td', '', 'col-player');
      const inner = element('div', '', 'player-cell');
      const face = element('span', '', 'portrait');
      face.dataset.side = p.team;
      face.style.setProperty('--who', known(p.character) ? p.character : 0);
      face.setAttribute('aria-hidden', 'true');
      const displayName = slotNames[p.slot] || p.name;
      const nameSpan = element('span', displayName + (p.slot === s.you ? ' (you)' : ''), 'pname');
      inner.append(face, nameSpan);
      if (!isTotal && p.slot === s.winnerSlot) {
        inner.append(element('span', '1ST', 'crown'));
      }
      playerCell.append(inner);
      tr.append(playerCell);

      if (isTotal) {
        const t = p.total || {};
        tr.append(
          makeCell('td', String(t.wins ?? 0), 'col-num'),
          makeCell('td', formatTenths(t.best), 'col-num col-time'),
          makeCell('td', String(t.hits ?? 0), 'col-num'),
          makeCell('td', String(t.ko ?? 0), 'col-num'),
          makeCell('td', String(t.cars ?? 0), 'col-num')
        );
        if (ext) tr.append(makeCell('td', String(t.pickups ?? 0), 'col-num'), makeCell('td', String(t.curses ?? 0), 'col-num'));
      } else {
        const r = p.round || {};
        const timeCell = p.slot === s.winnerSlot ? formatTenths(s.crossTime) : '—';
        tr.append(
          makeCell('td', timeCell, 'col-num col-time'),
          makeCell('td', String(r.hits ?? 0), 'col-num'),
          makeCell('td', String(r.ko ?? 0), 'col-num'),
          makeCell('td', String(r.cars ?? 0), 'col-num')
        );
        if (ext) tr.append(makeCell('td', String(r.pickups ?? 0), 'col-num'), makeCell('td', String(r.curses ?? 0), 'col-num'));
      }
      return tr;
    });
    tbody.replaceChildren(...bodyRows);

    if (s.teams && s.teamTotals) {
      const footRows = [1, 2].map(side => {
        const key = side === 1 ? 'purple' : 'yellow';
        const data = s.teamTotals[key] ? (isTotal ? s.teamTotals[key].total : s.teamTotals[key].round) : {};
        const tr = element('tr', '', 'team-total side-' + side);
        tr.append(makeCell('th', sideName(side) + ' team', 'col-player'));
        if (isTotal) {
          tr.append(
            makeCell('td', String(data.wins ?? 0), 'col-num'),
            makeCell('td', formatTenths(data.best), 'col-num col-time'),
            makeCell('td', String(data.hits ?? 0), 'col-num'),
            makeCell('td', String(data.ko ?? 0), 'col-num'),
            makeCell('td', String(data.cars ?? 0), 'col-num')
          );
          if (ext) tr.append(makeCell('td', String(data.pickups ?? 0), 'col-num'), makeCell('td', String(data.curses ?? 0), 'col-num'));
        } else {
          tr.append(
            makeCell('td', side === s.winnerTeam ? formatTenths(s.crossTime) : '—', 'col-num col-time'),
            makeCell('td', String(data.hits ?? 0), 'col-num'),
            makeCell('td', String(data.ko ?? 0), 'col-num'),
            makeCell('td', String(data.cars ?? 0), 'col-num')
          );
          if (ext) tr.append(makeCell('td', String(data.pickups ?? 0), 'col-num'), makeCell('td', String(data.curses ?? 0), 'col-num'));
        }
        return tr;
      });
      tfoot.replaceChildren(...footRows);
    } else {
      tfoot.replaceChildren();
    }

    byId('stats-wait').hidden = !(team !== null && !team.host);
    byId('advance').textContent = 'Continue';
    updateControls();
  }

  window.GrannyUI = {
    reducedMotion() { return calm.matches; },
    // Who this device wants to play: seat 0 its player, seat 1 the second one in local play.
    // Unity asks every frame, and answers with characters() when somebody changed.
    // Against the bot seat 1 is the bot, -1 for a random granny.
    character(seat) { return seat === 1 && versus() ? botWho : wishes[seat] || 0; },
    characters(list) {
      playing = String(list).split(',').map(Number);
      for (const [slot, who] of botAsks) if (playing[slot] === who) botAsks.delete(slot);
      const you = team ? playing[team.you] : -1;
      if (!asking || you === wishes[0] || takenBy(team ? team.you : 0).includes(wishes[0])) answered();
      else renderCharacters();
    },
    name(seat) { return playerNameValues[seat] || ''; },
    names(json) {
      try {
        const parsed = JSON.parse(json);
        if (Array.isArray(parsed)) slotNames = parsed.map(sanitizeName);
      } catch { /* Ignore malformed list. */ }
      renderCharacters();
      if (roundStats && game.dataset.view === 'win') renderStats();
    },
    stats(json) {
      if (!json) {
        roundStats = null;
      } else {
        try {
          roundStats = JSON.parse(json);
          statsScope = 'round';
        } catch {
          roundStats = null;
        }
      }
      renderStats();
    },
    bot() { const result = botAction; botAction = null; return result; },
    action() {
      if (taps.length && action !== 'leave') return taps.shift();
      const result = action;
      action = null;
      return result;
    },
    pad(player) { return queues[player].shift() || 0; },
    screen(view, detail) {
      // A room's title, play and win screens also name its rules.
      const [player, p1, p2, roomRules] = detail.split(',');
      const local = view === 'local';
      const phase = local ? player : view;
      const [rules, winner, mode] = detail.split(',').slice(local ? 1 : 3);
      const card = rules === 'extended' && (phase === 'title' || phase === 'win');
      game.dataset.match = card ? mode || '' : '';
      game.classList.toggle('extended-card', card);
      game.classList.toggle('extended-play', phase === 'play' && rules === 'extended');
      game.dataset.champion = phase === 'win' && mode !== 'team' ? winner || '' : '';
      const illustrated = card && phase === 'win' && (winner === '1' || winner === '2') && mode !== 'team';
      game.classList.toggle('illustrated', illustrated);
      game.classList.toggle('yellow-won', illustrated && winner === '2');
      byId('purple-score').textContent = !illustrated ? '' : local ? 'Purple' : 'Purple ' + p1;
      byId('yellow-score').textContent = !illustrated ? '' : local ? 'Yellow' : 'Yellow ' + p2;
      byId('round-card').hidden = !card;
      byId('controls-help').hidden = phase !== 'title';
      const result = byId('outcome');
      result.textContent = '';
      if (card && phase === 'title') {
        result.textContent = mode === 'bot' ? `You: ${sideName(Number(player))} • Bot: ${sideName(3 - player)}` : 'Reach the far flag first';
      } else if (card && (winner === '1' || winner === '2')) {
        const side = sideName(Number(winner));
        result.textContent = local || player === '0' ? side + ' wins'
          : (mode === 'team' ? 'Your team' : 'You') + (player === winner ? ' won' : ' lost') +
            ' • ' + (mode === 'bot' && player !== winner ? `Bot (${side})` : side) + ' wins';
      }
      const online = view === 'play' || view === 'title' || view === 'win';
      clearPads();
      action = botAction = null;
      if (phase !== 'title' || team === null) taps.length = 0; // a change of side only shows the lobby again
      game.dataset.view = phase;
      if (phase !== 'win') roundStats = null;
      // The "?" belongs to the screen before a round. A round that starts closes the page.
      const ask = byId('help-title');
      ask.hidden = phase !== 'title';
      if (ask.hidden && document.activeElement === ask) canvas.focus({ preventScroll: true });
      if (phase === 'play') closeHelp();
      game.dataset.player = online ? player : '';
      // vs Bot has no room, so its Classic title comes without the name of the rules.
      botGame = online && (mode === 'bot' || !roomRules);
      rival = botGame ? 'Bot: ' : 'Rival: ';
      menu.hidden = view !== 'menu';
      if (!online) team = null;
      if (view === 'menu' || view === 'waiting') { playing = []; slotNames = []; }
      game.dataset.score = detail;
      byId('advance').disabled = false;
      byId('waiting').hidden = view !== 'waiting';
      byId('leave').hidden = !online && !local;
      pad.classList.toggle('dual', local);
      for (const group of controls) group.hidden = !local && group.dataset.player !== player;
      updateControls();
      notify(view === 'menu' ? detail : '');
      if (view === 'menu') {
        code.value = '';
        showStep('home');
        followLink();
      }
      // A host waits with "CODE,rules". A guest hears the rules once connected.
      const [roomCode, hostRules] = view === 'waiting' ? detail.split(',') : [];
      if (view === 'waiting') byId('status').textContent = roomCode ? 'Room code  ' + roomCode : 'Connecting...';
      roomTag = hostRules || (view === 'title' ? roomRules : local && card && phase === 'title' ? rules : '') || '';
      if (local) byId('advance').textContent = phase === 'title' ? 'Start' : 'Continue';
      if (view === 'title') byId('advance').textContent = mode === 'bot' ? 'Start' :
        (player === '1' ? 'P1  Purple' : 'P2  Yellow') + '  /  Start';
      if (view === 'win') byId('advance').textContent = 'P1 ' + p1 + ' - ' + p2 + ' P2  /  Continue';
      if (illustrated) byId('advance').textContent = 'Continue';
      renderCharacters();
      renderStats();
    },
    team(info) {
      // An older Unity sends nothing about bots.
      team = info ? { bots: 0, level: '', solo: false, ...JSON.parse(info) } : null;
      if (team && Array.isArray(team.names)) slotNames = team.names.map(sanitizeName);
      for (const slot of [...botAsks.keys()]) if (!isBot(slot)) botAsks.delete(slot);
      updateControls();
      renderCharacters();
      if (roundStats && game.dataset.view === 'win') renderStats();
    }
  };
})();
