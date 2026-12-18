# 0070 — A portrait is a baked render of the unit at 215 degrees

**Decided, unattended, and awaiting the owner.** A unit's picture on the screen — the wave bar's box today, any
roster list later — is a portrait baked from the unit's own model, not a drawn icon. Made on the UI pass of
14 December 2026 under the owner's standing authorisation for that effort's look decisions; it closes the empty
[`RosterThumbnails`](../../client/Assets/View/RosterThumbnails.cs) seam and is open to reversal.

- **One bake, one entry point.** [`tools/bake-portraits.ps1`](../../tools/bake-portraits.ps1) runs
  `View.Editor.PortraitBake.Run` in batchmode and writes `client/Assets/Art/Portraits/<type id>.png` for every
  live row of `content/units.txt`. Addressed by type id, so a retired row cannot collide with a live one.
- **Drawn through the real views, at the armed roster's angle.** A tower goes through `TowerView` posed at the
  start of its idle clip and a creep through `CreepView` a quarter into its walk, with the art the scene is wired
  from, at the 215 degree yaw `tools/capture-armed-roster.ps1` uses so the face is towards the camera.
- **One framing rule for every unit.** The body alone, without what it holds or what stands beside it, is
  rendered once and measured in pixels; the frame runs from 22% of that height above the feet to the top of the
  head plus an 8% margin, centred on the body above that line, through an orthographic camera. A short skeleton
  and a tall paladin therefore fill the square at the same scale of head and torso, and a turret or a long weapon
  is cropped at the side rather than shrinking the body.
- **Lit for a dark card, and cut out.** A warm key from front left, a cool rim from behind and a weak fill; no
  fog, no ground, no shadows. The alpha comes from rendering over black and over white at four times the size
  and differencing in linear space, so it is exact at the edges whatever the pipeline does to the clear colour.
  Each file is 256 by 256, sRGB, alpha is transparency, no mipmaps, clamped and uncompressed.
- **Carried by the art asset, per [0024](0024-art-is-serialized-references.md).** `UnitArt.Portrait` is a
  serialized reference, filled by `MatchSceneBuilder` and by the test fixture's `ChosenArt`, so the scene and
  `Resources/MatchArt.asset` both carry it into a build. `RosterThumbnails.Texture(type)` and
  `RosterThumbnails.Of(type)` read it through `MatchArtSource`, the route view code already has without a scene.

**What it costs.** Every look change to a unit — a new atlas, a different weapon — leaves its portrait stale
until somebody re-runs the bake and the two generators after it; nothing fails when a portrait no longer matches
its model. A creep posed mid-stride and a tower holding its idle pose are two poses chosen by the person who
wrote the bake, and the knee line and margin are numbers nobody has signed.
