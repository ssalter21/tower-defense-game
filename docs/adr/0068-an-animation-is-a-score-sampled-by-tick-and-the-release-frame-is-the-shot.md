# 0068 — An animation is a score sampled by tick, and the release frame is the shot

**Decided.** Every one of the 27 tower rows carries a `TowerScore`: the clip it winds up with, an optional
clip it swings through after, the time inside the windup clip at which the shot leaves the hand, a playback
speed, a shot model with its scale, and an arc. The pose at any tick is read off the score from the number of
ticks since the simulation's fire tick, so **the release frame is drawn on the tick the simulation fires**, and
the shot leaves on that tick from where the hand is. Before this a clip played at whatever rate made it span
the row's windup ticks, so the moment the arm came through was an accident of two numbers that had never been
compared, and a shot left on the fire tick whatever the arm was doing. Built for the
[#314](https://github.com/ssalter21/tower-defense-game/issues/314) map's
[#326](https://github.com/ssalter21/tower-defense-game/issues/326),
[#327](https://github.com/ssalter21/tower-defense-game/issues/327) and
[#328](https://github.com/ssalter21/tower-defense-game/issues/328). Made unattended on 14 December 2026: the
mechanism is decided; **every line's clip, release frame, speed and shot below is a look for the owner to
sign**, and nothing here signs one.

- **The score is a table in code and a copy in the asset.** `View.Editor.TowerScores` holds the rows;
  `MatchSceneBuilder` serializes them into `MatchArt`, as every other binding is
  ([ADR-0024](0024-art-is-serialized-references.md)). A row's release time is measured, not judged:
  `View.Editor.ReleaseFrameProbe` plays the clip and takes the frame of peak hand or muzzle speed.
- **Sampled by tick, never by a clock.** With *s* the ticks since the fire tick — `t − WindupTicks` in the
  windup, `t` in the backswing, `BackswingTicks + t` in an idle after a fire — the clip time is
  `release + s / 30 × speed`. Before the release the clip is blended in from idle over 4 ticks; after the clip
  ends it blends back to idle over 6. A row with no windup ticks anticipates its next throw during its
  cooldown, so its release still lands on the fire tick. The pose is a pure function of the tick and the
  snapshot ([ADR-0019](0019-the-view-has-no-clock.md)), and a tower faces its target from the snapshot.
- **The speed is held in a band, and no clip is stretched to a number.** 0.8 to 1.25 of the clip's own rate,
  asserted for every row by `TowerScoreTests`. Where the simulation's windup is shorter than the clip's
  windup at that speed, the clip is entered partway and blended in; it is never squeezed to fit. The
  simulation's windup and backswing tick counts are unchanged.
- **A shot is a model, and an effect is geometry with an age.** Projectiles are KayKit models where the pack
  ships one — `arrow_bow`, `arrow_crossbow`, `dagger`, `projectile_cannonball` drawn at 1.6 — or a generated
  emissive body where it does not. Trails, flares, shockwave rings, debris and smoke are generated meshes
  (`VfxMeshes`, `VfxLibrary`) drawn with one URP unlit shader, `View/Glow` in
  `Assets/Art/Effects/Glow.shader`: HDR colour, a dissolve, and mesh shards displaced in the vertex stage by
  `_Age`, `_Gravity` and `_Shrink`. The material is committed (`Glow.mat`) and referenced through
  `MatchArt.glow`, so the player build keeps the shader; Player.log shows no stripping. **No `ParticleSystem`
  is used**: a "particle" is a shard whose position is a function of the effect's age in ticks, so nothing
  turns to face the camera and `NothingInTheMatchTurnsToFaceTheCamera` stands unchanged.
- **Emissive is the only thing over the bloom threshold.** Effect colours are HDR and exceed the 1.1
  threshold [ADR-0066](0066-the-match-is-graded-through-one-volume-written-from-code.md) set for them; no
  surface on the board does.
- **Auras keep their meaning and change their shape.** The flat translucent discs are rising rings, hex
  plates, domes and spikes with motes, at the alpha `AuraDiscAlpha` already gave them.
- **A hit is a pulse on the body.** For 5 ticks after damage the creep takes an HDR tint through a
  `MaterialPropertyBlock` and a small squash. The health bar lies flat, not billboarded, with a dark segment
  for health lost, and shows when the creep is hurt or shielded. A death keeps its clip and adds a sink, a
  shrink and a burst of bone shards over the dying ticks. There is no camera shake.
- **The shot leaves the shot socket; the flash stays on the anchor.** A row's shot socket is its effect anchor
  when that is a hand bone, inside something a hand holds or on the prop beside the tower; otherwise it is the
  casting hand, the empty one or the higher at the release frame. Only the Mage (row 4) differs: his flash
  stays on the hat (#284) and his orb leaves his open left hand. The socket is read off the release frame
  when the tower is built and turned with its facing; a socket on the prop beside the tower is read where the
  prop stands, because the prop does not turn. Every shot in one tick leaves from the first one's point, and
  an idle tower faces the body it last shot at for the 48 ticks a seek replays. `TowerScoreTests` asserts,
  for all 27 rows, that the shot is first drawn within 0.35 m of the socket on the fire tick (the furthest is
  0.21 m, because the shot is aimed at where its target stood a tick earlier).
- **A shot is drawn larger the further the camera stands.** The shot model, the orb and the streak's width
  and reach scale by the camera's distance over 9 m, held between 1 and 2.5; the muzzle flash, the hit spark
  and the shell's smoke by its square root. Nothing whose size is a reach scales. `MatchRoot` hands the view
  its camera rig's distance; a view with no camera, which is every test, draws at 1.
- **A seek replays the effects' window** — [ADR-0008](0008-match-events-are-decorative.md), amended.

| Line | Rows | Clip | Release frame (30 fps) | Speed | Shot |
|---|---|---|---|---|---|
| Knight | 11, 15, 16 | `Melee_1H_Attack_Chop` | 18 | 1.25 | steel slash crescent at the target |
| Barbarian | 17, 18 | `Melee_2H_Attack_Chop` | 25 | 1.25 | gold cleave, with a ground ring and debris |
| Barbarian | 19 | `Melee_2H_Slam` (Large rig) | 29 | 1.25 | the same cleave |
| Paladin | 20, 21 | `Melee_1H_Attack_Chop` | 18 | 1.25 | smite: light descending on the body, and a ground ring |
| Paladin | 22 | `Ranged_Magic_Raise` | 20 | 1.25 | the same smite |
| Archer | 3, 14 | `Ranged_Bow_Draw`, then `Ranged_Bow_Release` | 24, then 2 | 1.25 | `arrow_bow` and a streak |
| Archer | 31 | `Ranged_2H_Aiming` | 10 | 1.0 | long-shot beam and an `arrow_crossbow` bolt |
| Mage | 4, 26, 27 | `Ranged_Magic_Spellcasting` | 17 | 0.8 | violet emissive orb, streak and puffs; flare, shockwave and debris where it lands |
| Cleric | 23–25 | `Ranged_Magic_Shoot` | 4 | 0.8 | magic bolt |
| Druid | 28–30 | `Ranged_Magic_Shoot` | 7 | 0.8 | thorn |
| Rogue | 32, 33 | `Throw` | 19 | 1.0 | tumbling `dagger` |
| Rogue | 34 | `Melee_Dualwield_Attack_Slice` | 17 | 1.0 | tumbling `dagger` |
| Engineer | 35–37 | `Use_Item` | 20 | 0.8 | `projectile_cannonball` at 1.6, fuse streak and smoke; the Mortar's blast is a flare, a dissolving shockwave ring, debris and smoke |

**Cost.** A row whose simulation windup is shorter than its clip's shows only the end of the swing, and the
blend hides the cut rather than removing it; the vision's direction — windup and backswing derived from the
score — is what would remove it, and it moves the simulation's numbers, so it is not done here. A clip slowed
to 0.8 reads heavier than its authors made it. The score is a second table beside the unit rows, and a new
tower row needs a line in it. A seek now costs the last 48 ticks stepped with the decorations listening.

**Rejected.** Stretching each clip to the row's windup ticks, which is what this replaces: it put the release
frame anywhere in the windup and drew the shot leaving an arm that had not come through. Changing the
simulation's windups to fit the clips: a balance change, and the owner's to make line by line. Unity's
`ParticleSystem`: it keeps its own simulation time, so a seek or a capture would have to re-simulate it by
hand to reproduce it, and its default quads face the camera, which the vision's §6 refuses. A camera impulse on
a heavy hit: skipped, not decided against.

Tested by `client/Assets/Tests/PlayMode/TowerScoreTests.cs`: the rate band; the release frame on the
simulation's fire tick for all 27 rows, against a shadow `Match`; an effect drawn after a seek equal to the
effect drawn playing forward; and a heavy wave — 126 creeps and 17 live effects — at 0.053 ms a frame on the
effect path and 1.33 ms for the whole draw, with no bytes allocated over 60 frames. Lives in
`client/Assets/View/TowerScore.cs`, `TowerView.cs`, `SimDrivenAnimator.cs`, `ProjectileView.cs`,
`EffectMarks.cs`, `MatchDecorations.cs`, `VfxMeshes.cs`, `VfxLibrary.cs`, `VfxTuning.cs`, `GlowPaint.cs`,
`CreepView.cs`; `client/Assets/Editor/TowerScores.cs`, `ReleaseFrameProbe.cs`. The frames are
[`docs/frames/tower-release/`](../frames/tower-release/README.md).
