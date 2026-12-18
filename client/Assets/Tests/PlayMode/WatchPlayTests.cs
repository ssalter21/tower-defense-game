using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Sim;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using View;

namespace Tests.PlayMode
{
    public sealed class WatchPlayTests : ViewTest
    {
        [Test]
        public void AWaveIsWatchedOnAutoSpeedAndAutoCamera()
        {
            (MatchRoot root, RunLoop _) = Watching();
            PlaybackControls controls = root.Controls;

            Assert.That(root.Playback.IsAutoPacing, Is.True);
            Assert.That(root.Director.Directing, Is.True);
            Assert.That(controls.AutoSpeed.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(controls.AutoCamera.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(controls.AutoSpeed.text, Is.EqualTo(PlaybackControls.AutoSpeedLabel));
            Assert.That(controls.AutoCamera.text, Is.EqualTo(PlaybackControls.AutoCameraLabel));
            Assert.That(root.Playback.CurrentSpeed, Is.EqualTo(root.Playback.Plan.SpeedAt(root.Playback.Tick)));
        }

        [Test]
        public void AManualSpeedOrPauseTurnsAutoSpeedOffAndTheToggleTurnsItBackOn()
        {
            (MatchRoot root, RunLoop _) = Watching();
            PlaybackControls controls = root.Controls;

            Press(controls.Buttons[1]);

            Assert.That(root.Playback.IsAutoPacing, Is.False, "A speed step is a manual speed.");
            Assert.That(root.Playback.CurrentSpeed, Is.EqualTo(PlaybackControls.Speeds[1]));

            Press(controls.AutoSpeed);

            Assert.That(root.Playback.IsAutoPacing, Is.True);

            Press(controls.Buttons[0]);

            Assert.That(root.Playback.IsPaused, Is.True);
            Assert.That(root.Playback.IsAutoPacing, Is.False, "So is a pause.");

            Press(controls.AutoSpeed);
            controls.Scrubber.value = root.Playback.FinalTick / 2;

            Assert.That(root.Playback.IsAutoPacing, Is.False, "And so is a scrub.");
        }

        [Test]
        public void AutoSpeedSurvivesSwitchingTheView()
        {
            (MatchRoot root, RunLoop loop) = Watching();

            Press(root.Controls.Buttons[1]);
            loop.Watch(true);

            Assert.That(root.Playback.IsAutoPacing, Is.True, "The other direction has not been touched.");

            loop.Watch(false);

            Assert.That(root.Playback.IsAutoPacing, Is.False, "And this one is as it was left.");
            Assert.That(root.Playback.Speed, Is.EqualTo(PlaybackControls.Speeds[1]));
        }

        [UnityTest]
        public IEnumerator CameraInputTurnsTheDirectorOffUntilItIsTurnedBackOn()
        {
            (MatchRoot root, RunLoop loop) = Watching();
            int busy = FirstSubjectTick(root.Playback.Plan);

            Assert.That(busy, Is.GreaterThanOrEqualTo(0), "Somewhere in the wave there is a fight to look at.");

            root.Playback.SeekTo(busy);
            root.Playback.IsPaused = true;
            Vector3 framed = root.CameraRig.Pivot;

            for (int frame = 0; frame < 30; frame++)
            {
                yield return null;
            }

            Assert.That(
                Vector3.Distance(root.CameraRig.Pivot, root.Director.TargetPivot),
                Is.LessThan(Vector3.Distance(framed, root.Director.TargetPivot)),
                "The director eases toward the fight.");

            root.CameraRig.Steer();

            Assert.That(root.Director.Directing, Is.False);
            Assert.That(root.CameraDirected, Is.False);

            loop.Watch(true);

            Assert.That(root.Director.Directing, Is.False, "Off until the player turns it back on.");

            Press(root.Controls.AutoCamera);

            Assert.That(root.Director.Directing, Is.True);
            Assert.That(root.CameraDirected, Is.True);
        }

        [Test]
        public void TheMeterRanksTheTowersByDamageAtTheTickOnScreen()
        {
            MatchRoot root = Playfield();
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            root.BeginWatching(
                new Match(root.Map, StreamingContent.ReadRuleset(), StreamingContent.ReadDefense(types), StreamingContent.ReadWave(types), TheMatchOnScreen.Seed),
                types,
                TheMatchOnScreen.Art());

            DamageMeter meter = root.Meter;
            Match match = root.MatchView.Match;

            Assert.That(meter.Title, Is.EqualTo(ChromeTheme.Caps(DamageMeter.YourTowers)));

            int middle = root.Playback.FinalTick / 2;
            root.Playback.SeekTo(middle);
            meter.Follow();

            Match reference = new Match(match.Map, match.Rules, match.Layout, match.Wave, match.Seed);
            reference.Advance(middle);
            IReadOnlyList<long> expected = reference.DamageByTower;
            long best = 0;

            for (int tower = 0; tower < expected.Count; tower++)
            {
                best = System.Math.Max(best, expected[tower]);
            }

            Assert.That(best, Is.GreaterThan(0), "Halfway through, something has been hit.");
            Assert.That(expected[meter.Order[0]], Is.EqualTo(best), "The busiest tower is on top.");
            Assert.That(meter.RowAt(0).Q<Label>(DamageMeter.FigureName).text, Is.EqualTo(ScoreSheet.Value(best)));
            Assert.That(meter.RowAt(0).Q<Label>(DamageMeter.NameName).text, Is.EqualTo(RosterNames.Of(match.Layout.Towers[meter.Order[0]].Type)));

            root.Playback.SeekTo(0);
            meter.Follow();

            Assert.That(meter.RowAt(0).Q<Label>(DamageMeter.FigureName).text, Is.EqualTo(ScoreSheet.Value(0L)), "Back to the start, nothing yet.");
        }

        [Test]
        public void TheMeterNamesWhoseTowersItRanks()
        {
            (MatchRoot root, RunLoop loop) = Watching();

            Assert.That(root.Meter.Title, Is.EqualTo(ChromeTheme.Caps(DamageMeter.YourTowers)));

            loop.Watch(true);

            Assert.That(root.Meter.Title, Is.EqualTo(ChromeTheme.Caps(DamageMeter.TheirTowers)));
        }

        [Test]
        public void ALeakDropsTheHealthWithAPulseAndAShakeOnItsTick()
        {
            (MatchRoot root, RunLoop loop) = Watching();
            WatchPlan plan = root.Playback.Plan;
            int leak = plan.FirstLeakTick;

            Assert.That(leak, Is.GreaterThan(0), "With nothing built, the wave gets through.");

            int before = loop.HealthBeforeTheRound;
            int after = loop.Run.Health;

            Assert.That(after, Is.LessThan(before), "And it costs health.");

            root.Playback.SeekTo(leak - 1);
            loop.Header.Follow();
            root.Director.Follow(0f);

            Assert.That(loop.HealthOnScreen, Is.EqualTo(before));
            Assert.That(loop.Header.HealthPulse, Is.EqualTo(0f));
            Assert.That(root.CameraRig.Shake, Is.EqualTo(Vector3.zero));

            root.Playback.SeekTo(leak);
            loop.Header.Follow();
            root.Director.Follow(0f);

            Assert.That(loop.HealthOnScreen, Is.LessThan(before), "The pool drops on the leak's tick.");
            Assert.That(loop.Header.HealthPulse, Is.EqualTo(1f));
            Assert.That(root.CameraRig.Shake, Is.Not.EqualTo(Vector3.zero));
            Assert.That(loop.Header.Health.text, Does.Contain(RunHeaderNumber(loop.HealthOnScreen)));

            root.Playback.SeekToEnd();
            loop.Header.Follow();

            Assert.That(loop.HealthOnScreen, Is.EqualTo(after), "And the wave ends where the run says it does.");
        }

        private (MatchRoot Root, RunLoop Loop) Watching()
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginRun(TheMatchOnScreen.Seed, Scratch(), TheMatchOnScreen.Art());

            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Watching));

            return (root, loop);
        }

        private static string RunHeaderNumber(int value) => value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        private static int FirstSubjectTick(WatchPlan plan)
        {
            for (int tick = 0; tick <= plan.FinalTick; tick += WatchPlan.WindowTicks)
            {
                if (plan.HasSubjectAt(tick))
                {
                    return tick;
                }
            }

            return -1;
        }

        private static void Press(Button button)
        {
            using (NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }
    }
}
