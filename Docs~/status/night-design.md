# Status: the night (branch claude/night-light)

Replaces the dark fill and halos with the approved design in `Docs~/night/spec.md`.

**Done**
- Shaders `Assets/Resources/Night/*.shader`, code `Assets/Scripts/Chaos/Night/**` and `DayNightCycle.cs`: light map, ground, actors, lamps, sun and moon, fallback, cheaper path.
- `NightLook.cs` is generated from the mock-up: `python3 Docs~/night/gen_look.py` prints its table.

**Next**
1. Compile check, preview build, compare real frames with `Docs~/night/final-board.png`.
2. Contrast, frame time, Classic after Leave, host and guest, then the PR.

Test hooks (browser): wrap `createUnityInstance`, then `unity.SendMessage('ChaosDirector', 'HoldDay', 0.5)` holds the time of day (-1 lets go) and `HoldQuality` 1 or 0 forces the cheap or full path.
