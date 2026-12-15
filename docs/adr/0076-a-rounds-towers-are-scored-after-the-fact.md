# 0076 — A round's towers are scored after the fact, and the score sheet can look back a wave at a time

**Taken on the owner's instruction, every choice below unattended and awaiting the owner.** On 15 December
2026 Sam asked for "the scoring to be per round for review. The idea is the player can adapt to their tower
performance round to round." The ask is his; what is counted, how it is summed, where it sits and every word
on it were picked by an agent without him and are his to change.

## What the simulation counts

A [`Match`](../../sim/Match.cs) credits each standing tower, by its index in the defense, with three numbers:
the health it took off creeps, the kills it landed, and the times its effect landed on something.

- **Damage is what came off health.** It is the amount after the shield pool and the attack/armour matrix,
  capped at the health the body had left, so overkill earns nothing and a shield that swallowed a hit is no
  damage. Summed over the towers it equals the health the wave lost, which `RoundReviewTests` checks against
  the snapshots.
- **A kill is the tower whose hit took the last of a body's health.** A tower that slowed it first gets none.
- **An effect counts landings, not bodies.** Each time a slow or an armour cut lands on a walking body, or an
  aura reaches another tower, the tower that put it there is credited once. A body slowed twice counts twice,
  and a slow-immune body does not count. Counting distinct bodies would need a set per tower; landings are a
  number the match already walks past.
- **Derived state only.** The counters sit outside the state hash, the snapshot, the events, the record and
  the replay. Nothing reads them inside the tick, and no golden artefact moved.

## What a review is

[`RoundReview.Of(run, round)`](../../sim/RoundReview.cs) rebuilds the defending matches of a played round
through `Run.MatchAt`, resolves them and sums each tower's numbers over **every wave the defense faced that
round**: ten in a solo run, the other players in a lobby. It is a sum, not an average, so the numbers are
exact integers; the sheet says how many waves they cover. It also counts the creeps that got through across
the same waves.

- **Built again rather than kept**, for the reason `MatchAt` gives: a run that kept its matches would hold N
  times K of them, and the answer cannot differ.
- **What a tower cost is gold through its upgrades.** A run records, per placement, the gold every `place` and
  gold-edge `upgrade` on it paid, and separately the capstones it took. Damage per gold divides by the gold
  alone, because a capstone has no gold price.
- **Not a member of `Run`.** Two tests pin `Run`'s public methods to `Advance` and `MatchAt`, so the review is
  a static on its own type and `Run` keeps the work internal.

## What the sheet shows

The lobby score sheet gains a **Your towers** section between *This wave* and *The run so far*, drawn by
[`TowerReviewSection`](../../client/Assets/View/TowerReviewSection.cs): every tower that stood that wave, with
its portrait, its name, a bar of its damage scaled to the strongest tower, its damage, kills, gold spent and
damage per gold, strongest first. The weakest tower's bar and damage figure are drawn in the danger red. Above the list, the wave
shown, an *Earlier wave* and a *Later wave* button, the creeps that got through and how many waves the towers
faced. The sheet opens on the wave just played; the buttons step back through every earlier wave of the run
and forward again. The end-of-run sheet carries the same section, opening on the last wave.

- **The list scrolls with the sheet.** Twenty-four towers run past the screen and the sheet's own scroll view
  takes them; a PlayMode test checks the last row can be reached.
- **Solo runs have no between-wave sheet** and so do not show this yet: a solo round goes from watching
  straight to the next build phase. Adding a sheet to the solo flow is a change to the flow, left for Sam.

## Unattended, awaiting the owner

- Every new player-facing word — *Your towers*, *Earlier wave*, *Later wave*, *Creeps that got through*,
  *Waves your towers faced*, the column heads *Tower*, *Damage*, *Kills*, *Spent*, *Damage per gold*, *No
  towers stood this wave*, and *Slowed*, *Armour lowered*, *Quickened* — is a placeholder and is marked
  unsigned on the sheet.
- Summing over the field rather than averaging it; counting effect landings rather than bodies; crediting a
  kill to the last hit; placing the section second; the red weakest bar; showing it in lobbies only.
- Nothing about the roster, the ladder, the prices or any capstone moved.
