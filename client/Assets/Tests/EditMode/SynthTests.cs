using System;
using System.IO;
using NUnit.Framework;
using Sim;
using View;

namespace Tests.EditMode
{
    public class SynthTests
    {
        [Test]
        public void EverySoundRendersTheSameSamplesTwiceAndNeverClipsOrGoesNaN()
        {
            for (int index = 1; index < SoundRecipes.Count; index++)
            {
                var sound = (Sound)index;

                for (int variant = 0; variant < SoundRecipes.VariantsOf(sound); variant++)
                {
                    float[] first = SoundRecipes.Render(sound, variant);
                    float[] second = SoundRecipes.Render(sound, variant);

                    Assert.That(second, Is.EqualTo(first), sound + " variant " + variant + " is not deterministic");
                    Assert.That(first.Length, Is.GreaterThan(Dsp.Samples(0.01f)), sound + " is empty");

                    foreach (float sample in first)
                    {
                        Assert.That(float.IsNaN(sample) || float.IsInfinity(sample), Is.False, sound + " has a NaN");
                    }

                    Assert.That(Dsp.Peak(first), Is.LessThanOrEqualTo(Dsp.Ceiling + 0.001f), sound + " clips");
                }
            }
        }

        [Test]
        public void EverySoundLandsWithinADecibelAndAHalfOfItsTargetLoudness()
        {
            for (int index = 1; index < SoundRecipes.Count; index++)
            {
                var sound = (Sound)index;

                for (int variant = 0; variant < SoundRecipes.VariantsOf(sound); variant++)
                {
                    float loudest = Dsp.LoudestWindowDb(SoundRecipes.Render(sound, variant));

                    Assert.That(loudest, Is.EqualTo(SoundRecipes.TargetDb(sound)).Within(1.5f), sound + " variant " + variant);
                }
            }
        }

        [Test]
        public void TheVariantsOfAMatchSoundDiffer()
        {
            float[] first = SoundRecipes.Render(Sound.Slash, 0);
            float[] second = SoundRecipes.Render(Sound.Slash, 1);

            Assert.That(second, Is.Not.EqualTo(first));
        }

        [Test]
        public void EachMusicBedLoopsWithoutASeamAndSitsInItsLoudnessBand()
        {
            foreach (MusicBed bed in Enum.GetValues(typeof(MusicBed)))
            {
                float[] loop = MusicScore.Render(bed);
                float seconds = loop.Length / (float)Dsp.Rate;
                int last = loop.Length - 1;
                float firstSlope = loop[1] - loop[0];
                float lastSlope = loop[last] - loop[last - 1];
                float steepest = Math.Max(Math.Abs(firstSlope), Math.Abs(lastSlope));

                Assert.That(Math.Abs(loop[0] - loop[last]), Is.LessThan((3f * steepest) + 0.003f), bed + " jumps at its seam");
                Assert.That(Math.Abs(firstSlope - lastSlope), Is.LessThan(0.01f), bed + " bends at its seam");
                Assert.That(Dsp.Peak(loop), Is.LessThanOrEqualTo(Dsp.Ceiling + 0.001f), bed + " clips");
                Assert.That(Dsp.RmsDb(loop), Is.InRange(-29f, -17f), bed + " is outside its loudness band");

                if (bed == MusicBed.Sea)
                {
                    Assert.That(seconds, Is.EqualTo(MusicScore.SeaSeconds).Within(0.01f));
                }
                else
                {
                    Assert.That(seconds, Is.InRange(60f, 90f), bed + " is not a 60 to 90 second loop");
                }
            }
        }

        [Test]
        public void TheSameMusicRendersTheSameSamples()
        {
            Assert.That(MusicScore.Render(MusicBed.Sea), Is.EqualTo(MusicScore.Render(MusicBed.Sea)));
        }

        [Test]
        public void AVariationIsAPureFunctionOfTheTickTheEntityAndTheSound()
        {
            SoundCue first = MatchSounds.Vary(Sound.ArrowHit, 120, 7);
            SoundCue again = MatchSounds.Vary(Sound.ArrowHit, 120, 7);
            SoundCue later = MatchSounds.Vary(Sound.ArrowHit, 121, 7);

            Assert.That(again.Variant, Is.EqualTo(first.Variant));
            Assert.That(again.Pitch, Is.EqualTo(first.Pitch));
            Assert.That(again.Volume, Is.EqualTo(first.Volume));
            Assert.That(later.Pitch != first.Pitch || later.Variant != first.Variant, Is.True);
            Assert.That(first.Pitch, Is.InRange(0.96f, 1.04f));
            Assert.That(MatchSounds.Vary(Sound.Click, 120, 7).Pitch, Is.EqualTo(1f));
        }

        [Test]
        public void AnImpactWaitsForItsArrivalTickAndASilencedStretchCuesNothing()
        {
            var sounds = new MatchSounds();
            sounds.Hear(10);
            sounds.Cue(Sound.BowRelease, 3, UnityEngine.Vector3.zero);
            sounds.Cue(Sound.ArrowHit, 9, UnityEngine.Vector3.zero, 4);

            Assert.That(sounds.Count, Is.EqualTo(1));
            Assert.That(sounds[0].Tick, Is.EqualTo(10));

            sounds.Consume();
            sounds.Hear(13);
            Assert.That(sounds.Count, Is.Zero);

            sounds.Hear(14);
            Assert.That(sounds.Count, Is.EqualTo(1));
            Assert.That(sounds[0].Sound, Is.EqualTo(Sound.ArrowHit));
            Assert.That(sounds[0].Tick, Is.EqualTo(14));

            sounds.Consume();
            sounds.Hushed = true;
            sounds.Cue(Sound.LeakSting, 1);
            Assert.That(sounds.Count + sounds.Waiting, Is.Zero);
        }

        [Test]
        public void AVoicePolicyCapsEachSoundAndThinsItOutAtSpeed()
        {
            var policy = new VoicePolicy();
            int admitted = 0;

            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (policy.Admit(Sound.Explosion, attempt, 1f))
                {
                    policy.Started(Sound.Explosion, attempt);
                    admitted++;
                }
            }

            Assert.That(admitted, Is.EqualTo(VoicePolicy.MaxVoices(Sound.Explosion)));
            Assert.That(policy.Gain(Sound.Explosion), Is.LessThan(1f));

            var fast = new VoicePolicy();
            fast.Started(Sound.BowRelease, 0f);
            Assert.That(fast.Admit(Sound.BowRelease, 0.1f, 1f), Is.True);
            Assert.That(fast.Admit(Sound.BowRelease, 0.1f, 8f), Is.False);
            Assert.That(VoicePolicy.Gap(Sound.Click, 8f), Is.EqualTo(VoicePolicy.Gap(Sound.Click, 1f)));

            var crowded = new VoicePolicy();

            for (int sound = 1; sound <= VoicePolicy.FrameBudget; sound++)
            {
                crowded.Started((Sound)sound, 0f);
            }

            Assert.That(crowded.Admit(Sound.Tracer, 5f, 1f), Is.False);
            Assert.That(crowded.Admit(Sound.Click, 5f, 1f), Is.True);
        }

        [Test]
        public void VolumesAreSavedAsPercentagesBesideEveryOtherSetting()
        {
            string path = Path.Combine(Path.GetTempPath(), "synth-tests-settings.txt");
            File.WriteAllText(path, "# mine\nname Sam\nfolder\nwindow-x 40\n");

            try
            {
                LaunchSettings settings = LaunchSettings.Load(path);
                Assert.That(settings.MasterVolume, Is.EqualTo(SoundDirector.DefaultMaster));
                Assert.That(settings.MusicVolume, Is.EqualTo(SoundDirector.DefaultMusic));
                Assert.That(settings.EffectsVolume, Is.EqualTo(SoundDirector.DefaultEffects));

                settings.MasterVolume = 55;
                settings.MusicVolume = 0;
                settings.EffectsVolume = 140;
                Assert.That(settings.Save(), Is.True);

                LaunchSettings again = LaunchSettings.Load(path);
                Assert.That(again.MasterVolume, Is.EqualTo(55));
                Assert.That(again.MusicVolume, Is.EqualTo(0));
                Assert.That(again.EffectsVolume, Is.EqualTo(LobbySettings.LoudestVolume));
                Assert.That(File.ReadAllText(path), Does.Contain("window-x 40").And.Contain("# mine").And.Contain("effects-volume 100"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void LoudnessIsSilentAtZeroFullAtAHundredAndRisesBetween()
        {
            Assert.That(SoundDirector.Loudness(0), Is.EqualTo(0f));
            Assert.That(SoundDirector.Loudness(100), Is.EqualTo(1f).Within(0.0001f));
            Assert.That(SoundDirector.Loudness(50), Is.InRange(SoundDirector.Loudness(10), SoundDirector.Loudness(90)));
        }
    }
}
