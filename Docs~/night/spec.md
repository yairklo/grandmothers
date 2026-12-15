# Night look: spec (work in progress)

Chosen direction: B, "lamplight and moon". See `nightmock.py` (`FINAL`) for every number; it is the source of truth until this file is complete.
Technique: a 480 x 270 light render target (1 texel = 0.2 units), multiplied over the ground only (drawn after sorting order 1, before 2).
Cars are drawn above it with their own shader: brighter ambient + the same light map, lit windows, lamps and a moon rim keyed from exact palette colours.
