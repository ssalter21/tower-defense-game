using System;
using System.Collections.Generic;
using NUnit.Framework;
using Sim;
using UnityEngine;
using View;

namespace Tests.EditMode
{
    public class WatchPlanTests
    {
        private const float Route = 40f;

        private const int Windows = 60;

        private const int FightFrom = 300;

        private const int FightTo = 349;

        private const int Leak = 450;

        private const int LastKill = 320;

        [Test]
        public void AQuietStretchRunsFastAndAFightRunsAtOneTimes()
        {
            WatchPlan plan = Plan(Windows, window => window >= 30 && window <= 34 ? 100 : 0);

            Assert.That(plan.SpeedAt(0), Is.EqualTo(WatchPlan.QuietSpeed).Within(1e-4f));
            Assert.That(plan.SpeedAt(FightFrom + 20), Is.EqualTo(WatchPlan.FightSpeed).Within(1e-4f));
            Assert.That(plan.SpeedAt(plan.FinalTick), Is.EqualTo(WatchPlan.QuietSpeed).Within(1e-4f));
        }

        [Test]
        public void AFightIsSlowedIntoBeforeItArrives()
        {
            WatchPlan plan = Plan(Windows, window => window >= 30 && window <= 34 ? 100 : 0);

            Assert.That(plan.SpeedAt(FightFrom - 10), Is.LessThan(WatchPlan.QuietSpeed));
            Assert.That(plan.SpeedAt(FightFrom - 10), Is.GreaterThan(WatchPlan.FightSpeed));
            Assert.That(plan.SpeedAt(FightTo + 10), Is.GreaterThan(WatchPlan.FightSpeed), "And sped up again after.");
        }

        [Test]
        public void TheSpeedEasesAndNeverJumps()
        {
            WatchPlan plan = Plan(Windows, window => window >= 30 && window <= 34 ? 100 : 0, new[] { Leak, Leak + 20 }, LastKill);

            for (int tick = 0; tick < plan.FinalTick; tick++)
            {
                float step = Mathf.Abs(Mathf.Log(plan.SpeedAt(tick + 1), 2f) - Mathf.Log(plan.SpeedAt(tick), 2f));
                bool nearABeat = Mathf.Abs(tick - Leak) < 24 || Mathf.Abs(tick - LastKill) < 24;

                Assert.That(step, Is.LessThanOrEqualTo(WatchPlan.BeatOctavesPerTick + 1e-4f), "tick " + tick);

                if (!nearABeat)
                {
                    Assert.That(step, Is.LessThanOrEqualTo(WatchPlan.OctavesPerTick + 1e-4f), "tick " + tick);
                }
            }
        }

        [Test]
        public void TheFirstLeakAndTheLastKillAreSlowMotionBeats()
        {
            WatchPlan plan = Plan(Windows, window => window >= 30 && window <= 34 ? 100 : 0, new[] { Leak, Leak + 20 }, LastKill);

            Assert.That(plan.FirstLeakTick, Is.EqualTo(Leak));
            Assert.That(plan.SpeedAt(Leak), Is.EqualTo(WatchPlan.BeatSpeed).Within(1e-4f));
            Assert.That(plan.SpeedAt(LastKill), Is.EqualTo(WatchPlan.BeatSpeed).Within(1e-4f));
            Assert.That(plan.SpeedAt(Leak + 20), Is.EqualTo(WatchPlan.FightSpeed).Within(1e-4f), "A second leak is a fight, not a beat.");

            float held = plan.RealSecondsBetween(Leak - WatchPlan.BeatTicksBefore, Leak + WatchPlan.BeatTicksAfter + 1);

            Assert.That(held, Is.InRange(1.4f, 1.7f), "About a second and a half of slow motion.");
        }

        [Test]
        public void ALastKillOnTheFinalTickIsSlowedIntoInFull()
        {
            WatchPlan plan = Plan(Windows, window => 100, lastKill: (Windows * WatchPlan.WindowTicks) - 1);
            int held = 0;

            for (int tick = 0; tick <= plan.FinalTick; tick++)
            {
                if (Mathf.Approximately(plan.SpeedAt(tick), WatchPlan.BeatSpeed))
                {
                    held++;
                }
            }

            Assert.That(held, Is.EqualTo(WatchPlan.BeatTicksBefore + WatchPlan.BeatTicksAfter + 1), "The beat ends on the kill rather than past the end of the wave.");
            Assert.That(plan.SpeedAt(plan.FinalTick), Is.EqualTo(WatchPlan.BeatSpeed).Within(1e-4f));
        }
        [Test]
        public void TheCameraHoldsASubjectForFourSeconds()
        {
            WatchPlan plan = Plan(Windows, window => 100, focus: window => window % 2 == 0 ? 5f : 15f);
            int switchedAt = 0;
            float subject = plan.SubjectAt(0);

            Assert.That(subject, Is.EqualTo(5f));

            for (int window = 1; window < plan.Windows; window++)
            {
                int tick = window * WatchPlan.WindowTicks;

                if (plan.SubjectAt(tick).Equals(subject))
                {
                    continue;
                }

                Assert.That(
                    plan.RealSecondsBetween(switchedAt, tick),
                    Is.GreaterThanOrEqualTo(WatchPlan.HoldSeconds - 0.01f),
                    "The subject changed at tick " + tick + ", too soon after tick " + switchedAt + ".");

                switchedAt = tick;
                subject = plan.SubjectAt(tick);
            }

            Assert.That(switchedAt, Is.GreaterThan(0), "And it does move on.");
        }

        [Test]
        public void ALeakCutsToTheEndOfTheRoadAtOnce()
        {
            WatchPlan plan = Plan(Windows, window => 100, new[] { 55 }, focus: window => window % 2 == 0 ? 5f : 15f);

            Assert.That(plan.SubjectAt(45), Is.EqualTo(Route), "A window before the leak.");
            Assert.That(plan.SubjectAt(55), Is.EqualTo(Route));
        }

        [Test]
        public void AQuietBoardGoesBackToTheWholeBoard()
        {
            WatchPlan plan = Plan(100, window => window < 5 ? 100 : 0, focus: window => window < 5 ? 8f : float.NaN);

            Assert.That(plan.HasSubjectAt(20), Is.True);
            Assert.That(plan.HasSubjectAt(plan.FinalTick), Is.False);
        }

        [Test]
        public void TheShakeAndThePulseAreTheLeaksTick()
        {
            WatchPlan plan = Plan(Windows, window => 0, new[] { Leak });

            Assert.That(plan.ShakeAt(Leak - 1, 0.9f), Is.EqualTo(0f));
            Assert.That(plan.ShakeAt(Leak, 0f), Is.EqualTo(1f));
            Assert.That(plan.ShakeAt(Leak + WatchPlan.ShakeTicks, 0f), Is.EqualTo(0f));
            Assert.That(plan.PulseAt(Leak, 0f), Is.EqualTo(1f));
            Assert.That(plan.PulseAt(Leak + WatchPlan.PulseTicks, 0f), Is.EqualTo(0f));
            Assert.That(plan.LeakedBy(Leak - 1), Is.EqualTo(0));
            Assert.That(plan.LeakedBy(Leak), Is.EqualTo(1));

            Vector3 shake = WatchDirector.ShakeOf(plan, Leak + 2, 0.5f, 20f);

            Assert.That(shake, Is.Not.EqualTo(Vector3.zero));
            Assert.That(WatchDirector.ShakeOf(plan, Leak + 2, 0.5f, 20f), Is.EqualTo(shake), "The same tick shakes the same way.");
            Assert.That(WatchDirector.ShakeOf(plan, Leak - 1, 0.5f, 20f), Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void APlanOfTheRecordedMatchIsTheSameEveryTime()
        {
            WatchPlan first = WatchPlan.Of(Recorded());
            WatchPlan second = WatchPlan.Of(Recorded());
            Match resolved = Recorded();
            int finalTick = resolved.Resolve().FinalTick;

            Assert.That(first.FinalTick, Is.EqualTo(finalTick));
            Assert.That(first.Leaks, Is.EqualTo(resolved.Leaked));
            Assert.That(first.Windows, Is.EqualTo(WatchPlan.WindowOf(finalTick) + 1));

            for (int tick = 0; tick <= finalTick; tick++)
            {
                Assert.That(first.SpeedAt(tick), Is.EqualTo(second.SpeedAt(tick)));
                Assert.That(first.SpeedAt(tick), Is.InRange(WatchPlan.BeatSpeed - 1e-4f, WatchPlan.QuietSpeed + 1e-4f));
                Assert.That(first.SubjectAt(tick).Equals(second.SubjectAt(tick)), Is.True, "tick " + tick);
            }
        }

        [Test]
        public void AMatchAlreadyUnderWayIsRefused()
        {
            Match match = Recorded();
            match.Advance(1);

            Assert.Throws<ArgumentException>(() => WatchPlan.Of(match));
        }

        private static Match Recorded()
        {
            ReplayBundle record = StreamingContent.ReadRecordedMatch();
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            Ruleset rules = StreamingContent.ReadRuleset();

            return new Match(record.Map, rules, record.Ghost.ToLayout(types), record.Wave.ToScript(types), record.Seed);
        }

        [Test]
        public void AnOrderIsWatchedAtOneTimesFromItsCountdownWithTheCameraOnItsHex()
        {
            int finalTick = (Windows * WatchPlan.WindowTicks) - 1;
            const int fires = 300;
            const float place = 12f;
            var nothing = new float[Windows];

            for (int window = 0; window < Windows; window++)
            {
                nothing[window] = float.NaN;
            }

            var plan = new WatchPlan(
                finalTick, Route, -1, new long[Windows], new int[Windows], new int[Windows], new int[Windows],
                nothing, nothing, new int[0], new int[0][], new[] { fires }, new[] { place });

            Assert.That(plan.OrderTicks, Is.EqualTo(new[] { fires }));
            Assert.That(plan.SpeedAt(0), Is.EqualTo(WatchPlan.QuietSpeed).Within(1e-4f));
            Assert.That(plan.SpeedAt(fires - OrderMarks.CountdownTicks), Is.EqualTo(WatchPlan.FightSpeed).Within(1e-4f));
            Assert.That(plan.SpeedAt(fires), Is.EqualTo(WatchPlan.FightSpeed).Within(1e-4f));
            Assert.That(plan.SpeedAt(fires + WatchPlan.OrderTicksAfter), Is.EqualTo(WatchPlan.FightSpeed).Within(1e-4f));
            Assert.That(plan.HasSubjectAt(0), Is.False);
            Assert.That(plan.SubjectAt(fires), Is.EqualTo(place));
        }

        private static WatchPlan Plan(
            int windows,
            Func<int, long> damage,
            int[] leakTicks = null,
            int lastKill = -1,
            Func<int, float> focus = null)
        {
            int finalTick = (windows * WatchPlan.WindowTicks) - 1;
            var dealt = new long[windows];
            var kills = new int[windows];
            var leaks = new int[windows];
            var engaged = new int[windows];
            var aimed = new float[windows];
            var lead = new float[windows];
            leakTicks ??= new int[0];

            for (int window = 0; window < windows; window++)
            {
                dealt[window] = damage(window);
                aimed[window] = focus == null ? float.NaN : focus(window);
                engaged[window] = float.IsNaN(aimed[window]) ? 0 : 1;
                lead[window] = aimed[window];
            }

            foreach (int tick in leakTicks)
            {
                leaks[WatchPlan.WindowOf(tick)]++;
            }

            if (lastKill >= 0)
            {
                kills[WatchPlan.WindowOf(lastKill)]++;
            }

            return new WatchPlan(finalTick, Route, lastKill, dealt, kills, leaks, engaged, aimed, lead, leakTicks, new int[0][]);
        }
    }
}
