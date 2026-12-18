# 0071 — The chrome is styled from one C# theme

**Decided, unattended, and awaiting the owner.** Every surface of the chrome — the header, the wheel, the wave
tray, the transport and results tabs, the lobby wait, the score sheet, the menu, settings and the end of a run —
takes its look from one class, [`ChromeTheme`](../../client/Assets/View/ChromeTheme.cs). Made on the UI pass of
14 December 2026 under the owner's standing authorisation for that effort's look decisions, and open to
reversal.

- **One place for every value.** `ChromeTheme` holds the palette, eight type roles sized against the 1920 by
  1080 reference, spacing, radii, borders, the painted drop shadow, sizes and motion timings, and the builders a
  surface is made from: a panel, a button in three roles, an interactive fill, a label in a role. A value a
  surface needs and the theme lacks is added to the theme, never written as a literal in the surface.
- **No USS.** The chrome is built in C#, and the one theme file the panel settings of
  [0053](0053-the-chrome-loads-one-settings-asset-for-its-text-data.md) load, `Resources/RuntimeTheme.tss`,
  imports Unity's default runtime theme and nothing else, so a style sheet would be a second language for the
  same values. Inline styles also beat a style sheet's rules, `:hover` and `:active` included, so a
  hover written in USS loses to the inline background it is meant to replace. Hover and press are therefore
  pointer callbacks the theme registers (`ChromeTheme.Interactive`, `StyleButton`).
- **Motion on unscaled time, and stoppable.** [`ChromeMotion`](../../client/Assets/View/ChromeMotion.cs) fades,
  flashes, pulses and counts on `Time.unscaledTime` and the panel's scheduler, so the chrome never reads the
  match's clock ([0019](0019-the-view-has-no-clock.md)) and moves while playback is paused. Every duration goes
  through `ChromeTheme.Motion.Scale`; a capture sets it to 0 before it builds chrome, so a picture is the
  settled state and not a frame of a fade. A count-up sets the label's final text at once and animates an
  overlay, so a test reads the true value.
- **Icons are drawn, not imported.** [`ChromeIcons`](../../client/Assets/View/ChromeIcons.cs) paints its icons
  with `Painter2D`; an icon that stands in for a word keeps the word in a tooltip.

**What it costs.** A designer cannot restyle the chrome without a C# change and a recompile, and the UI Builder
shows none of it. Hover is code that must be attached to each control, so a control built without the theme's
builders has no hover at all and nothing fails.
