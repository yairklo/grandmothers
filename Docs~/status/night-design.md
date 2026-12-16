# Status: the night (branch claude/night-light)

Replaces the dark fill and halos with the approved design in `Docs~/night/spec.md`. Real game pictures: `Docs~/night/real/`.

**Done and seen in a real WebGL build** (headless Chromium, software rendering)
- All hours match the board. 16 cars at deep night, host and guest show the same light.
- Classic after Leave in the middle of the night: scenery identical to Classic before it, 0 pixels differ.
- Lowest car contrast on real frames: 2.24. Night frame time is no higher than the previous night's.

**Next**
1. Build with the latest small changes: look at the fallback (`HoldQuality 2`), a four player room and the win screen.
2. PR to astra/online-multiplayer-v2.

Test hooks (browser): `unity.SendMessage('ChaosDirector', 'HoldDay', 0.5)` holds the time of day (-1 lets go). `HoldQuality`: 1 cheap path, 0 full, -1 automatic, 2 (before the first dusk) no shaders. `Docs~/night/tools/drive.py` shows how to reach `unity`.
