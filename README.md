# Granny Crossing

> They hate each other's guts, but the road needs to be crossed.
> Armed with whatever is in their purse, from dentures to lipstick, two grannies race across a deadly highway and
> throw stuff at each other. First granny to reach her flag wins.

Unity **2021.3.12f1**, 2D, 1920×1080 landscape, local two-player on one keyboard. The base game is
[MohammadKhGh99/GrannyCrossing](https://github.com/MohammadKhGh99/GrannyCrossing) (developers Yair Klausner and
Mohammad Ghanayem, designers Ofek Mizrahi and Noam Semo, [itch.io page](https://ofex.itch.io/granny-crossing)); this repo
plays and looks like that original, plus two additions drawn in matching pixel art: **pickups with temporary powers**
and a **day/night cycle**. Traffic also **builds up silently and slowly over a match**. There is a WebGL build that
deploys to GitHub Pages.

## Run it

1. Install Unity **2021.3.12f1** (any 2021.3 LTS should work).
2. Open this folder as a project, open `Assets/Scenes/SampleScene.unity`, press Play.
3. Press any key on the title screen. `Esc` returns to the title mid-match; `Space` on the win screen returns to the title.

On a phone (the WebGL build in a mobile browser), two players share one phone in landscape; see
[Mobile: two players on one phone](#mobile-two-players-on-one-phone).

| | Purple granny (left) | Yellow granny (right) |
|---|---|---|
| Hop | `W` `A` `S` `D` | arrow keys |
| Throw along the rotating arrow (0.8 s cooldown) | `G` | `L` |

Core rules are unchanged: a thrown item sends the other granny back to the start, a car sends her back to the last safe
strip, first to her flag wins.

## What differs from the original

Everything below is created at runtime by `ChaosBootstrap` when the game scene loads; no prefabs were changed (the
only scene edit is the title-screen fix further down). Sprites, UI, screens, controls and the win flow are the
original ones. Nothing is ever announced: no meter, stage name, clock, centre-screen title, banner, pop-up text, hint or
sudden event. The only extra HUD is a small power panel in a player's bottom corner while that granny holds a power.

### Traffic builds up slowly

A match starts with exactly the original traffic: 10 cars, one per lane, original speeds. Twenty seconds after the
grannies are released, traffic starts to build along a smoothstep curve that is almost flat at first and eases into the
peak at about 6 min 20 s:

| Time after release | 1 min | 2 min | 3 min | 4 min | 5 min | 6 min 20 s |
|---|---|---|---|---|---|---|
| Car speed | ×1.01 | ×1.08 | ×1.17 | ×1.27 | ×1.35 | ×1.40 |
| Extra cars (on average) | 0 | ~1 | ~2–3 | ~4 | ~5 | 6 |

* **Speed** changes continuously (less than 0.0001 of the ramp per frame), with a slow ±5 % random drift on top (one
  wobble every ~20 s, faded in over the first 30 s, new random pattern each match).
* **Extra cars** join one at a time at random moments spread over the build-up, in lanes dealt from a shuffled deck so
  they spread across the road. Each starts off-screen and simply drives into view.
* With more than one car in a lane, a car never drives through the one ahead: it matches its speed and drops back if
  it is too close. With the original 10 cars this never happens, so the opening is unchanged.
* On the win screen traffic returns to the original speed. Back on the title screen the extra cars are removed.

### Additions (on by default)

Two toggles in the settings asset ([Tuning](#tuning)) switch them off. While a toggle is off, that feature creates
no objects, renders nothing and draws nothing in the HUD.

**`dayNightEnabled`: day and night.** A slow day → dusk → night → dawn cycle inside every match (120 s per cycle by
default, so the light changes gradually). At night the screen is tinted and every car switches on **two headlight
beams** (from its front-left and front-right lamps) and **two tail lights** (rear corners). The grannies carry a lantern
glow. Grannies, thrown items and pickups are drawn above the darkness. Other modes (`dayNightMode`):
`AlternatingRounds`, `AlwaysDay`, `AlwaysNight`.

**`pickupsEnabled`: pickups and powers.** Badges spawn on the roads and safe strips; walk into one to grab it. Powers are
timed. Active ones show as badges over the granny's head and in a small panel in that player's bottom corner (badge +
timer bar, no text; purple panel left, yellow panel right).

| Pickup | Effect | Default |
|---|---|---|
| **Car Buster** | Your throws blow up cars they touch (explosion, shake, hit-stop). The car drives back in after 2.5 s. | 9 s |
| **Shield** | Bubble that absorbs 2 hits from cars or thrown items. | 12 s |
| **Shotgun Purse** | Each throw is a 5-item fan. | 10 s |
| **Turbo Hops** | Hops are 1.7× longer. | 8 s |
| **Magnet** | Pulls pickups toward you and widens your grab range. | 9 s |
| **Slow-Mo** | The world slows to half speed. | 5 s |
| **Freeze** (curse) | **The other granny** is frozen in an ice block. | 3 s |
| **Wild Arrow** (curse) | The other granny's aim arrow spins fast and randomly reverses. | 6 s |
| **Backwards** (curse) | The other granny's controls are reversed. | 6 s |

Pickups come more often as traffic builds (every 8 s at the start, 2.5 s at the peak), and each has a `minChaos`
(traffic ramp level, 0–1) before it appears.

### Pixel art for the additions

The additions use the restyled pixel-art pack (PPU 20, Point filter, no compression), which lives in
**`Assets/Resources/Art/Restyle/`**. It was moved there from `Assets/Art/Restyle/` with its `.meta` files, so the GUIDs and
import settings are unchanged. `ArtKit.cs` loads it by sprite name with `Resources.LoadAll`.

| Sprite | Used for |
|---|---|
| `pickup_base` + `pickups_sheet` badge + `pickup_sparkle` (small) | Pickups on the road (~3.8 units, bobbing, pop-in, blinking before they vanish, twinkling sparkle) |
| `pickups_sheet` badges | Icons over the granny's head and in the power panel |
| `fx_headlight` ×2, `fx_taillight` ×2 per car, `fx_lantern` | Night lights (beam apex on each front lamp; tints in settings) |
| `fx_shield_bubble`, `fx_ice`, `fx_shockwave` | Shield, freeze curse, magnet field and all expanding rings |
| `fx_explosion`, `fx_lantern`, `sparkle_small` | Car Buster explosion (blast, flash, smoke) and sparkle bursts |
| `hud_panel_purple` / `hud_panel_yellow` (9-slice), `hud_timer_bar` (9-slice) | The power panels, drawn at an integer pixel scale |

The pack's `hud_meter_frame`, `hud_meter_fill` and `banner_strip` are deliberately **not used** (no meter, no banners).
If a sprite is missing, that item falls back to the old procedural shape, and a warning names it once in the console.

### Mobile: two players on one phone

Hold the phone in landscape. **Player 1 (purple) plays on the left half, Player 2 (yellow) on the right half.**

| | Left half (Player 1) | Right half (Player 2) |
|---|---|---|
| Hop | D-pad in the bottom-left corner, or swipe anywhere on the left half | D-pad in the bottom-right corner, or swipe anywhere on the right half |
| Throw | Purple round button | Yellow round button |
| Title screen | Tap anywhere to start | |
| Win screen | Tap anywhere to go back to the title (taps are ignored for the first 1.2 s) | |

* **Multitouch**: both players can press at the same time.
* **Touch buttons are virtual keys.** A finger on Player 1's "up" button holds `W`; the other buttons hold `S` `A` `D`
  and `G`, and on the right half the arrow keys and `L`. A tap on the title or win screen holds `Space`.
  * Every frame, before any game script runs, `TouchControls` passes the held keys to `GameKeys`. The game's
    unchanged keyboard logic reads `GameKeys` instead of `Input`: `KeyboardGrannyInput` (`GetKeyDown`, as in the
    original `Grandmother.cs`) and `GameController` (`anyKeyDown`, `GetKey(Space)`).
  * So touch and keyboard run through one code path with identical timing. A press is one key-down however long you
    hold it, exactly like holding a key. A swipe is a one-frame key tap.
  * A finger is bound to the button it lands on and holds that key until it lifts. Touch phases are not used to
    detect presses, so a browser repeating "Began" or a finger wobbling across a button edge cannot add steps.
* The buttons are drawn in the game's pixel style (thick black outline, light keys, team-coloured throw buttons with a
  purse) and are semi-transparent. They only appear on touch devices: in mobile browsers, or as soon as a touch is seen
  on a desktop touchscreen. They are only shown while a match is being played.
* While the buttons are shown, the small power panels move from the bottom corners to the top corners.
* The keyboard keeps working everywhere (`GameKeys` = keyboard OR virtual keys).
* **Input log:** add `?inputlog` to the page URL (it is always on in the Editor and in development builds). A small
  overlay then counts steps, throws and key-downs per source for each player, and every step and throw is written to
  the console with its frame number and source. Play the same pattern on keyboard and on touch and compare.
* There is no on-screen button for `Esc` (back to the title mid-match). Reload the page instead.

**Web page (`Assets/WebGLTemplates/GrannyMobile/`, selected in Player Settings → WebGL → Resolution and Presentation):**

* The game canvas fills the browser window at 16:9, with black bars where the screen is wider or taller, so the
  original framing and screens are unchanged. It resizes on rotation and when the browser's address bar shows or hides.
* Viewport meta tags turn off zoom. Page scrolling, pinch zoom, double-tap zoom and long-press menus are blocked.
* In portrait on a touch device, a "ROTATE YOUR PHONE TO PLAY" screen is shown.
* On the first tap, Android browsers switch to fullscreen and lock landscape. iPhone Safari allows neither, but the
  page still fills the screen without scrolling.
* Rendering resolution is capped at 2× device pixels to keep the frame rate up on phones.
* The loading bar uses the same pixel style. Unity's "WebGL is not supported on mobile" banner is suppressed.

### Input is pluggable

`Grandmother` reads commands from an `IGrannyInput` (`Assets/Scripts/Input/IGrannyInput.cs`). By default that is
`KeyboardGrannyInput`, which reads the original keys through `GameKeys` (keyboard plus touch virtual keys). A bot can
use `VirtualGrannyInput.PressUp()/PressFire()/...` by putting it on the granny's GameObject, or any other
`IGrannyInput` component, which then replaces the default. No bot is included.

The engine-independent part of the input lives in its own assembly, `Assets/Scripts/Input/Core/` (`GrannyInputCore`).
It contains the virtual key state, the touch-to-key mapper and the key map, and has no UnityEngine reference, so it
can be tested outside Unity.

## Tuning

All knobs live in one asset: **`Assets/Resources/Chaos/ChaosSettings.asset`**. Select it and edit it in the
Inspector; every field has a tooltip. If the asset is missing, the built-in defaults (the same values) are used.
`Assets > Create > Granny Crossing > Game Settings` makes more presets: drop a `ChaosDirector` component into the scene
and assign one.

| Section | Knobs |
|---|---|
| Additions | `pickupsEnabled` (on), `dayNightEnabled` (on) |
| Traffic build-up | `trafficRampEnabled` (on; off = original traffic all match), `trafficRampDelay` (20 s), `trafficRampSeconds` (360 s), `speedMultiplierStart` (1) / `speedMultiplierPeak` (1.4), `extraCarsStart` (0) / `extraCarsPeak` (6), `extraCarArrivalJitter`, `speedVariation` (0.05), `speedVariationPeriod` (20 s), `carRespawnDelay` |
| Pickup rate | `firstPickupDelay`, `pickupIntervalStart/AtMax/Jitter`, `maxPickupsStart/AtMax`, `pickupLifetime`, `pickupGrabRadius`, `islandSpawnChance` |
| Pickup table | per pickup: `enabled`, `weight`, `duration`, `minChaos` |
| Power tuning | `spreadCount`, `spreadAngle`, `speedBoostHopMultiplier`, `magnetRadius`, `shieldHits`, `slowMoScale`, `wildArrowSpeedFactor` |
| Day/night | `dayNightMode`, `cycleSeconds` (120), `maxDarkness`, tints, `lightIntensity`, `headlightColor` (multiplies the beam art), `headlightBeamLength` (8 units) |
| Juice (pickups only) | `screenShake`, `hitStopSeconds`, `sfxVolume`, `explosionClip` |

## What changed in the original scripts and scene

| File | Change |
|---|---|
| `Grandmother.cs` | Input via `IGrannyInput` (same keys, merged with the touch controls); hooks for the optional powers, all of them no-ops while no power is active; fixed a latent infinite loop when picking a free item from the pool and a leak of the in-flight item counter across matches. |
| `Car.cs` | Registry of active cars, global speed multiplier (traffic build-up), car-following for lanes with extra cars, `Explode()`/respawn for Car Buster. With the original 10 cars and multiplier 1 it behaves exactly like the original. |
| `BombManager.cs` | Car-buster overlap test; a pre-set direction is no longer overwritten in `Start()` (needed for spread throws). The night sorting order is only applied when day/night is on. |
| `GameController.cs` | `MatchStarted` / `MatchEnded` events, state accessors, car spawning factored into `SpawnCar`, `SpawnExtraCar` for the build-up, and `TouchTapPending`: a tap counts like any key on the title screen and like `Space` on the win screen. |
| `SampleScene.unity` | Title-screen crop fix (below). |

### Title screen crop fix

**Before:** the StartGame, Player1Won and Player2Won canvases used *Constant Pixel Size*. Their image is a fixed
1921×1082 screen pixels, so any window smaller than 1920×1080 cut it off at the edges. At 1280×720, about 320 px was
lost on each side, and the title read "iRANNY CROSSINC".

**After:** those three `CanvasScaler`s use *Scale With Screen Size*, with reference 1920×1080 and match mode *Expand*.
At 1920×1080 nothing changes (scale factor 1). At any other size the whole image is scaled to fit: at 1280×720 the
factor is 0.667 and the full "GRANNY CROSSING" shows. On aspect ratios other than 16:9 there are thin margins instead
of cropping. The art itself is unchanged. The lives canvas (inactive) was already scaling and is untouched.

## WebGL build & GitHub Pages

`.github/workflows/build-webgl.yml` builds the game with [game-ci/unity-builder](https://game.ci/docs/github/builder)
(Unity 2021.3.12f1, WebGL) and deploys it to GitHub Pages. WebGL player settings are already set for static hosting:
**compression disabled** (GitHub Pages cannot send the `Content-Encoding` header Unity's gzip/brotli builds need),
the custom responsive `GrannyMobile` page template (see the mobile section), and 128 MB initial memory.

When it runs: pushes to `main` and manual runs build and deploy; pull requests from this repo build only and attach the
result as a downloadable artifact. A separate workflow, `compile-check.yml`, needs no secrets.

### Secrets you must add

Repository **Settings > Secrets and variables > Actions > New repository secret**:

| Secret | Value |
|---|---|
| `UNITY_LICENSE` | The **full text** of a Unity license file (`.ulf`). See below. |
| `UNITY_EMAIL` | Email of the Unity account that owns the license. |
| `UNITY_PASSWORD` | Password of that Unity account. |

If any is missing the workflow stops with a message naming which one (on pull requests it skips the build instead).

**Getting `UNITY_LICENSE` (Unity Personal).** Activate Unity once on any computer through Unity Hub, then copy the
contents of the license file it created:

* Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
* macOS: `/Library/Application Support/Unity/Unity_lic.ulf`
* Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`

Paste the whole file into the secret. The older route (game-ci's activation-request workflow, upload the `.alf` at
license.unity3d.com, paste the returned `.ulf`) may still work; see the
[game-ci activation guide](https://game.ci/docs/github/activation), which is the source of truth since Unity changes
licensing rules from time to time. Pro/Plus licenses use `UNITY_SERIAL` instead, which this workflow does not wire up.

### One-time Pages setting

**Settings > Pages > Build and deployment > Source: GitHub Actions.** The site then lives at
`https://<owner>.github.io/<repo>/` (for this repo: `https://yairklo.github.io/grandmothers/`). The old workflow pushed to a
`gh-pages` branch; this one uses the official Pages deployment instead, so that branch is no longer used.
(`vercel.json` is left in place for anyone deploying to Vercel; it is not needed on Pages.)

Desktop browsers (keyboard) and phones in landscape (touch, two players on one phone) both work from the same link.

## Developer tooling (no Unity needed)

```bash
./Tools~/CompileCheck/compile-check.sh     # compile Assets/Scripts against UnityEngine 2021.3 reference assemblies
dotnet run --project Tools~/LogicTests     # unit tests: traffic ramp, extra-car timing, speed drift, weighted picks, day/night, keyboard-vs-touch input parity
```

Needs the .NET 8 SDK and internet (the Unity reference DLLs come from the `UnityEngine.Modules` NuGet package). These catch
compile errors and ramp regressions; they do **not** run the game. `UnityEngine.UI` is replaced by a stub that declares
only `Image`.

**Input parity test.** `Assets/Tests/EditMode/` holds a Unity EditMode test, run from Window → General → Test Runner →
EditMode → Run All; `Tools~/LogicTests` runs the same scenarios. Each scenario plays one press pattern twice: once on a
simulated keyboard (Unity's `GetKeyDown` semantics) and once with fingers on the on-screen buttons, through the game's
real `TouchKeyMapper` → `VirtualKeyState` → `GrannyInputFrame.FromKeys`. It then checks that both give the same
steps and throws **on the same frames**. The patterns cover:

* taps of every button lasting 1–30 frames, and holds of 240 frames (one step, or one throw);
* mashing, overlapping fingers, and both players pressing at once;
* taps shorter than a frame, and a browser dropping the touch-end event;
* fingers wobbling across button edges, and swipes;
* a random 3000-frame session.

## Credits

Developers: Yair Klausner, Mohammad Ghanayem. Designers: Ofek Mizrahi, Noam Semo. Background music: "8 Bit Menu" by
David Renda (FesliyanStudios.com). Windows build of the original game:
[download](https://github.com/MohammadKhGh99/GrannyCrossing/raw/master/Granny%20Crossing%20Windows%20Build.zip).
