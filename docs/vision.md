# The Vision

**What this game is, and what it is not.** Where anything else in this repository disagrees, this is current.

It states decisions and not the arguments for them. The reasoning and every reversal are in
[the decision log](decision-log.md); the sequence is [the build order](build-order.md); what is in scope and
unsettled is [open questions](open-questions.md); every number is in
[`content/ruleset.txt`](../content/ruleset.txt) and [`content/units.txt`](../content/units.txt).

**Decided is not built.** *(designed, not built)* marks settled direction that no code implements.

---

## Bottom line

**A technically excellent tower defense, built for the pleasure of building it, whose multiplayer is real —
and every mode of it is the same machine at a different latency.**

1. **Not a commercial product.** No store page, pricing, monetisation or marketing.
2. **The planning phase is the game.** Nothing is done during a wave, so all the skill is build-and-compose.
3. **Shallow to look at, extreme to play.** Legible to a stranger in a minute; Element TD's combinatorial
   depth underneath; the attacking half as deep as the defending one.
4. **The multiplayer is real, and the lobby is next.** Round-robin, lobby, co-op and a social layer are in
   the destination. The loop was found at zero latency first; the lobby is built for a playtest of about six
   friends, and the round-robin, co-op and the social layer stay deferred behind it.
5. **They are one machine.** Every mode is *submit → wait → resolve → watch*. **No lockstep, no rollback, no
   tick synchronisation — only a submission barrier.**

---

## 1. The destination

**A deep personal build with genuinely rich multiplayer, for the developer and his friends.** Public release
is optional and never load-bearing.

Personal governs the reason, not the scope. The pool is open to all players, and the engineering bar goes
**up**: architecture, determinism, tooling and verification are the deliverable. Nothing here is justified by
shipping speed.

---

## 2. The loop — one machine at three latencies

Every mode is **submit → wait → resolve → watch**, repeated.

| Mode | Who fills the other seats | Barrier clears when | Latency |
|---|---|---|---|
| **Round-robin** | The shared pool — K stored defenses at your stage | Immediately | Days, or none |
| **Lobby** | The friends present | Everyone present has submitted | Minutes |
| **Co-op** | Undecided — [open questions](open-questions.md) | — | — |

**The lobby is simultaneous-turn, not real-time.** The network collects N submissions and broadcasts the
result; nothing is synchronised while a wave runs.

**K is everyone present in a lobby, and ten in the round-robin.** In a lobby every wave runs at every other
board present and at nobody else's: a lobby of six is a field of five, and the pool tops nothing up, because a
stored bot round is a board nobody in the room composed. In the round-robin each round draws a fresh field of
ten stored defenses and ten waves at the same `(map, stage)`. Either way a round's result is the average
across the field. **N and K are lifecycle parameters, not constants.**

**The pool needs depth at every stage, not just at the end.**

---

## 3. What a match is

**Your composed wave runs at an opponent's defense while their wave runs at yours.** Two resolutions a round,
both watched. No second currency cross-feeds them.

**A wave resolves with no input; then a build phase opens; then the next wave.** A stored ghost is legal
because it is finished, at that stage, forever.

**A run is ten waves.** A round is one build phase plus the wave after it.

**Health is a pool denominated in gold, and a leaked creep costs health equal to its cost times the share of its
own health it has left, rounded up** ([ADR-0080](adr/0080-a-wounded-leak-costs-its-remaining-share.md)). Gold cannot repair it. Damage taken in a round is the field average, not the sum. Zero health ends the run — a flag,
not a rule, so a scripted run can be played in no-death mode. **A run is scored the way Opus Magnum scores
a solution: several metrics, each a position on the lobby's curve, never added into one number** *(designed,
not built)*. The offense is one of the metrics. What a player is shown is every player's bar with their own
lit, not a rank. Which metrics, and whether the positions ever combine into a placing, are
[open questions](open-questions.md#what-the-playtest-rebaseline-leaves-for-a-sitting). A run's outcome is a
**vector** — per round, `(leak cost dealt, leak cost taken)`, plus how it terminated — never a scalar, and the
metrics are read off it.

### One purse

**One currency, called gold. It buys the defense and the offense alike.**

- **Attacking pays back through damage, not a second wallet.** A flat base per wave plus a bonus on the leak
  cost the wave dealt, uncapped. Holding your defense well pays nothing extra.
- **A creep is bought once and attacks every round after.** The round is charged only what the purchase adds.
  Nothing is sold back and nothing is left at home.
- **A tower can be sold between rounds for everything it cost**: its place price, every gold upgrade on it,
  and the capstones it climbed with.
- **Two touching towers can be merged into one for a capstone and no gold**, where the ladder names the pair.
  Selling the result refunds what both towers cost and every capstone on either, the merge's included
  ([ADR-0085](adr/0085-two-touching-towers-merge-for-a-capstone.md)). **Three pairs merge**, each two middle
  rungs of two lines into a fusion that does what neither does alone — the Snare, the Volley and the Signal
  Flare ([ADR-0086](adr/0086-three-fusion-towers.md)).
- **The whole wave is rearranged every round.** A slot's position is its release order; a creep fills at most
  one slot.
- **Nothing is unlocked.** Every creep is sendable from wave one.
- **Timing comes from interest**, so adding nothing to the wave is investment rather than waste.
- **No money moves between players.** You are paid for what your wave dealt, never against a named opponent.

### The gates

**Two halves, and only one of them is decided.** The capstone is; the capacity schedule is not.

**Rounds 3, 6 and 9 each grant one capstone.** Three a run against nine capstone rungs, and the capstone is
what a capstone rung costs — no gold. It is a plain currency: it goes up on those three rounds and it is spent
on a capstone edge or a merge of two towers. Nothing else. **The currency is called a capstone**, for the building it recalls: a run is
handed a capstone and sets it on a tower. The code's name for it is `CapstoneToken`, and the CLI prints
`1 capstone token`; only what a player reads is respelled. **And it banks** — an unspent capstone is held until
something spends it, so three may be set at round 9 and the schedule is a budget rather than a deadline.

**Scarcity is the grant schedule rather than the price.** Five of the nine capstones change neither the damage
roll nor the bodies a shot hits, so the cost rule would price them identically to the rung below; that is
accepted rather than corrected. What makes a capstone a decision is that there are three and nine capstone rungs and three fusions
to put one on. It has no income, no exchange rate and two sinks, so it does not reopen the one-purse question.

*(designed, not built)* — **the capacity gate is a separate thing and it is not decided.** The idea was that
the same three rounds also widen the wave: two more slots and ten more count each time.

| Waves | Slots | Count cap |
|---|---|---|
| 1–2 | 2 | 10 |
| 3–5 | 4 | 20 |
| 6–8 | 6 | 30 |
| 9–10 | 8 | 40 |

**A gate would ration capacity, never which kinds.** There is no per-wave type limit, and **what bounds a wave
today is the purse.** The schedule is written down here so it is not re-derived, not because it is coming back
on a date. One hard constraint if it ever does: **for every gate, its counter is purchasable strictly before
it.**

**If the schedule returns it has two layers turning over at different rates.** Its **shape** — which gate
carries which tier, and which one opens the counter — would hold for a whole rotation and is what preparation
is a skill about. Its **filling** — which creeps sit on each gate's menu — would be drawn per run and is where
replay value comes from. **The ghost pool would not shard for it**: ghosts draw on `(map, stage)` alone.

**The capacity schedule waits on the people playtest** — the playtestable build. It is not waiting on a run
played on a branch: a run played before the playtestable build exists would be thrown out with it. Until that playtest, the purse is the only thing bounding a wave, and the
ruling — schedule it, delete it, or keep waiting — comes with the playtest's evidence.

### Depth is the point

**A target, not a mechanism: the build space should be combinatorial rather than a menu.** Three commitments:

- **The attacking half is as deep as the defending half.**
- **Your defense decides your offense** — a tower unlocks a skill tree for the creeps you can buy.
  [The research pushed back on this one](research/design-surveys-digest.md);
  [seam 1](build-order.md#1--the-match-format) owns the call.
- **You choose the order they come out in.** A wave is a sequence, not a bag. Order is a lever only on a
  single-file path, only where speeds differ, and only where *a count is a column, not a pile*.

Creeps get **classes and roles** — tanks, damage, support, swarm, specialists — rather than a stat ladder.

**Nothing is to be built from this section.** [Seam 1](build-order.md#1--the-match-format) chooses, from
[what the depth research found](research/design-surveys-digest.md).

### The board is a maze

**A maze that climbs, and a goal that is far less solvable.** The grid is half a block per level and nine
levels deep.

- **A map folds; it never branches.** Exactly one path in to out, and building never alters the route.
- **No pathfinder, permanently. A hill blocks a shot**: a tower cannot hit a body when a hex strictly between
  them on the hex line stands higher than the tower.
- **Range is a signed difference**, `± 250` milli-hex per level: shooting down a whole block buys half a hex,
  shooting up one costs half a hex. Anything with a radius reads as a sphere, where height only ever costs.
- **Elevation is a coordinate the map carries, not the tower.**
- **Some ground cannot be built on, and some is worth standing on.** No tower stands on water, forest or
  rock. A range hex lets the tower on it shoot further, and a damage hex lets it hit harder.
- **A game is played on a map drawn from its seed.** A map is a **seed, not an asset**. Every player of a
  lobby shares the run's seed and so its map, and the generator holds every candidate to written terrain
  rules, among them a cap on how much road one buildable hex reaches. The simulation draws it and the client
  plays it ([ADR-0079](adr/0079-every-run-draws-its-own-board.md)). Candidates are to be **filtered by sweeping them rather than by taste** as well *(designed,
  not built)*. Whether maps also rotate, and how the `(map, stage)` pool survives a turnover, are
  [open questions](open-questions.md).
  [ADR-0077](adr/0077-the-ground-decides-where-a-tower-stands-and-what-it-sees.md).

**Until the maze lands the board is a hand-drawn 51-hex corridor one cell wide that folds and climbs two whole
blocks**, and every number priced against it is provisional by construction. It spends five of the nine levels
available to it, and every change of height on it is a single level -- half a block -- so nothing on it steps a
whole one.

**The board is smoothed by a skin, and a level reads by its shade of green.** The ground is one generated
mesh: a flat top per cell at its own height, a planar slope between two cells of different level, met to the
road pieces at the height each has at its edge, and a bank of earth at the rim. It is regenerated from the map
at scene-build time, so a new map costs nothing to author. Each level's ground is the grass's own green made
darker or lighter: darkest on the lowest level in use, lightest on the highest, an even step between. Only
the lightness moves, never the hue, and only on the ground: the road, the earth, the scenery and the units keep
their colours. No line marks a change of level, and none runs between two hexes: the road pieces meet their
neighbours flush. The dressing has no ridge mounds, since the drops they marked are slopes. None of it changes
what a cell is or where a tower stands.
[ADR-0065](adr/0065-the-ground-is-one-skin-regenerated-from-the-map.md).

### How a shot resolves

**Three attack types, three armour types, one line of arithmetic.**

```
dealt = (base + bonusVsTag) * cell / (100 + armour)   // one multiply, one divide
if (dealt < 1) dealt = 1;                             // the floor
```

The matrix is a **Latin square** — every row and column a permutation of (70, 100, 140) — so no attack type is
globally better and no armour type globally tougher. **The armour coefficient is folded to 1**: one point of
armour is one percent of base effective health. **Hard counters come from `bonusVsTag`, not the table.**
**Every damage and health number carries a ×10 scale.**

**The expression is fused, not two-step** — [ADR-0001](adr/0001-fixed-point-arithmetic.md).

**The shape survives the maze; the constants do not.**

### What a player sees before committing

**One public offering per build phase**, drawn fresh each round, identical for everyone in the match.

**Rounds 2, 5 and 8 also offer three modifiers**, drawn from the run's seed and the same for every player of a
lobby. A run picks one or none, and a pick lasts the rest of the run. A modifier changes one number that already
exists by a percentage — a stat of one attack type's towers or one armour type's creeps, read only on the side
that holds it, or one number of its holder's purse — and never a price; or it grants one forecast
([ADR-0087](adr/0087-a-run-picks-modifiers-from-a-public-offer.md)). Every figure the build phase shows for a
player's own towers and creeps is the one under that player's picks, and a changed figure says what it was
([ADR-0088](adr/0088-the-offer-the-picks-on-screen-and-the-one-forecast.md)).

**Scouting differs by mode.** In the **lobby**, the opponent's defense as of the end of the previous round —
stale, never live. In the **round-robin**, no defense at all; what you buy instead is **snapshots of incoming
waves**, some free and the rest priced. One mechanic at every latency: *pay to reduce the blur on what you are
facing.*

---

## 4. What persists

**Nothing but your rating.** No unlocks, no roster development, no seasons, no account levels, no collection,
and **no live-service cadence, ever.**

The cost is paid deliberately: no dopamine drip, no gentle first hour, and every unit must be interesting from
the first run. **The onboarding ramp moves inside the run rather than disappearing.**

---

## 5. How it is balanced

**Computed. The simulation tells you.** A committed match is **2.75 ms**, so a ten-thousand-matchup sweep is
under a minute — a `simcli` mode and a CSV. Telemetry balancing needs volume this will never have; hand
balancing confuses *feels strong* with *is strong*. **The harness is designed, not built**: a first one was
built at step 4 and removed on 28 September 2026, because until [its specification](specs/sweep-harness.md) says
what it is for it cost more than it returned — see [the decision log](decision-log/2026-09.md#28-september-2026--the-balance-harness-comes-out-until-it-is-specified).

**The harness also scores maps.** Same sweep, different axis — so **the sweep takes its map as a parameter.**

Two limits:

- **A harness measures what you tell it to.** It will never tell you a unit is boring. Play is the oracle for
  fun.
- **Depth and computed balance are the same axis pointing opposite ways.** Depth makes one unit's value depend
  on the others, which is what stops a harness pricing a unit alone. What matters is what that dependence is
  **indexed by**, because the index has a cardinality you can write down in advance.

---

## 6. What it looks like

**Stylized low-poly 3D, a free perspective orbit close enough to read one model, and no billboards, flat cards
or painted-on shadows.**

**Juicy and accessible** — every hit lands with weight, and a stranger can read the screen in a minute.
**Legibility is a veto on the depth, not only on the art.**

**The art pipeline is final-deliverable, not placeholder.** The Complete KayKit is bought, CC0, and committed
at `client/Assets/Art/Kaykit/` ([inventory](research/kaykit-collection-inventory.md)). **Skeletons are the
creeps and Adventurers are the towers.** **Recolouring is one small PNG** — the models are UV-mapped onto flat
palette textures, so a faction variant costs one texture and one material and zero geometry.

**The effort goes into lighting, VFX and camera; faction recolours; and UI and information design** — not
custom character geometry. Showing two battles, an economy and a build menu at once is the hardest visual
problem here, and it is UI work. **The models are not a risk item; how they animate and what a shot looks
like is the work in front of the playtest.**

**A unit's thumbnail is a portrait baked from its own model**, at the armed roster's 215° three-quarter front,
framed from the knees up by one rule for every unit and cut out on a transparent ground; the chrome puts it on a
themed tile wherever a unit is named — the wheel's wedges, the wave tray, the readout card
([ADR-0070](adr/0070-a-portrait-is-a-baked-render-of-the-unit-at-215-degrees.md)). Decided unattended on
14 December 2026, awaiting Sam; the pose, the crop and the light are not signed.

**An animation is a score per tower, sampled by tick.** A score says which clip plays in which state, at what
speed, and on which frame of the swing the shot is released, and that frame is drawn on the tick the
simulation fires; no clip is stretched to fit the numbers, and its speed stays within 0.8 to 1.25 of its own.
The view still has no clock, so a seek stays exact: it replays the last ticks an effect can live through, and
draws what playing forward would have drawn. A shot is a model on a path from the release frame's hand, with a
trail and an arrival drawn as glowing generated geometry whose every shard is placed by the effect's age, so
nothing faces the camera ([ADR-0068](adr/0068-an-animation-is-a-score-sampled-by-tick-and-the-release-frame-is-the-shot.md)).
Every line's clips, speed, release frame and shot are a look, and none is signed yet. *(designed, not built)* —
the windup and backswing are derived from the score; today the simulation's own tick counts stand and the
score is fitted to them.

---

## 7. What runs it

*(not built)* — **a real server, self-run**, holding accounts, the shared ghost pool, submissions, standings and replays.
Determinism means the server re-runs any claimed result, so **anti-cheat falls out for free**. A ghost record
is hundreds of bytes.

**The lobby runs on a shared folder first** *(designed, not built)*. A stored round is a wall and a wave at a
stage, a run already reads a folder of them, and a lobby is that folder shared between the machines present by
whatever syncs files. The barrier is the client counting the rounds at its stage against the lobby's size.
Resolution is local and deterministic on every machine, so nobody exchanges a result. The server is the relay
that replaces the folder, and it is deferred, not repealed.

**The server is the only permanent obligation in the plan.** Everything else can be put down and picked up.

---

## 8. Out of scope

They return only if the destination is redrawn.

- **Monetisation, pricing, store presence, wishlists, marketing, launch windows, demo cadence.**
- **Progression *between* runs** — unlocks, collections, account levels, seasons, battle passes. **In-run
  progression is not ruled out and never was.**
- **Realtime netcode** — lockstep, rollback, tick synchronisation, prediction.
- **Discovery, curation and browsing surfaces.**
- **Custom character geometry as the default.**
- **Moderation and community management at scale.**

---

## 9. The planning phase is the game

**Nothing happens during a wave** that was not decided before it, so **every axis of skill is collected in one
phase** where the comparison games spread it across two. The build phase is the entire game and is budgeted like
one. **Orders fire during a wave, but they are given before it**: a defense places up to two orders a round, each
an area effect at a hex on a tick of the fight — a slow, an armour strip or a flat strike — and a sender may hold
any wave slot back up to a minute, both free. No input reaches a wave once it starts; what the watched wave adds is
the moment a player placed and is waiting for ([ADR-0089](adr/0089-a-defense-gives-timed-orders-and-a-sender-holds-slots-back.md)).
An order is placed on a hex and timed on a strip in seconds, helped only by when an unhindered creep of each kind
would walk onto that hex; when it fires the watched wave counts it down, holds at 1× and draws it from its tick
([ADR-0090](adr/0090-orders-are-placed-on-a-board-and-a-timeline-and-drawn-by-their-tick.md)); the words, layout
and looks are not signed.

**Nothing is forecast, save the one forecast a run can pick.** The `forecast` modifier grants one for the run: it
plays the coming round once for the board and wave as they stand — against the real field solo, against the other
seats' rounds of the previous wave in a lobby — and shows what would get through each way and the health it would
cost ([ADR-0088](adr/0088-the-offer-the-picks-on-screen-and-the-one-forecast.md)). Everything below holds for every
other moment.

- **Mechanism is free, total and always on**: range overlays, costs, interest, the offering, when each slot's
  bodies would reach a hex unhindered, and the
  expression evaluated live for any attacker against any target. **"Damage preview" means one shot, not one
  round.**
- **Outcome is not computed at all.** No preview, no dummy defense, no distribution, no rate. **The offense
  gets nothing** — the defense is engineering, the offense is judgement.
- **The retrospective is where the simulator lives**: free, unlimited and exact against the real field.
  Re-running a finished match with one purchase changed is 2.75 ms. Reward **both the best achieved and the
  average**; place players against a **histogram, not a leaderboard**; choose the highlights rather than
  recording them.

**A puzzle is solved by retrying, and that does not contradict any of this.** A puzzle is one round with
everything fixed but the answer — hold a known wave for the least gold, or break a known defense for the most leak
cost — scored against a par and placed on a histogram of everyone's verified solutions; there is a daily, made
from the date. The player may play it again as often as they like, because its opponent is fixed and known: the
output is stable and computable, and computing it is the puzzle. A run's field is drawn from a pool nobody has
seen, so there is nothing to retry against ([ADR-0091](adr/0091-a-puzzle-is-one-round-with-everything-fixed-but-the-answer.md)).
Puzzles are their own entry in the main menu, every one open; retrying puts the board just tried back up at once,
and a player's best answer goes into the lobby folder, so friends who share a folder share the histogram
([ADR-0092](adr/0092-a-puzzle-is-played-as-a-run-of-one-round-with-a-result-panel.md)).

Two constraints:

- **The price is charged on data, never on compute.** Anything the client holds the data for, a third-party
  calculator computes for free. What the server withholds is **the pool**.
- **Roughness comes from unknown inputs, never fuzzed arithmetic.** A paid predictor sells **information**,
  never precision.

**A simulation that answers everything deletes the game.** The antidote is structural: your wave is measured
against many defenses, so the honest answer is a distribution rather than a number. **Uncertainty comes from
the breadth of the field, not from hidden state or dice.**
