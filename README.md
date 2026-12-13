# Granny Crossing

> They hate each other's guts, but the road needs to be crossed.
> Armed with whatever is in their purse, from dentures to lipstick, two grannies race across a deadly highway and
> throw stuff at each other. First granny to reach her flag wins.

Unity **2021.3.12f1**, 2D, 1920×1080 landscape, local two-player on one keyboard. The base game is
[MohammadKhGh99/GrannyCrossing](https://github.com/MohammadKhGh99/GrannyCrossing) (developers Yair Klausner and
Mohammad Ghanayem, designers Ofek Mizrahi and Noam Semo, [itch.io page](https://ofex.itch.io/granny-crossing)); this repo
adds a first feature pass on top: **day/night themes, pickups with temporary powers, and escalating chaos**, plus a
WebGL build that deploys to GitHub Pages.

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

## New features

Everything below is created at runtime by `ChaosBootstrap` when the game scene loads, so **the scene and prefabs are
untouched**. Set `chaosEnabled` off in the settings asset (see [Tuning](#tuning)) to get the original game back.

### 1. Day and night

A smooth **day → dusk → night → dawn cycle** inside every match (60 s per cycle by default). At night the screen is
tinted, **cars switch on headlights and tail-lights**, and the grannies carry a lantern glow. Thrown items, grannies and
pickups are drawn above the darkness so the game stays readable. No custom shaders: it is a tint overlay plus soft light
sprites, so it works everywhere including WebGL.

Alternative modes (`dayNightMode`): `AlternatingRounds` (match 1 day, match 2 night, ...), `AlwaysDay`, `AlwaysNight`.

### 2. Pickups

Glowing badges spawn on the roads and on the safe strips. Walk into one to grab it. Powers are timed; grab the same one
again to refresh it. Several can be active at once (a shotgun that also blows up cars is the point).

| Pickup | Effect | Default |
|---|---|---|
| **Car Buster** | Your throws blow up cars they touch (and keep flying, so they can chain). Explosion with flash, shockwave, debris, smoke, screen shake, hit-stop and sound. The car drives back in after 2.5 s. | 9 s |
| **Shield** | Bubble that absorbs 2 hits from cars or thrown items. | 12 s |
| **Shotgun Purse** | Each throw is a 5-item fan. | 10 s |
| **Turbo Hops** | Hops are 1.7× longer. | 8 s |
| **Magnet** | Pulls pickups toward you and widens your grab range. | 9 s |
| **Slow-Mo** | The world slows to half speed (grannies' hops stay snappy). | 5 s |
| **Freeze** (curse) | **The other granny** is frozen in an ice block. | 3 s |
| **Wild Arrow** (curse) | The other granny's aim arrow spins fast and randomly reverses. | 6 s |
| **Backwards** (curse) | The other granny's controls are reversed. | 6 s |

Curses are the old commented-out hit effects (freeze, wild arrow, reversed directions) turned into pickups that hit your
rival instead of a thrown item. Active powers show as icons over the granny's head and as timer bars in the screen corners.

### 3. Escalating chaos

A **chaos meter** (top of the screen) fills from 0 to 100 % over `rampDuration` (75 s by default; the curve is
`(t / duration) ^ exponent`). It crosses five named stages: **CALM, BUSY, RUSH HOUR, MAYHEM, TOTAL CHAOS**. Each stage-up
gets a banner, a horn and a shake. As chaos rises:

* **Traffic**: cars speed up to 1.8× and up to 8 extra cars join the original 10.
* **Pickups**: the spawn gap shrinks from 8 s to 2.5 s, more can lie around at once (2 to 6), and nastier pickups unlock
  (each pickup has a `minChaos`).
* **Weird events** (one at a time, announced by a banner and siren, with 1.5 s warning before they hit):

| Event | What happens | Unlocks at |
|---|---|---|
| Purse Rain | A burst of free pickups | 15 % |
| Blackout | Sudden night, headlights only | 20 % |
| Pea Soup Fog | Visibility drops | 25 % |
| Wrong Way | Four lanes turn around | 35 % |
| Monster Trucks | All cars grow 1.55× | 40 % |
| Honk Hour | Cars +45 % speed and every extra car floods in | 50 % |
| Disco Night | Colour-cycling lights | 55 % |

### Input is pluggable

`Grandmother` reads commands from an `IGrannyInput` (`Assets/Scripts/Input/IGrannyInput.cs`). The default is
`KeyboardGrannyInput` (the keys above). `VirtualGrannyInput` exposes `PressUp()/PressFire()/...` for on-screen touch
buttons or a bot: put it on the granny's GameObject and it is used instead of the keyboard. No bot or touch UI is included.

## Tuning

All knobs live in one asset: **`Assets/Resources/Chaos/ChaosSettings.asset`** (select it and edit in the Inspector;
every field has a tooltip). If it is missing, the built-in defaults are used. `Assets > Create > Granny Crossing > Chaos
Settings` makes additional presets; drop a `ChaosDirector` component into the scene and assign a preset to use it.

| Section | Knobs |
|---|---|
| Master | `chaosEnabled`, `pickupsEnabled`, `eventsEnabled` |
| Chaos ramp | `rampDuration`, `rampExponent`, `stageThresholds`, `stageNames` |
| Traffic | `extraCarsAtMax`, `carSpeedMultiplierAtMax`, `carRespawnDelay` |
| Pickup rate | `firstPickupDelay`, `pickupIntervalStart/AtMax/Jitter`, `maxPickupsStart/AtMax`, `pickupLifetime`, `pickupGrabRadius`, `islandSpawnChance` |
| Pickup table | per pickup: `enabled`, `weight`, `duration`, `minChaos` |
| Power tuning | `spreadCount`, `spreadAngle`, `speedBoostHopMultiplier`, `magnetRadius`, `shieldHits`, `slowMoScale`, `wildArrowSpeedFactor` |
| Events | `firstEventChaos`, `eventIntervalStart/AtMax/Jitter`, `eventTelegraphSeconds`, per event: `enabled`, `weight`, `duration`, `minChaos` |
| Day/night | `dayNightMode`, `cycleSeconds`, `maxDarkness`, tints, `lightIntensity`, `headlightColor` |
| Juice | `screenShake`, `hitStopSeconds`, `sfxVolume`, `explosionClip` |

The ramp defaults are a guess about how long matches last (roughly 40 to 90 s). Playtest and adjust `rampDuration` first.

## What changed in the original scripts

| File | Change |
|---|---|
| `Grandmother.cs` | Input via `IGrannyInput`; hooks for freeze / reversed controls / hop length / wild arrow / spread throw / shield; fixed a latent infinite loop when picking a free item from the pool and a leak of the in-flight counter across matches; `StartGame()` clears powers. |
| `Car.cs` | Registry of active cars, global speed multiplier, `Explode()`/respawn, wrap-around that also works for reversed cars, scale hook. Behaviour with chaos disabled is identical. |
| `BombManager.cs` | Car-buster overlap test; a pre-set direction is no longer overwritten in `Start()` (needed for spread throws). Items are drawn above the night overlay. |
| `GameController.cs` | `MatchStarted` / `MatchEnded` events, state accessors, car spawning factored into `SpawnCar`, `SpawnExtraCar` for the traffic ramp. |

At night only, grannies and their arrows are drawn above the darkness (sorting order 7/8); by day the original sorting is restored.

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
dotnet run --project Tools~/LogicTests     # unit tests for the chaos maths (ramp, stages, weighted picks, day/night)
```

Needs the .NET 8 SDK and internet (the Unity reference DLLs come from the `UnityEngine.Modules` NuGet package). These catch
compile errors and ramp regressions; they do **not** run the game. `UnityEngine.UI` is replaced by a stub that declares
only `Image`.

## Credits

Developers: Yair Klausner, Mohammad Ghanayem. Designers: Ofek Mizrahi, Noam Semo. Background music: "8 Bit Menu" by
David Renda (FesliyanStudios.com). Windows build of the original game:
[download](https://github.com/MohammadKhGh99/GrannyCrossing/raw/master/Granny%20Crossing%20Windows%20Build.zip).
