# 0082 — The build phase shows what a choice did and what a choice is worth

**The aim is Sam's. Every detail below was picked unattended and awaits him.** On 18 December 2026 he said the
game *"feels shallow and amateurish"*, asked to *"focus in on the stats and supporting the interactivity of the
build phase"*, and said *"make assumptions for the rest and build. I will adjust if needed later."*

## What a player now sees

- **A solo round ends on the score sheet.** Watching a solo round, the header button says *Scores*; pressing it
  opens the same sheet a lobby round gets, with *Your towers* fed by the run's own field (the stored pool or the
  canned field, whichever the round drew), then *Next wave* goes on to the build. The solo end frame is unchanged
  and shows no sheet. [`RunLoop`](../../client/Assets/View/RunLoop.cs) builds the sheet for every run.
- **The sheet gains *Your wave*** under *Your towers*, drawn by
  [`WaveReviewSection`](../../client/Assets/View/WaveReviewSection.cs): one row per creep type in the wave, with
  how many bodies were sent, the furthest and the average share of the road they reached, how many got through and
  the health they cost the defenses, most costly first. It follows the *Earlier wave* and *Later wave* buttons.
- **Pointing at a standing tower while building** adds a *Last wave* card to the range
  [`RangeHover`](../../client/Assets/View/RangeHover.cs) draws: the damage, kills, gold spent and damage per gold
  that tower's placement scored in the round just played. A tower that has not played a round shows no card.
- **The tower card** gains *Damage per second* and *Per second per gold*; **the creep card** gains *Health per
  gold* and *Crosses the board*, in seconds on the board being built on. The helpers are
  [`BuildFigures`](../../client/Assets/View/BuildFigures.cs).
- **One hit against a chosen creep.** Pointing at a creep in the wave tray, or at a row of its change-creep list,
  chooses it. Every tower wedge the wheel opens after that carries *Hit* and the one-shot range against that
  creep, and the tower card a *Hit on* row naming it. It is one shot, never a round, as
  [the vision's section 9](../vision.md#9-the-planning-phase-is-the-game) requires.

## What the simulation answers

- **The damage expression is asked, not restated.** `DamageModel.OneShot(rules, shooter, target, roll)` is the
  one-shot answer against the target's authored armour, and `Match` now resolves every landing through the same
  internal `DamageModel.Shot`, so the client and the tick cannot disagree. The golden trace did not move.
- **An attack's period is `Rates.AttackPeriodTicks`**: windup, backswing, cooldown and the one tick on which an
  idle tower finds its target. A test fires a lone archer at the committed wave and finds its shortest gap between
  shots equal to it. **A crossing is `Rates.CrossingTicks`**: the route's length over one tick's step, rounded up,
  checked against a lone creep on an empty board.
- **A match counts how far each order's bodies got**, as it counts what each tower did
  ([ADR-0076](0076-a-rounds-towers-are-scored-after-the-fact.md)): `TravelledByOrder`, `FurthestByOrder` and
  `EndedByOrder`, each body counted once where it died or at the road's end where it leaked. They sit outside the
  state hash, the snapshot, the events, the record and the replay; nothing in the tick reads them.
- **`RoundReview` gains `Creeps`**, one `CreepTally` per creep type, summed over every defense the wave met that
  round by re-resolving the attacking matches. Its health cost is priced exactly as `Run` prices a leak, so the sum
  over the field divided by its size is the round's *leak cost dealt*, which a test checks.

## Unattended, awaiting the owner

- Every new player-facing word: *Scores* on the solo watch button, *Your wave*, *Defenses your wave faced*,
  *Health it cost them*, *Creep*, *Sent*, *Furthest*, *Average*, *Got through*, *Health cost*, *No creeps were
  sent this wave*, *Last wave*, *Damage per second*, *Per second per gold*, *Hit on*, *Hit*, *Health per gold*,
  *Crosses the board*.
- Damage per second is the mean roll times the target count over the period: it ignores armour, splash, the
  damage hex and every aura. Per gold divides it by the gold the tower would stand on, through every gold rung
  and not its capstone.
- Health per gold is the creep's health over its price, without its shield. A crossing assumes no slow and no
  change of row.
- A hit ignores the shield, the damage hex and any armour cut. Nothing is chosen until a creep is pointed at, and
  the choice lasts the build phase.
- Progress and leaks count the bodies the wave sent; a body something raised counts toward the health cost but
  not toward *Sent* or *Got through*. The wave section sums over the field rather than averaging it, as the tower
  section does.
- *Last wave* is matched by placement, so an upgraded tower shows what its placement did; a tower sold and
  replaced on the same hex shows nothing.
- The solo sheet is not shown at the end of a solo run, where the end frame stands.
