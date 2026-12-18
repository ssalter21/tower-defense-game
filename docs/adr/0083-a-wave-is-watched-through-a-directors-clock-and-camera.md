# 0083 — A wave is watched through a director's clock and camera

**The aim is Sam's. Every detail below was picked unattended and awaits him.** On 18 December 2026 he said the
game *"feels shallow and amateurish"*, that *"the play phase needs to be snappier and exciting"*, and *"make
assumptions for the rest and build. I will adjust if needed later."*

## What a player now sees

- **The speed follows the fight.** Watching a wave, quiet stretches play at 4×, fights at 1×, and the first leak
  and the last kill of the wave each get about a second and a half of 0.25×. The speed eases between them and
  never jumps; the speed button shows the speed it is at. *Auto speed* on the playback bar is on when a wave opens.
  A press of the speed button, the pause button, *To the end* or a drag of the scrub bar turns it off for that
  wave, and pressing *Auto speed* turns it back on. Switching between *Defence* and *Offence* keeps each view's
  setting as it was left, as the tick and the speed already were.
- **The camera follows the fight.** *Auto camera* eases the camera toward where the towers are shooting, closer
  than the whole-board view, holds a spot for at least four seconds of play, cuts to the road's end a moment
  before a creep gets through and to the last kill, and goes back to the whole board when nothing has been
  shot at for four seconds. Any orbit, pan, scroll, flight or *F* from the player turns it off, and it stays off,
  across waves, until *Auto camera* is pressed. When a wave it was steering ends, the camera goes back to the
  whole board for the build.
- **A damage meter**, top right under the header: the towers being watched, most damage first, each with its
  portrait ([ADR-0070](0070-a-portrait-is-a-baked-render-of-the-unit-at-215-degrees.md)), name, a bar against the
  leader and the damage so far; eight rows and a *+N more* line. It is titled *Your towers* on the defence and
  *Their towers* on the offence. A row glows gold for a moment after its tower kills.
- **A leak lands.** Watching the defence, the header's health falls on each leak's tick, from the health the
  round began with to the health the run ends it on, in equal steps per leak; on a leak the health group swells
  and its bar flashes pale, and the camera shakes for twelve ticks. On the offence a leak is the player's own creep getting through, and nothing shakes. The leak's sound is the existing *LeakSting*
  cue ([ADR-0072](0072-sound-is-synthesised-at-load-and-triggered-by-the-tick.md)); no sound was added.

## How it is built

- **A pre-pass, not a forecast.** [`WatchPlan.Of`](../../client/Assets/View/WatchPlan.cs) plays a fresh copy of
  the watched match headless, once, when watching begins — about 8 ms for a 2,200-tick wave — and keeps per window
  of 10 ticks the damage dealt, kills, leaks, how many towers have a target and where along the road they aim.
  The match has already been resolved by then, so this computes nothing a build phase could see, and
  [the vision's section 9](../vision.md#9-the-planning-phase-is-the-game) stands.
- **Every effect is a function of the tick.** The speed curve, the camera's subject, the shake and the pulse are
  read off the plan at the tick on screen, never off events heard live, so a seek draws the same frame
  ([ADR-0007](0007-snapshot-is-the-only-view-input.md), [ADR-0008](0008-match-events-are-decorative.md),
  [ADR-0026](0026-seeking-re-simulates-rather-than-caching.md)). Only the camera's glide toward its subject
  eases in real time, as every camera move already did.
- **The curve.** A window's interest is its damage over the wave's busiest window, at least one half for a kill,
  one quarter for a tower with a target, and one for a leak; its speed is 4× at no interest and 1× at a half or
  more, interpolated in powers of two. The curve may move at most 0.05 of a doubling per tick, so a fight is
  slowed into before it arrives. The two beats hold 0.25× for 12 ticks, from 3 before the moment to 8 after, moved earlier where the wave ends sooner — a last kill usually ends the wave, so it is slowed into — and are eased in and out
  at 0.25 of a doubling per tick.
- **The meter reads the match.** It ranks `Match.DamageByTower` at the tick on screen, which a seek rebuilds, so it
  is right after a scrub.
- **The pieces.** [`WatchDirector`](../../client/Assets/View/WatchDirector.cs) steers
  [`OrbitCameraRig`](../../client/Assets/View/OrbitCameraRig.cs) through `Glide` and `Shake` and stops on its
  `Steered`; [`DamageMeter`](../../client/Assets/View/DamageMeter.cs) is its own panel;
  [`PlaybackController`](../../client/Assets/View/PlaybackController.cs) gains `Pace`, `AutoPaced` and
  `CurrentSpeed`, and a manual `Speed` turns pacing off.

## Two fixes to ADR-0082

- Choosing a creep in the wave tray while the wheel is open redraws the open wheel's hits.
- The *Last wave* card no longer stalls the first time a standing tower is pointed at. A round's review re-runs
  every match of the field — 190 to 370 ms for rounds two to five of a ten-strong field in a test build — so a
  `Run` now keeps each round's review once worked out, and the build phase asks for it as it opens; in a solo
  run the score sheet has already paid for it. The first point now takes 0.3 ms.

## Unattended, awaiting the owner

- The speeds 4×, 1× and 0.25×; the beats on the first leak and the last kill only; 1.5 s of slow motion; the
  interest weights; the easing rates; 10-tick windows.
- Holding a camera subject 4 s of play, moving only for a spot more than 3 hexes away, framing at 0.6 of the
  whole-board distance, the 1.5 per second glide, and going back to the whole board after 4 s with no target.
- Both toggles on by default; the camera's off lasting until pressed, the speed's lasting the wave.
- The shake: 1.2% of the camera's distance, fading over 12 ticks; the pulse: 15% larger, fading over 20 ticks.
- The health falling in equal steps per watched leak, even though the round's cost is the field's average, and
  shown at once at the wave's end when the watched match leaked nothing.
- The words *Auto speed*, *Auto camera*, *Speed follows the fight*, *Camera follows the fight*, *Your towers*,
  *Their towers*, *No towers* and *+N more*; the meter's place, eight rows and the gold kill glow.
