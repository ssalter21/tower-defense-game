# 0084 — The command stream carries merges, picks, orders and delays, and the stored round its picks and orders

**The aim is Sam's. Every detail below was picked unattended and awaits him.** On 18 December 2026 he said the
game *"feels shallow"*, approved three new mechanics — merging two towers, picking a modifier from an offer, and
timed orders with a release delay per wave slot — and said *"make assumptions for the rest and build. I will
adjust if needed later."*

Only the merge is played ([ADR-0085](0085-two-touching-towers-merge-for-a-capstone.md)). The pick, the order and
the delay are given their bytes now so that the command format, the stored round and the committed run move
once, and the two later mechanics are built on shapes that already read, write and round-trip.

## The command stream, format 5

The header, the ruleset hash, the ladder hash, the seed and the command count are as format 4
([ADR-0039](0039-the-command-stream-is-the-only-route-into-a-run.md)). Each build phase is:

```
u16 wave
u16 action_count
  per action: u8 kind, u16 type_id, i16 column, i16 row
              and, for kind 3 (merge) only: i16 other_column, i16 other_row
u16 slot_count
  per slot:   u16 type_id, u16 count, u32 delay_ticks
u16 pick_count
  per pick:   u16 modifier_id
u16 order_count
  per order:  u16 order_id, i16 column, i16 row, u32 tick
```

- **A merge** is action kind 3. The cell is the one the merged tower stands on, the other cell the one freed,
  the type id the result.
- **A slot's delay** holds its creeps back that many ticks from where the column would release them. An empty
  slot, `(0, 0)`, carries a delay of 0 and is refused with any other.
- **A pick** is a modifier id, counted from one. One build phase may pick more than one, never one twice. Which
  wave it was picked in is the build phase's own wave.
- **An order** is an order id counted from one, a cell, and a tick of that round's fight counted from zero.
  Orders are stored in the order their ticks come round; two on one tick keep the order they were given in.

Every version from 0 to 4 still reads ([ADR-0010](0010-format-versions-per-record-kind.md)), and
`content/golden/command-4.commands` is the frozen copy of `content/run.commands` at format 4, taken before
`tools/run-headless-match.ps1 -Regenerate` rewrote the committed run at format 5. Nothing a run produces
moved: the trace, the landmarks, the defense goldens and every number of `content/run-outcome.txt` are as they
were, and only its stamp line says format 5. **The simulation version stays at 16**, because a format-5 stream
with no merge, pick, order or delay resolves exactly as the same stream at format 4 did.

`content/run.commands` holds none of the new fields, so two frozen fixtures hold them instead:
`content/golden/command-5.commands`, a format-5 stream carrying a merge, two picks, two orders and a delayed
slot, and `content/golden/round-1.round`, a format-1 stored round carrying two picks and two orders. Each is read
back and compared with the values it was written from, so a change to the layout made to the writer and the
reader together still goes red. Neither is replayed: the picks and orders in them are refused when played.

## The stored round, format 1

A stored round at format 1 is format 0 ([ADR-0057](0057-a-stored-round-is-a-wall-and-a-wave-at-a-stage.md)) and
then:

```
u16 pick_count
  per pick:   u16 modifier_id, strictly ascending
u16 order_count
  per order:  u16 order_id, i16 column, i16 row, u32 tick
```

The picks are **the modifiers in force** for the run at that round, as a set, so they ascend — unlike a build
phase's picks, which are stored in the order they were made. The orders are
the ones given in that round. **A slot's delay is not stored again here:** the wave record inside a stored
round already carries a `u32` tick offset per order, which is where a slot's release lands once a delay is
applied, so a second copy would be free to disagree with the first. A stored round at format 0 reads with no
picks and no orders.

## What applies them

**Nothing yet, and that is said rather than skipped.** `BuildPhase.Resolve` refuses a phase that picks, gives
an order or holds a slot back, naming which and saying it is *not supported yet*. Because a stored stream is
checked through the same call before its first round is played, a stream carrying one is refused whole, and a
live round is refused before anything moves.

## Writing a record that was read

A record read at an older version writes back the bytes it was read from: the writer branches on the header's
version for the fields format 5 and format 1 added. Until now there was no layout change for that to matter
to, and the writer put the current body under whatever header it held.

## The script

`content/commands.txt` gains four rows, each under its wave's `build` row:

```
merge  wave  type-id  column  row  other-column  other-row
pick   wave  modifier-id
order  wave  order-id  column  row  tick
delay  wave  slot  ticks
```

`delay` names a slot of the build row by its position, counted from one; a slot the build row leaves empty
cannot be held back. `PlayedScript` prints the same rows, after the actions, in the order delay, pick, order.

## The surface

`BuildAction.Merge`, `ActionKind.Merge`, `WaveSlot.Of(type, count, delay)` and `WaveSlot.Delayed`,
`BuildPhase.Picking`, `BuildPhase.Ordering`, `BuildPhase.Picks` and `BuildPhase.Orders`, `TimedOrder`,
`RecordCommand.Picks` and `RecordCommand.Orders`, and `RoundRecord.Of(…, picks, orders)` with
`RoundRecord.Picks` and `RoundRecord.Orders`.
