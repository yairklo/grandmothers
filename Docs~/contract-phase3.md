# Shared contract, phase 3  (base: astra/online-multiplayer-v2 with PRs #6-#12)
(Paths under /home/claude are from the first agent session and no longer exist. See HANDOFF.md.)

## Two agents work in parallel
**claude/extended-online** owns: Assets/Online/**, Assets/Plugins/WebGL/GrannyPeer.jslib, Assets/Scripts/GameRules.cs, GameController.cs, Grandmother.cs, Car.cs, BombManager.cs, Assets/Scripts/Chaos/** EXCEPT the files below, WebGLTemplates/GrannyOnline/** , Tools~/OnlineTests/**, Tools~/LogicTests/**, Tests/**.
**claude/night-design** owns: Assets/Scripts/Chaos/DayNightCycle.cs, any new files under Assets/Scripts/Chaos/Night/**, Assets/Resources/Night/** (shaders, art), the night/day block of ChaosSettings.cs/.asset (fields from dayNightMode to roundFadeSeconds), Assets/Resources/Art/Restyle/effects_sheet.png (headlight, taillight, lantern only), Tools~/NightTests/** (if useful), and .github/workflows/compile-check.yml + Tools~/CompileCheck only if its new code needs it.
Neither edits the other's files. If you need a change there, put the exact request in your report.

## The interface between them: one number
The whole look of day and night is a pure function of one float, the cycle position `t` in [0,1) (0 = start of day), plus the visible cars and grannies. No hidden state that matters for the look.
- `float DayNightCycle.Position { get; }`  what the host puts in its snapshot.
- `void DayNightCycle.Show(float position)`  a guest calls it every frame with the interpolated value instead of `Tick`.
- `DayNightCycle.Init(GameController game, ChaosSettings s)`, `Tick(clock, running, dt)`, `ResetToDay()`, `OnMatchStart()`, `RestoreOrders()` keep their meaning.
extended-online adds trivial versions of Position/Show? NO: night-design adds them FIRST, in a small separate commit on its branch within its first minutes, pushes it, and extended-online cherry-picks that commit (same content, so it merges cleanly).
Cars to light: every car in `game.Traffic` that is active and not exploded. On a guest the same list is used: extended-online creates the guest's extra cars through `game.SpawnExtraCar` and positions them. Car facing comes from `Car.Direction`. Grannies: `game.Everyone` filtered by `game.InPlay`. This must work on host and guest, for 2 to 8 grannies and 10 to 16 cars, with no per-client randomness that would make two screens look different in a way that matters to play.

## Not in scope (owner's decision)
Do not change power unlock times, traffic ramp, power balance or the shield. Classic must stay exactly as it is.

## Real builds
`gh api -X POST repos/yairklo/grandmothers/actions/workflows/build-webgl.yml/dispatches -f ref=claude/<branch> -f 'inputs[folder]=preview'` builds your pushed branch in about 10 minutes and puts the result on branch `webgl-previews` in folder `claude/<branch>/`. Fetch it with git into your own directory and serve it locally. NEVER use folder=next. Builds run one at a time, and a third request cancels the waiting one: check that nothing is queued by the other agent first (`gh api 'repos/yairklo/grandmothers/actions/workflows/build-webgl.yml/runs?per_page=5'`), and use builds sparingly (aim for at most 4 each).
Drive it headlessly as in /home/claude/gc/next.py (menu selectors, launch flags). LOOK at screenshots. Unity errors appear in the browser console.
The current /next/ build is checked out at /home/claude/gc/wt/next/next.
Two CPU cores are shared: one browser at a time, and stop only what you started, by pid.
