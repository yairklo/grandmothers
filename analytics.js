(function () {
  'use strict';

  const ALLOWED_HOST = 'yairklo.github.io';
  const MODES = new Set(['local', 'bot', 'online', 'teams']);
  const RULES = new Set(['classic', 'extended']);
  const MILESTONES = new Map([[1, 'rounds-1'], [3, 'rounds-3'], [10, 'rounds-10']]);

  // Count only on yairklo.github.io; never on localhost, file:, or webgl-previews.
  function isAllowed(loc) {
    if (!loc) return false;
    if (loc.protocol !== 'http:' && loc.protocol !== 'https:') return false;
    if (String(loc.hostname).toLowerCase() !== ALLOWED_HOST) return false;
    if (/(?:^|\/)webgl-previews(?:\/|$)/i.test(loc.pathname || '')) return false;
    return true;
  }

  // Test builds under /next/ keep their own prefix so they do not mix with live visits.
  function prefixOf(loc) {
    return /(?:^|\/)next(?:\/|$)/i.test((loc && loc.pathname) || '') ? 'next/' : '';
  }

  const enabled = isAllowed(window.location);
  const prefix = prefixOf(window.location);
  const visitStart = Date.now();
  const queue = [];
  let scriptFailed = false;

  function dispatch(path, useBeacon) {
    const gc = window.goatcounter;
    if (!gc) return false;
    try {
      if (useBeacon && typeof gc.url === 'function' &&
          typeof navigator !== 'undefined' && typeof navigator.sendBeacon === 'function') {
        const url = gc.url({ path, event: true });
        if (url && navigator.sendBeacon(url)) return true;
      }
      if (typeof gc.count !== 'function') return false;
      gc.count({ path, event: true });
      return true;
    } catch {
      return true; // Never surface analytics errors to the game.
    }
  }

  function flush() {
    while (queue.length) {
      if (!dispatch(queue[0], false)) return;
      queue.shift();
    }
  }

  const script = document.querySelector('script[data-goatcounter]');
  if (script) {
    script.addEventListener('load', flush);
    script.addEventListener('error', () => {
      scriptFailed = true;
      queue.length = 0;
    });
  }

  function send(name, useBeacon) {
    if (!enabled || !name) return;
    const path = prefix + name;
    if (dispatch(path, useBeacon)) return;
    if (!useBeacon && !scriptFailed && queue.length < 32) queue.push(path);
  }

  let menuOpened = false;
  let phase = '';
  let activeMode = null;
  let pending = null; // 'create' | 'join' | null
  let leftMidRound = false;
  let roundsFinished = 0;
  let exitSent = false;
  const menuModes = new Set();

  // A game is one stay in a mode: from its first title or play screen back to the menu.
  // What it was, how long it lasted, the rounds in it and the room size go out as events.
  let chosenRules = 'classic';
  let botLevel = '';
  let teamKind = '';
  let hosting = false;
  let teamInfo = null;
  let game = null; // { mode, rules, start, rounds, sent }
  let playStart = 0;
  let roundsStarted = 0;
  const playedMs = new Map(); // mode -> time spent in games of that mode this visit

  function trackMode(mode) {
    if (!MODES.has(mode) || menuModes.has(mode)) return;
    menuModes.add(mode);
    send('mode-' + mode, false);
  }

  function trackRules(rules) {
    if (RULES.has(rules)) send('rules-' + rules, false);
  }

  function resolveMode(view, detail, isTeam) {
    if (view === 'local') return 'local';
    const parts = detail.split(',');
    const roomRules = parts[3] || '';
    const explicitMode = parts[5] || '';
    if (explicitMode === 'team' || isTeam || parts[0] === '0') return 'teams';
    if (explicitMode === 'bot' || !roomRules) return 'bot';
    if (explicitMode === 'duel') return 'online';
    if (MODES.has(activeMode)) return activeMode;
    return 'online';
  }

  function timeBucket(elapsedMs) {
    if (elapsedMs < 60000) return 'time-under-1m';
    if (elapsedMs < 300000) return 'time-1-5m';
    if (elapsedMs < 900000) return 'time-5-15m';
    return 'time-over-15m';
  }

  function playedBucket(ms) {
    if (ms < 60000) return 'under-1m';
    if (ms < 300000) return '1-5m';
    if (ms < 900000) return '5-15m';
    if (ms < 1800000) return '15-30m';
    return 'over-30m';
  }

  function roundBucket(ms) {
    if (ms < 30000) return 'under-30s';
    if (ms < 60000) return '30s-1m';
    if (ms < 120000) return '1-2m';
    if (ms < 300000) return '2-5m';
    return 'over-5m';
  }

  function countBucket(n) {
    if (n <= 1) return String(n);
    if (n <= 3) return '2-3';
    if (n <= 9) return '4-9';
    return '10-plus';
  }

  const bits = n => { let c = 0; for (; n; n &= n - 1) c++; return c; };

  function rulesOf(view, text) {
    const shown = view === 'local' ? text.split(',')[1] : text.split(',')[3];
    if (RULES.has(shown)) return shown;
    if (teamInfo && RULES.has(teamInfo.rules)) return teamInfo.rules;
    return chosenRules;
  }

  // The first round of a game says what it is: mode and rules, the bot level or the
  // kind of team game, and, from the host only, how many people and bots are in it.
  function announce() {
    if (!game || game.sent) return;
    game.sent = true;
    send('game-' + game.mode + '-' + game.rules, false);
    if (game.mode === 'bot' && botLevel) send('bot-level-' + botLevel, false);
    if (game.mode === 'teams' && teamKind) send('teams-kind-' + teamKind, false);
    if (game.mode === 'online' && hosting) send('room-people-2', false);
    if (game.mode === 'teams' && teamInfo && teamInfo.host) {
      const bots = Number(teamInfo.bots) || 0;
      send('room-people-' + bits((Number(teamInfo.mask) || 0) & ~bots), false);
      send('room-bots-' + bits(bots), false);
    }
  }

  function closeGame(now) {
    if (!game) return;
    playStart = 0;
    playedMs.set(game.mode, (playedMs.get(game.mode) || 0) + Math.max(0, now - game.start));
    send('game-end-' + game.mode + '-rounds-' + countBucket(game.rounds), false);
    game = null;
  }

  function currentScreen() {
    const game = document.getElementById('game');
    const menu = document.getElementById('menu');
    const view = (game && game.dataset.view) || '';
    if (view === 'menu' || (menu && !menu.hidden)) {
      const step = menu && menu.dataset.step;
      return step && step !== 'home' ? 'mode' : 'menu';
    }
    if (view === 'waiting' || (game && game.classList.contains('lobby'))) return 'lobby';
    if (view === 'title' || view === 'play' || view === 'win') return view;
    return 'menu';
  }

  function sendExit() {
    if (!enabled || exitSent) return;
    exitSent = true;
    const now = Date.now();
    const inMode = game ? game.mode : '';
    if (game) {
      playedMs.set(game.mode, (playedMs.get(game.mode) || 0) + Math.max(0, now - game.start));
      game = null;
    }
    send(timeBucket(Math.max(0, now - visitStart)), true);
    send('left-at-' + currentScreen(), true);
    send('left-in-' + (inMode || 'menu'), true);
    send('left-after-rounds-' + countBucket(roundsStarted), true);
    if (!playedMs.size) send('played-none', true);
    let total = 0;
    for (const [mode, ms] of playedMs) {
      total += ms;
      send('played-' + mode + '-' + playedBucket(ms), true);
    }
    if (playedMs.size) send('played-total-' + playedBucket(total), true);
  }

  window.addEventListener('pagehide', sendExit);
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'hidden') sendExit();
  });

  window.GrannyAnalytics = {
    mode(mode) {
      trackMode(mode);
    },

    command(raw) {
      if (typeof raw !== 'string' || !raw) return;
      if (raw === 'leave') {
        pending = null;
        if (phase === 'play' && !leftMidRound) {
          leftMidRound = true;
          send('leave-mid-round', false);
        }
        return;
      }
      if (raw.startsWith('join:')) {
        activeMode = null;
        hosting = false;
        botLevel = teamKind = '';
        teamInfo = null;
        pending = 'join';
        return;
      }
      const extended = raw.endsWith('+x');
      const rules = extended ? 'extended' : 'classic';
      const base = extended ? raw.slice(0, -2) : raw;
      if (base === 'local' || base === 'create' || base.startsWith('bot:') || base.startsWith('team:')) {
        chosenRules = rules;
        hosting = base === 'create' || (base.startsWith('team:') && base.split(':')[1] !== 'solo');
        botLevel = base.startsWith('bot:') && /^(easy|medium|hard)$/.test(base.split(':')[1]) ? base.split(':')[1] : '';
        teamKind = base.startsWith('team:') && /^(random|choose|solo)$/.test(base.split(':')[1]) ? base.split(':')[1] : '';
        teamInfo = null;
      }

      if (base === 'local') {
        activeMode = 'local';
        pending = null;
        trackMode('local');
        trackRules(rules);
      } else if (base.startsWith('bot:')) {
        activeMode = 'bot';
        pending = null;
        trackMode('bot');
        trackRules(rules);
      } else if (base === 'create') {
        activeMode = 'online';
        pending = 'create';
        trackMode('online');
        trackRules(rules);
      } else if (base.startsWith('team:')) {
        activeMode = 'teams';
        const kind = base.split(':')[1];
        pending = kind === 'solo' ? null : 'create';
        trackMode('teams');
        trackRules(rules);
      }
    },

    screen(view, detail, isTeam) {
      const text = detail || '';
      const local = view === 'local';
      const nextPhase = local ? text.split(',')[0] : view;
      const prevPhase = phase;
      phase = nextPhase;

      if (view === 'menu') {
        if (!menuOpened) {
          menuOpened = true;
          send('menu-open', false);
        }
        if (pending === 'join' && text) send('room-join-fail', false);
        // Escape in Unity leaves an online round directly to the menu with no error text.
        if (prevPhase === 'play' && !text && !leftMidRound) {
          leftMidRound = true;
          send('leave-mid-round', false);
        }
        closeGame(Date.now());
        pending = null;
        activeMode = null;
        leftMidRound = false;
        menuModes.clear();
        return;
      }

      if (view === 'waiting') {
        const roomCode = text.split(',')[0];
        if (pending === 'create' && roomCode) {
          pending = null;
          send('room-create', false);
        }
        return;
      }

      if (nextPhase === 'title' || nextPhase === 'play' || nextPhase === 'win') {
        if (pending === 'create') {
          pending = null;
          send('room-create', false);
        } else if (pending === 'join') {
          pending = null;
          send('room-join-ok', false);
        }

        const mode = resolveMode(view, text, isTeam);
        activeMode = mode;
        const now = Date.now();
        if (game && game.mode !== mode) closeGame(now);
        if (!game) game = { mode, rules: rulesOf(view, text), start: now, rounds: 0, sent: false };

        if (nextPhase === 'play' && prevPhase !== 'play') {
          leftMidRound = false;
          playStart = now;
          game.rounds += 1;
          roundsStarted += 1;
          send('round-start-' + mode, false);
          announce();
        } else if (nextPhase === 'win' && prevPhase === 'play') {
          send('round-end-' + mode, false);
          if (playStart) send('round-time-' + mode + '-' + roundBucket(now - playStart), false);
          playStart = 0;
          roundsFinished += 1;
          const milestone = MILESTONES.get(roundsFinished);
          if (milestone) send(milestone, false);
        }
      }
    },

    team(info) {
      if (!info) return;
      teamInfo = info;
      activeMode = 'teams';
      if (pending === 'create' && info.host && !info.solo && info.code) {
        pending = null;
        send('room-create', false);
      }
    },

    helpOpen() {
      send('help-open', false);
    },

    // Hook for the invite button once it exists.
    inviteShare() {
      send('invite-share', false);
    }
  };
})();
