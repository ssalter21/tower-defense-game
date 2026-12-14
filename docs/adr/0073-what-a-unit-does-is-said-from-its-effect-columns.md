# 0073 — What a unit does is said from its effect columns, and a replay keeps its own place

**Decided.** The line a tower, an upgrade or a creep's card carries to say what it does beyond damage —
*Magically slows nearby enemies*, *Enhances the attack speed of nearby allied towers*, *Raises a Minion as it
walks* — is composed by [`EffectWords`](../../client/Assets/View/EffectWords.cs) from the columns that make the
row do it: the target count, the bubble's payload, sign, origin, reach and who it affects, and `raises` and
`becomes`. A row none of those is set on gets no line. Made unattended on 14 December 2026 from Sam's wave 1
playtest asks, awaiting the owner, and every word of it is marked unsigned on the card it appears on.

- **Derived and not authored, for the reason names are.** [`RosterNames`](../../client/Assets/View/RosterNames.cs)
  derives a name from the label so that no second roster can drift from the first; a per-unit sentence typed
  here would be a second description of the row, free to say "slows" of a row whose magnitude was flipped. A
  line read off the columns changes when the number does, and a test holds that every row with an effect
  column set has a line and no other row does.
- **Not in `content/`.** A new column or a sentence beside each row in `content/units.txt` would re-date every
  picture drawn from it ([`_rendered-from.ps1`](../../tools/_rendered-from.ps1)), and the words are a
  placeholder. They live in the client, beside the names.
- **Vague on purpose.** The line says which way and to whom, never how much: the card's figures and the
  simulation hold the numbers, and Sam asked for a hint rather than a second stat block.

**A replay keeps its place.** After a wave the Defence and Offence tabs (and, in a lobby, each opponent) each keep
the tick, pause and speed they were left on. [`RunLoop`](../../client/Assets/View/RunLoop.cs) writes a
[`PlaybackMark`](../../client/Assets/View/PlaybackController.cs) when a tab is left and hands it back when the tab
is opened again, and the mark is forgotten when the next wave resolves. The match itself is still rebuilt and
re-simulated to that tick on every switch, as [0026](0026-seeking-re-simulates-rather-than-caching.md) has it:
what is remembered is three numbers, not a match.

**What it costs.** The sentences are a grammar rather than prose, so a future effect the grammar does not know
reads as nothing until the grammar learns it, and the wording of every line waits on Sam. Remembering a place
means a switch re-simulates up to the remembered tick, which is the cost a seek already has.
