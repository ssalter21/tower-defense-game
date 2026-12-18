# 0092 — A puzzle is played as a run of one round, with a result panel

**The aim is Sam's. Every word, layout and look below was picked unattended and awaits him.** On 18 December 2026
he approved puzzle boards and said *"make assumptions for the rest and build. I will adjust if needed later."*
[ADR-0091](0091-a-puzzle-is-one-round-with-everything-fixed-but-the-answer.md) is the simulation half; this is
the client's.

## The menu and the list

The main menu gains **Puzzles** between *Play in a lobby* and *Settings*. It opens a list: *Today's puzzle* first,
then the twelve committed puzzles in order, each a row with its number, its kind (*Hold* or *Break*), its label, a
one-line goal and the player's best (*Not tried*, or *Your best par, 359 gold spent*). Every row is open: the vision
forbids unlocks. The list reads the puzzle files, opens each and replays the player's own saved answer **off the
main thread**, saying *Reading the puzzles…* until it returns.

**Content that moved is skipped and says so.** A puzzle whose content stamp no longer matches (`Puzzle.Open` throws
`PuzzleContentMovedException`) is a greyed row reading *Made under different content, so it is skipped. Make it
again to play it.* A saved answer that no longer replays (another puzzle's identity, or refused) reads *Your saved
answer no longer plays under this content, so it is skipped.* Nothing throws past the list.

## Playing one is a `RunLoop` of one round

`MatchRoot.BeginPuzzle(entry, art)` builds the puzzle's generated map and a `RunLoop` whose run comes from
`PuzzleRound.Fresh`, so the header, the build board, the wheel, the stats and *Hit on* figures, arrival times,
merges, the watch and the score sheet are the run's own. What a puzzle changes is narrow:

- **No picks strip and no forecast.** `PicksChrome` is not built; `ComposedRound.HoldAgainst`/`BreakAgainst` empty
  the offer. Retrying is the forecast here.
- **A hold** composes no wave: `SendsNothing` empties every box's list. The wave tray shows the **incoming wave**
  instead, read-only: a second `ComposedRound.Showing(run, setup)` with `IsFixed`, drawn by the same `WaveBar` with
  no empty box, no drag, no list and its steppers hidden, so every slot, count, hold, release badge and creep card
  reads as in a run. The roster is narrowed to the incoming kinds, so an order's default time and the arrival table
  are the incoming creeps', and the road hover reads *Incoming wave here:*.
- **A break** builds nothing: `BuildsNothing` refuses every build action and order and empties the palette. The
  composed round's `Board` is the puzzle's defense, so its towers stand on the board and the wheel inspects them;
  `PinnedOrders` is the defense's orders, so their pins and areas are drawn. The orders band is not built. The wave
  tray offers only `sends`.
- **The goal banner** sits under the header, centred, at most 1000 wide, in the build phase only, where the picks
  and forecast columns are not built: *Hold: Let nothing through, spending as little gold as you can. Score: gold
  spent, lower is better. Par 359, bronze 449.* The header's wave chip names the puzzle.

## Try, watch, retry

*Try it* is the commit: `PuzzleRound.Judge(phase)` resolves it, the loop takes the verdict's run, and the watch
opens on the side that matters (the defense for a hold, the attack for a break) with the results switch hidden.
*See the result* skips at once to the panel. The panel is the score sheet with a puzzle section on top:

- **The heading**: *Solved: par* (or *bronze*, *solved*, *beyond par*), or *Not solved* in red.
- **The score**: *696 gold spent* or *130 health taken*; unsolved, *120 health got through* or *Nothing got through*.
  The second figures under it.
- **A marked bar**, worse on the left and better on the right for both kinds, with *Bronze* and *Par* marked above
  and *You* below, filled to the player's score.
- **A failed hold lists what got through**, by creep: *12 × Minion, 120 health*, read from the defense match's
  leaked bodies priced as the review prices them.
- **The histogram**: `PuzzleScores` over the folder, each answer judged once and remembered by its path, write
  time, length and puzzle, so reopening a result judges only what changed; up to twelve bins, the player's bin lit in the own-side
  colour, with par and bronze marked and *4 answers in the folder. Nobody in the folder beats it.* With one solved
  answer it shows no chart and says *Only your answer so far*.
- **Buttons**: *Retry* (also the header's action) reopens the build phase on a fresh run with the tried phase
  adopted, so the board is the one just tried and the *Hit on* figures are that attempt's; *Reset* reopens it
  empty; *Show par answer*, offered only once the player's best is bronze or better, reopens it with the committed
  par answer; *Back to list* reloads the scene and opens the list.
- Then the stage 1 sections: *Your towers*, *Your wave*, *Your orders*.

Retry is a fresh `Run` and a new `ComposedRound`; no match is replayed to get there.

## Where answers and the daily live

**Answers** go in `puzzles/` inside the lobby folder (Settings' folder, or the player's data folder when none is
set), beside `pool/`: a friend group that shares one folder shares one histogram, exactly as a lobby does. A solved
try that beats the player's saved best is written as `PuzzleSolution.FileNameOf(id, player)`, the player being the
lobby identity, or with no name set an install name `player-` and eight hex digits made once and kept in the
settings file, so friends sharing a folder unnamed do not overwrite one another; `FileNameOf` spells any name the
lobby's way, so a name a file cannot hold is never one; the daily's are `daily-yyyy-mm-dd-<player>.solution.txt`, because the
daily's id is always 99.

**The daily** is made with `PuzzleMaker.Daily` on a worker thread while the list says *Making today's puzzle…*, and
cached as `puzzles/daily/daily-yyyy-mm-dd.txt` with its `.par.txt`, so a hold's fifteen seconds are paid once per
folder. Each file is written beside itself and then moved into place, so two clients making the same day at once
cannot leave half a file. A cached daily that no longer opens is made again. A failed hold's leaks are priced as
the run prices them, by the health each body kept.

*Show par answer* opens once the player's saved best or any try this session reaches bronze, so a folder that
cannot be written does not hide it. A folder or answer that cannot be read says so on the list rather than
throwing.

## Not done

The daily's date is the machine's local date. No puzzle is edited in the client. The list does not show the
histogram. Nothing here is checked on a built player.
