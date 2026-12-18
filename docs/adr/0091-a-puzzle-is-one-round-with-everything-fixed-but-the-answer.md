# 0091 — A puzzle is one round with everything fixed but the answer

**The aim is Sam's. Every name, number and rule below was picked unattended and awaits him.** On 18 December
2026 he approved puzzle boards (as Opus Magnum or chess puzzles: a fixed problem, a scored solution, a histogram
of everyone's) and said *"make assumptions for the rest and build. I will adjust if needed later."* Of solving by
retrying he said *"the whole idea of the game is that the output is stable and computable"*: instant retry is
wanted.

This is the simulation, the records, the content and `simcli`. The menu, the retry loop and the score screen are
the client's, built on what is exposed here.

## Two kinds

- **Hold**: a fixed generated map, a fixed incoming wave (slot delays included), a starting board (usually
  empty), a purse and a number of capstone tokens. The player builds: place, upgrade, merge, sell and up to two
  orders, and sends nothing. **Solved when nothing leaks. Score: gold spent, lower is better.** Capstones used and
  orders given are the second and third figures and are never added in. Selling a starting tower refunds it, so a
  score can be below zero.
- **Break**: a fixed generated map, a fixed defense (orders included), a purse and the creeps the player may
  send. The player composes the wave: slots, counts, delays. **Solved when anything gets through. Score: leak
  cost dealt, higher is better.** Gold left unspent is the second figure.

Each puzzle carries a **par**, the best score its generator found, and a **bronze line**, a looser score that
counts as solved well. A verdict's standing is *Unsolved*, *Solved*, *Bronze* (within the bronze line), *Par*
(equal to it) or *BeyondPar* (better than the generator did). `MatchResult` still has no verdict: the verdict
is `PuzzleVerdict`, in the puzzle layer.

## The file

`content/puzzles/NN.txt`, read through the `DataText` conventions:

```
layout     1
puzzle     <id> <label> hold|break
map        <seed>                 the map a run with this seed is played on
purse      <gold>
capstones  <tokens>
par        <score>
bronze     <score>
content    <16 hex digits>        the stamp of the content it was made under
sends      <creep id> ...         break only: the creeps the player may send
pick       <modifier id>          zero or more: modifiers held from the start
build      1  <slots>             the setup: one build phase of wave 1, in the
place ... / upgrade ... / merge ... / delay ... / order ...   command script's own rows
```

**The setup is a build phase, in the command script's grammar unchanged**, played on an empty board with all the
gold and tokens it needs. For a hold puzzle its board is the player's starting board, its towers carrying no price so a sell refunds
no gold and no tokens and gold spent never falls below zero, and its wave is the wave
to hold; for a break puzzle its layout, orders included, is the defense. So a fixed wave is composed by exactly
the rule a player's wave is (one column, one cadence, slot delays), and a fixed defense is built by exactly the
actions a player's is, rather than by a second grammar for each.

**The content stamp** folds the run's unit table hash (ladder, modifiers and orders folded in, as a run is
built), the ruleset hash, the ladder hash and the generated map's hash. Opening a puzzle under content that
stamps differently throws `PuzzleContentMovedException`, which names both stamps and says to make the puzzle
again. **Puzzle files join no content hash**: they are downstream of the content, so nothing a run records moves
when a puzzle is added, and a content change says so in every puzzle instead of silently re-scoring them.

The **par answer** is committed beside each puzzle as `NN.par.txt`, a solution record. It is committed rather
than regenerated in the tests because the search takes seconds per puzzle; the test replays every one to par.

## Playing one is a run of one round

`PuzzleRound` builds a real `Run` through an internal constructor: one wave, a field of one, no death, the
puzzle's seed, purse, starting board, tokens and picks, and a pool holding exactly the puzzle's fixed opponent
(an empty defense sending the wave, for a hold; the defense sending nothing, for a break). So `BuildPhase`,
`Run.Advance`, `Run.Forecast`, `Run.MatchAt`, `RoundReview` and its per-tower, per-creep and per-order tallies
all work as they do in a run, because they are the run's. Retrying is `Fresh()` again: the map is generated once
when the puzzle is opened, and each attempt is a new run on it, one round long. A hold answer that sends a slot,
a break answer that builds or gives orders, any answer that picks, and a break answer sending a creep outside
`sends` are refused before the round is played.

**A solution is a command stream for that one round.** The text record is the command script's grammar with two
header rows (`layout 1`, `solution <puzzle id> <puzzle identity> <player>`); the moves are one `RecordCommand` of
wave 1, so `CommandStream.Of(round.Fresh(), ...)` records the existing CMDS bytes unchanged and replays them into a
fresh round to the same report. The puzzle identity is a hash of the puzzle's canonical text, so a solution to
an edited puzzle is not counted against the new one.

## Scores across players

A solution record is a file dropped in a shared folder, as a lobby round or a stored pool round is:
`PuzzleSolution.FileNameOf(id, player)`. `PuzzleScores.Of(round, records)` takes the folder's texts (the simulation
opens no files; the caller reads the folder), re-verifies each by replaying it, and returns the solved scores best
first, how many replayed unsolved and how many it skipped as unreadable, for another puzzle or refused.
`BetterThan` places a player's own score in them, for the histogram with the player's bar lit.

## The generator

`PuzzleMaker.Make(content, seed, kind, step, id)` draws the map from the seed and builds by a recipe per step:

| Step | Hold: the wave | Break: defense gold, purse, tokens, orders, roster |
|---|---|---|
| 1 | about 120 gold of one of the three cheapest creeps | 120, 150, 0, 0, 3 creeps |
| 2 | 200 gold of one creep at least as fast as the median | 160, 200, 0, 2, 3 creeps |
| 3 | 240 gold of one creep at least as armoured as the median | 220, 250, 0, 0, 4 creeps |
| 4 | 300 gold of two creeps, one capstone token | 300, 300, 1, 0, 4 creeps |
| 5 | 360 gold of one creep, orders searched | 380, 350, 1, 1, 5 creeps |
| 6 | 420 gold of two creeps, the second held 300 ticks, one token | 460, 400, 2, 2, 5 creeps |

A break defense is `CoverThenUpgradeBot` with half of twice the defense gold, plus the step's orders on road hexes
at the arrival tick of a creep drawn by the seed.

**Hold is proved by the bot at rising purses**: budgets double from 20 gold until the bot's wall holds (refused
past 3000), then bisect to 10 gold. Then a **drop pass**: remove any one action, alone or with the later actions
on its cell, while the wall still holds and costs less, until nothing more can go. From step 5, an **order pass**
tries each order on eight road hexes at the arrival of the wave's first, middle and last body, each followed by
the drop pass. **Break is proved by search**: every roster creep alone with the whole purse, then every ordered
pair of the best four at a third and two thirds, then slot delays of 150, 300, 600, 900 and 1200 ticks on the
best until nothing improves.

**Refusals**: a wave an empty board holds, a hold the bot cannot hold for 3000, a hold par under 60 gold
(trivially held), a break nothing gets through, a break where the median roster creep sent alone already reaches
the bronze line (trivially broken), and two teaching refusals: step 5
of hold must give an order at par, step 2 of break must hold a slot back at par. The par answer is replayed
against the finished puzzle before it is written. The bronze line is par plus a quarter (at least 10 gold) for a
hold, three quarters of par for a break; a hold's purse is par and a half, rounded to 10.

It is deterministic: one `Pcg32` from the seed, the kind and the step, and no clock. It is single-threaded in
the simulation; `simcli` runs it at below-normal priority.

## The daily

`PuzzleMaker.Daily(content, year, month, day)` is a pure function of the date: days since 1 January 1970, a hold
on even days and a break on odd, step 3, id 99, label `daily-yyyy-mm-dd`, and seeds derived from the day and an
attempt number, the first the generator accepts in 24. Everyone gets the same puzzle with no server. It is made by
the same generator with the same proof, so it takes the generator's time: measured on this machine, a break daily
in 0.4 to 0.8 seconds and a hold daily in about 15. It is a pure function that touches no shared state, so the
client runs it off the main thread and shows the day's puzzle when it returns.

## The committed set

Twelve puzzles, a hold on each odd id and a break on each even one, easy to hard. What each teaches and its par
are in the decision log's entry for 18 December 2026. The labels are short phrases and provisional.

## Two fixes beside it

A strike order's *Caught* now counts every body it hits (`Match.EffectsByOrder`, outside the state hash, so no
golden moves), and the score sheet shows that number where it showed a dash. A test proves the Signal Flare
hastens a tower beside where its shell lands: an archer fires more often with the flare beside it than alone,
against creeps nothing can kill. It passed as written, so nothing needed fixing.
