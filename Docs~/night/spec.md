# Granny Crossing: the night (spec for implementation)

Chosen direction: **street lamps and a moon in the river**. Safe islands are warm, the road is cold, so the light also explains the game.
`nightmock.py` is the reference: every number below is in it (`FINAL`, `KEYS`, `LAMPS`, `render`). `boards.py` draws the boards and measures.
Run: `GRANNY_REPO=/path/to/repo python3 boards.py measure boards gif` (numpy, Pillow with raqm, scipy, imageio).

Units: 1 world unit = 20 canvas px (canvas is always 1920 x 1080, camera at 0,0, orthographic size 27). 1 art pixel = 0.1 unit.
All maths is in gamma space. "x1.13" is a multiplier on the sprite's own colour, so values above 1 are allowed.

## 1. The one idea that makes it readable
The picture is split in two, and the darkness goes **between** them:
- **Ground** (grass, road, river, bridge, flowers; sorting orders -1 to 1) is multiplied by a light map. It can get very dark.
- **Actors** (cars, bushes, grannies, throws, flags, bridge rail, pickups) are drawn above that, with their own brighter ambient light plus the same light map.

So no light is ever painted over a car. A headlight that reaches a car makes it brighter.

## 2. Cycle over t (cycleSeconds stays 120)
Smoothstep between keys. Moon and sun travel down the river linearly; their y comes from the keys.

| t | key | at 120 s |
|---|---|---|
| 0 - 0.13 | day, everything switched off, original picture | 0 - 16 s |
| 0.22 | golden hour | 26 s |
| 0.29 | rose | 35 s |
| 0.35 | dusk | 42 s |
| 0.42 - 0.74 | deep night | 50 - 89 s |
| 0.80 | before dawn | 96 s |
| 0.87 | dawn | 104 s |
| 0.95 - 1 | day | 114 s |

Labels: DAY below 0.13 and above 0.95, DUSK 0.13-0.42, NIGHT 0.42-0.74, DAWN 0.74-0.95.

## 3. Palette per key
W = left edge of the screen, E = right edge (linear in between). The sun sets on the left and rises on the right.

| key | ground W | ground E | actors W | actors E | haze (added) | night* | lamps up |
|---|---|---|---|---|---|---|---|
| day | 1, 1, 1 | 1, 1, 1 | 1, 1, 1 | 1, 1, 1 | 0 | 0 | 0 |
| golden | 1.13, .95, .90 | .98, .82, .92 | 1.14, 1, .88 | 1.02, .92, .95 | .035, .005, .01 | 0 | 0 |
| rose | .98, .73, .84 | .62, .50, .80 | 1.10, .86, .88 | .96, .80, .98 | .05, .005, .04 | .30 | .75 |
| dusk | .56, .44, .68 | .32, .29, .56 | 1.0, .80, .96 | .90, .78, 1.02 | .035, 0, .04 | .75 | 1 |
| night | .22, .23, .44 | same | .86, .78, 1.02 | same | 0 | 1 | 1 |
| before dawn | .36, .38, .62 | .62, .48, .68 | .88, .82, 1.04 | 1.0, .86, .98 | .02, .015, .045 | .60 | 1 |
| dawn | .76, .74, .96 | 1.10, .86, .84 | .94, .90, 1.04 | 1.10, .96, .92 | .04, .025, .045 | .12 | .60 |

*night = strength of every lamp, headlight and lantern.

Resulting colours on screen (road 6d6e72, grass 8dc73f, river 1576c5 by day):

| t | road W / E | grass W / E | river |
|---|---|---|---|
| .22 | 826869 / 765e6b | a7bd3b / 94a63c | 1f6ab6 |
| .31 | 664664 / 4c355f | 85813c / 5a5b39 | 1b42a2 |
| .50 | 181932 | 1f2e1c | 062575 |
| .87 | 625a77 / 7d636d | 779b48 / a3b141 | 1e65bd |

Car paint extras (all 0 by day, night value first, then rose / dusk / before dawn / dawn):
- `lift` .05,.10,.10 / .02,.04,.04 / .04,.08,.08 / .03,.06,.06 / 0. Before the multiply: `c += max(c.r,c.g,c.b) * lift`. Black outlines stay black.
- `window_k` .95 / .6 / .95 / .8 / .3, colour ffc45c, shine fff0be
- `lamp_k` 1 / .6 / 1 / 1 / .3, front fffad6, rear ff3028
- `rim_k` .85 / .2 / .6 / .6 / 0, colour 8cb0ff / ffaaa0 / f096c8 / ffaabe
- contact shadow .45 / .2 / .35 / .3 / 0

## 4. Light map: 480 x 270, 1 texel = 0.2 unit (the checkerboard of the river bank and the bridge)
Positions below are relative to the object; `x` of a car's body is `car.x - 0.46`. All k are multiplied by `night`.

| light | shape and size (units) | colour | k | falloff |
|---|---|---|---|---|
| headlights | from 4.0 ahead of the centre, 12 long. Two cones, centres +-1.35 x (1 - .75u), half width .5 + 2.3 u^0.8 | ffd474 | 1.05 | `min(sum of (1 - v^2), 1.25) * (1 - u)^1.35`, first 3% fades in. Plus (1.1, .78, .22) x (1 - distance / 3.5)^1.5: the hot first metres show which way it drives |
| tail | ellipse 2.9 x 2.2, 4.6 behind | ff2828 | .50 | (1 - r^2)^2 |
| street lamp | ellipse 5.0 x 7.4, .3 above the foot | ffb268 | 1.20 | (1 - r^2)^2 |
| bridge | ellipse 6.6 x 6.0 at (-.45, -1.3) | ffb268 | .55 | same |
| flag | circle 4.2 | team | .60 | same |
| granny | ellipse 5.2 x 4.5, .6 below | half lamp, half team | .60 | same |
| pickup | circle 4.2 | dce6ff | .30 | same |
| river | band x = -.7 +- 3.2, soft to 4.2 | 285abe | .16 | not scaled by `night` |

Team colours: purple c4aaff, yellow ffba5c. Throws get no light: they are drawn in full colour.

Lamp feet: (-29.9, 14.2) (-29.9, -1.2) (-29.9, -18.6) (29.9, 19.0) (29.9, -6.2) (29.9, -21.0) (-6.5, 3.4) (5.6, 3.4) (-6.5, -15.5) (5.6, 17.5).

**Resolve** (in the ground and actor shaders, per texel, point sampled):
```
v = max(rgb);  t = cap * (1 - exp(-v / cap))            // cap 1.0: never clips to white
q = floor(t / cap * 8 + bayer2x2) / 8 * cap             // bayer rows: .20 .70 / .95 .45, per light-map texel
L = rgb * q / max(v, 1e-5)
ground = tex * (ambient * shadow + L) + L * .20 + haze  // .20 = "air": keeps lit asphalt golden instead of grey
actor  = (tex + max(tex) * lift) * (actorAmbient + L * .6)
```
Grannies: ambient moves to (.98, .95, 1) by `night * .8` and they take no L. Flags: ambient + .35 * night, at most 1.15. Bushes: 78% ground ambient + 22% actor ambient, times (.95, 1.08, .9), + .9 L.

**Shadows** (multiply the ambient only, never the lights; darkest wins). Tint = lerp(tint, white, shadow).

| key | direction per unit of height | strength | tint |
|---|---|---|---|
| golden | +1.7, -.30 | .80 | .62, .55, .86 |
| rose | +2.6, -.40 | .55 | .56, .50, .86 |
| dawn | -1.9, -.30 | .60 | .62, .62, .92 |

Capsules: car = vertical, 4.2 long, radius 2.1, moved by direction x 1.1 / x 1.0. Granny from the feet, 3.6 high, radius .85. Bush 2.4 high. Flag 3.4 high, radius .22.
Contact shadow at night: box around the car, x -2.75..+2.2 and y +-4.5, soft .5.

## 5. New sprites (drawn in `nightmock.py` as text, ready to copy)
- **Street lamp** 13 x 41 art px (1.3 x 4.1 units), `LAMP_ROWS`. It rises from the ground at dusk, one lamp after another: `rise = clamp(lampsUp * 1.6 - ((i * 7) % 10) / 10 * .6)`. It is gone by day, so the day picture stays original. No collider.
- **Moon** radius 1.7: e2ecff, shade aac2f0, three craters. **Sun** radius 1.8: ffe078, shade ffb25c. Centre x -.7 in the river, rows sway by up to .25 unit at the rim only, hidden under the bridge (y -5.2..2.7).
  Moon y goes 21 to -19 over the night. Sun y: -13 golden, -21 rose, off at dusk; 15 at dawn.
- Glitter: about 125 one-art-pixel dashes, 0.2-0.8 wide, within 9 units of the disc, on while `sin(2.1 time + phase) > .1`.
- Lamp light in the water: amber ffbe60 dashes under the four lamps next to the river.
- Lamp halo radius 2.6 (ffbe60, additive .35), 2 moths per lamp (0.2 unit), 8 fireflies at the bushes (deff8c, glow radius 1.2).

## 6. Layer order
1. orders -1..1: the scene as it is, original material
2. order 1, render queue 3010: **ground quad** (multiply, then add)
3. order 1, queue 3020: moon, sun, glitter, lamp reflections
4. order 2, queue 2990: street lamps; then bushes, cars, grannies, flags with the actor material, in their original orders (flags move from 1 to 2)
5. order 3: bridge rail (actor material, half ground half actor ambient)
6. order 7: lamp halo, moths, fireflies
7. 8 and up: throws, pickups and effects, as today
Grannies no longer need `GrannyNightOrder`: they keep their original order, so car/granny overlap is the same by day and night.

## 7. Unity technique (2021.3, built-in pipeline, gamma, WebGL)
Files: `Assets/Resources/Night/NightLight.shader`, `NightGround.shader`, `NightActor.shader`, loaded with `Resources.Load<Shader>` (anything in Resources is in the build, no change to Always Included Shaders).
- **Light map**: `RenderTexture(480, 270, 0, ARGB32)`, point, clamp. RGB = lights (stored / 2), A = shadow. No second camera and no layers: one dynamic `Mesh` of quads, rebuilt in `LateUpdate`, drawn with `material.SetPass` + `Graphics.DrawMeshNow` into the RT.
  Pass 0 shadows: `BlendOp Min`, alpha only. Pass 1 lights: `Blend One One`, RGB only. uv2 chooses the shape (ellipse, headlights, capsule, box); the falloff is computed in the fragment shader, so no textures.
  Restore `RenderTexture.active`. If `!rt.IsCreated()` (lost WebGL context) create it again.
- **NightGround**: quad the size of the camera. Pass 0 `Blend DstColor SrcColor` with output multiplier / 2 (allows up to 2x). Pass 1 `Blend One One` for `L * .20 + haze`.
- **NightActor**: sprite shader (premultiplied alpha, vertex colour, as Sprites/Default) that samples the RT by screen position. Keyword `NIGHT_CAR` adds the palette keys and the rim: window b5deff, shine (all channels > .97), lamps fcf91b, tolerance .03. Front lamps are always the bottom half of the texture (`uv.y < .5`), for both driving directions.
  Rim: a black texel whose neighbour 1 art pixel up-left on screen is transparent. Up-driving cars are turned 180 degrees about X, so flip the y offset by `sign(unity_ObjectToWorld._m11)`.
  Car colours are compared exactly: if the import compresses car textures, set WebGL to uncompressed for the four cars or widen the tolerance; check in a real build.
- Ambient, caps and factors are global shader values set once per frame from a plain C# `NightLook.At(t)` (no UnityEngine types needed beyond floats, so it can be tested in `Tools~`).
- **Full day** (`t < .13` or `> .95`): quad off, original materials and orders back on every renderer, no RT work. The picture is the original one, bit for bit (measured in the mock-up: difference 0).
- Everything is a function of `Position`, cars and grannies. Water, moths and fireflies use `Time.time`: cosmetic, so two screens may differ in them.
- `RestoreOrders()` (Classic) also restores materials and releases RT and mesh.

### Fallback (a shader is missing, unsupported, or the RT fails)
No custom shader: set `SpriteRenderer.color` = ground ambient on ground sprites, actor ambient (clamped to 1) on actors, plus `fx_lantern` tinted ffb268 under the cars (order 1) at the lamps at alpha .25 and `fx_headlight` (order 1) at alpha .2. Contrast still passes: blue 2.7 before any headlight (calculated from the colours, not drawn).

## 8. Budget (estimate, not measured on a phone)
| | cost |
|---|---|
| memory | 1 RT 480 x 270 x 4 bytes = 0.5 MB |
| light map | 2 draw calls; about 75 quads with 16 cars and 8 grannies, about 1.2 times the RT area in total |
| ground quad | 2 passes over 1920 x 1080 = 4.1 M simple fragments, 1 texture read each. Today: 1 pass plus large overlapping beams |
| actors | same sprites as today; 1 more read, cars 2 more; small area |
| extra sprites | 10 lamps + 10 halos, 1 disc, water and insects in one mesh: about 5 draw calls |
| removed | 64 light sprites of today (4 per car) |
CPU: one mesh of about 300 vertices per frame, no allocations (fixed arrays).
If a phone is slow: drop pass 1 of the ground quad (haze and air), which halves the full-screen work.

## 9. Measured contrast (mock-up, WCAG ratio, paint against the road within 1 unit)
"tailgated" = another car's headlights on the car, and one passing in the next lane.

| deep night | blue | green | pink | yellow |
|---|---|---|---|---|
| alone | 2.58 | 2.75 | 6.19 | 6.53 |
| tailgated | 2.22 | 2.47 | 5.30 | 6.06 |
| today, without its beams | 1.2-1.6 | 1.3-1.4 | 2.0-2.7 | 1.9-2.2 |

- 16 cars + 8 grannies: the lowest car is 2.28.
- Not perfect: against only the brightest tenth of the road next to it (the spot right at a bumper) a car can drop to 1.06. The black outline, moon rim and lit windows separate it there.
- Purple granny 2.48, yellow granny 4.75, flags 6.0 and 6.4, pickup disc 6.8, bridge against river 1.84.
- Other hours (blue, the hardest): day 1.07 (the original art), golden 1.23, rose 1.57, dusk 2.29, before dawn 2.05, dawn 1.17. Never below the day.
