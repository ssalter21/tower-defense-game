# 0066 — The match is graded through one volume, written from code

**Decided.** The match is drawn through one global URP `Volume` that `MatchRoot.Build` hangs under itself, beside
the sun. What the volume holds is `MatchLook.Fill`, in C#. `tools/build-match-scene.ps1` writes the same thing to
`client/Assets/Settings/MatchLook.asset` and wires it into the scene; a `MatchRoot` with nothing wired, which is
what every capture and test builds, makes the identical profile in memory. The camera renders post-processing,
the sky's own colours light the board as a three-colour ambient, and the PC pipeline asset carries the shadow,
anti-aliasing and occlusion settings the board is sized for. Made unattended on the presentation pass of
14 December 2026, with every value below an assumption for the owner to confirm.

- **Code is the source and the asset is a copy, because the build strips by asset.** URP drops every
  post-processing shader variant that no `VolumeProfile` under `Assets/` uses. A profile made only at runtime
  would draw in the editor and lose its tonemapping in a player without an error. The committed asset is what
  the stripper reads; `GeneratedProjectFilesTests.TheCommittedLookCarriesTheCommittedLookNumbers` fails when
  it drifts from `MatchLook`.
- **A capture sees what the player sees.** Because the unwired fallback is the same profile and not a
  default, `capture-match-frames.ps1` needs no new argument to draw the shipped grade.
- **The pipeline's default profile is empty.** `PC_RPAsset` named the template's `SampleSceneProfile`, which
  carries motion blur. It was harmless while no camera rendered post-processing, and would have blurred every
  orbit once one did.
- **The grade is global and uniform, so a level keeps its shade.** A level reads by a grey multiplied into the
  grass ([0065](0065-the-ground-is-one-skin-regenerated-from-the-map.md)). Neutral tonemapping compresses the
  top of that range less than ACES and leaves the green's hue where it is; contrast is raised until the spread
  of ground lightness in the wide frame matches the ungraded one. Nothing keys on luminance: no split toning
  and no shadows-midtones-highlights, which would tint a low level cooler than a high one. White balance is
  neutral, because a warm temperature pushed the grass toward the olive the shipped atlas was rejected for.
- **Warm key, cool fill, from the lights.** The sun is a pale warm white; the ambient is the sky's zenith, haze
  and land colours scaled down, so the shadowed side of anything takes the sky's blue.
- **Nothing blurs the board.** The profile overrides depth of field to off and motion blur to zero, so a later
  edit to the pipeline's default cannot bring either back. A play-mode test holds both.
- **MSAA and not a post filter.** Four samples on the pipeline asset, and the capture's render target asks for
  the same, so the frame a person judges has the edges the player has.

| What | Value |
|---|---|
| Tonemapping | Neutral |
| Post exposure, contrast, saturation | +0.25 EV, +18, 0 |
| White balance | temperature 0, tint 0 |
| Bloom | threshold 1.1, intensity 0.25, scatter 0.6, high-quality filtering |
| Vignette | black, intensity 0.2, smoothness 0.45 |
| Sun | pitch 40°, yaw −30°, colour (1, 0.95, 0.87), intensity 1.3, soft shadows at strength 0.85 |
| Ambient | trilight: zenith × 0.75, haze × 0.5, land × 0.4 |
| Shadows | 120 m, four cascades split at 8 %, 20 %, 45 %, 4096 map |
| SSAO | intensity 0.7, radius 0.5 |
| Anti-aliasing | MSAA ×4 |

**What it costs.** Two copies of the grade, held equal by a test rather than by construction. A shadow distance
long enough for the farthest dolly stop spreads the map thin at the closest one. Bloom at this threshold
touches little on a matte board; it is there for the effects that will be brighter than the ground.
