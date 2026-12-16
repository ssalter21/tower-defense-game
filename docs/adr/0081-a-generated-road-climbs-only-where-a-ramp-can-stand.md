# 0081 — A generated road climbs only where a ramp can stand, and the ground beside it lies level

**The aim is Sam's. The rules are unattended and await him.** On 16 December 2026 he played the build and said:
*"There is still some jank in the terrain where there is jumps in elevation not smoothed by a ramp. this is more
important in the creep track. Prioritise creating rules in the map generation that stops that happening."*

## Why it happened

The tile pack has a ramp for a straight road hex and for nothing else, and one hex holds one ramp. The generator
[ADR-0077](0077-the-ground-decides-where-a-tower-stands-and-what-it-sees.md) added laid its hills without looking
at the road, so the road climbed on bends and was drawn as a bare step there. Over seeds 0 to 99 that was 1409
bare steps, with some on every board.

## What was decided

[`MapGenerator`](../../sim/MapGenerator.cs) holds every board to three more rules, and a board that breaks one is
thrown away like any other:

- **`RoadRamp`.** Where two road hexes differ in height, the lower is a straight hex, and it climbs one way only.
- **`RoadVerge`.** Every hex beside the road is level with a road hex it touches.
- **`WaterBank`.** A body of water is flat, and lies level with every road hex it touches. The water margin in
  [`content/terrain.txt`](../../content/terrain.txt) goes from 1 to 0, so water is only ever the lowest ground.

The generator builds to them rather than waiting for luck. After the hills are raised it picks the road heights
closest to them that the ramps allow, then moves the rest of the land the least that fits around that road.

A creep's path now passes through the middle of a ramp at the ramp's height, where it used to run a quarter of a
block under it.

## What it costs

| Over seeds 0 to 99 | Before | After |
|---|---|---|
| Bare road steps | 1409 | 0 |
| Climbs along a road, middle board | about 18 | about 6 |
| Boards whose road spans 3 levels or more | 98 | 49 |
| Candidates drawn for a board, middle and most | 1 and 7 | 11 and 77 of 400 |

- **Roads are flatter.** Hills still reach at least 4 levels, but more of the height is away from the road.
- **Every seed draws a different board than it did.** The simulation version does not move: the committed map and
  every golden record are untouched, and a command stream still does not stamp its map, which ADR-0077 left open.
  A generated run recorded before this does not replay on its own board.
- **Ground to ground is unchanged.** Two grass hexes one level apart are still joined by a slope in the skin.

## A tower's range on hover

In the same sitting Sam said: *"I want to see the tower range on hover."* Pointing at a standing tower, while
building or while watching a wave, now draws the marks the wheel already drew: the hexes it covers, the road it
covers and the road a hill hides. Pointing anywhere on the tower's body counts, and a click there opens that
tower's wheel. The marks are [`ReachMarks`](../../client/Assets/View/ReachMarks.cs), shared by the wheel and
[`RangeHover`](../../client/Assets/View/RangeHover.cs). Reusing that look was an unattended pick.
