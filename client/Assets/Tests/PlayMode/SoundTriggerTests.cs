using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sim;
using UnityEngine;
using UnityEngine.TestTools;
using View;

namespace Tests.PlayMode
{
    public sealed class SoundTriggerTests : ViewTest
    {
        private const string FewTowers =
            "tower  3  3  0\n"
            + "tower 14  5  0\n"
            + "tower 31  2  2\n";

        private const string ManyTowers =
            "tower 11  3  0\n"
            + "tower 15  5  0\n"
            + "tower 16  2  2\n"
            + "tower 17  5  2\n"
            + "tower 18  2  4\n"
            + "tower 19  7  4\n"
            + "tower 20  5  6\n"
            + "tower 22 11  6\n"
            + "tower 21 12  6\n"
            + "tower 35  3  8\n"
            + "tower 36  7  8\n"
            + "tower 37  2 10\n";

        private static string HeavyWave(int boxes) =>
            string.Join("\n", Enumerable.Range(0, boxes).Select(order => $"order {order * 20} 1 80 0"));

        [TearDown]
        public void RetireTheDirector()
        {
            if (SoundDirector.Instance != null)
            {
                Object.DestroyImmediate(SoundDirector.Instance.gameObject);
            }
        }

        [Test]
        public void AShotIsCuedOnItsFireTickAndALeakStingsOnItsLeakTick()
        {
            MatchView view = BeginWith(FewTowers, HeavyWave(8));
            Match match = view.Match;
            var shadow = new Match(match.Map, match.Rules, match.Layout, match.Wave, match.Seed);
            var heard = new Recorder();
            var cues = new List<SoundCue>();

            while (!view.IsFinished)
            {
                heard.Tick = view.Current.Tick + 1;
                shadow.Advance(1, heard);
                view.StepOneTick();

                for (int index = 0; index < view.Sounds.Count; index++)
                {
                    cues.Add(view.Sounds[index]);
                }

                view.Sounds.Consume();
            }

            Assert.That(heard.Fired, Is.Not.Empty, "the fixture fires nothing, so it proves nothing");
            Assert.That(heard.Leaked, Is.Not.Empty, "the fixture leaks nothing, so it proves nothing");

            var shots = new HashSet<Sound>(System.Enum.GetValues(typeof(ShotSignature)).Cast<ShotSignature>().Select(MatchSoundPalette.Shot));

            foreach ((int tick, int tower) in heard.Fired)
            {
                Assert.That(
                    cues.Any(cue => cue.Tick == tick && cue.Entity == tower && shots.Contains(cue.Sound)),
                    Is.True,
                    "tower " + tower + " fired on tick " + tick + " and no shot was cued on it");
            }

            foreach ((int tick, int creep) in heard.Leaked)
            {
                Assert.That(
                    cues.Count(cue => cue.Tick == tick && cue.Entity == creep && cue.Sound == Sound.LeakSting),
                    Is.EqualTo(1),
                    "creep " + creep + " leaked on tick " + tick);
            }

            Assert.That(cues.Count(cue => shots.Contains(cue.Sound)), Is.EqualTo(heard.Fired.Count));
            Assert.That(view.Sounds.Dropped, Is.Zero);
        }

        [Test]
        public void AnImpactIsCuedOnTheTickItArrivesAfterItsShot()
        {
            MatchView view = BeginWith(FewTowers, HeavyWave(4));
            var cues = new List<SoundCue>();

            while (!view.IsFinished)
            {
                view.StepOneTick();

                for (int index = 0; index < view.Sounds.Count; index++)
                {
                    cues.Add(view.Sounds[index]);
                }

                view.Sounds.Consume();
            }

            var impacts = cues.Where(cue => cue.Sound == Sound.ArrowHit || cue.Sound == Sound.BoltHit || cue.Sound == Sound.KnifeHit).ToList();

            Assert.That(impacts, Is.Not.Empty);
            Assert.That(impacts.All(impact => cues.Any(shot => shot.Tick < impact.Tick && MatchSoundPalette.Impact(ShotOf(shot.Sound)) == impact.Sound)), Is.True);
        }

        [Test]
        public void ASeekCuesNothingFromTheTicksItReplaysAndPlayGoesOnCueingAfterIt()
        {
            MatchView view = BeginWith(ManyTowers, HeavyWave(20));
            RunUntil(view, () => view.Current.Tick >= 300);
            view.Sounds.Consume();
            int cued = view.Sounds.Cued;
            int generation = view.Sounds.Generation;

            view.ReSimulateTo(420);

            Assert.That(view.Sounds.Count, Is.Zero);
            Assert.That(view.Sounds.Waiting, Is.Zero);
            Assert.That(view.Sounds.Cued, Is.EqualTo(cued));
            Assert.That(view.Sounds.Generation, Is.GreaterThan(generation));
            Assert.That(view.Sounds.Hushed, Is.False);

            RunUntil(view, () => view.Sounds.Count > 0);
            Assert.That(view.Sounds.Count, Is.GreaterThan(0));
            Assert.That(view.Sounds[0].Tick, Is.GreaterThan(420));
        }

        [UnityTest]
        public IEnumerator AHeavyWaveAtTopSpeedNeverExceedsTheVoiceCapAndPauseIsSilent()
        {
            SoundDirector director = SoundDirector.Ensure();
            MatchView view = BeginWith(ManyTowers, HeavyWave(20));
            var playback = new PlaybackController(view) { Speed = PlaybackController.FastestSpeed };
            SoundDirector.Attend(view.Sounds);
            int frames = 0;

            while (!view.IsFinished && frames < 240)
            {
                playback.Advance(1f / 60f);
                director.Tick(Time.unscaledTime);
                frames++;

                Assert.That(director.Policy.StartedThisFrame, Is.LessThanOrEqualTo(VoicePolicy.FrameBudget));
                Assert.That(director.PlayingMatchVoices, Is.LessThanOrEqualTo(SoundDirector.MatchVoices));

                for (int sound = 1; sound < SoundRecipes.Count; sound++)
                {
                    Assert.That(director.Policy.Active((Sound)sound), Is.LessThanOrEqualTo(VoicePolicy.MaxVoices((Sound)sound)));
                }

                yield return null;
            }

            Assert.That(director.MatchVoicesStarted, Is.GreaterThan(0));
            Assert.That(director.MatchVoicesRefused, Is.GreaterThan(0), "a heavy wave at top speed thinned nothing");

            playback.IsPaused = true;
            int started = director.MatchVoicesStarted;

            for (int frame = 0; frame < 30; frame++)
            {
                playback.Advance(1f / 60f);
                director.Tick(Time.unscaledTime);

                yield return null;
            }

            Assert.That(director.MatchVoicesStarted, Is.EqualTo(started));
            Assert.That(view.Sounds.Count, Is.Zero);
        }

        [UnityTest]
        public IEnumerator TheTriggerPathAllocatesNothingOverSixtyFramesOfAHeavyWave()
        {
            SoundDirector director = SoundDirector.Ensure();
            MatchView view = BeginWith(ManyTowers, HeavyWave(20));
            RunUntil(view, () => view.Current.Tick >= 300);
            view.Sounds.Consume();
            var frames = new List<List<SoundCue>>();

            while (!view.IsFinished && frames.Count < 120)
            {
                var frame = new List<SoundCue>();

                for (int step = 0; step < 4 && !view.IsFinished; step++)
                {
                    view.StepOneTick();

                    for (int index = 0; index < view.Sounds.Count; index++)
                    {
                        frame.Add(view.Sounds[index]);
                    }

                    view.Sounds.Consume();
                }

                frames.Add(frame);
            }

            var sounds = new MatchSounds { Speed = 4f };
            director.Follow(sounds);
            SoundCue[][] replay = frames.Select(frame => frame.ToArray()).ToArray();
            Play(replay[0], sounds, director, 0);

            yield return null;

            long before = System.GC.GetAllocatedBytesForCurrentThread();

            for (int frame = 1; frame <= 60; frame++)
            {
                Play(replay[frame], sounds, director, frame);
            }

            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.That(allocated, Is.Zero);
            Assert.That(replay.Skip(1).Take(60).Sum(frame => frame.Length), Is.GreaterThan(60));
        }

        [UnityTest]
        public IEnumerator VolumesFromTheSettingsApplyOnStartAndLiveFromTheSliders()
        {
            string path = System.IO.Path.Combine(Scratch(), "settings.txt");
            System.IO.Directory.CreateDirectory(Scratch());
            System.IO.File.WriteAllText(path, "name Sam\nfolder\nmaster-volume 50\nmusic-volume 40\neffects-volume 90\n");
            LaunchSettings launch = LaunchSettings.Load(path);

            SoundDirector director = SoundDirector.Ensure();
            director.ApplyVolumes(launch);

            Assert.That(director.Master, Is.EqualTo(50));
            Assert.That(director.Music, Is.EqualTo(40));
            Assert.That(director.Effects, Is.EqualTo(90));
            Assert.That(director.EffectsBusGain, Is.EqualTo(SoundDirector.Loudness(50) * SoundDirector.Loudness(90)).Within(0.0001f));
            Assert.That(director.MusicBusGain, Is.EqualTo(SoundDirector.Loudness(50) * SoundDirector.Loudness(40)).Within(0.0001f));

            SettingsScreen screen = SettingsScreen.Build(Spawn("Settings").transform, launch);
            screen.Open();

            yield return null;

            Assert.That(screen.MasterVolume.value, Is.EqualTo(50));
            screen.MasterVolume.value = 20;
            screen.EffectsVolume.value = 0;

            yield return null;

            Assert.That(launch.MasterVolume, Is.EqualTo(20));
            Assert.That(director.Master, Is.EqualTo(20));
            Assert.That(director.EffectsBusGain, Is.Zero);

            screen.Close();
            Assert.That(LaunchSettings.Load(path).MasterVolume, Is.EqualTo(20));
        }

        private static void Play(SoundCue[] cues, MatchSounds sounds, SoundDirector director, int frame)
        {
            for (int index = 0; index < cues.Length; index++)
            {
                SoundCue cue = cues[index];
                sounds.Hear(cue.Tick);

                if (cue.Placed)
                {
                    sounds.Cue(cue.Sound, cue.Entity, cue.At);
                }
                else
                {
                    sounds.Cue(cue.Sound, cue.Entity);
                }
            }

            director.Tick(100f + (frame / 15f));
        }

        private static ShotSignature ShotOf(Sound sound)
        {
            foreach (ShotSignature shot in System.Enum.GetValues(typeof(ShotSignature)))
            {
                if (MatchSoundPalette.Shot(shot) == sound)
                {
                    return shot;
                }
            }

            return ShotSignature.None;
        }

        private MatchView BeginWith(string defense, string wave)
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();

            return TheMatchOnScreen.Begin(
                Spawn(GetType().Name),
                StreamingContent.ReadMap(),
                StreamingContent.ReadRuleset(),
                types,
                TowerLayout.Parse("sound defense", defense, types),
                WaveScript.Parse("sound wave", wave, types),
                TheMatchOnScreen.Seed);
        }

        private sealed class Recorder : IMatchEvents
        {
            public int Tick;

            public readonly List<(int, int)> Fired = new List<(int, int)>();

            public readonly List<(int, int)> Leaked = new List<(int, int)>();

            public void TowerFired(int towerId, int targetId) => Fired.Add((Tick, towerId));

            public void CreepLeaked(int creepId) => Leaked.Add((Tick, creepId));

            public void CreepDamaged(int creepId, int amount)
            {
            }

            public void CreepDied(int creepId)
            {
            }

            public void CreepTransformed(int creepId, int typeId)
            {
            }

            public void CreepRaised(int creepId, int raisedCreepId)
            {
            }

            public void BountyPaid(int creepId, int gold)
            {
            }

            public void ProjectileOrphaned(int projectileId)
            {
            }

            public void CreepOvertook(int creepId, int overtakenCreepId)
            {
            }

            public void BlastLanded(int centreId, int radiusMilliHex, BubblePayload payload)
            {
            }

            public void AuraPulsed(int emitterId, int radiusMilliHex, BubblePayload payload)
            {
            }

            public void OrderFired(int orderId, int column, int row, int tick, int radiusMilliHex)
            {
            }
        }
    }
}
