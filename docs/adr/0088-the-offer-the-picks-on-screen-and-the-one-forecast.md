# 0088 — The offer is three cards beside the board, every figure is read under the player's picks, and the forecast plays the coming round once

**The aim is Sam's. Every word, layout and look below was picked unattended and awaits him.** On 18 December
2026 he approved picking one of three run-long rule changes, said *"make assumptions for the rest and build. I will
adjust if needed later"*, and *"giving the player a one time forecast is fine as one of the upgrades"*.

This is the client half of [ADR-0087](0087-a-run-picks-modifiers-from-a-public-offer.md).

## The offer

On waves 2, 5 and 8 the build phase opens with a panel down the left edge, under the wave chip, outlined in a new
green (`ChromeTheme.Palette.Pick`): *Choose one for the rest of the run*, then one card per offered row — its name,
one line saying what it changes with the number, and a badge saying who it helps (*Your towers*, *Your wave*,
*Your gold*, *Your choices*). A row the player already holds is not offered, so round 8 can show fewer than three.

- **One click picks; another click changes the pick.** The chosen card turns green and its badge reads *Chosen*.
  `ComposedRound.Pick(id)` holds the pick beside the phase and `ComposedRound.Phase` adds it with
  `BuildPhase.Picking` only when asked, so a change of mind never reaches the phase as two picks.
- **Taking none is a small *Take none* button under the cards**, which collapses the panel and titles it
  *Taking none this round*. Pressing *Done* without choosing also takes none; *Done* is not blocked, because a
  modal choice would stop a player looking at the board first, and because every existing test and capture plays
  through wave 2 by pressing *Done*.
- **The board stays in view.** The panel is not modal, is 300 wide at the 1080-high reference, and has a *Hide*
  button that folds it to its title. A pick made in the build phase applies to that wave's match, as ADR-0087
  says, so the cards are live until *Done*.
- **Upcoming offers are hinted** on the picks strip — *Next choice: wave 5* — because nothing else on screen lists
  the run's rounds; the capstone count says only how many are to come.

## The names and lines

Names follow unit display names: the row's label through `RosterNames.Of`, so `pierce-damage` is *Pierce Damage*.
Lines are composed by `ModifierWords.Line` from the row's kind, set, stat and percentage, and a purse row's from
the ruleset under the pick, so no number is typed twice:

| Row | Name | Line | Helps |
|---|---|---|---|
| `pierce-damage` | Pierce Damage | Your pierce towers hit 20% harder | Your towers |
| `magic-range` | Magic Range | Your magic towers reach 20% further | Your towers |
| `impact-speed` | Impact Speed | Your impact towers wait 15% less between shots | Your towers |
| `armoured-health` | Armoured Health | Your armoured creeps have 20% more health | Your wave |
| `swift-speed` | Swift Speed | Your swift creeps move 15% faster | Your wave |
| `leak-bonus` | Leak Bonus | Creeps of yours that get through pay you 35% of their cost, not 25% | Your gold |
| `forecast` | Forecast | Once in the run, see how this round would go before you press Done | Your choices |

## Picks held

A strip above the offer, on screen through every build phase, reads *Your picks* (or *No picks yet*) over one
badge per pick; pointing at a badge shows its line under the strip. The pick being made this wave is the bright
badge. The score sheet carries *Your picks: …* under its title.

## True numbers

**`ComposedRound` reads every row it hands out under the picks in force** — the run's and this wave's — through
`PickedRows.Under`, which calls `UnitTypeTable.Under` and remembers each effective row's base row in a weak table.
`Palette`, `Roster`, `CreepIn`, `TypeOf`, `StandingOn`, `UpgradesOn` and `Against` all return effective rows, so
the tower card, damage per second and per gold, *Hit on*, the creep card, health per gold, seconds to cross,
`RangeHover` and `ReachMarks` read them with no change of their own. Building is still resolved against the base
table, as `Run.Advance` resolves it, and prices do not move.

**A changed figure is green with *was N before your pick* under it**, from `PickedRows.Was`, which compares the
figure as printed on the effective and the base row. A hover line inside a hover card cannot be pointed at, so the
base value is written rather than hovered.

**While watching**, tower rows come from the match's layout and creep rows from the match's wave, which
ADR-0087 already fields under each side's picks, so the opponent's units are read under the opponent's picks. The
creep health bar now reads its creep's row from the watched wave rather than the base table.

## The forecast

A holder sees a *Forecast* button on the picks strip. Pressing it asks *Use your forecast?* — *It can be used once
in the run. It plays this wave for your towers and your wave as they are now.* — and *Use it now* plays it.

**What is played:** `Run.Forecast(phase)` composes the phase as `Advance` would and plays every pairing of the
coming round without committing anything.

- **Solo:** against the very field the round will be played against, with the same match seeds, so with nothing
  changed afterwards the forecast *is* the round (a sim test and a PlayMode test hold it to that).
- **Lobby:** `Run.Forecast(phase, others)` against the other seats' rounds **as stored for the previous wave**
  (`Lobby.FieldAt(Run.Round)`), through `Lobby.Forecast`, on the lobby's own pairing seeds: the stage being built
  and this round's record id, as the real round will use, with each other seat's id from last wave because this
  wave's is not written yet. A round that cannot be stored, which the real lobby round refuses anyway, is
  forecast on the run's own seeds instead. The panel says *Played against
  the other players' towers and waves from last wave. This wave's are not in yet, so the real result may differ.*

**What is shown,** on a panel down the right edge under *Done*: per opponent, how many of their creeps get
through and the health they cost, and how many of yours get through and the health it costs them; then *You
would lose N health* and *Your wave would cost them N health*, each *(the average of the K)* because a round
scores the average of its pairings. Changing the board or wave afterwards does not redo it: the panel adds *Your
towers or wave have changed since this forecast*. *Close* hides the panel and the spent button becomes *Show forecast* for
the rest of that build phase, so closing it does not lose what was bought.

**Spent state lives on `RunLoop`, in memory.** A run does not survive quitting and is never resumed
(`MatchRoot.BeginRun` says so), so the run's own lifetime is the forecast's. It does not enter the command stream:
a forecast changes no outcome, the stream records only what does, and ADR-0087 already left it to the client.
A forecast bought with this wave's pick fixes that pick (`ComposedRound.LockPick`), or changing it would buy a
second forecast.

**`Run.Forecast` is a second route into a run, admitted deliberately.** `CommandStreamTests` lists every public
member of `Run` and refuses non-primitive parameters outside `Advance`; `Forecast` is added to the list and
excepted beside `Advance`, because it takes the same decision `Advance` takes and moves nothing — the run's round,
purse, health and picks are asserted unchanged. Its field parameter is an array, not an interface, so the
delegate-and-interface guard still holds.

## The fusion partner

Hovering a fusion wedge now draws the partner hex thicker, a violet link from the chosen hex to it, and a leader
from the partner out past the wheel's rim to a tag, *Joins with Bishop*, so the partner is named outside the
wheel's footprint where the tower itself is hidden. It is screen-space chrome over the wheel; nothing is drawn in
the world.
