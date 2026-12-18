# Architecture decision records

Decisions that are hard to reverse, surprising without context, and the result of a real trade-off. Each one is short: what was decided, and what it costs.

These were extracted from the source comments when the project moved to a comment convention that describes what the code does rather than why it is that way. The reasoning lives here now; the code says what it does.

## Simulation core

| # | Decision |
|---|---|
| [0001](0001-fixed-point-arithmetic.md) | Fixed-point arithmetic, truncating toward zero, overflowing loudly |
| [0002](0002-tick-order-is-part-of-the-rules.md) | The order of work inside a tick is part of the rules |
| [0003](0003-dice-rolled-once-per-shot.md) | The dice are rolled exactly once per shot |
| [0004](0004-rolling-state-hash-always-on.md) | The rolling state hash is always on, and folds per tick |
| [0005](0005-one-match-surface-no-modes.md) | One match surface, every scenario — no modes, flags or branches |
| [0025](0025-invariants-are-unconditional-throws.md) | Every invariant is an unconditional throw |
| [0033](0033-one-fused-damage-expression-and-a-named-pipeline.md) | One fused damage expression, evaluated once, behind a named pipeline |
| [0034](0034-run-level-draws-are-derived-positions.md) | Run-level draws come from derived positions; the match keeps its one stream |
| [0035](0035-a-runs-outcome-is-a-vector-and-health-is-a-clock.md) | A run's outcome is a vector, and health is a clock denominated in gold |
| [0036](0036-the-anchor-schedule-is-a-shape-and-a-filling.md) | The anchor schedule is a shape and a filling, and the loader holds its constraints — **superseded by #179** |
| [0037](0037-the-offering-is-public-because-it-is-derived.md) | The offering is public because it is derived, and a build phase is validated once — **superseded by #179** |
| [0038](0038-a-shot-resolves-where-it-lands.md) | A shot resolves where it lands, and the ruleset is a match's argument |
| [0042](0042-the-field-is-measured-off-the-pool.md) | The distribution the bands are read off is measured from the pool, and a walk folds a ceiling — **largely superseded by #209: the bands are gone and nothing prices off the field, so whether the measurement is kept at all is an [open question](../open-questions.md), which #208 waits on** |
| [0052](0052-a-creep-is-bought-once-and-the-phase-is-charged-the-increase.md) | A creep is bought once, a phase names its whole wave, and the purse is charged the increase |
| [0054](0054-height-is-a-relationship-and-a-radius-is-a-sphere.md) | Height is a relationship, a radius is a sphere, and a floor is under both |
| [0056](0056-an-effect-is-a-stat-a-magnitude-and-a-duration.md) | An effect is a stat, a magnitude and a duration, and a creep never drops below a tenth of its speed |
| [0059](0059-a-creep-becomes-another-row-mid-lane.md) | A creep becomes another row mid-lane, ahead of the damage that triggered it |
| [0060](0060-a-creep-raises-a-creep-and-the-board-is-what-caps-it.md) | A creep raises a creep, and the board is what caps it |
| [0061](0061-a-kill-pays-the-defender.md) | A kill pays the defender, and the band that measures leaks cannot see it |
| [0062](0062-a-capstone-costs-a-token.md) | A capstone costs a token, and the count is derived rather than stored |
| [0063](0063-a-price-is-derived-from-the-row-and-its-silences-are-named.md) | A price is derived from the row, and its silences are named |
| [0075](0075-every-tower-line-has-a-job-before-its-capstone.md) | Every tower line has a job before its capstone, and two creep columns say what a defense may do to a body — **taken on the owner's instruction of 14 December 2026, values unattended and awaiting the owner** |
| [0080](0080-a-wounded-leak-costs-its-remaining-share.md) | A leaked creep costs its price scaled by the health it has left — **the rule is Sam's, 15 December 2026; its details are unattended and await him** |
| [0081](0081-a-generated-road-climbs-only-where-a-ramp-can-stand.md) | A generated road climbs only where a ramp can stand, and the ground beside it lies level — **the aim is Sam's, 16 December 2026; the rules are unattended and await him** |
| [0082](0082-the-build-phase-shows-what-a-choice-did-and-what-it-is-worth.md) | The build phase shows what a choice did and what a choice is worth — **the aim is Sam's, 18 December 2026; every detail is unattended and awaits him** |
| [0083](0083-a-wave-is-watched-through-a-directors-clock-and-camera.md) | A wave is watched through a director's clock and camera — **the aim is Sam's, 18 December 2026; every detail is unattended and awaits him** |
| [0084](0084-the-command-stream-carries-merges-picks-orders-and-delays.md) | The command stream carries merges, picks, orders and delays, and the stored round its picks and orders — **the aim is Sam's, 18 December 2026; every detail is unattended and awaits him** |
| [0085](0085-two-touching-towers-merge-for-a-capstone.md) | Two touching towers merge into one for a capstone — **the aim is Sam's, 18 December 2026; every detail is unattended and awaits him** |
| [0086](0086-three-fusion-towers.md) | Three fusion towers, and the wheel that offers them — **the aim is Sam's, 18 December 2026; every name, number and look is unattended and awaits him** |
| [0087](0087-a-run-picks-modifiers-from-a-public-offer.md) | A run picks modifiers from a public offer of three, and each side of a match is read under its own picks — **the aim is Sam's, 18 December 2026; every name, number and rule is unattended and awaits him** |
| [0088](0088-the-offer-the-picks-on-screen-and-the-one-forecast.md) | The offer is three cards beside the board, every figure is read under the player's picks, and the forecast plays the coming round once — **the aim is Sam's, 18 December 2026; every word, layout and look is unattended and awaits him** |
| [0089](0089-a-defense-gives-timed-orders-and-a-sender-holds-slots-back.md) | A defense gives timed orders that fire at a tick of the fight, and a sender holds wave slots back — **the aim is Sam's, 18 December 2026; every name, number and rule is unattended and awaits him** |
| [0090](0090-orders-are-placed-on-a-board-and-a-timeline-and-drawn-by-their-tick.md) | Orders are placed on a hex and a timeline with walking-time help, slots are held from the wave tray, and a firing order is drawn by its tick — **the aim is Sam's, 18 December 2026; every word, layout, range and look is unattended and awaits him** |
| [0091](0091-a-puzzle-is-one-round-with-everything-fixed-but-the-answer.md) | A puzzle is one round with everything fixed but the answer: a hold or a break, a setup written as a build phase, a par and a bronze line, solutions re-verified from a shared folder, a generator that proves what it emits, and a daily from the date — **the aim is Sam's, 18 December 2026; every name, number and rule is unattended and awaits him** |
| [0092](0092-a-puzzle-is-played-as-a-run-of-one-round-with-a-result-panel.md) | A puzzle is played as a run of one round, with a result panel: Puzzles in the main menu, a list with every puzzle open and moved content skipped, a hold's incoming wave shown read-only and a break's defense on the board, a goal banner, try and watch, a panel with a marked bar, what got through and a histogram, Retry, Reset and the par answer, answers in the lobby folder and the daily cached there — **the aim is Sam's, 18 December 2026; every word, layout and look is unattended and awaits him** |
| [0079](0079-every-run-draws-its-own-board.md) | Every run from the menu draws its own board, a bonus ring stands clear of its slope, and the wheel marks the road a hill hides — **taken on the owner's instruction of 15 December 2026, every choice unattended and awaiting the owner** |
| [0078](0078-the-client-plays-a-generated-board.md) | The client plays a generated board, and shows the ground, the bonus hexes, sight and selling — **taken on the owner's instruction of 15 December 2026, every choice unattended and awaiting the owner; amended by [0079](0079-every-run-draws-its-own-board.md): a fresh seed every run** |
| [0077](0077-the-ground-decides-where-a-tower-stands-and-what-it-sees.md) | The ground decides where a tower stands and what it sees, a tower sells for what it cost, and a game is played on a map drawn from its seed — **taken on the owner's instruction of 15 December 2026, values unattended and awaiting the owner** |

## The simulation/view boundary

| # | Decision |
|---|---|
| [0006](0006-snapshot-pulled-not-pushed.md) | The snapshot is pulled, not pushed |
| [0007](0007-snapshot-is-the-only-view-input.md) | The snapshot is the only thing a view may draw game state from |
| [0008](0008-match-events-are-decorative.md) | Match events are purely decorative — **amended by #328: a seek replays the last 48 ticks with the decorations listening, so an effect alive after a seek is the one alive playing forward** |
| [0016](0016-target-references-carry-no-position.md) | A target reference carries no position |
| [0020](0020-hex-orientation-is-a-view-concern.md) | Hex orientation is a view concern |
| [0023](0023-view-constants-are-never-simulation-inputs.md) | No constant in the view is a simulation input |
| [0076](0076-a-rounds-towers-are-scored-after-the-fact.md) | A round's towers are scored after the fact, and the score sheet can look back a wave at a time — **taken on the owner's instruction of 15 December 2026, everything else unattended and awaiting the owner** |

## Records and identity

| # | Decision |
|---|---|
| [0009](0009-three-identity-fields.md) | Three identity fields, owning three non-overlapping things |
| [0010](0010-format-versions-per-record-kind.md) | Format versions are counted per record kind |
| [0011](0011-content-hash-folds-parsed-integers.md) | The content hash folds parsed integers, not file bytes |
| [0012](0012-one-writer-many-readers.md) | One writer, many readers: history lives in the reader |
| [0013](0013-record-reading-is-an-all-or-nothing-gate.md) | Reading a record is all-or-nothing |
| [0014](0014-reading-and-replaying-are-separate-gates.md) | Reading and replaying are separate gates |
| [0015](0015-replay-bundles-are-self-contained.md) | A replay bundle is self-contained, and the seed lives in it |
| [0017](0017-canonical-order-is-asserted-not-restored.md) | Canonical order is asserted at load, never restored |
| [0018](0018-the-simulation-never-touches-the-filesystem.md) | The simulation is handed text and bytes, never paths |
| [0039](0039-the-command-stream-is-the-only-route-into-a-run.md) | The command stream is the only route into a run, and it stamps every table it means anything against — **amended by #191: the slots no longer ascend by type id; position is the release order** — **amended by #206: `MatchAt` names the direction of the pairing it hands back, as a bool; `Side` stays private** |
| [0040](0040-a-run-is-authored-as-text-and-compiled-to-a-record.md) | A run is authored as text and compiled to a record |
| [0043](0043-a-tier-is-its-own-id-and-its-own-row.md) | A tier is its own id and its own row |
| [0044](0044-a-new-unit-is-a-row-never-a-column.md) | A new unit is a row, never a column |
| [0045](0045-the-ladder-is-a-graph-not-a-list.md) | The ladder is a graph, not a list |
| [0046](0046-an-absent-ladder-folds-nothing.md) | An absent ladder folds nothing — **the second clause is overturned by #179; the simulation reads the ladder** |
| [0047](0047-a-bundle-stamps-its-ruleset.md) | A replay bundle stamps its ruleset, and a bundle that names none is retired |
| [0048](0048-a-board-is-not-a-layout.md) | A board is not a layout, and deriving one is a computation — **amended by [0077](0077-the-ground-decides-where-a-tower-stands-and-what-it-sees.md): an action is `place`, `upgrade` or `sell`** |
| [0049](0049-a-placement-identity-is-derived.md) | A placement's identity is derived from the stream, and an action names a cell — **amended by [0077](0077-the-ground-decides-where-a-tower-stands-and-what-it-sees.md): a tower may be sold, and a sold id is never issued again** |
| [0050](0050-a-decision-is-composed-in-a-local-and-proved-before-it-is-written.md) | A decision is composed in a local and proved before it is written — **the verb it was decided about is deleted by #200; the shape stands and is spent at the screen in 0051** |
| [0051](0051-a-round-is-composed-on-screen-and-arrives-as-a-stored-command.md) | A round is composed on screen, and arrives as a stored command — **amended by #206: the watched round is the Offence and Defence Results Screen, two views of one resolved pairing, opening on the defence** |
| [0055](0055-a-sweep-a-blast-and-an-aura-are-one-bubble.md) | A sweep, a blast and an aura are one bubble, and n shots are not one |
| [0067](0067-a-lobby-is-a-shared-folder-and-the-barrier-is-a-count-at-a-stage.md) | A lobby is a shared folder of stored rounds, and the barrier is a count at a stage |

## Drawing the match

| # | Decision |
|---|---|
| [0019](0019-the-view-has-no-clock.md) | The view has no clock, and interpolation is a pure function |
| [0021](0021-two-snapshots-matched-by-id.md) | The view holds two snapshots and matches entities by id |
| [0022](0022-draw-order-by-construction.md) | Draw order is by construction, not by sorting |
| [0024](0024-art-is-serialized-references.md) | Art arrives as serialized references, not a runtime lookup |
| [0026](0026-seeking-re-simulates-rather-than-caching.md) | Seeking re-simulates; there is no snapshot cache — **amended by #328: the last 48 ticks of the re-run are heard** |
| [0028](0028-generated-placeholder-art-marks-the-seam.md) | Placeholder geometry is generated in code, marking the art seam |
| [0029](0029-exactly-one-match-root.md) | Exactly one match root in the scene |
| [0053](0053-the-chrome-loads-one-settings-asset-for-its-text-data.md) | The chrome loads one settings asset, for its text data and nothing else |
| [0064](0064-a-committed-frame-is-documentation-not-an-oracle.md) | A committed frame is documentation, not an oracle |
| [0065](0065-the-ground-is-one-skin-regenerated-from-the-map.md) | The ground is one skin regenerated from the map, and a level reads by a contour — **amended by #348: a level reads by its shade of green, and no line runs between two hexes** |
| [0066](0066-the-match-is-graded-through-one-volume-written-from-code.md) | The match is graded through one volume, written from code and committed as an asset so the build keeps its shaders |
| [0068](0068-an-animation-is-a-score-sampled-by-tick-and-the-release-frame-is-the-shot.md) | An animation is a score sampled by tick, and the release frame is the shot |
| [0069](0069-ambient-scenery-runs-on-the-frame-clock-and-a-capture-pins-it.md) | Ambient scenery runs on the frame clock, and a capture pins it |
| [0070](0070-a-portrait-is-a-baked-render-of-the-unit-at-215-degrees.md) | A portrait is a baked render of the unit at 215 degrees — **taken unattended, awaiting the owner** |
| [0071](0071-the-chrome-is-styled-from-one-csharp-theme.md) | The chrome is styled from one C# theme — **taken unattended, awaiting the owner** |
| [0072](0072-sound-is-synthesised-at-load-and-triggered-by-the-tick.md) | Sound is synthesised at load and triggered by the tick, and a seek is silent — **taken unattended, awaiting the owner** |
| [0073](0073-what-a-unit-does-is-said-from-its-effect-columns.md) | What a unit does is said from its effect columns, and a replay keeps its own place — **taken unattended, awaiting the owner** |

## Reporting

| # | Decision |
|---|---|
| [0027](0027-a-landmark-table-with-a-hole-refuses-to-render.md) | A landmark table with a hole in it refuses to render |
| [0041](0041-the-sweep-computes-rows-and-the-shell-writes-them.md) | The sweep computes rows and the shell writes them, and every rate arrives with its operands — **retired 28 September 2026: the harness is deleted until [its specification](../specs/sweep-harness.md) is written** |
| [0058](0058-a-sweep-row-is-a-creep-against-one-attack-type.md) | A sweep row is a creep against one attack type, and the wall is an axis of the report — **retired 28 September 2026, with the harness and the wall restriction** |
