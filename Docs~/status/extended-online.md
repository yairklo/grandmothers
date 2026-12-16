# claude/extended-online: Extended rules in online 1v1 and team rooms

PR target: `astra/online-multiplayer-v2`. Never merge, never touch `main`/`gh-pages`. Classic must stay exactly as it is.
Do not change power balance, unlock times, traffic ramp or the shield (owner's decision).

## Done (written)
- Snapshot format with an Extended part, one-shot events, guest playback, host capture.
- `create+x`, `team:random+x`, `team:choose+x` give Extended. Menu: Extended is available for rooms ("Soon" is gone).
- Waiting, title and team lobby screens name the room's rules.
- Cherry-picked night-design's `DayNightCycle.Position` / `Show` (37f2ddc).
- `node --test Tests/GrannyPeer.test.cjs` passes.

## Not done yet
- **The C# has not been compiled yet** (no dotnet here; run the "Compile check and tests" workflow or open the PR).
- OnlineTests and LogicTests do not cover the new format yet; LogicTests still expects `create+x` to be Classic.
- `Tests/GrannyMobile.cjs` is updated but not run.
- No preview build, no host/guest run in browsers, no PR.

## Decisions
- **Frame**: header byte = phase (bits 0-1) + 4 "has ExtendedState" + 8 "has characters". Classic is 0 bytes larger
  than before. `Player.character` is the reserved byte per player: written for everyone in the mask only when
  somebody's is not 0, so 1v1 grows by 2 bytes once characters exist.
- Order: header, screens, players, ten cars, `ExtendedState` (if any), throws to the end of the packet.
- **ExtendedState** (`Assets/Online/ExtendedState.cs`): day position u16, exploded mask of the ten cars u16; extra cars
  (count, lane+active+exploded flags, position, sprite); pickups (count, id, kind, position, age); per granny u16 =
  9 power bits + 4 bits shield hits, then one byte of time left per active power; events (number of the newest u16,
  count, kind+power, detail, age in 1/100 s, position). Limits: 16 extra cars, 8 pickups, 16 events.
- PacketLimit stays 2048: the largest frame with everything at its limit is about 2000 characters by calculation.
- **Events** (`RoundEvents.cs`) are numbered and repeated in 5 snapshots; a guest plays each number once when playback
  reaches it, skips those before its first snapshot and those more than 1.5 s late. Host and guest play them with the
  same code, `ChaosDirector.Play` in `ChaosSync.cs`.
- **Guest** has a ChaosDirector in replay mode: its Update does nothing, so it never touches Time.timeScale.
  Guest cars stay enabled (`Car.Replay`), because the night lights only light enabled cars.
- **Version**: room id prefix `granny-crossing-v3-` and channel label `granny-v2`. Bump both with the format.
  An old cached page gets "Room not found ..." instead of unreadable frames.
- Panels: team rooms show only your own panel; 1v1 shows both, as on one device.
- Cancelling a team room before it is open now reloads the scene (it used to leave the team set-up behind).

## Next steps
1. Compile in CI, fix, add OnlineTests/LogicTests, run GrannyMobile.
2. Open the PR, request a preview build (`build-webgl.yml`, folder `preview`, never `next`; check nothing is queued).
3. Play host and guest in headless Chromium with a fake Peer (`Tests/e2e/`): Extended 1v1, team room with 3 clients,
   Classic 1v1, late joiner, Leave, rematch. Compare screenshots of the same moment.
4. Look at: icons over the heads against the P1/Y1 team tags; explosions; night on the guest.
