# 0075 — Every tower line has a job before its capstone, and two creep columns say what a defense may do to a body

**Taken on the owner's instruction, values chosen unattended and awaiting the owner.** On 14 December 2026 Sam
read a report that most tower lines have no identity until their capstone and said "implement all the ideas".
The direction is his; every number below was picked by an agent without him and is his to change. The roster
is still the same 44 rows under the same ids and labels: no unit was added, removed or renamed.

## The towers

Each base and middle rung now carries a small, single-target version of what its capstone does to the whole
field, expressed in the bubble columns [0056](0056-an-effect-is-a-stat-a-magnitude-and-a-duration.md) already
has, so none of this needed a new mechanic. A radius of 0 with origin `target` is the body the shot landed on
and nothing else; the payload lands after the roll, so it changes the next shot rather than the one that set it.

| Line | Rung | What it gains | Capstone, unchanged |
|---|---|---|---|
| Knight | Soldier, Sergeant | Each hit slows its target 10% / 15% for 30 ticks | Shield Wall: −50% speed, one hex, a pulse every 15 ticks |
| Cleric | Cleric, Bishop | Each hit takes 10% / 15% off its target's armour for 60 ticks | Consecration: −30% armour, two hexes, a pulse every 30 ticks |
| Druid | Druid, Elder | Each hit slows its target 10% / 15% for 60 ticks | Overgrowth: −20% speed on the whole field |
| Paladin | Paladin, Templar | An aura of −10% / −15% cooldown on towers within one hex, every 30 ticks | Blessing: −25% cooldown, two hexes |

- **The Druid line deals pierce (thorns), not magic.** The nine lines are now three impact (Knight, Barbarian,
  Engineer), three pierce (Archer, Rogue, Druid) and three magic (Mage, Paladin, Cleric). The creep side's
  seven armoured, five swift and five arcane bodies did not move, so magic is no longer the over-represented
  type.
- **The Paladin line deals about a third less.** Paladin 120–180 to 80–120, Templar and Blessing 180–270 to
  120–180, so the line is a support line beside the Barbarian rather than a second damage dealer. The aura
  reaches the Paladin itself as well, as Blessing's always did: an aura reaches everything of its side inside
  its sphere.
- **The Ranger is a step toward Overwatch.** Range 4200 to 5600, cooldown 18 to 36 ticks, damage 90–150 to
  180–300. Damage over cooldown is unchanged at 200 a second, so the cost rule still returns 40. The windup
  and backswing are the line's 9 and 6, which the cost rule does not see; counting them, the time between two
  shots rises from 33 ticks to 51, and the damage a second actually delivered rises about 30% (120 per 33
  ticks to 240 per 51).

## The creeps

- **The Necromancer only raises.** Its shield aura is gone and its price is untouched (21 gold is 3380
  effective health over 160, and the aura was never in it). No creep now carries a shield aura; a body to
  carry one needs a name and art that only Sam can approve, so none was added.
- **The Cursed Villager walks at 10**, below the Abomination's 12, so it is the slowest body on the road and
  its turn into a Werewolf (50) is the surprise. Speed is not in the creep price, so its 11 gold stands.
- **The Fiend is immune to slows**, and **the Shade is sighted at 65% of a tower's range.** Neither can be said
  in the thirty-two columns layout 6 has, which is the next section.

## Layout 7: `immune` and `sighting`

Both are facts about what a defense may do to a body, where every column before them says what a body is or
what it does to others. So [`content/units.txt`](../../content/units.txt) is layout 7, thirty-four fields a row,
folding under `unit-types/7`; layout 6 keeps its branch and its label, so the golden bundles pinned to it still
replay, and every record stamped against the roster as it stood is retired.

- **`immune`** is `none` or `slow`. A body immune to slow is passed by any bubble carrying a negative speed,
  on a shot or on a clock; a haste still lands. Only a walking row with a health pool may carry it.
- **`sighting`** is the percentage of a tower's range, 1 to 100, inside which a tower may take that body as
  its target. It is intersected with the route at load beside the full range, by
  [`TowerCoverage`](../../sim/TowerCoverage.cs), once per distinct value a match's wave can put on the board,
  so the tick loop still asks an interval test and never measures a distance. It narrows acquisition and
  nothing else: a bubble reaches a Shade wherever it stands, and a shot already committed to one lands. Only a
  walking row with a health pool may carry anything but 100.

## Price

The cost rule is arithmetic and a test holds every placed row to it within two percent, so the two rows whose
damage moved were repriced by it: the Paladin 37 to 25, the Templar and Blessing 56 to 37. The Ranger's
damage over cooldown did not move and neither did its 40. No other cost moved. The rule prices none of the
new effects, as it prices no bubble, range, shield or duration
([0063](0063-a-price-is-derived-from-the-row-and-its-silences-are-named.md)); that silence is held open, not
closed, and the rule itself is provisional.

## What it costs

A record pinned to layout 6 no longer replays against the committed table, the golden trace moves, and every
picture drawn from `content/units.txt` is re-dated. None of the new values has been played. If one of them
breaks a wave, that is reported rather than tuned away in another row.

## How the client shows it

A hit that slows or strips one body lays no circle on the floor, so the reading Sam chose on 7 September 2026
(an aura's circle says who it caught) has nothing to read here. The client therefore draws two marks off the
snapshot's speed and armour displacement: a thin ring at the feet of a slowed body and a broken band at the
waist of one whose armour is lowered, in the slow ring's and the Unravel strip's colours, on every body they
are true of, aura-caught bodies included. The hit itself flashes the same shape once, small, on the body it
struck, and makes no blast sound. The Paladin's and Templar's aura draws the Blessing's glow at its own one-hex
radius. The card says "Immune to slows" for a slow-immune row and "Hard to spot: towers see it late" for a
row sighted below 100, and says "Magically slows" only for a row whose attack is magic. The two marks on
bodies are signed: shown them on 14 December 2026 and told they partly reverse the 7 September ruling, Sam
said "Keep the rings". Their sizes, the silent hit, the smaller glow and the card words are unattended and
await the owner.
