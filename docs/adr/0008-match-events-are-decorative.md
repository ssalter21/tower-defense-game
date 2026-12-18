# Match events are purely decorative

Every event on `IMatchEvents` exists for something to react to visually. No event carries simulation state, and dropping every one of them changes nothing about how a match resolves.

Events are delivered only if someone subscribed, so a re-simulation that passes no sink discards them by construction (ADR-0006).

> **Amended by [#328](https://github.com/ssalter21/tower-defense-game/issues/328), 14 December 2026: an effect
> survives a seek, because a seek replays the window an effect can live in.** An effect's look is a function
> of its age in ticks ([ADR-0019](0019-the-view-has-no-clock.md)), so the effects alive at tick *T* are
> exactly the events of the ticks just before it. `MatchView.RunFromTheBeginningTo(tick)` advances with no
> sink to `tick − Decorations.Memory` (`VfxTuning.DecorationMemory`, 48 ticks), then steps the last 48 ticks
> with the decorations listening, positioning each event off the settled snapshot of its tick rather than off
> anything drawn ([ADR-0007](0007-snapshot-is-the-only-view-input.md)). So the effects on screen after a seek
> to *T* are the effects on screen when the match is played forward to *T*, and nothing older than the window
> is redrawn. The events are still decorative — dropping them still changes nothing about how a match
> resolves — and the rule below is untouched; what moved is that a seek now listens to 48 of the ticks it
> re-runs instead of none. `TowerScoreTests.AnEffectDrawnAfterASeekIsTheEffectDrawnPlayingForward`, and the
> seek tests in `MatchViewTests` and `PlaybackTests`, assert the equality against a forward-played reference.
> An effect authored to live longer than the window would be drawn playing forward and missing after a seek;
> the window is the number to move. [ADR-0068](0068-an-animation-is-a-score-sampled-by-tick-and-the-release-frame-is-the-shot.md)
> is the work that needed it.

**A parameter is an entity id, a count, or an enum member off the emitter's row.** Nothing else, and the shape
is asserted by reflection in `MatchTests` rather than left to the doc comment. The rule refuses anything an
effect could be built out of and hold on to — a position, a handle, a reference with a lifetime — so a `Hex`, a
`Fix64` and a `Bubble` are all refused, and it is exactly the `Bubble` case that shows why the enum is
admitted rather than tolerated: an enum member is a value with no identity and nothing behind it, where the
struct it came off would carry a radius, a period and a duration a listener could start aging on its own.

The enum was let in for `bubblePayload` when [#253](https://github.com/ssalter21/tower-defense-game/issues/253)
added the two events a bubble going off emits. An `int` would have kept the older, tighter assertion and cost
the caller a cast back into the type it came from, which is the smuggling this rule exists to make visible
rather than the discipline it exists to enforce.

## Consequences

Two of the events exist only so a landmark table can be derived from a run. That is a reporting need rather than a simulation one, which is why they are events rather than fields on the snapshot.

Two more say a bubble went off — a blast where a shot resolved, an aura where its period came round — and name
the entity it was centred on rather than the place. A listener resolves the position out of the snapshot it is
already drawing, which is [ADR-0007](0007-snapshot-is-the-only-view-input.md) holding: an event that carried
the centre as a coordinate would be a second opinion about where something is, and the two could disagree.
