# 0087 — A run picks modifiers from a public offer of three, and each side of a match is read under its own picks

**The aim is Sam's. Every name, number and rule below was picked unattended and awaits him.** On 18 December
2026 he said the game *"feels shallow"*, approved picking one of three run-long rule changes at set rounds (as
Slay the Spire's relics or Mechabellum's round cards), said *"make assumptions for the rest and build. I will
adjust if needed later"*, and *"giving the player a one time forecast is fine as one of the upgrades"*.

This is the simulation, the records, the content and `simcli`. The offer screen and what a forecast shows are
the client's, built on what is exposed here.

## The table

`content/modifiers.txt` is read by `ModifierTable.Parse` through `DataText`, like every other content file. A
`layout 1` row comes first; then one row per modifier, ids ascending strictly from one:

```
towers    id  label  set  stat  percent     set: pierce | impact | magic | all;   stat: damage | cooldown | range
creeps    id  label  set  stat  percent     set: swift | armoured | arcane | all; stat: health | speed | armour
purse     id  label  number  percent        number: interest | income | bonus
forecast  id  label
```

A row changes only numbers that already exist, by a percentage from −50 to 100 and never 0, rounded down and
never below 1 where it was above 0, so a cut is never smaller than its percentage and a gain never larger. Labels are lowercase. A `towers` row changes the placed rows of that attack
type, a `creeps` row the moving rows of that armour type, a `purse` row one number of the ruleset, and a
`forecast` row no number at all.

## The seven rows

| Id | Label | Change | Favours |
|---|---|---|---|
| 1 | `pierce-damage` | +20% damage on pierce towers | defending |
| 2 | `magic-range` | +20% range on magic towers | defending |
| 3 | `impact-speed` | −15% cooldown on impact towers | defending |
| 4 | `armoured-health` | +20% health on armoured creeps | sending |
| 5 | `swift-speed` | +15% speed on swift creeps | sending |
| 6 | `leak-bonus` | +40% on the bonus share of leak cost (25% becomes 35%) | sending |
| 7 | `forecast` | one forecast for the run | neither |

Each is sized as a lean rather than a win: a fifth more of one stat on one third of the roster, so it pulls a
run towards one line without making the other two wrong. The reasoning per row is in the
[decision log](../decision-log/2026-12.md#18-december-2026-after-the-fusions--a-run-picks-one-of-three-modifiers-at-rounds-2-5-and-8).

## When, and what is offered

**Rounds 2, 5 and 8**, one round before each capstone grant at 3, 6 and 9. The offer is three rows, drawn by
`ModifierTable.OfferAt(seed, round)` from the run's seed and the round alone, so **every player of a lobby —
who share the lobby's seed — is offered the same three**, which is the vision's public offering. An offer does
not show a row an earlier offer in the run showed while unshown rows remain: with seven rows, round 5 shows three
round 2 did not, and round 8 shows the last unshown row and two drawn from the rest. The three are listed in
ascending id.

## Picking

At most one pick per offer, as `BuildPhase.Picking(id)` in that round's build phase, written `pick wave id` in a
script and carried by command format 5 as [ADR-0084](0084-the-command-stream-carries-merges-picks-orders-and-delays.md)
gave it bytes. Picking nothing forfeits the offer. A pick lasts from its own build phase to the end of the run,
so it governs that round's match and that round's purse. Refused, before anything moves and before a stored
stream's first round is played: a pick in a round with no offer, a pick of a row the offer does not hold, two
picks in one build phase, and a row the run already holds (round 8 can show one again).
Because seven rows fill three offers of three only by repeating, round 8 always shows two rows an earlier offer
showed; a row its holder already took cannot be taken again, so for that player the offer is fewer than three.

## How a pick applies

**Tower rows are read under the defender's picks and creep rows under the sender's.** `RoundOrders` carries
the picks in force for its owner and, beside the defense and wave as composed, a `FieldedDefense` and a
`FieldedWave`: the same halves with each row replaced by its row in `UnitTypeTable.Under(picks)`, an effective
table whose rows are copies with the changed numbers and whose successor and raise links point inside itself.
Every match is built from the standing side's `FieldedDefense` and the sending side's `FieldedWave`, so `Match`
does not learn what a pick is. A side with no picks, or with picks that touch no row, fields the very objects
it composed, so **every match with no picks is the match it was**.

**A purse pick changes its holder's purse arithmetic only**: the wave closes under
`ModifierTable.Under(rules, picks)`, and the ruleset the run is stamped with does not move.

**Prices do not move.** The cost table is priced from the base rows; the pick is the benefit, and a pick that
also made its rows dearer would take back what it gave.

## Records

**The modifier table folds into the unit table's content hash** through `UnitTypeTable.WithModifiers`, which
also carries the table so a run can find it. It is folded only where a run is built — `simcli`'s run content,
the client's `StreamingContent.ReadRunTypes` — because only the records a run writes can carry a pick: the
command stream and the stored round. A defense bundle carries no pick, so its content stays the roster and the
ladder, and `content/match.replay`, the trace, the landmarks and every defense golden keep their bytes. An empty
table folds nothing.

**A stored round (format 1) carries the picks in force for its owner**, so a stored opponent replays exactly,
in the pool, the canned field and the lobby folder; `RoundRecord.ToOrders` reads them back into `RoundOrders`
and refuses, as a record, a pick the content does not have. A format-0 round has none. The ghost pool still
draws on `(map, stage)` alone.

## The forecast

A forecast pick changes no number; `Run.ForecastsHeld` counts the ones held. **Spending one is not recorded**:
it changes no outcome, so the run does not track it, and which forecast was looked at, and when, is the
client's.

## The surface

`ModifierTable` (`Rows`, `ById`, `OfferAt`, `OfferRounds`, `IsOfferRound`, `Under(rules, picks)`,
`ForecastsIn`), `Modifier`; `UnitTypeTable.Modifiers`, `WithModifiers` and `Under(picks)`; on `Run`:
`Modifiers`, `Offer` (this build phase's), `OfferAt(round)`, `Picks`, `TypesInForce`, `RulesInForce` and
`ForecastsHeld`; `RoundOrders.Picks`, `FieldedDefense`, `FieldedWave` and `RoundOrders.Of(defense, wave, picks,
types)`. A watched match holds fielded rows and a review tallies its towers and creeps by them, so `RoundReview`,
`RunReview`, the sender counters and `DamageModel.OneShot` read true numbers when handed those rows; for a row outside a match,
`run.Types.Under(orders.Picks).ById(id)` is that player's row. `simcli modifiers --modifiers <file> [--seed n]`
prints the table and a seed's three offers. The bot does not pick.
