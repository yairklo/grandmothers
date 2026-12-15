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
