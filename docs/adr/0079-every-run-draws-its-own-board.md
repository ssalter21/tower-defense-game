# 0079 — Every run from the menu draws its own board, a bonus ring stands clear of its slope, and the wheel marks the road a hill hides

**Taken on the owner's instruction, every choice below unattended and awaiting the owner.** Sam asked for much
more varied maps per game. [ADR-0078](0078-the-client-plays-a-generated-board.md) played every menu run on the
seed in `match.replay`, so every game had the same board, and it left two faults in its pictures: a bonus ring
sinking into a hillside and a sight preview the wheel hid. This is how all three were answered. Every way of
answering them was picked by an agent without him and is his to change.

## A run from the menu draws a fresh seed

- **Solo.** `MatchRoot.Start` opens the menu on `RunSeeds.Fresh`, and `MainMenu.StartRun` draws one seed when
  the run starts: four bytes from the operating system's random number generator, never zero, so a board can
  be named with ten digits at most. Nothing about the player or the machine goes into it.
- **A lobby shares one seed through its folder.** `MainMenu.StartLobbyRun` asks
  [`LobbyDirectory.Seed`](../../client/Assets/View/LobbyDirectory.cs): the first seat to start writes a fresh
  seed to `lobby.seed` in the lobby folder, by the same write-then-move the rounds use, and every later seat
  reads it, so every player of a lobby plays one board. A folder that cannot be written opens no lobby run.
- **The seed is kept where the run's record keeps it.** A finished solo run now writes `run.commands`, the
  command stream, beside `commands.txt`; the stream is stamped with the run's seed, and that seed draws the
  board again (`WrittenRun.Record`). The per-wave tower review re-runs rounds on the run's own board, so it
  needed no change. Stored rounds carry the map hash, so a pool round from another board is refused as before.
- **The pause menu names the board**, in small text under its buttons: *Board 1234567890*.
- **Everything that must stay fixed stays fixed.** Tests, captures and the committed replay call `OpenMenu` or
  `BeginRun` with a seed of their own.

## A bonus ring stands clear of its slope

The ring is drawn in eight steps a side. Each step stands just above the highest point of the skin under it
and under its two neighbours, and never below the hex's own level, so on a hex beside a hill the ring climbs
with the ground and on a hex above a slope it stays level with the hex. The ring's width is level, so no part
of it lies along a slope at a grazing angle.

## The wheel marks the road it covers and the road a hill hides

While a tower is hovered on the wheel, each road hex it would cover gets a teal pip
(`ChromeTheme.Palette.Mine`) and each road hex in its range that a hill hides is darkened and gets a dark pip
with a red ring and a slash (`ChromeTheme.Palette.Danger`). The pips are drawn over the wheel's wedges and under
its words, so the road under the wheel can be read while it is open. Nothing else on the wheel moved.

## Unattended, awaiting the owner

- A fresh seed for every menu run and one per lobby folder; four random bytes; `lobby.seed`; writing
  `run.commands` beside the script.
- The word *Board* and where it sits.
- The ring's eight steps a side and its lift of 0.05.
- The pips, their colours and size, and darkening the hidden road.

## What the pictures show

`docs/chrome/playtest/board-seed-1-*`, `board-seed-2-*` and `board-seed-3-*` are recaptured: every ring is a
whole outline, including the two on seed 2's hillsides. `sight-cut` is now seed 10, opened where a hill hides the
most road from a tower the first round can afford (a mage at column 8, row 4, with 14 road hexes hidden and 11
seen): the hidden road west of the wheel is dark and struck through and the covered road east of it is teal.
`sell-choice`, `bonus-range` and `bonus-damage` are recaptured with the new rings and pips.

- **A lobby folder keeps its seed until somebody deletes `lobby.seed`.** A new lobby in a folder whose rounds
  were cleared but whose seed was not plays the last lobby's board.
- **A solo run's pool is now almost always the canned field.** Stored rounds are refused on any other board,
  and with a fresh board every run no stored round matches.
