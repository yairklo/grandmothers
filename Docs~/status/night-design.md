# Status: night-design

**Done**
- `DayNightCycle.Position` and `Show(float)` (own commit, today's look). Not compiled yet: no PR/CI run so far.
- Offline mock-up from the real sprites and scene layout: `Docs~/night/nightmock.py` (Python, numpy + Pillow).
- Three directions drawn: A moonlight, B lamplight, C neon after rain.

**Leaning to B (lamplight + moon in the river).** Islands are warm, the road is cold, so light also explains the game. Cars sit above the darkness, so no light can hide them.

**Next**
1. Keep the headlights at a strength where the blue car stays at 2:1 in another car's beam.
2. Dusk, golden hour and dawn palettes, boards, full `spec.md`.
3. Implementation in Unity (`Assets/Scripts/Chaos/DayNightCycle.cs`, `Assets/Scripts/Chaos/Night/**`, `Assets/Resources/Night/**`).
