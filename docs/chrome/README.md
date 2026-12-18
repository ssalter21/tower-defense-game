# Chrome sheets

Rendered by `tools/capture-ui-previews.ps1`, headless, with the editor closed.

**These are how a layout gets chosen.** Art is never picked from a filename on this project, because "Idle_A"
and "Skeletons_Idle" are the same string to everyone and two different poses to nobody — that is what
[`capture-art-previews.ps1`](../../tools/capture-art-previews.ps1) exists for. A layout has the identical
failure: *the purse goes in the header* and *the purse goes over the wave bar* are two sentences that agree with
each other and two screens that do not. A candidate layout is a scratch class staged into the project for one
run, and what gets put in front of a person is the picture rather than the description.

**They are documentation, not an oracle** — the same call [the match frames](../frames/README.md) make.
Nothing compares a sheet to anything and nothing fails if one changes. What catches broken chrome is
`Tests.PlayMode/ChromeLayoutTests`.

## What is in a sheet

The real chrome over the real board. The playfield is a real `MatchRoot` on the committed map, the run is a
real `RunLoop` holding a real `ComposedRound`, and every price, name and purse on screen is what `content/`
says — a mockup with invented numbers on it is a picture of a game this project does not ship, and the numbers
are most of what a build phase looks like. Every state is reached through the methods the pointer goes
through, so a state the rules would refuse a player is a state a sheet cannot show.

## Running it

```powershell
./tools/capture-ui-previews.ps1 -Spec docs/chrome/spec.json
```

A spec names an output directory, a sheet width, and the shots. An optional `height` beside `width` sets the
sheet's height and with it the aspect; left out, the sheet is 16:9, so `"width": 1280` is 1280x720 and
`"width": 2560` is 2560x1440. [`spec.json`](spec.json) is the one that draws
the committed sheets here:

```json
{
  "outDir": "docs/chrome",
  "width": 1600,
  "shots": [
    { "id": "as-built-offer", "label": "The wheel open on an archer", "state": "build-offer", "place": "Archer" },
    { "id": "chosen-hex-wheel", "label": "The wheel as chosen", "state": "build-wheel" }
  ]
}
```

- **`state`** — `build` (the opening phase), `build-placed` (a tower down, two creeps sent, or as many as `creeps` says and the purse covers), `watch` (the
round played and paused a third of the way through, with the playback bar and the results tabs up), `build-hover` (the
  same, with the cell under the pointer lit through `BuildBoard.Lit`), `build-wheel` (the wheel open on an
  empty hex) or `build-offer` (the wheel open on the placed tower, opened through `BuildInput.Open`).
  `build-hover` spends less on creeps than it could, on purpose: a hex lights only where a click would open a
  wheel, so a state that had spent the last of the gold refuses to hover at all.
- **`place`** — which tower a composed state buys, by its label in `content/units.txt`; `build-wheel` buys it
  before opening on an empty hex. Every one of the nine roots has a rung above it, so any of them can be the
  subject of an upgrade shot; the committed sheet stays on the **archer** so that a candidate layout is
  compared against the same picture. A shot whose wheel does not open is refused rather than written, because
  it would render as an ordinary build phase.
- **`cell`** — where `build-wheel` opens. Empty is the free cell nearest the middle of the screen; `edge` is
  the openable cell nearest the bottom-left corner above the wave bar.
- **`hover`** — the wedge to light as if it were under the pointer, counted from 0. Omitted, none is lit.
- **`wave`** and **`upgrade`** — a later round, reached by playing the ones before it, and a path of rungs the
  placed tower is climbed through. See [`overflows/`](overflows/README.md#how-the-rounds-are-reached).
- **`candidate`** — the `UiPreviewCapture.IUiPreviewLayout` to run, by type name. Empty means the chrome the
  game ships, which is what every candidate is compared against.

Paths in a spec take forward slashes. `JsonUtility` refuses a Windows path's backslash escapes, and it refuses
it as *invalid escape character* rather than as a bad path.

## What is committed

**The chosen arrangement**, which is what the build phase is being built toward:

- `chosen-build-phase.png` — chrome cut to a line of run state and a commit; towers chosen at the hex, with the
  options opening beside the cell the hover lit; the wave along a side rail in portraits. Decided 17 August
  2026, from six rendered layouts, and kept as that record.
- `chosen-hex-wheel.png` — the hex wheel as chosen and built, open on an empty hex with every root. Decided
  14 December 2026 from the candidates in `hex-wheel/` — 1a, 2, 3a and 4b — and recorded in
  [the build order](../build-order.md#7--the-interface).

**What ships is the wheel.** Click a hex and its options open in a wheel around it: every root on open ground,
every upgrade edge above a standing tower, each wedge a portrait, a name, a price and a key digit, dimmed with
its price in red where the rules refuse it, a capstone in violet. A hovered wedge shows its unit's damage,
cooldown, range and attack type on a card beside the wheel, and its reach on the board. The wave is composed on
a tray docked at the bottom centre, one portrait card per creep.

**The chrome is styled from one theme**, `ChromeTheme`
([0071](../adr/0071-the-chrome-is-styled-from-one-csharp-theme.md)): ink panels trimmed in gold, parchment text on
eight type roles, gold for gold and the one primary action, teal for mine, violet for capstones, red for
refusal. Portraits are `RosterThumbnails`' baked renders on a tile. The header is floating groups inset from the
top edge; watching has a floating transport and named results tabs; the lobby wait, the score sheet, the menu,
settings and the end of a run are sheets on the same panel. There is no tower palette:
`TowerPalette` is deleted and nothing of it remains, and the wheel shows everything it showed. The overflow
answers sitting [#285](https://github.com/ssalter21/tower-defense-game/issues/285) signed on 11 September 2026
— the wave bar scrolls, a price goes beneath its name, the capstone count is a fourth header field — stand, and
[`overflows/`](overflows/README.md) draws them.

**The wheel as built** is in `wheel/`, four frames drawn by
`./tools/capture-ui-previews.ps1 -Spec docs/chrome/wheel/spec.json`: `empty.png` (an empty hex, its first
wedge lit), `occupied.png` (an archer's edges), `edge.png` (a wheel near the screen's edge, shifted clear of
the wave bar with a line back to its hex) and `capstone-refused.png` (a capstone edge refused for want of a
token).

**The wrapper** is in [`wrapper/`](wrapper/README.md): the main menu, the settings screen and a run's way back to the menu, in placeholder words, drawn by `tools/capture-wrapper.ps1`.

**The lobby** is in [`lobby/`](lobby/README.md): the wait at the barrier, the results bar's choice of opponent and
the score sheet, in lobbies of two and six, in placeholder words, drawn by `tools/capture-lobby.ps1`.

**The hex wheel's candidates** are in `hex-wheel/`: eight frames of the wheel open on the same hex, for
[#323](https://github.com/ssalter21/tower-defense-game/issues/323) — what an empty hex holds, where the wave is
composed, and whether the wheel opens on hover or on click — and `hex-wheel-sheet.png`, which holds all eight
labelled. Drawn by `tools/capture-hex-wheel.ps1` from the spec beside them; what each frame shows is in its notes.
They are the record the wheel was chosen from, and are not redrawn.

**The baseline**, three sheets of the chrome as it stands, which is what a candidate is held against:

- `as-built-build.png` — the opening build phase. A hundred gold, nothing placed, nothing sent.
- `as-built-placed.png` — a soldier down and two creeps in the wave, at 52 gold left.
- `as-built-offer.png` — the wheel open on an archer, offering a ranger for 40.

**The pictures the wheel displaced** were re-captured under their own names by the tools that drew them: the
three baselines above, and all five in [`overflows/`](overflows/README.md). The themed chrome redrew every
picture of the shipped chrome the same way: the baselines, `chosen-hex-wheel.png`, `wheel/`, `overflows/`,
`lobby/` and `wrapper/`. `chosen-build-phase.png` and `hex-wheel/` are records and were not.

The rest is regenerable and not committed, and that is arranged by [`.gitignore`](.gitignore) rather than by
whoever runs the capture next remembering to delete them: left to memory, a plain run leaves files in the tree
and the build gate's last step fails the next push for a dirty repository.

**A sheet is a claim about the content it was rendered from.** Move a price, a label, the ladder, the board or
what stands on it and these sheets are stale while going on looking entirely reasonable — a build phase with the
wrong number in it is not a picture that announces itself. Re-capture them whenever `content/units.txt`,
`content/upgrades.txt`, `content/map.txt` or `content/dressing.txt` moves. Those four are the ones
[`check-docs.ps1`](../../tools/check-docs.ps1) dates the committed sheets against.

**`rendered-from.txt` is what the capture leaves behind saying which content it drew.** A re-capture that comes
out pixel-identical — which is what happens whenever the content that moved is not on these sheets — leaves
nothing for a date to see, so the date alone would call a current sheet stale. The record answers that, and it
is written by the capture and never by hand. See [`_rendered-from.ps1`](../../tools/_rendered-from.ps1).

## Two things that had to be measured

**A runtime panel does not lay out in an edit-mode batchmode editor.** A bar built there resolves to `NaN` by
`NaN` and renders zero pixels; in play mode the same bar measures 399 by 199.5 and draws. So the capture enters
play mode and exits the editor itself, which is why its editor is launched without `-quit`.

**The screen has to be moved as well as the texture.** `ScreenCapture` returns null in batchmode and
`Screen.SetResolution` is ignored, so the camera and every bar are pointed at one render texture. That is not
sufficient on its own: the wheel finds its hex through `RuntimePanelUtils.CameraTransformWorldToPanel`,
which reads the *screen* rather than the surface being rendered, and a batchmode screen is 640 by 480. Left
alone, what it places lands off the sheet — measured at 44 pixels above the top of a 900-pixel one — and what
gets written is a reasonable build phase with nothing open on it. `PlayModeWindow.SetCustomRenderingResolution`
is what moves it, and `Screen` goes on reporting 640 by 480 afterwards — so the evidence it worked is the
wheel's position, not the screen.
