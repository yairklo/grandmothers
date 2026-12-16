# WebGL room tests

Use a built Extended Online preview (PR #14 or compatible snapshot v3).
From the repository root start the server in one terminal and run the test in another.

```sh
python3 Docs~/tools/serve.py /path/to/preview/claude/extended-online
```

```sh
# Python 3.11+, Chromium with WebGL2
python3 -m pip install playwright
CHROME=/usr/bin/chromium OUT=/tmp/granny-evidence python3 Tests/e2e/play.py
```

The test waits for a full day cycle and an extra car, using key presses to pursue pickups. Each tab loads the actual Unity player. The local Peer substitute uses BroadcastChannel
for same-origin delivery. It captures outgoing and incoming snapshots without
changing their payload. This exercises browser input, room logic, serialization,
guest rendering and scene reloads. It cannot verify PeerJS signaling, WebRTC,
NAT traversal or network latency. Run on a machine that can render three tabs
concurrently. The game times out silent connections after 10 seconds.

Inspect the paired PNGs and console.log after each run. Packet equality
does not prove visual equality. Counts are received snapshots per second,
not rendered FPS. The long duel waits for natural time progression.
Random pickups and explosions are observations, not guaranteed coverage.
