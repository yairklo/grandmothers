# Granny Crossing

> They hate each other's guts, but the road needs to be crossed.
> Armed with whatever is in their purse, from dentures to lipstick, two grannies race across a deadly highway and
> throw stuff at each other. First granny to reach her flag wins.

Unity **2021.3.12f1**, 2D, 1920×1080 landscape, local two-player on one keyboard. The base game is
[MohammadKhGh99/GrannyCrossing](https://github.com/MohammadKhGh99/GrannyCrossing) (developers Yair Klausner and
Mohammad Ghanayem, designers Ofek Mizrahi and Noam Semo, [itch.io page](https://ofex.itch.io/granny-crossing)); this repo
plays and looks like that original, with one change you feel rather than see: **traffic slowly builds up over a
match**. Pickups/powers and a day/night theme are in the code but **switched off by default** (one toggle each). There is
also a WebGL build that deploys to GitHub Pages.

## Run it

1. Install Unity **2021.3.12f1** (any 2021.3 LTS should work).
2. Open this folder as a project, open `Assets/Scenes/SampleScene.unity`, press Play.
3. Press any key on the title screen. `Esc` returns to the title mid-match; `Space` on the win screen returns to the title.

| | Purple granny (left) | Yellow granny (right) |
|---|---|---|
| Hop | `W` `A` `S` `D` | arrow keys |
| Throw along the rotating arrow (0.8 s cooldown) | `G` | `L` |

Core rules are unchanged: a thrown item sends the other granny back to the start, a car sends her back to the last safe
strip, first to her flag wins.

## What differs from the original

Everything below is created at runtime by `ChaosBootstrap` when the game scene loads; no prefabs were changed (the
only scene edit is the title-screen fix further down). Sprites, UI, screens, controls and the win flow are the
original ones. There is **no extra HUD**: no meter, stage name, clock, banner, hint or event of any kind.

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

### Optional features (off by default)

Two toggles in the settings asset ([Tuning](#tuning)) turn these back on. While a toggle is off, that feature creates
no objects, renders nothing and draws nothing in the HUD.

**`dayNightEnabled`: day and night.** A day → dusk → night → dawn cycle inside every match (60 s per cycle by default).
At night the screen is tinted, cars switch on headlights and tail-lights, and the grannies carry a lantern glow.
Grannies, thrown items and pickups are drawn above the darkness. Other modes (`dayNightMode`): `AlternatingRounds`,
`AlwaysDay`, `AlwaysNight`.

**`pickupsEnabled`: pickups and powers.** Badges spawn on the roads and safe strips; walk into one to grab it. Powers
are timed, and active ones show as icons over the granny's head and as timer bars in the bottom corners.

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

The restyled pixel-art pack in `Assets/Art/Restyle/` is committed but **not used yet**. The pickups and day/night still
draw their own procedural sprites.

### Input is pluggable

`Grandmother` reads commands from an `IGrannyInput` (`Assets/Scripts/Input/IGrannyInput.cs`). The default is
`KeyboardGrannyInput` (the keys above). `VirtualGrannyInput` exposes `PressUp()/PressFire()/...` for on-screen touch
buttons or a bot: put it on the granny's GameObject and it is used instead of the keyboard. No bot or touch UI is included.

## Tuning

All knobs live in one asset: **`Assets/Resources/Chaos/ChaosSettings.asset`**. Select it and edit it in the
Inspector; every field has a tooltip. If the asset is missing, the built-in defaults (the same values) are used.
`Assets > Create > Granny Crossing > Game Settings` makes more presets: drop a `ChaosDirector` component into the scene
and assign one.

| Section | Knobs |
|---|---|
| Optional features | `pickupsEnabled` (off), `dayNightEnabled` (off) |
| Traffic build-up | `trafficRampEnabled` (on; off = original traffic all match), `trafficRampDelay` (20 s), `trafficRampSeconds` (360 s), `speedMultiplierStart` (1) / `speedMultiplierPeak` (1.4), `extraCarsStart` (0) / `extraCarsPeak` (6), `extraCarArrivalJitter`, `speedVariation` (0.05), `speedVariationPeriod` (20 s), `carRespawnDelay` |
| Pickup rate | `firstPickupDelay`, `pickupIntervalStart/AtMax/Jitter`, `maxPickupsStart/AtMax`, `pickupLifetime`, `pickupGrabRadius`, `islandSpawnChance` |
| Pickup table | per pickup: `enabled`, `weight`, `duration`, `minChaos` |
| Power tuning | `spreadCount`, `spreadAngle`, `speedBoostHopMultiplier`, `magnetRadius`, `shieldHits`, `slowMoScale`, `wildArrowSpeedFactor` |
| Day/night | `dayNightMode`, `cycleSeconds`, `maxDarkness`, tints, `lightIntensity`, `headlightColor` |
| Juice (pickups only) | `screenShake`, `hitStopSeconds`, `sfxVolume`, `explosionClip` |

## What changed in the original scripts and scene

| File | Change |
|---|---|
| `Grandmother.cs` | Input via `IGrannyInput` (same keys); hooks for the optional powers, all of them no-ops while no power is active; fixed a latent infinite loop when picking a free item from the pool and a leak of the in-flight item counter across matches. |
| `Car.cs` | Registry of active cars, global speed multiplier (traffic build-up), car-following for lanes with extra cars, `Explode()`/respawn for Car Buster. With the original 10 cars and multiplier 1 it behaves exactly like the original. |
| `BombManager.cs` | Car-buster overlap test; a pre-set direction is no longer overwritten in `Start()` (needed for spread throws). The night sorting order is only applied when day/night is on. |
| `GameController.cs` | `MatchStarted` / `MatchEnded` events, state accessors, car spawning factored into `SpawnCar`, and `SpawnExtraCar` for the build-up. |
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
1280×720 canvas, 128 MB initial memory.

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

Desktop browsers with a keyboard are the target. Touch controls are not implemented (see "Input is pluggable").

## Developer tooling (no Unity needed)

```bash
./Tools~/CompileCheck/compile-check.sh     # compile Assets/Scripts against UnityEngine 2021.3 reference assemblies
dotnet run --project Tools~/LogicTests     # unit tests for the pure maths (traffic ramp, extra-car timing, speed drift, weighted picks, day/night)
```

Needs the .NET 8 SDK and internet (the Unity reference DLLs come from the `UnityEngine.Modules` NuGet package). These catch
compile errors and ramp regressions; they do **not** run the game. `UnityEngine.UI` is replaced by a stub that declares
only `Image`.

## Credits

Developers: Yair Klausner, Mohammad Ghanayem. Designers: Ofek Mizrahi, Noam Semo. Background music: "8 Bit Menu" by
David Renda (FesliyanStudios.com). Windows build of the original game:
[download](https://github.com/MohammadKhGh99/GrannyCrossing/raw/master/Granny%20Crossing%20Windows%20Build.zip).
