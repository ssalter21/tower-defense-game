# Landscape prototypes

Six landscapes were drawn over one road, each a reading of one reference frame from
[the KayKit board](../../research/what-makes-the-board-read-flat.md), plus the committed board as a control.
**`rolling-country` was chosen and adopted, and the other four have been deleted** — boards, frames and
presets. What is left is the control and the preset the board came from. Regenerate with
`tools/capture-prototypes.ps1` (editor closed — it is batchmode).

**Every board is the same corridor.** `content/map.txt`'s 51 cells, unmoved, cell for cell. What differs is
the height map under them, the atlas they wear and how heavily they are dressed. The boards themselves are in
[`../boards/`](../boards/) and are parsed by `HexMap.ParseUtf8` like any other map, corridor assertion
included — which is what proves each one really is the committed route.

**The two frames left are now the same landscape**, because the board was adopted: the control draws
`content/map.txt` and `rolling-country` draws the file it was copied from. They differ only in the sun the
preset carries. The control is the one that cannot go stale, and the pair is kept only until somebody wants
the folder smaller still.

| Preset | Reference | The idea |
|---|---|---|
| `as-it-ships` | none — the control | **The adopted board.** `content/map.txt` is rolling-country now, so this frame and the one below it are the same landscape under the shipped atlas and the shipped dressing. |
| `rolling-country` | *The best landscape render in the collection* | **Chosen and adopted into `content/map.txt`.** Gentle relief and heavy wood — the interest is what stands on the ground, not the ground. Nothing steps a whole block. |

- `presets.txt` — the numbers behind each frame, and a relief census counted off the map it was drawn from.
- `board-<preset>-high.png` — the shipped camera framing.
- `board-<preset>-low.png` and `-raking.png` — **judge the terrain here.** A cliff face is close to invisible
  from the shipped pitch, which is exactly why the shipped pitch is not where the board was found to be flat.

## The second pass on `rolling-country`

`rolling-country` was picked, and then two things were wrong with it.

**Twenty-nine of its steps were a whole block.** A level is half a block and the pack cuts a ramp for a
half step, but the height field was quantised without anything stopping two touching cells landing two
levels apart — and a two-level face has no ramp and no slope, so it drew as a sawn edge. A slope limiter
now walks the grid until no two touching cells differ by more than one level, holding the road's own
staircase fixed while it does. It moved 44 of the board's 247 cells and cost 7 of its 275 falls. The relief
is the same `a` to `e` it always was and **no step on the board is a whole block any more** — the census in
`presets.txt` reads `0 of a block or more`, against the control's `121`.

**And the board was floating in a void.** The camera cleared to a flat dark colour, so every frame was a slab
of hexes hanging in nothing with a hard silhouette all the way round. There is now a horizon: a procedural
sky, water standing a little under the board's rim, and linear haze joining the two. The board is an island:
its rim falls as a banded earth cliff into the water, an underwater shelf around it shows as a turquoise halo,
and foam draws where the water meets the bank. It is `client/Assets/View/Horizon.cs` and
`client/Assets/Art/Environment/Water.shader`; the water's numbers are in `WaterLook`, the haze's in
`SceneFraming`, and why the water may move at all is [ADR-0069](../../adr/0069-ambient-scenery-runs-on-the-frame-clock-and-a-capture-pins-it.md).

**The plain was planted, and the planting was rejected.** A treeline four to seventeen metres off the rim
and a range of hills behind it were built, tuned over a dozen renders and then taken out again on sight: with
the pack's models scattered on open ground the board stopped reading as a diorama and started reading as a
cluttered tabletop. A handful of islets stand far out in the water instead, few enough to read as a coast. What the attempt was worth is
the finding below, which was found while chasing it and applies to the bare plain just as much.

**The white band along the horizon was not fog.** It looked exactly like haze piling up at the far clip, and
two rounds of moving the fog did nothing to it — which is what said it was something else. Sampling a column
of pixels showed the ground at 255 where the fog colour would have been 222: brighter than the thing it was
supposedly fading into, which no amount of fog can do. It was the specular term. Both lit shaders default to
half smoothness, which on a hex tile is a sheen nobody notices and on a plane two hundred metres across is a
blown highlight all along the grazing edge. `ViewMaterials.Matte` is the fix. Before it landed the horizon
was a white line and anything standing near it looked like it was floating, because the ground underneath was
brighter than the sky.

**The sky is not visible from the shipped camera, and that is geometry rather than a fault.** The horizon of
a flat plain sits at eye level; the shipped camera is pitched 35 degrees down through a 20-degree half lens,
so it looks between 15 and 55 degrees below horizontal and the horizon is above the top of the frame at any
radius. Shrinking the plain was tried and does nothing. What is behind the board at the shipped pitch is
land, which is what looking down at a landscape looks like — the sky arrives when the camera comes down, and
the low and raking frames are where to see it.

## What was learned drawing these

**The shipped atlas is the wrong one.** `hexagons_medieval.png` maps the grass tiles to an olive-yellow that
reads as scorched at board scale; `hexagons_medieval_Summer.png` is the same geometry against the same UVs
with an actual green in that swatch. Five presets name an atlas and only the control wears the shipped one, so
the difference is visible in one glance across the contact sheet. This is a one-line change to
`Materials/Tiles.mat` and is the largest single improvement here.

**`hex_grass_bottom` is not the cliff piece, despite the name.** A drop deeper than the metre of earth a tile
carries needs a column stacked under it, and that piece is mapped to the grass swatch on every side — a stack
of them draws a column of lawn under the ridge. `hex_grass` has the metre of earth and its green cap is buried
inside the tile above it, so it is the piece, and the pack's own bottom tile is not imported.

**A pillar is not a hill.** A single hex standing two levels clear of everything touching it reads as rubble,
and it is also the shape that stops a slope tile fitting — a slope needs a low side and a high side facing
each other, and a pillar has six low sides. Four of the six boards run a pass that files those off. The two
that do not are the two whose whole point is a hard edge.

The presets live in `client/Assets/View/SceneryPresets.cs` and exist to be compared and then mostly deleted.
**`rolling-country` was chosen and adopted**: its level block is `content/map.txt`, its chances are
`client/Assets/Settings/BoardDressing.asset`, and its atlas is the one `Materials/Tiles.mat` wears. The other
five are still here to be compared against and can go whenever somebody wants the folder smaller.
