# 0072 — Sound is synthesised at load and triggered by the tick, and a seek is silent

**Decided.** The game makes every sound it plays in code. [`Synth`](../../client/Assets/View/Synth.cs) is a small
synthesiser — oscillators, envelopes, pitch glides, biquad and one-pole filters, FM, a plucked string and a baked
Schroeder reverb — and [`SoundRecipes`](../../client/Assets/View/SoundRecipes.cs) and
[`MusicScore`](../../client/Assets/View/MusicScore.cs) draw forty-one effects, two music beds and a sea with it.
[`SoundLibrary`](../../client/Assets/View/SoundLibrary.cs) renders them once per process on a worker thread from
fixed seeds, and [`SoundDirector`](../../client/Assets/View/SoundDirector.cs) turns them into clips a few
milliseconds a frame while the menu is up. Made unattended on 14 December 2026, awaiting the owner, as every look
and sound decision of that pass is.

- **Synthesised, because nothing may be downloaded and no audio file exists.** A recipe is code, so it is
  reviewed, diffed and reproduced like code, and the same seed always gives the same samples — a unit test holds
  that, the seam of each loop and each clip's loudness. `tools/render-audio.ps1` writes every clip to WAV with an
  analysis table and spectrograms, which is how a person auditions them.
- **A match sound is cued by the same events the effects are drawn from.** [`MatchDecorations`](../../client/Assets/View/MatchDecorations.cs)
  hands each `TowerFired`, impact, death, leak, raise and bubble to [`MatchSounds`](../../client/Assets/View/MatchSounds.cs),
  stamped with the tick it was heard on; a shot sounds on the release frame's fire tick, as
  [0068](0068-an-animation-is-a-score-sampled-by-tick-and-the-release-frame-is-the-shot.md) makes it, and an
  impact waits for the tick its effect arrives on. Which variant, pitch and level a cue plays at is a hash of the
  tick, the entity and the sound, so a replay sounds the same. Nothing flows back: the simulation is unchanged.
- **A seek is silent.** [0026](0026-seeking-re-simulates-rather-than-caching.md) replays the last 48 ticks so the effects on screen are
  right; `MatchView` hushes the cues for those ticks and stops whatever was playing, because a burst of 48 ticks
  of gunfire is not what a scrub means. A paused match plays nothing new and holds what it was playing.
- **Speed thins sound rather than pitching it.** Above 1x each sound's minimum gap grows with the speed, every
  sound has a voice cap and a frame budget of eight new match voices, and a sound's level falls as more copies
  of it play, so a 300-creep wave saturates instead of summing. Panning and a gentle distance fall-off come from
  the orbit camera, which carries the `AudioListener`.
- **Buses are code, not an `AudioMixer` asset.** Master, music, effects, interface and ambience are gains the
  director multiplies; the three volumes are whole percentages in the settings file
  (`master-volume`, `music-volume`, `effects-volume`), applied on start and live from the sliders. Interface and
  ambience follow the effects volume.
- **Music and the sea run on real time**, as scenery does under [0069](0069-ambient-scenery-runs-on-the-frame-clock-and-a-capture-pins-it.md):
  the build bed plays in the menu and the build phase and cross-fades to the watching bed, the same loop with a
  percussion layer, while a match is watched.

**What it costs.** Nobody has heard any of it: the recipes were tuned against numbers and spectrograms, not ears,
and every one is a placeholder until a person listens. A synthesised palette is narrower than recorded foley.
Synthesis costs about two seconds of a worker thread at first launch, and the music starts when it is ready.
