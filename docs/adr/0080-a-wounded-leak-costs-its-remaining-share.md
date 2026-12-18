# 0080 — A leaked creep costs its price scaled by the health it has left

**The rule is Sam's. The details are unattended and await him.** On 15 December 2026 he played the build and
said the damage on early waves was so weak that *"the initial choices are just irrelevant"*. He was then asked
*"Should a wounded creep that leaks cost only its remaining share of health?"* and answered *"Yes, build it"*.

## Why

A leaked creep used to cost its full price however wounded it was, so damage that did not kill was worth
nothing. Measured over six generated boards, four Paladins took 42% of the health off a wave of ten Minions and
every Minion still leaked at full price: the same 100 health lost as with no towers at all. In 32 of 60
match-ups between an opening and a wave, the opening saved no health on wave 1.

## What was decided

- **A leaked body costs its price × the health it has left ÷ its full health.** It is integer arithmetic, rounded
  up per body, so an unhurt body costs exactly its price and any leaked body with a price costs at least 1.
  `LeakedBody.Cost` is the one place it is worked out.
- **The same number is used everywhere.** `Run.Scored` prices every match, so the defender's health loss, leak
  cost dealt and taken, the attacker's 25% bonus and the lobby's scores all read the new cost. An attacker is
  paid less for a wounded leak.
- **The full price of a wave stays the ceiling** the load walk folds a stored stream at, because no body costs
  more than its price.

## Unattended, awaiting the owner

- Rounding up rather than down or to the nearest.
- A shield does not count: only health is read, so a body whose shield is gone and whose health is whole costs
  its full price.
- A body that has changed row, the Cursed Villager turned Werewolf, is charged the price it was sent at over its
  new row's health. A raised body is charged its own row's price over its own health.
- The creep card calls its figure *Max leak*, because it shows the price of an unhurt leak. The words are
  placeholders.

## What it costs

- The simulation version moves from 15 to 16, so runs recorded before it are refused rather than replayed into
  different health and income. The golden artefacts are regenerated.
- Nothing was retuned. Creep prices, income and the pool of 800 were set against the old rule, and a run now
  lasts longer for the same play: the scripted run in `sim.tests/TheRun.cs` runs out of health in its seventh
  round instead of its fourth.
- The comments in `content/units.txt` still say a leak costs one for one. Any byte changed in that file re-dates
  about 117 committed pictures, so the comment waits for the next change to a number there.
