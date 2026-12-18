# 0090 — Orders are placed on a board and a timeline, and drawn by their tick when they fire

**The aim is Sam's. Every word, layout, range and look below was picked unattended and awaits him.** On 18 December
2026 he approved timed orders and slot holds and said *"make assumptions for the rest and build. I will adjust if
needed later."* [ADR-0089](0089-a-defense-gives-timed-orders-and-a-sender-holds-slots-back.md) is the simulation;
this is the client: placing orders and holds in the build phase, and drawing orders when they fire.

## Names and lines

An order is named the way a unit and a pick are: its label title-cased (`RosterNames.Of`), so **Slow**, **Strip**
and **Strike**. Its line is composed from its own row by `OrderWords.Line`, so a changed number changes the line:
*Creeps within 2 hexes move 50% slower for 10 s*, *Creeps within 2 hexes lose 50% armour for 10 s*, *1000 damage
to creeps within 1 hex*. Each has a colour used everywhere it appears — chip swatch, pin, timeline marker, ground
area and effect: Slow ice blue `#6EC6FF`, Strip amber `#F0A040`, Strike red `#FF5A4A`. Time is shown as minutes
and seconds (`0:24`, `0:24.5` off a whole second); ticks are shown nowhere.

## Placing an order

`OrdersChrome` lives in the header's document, as `PicksChrome` does, so its clicks stay off the board. It sits in
the middle band, between the picks column and the forecast column, anchored above the wave tray and at most 800
wide. Its resting state is two lines: the caption *ORDERS 0 OF 2 PLACED* with a hint, and the three chips (swatch,
name, line). It grows **upward** only, so the chips never move: the timeline appears once an order is placed or
being aimed, and the walking-time table above it once a hex is chosen. While the hex wheel is open the band is
hidden, so the two never overlap.

Choosing a chip **aims** that order (`ComposedRound.Aim`); the board then draws the order's area on the ground under
the pointer, in the existing ground-mark style (`ReachMarks.FindArea`, the same `Reach.Encloses` test the simulation
fires by, the named hex always included), and a click places it. Right-click or choosing the chip again cancels.
A placed order shows as a **pin** — a screen-space badge at its hex reading *Slow 0:24* — and its area stays on the
ground, faint, strong for the selected one (`OrderPins`). A third order is refused: the chips disable and the hint
reads *Two orders a round. Remove one to place another.*, and the simulation refuses it too.

**The first time an order is given is the walking time** of the creep kind the timing help is on, at that hex,
released at 0:00 with nothing slowing it; off the road it is 0:10. This is a starting point, not advice.

The **timeline** runs 0:00 to 5:00 with a notch every 30 seconds and a label every minute. Each placed order is a
round marker in its colour with its initial; the selected one is larger and outlined. Drag a marker (or the track)
to set its time in whole seconds, or step it by −5 s, −1 s, +1 s, +5 s; a default or *On arrival* time is the exact
walking time, so it can fall between seconds (`0:24.5`) until it is dragged. *Move* re-aims the selected order to a new
hex keeping its time; *Remove* takes it back. Every change goes through `ComposedRound` — `Order`, `Retime`,
`Reposition`, `Unorder` — which resolves the candidate phase exactly as every other build verb does
(`BuildPhase.Ordering`, `WithoutOrder`), so what the round commits, the forecast plays and a record stores are the
same phase. There is no undo stack in the build phase; these are ordinary verbs on the composed round.

## Timing help is mechanism

With a hex chosen (the aimed hex, or the selected order's), the timeline draws a teal line at the moment an
unhindered body of the chosen creep kind, released at 0:00, reaches that hex, labelled *Minion arrives 0:24.5*,
and *On arrival* sets the selected order to it. Above it, *WALKING TIME TO THIS HEX — Released at 0:00, nothing
slowing it* lists every creep kind the roster can send, time first; a click on one makes it the kind the line
follows. The kind defaults to the creep last pointed at in the wave tray (`ComposedRound.Against`, as *Hit on* does),
then the roster's first. Every figure is `Arrival.TickReaching` on the rows in force; no match is run. Nothing here
says what will be there: the attacking wave is the field's or another seat's, unknown when composing.

## Holds

Each wave-tray box gains a second stepper: *No hold* / *Hold 15 s*, −/+ in 5-second steps from 0 to 60
(`BuildPhase.Delaying`). The gold corner badge, which numbered the box's position, now numbers its **release
order**; a new corner badge reads the slot's **first release** (`0:00`, teal when held). Changing a box's count or
creep keeps its hold. Pointing at any road hex shows *Your wave here:* with each of the player's own slots' first
and last body there (`Arrival.OfSlots`), at the top of the band; pointing anywhere else shows nothing.

## Watching an order fire

`OrderMarks`, owned by the match view, is a pure function of the displayed time (`Previous.Tick + alpha`) and the
defense's `TowerLayout.Orders`, so a seek draws exactly what playing forward would — the event is not needed to
draw anything. For the last **3 seconds** before an order fires, a thin rim at its area's edge pulses on each
second and a ring closes from the rim to the hex. When it fires, a shape per kind, all generated geometry lying on
the ground and placed by age, nothing facing the camera:

| Order | Shape | Life | Stand-in for |
|---|---|---|---|
| Slow | a wave ring sweeping out to the rim, frost spikes rising inside it | 36 ticks | real frost VFX |
| Strip | a broken ring turning and widening, shards scattering | 36 ticks | real shatter VFX |
| Strike | a bright flash disc and a burst of bars to the rim | 24 ticks | real explosion VFX |

All six pieces are the project's existing generated meshes (`VfxMeshes.Ring`, `Spikes`, `Shards`,
`EffectMeshes.BrokenRing`, `Burst`) re-tinted, so **all three are stand-ins**. The area drawn is the order's radius
plus half a hex. An order whose tick falls after its match ended is not drawn.

`IMatchEvents.OrderFired` plays a sound through the match's sound bus, never during a seek's replay: Slow plays
*Shimmer*, Strip *ArcaneHit*, Strike *Explosion* — existing recipes, stand-ins; no new sound was added because a
new `Sound` value would re-seed every sound after it.

The watch plan treats an order as a moment of interest: from its countdown to a second after it fires, auto speed
is held at 1×, and the auto camera cuts to its hex where that hex is on the road. The scrub bar carries a teal mark
at each order's tick.

## After the round

The score sheet gains **Your orders** under *Your wave*: per order its name, *Fired at*, *Caught* (bodies the order
slowed or stripped, `OrderTally.Effects`; a dash for a strike, because the simulation counts a body an effect
lands on and not one a strike hits), *Damage* and *Kills*, from `RoundReview.Orders`, summed over every defense as the other sections are;
*No orders were given this wave* when there were none.

## The forecast

The forecast plays `ComposedRound.Phase`, which carries the orders, so it already includes them; a PlayMode test
gives two orders and checks the forecast equals the round then played.
