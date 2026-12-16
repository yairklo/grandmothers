# Granny Crossing • Extended art handoff

[Sizes](sizes.png) · [Touch](Touch.png) · [Lobby](Lobby.png) · [Purple win](Win.png) · [Yellow win](Loss.png) · [Machine-readable rectangles and palettes](manifest.json) · [Runtime](../../Assets/Scripts/Chaos/DayNightCycle.cs)

## Integration boundary

The runtime patch belongs to night-design. It includes the shared Position and Show API and the existing Tick logic. Adopt the DayNightCycle.cs in this PR when combining the online branch. Keep the online caller, interpolation and guest playback. No changes to gameplay scripts outside that class, prefabs, animator controllers, scenes, rules or the WebGL template are part of this patch.

See [WebGL evidence and remaining gaps](validation.md), [throw motion](throw.gif), [effect timing study](cues.gif) and [HUD](hud.png).

The four Restyle replacements are consumed by existing Extended renderers without code changes. The five Crossing textures are import-ready inputs for the project manager. This PR does not include their hooks. The lead connected a subset in #18 (2aef682), detailed in validation.md. The example PNGs in this directory demonstrate dynamic composition. Never ship an example score, host code or player assignment as a background. Leave the original Classic canvas, materials and controls intact. Select this kit only for an Extended round or a room whose host has advertised Extended. On Leave, reset and Classic selection, recycle every extra renderer and remove the Extended controls.

## Asset definition

All paths below start at `Assets/Resources/`. Every sprite is straight-alpha sRGB RGBA, 20 pixels per world unit, Point, no mipmaps, centre pivot (0.5,0.5), import at 1x. Use nearest sampling and whole display pixels. [manifest.json](manifest.json) supplies exact file path, width and height, each slice in Unity bottom-left x/y/w/h, all nontransparent RRGGBBAA values and file SHA-256. An empty slice list means a single full rectangle. Letters and Dusk use explicit runtime subrectangles. For multi-sprite art use Resources.LoadAll<Sprite> with the extension omitted and index by name, never array position. UI numbers below are top-left pixel coordinates in the stated design space. Draw at opacity 1 unless specified. No collider follows any of this artwork.

### Night • replaced

The night described here was replaced on 16 December by the light map of [the night spec](../night/spec.md). `Night/Dusk.png`, `Night/Deck.png` and `night.py` are gone. The rest of this section is history.

`Night/Dusk.png` 512×256. Derived from the lamp in [nightmock.py](../night/nightmock.py) and the actual HD car PSD masks. The executable specification is [DayNightCycle.cs](../../Assets/Scripts/Chaos/DayNightCycle.cs). The implementation uses the default sprite shader, a single shared atlas and sorted layers. It replaces the proposed custom render texture and per-actor shader. Its compositing, measured values and performance must be evaluated separately from the original [concept](../night/spec.md).

|Slice|World size and anchor|Order|Colour, motion and maximum alpha at default settings|
|---|---|---|---|
|west, east|104×62 at world origin|3|Opposed gold FF8224 through rose E34061 against violet 3D2685. Gradient masks peak at .47. Reverse direction at dawn.|
|fill|104×62 at origin|4|Night indigo 030524 at .800. Also reused by water glints at order 5.|
|pole|1.3×4.1 centred 2.05 above the ten original lamp feet|5|Original warm palette. Staggered smooth fade. Within 1 unit of a character centre the post fades to 25%, fully restored by 4.|
|pool|9×15 at each island foot +.4y, 4×4 at +3.15y, 15×11 bridge, 10×9 under characters|5|Warm FFBA4D with radial alpha multiplied by .476, .27, .089 and .281 respectively. No decorative insects.|
|water0…3|6.4×11.6 at x −.7, y +30 to −30|5|4 fps, segmented horizontal strokes. Cool 94C2FF at .79 at night or amber at .45 near sunset. Fades at the bridge. The bridge crossing accelerates over t=.53–.61. Sixteen small warm glints beside the four riverside lamps, alpha .17–.51, .1 high and .2–.6 wide.|
|beam, shadow, pool|Beam 5.1×8 pointing along car travel with base 3.75 forward. Shadow 5.4×9.2 on car. Rear pool 5×3.6 at −4.25 travel.|5|FFE094 at .374, black .51, FF1F0D at .247. All beams behind every vehicle.|
|rim0, rim1|9×9 on original car pivot, scaled and rotated with car. Select by local travel sign.|7|Warm glass, blue rim, red rear and ivory front. Peak .85. Body order 6. Exploded and disabled cars have no light.|
|Original bridge HD and bridge rail HD PSDs in Assets/Sprites/river|240×180 each at existing scene transforms and source pivots|5|Deck FFE8ED at .46 and rail FFF2D6 at .75 during deep night. Reused via SpriteRenderer, no asset edits.|
|Original actors|No texture substitutions|6–9|Flags 6, grannies 8, pointers 9. Original orders restored at full day and on shutdown.|

Use the existing 120-second clock. The two directional envelopes cover .13–.42 and .74–.95. Night ramps .24–.42, holds to .74 and recedes by .92. From .95 through .13 the lighting root is inactive. Glints and water frames are cosmetic local time. No host state for these is needed.

### Badges, contact shadow and timers • live asset swaps

|File|Dimensions and placement|Presentation|
|---|---|---|
|Art/Restyle/pickups_sheet.png|192×192, nine existing 64×64 slices, same GUID and internal IDs. Order 11 on item, order 12 over player, UI on panel.|Ink 181329, self circle FFF9DF, global double octagon 6FDED0, rival burst FF839E on ink. Keep silhouette opaque through expiry.|
|Art/Restyle/pickup_base.png|64×64, existing order 9 and 1.6 scale. Contact ellipse below centre.|100B20 with 80/255 outer and 120/255 inner alpha. Existing pickup bob moves both. To pin the shadow, cancel the bob offset on base only.|
|Art/Restyle/pickup_sparkle.png|128×64, two existing cells. Order 12, outside upper corner.|Original colour values at .48 of prior alpha. Manager should remove periodic blinking and play once at spawn for 140 ms.|
|Art/Restyle/hud_sheet.png|512×256. P and Y panels 256×128 nine-slice 20, timer 256×16 nine-slice 6. Preserve meter slices.|Ink edge, B1A9DB or FFDF45 team stripe, FFF8DF fill. Timer 433D53 interior. Use existing opaque power colour, constant opacity and two shield pips.|

**Manager integration**. Retain the stable timer work from PR #16. Keep panel at 238×(20+64×rows), 16 px from bottom outer corner on the 1920×1080 canvas. Tile 64×64 at (16,10+64r), timer 140×16 at (86,34+64r). For 1v1 show both panels, in teams only the local panel. Above each actor reserve one slot for the most restrictive active state in this order: Freeze, Backwards, Wild, Shield, Buster, Fan, Turbo, Magnet, Slow. Omit an overhead badge when ice or guard already explains it. Use 2.4 units for that badge, anchored +3.6y or mirrored below at the top edge. Move a colliding nameplate to the side, prioritising the local player. Do not stack bouncing rows.

### Cues • ready for the manager

`Art/Crossing/Cues.png` 256×1024. Each named row has four 64×64 slices suffixed _0 through _3, left to right. Durations below are **visual only**. Play in equal steps from the triggering event, once, except where explicitly looped. Stop and clear on round reset. No extra camera shake. Transparent margins count in the sizes. Arrows and strokes point right before rotation.

|Row and event|Anchor, world size, order|Timing and treatment|
|---|---|---|
|buster • Car Buster|Bag +1.3x facing, +.1y, 2.6, 13|240 ms sparks at grant and each release. Gold/red, never screen flash.|
|guard • Shield|Body centre, 6.4, 9|280 ms on grant/block, then hold last frame. Sky blue 76D9FF. Last charge uses a missing arc or pip, no blinking.|
|fan • SpreadShot|At hand along aim, 3.4, 13|160 ms gold rays, centre projectile alone gets a trail.|
|jump • Turbo|At takeoff −1.6y, 3, 7|180 ms ivory after each successful hop. Mirror to match motion.|
|pull • Magnet|On moving item, 3, 12|240 ms loop only during pull. Rotate towards collector, red FF5671. Replace current area ring.|
|clock • SlowMo|Top of each own panel, 48 UI px, UI above panel|320 ms teal sweep on both sides at onset. Persistent duration stays in panel.|
|thaw • Freeze|Feet +.6y, 4.8, 9|Use existing ice body. Replace by thaw for last 240 ms, keep final frame until control returns.|
|wild • WildArrow|Pointer orbit centre, 5, 9|200 ms broken arc on each direction flip at .75. Preserve visible pointer and aim.|
|flip • Backwards|Victim +3.6y, 3.5, 13|260 ms opposing arrows. Repeat once at restoration in reverse order.|
|start, renew, expire|Body centre, 5.7, 13|220 ms cream outward, 200 ms mint inward, 180 ms amber collapse. Refresh animates the existing timer to its new value. Never add duplicate rows.|
|transfer • curse|Between actual collector and selected rival, 3.2, 13|240 ms pink directional chevrons. Interpolate 15% to 85% along the line, finish with the victim cue. Resolve target from game state. No effect if absent.|
|trail • thrown objects|Behind projectile 1.65 units, width 3, 7|Loop 160 ms at .78, align +X to velocity. Hide if resting, pooled, exploded or off-screen. No change to the prop or hitbox.|
|blast • exploded car|Impact centre, 5×5, 13|Four frames in 240 ms. Fade to zero over final 80 ms. Replace secondary fire clouds, ring and full-field flash. Preserve hit-stop, sound and respawn.|
|self • local player|Body centre −1.2y (round the feet), 4.2, 9|Static first frame. Ivory outlined brackets. Shared keyboard uses team tags instead.|

Trigger on actual grants, blocks, hits and removals. A grant while already active is a refresh. Replay guest events once by their existing number. Never infer a new pickup from every interpolated snapshot. No global freeze, shake, input delay or extra time scale. With reduced motion, show the final stable glyph and timer only. While active, replace Pickup.Update's expiry toggle with a continuous .75–1 opacity ramp in the last 3 seconds, then despawn normally.

### Throw poses • ready for the manager

`Art/Crossing/Pitch.png` 540×180. Rows purple and yellow, 90×90 per frame. Use {team}_throw_0…5 on the original body renderer, existing transform, tint, flip and depth. Pivot .5/.5. Both release cells are pixel-identical to the respective original throw PSD. On the existing shooting rising edge show 0 at 0 ms, 1 at 50, 2 at 110, 3 at 185, 4 at 275 and 5 at 385. At 500 ms return to the existing idle controller. The bag follows the wrist in the recovery arc. Do not delay the bomb, insert an animation event that fires a second shot, or edit shared clips. Use an Extended-only visual override. Remote playback should also trigger on the rising edge, never each packet.

### UI and player tags • ready for the manager

`Art/Crossing/Controls.png` 256×256. Use tag_P and tag_Y 70×32 centred at +3.2y, order 13, minimum 24×12 display pixels. Print P1…P4 or Y1…Y4 in ink. tag_me includes YOU. At the screen edge clamp to a 4 px inset. Keep team counts in lobby rather than across the roads. The movement cells up/right/down/left are 48×48, bag_P/Y are 64×64. Centre on existing touch targets outside the board, display at least 44 CSS pixels. Map to existing input buttons. NEW, REFILL, END and RIVAL are 122×32 transient chips above the panel for 650 ms, with 100 ms fade at the end. First sight of a power may include the existing short hint. Show one chip at a time.

`Art/Crossing/Letters.png` 246×8, one 6×8 cell per character from the manifest. Use 5×7 visible pixels and 6 px advance. Tint white glyphs to 181329 over light panels. Actual text must remain accessible in HTML. Use DOM buttons over the cards and preserve focus and tap semantics. Reserve text for dynamic fields, no on-image text detection.

`Art/Crossing/Cards.png` 960×540, four 480×270 backplates at centre, aspect fit outside gameplay. UI behind live labels, above the hidden legacy panel. UI order from back to front is card, labels, hit targets, Leave. Use the same card for rematch. Fade over 120 ms without delaying input. All centres below are horizontal, y is text top. Scale the 480×270 grid uniformly.

|Sprite|Live content|
|---|---|
|Touch|Touch start only. Draw START at (240,220) 2×. For desktop keep the current keyboard bindings and use the short legend beside the title.|
|Lobby|Room code at (240,51) 2×. IDs centred at x=176 and 388 with y=116+16r, r=0…3. Show YOU on local ID. Show pick/ready status via button and disable until valid.|
|Win|Purple winner art, irrespective of local identity. Use purple owner and yellow owner over respective scores.|
|Loss|Yellow winner art, irrespective of local identity. Slice names refer to the P1 example only. Never infer local victory from the art name.|

For either result, map authoritative winning side first, then perspective. Shared keyboard says PURPLE WINS or YELLOW WINS. Bot says YOU WIN or BOT WINS. Online says YOU WIN or YOU LOSE according to the local seat. Team says YOUR TEAM WINS or OTHER TEAM WINS. Neutral viewers see the winning colour. Header (240,50) 3×. Left/right owners at x=129/350, y=112 1×. Scores stay in purple/yellow order at y=126 3×, scale down above four digits. Winning side caption (240,182) 1×. Button label (240,220) 2×. Action target (145,210,190,36) expanded to a minimum of 44 CSS px. In team rooms only host advances. Guest gets waiting text. Yellow-on-white text is never used.

## Rebuild

From repository root with Python 3, Pillow, NumPy and PyYAML. The scripts are editable source. The two original PNG references beside them prevent cumulative opacity loss or accidental before/after drift.

```sh
python -B Docs~/art-v3/kit.py
python -B Docs~/art-v3/screens.py
python -B Docs~/art-v3/audit.py
python -B Docs~/art-v3/playback.py
python -B Docs~/art-v3/panels.py
```

Review the diff for unrelated files before committing. Keep existing Restyle .meta files untouched. The generator creates deterministic IDs only for new sheets.

## Integration with PR #18

At 2aef682 the lead has included #17 through 7b24974. Bring forward 17e60a2 for the second-pass bridge, lamp pools and reflection. The only runtime difference from #17’s delivered art scope is DayNightCycle.cs. If there are newer edits, merge those changes rather than replacing the file. Preserve #18's outcome logic, accessibility preference, reduced-motion path, event numbers and host/guest contract. Use its #outcome and #advance DOM nodes for the labels and actions above. When two priority slots are available, keep two at the existing y+5.6 desktop offset and limit to one on small boards (under 800 CSS px). Leave the tag lane at y+3.2. At the upper edge flip the slot and the tag together. The 2.4-unit width above is for a single slot only. For two slots retain 1.6 units and 1.84 separation. For 844×390 use the movement buttons in the gutters. Icon clarity over heads is insufficient for detailed instruction at that size, so the corner panel remains authoritative.
