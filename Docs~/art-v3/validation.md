# Extended • visual acceptance, 16 December 2026

[Implementation guide](README.md) · [Manifest](manifest.json) · [PR 17](https://github.com/yairklo/grandmothers/pull/17) · [Lead integration 18](https://github.com/yairklo/grandmothers/pull/18)

## Traffic first

| Original Extended • next, bb0450d | Art pass 2 • 17e60a2 |
|---|---|
|![Original lamp coverage](proof/x80.webp)|![Car silhouettes and wood at night](proof/final11.webp)|

These are separate local WebGL rounds at 1280×720. Moving objects and random seeds differ. The two screenshots are lossless and retain their own full resolution. In the original a car casts two wide cones across a neighbour's front end. Now each vehicle has one soft tapered ground beam beneath all car bodies. The black contour, light windows and different front and rear lights stay visible. No new colliders.

| Deep night swatches, pass 2 | Paint RGB | Paint vs unlit road |
|---|---|---|
| Blue | 21,118,197 | 3.58 |
| Green | 23,148,125 | 4.50 |
| Pink | 250,167,233 | 9.52 |
| Yellow | 241,207,16 | 11.06 |

All four fills occur in final11 against road RGB 24,26,52. Before, blue 18,59,116 vs road 51,55,84 gave 1.05. For each swatch linearize sRGB, compute L with weights .2126/.7152/.0722 and compare (Lhigh + .05)/(Llow + .05). These figures measure flat colours only. They exclude lit road edges and do not prove reaction time or uniform readability in every overlap.

| Pass 1 • 6af9105, 844×390 | Pass 2 • 17e60a2, 844×390 |
|---|---|
|![First bridge pass](proof/night8.webp)|![New bridge and broken reflection](proof/final9.webp)|

In the first build the bridge nearly vanished. In the second I reused both wood sprites under the actors and shortened the reflection's transit through the obscured section. The mobile-size captures are at slightly different phases. At deep night on desktop, the median deck RGB over x=600…665, y=365…401 advanced from 64,48,51 to 99,68,65. On the right of the second small frame an icon still sits over the front of a yellow car. Avoid hiding that bumper in the integrated renderer. Prefer lifting the badge temporarily with a leader and a fixed ground shadow. Keep its pickup coordinates, lifetime and spawn odds unchanged.

| Full day | Dusk |
|---|---|
|![Day](proof/final1.webp)|![Dusk](proof/final4.webp)|

Lighting deactivates in full daylight. The original asphalt RGB 109,110,114 and grass 141,199,63 remain. This is a visual and swatch check, not a claim of identical complete frames with random traffic. The new badge art is intended to be visible in daylight too.

## Production assets

![Exact sprite sizes and monochrome](sizes.png)

Read at 100%. The shield, global hourglass and boot use distinct silhouettes. The outer frames encode self, global and opponent. A 20 px curse glyph still requires a learned association. The panel and first-use hints must carry the meaning. No player comprehension study was run.

![Two HUD stacks](hud.png)

The panel is a native-size composition from the actual slices. Caption text is explanatory. [Throw study](throw.gif) uses the supplied six cels for each character, with an extended idle hold for review. [Effect sheet in motion](cues.gif) slows the frames for inspection. Neither GIF represents captured gameplay. Rebuilding all textures and running audit.py produced no tracked asset changes. Both release cels match the original RGBA images exactly.

## Separate integration candidate

| Touch start | Hard bot |
|---|---|
|![Touch instructions in lead build](proof/combotitle.webp)|![Active play in lead build](proof/combo21.webp)|

PR 18 at 2aef682 includes the art through 7b24974. Bring in 17e60a2 to get the revised bridge. It also includes the lead's own touch instructions, illustrated result binding, effect triggers, HUD changes, throw pose driver and projectile trail. The touch title has correct wording but unused space. Use [Touch](Touch.png) for the illustrated layout. [Lobby](Lobby.png) is a placement reference with sample data. Use live room state. Neither reference image is a screenshot.

**Lead follow-up**. In ChaosSync.Play the transfer cue is spawned at the pickup rather than traversing to the victim. Align the chevrons with the actual recipient. The explosion uses 8 units instead of the requested 5. Check secondary flashes, ordinary pickup shake and the remaining hard blink in Pickup.Update. DrawPitch currently samples 12 fps instead of the key offsets in the guide. These code paths belong to the lead. Do not change firing time.

## Test boundaries

The [first WebGL run](https://github.com/yairklo/grandmothers/actions/runs/49648535900), [second WebGL run](https://github.com/yairklo/grandmothers/actions/runs/49650635215) and [code checks on 17e60a2](https://github.com/yairklo/grandmothers/actions/runs/49650629121) succeeded. Preview trees 43f6c4c and 0c70d46 were served locally via Chromium and SwiftShader. The second run reached play, resized 1280×720 to 844×390 and back, then returned through Leave to [Classic](proof/classic.webp). No captured exceptions in that sequence. The [lead preview](https://github.com/yairklo/grandmothers/tree/c3806b2/codex/extended-results) was independently sampled with emulated touch. A concurrent FS.syncfs warning appeared on load. Wall time here is not engine time. This test does not establish real device performance, eight-player parity, packet handling, audible feedback or all nine simultaneous power behaviours.

### Result perspective • controlled UI cases

| Previous actual bot loss | Current lead template, same state |
|---|---|
|![Old false victory](proof/p45.webp)|![Purple player lost to yellow bot](proof/losscase.webp)|

For repeatability I called the shipped GrannyUI.screen interface after loading the unmodified lead preview in an 844×390 touch context. These are controlled UI events, not claims of a completed match. Inputs to screen('win', detail) and visible outcomes follow.

* 1,0,1,extended,2,bot → YOU LOST • BOT (YELLOW) WINS.
* [2,0,1,extended,2,online](proof/guestcase.webp) → YOU WON • YELLOW WINS.
* [1,1,0,extended,1,bot](proof/wincase.webp) → YOU WON • PURPLE WINS.

The dark text fixes the old yellow-on-white result. The first heading comes within a few pixels of the hair. Remove the extra 6% top margin on the illustrated outcome before enabling longer translations. The numeric scores sit in the correct side panels.
