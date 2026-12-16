# Status: night-design

**Done**
- `DayNightCycle.Position` and `Show(float)` (own commit 37f2ddc, today's look).
- Art direction: three directions, the chosen one through the whole day, before/after, `Docs~/night/spec.md`, mock-up scripts. Direction 2 (street lamps and moon) is approved.

**In progress**
- Unity implementation, following `Docs~/night/spec.md`.

**Next**
1. Compile check through the PR, preview build (`folder=preview`), compare real frames with `Docs~/night/final-board.png`.
2. Measure contrast and frame time on the real build.

## Superseding update • 16 December 2026

Implemented in [#17](https://github.com/yairklo/grandmothers/pull/17). The online clock interface is unchanged. Two WebGL builds passed. The second gameplay commit 17e60a2 restores bridge detail and adjusts island pools and water. The lead's integration at 2aef682 includes the previous lighting pass. See [proof and integration deltas](../art-v3/validation.md) and [asset contract](../art-v3/README.md). Physical phone performance remains unmeasured.
