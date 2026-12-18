# 0086 — Three fusion towers, and the wheel that offers them

**The aim is Sam's. Every name, number and look below was picked unattended and awaits him.** On 18 December
2026 he approved fusion towers, two towers combining into one as in Element TD, and said *"make assumptions for
the rest and build. I will adjust if needed later."* [ADR-0085](0085-two-touching-towers-merge-for-a-capstone.md)
is the rule a merge follows. This record is the content it was waiting for and the client's half.

## The three fusions

| id | name | parents | attack | what it does that neither parent does |
|---|---|---|---|---|
| 50 | Snare | Sergeant (15, impact) + Elder (29, pierce) | pierce, the Elder's | Every thorn slows **every enemy within a hex and a half of the one it hits** by 25% for 60 ticks |
| 51 | Volley | Ranger (14, pierce) + Bishop (24, magic) | magic, the Bishop's | Shoots **three** creeps at the Ranger's range and strips 20 armour off each for 90 ticks |
| 52 | Signal Flare | Templar (21, magic) + Artificer (36, impact) | impact, the Artificer's | Each shell makes **the towers within two hexes of where it lands** attack 25% faster for 60 ticks |

- **Each joins two middle rungs from two different lines, and the three cover the three pairings of attack
  types.** A middle rung is the one rung that is neither placed nor a capstone, so a fusion is bought late, out of
  two towers the player already paid for, with the same token a capstone costs.
- **Each is a job and not a bigger number.** The Snare is the only slow that lands on an area around a target;
  the Volley is the only multi-target row that weakens what it hits; the Signal Flare is the only aura carried to
  where the fight is rather than pulsed from where the tower stands. Every one is authored from columns
  `content/units.txt` already has: no column, no layout version.
- **The body is the longer-reaching parent's, and the attack type is picked so each type is carried once.** Each
  fusion stands and shoots as its longer-reaching parent, so the range, cooldown, windup and backswing are that
  parent's. The Snare and the Signal Flare carry that parent's attack type too; the Volley carries the Bishop's
  magic rather than the Ranger's pierce, because two pierce fusions and no magic one would leave a type out.

## The numbers

**A fusion deals the two parents' damage a second together, and its bubble is the capstone's worth.** That is
how a capstone is priced against its middle rung: the same damage, and the job on top
([ADR-0063](0063-a-price-is-derived-from-the-row-and-its-silences-are-named.md)).

| fusion | parents' damage a second | fusion's roll and cooldown | fusion's damage a second | cost by the rule | parents' cost |
|---|---|---|---|---|---|
| Snare | 75×30/11 = 205, + 180×30/36 = 150 → 355 | 350–500 every 36 | 425×30/36 = 354 | 354 / 5 → **71** | 41 + 30 = 71 |
| Volley | 240×30/36 = 200, + 160×30/30 = 160 → 360 | 120–170 every 36, three shots | 145×3×30/36 = 362 | 362 / 5 → **72** | 40 + 32 = 72 |
| Signal Flare | 150×30/24 = 188, + 300×30/60 = 150 → 338 | 560–790 every 60 | 675×30/60 = 337 | 337 / 5 → **68** | 37 + 30 = 67 |

The bubbles: the Snare's −25% speed is the Elder's −15% one step up; the Volley's −20 armour is the Bishop's −15
one step up; the Signal Flare's −25% cooldown is the Blessing's, the Templar's own capstone. The cost column is
what the rule says and is never charged: a merge is a capstone and no gold, and selling the result refunds the
two towers' gold and every capstone in it.

## The looks

**One parent's body in a recolour that exists, and a prop or weapon from the other parent**, under
[the roster's art](../roster-art.md) rule that a rung is told apart by what it wears, holds or stands beside.
Every model and texture was already committed under `client/Assets/Art/Kaykit/`.

- **Snare** — `Druid`, `druid_texture_alt_B`, the druid staff and the Sergeant's `shield_square` in the off hand.
- **Volley** — `Ranger`, `ranger_texture_alt_A`, the bow, the Bishop's `Cleric_Mace` where the Ranger carries his
  quiver, and the `Cleric_Font` on the next tile.
- **Signal Flare** — `Engineer`, `engineer_texture_alt_B`, the Templar's `paladin_hammer` where the Artificer holds
  his wrench, and the turret beside at the Artificer's size. A `paladin_shield` in the off hand was tried first and
  does not read from the board's camera.

Each reuses its body parent's animation score and shot: the Elder's thorn, the Ranger's arrow, the Artificer's
lobbed cannonball. Portraits are baked like every other row's.

## The client

- **The hex wheel on a standing tower offers one wedge per legal merge** with a touching tower
  (`BuildPhase.MergesOn`), priced and marked as a capstone and refused, grey, when none is held. Hovering it shows
  the fusion's readout card with a line naming the partner and saying the partner's hex is freed, and outlines the
  partner hex in the capstone violet beside the chosen hex in gold. Choosing it sends `BuildAction.Merge` through
  the round the other build actions go through.
- **The wheel never offers a fusion to place**: the palette leaves out every row a merge produces.
- **A middle rung that has a fusion says so in one line**, on the readout card of the wedge that buys it and on the
  card a standing tower shows, so the option is known before two towers touch.
- **The "Last wave" card of a tower merged this round adds up both halves' last wave**; the score sheet and the
  damage meter already read a merged tower per round
  ([ADR-0085](0085-two-touching-towers-merge-for-a-capstone.md)).
- **The board drops the body of a placement that no longer exists**, which a merge's freed hex is and which a sale
  already was.
- **A target-centred bubble with a reach reads "around its target"** on the card, which also corrects the
  Unravel's line.
- **The merge plays the capstone cue.** No new effect is drawn for the moment of merging.

## Not done

- **The landing of the Snare's and the Signal Flare's area is drawn as the Mortar's burst**, because the blast
  shapes are chosen by payload and neither speed nor cooldown has one of its own.
- **The bot never merges**, as ADR-0085 says, and a fusion is outside every line, so the `Completeness` walk and
  `TheNineLines` are unchanged.
- **The committed pictures are not re-captured.** The two content files' bytes changed, which re-dates every
  picture stamped against them; one re-capture is scheduled after the last of the seven stages.
