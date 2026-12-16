# Status: the night (branch claude/night-light, PR #20)

Done and waiting for review. Not merged. Design and numbers: `Docs~/night/spec.md`. Real game pictures: `Docs~/night/real/`.

**Seen in a real WebGL build** (headless Chromium, software rendering, built from 4bf6508)
- All hours match the board, at 1280x720 and 844x390. 16 cars. Host and guest, and four players, see the same light.
- Classic after Leave at night: the static board is pixel-identical to Classic before it.
- Shield, Wild Arrow, pickups, throws, tags, panels, win at night. The path without shaders.
- Lowest car contrast and frame times: sections 8 and 9 of the spec.

**Not seen**
- A real phone or GPU, Safari, eight players at once, a car explosion at night.

Test hooks (browser): `unity.SendMessage('ChaosDirector', 'HoldDay', 0.5)` holds the time of day (-1 lets go). `HoldQuality`: 1 cheap path, 0 full, -1 automatic, 2 (before the first dusk) no shaders. `Docs~/night/tools/drive.py` shows how to reach `unity`.
