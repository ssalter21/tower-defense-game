# 0089 — A defense gives timed orders, and a sender holds wave slots back

**The aim is Sam's. Every name, number and rule below was picked unattended and awaits him.** On 18 December
2026 he approved timed orders and a release delay per wave slot (as Mechabellum's abilities, placed before the
round and firing at a set time, so the watched wave has moments a player is waiting for) and said *"make
assumptions for the rest and build. I will adjust if needed later."*

This is the simulation, the records, the content and `simcli`. The build-phase timeline and the drawing are the
client's, built on what is exposed here. Nothing is given during a wave: an order is placed in the build phase
and fires by itself.

## The table

`content/orders.txt` is read by `OrderTable.Parse` through `DataText`. A `layout 1` row comes first; then one row
per order, ids ascending strictly from one, labels lowercase:

```
effect  id  label  radius  stat  percent  duration     stat: speed | armour
strike  id  label  radius  damage
```

The radius is in thousandths of a hex, 0 to 5000, measured as a bubble's is (`Reach.Encloses`, height included),
and the named hex is always reached, so a radius of 0 is that hex alone. An **effect** is a timed modifier on
enemy bodies — a percentage from −100 to −1 and a duration from 1 to 1800 ticks — landed through `Effects` exactly
as a tower's bubble lands one: strongest wins, the timer refreshed, a slow never below the 10% speed floor, and a
row whose `immune` column says `slow` not slowed. A **strike** is a flat amount, 1 to 100000: **no dice**, so an
order draws nothing from the match's one stream and the single-stream guarantee is untouched. It spends a shield
first and then goes to health **untouched by armour and the attack matrix** — a flat number that armour divided
would be a number nobody could read off the row, and it keeps the strip and the strike independent. A body that
changes row on damage changes on a strike as on any hit.

## The three rows

| Id | Label | Row |
|---|---|---|
| 1 | `slow` | −50% speed for 300 ticks (10 s), radius 2 hexes |
| 2 | `strip` | −50% armour for 300 ticks (10 s), radius 2 hexes |
| 3 | `strike` | 1000 damage, radius 1 hex |

Sized so one well-timed order is worth about a round's interest or a cheap tower's work, not a wave clear. A
Minion has 1550 health, walks 28 thousandths of a hex a tick and stands 1.26 hexes behind the next in its column,
so a strike of radius 1 catches two or three: about 2,400 damage, a Minion and a half, 15 gold of creeps — the
committed run's interest is 6 to 20 gold a round — and a ninth of one Bone Golem (9000). The slow costs each Minion
it catches 4.2 hexes of walking, five seconds longer under every tower covering the next stretch, on about four
bodies. The strip does nothing to a Minion (armour 0) and takes a Black Knight (armour 80) from 1/1.8 to 1/1.4 of
each hit, 29% more damage for ten seconds.

## Limits

**At most two orders a round**, in any mix, free of gold, on **any hex of the board**, road or not, on a tick
**from 0 to 9000** (five minutes; the committed match ends at 5531). Orders are per round and do not persist.
`OrderTable.Placed` refuses, before anything moves and before a stored stream's first round: three or more, an
unknown id (on content with no table: "the orders are none at all"), a hex off the map, a tick past 9000, and
ticks out of order. `BuildPhase.Ordering` inserts in tick order, two on one tick in the order given, so a phase
the client builds is always in the order a record stores.

## When an order fires

[ADR-0002](0002-tick-order-is-part-of-the-rules.md)'s order gains one phase: whatever has run out expires, creeps
move, dying creeps age, projectiles fly and land, towers act, auras pulse, **orders fire**, the dead are cleared
away, the tick advances, raises raise and the wave releases. An order given for tick *t* fires in the tick the
match is on *t*, after the towers and auras, so its effect, like an aura's, is in force for *t+1* through
*t+duration*. It reaches walking bodies whose route cell is in its area, in ascending id. An order whose tick comes
after the match has ended never fires.

An order rides on **the defense**: `TowerLayout.Orders` and `Giving(orders)`, so it fires in every match that
defense defends — the run's own field, a forecast, the pool, a lobby, a stored round replayed — and anything that
rebuilds a match from its map, rules, layout, wave and seed rebuilds its orders.

## Credit and events

`Match.DamageByOrder`, `KillsByOrder` and `EffectsByOrder` tally each order beside the per-tower counters and
outside the state hash; `RoundReview.Orders` sums them over a round's matches as `OrderTally` (type, cell, tick,
damage, kills, bodies affected). A kill by an order pays its bounty as a tower's does. `IMatchEvents.OrderFired(id,
column, row, tick, radius)` announces each firing and is decorative (ADR-0008): it carries no entity because an
order is not one, and the hex is integers like every other argument.

## The release delay

A slot may be held back **0 to 1800 ticks** (60 s), free. It moves that slot's first release, and only that slot's;
the slots behind it keep their places, so a held-back slot can release behind a later one or beside it. The delay
lands in the order's `TickOffset`, so **a stored wave needs no new field**, and the composed wave is held **in
release order** (ascending tick, then type) — the order a wave record stores — so a wave's order index is not its
slot index once a delay is set. `BuildPhase.FirstReleaseOf(slot)` says when a slot starts. The termination proof
already counts the offset: with the longest delay, every walking row of the roster still ends its match inside the
ceiling, which a test asserts.

## Records

The command stream (format 5) and the stored round (format 1) already carry orders and delays
([ADR-0084](0084-the-command-stream-carries-merges-picks-orders-and-delays.md)); they now play. A stored round
writes the orders its defense gave and `RoundRecord.ToOrders(types, map)` reads them back onto the defense,
refusing as a record one the content or the map cannot give. **The order table folds into the unit table's content
hash** through `UnitTypeTable.WithOrders`, only where a run is built, exactly as the modifier table does, so
`tools/run-headless-match.ps1 -Regenerate` rewrote `content/run.commands` and the stamp line of
`content/run-outcome.txt` and nothing else: `match.replay`, the trace, the landmarks and every defense golden kept
their bytes. A command stream or stored round recorded under the run content before this table no longer passes the content stamp, as with the modifier table.

**The simulation version stays at 16.** A match with no order and no delay runs every phase it ran before and
nothing else, so every record an earlier build could have written replays identically, and a record carrying an
order or a delay could not have been played by an earlier build at all.

## The arrival query

The mechanism half of vision section 9: pure arithmetic, no match run. `Arrival.TickReaching(map, row, release,
column, row)` is the first tick on which an order would find an unhindered body of that row, released on that
tick, on that road hex (`Arrival.OffTheRoad` for a hex not on the road); `Arrival.OfSlots(map, phase, typesInForce, column, row)`
gives each filled slot of a build phase its first and last body (`SlotArrival`, `Index` the slot's), which is what
a timeline wants because a delay reorders the composed wave; `Arrival.OnHex(map, wave, column, row)` gives the
same per order of a composed wave (`Index` the order's). Pass the rows in force (`run.TypesInForce`).

## The surface

`OrderTable` (`Rows`, `ById`, `TryById`, `Placed`, `MostARound`, `LatestTick`, `ToText`), `OrderType`,
`PlacedOrder`; `UnitTypeTable.Orders` and `WithOrders`; `BuildPhase.Ordering`, `WithoutOrder`, `Delaying`,
`FirstReleaseOf` and `LongestDelay`; `Build.Layout`; `TowerLayout.Orders`, `GivenOrders` and `Giving`;
`Match.DamageByOrder`, `KillsByOrder`, `EffectsByOrder`; `RoundReview.Orders`; `IMatchEvents.OrderFired`;
`Arrival` (`TickReaching`, `OfSlots`, `OnHex`, `RouteIndexOf`), `SlotArrival`. `simcli orders --orders <file>` prints the table and the limits, and `order` and `delay`
script rows record and replay. The bot gives no orders and holds nothing back.
