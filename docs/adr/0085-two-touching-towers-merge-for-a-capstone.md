# 0085 — Two touching towers merge into one for a capstone

**The aim is Sam's. Every detail below was picked unattended and awaits him.** On 18 December 2026 he said the
game *"feels shallow"*, approved merging two towers as one of three new mechanics, and said *"make assumptions
for the rest and build. I will adjust if needed later."* This record is the simulation's half. No merge row and
no merged tower is authored yet: which pairs merge, into what, and what those rows are called are Sam's, and the
client's half follows them.

## The rule

- **A merge joins two of your standing towers on touching hexes into one tower of a new type.** Touching is
  one step apart on the odd-row hex grid the map is written in (`Board.AreAdjacent`).
- **It spends one capstone and no gold**, in the build phase, in the order the phase's actions are written,
  like every other action ([ADR-0062](0062-a-capstone-costs-a-token.md)). A capstone is now spent on a capstone
  edge or a merge.
- **The merged tower stands on the first cell named; the second cell is freed.** Where it stands was legal when
  each source was placed, so the ground is not asked again.
- **The pair is unordered and the result is named.** The ladder says which pairs merge into what; the action
  says which result it wants, so a pair the ladder joins into two rows is a choice and not a guess.
- **A merged tower is never placed outright and never upgraded into.** A row some merge produces is reached by
  merging, as a row some edge targets is reached by climbing. An ordinary or capstone edge *out of* a merged
  row climbs as any edge does; none is authored.
- **Selling a merged tower refunds everything both towers cost**: each one's place price and gold upgrades, every
  capstone either climbed, and the merge's own capstone.

## Identity and the reviews

The merged tower **keeps the first cell's placement id**. The second tower's id is retired and never issued
again, as a sold tower's is. A round's review is worked out from the board that round stood behind, so a round
before the merge still shows both towers under their own ids with what each cost and did, and the round of the
merge and after show one tower under the first id, with both towers' gold and every capstone on it.

A tower's *gold spent* and *capstones spent* in a review are now read off the placement itself, which has
carried both since selling arrived, rather than off a second tally kept in step beside the board. That tally
was indexed by a tower's position on the board and read by its id, which disagree once a tower is sold; a sell
left the wrong figures on every tower placed after it.

## The refusals, in the order they are reached

One cell named twice; a cell with none of your towers on it; two cells that do not touch; a pair and result the
ladder does not name; no capstone in hand. Each names the round, both cells and, where there is one, what
stands on them. A stored stream meets all five before its first round is played.

## Where the merges live, and why

**In `content/upgrades.txt`, as a fourth kind of row:**

```
merge  <first-id>  <second-id>  <result-id>
```

The first id is the smaller of the pair (they may be equal), the result exceeds both, and merge rows ascend
strictly by first, second and result. A merge row needs row layout 2; a layout-1 ladder refuses it.

**The ladder's hash folds the merges only when there are any**, so the committed ladder, which has none, hashes
to exactly what it did, and so does every record stamped with it. The ladder hash is already stamped on every
command stream and folded into the unit table's content hash, so a merge re-authored is a stream refused at the
replay gate with no new header field. A separate `content/merges.txt` would have needed a fourth stamp on the
command stream or a fold into the ladder's anyway, and one more file for the player's streaming copy to keep
in step.

## The surface

- `UpgradeLadder.Merges`, `HasMerge(one, other, result)` and `IsResultOfAMerge(type)`; `MergeEdge`.
- `BuildPhase.MergesOn(board, ladder)` lists every merge the board's touching pairs allow, each pair in both
  orientations, without asking about capstones; `BuildAction.Merge(result, column, row, otherColumn, otherRow)`
  is the action a phase carries; `Board.Merge` is what applies it.
- `simcli ladder` and `tools/show-ladder.ps1` print a `merge` line per row after the edges.

## Not done

`CoverThenUpgradeBot` does not merge. `UpgradeLadder.Completeness` does not walk merges. The hex wheel still
offers a row as a root wherever no edge targets it, so once a merge row is authored it must also leave out
`IsResultOfAMerge` rows.
