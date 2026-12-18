# 0069 — Ambient scenery runs on the frame clock, and a capture pins it

**Decided.** The board stands in water ([`Horizon`](../../client/Assets/View/Horizon.cs), `View/Water` in
`client/Assets/Art/Environment/`), and the water moves: its swell, its facets' glints and the wobble of the foam
line are functions of one global shader value, `_AmbientTime`. [`AmbientClock`](../../client/Assets/View/AmbientClock.cs)
writes that value every frame from the real seconds since the horizon was built. Made unattended on the
presentation pass of 14 December 2026, as a carve-out from [0019](0019-the-view-has-no-clock.md).

- **Ambient scenery is not the match, so 0019 does not reach it.** 0019 says nothing the simulation drives runs
  on a clock the simulation does not. Water, and any later cloud drift or foliage sway, is driven by nothing in
  the simulation: no tick, no event and no entity moves it. Tying it to the playback head was the alternative,
  and it would freeze the sea on pause and race it at eight times speed, which reads as the world being the
  match's playback rather than the place it happens in.
- **Only scenery reads the ambient clock.** Nothing a player reads to understand the match — a unit, an effect,
  a tower's pose, a bar — may read `_AmbientTime`. Those stay functions of the tick, as 0019 and
  [0068](0068-an-animation-is-a-score-sampled-by-tick-and-the-release-frame-is-the-shot.md) say.
- **A capture pins it.** `AmbientClock.Pin(seconds)` holds the value and stops the per-frame write until
  `Release`. `MatchFrameCapture.Run` and `BoardFrameCapture.Run` pin it at zero before they build anything, and
  building a horizon writes zero when nothing is pinned, so a frame drawn twice is the same frame. A play-mode
  test holds both halves: pinned, the value survives frames; released, it moves.
- **The clock is one global value, not a material property,** so the water's material stays the committed
  asset's copy and the SRP batcher keeps it in one batch.

**What it costs.** The view now has one reader of the wall clock, and the rule that keeps it out of the match
is a convention a test cannot see: a future effect shader that read `_AmbientTime` would pass every test and
draw a different picture each run. Two runs of the game do not show the same sea, which nobody has asked for.
