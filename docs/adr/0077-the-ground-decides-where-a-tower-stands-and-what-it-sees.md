# 0077 — The ground decides where a tower stands and what it sees, a tower sells for what it cost, and a game is played on a map drawn from its seed

> **Amended 16 December 2026 by [ADR-0081](0081-a-generated-road-climbs-only-where-a-ramp-can-stand.md).** The
> generator holds a board to three more rules, so the road climbs only on ramps, and the water margin is 0.

**Taken on the owner's instruction, every value below unattended and awaiting the owner.** Sam played the build
on 14 December 2026 and said: "I think the game lacks depths. It seems I can just cluster some towers in
pockets and it's very efficient... I think we might need to create some rules for aesthetic terrain and
procedurally generate much more varied and multilevel maps per game." On 15 December 2026 he chose five ideas
to build: ground you cannot build on, bonus hexes, hills that block shots, selling between rounds, and a map
generated for each game. The five ideas are his, and so are the three words *water*, *forest* and *rock*, shown
to him and accepted as a set. Everything else here — every character, number, rule detail and the generator's
whole approach — was picked by an agent without him and is his to change.

## The five decisions

1. **Some ground cannot be built on.** A map may mark water `~`, forest `T` and rock `^`, appended to `MapCell`
   as 4, 5 and 6. None of them is road, so the corridor trace walks past them, and
   [`Footing.Of`](../../sim/Footing.cs) refuses a placement on one with a clause naming the kind. The build
   phase, the cover-then-upgrade bot and a defense file's coverage all refuse it the same way. A map made only
   of the old kinds hashes exactly as it did.
2. **Two kinds of hex are worth standing on.** A range hex `R` and a damage hex `D`, `MapCell` 7 and 8, are
   ground a tower may stand on. A new [`content/ruleset.txt`](../../content/ruleset.txt) row, `vantage 1000 25`,
   says what they are worth. A tower on a range hex shoots 1000 thousandths of a hex further. That bonus counts
   toward its route reach and coverage, and it is added before the sighting scale; aura, sweep and blast radii
   do not get it. A tower on a damage hex deals 25% more of its one roll, rounded down, and a blast from it
   spreads the boosted roll. The ruleset fold moves to `ruleset/5`.
3. **A hill blocks a shot.** A tower cannot hit a body when any hex strictly between them on the hex line stands
   higher than the tower's own level. [`Sight.Clear`](../../sim/Sight.cs) decides it over `Sight.Line`: an
   integer cube lerp scaled by eight times the distance, with the 1:2:−3 tie-break nudge added to every point.
   Hexes off the grid never block, and neither do the two ends of the line; a line of length 0 or 1 is always
   clear. `Footing.Reaches` asks it beside `Reach.Shoots`, so route reach, coverage intervals, target
   acquisition and the bot's reach estimates all honour sight, while the 250 milli-hex per level reach rule is
   unchanged. A bubble a tower centres on itself (a sweep fired with the attack, or a tower aura reaching
   walkers) lands on a walking body only if the tower can see its cell. A blast centred on its target, a tower
   aura on towers and every bubble a creep emits are not sight-tested.
4. **A tower may be sold between rounds, for everything it cost.** The action is written
   `sell wave type-id column row` and stored as `ActionKind.Sell = 2`. It names the cell and the type it
   expects to find there, and is refused when nothing stands there or something else does. The refund is the
   place price, every gold-paid upgrade, and one capstone token for each capstone edge the tower climbed; the
   token goes back to the phase's own count, so a later capstone in the same phase may spend it. A phase's
   `Spent`, `Defense` and `CapstoneTokensSpent` are therefore net figures, negative for a phase that sold more
   than it bought.
5. **A game may be played on a map drawn from its seed.**
   [`MapGenerator.ForRun(terrain, rules, runSeed)`](../../sim/MapGenerator.cs) salts the run seed under
   `run-map/1`, so the map's stream is independent of the dice and every player of a lobby who shares a seed
   shares a board. It draws under the rules of a new [`content/terrain.txt`](../../content/terrain.txt), parsed
   by [`TerrainRules`](../../sim/TerrainRules.cs). A candidate is drawn in four passes:
   - a one-hex-wide road from the west edge to the east;
   - hills raised one level per hex from two to four crests;
   - every buildable hex whose pocket score exceeds the cap, best first, turned into rock on high ground, water
     in low ground or forest;
   - then the scenery and two to four bonus hexes.

   It is built through `HexMap.FromCells`, so the corridor assertion runs on it, and checked against sixteen
   named rules. A candidate that fails any of them gives way to the next, and a seed that finds no passing
   candidate in 400 attempts is refused. `simcli map --seed N` prints the map a seed is played on, and
   `--generated-map` on the run verbs plays a run on it. `content/map.txt` is unchanged and stays the default
   everywhere.

## What a pocket is, and what the cap measures

**A pocket is a hex a tower can stand on that reaches a lot of road.** Its score is how many road hexes a tower
there reaches at the pocket range, with climb, sight and a range hex's bonus counted. That range is 1000
milli-hex, the commonest base range among the lines a player can place outright: the Soldier, the Barbarian and
the Paladin. A test holds it to `units.txt` and `upgrades.txt`. The cap is 3.

**Measured on `content/map.txt`**, the worst buildable hexes reach 5 road hexes, at (3,3) and (11,6). The
196 buildable hexes score as follows:

| Road hexes reached | 5 | 4 | 3 | 2 | 1 | 0 |
|---|---|---|---|---|---|---|
| Buildable hexes | 2 | 8 | 10 | 54 | 22 | 100 |

So the committed map breaks the cap. It also breaks the road-edge rule, since its road enters and leaves on the
north edge. That is why it is not regenerated and no golden moved for the generator.

**At 1000 milli-hex a tower reaches only the hexes touching it.** So the cap bites mostly at the inside corner
of a fold, where one hex touches four or five road hexes, and on range hexes, where the bonus doubles the reach.
A cluster of longer-range towers is not measured by it. Whether the pocket should be measured at a longer
range, at several ranges, or per line is a question for Sam. For the same reason the ridge rule is measured at
3200 milli-hex, the Archer's and the Cleric's range. At 1000 no hill can stand between a tower and the hex it
touches, so the rule would never fire.

## Unattended, awaiting the owner

- **The characters** `~` `T` `^` `R` `D`, and the order the kinds are appended to `MapCell` in.
- **The bonus values**, +1000 milli-hex and +25% rounded down. Also which reaches the range bonus extends (route
  reach and coverage, not bubble radii), and that it is added before the sighting scale.
- **The sight rule**: hexes strictly between, compared with the tower's own level rather than the higher end,
  off-grid hexes never blocking, the 1:2:−3 tie-break, and which bubbles are sight-tested.
- **The full refund**, capstone tokens included, and `Spent`, `Defense` and `CapstoneTokensSpent` being net.
  Selling takes no cut.
- **Every number in `terrain.txt`**: the 19 × 13 grid, a road of 45 to 60, a step and slope of 1, the pocket
  range of 1000 and the cap of 3, relief 4, ridge 3200 and 3, two to four hills with crests up to 4, two to four
  bonus hexes kept off the sixth-best pocket, the water, forest, rock and scenery rows, and 400 attempts.
- **The generator's approach**: a randomised depth-first road, cone hills, best-pockets-first removal, the
  scenery passes, and drawing the next candidate on a failure rather than repairing the one that failed.

## What it costs

**The simulation version goes from 14 to 15.** Hills changed what the committed defense can hit. The behaviour
fingerprint gains an eighth half on a map with a hill beside the road, because its turret sat on the top tier
where nothing could hide anything; the label moves to `rule-fingerprint/12`.

**The record formats move.**

- **The command stream goes from format 3 to 4.** The bytes are the same, with one more kind value. The
  version 0 to 3 readers refuse a kind byte of 2, because a sell did not exist then.
- **`content/run.commands` was frozen** as `content/golden/command-3.commands` before it was regenerated.
- **The ruleset hash moved** from `D01EB9595248D3C9` to `B0E92BFFEA46B11E` under `ruleset/5`, so every record
  stamped against the ruleset was re-stamped.
- **Placement ids are minted from a count of ids ever issued** rather than the count standing, so a sold id is
  never issued again.

**The goldens moved, and so did the outcomes.** On `content/map.txt`, three of the six committed towers lose 11
of their 72 in-range route cells to hills, and the tower at 7,9 loses 8 of its 16. The committed run's first
tower, at 6,2, now sees 2 of its 7 route cells, which is most of why that run's damage dealt fell.

| | Before | After |
|---|---|---|
| The committed match | 8 of 40 leaked, on tick 5439 | 5 of 40 leaked, on tick 5531 |
| The committed run, dealt over its four rounds | 213 | 34 |
| Round 3 of that run | 61 | 0 |
| Round 4 of that run | 152 | 34 |

Every amount taken is unmoved. The golden trace, the landmarks, `match.replay`, `run.commands`, the defense
goldens and `run-outcome.txt` were regenerated. The fall in damage dealt is a finding, not something to tune
away in another row.

**What the bot does on a generated board is a finding, not tuned.** On `content/map.txt` the
cover-then-upgrade bot survives 3 waves. Across twenty generated seeds it survives 3 on fifteen, and 4 on seeds
6, 11, 18 and 19. On seed 4 it survives the whole run of 10, with 17 towers standing. The bot plays a canned
run legally on ten generated boards, which a test holds.

## What is left open

**A command stream does not stamp the map it was played on.** Stored rounds and lobby rounds do, but a stream
replayed on the wrong map is not caught, and with a map drawn per seed that is easier to do. This is not fixed
here.

**The client is not done on this branch.** It must:

- **Compile again.** `Footing.Of`, `BuildPhase.Resolve`, `TowerCoverage.For` and `CoverThenUpgradeBot.Decide`
  now take a `Ruleset`.
- **Sync its StreamingAssets**: `ruleset.txt`, `terrain.txt` and `match.replay`.
- **Draw the five new cell kinds.** It currently treats any cell that is not ground as road.
- **Show the bonus hexes.**
- **Teach `Tools > Board > Edit Map` the new kinds.** `BoardDraft.Mark` writes only ground, road, entrance
  and exit, and throws on anything else, so a map holding one of the five cannot be baked from the editor yet.
- **Offer a sell control.** `BuildInput` and `HexWheelChoices` offer only place and upgrade.
- **Say when a hill hides cells.** The client's range previews call `Reach.Shoots` directly and ignore sight.
- **Generate the map from the run seed**, with `MapGenerator.ForRun(TerrainRules.Parse(terrainText), rules,
  runSeed)`, so every player of a lobby shares one map.

How each of these looks is a decision for Sam.
