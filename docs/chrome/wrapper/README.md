# The wrapper

Four sheets of the wrapper at 1600×900, the size the built player runs at: the main menu the build opens on,
the settings screen, the same menu brought up mid-run, and a run played to its end with the way back to the menu. Issue
[#317](https://github.com/ssalter21/tower-defense-game/issues/317) built them so the words and the settings can
be signed from a picture rather than from a description; the sitting that signs them is
[#319](https://github.com/ssalter21/tower-defense-game/issues/319).

```powershell
./tools/capture-wrapper.ps1
```

**Every word on these screens is a placeholder.** Each screen says so in amber, naming the words it means.

| sheet | what it shows |
|---|---|
| `menu.png` | What `Match.unity` opens on: play solo, play in a lobby, settings and quit over the idle board. The lobby button is greyed, with the reason under it, until the settings hold a name and a folder that exists. No run has started, and the one match root is the board behind (ADR-0029). |
| `settings.png` | The settings screen, opened from the menu. Each setting carries a line saying whether the client honours it and what shipping it still costs. |
| `pause.png` | Escape at a solo run's first build phase: the menu with Resume in place of Play solo and without the lobby button, over the run. |
| `over.png` | A run the scripted player played to its end: what it came to, and the header's one button offering the way back to the menu. |

## The settings shown, and the ones that are not

- **The three lobby settings are saved in a settings file**, `settings.txt` in the player's data folder, or the
  file named by `-settings <path>` on the command line so two copies on one machine keep two players apart. The
  format is `Sim.LobbySettings` (ADR-0067); a line the build does not know is kept as written. The file is
  written when the screen is closed.
- **Player name** is what a lobby files this player's rounds under. The line under it says the name as the
  folder spells it, or, in amber, why it cannot be used.
- **Lobby folder** is the lobby: every player's rounds are written there. A solo run also takes its opponents
  from the folder's `pool/` and writes its rounds and its script there; with no folder set, a solo run uses the
  player's own data folder, where a run wrote before.
- **Lobby size** is how many players the first wave waits for, two to eight. Everyone in a lobby should pick the
  same number, because the barrier at stage 1 is a count (ADR-0067) and nothing exchanges it.
- **Display** (full screen or windowed) and **resolution** are honoured the moment they change.
- **Volume is not shown.** The game makes no sound, so a slider would honour nothing.

Escape during a run brings the menu back with Resume in place of Play solo and without the lobby button, so Settings and Quit are reachable mid-run; the board takes no clicks while the menu or settings is up, and closing settings returns to the menu. A shot with `"state": "pause"` draws that menu: a solo run started from the menu and paused at its first build phase.
