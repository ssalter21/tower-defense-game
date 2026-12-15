# 0078 — The client plays a generated board, and shows the ground, the bonus hexes, sight and selling

> **Amended 15 December 2026 by [ADR-0079](0079-every-run-draws-its-own-board.md).** A menu run now draws a
> fresh seed, a lobby shares one through its folder, a bonus ring stands clear of its slope and the wheel
> marks the road a hill hides; the seed, ring and sight-cut faults below are answered there.

**Taken on the owner's instruction, every choice below unattended and awaiting the owner.** On 15 December
2026 Sam chose the five depth rules [ADR-0077](0077-the-ground-decides-where-a-tower-stands-and-what-it-sees.md)
records, and the simulation has done them since. This is how the client shows and plays them. What a run is
played on, which models stand for the new ground, the colours of the bonus marks, every new word and where
the Sell choice sits were picked by an agent without him and are his to change.

## A run from the menu is played on the map its seed draws

- **The menu's solo and lobby runs only.** `MainMenu.StartRun` and `StartLobbyRun` ask
  [`MatchRoot`](../../client/Assets/View/MatchRoot.cs) for a generated map; the board is rebuilt from
  `StreamingContent.GeneratedMap(seed)`, which hands `content/terrain.txt` and the ruleset to
  `MapGenerator.ForRun`. Every player of a lobby has the same seed and so the same board.
- **The seed is the one the menu already had.** It comes from `match.replay`, so every solo run is played on
  the same generated board until the seed policy changes. That policy is Sam's and is not touched here.
- **Nothing stands at the start**, and the canned field stands behind no wall, as `simcli --generated-map`
  does, because `defense.txt` is drawn on `content/map.txt`.
- **`content/map.txt` stays for everything else**: the tests, the captures and the recorded match.
- **The rebuild keeps the scene's tiles, scenery and dressing weight but none of `dressing.txt`'s hand-placed
  pieces**, which are pinned to the committed map's cells. The camera, horizon and island edge are framed on
  the new floor because the board is built at runtime.
- A session script written from a generated run names no map, which ADR-0077 already leaves open; replaying
  one in `simcli` needs `--generated-map`.

## How the new ground is drawn

Only models already imported and already dressing the match scene; nothing was imported.

| Ground | Drawn as |
|---|---|
| Water `~` | the pack's water tile, `Assets/Art/Tiles/hex_water.fbx`, the piece the board already used below the water line |
| Forest `T` | one stand of trees on the grass skin: `trees_A_medium`, `trees_A_large`, `trees_B_medium` or `trees_B_large` from the grove list |
| Rock `^` | one bare mountain on the grass skin, at 0.8 scale: `mountain_A`, `mountain_B` or `mountain_C` from the peak list |
| Range `R`, damage `D` | the grass skin and a flat hex ring, `ChromeTheme.Palette.Mine` for range and `ChromeTheme.Palette.Danger` for damage |

- **A board with any water, forest or rock scatters no groves or peaks on buildable grass**, so a stand of
  trees means ground no tower stands on. Rim props, camps and mounds still dress it. The committed map has
  none of the three, so its dressing is unchanged.
- **Only corridor cells are road.** `RoadTiling` asks the simulation's `MapCells.IsCorridor`.

## The wheel

- **Unbuildable ground opens no wheel**, exactly as a road hex does: `Footing.Of` refuses it.
- **A bonus hex says what it gives** on the readout, above the tower's own lines: *Range hex: a tower here
  shoots 1 hex further.* and *Damage hex: a tower here deals 25% more damage.*
- **A standing tower's wheel always opens, and offers Sell last**, priced *+N gold* with everything the tower
  cost, and the readout says *Selling gives back everything this tower cost: N gold.* A tower at the top of its
  line used to open nothing; it now opens on Sell alone.
- **The range preview asks the simulation's sight rule.** The wheel and the board editor call `Sight.Clear`
  beside `Reach.Shoots` and add the range bonus, so a road hex behind a hill is not drawn as covered.

## Unattended, awaiting the owner

- Generating the board for menu runs only, from the existing seed; the empty start; dropping hand-placed
  dressing on a generated board.
- Every model above, the 0.8 rock scale, and suppressing groves and peaks on buildable grass.
- The two ring colours, sizes and height, and the words *Sell*, *+N gold*, *Range hex*, *Damage hex* and both
  readout lines.
- The Sell wedge's place, last on the wheel, and its sound, which reuses the upgrade sound.

## What the pictures show

`docs/chrome/playtest/board-seed-1-*`, `board-seed-2-*` and `board-seed-3-*` are three generated boards;
`sell-choice`, `bonus-range`, `bonus-damage` and `sight-cut` are the wheel on seed 1. Two faults are visible
and left for Sam:

- **A ring on a slope sinks.** The skin blends between levels, and a flat ring at the cell's own height is
  half buried where the hex sits on a hillside (seed 2).
- **The single trees among the rim props still stand on buildable grass**, and a big one reads like forest.
- `sight-cut.png` is honest but weak: the wheel covers most of the preview, and the cut shows only as a thin
  band of outline.
