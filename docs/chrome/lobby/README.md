# The lobby

Six sheets of the lobby's screens at 1600×900, the size the built player runs at: the wait at the barrier,
the results bar's choice of opponent, and the score sheet after a wave. Issues
[#318](https://github.com/ssalter21/tower-defense-game/issues/318) and
[#322](https://github.com/ssalter21/tower-defense-game/issues/322) built them; the words are signed at
[#319](https://github.com/ssalter21/tower-defense-game/issues/319).

```powershell
./tools/capture-lobby.ps1
```

The script fills `td-lobby-capture` under the temporary directory with five of `tools/seed-lobby.ps1`'s bots
over two stages, then each shot copies some of them into a scratch folder and plays the capture's own player,
*ana*, into it with the scripted player, through the loop's own commit and the barrier. **Every word on these
screens is a placeholder**, and each screen says so in amber.

| sheet | what it shows |
|---|---|
| `wait-joining.png` | Wave 1 with nobody else in the folder: one more player to join. |
| `wait-six.png` | Wave 2 in a lobby of six with two bots' rounds held back: who has finished, and who is still building, by name. |
| `watch-six.png` | Wave 2 being watched in a lobby of six: Defence and Offence as before, and *Against* picks which opponent. |
| `score-six.png` | The score sheet after wave 2 in a lobby of six. |
| `score-two.png` | The same in a lobby of two. |
| `score-six-long-name.png` | The same with the capture's player named as long as a name can be: the lobby keeps 24 characters and the column ends what is left in an ellipsis. |

## What the score sheet says, and what it does not

- **One card per metric, one bar per player, mine lit** in amber with *(you)* beside the name. Bars are in name
  order and never sorted; no position, rank or total is shown, because positions are never added up
  (ADR-0035) and a rank is a sort the metric does not ask for.
- **Each card says which way is good**: *Higher is better* or *Lower is better*. Leak cost taken is the one that
  reads lower.
- **This wave** is the round's two metrics; **the run so far** adds health remaining. At the end of a lobby run
  the sheet shows **the whole run** under the run's ending.
- **A bar's length is its value against the largest in the card**, so a card is read by comparing lengths, and
  the number is beside every bar.
- **Solo play has no sheet.** Its end-of-run card already states the run's own numbers, and a solo run has no
  lobby to place them in; the canned field it fights is not people.
