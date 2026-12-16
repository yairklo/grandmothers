# Extended release ledger · 2026-12-15

Target astra/online-multiplayer-v2 only. No production, Classic rule, traffic, power timing, balance or shield changes.
Owner approved the Astra review polish, superseding the older HANDOFF approval list.

| Owner | Work and dependencies | Acceptance / evidence |
|---|---|---|
| QA | [#14](https://github.com/yairklo/grandmothers/pull/14) 4f9d6fa | [CI](https://github.com/yairklo/grandmothers/actions/runs/49639611064) passed. Require real 2 and 3+ clients, late join with exploded cars and expiring shield, loss, disconnect, Leave and restart, compare powers, pickups, throws, extras, clock. Eight players remain a stress case. |
| Lead | [#16](https://github.com/yairklo/grandmothers/pull/16) follows #14 | [CI](https://github.com/yairklo/grandmothers/actions/runs/49647880889) passed. Reviewed stable icons and timer colors. Included as ancestor in codex/extended-results. |
| Lead | codex/extended-results includes #14, #16 and [#15](https://github.com/yairklo/grandmothers/pull/15) | Both winning 01 PSDs say YOU WIN. Extended WebGL now uses phase, not score. Verify both winners, spectator, rematch, input hints, motion setting, two priority badges, recipient, refresh and expiry in Unity. Browser template 23/23 and transport 8/8 locally. |
| Astra | [#17](https://github.com/yairklo/grandmothers/pull/17) | Review night at overlapping beams, full day, lamps, water, transitions. Await nine badges, pickup vs projectile silhouettes, effects, throw animation and UI art. Coordinate changes to HUD, powers and room template with lead. |
| Lead + QA | Integrated preview after art and QA | Check tags and readability at bridge, curse target before collection, covered spawns, motion, audio timing, frame time and errors on desktop and touch. Sample long games past 380s, opportunity vs pickup, bridge crossings, combos, distance to flag by side and skill. No tuning. |
| Lead | Release after review and CI | Compare Classic, build next only from integration target, replay on published build. Attach paired screenshots and outstanding limitations. |

Baseline only: [preview](https://github.com/yairklo/grandmothers/actions/runs/49642421720) from 4f9d6fa served locally in Chromium with SwiftShader. Extended → Leave → Classic → Leave → Extended reached play, no desktop errors captured. This does not validate new C# or multiplayer.

## Integration candidate · PR [#18](https://github.com/yairklo/grandmothers/pull/18)

- [First CI](https://github.com/yairklo/grandmothers/actions/runs/49649579195) passed at 22eb5fe, before art. Astra [night preview](https://github.com/yairklo/grandmothers/actions/runs/49648535900) is for 6af9105 only.
- Merged art 268390a into candidate, resolving DayNightCycle to Astra's implementation of Position/Show. Hooked Pitch, Cues, tag plates, bag buttons, result cards and Restyle replacements. Team results keep live HTML roster. Cards and Controls in template mirror the Resources PNGs. Recopy if art changes.
- Baseline 4f9d6fa Chromium desktop, mobile emulation (844x390 Hard bot, 42s wall time, no captured exceptions), two and three browser clients with QA's local.js transport. Reached Extended play on all five clients. Observed FS.syncfs concurrent save warnings. This is not proof of deterministic parity or WebRTC connectivity.
- Pending combined build, long-session diagnostics, full QA evidence and post-merge next. Review script-only motion reduction and score contrast on small devices.

## 16 December · integration pass

- [#14](https://github.com/yairklo/grandmothers/pull/14) merged at e641b7b. [#16](https://github.com/yairklo/grandmothers/pull/16) retargeted after #14 and merged at e210525.
- [QA #19](https://github.com/yairklo/grandmothers/pull/19) reviewed. The supplied report covers local transport, join/leave, a full day, SpreadShot, extra car, controlled disconnect and Classic rematch. One timeout under load remains unexplained. PeerJS signaling was unavailable.
- [CI](https://github.com/yairklo/grandmothers/actions/runs/49650608148) and [preview](https://github.com/yairklo/grandmothers/actions/runs/49650650421) green for 2aef682. Two clients reached play in that build. New candidate incorporates Astra 17e60a2, synchronizes reflection phase, marks local player and connects curse origin to recipient. Needs fresh checks.
- Paired peak model compares simultaneous Turbo/Slow and Freeze/Reverse schedules with no powers on both sides. Diagnostic only. No balance changes.
- Build next from the approved branch by starting the merge commit subject with `[build-next] ` after the build queue is clear. Other pushes skip the job. Manual next restricted to the same branch. Preview label path unchanged.

### Stress report / [CI job 153200036529](https://github.com/yairklo/grandmothers/actions/runs/49731991909/job/153200036529)

FieldSim, idle opponent. Build-up finished 60/60 within 600 s. Constant peak finished 2/20 Easy, 3/20 Medium and 17/20 Hard. In a separate paired run at peak, 10/24 finished unassisted and 24/24 with scheduled overlapping Turbo + Slow and Freeze + Reverse. Four seeds per skill and side. These are completion counts, not competitive win rates. Repeat with real pickup opportunities and human opponents before considering tuning. No rule or tuning change.

Snapshot tests passed across event counter wrap, late join, stalls and up to four consecutive missed frames per five. Extreme packet 1993/2048 characters. Browser playback on 2aef682 reached day, night and extra traffic with two clients. Timing of captures differs by client. Visible ReadPixels and FS.syncfs warnings in Chromium software rendering. No assumption of 20 updates per second.

### Browser acceptance

- [#17](https://github.com/yairklo/grandmothers/pull/17) merged at 89cc3e2. Adopted bridge, artwork and [visual validation](../art-v3/validation.md). Lead changes include offset badges on passing cars with a fixed ground mark, shot keyframes, illustrated lobby, mobile controls, reduction of pickup flashing and motion.
- Ran [#19](https://github.com/yairklo/grandmothers/pull/19) unmodified from start to finish against WebGL 2aef682 in Chromium 141 with local BroadcastChannel. Exit 0. Merged at 11ff9ea. Duel 1268 received frames at 2.48/s, 12 distinct P1 positions, day to night and sunrise, up to three pickups and one extra car. No powers or explosion observed in that duel. Teams 67 and 27 received frames, midgame arrival, departure and controlled disconnect passed. Classic 82 frames sampled before crossing, both clients reached victory and preserved 1–0 on rematch. Classic retains its original YOU WIN image for both clients per owner restriction.
- The touch layout had applied to legacy messages with no mode, breaking the rules label position check. Limited illustrated titles to explicit current matches and added a keyboard transition test. Local page tests 26/26, peer tests 8/8.
