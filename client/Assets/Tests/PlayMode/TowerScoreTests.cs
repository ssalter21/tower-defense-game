using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Sim;
using UnityEngine;
using View;

namespace Tests.PlayMode
{
    public sealed class TowerScoreTests : ViewTest
    {
        private const string MeleeLines =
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

        private const string PierceLines =
            "tower  3  3  0\n"
            + "tower 14  5  0\n"
            + "tower 31  2  2\n"
            + "tower 32  5  2\n"
            + "tower 33  2  4\n"
            + "tower 34  7  4\n";

        private const string MagicLines =
            "tower  4  3  0\n"
            + "tower 23  5  0\n"
            + "tower 24  2  2\n"
            + "tower 25  5  2\n"
            + "tower 26  2  4\n"
            + "tower 27  7  4\n"
            + "tower 28  5  6\n"
            + "tower 29 11  6\n"
            + "tower 30 12  6";

        [Test]
        public void EveryTowerRowHasAScoreWhosePlaybackRateStaysInTheBand()
        {
            MatchArt art = TheMatchOnScreen.Art();
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            var towers = types.Types.Where(type => type.Delivery != Delivery.None).ToList();

            Assert.That(towers.Count, Is.EqualTo(30), "the roster's tower rows");

            foreach (UnitType type in towers)
            {
                TowerScore score = art.ScoreFor(type.Id);

                Assert.That(score, Is.Not.Null, $"row {type.Id} {type.Label} has no animation score");
                Assert.That(score.Speed, Is.InRange(TowerScore.SlowestSpeed, TowerScore.FastestSpeed),
                    $"row {type.Id} plays its swing at {score.Speed} of its authored speed");

                UnitArt unit = art.ArtFor(type.Id);
                Assert.That(score.WindupRelease, Is.InRange(0f, unit.WindupClip.length),
                    $"row {type.Id}'s release frame lies outside {unit.WindupClip.name}");

                if (score.ReleasesIntoBackswingClip)
                {
                    Assert.That(score.BackswingRelease, Is.InRange(0f, unit.BackswingClip.length),
                        $"row {type.Id}'s follow-through starts outside {unit.BackswingClip.name}");
                }
            }
        }

        [Test]
        public void EveryScoredRowShowsItsReleaseFrameOnTheTickTheSimulationFires()
        {
            HashSet<int> fired = WatchEveryRowFire((view, tower) =>
            {
                TowerScore score = tower.Score;
                float release = score.ReleasesIntoBackswingClip ? score.BackswingRelease : score.WindupRelease;

                Assert.That(tower.LastTicksSinceRelease, Is.EqualTo(0f),
                    $"row {tower.Type.Id} fired on tick {view.Current.Tick} and was drawn "
                    + $"{tower.LastTicksSinceRelease} ticks from its release");
                Assert.That(tower.LastClipTime, Is.EqualTo(release).Within(1e-4f),
                    $"row {tower.Type.Id} fired on tick {view.Current.Tick} showing clip time "
                    + $"{tower.LastClipTime}s, not its release frame at {release}s");
                Assert.That(tower.LastWeight, Is.EqualTo(1f),
                    $"row {tower.Type.Id}'s release frame is blended with idle");

                return true;
            });

            Assert.That(fired.Count, Is.EqualTo(27), "rows seen firing: " + string.Join(", ", fired.OrderBy(id => id)));
        }

        private const float ShotLeavesTheSocketWithin = 0.35f;

        [Test]
        public void EveryRowsShotLeavesFromTheHandOrWeaponItHoldsOnTheReleaseTick()
        {
            float furthest = 0f;

            HashSet<int> fired = WatchEveryRowFire((view, tower) =>
            {
                Transform socket = tower.ShotSocket;

                Assert.That(socket, Is.Not.Null, $"row {tower.Type.Id} has no shot socket");
                Assert.That(HeldOrStandingBeside(tower, socket), Is.True,
                    $"row {tower.Type.Id}'s shot leaves from {socket.name}, which is neither a hand, "
                    + "something held in one nor the weapon standing beside it");

                Vector3? origin = view.ShotOriginOf(tower.Id);

                if (!origin.HasValue)
                {
                    return false;
                }

                float distance = Vector3.Distance(origin.Value, tower.ShotSocketPosition);
                furthest = Mathf.Max(furthest, distance);

                Assert.That(distance, Is.LessThanOrEqualTo(ShotLeavesTheSocketWithin),
                    $"row {tower.Type.Id}'s shot was first drawn {distance:0.00} m from {socket.name} "
                    + $"on tick {view.Current.Tick}: origin {origin.Value}, socket {tower.ShotSocketPosition}, "
                    + $"tower facing {tower.transform.eulerAngles.y:0} degrees");

                return true;
            });

            TestContext.WriteLine($"furthest shot origin from its socket: {furthest:0.000} m");
            Assert.That(fired.Count, Is.EqualTo(27), "rows seen firing: " + string.Join(", ", fired.OrderBy(id => id)));
        }

        [Test]
        public void ATowerThatHasNotYetFiredIsDrawnIdle()
        {
            HashSet<int> fired = WatchEveryRowFire(
                (view, tower) => true,
                (view, firedTowers) =>
                {
                    foreach (TowerSnapshot snapshot in view.Current.Towers)
                    {
                        TowerView tower = view.Towers[snapshot.Id];

                        if (firedTowers.Contains(snapshot.Id) || snapshot.State != TowerState.Idle)
                        {
                            continue;
                        }

                        Assert.That(tower.LastSlot, Is.EqualTo(TowerView.IdleSlot),
                            $"row {tower.Type.Id} has not fired by tick {view.Current.Tick} and is drawn "
                            + $"{tower.LastTicksSinceRelease} ticks after a release");
                    }
                });

            Assert.That(fired.Count, Is.EqualTo(27), "rows seen firing: " + string.Join(", ", fired.OrderBy(id => id)));
        }

        private static bool HeldOrStandingBeside(TowerView tower, Transform socket)
        {
            Transform left = WeaponSocket.FindBone(tower.Model, WeaponSocket.BowHand);
            Transform right = WeaponSocket.FindBone(tower.Model, WeaponSocket.MeleeHand);

            return (left != null && socket.IsChildOf(left))
                || (right != null && socket.IsChildOf(right))
                || (tower.Beside != null && socket.IsChildOf(tower.Beside.transform));
        }

        private HashSet<int> WatchEveryRowFire(
            System.Func<MatchView, TowerView, bool> onFired,
            System.Action<MatchView, HashSet<int>> eachTick = null)
        {
            var fired = new HashSet<int>();
            var defenses = new List<string> { MeleeLines, PierceLines, MagicLines };

            foreach (string defense in new[] { MeleeLines, PierceLines, MagicLines })
            {
                foreach (string line in defense.Split('\n'))
                {
                    if (line.Trim().Length > 0)
                    {
                        defenses.Add("tower " + line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries)[1] + " 4 3\n");
                    }
                }
            }

            foreach (string defense in defenses)
            {
                UnitTypeTable types = StreamingContent.ReadUnitTypes();
                TowerLayout layout = TowerLayout.Parse("score defense", defense, types);
                var rows = new HashSet<int>(Enumerable.Range(0, layout.Count).Select(index => layout.Towers[index].Type.Id));

                if (rows.IsSubsetOf(fired))
                {
                    continue;
                }

                WaveScript wave = StreamingContent.ReadWave(types);
                MatchView view = TheMatchOnScreen.Begin(
                    Spawn(GetType().Name + defense.Length),
                    StreamingContent.ReadMap(),
                    StreamingContent.ReadRuleset(),
                    types,
                    layout,
                    wave,
                    TheMatchOnScreen.Seed);
                var shadow = new Match(
                    StreamingContent.ReadMap(), StreamingContent.ReadRuleset(), layout, wave, TheMatchOnScreen.Seed);
                var heard = new FireRecorder();
                var firedTowers = new HashSet<int>();

                for (int tick = 0; tick < 6000 && !view.IsFinished && !rows.IsSubsetOf(fired); tick++)
                {
                    heard.Fired.Clear();
                    view.StepOneTick();
                    view.Draw(1f);
                    shadow.Advance(1, heard);

                    foreach (int towerId in heard.Fired)
                    {
                        firedTowers.Add(towerId);
                    }

                    eachTick?.Invoke(view, firedTowers);

                    foreach (int towerId in heard.Fired)
                    {
                        TowerView tower = view.Towers[towerId];

                        if (onFired(view, tower))
                        {
                            fired.Add(tower.Type.Id);
                        }
                    }
                }

                view.gameObject.SetActive(false);
            }

            return fired;
        }

        [Test]
        public void AnEffectDrawnAfterASeekIsTheEffectDrawnPlayingForward()
        {
            foreach (string defense in new[] { PierceLines, MeleeLines, MagicLines })
            {
                MatchView view = BeginWith(defense, null);
                RunUntil(view, () => view.Current.Tick >= 560 && view.Decorations.ActiveCount > 6);
                int tick = view.Current.Tick;

                string forward = Picture(view);

                view.ReSimulateTo(tick + 37);
                view.ReSimulateTo(tick);
                view.Draw(1f);

                string seeked = Picture(view);

                Assert.That(view.Decorations.ActiveCount, Is.GreaterThan(6), "the frame compared has effects in it");
                Assert.That(seeked, Is.EqualTo(forward), $"tick {tick} drawn after a seek differs from tick {tick} played to");
            }
        }

        [Test]
        public void AHeavyWaveDrawsItsEffectsWithoutAllocatingAndWithinTheCap()
        {
            MatchView view = BeginWith(
                MeleeLines,
                string.Join("\n", Enumerable.Range(0, 20).Select(order => $"order {order * 20} 1 80 0")));
            RunUntil(view, () => view.Current.Tick >= 450);

            int creeps = view.Current.Creeps.Count;
            view.Draw(0.25f);

            long before = System.GC.GetAllocatedBytesForCurrentThread();
            var watch = Stopwatch.StartNew();

            for (int frame = 0; frame < 60; frame++)
            {
                view.Decorations.Pose(frame / 60f);

                IReadOnlyList<CreepSnapshot> walking = view.Current.Creeps;

                for (int index = 0; index < walking.Count; index++)
                {
                    int id = walking[index].Id;

                    if (view.Creeps.Live.TryGetValue(id, out CreepView creep))
                    {
                        creep.Struck(view.Decorations.HitAge(id, frame / 60f), view.Decorations.Glow);
                    }
                }
            }

            watch.Stop();
            long effectBytes = System.GC.GetAllocatedBytesForCurrentThread() - before;

            before = System.GC.GetAllocatedBytesForCurrentThread();
            var whole = Stopwatch.StartNew();

            for (int frame = 0; frame < 60; frame++)
            {
                view.Draw(frame / 60f);
            }

            whole.Stop();
            long drawBytes = System.GC.GetAllocatedBytesForCurrentThread() - before;

            UnityEngine.Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "heavy wave at tick {0}: {1} creeps, {2} live effects, effect path {3:0.000} ms/frame and {4} bytes "
                + "over 60 frames, whole draw {5:0.000} ms/frame and {6} bytes over 60 frames",
                view.Current.Tick, creeps, view.Decorations.ActiveCount, watch.Elapsed.TotalMilliseconds / 60.0,
                effectBytes, whole.Elapsed.TotalMilliseconds / 60.0, drawBytes));

            Assert.That(creeps, Is.GreaterThan(100), "the wave on the board");
            Assert.That(view.Decorations.ActiveCount, Is.LessThanOrEqualTo(VfxTuning.LiveEffects));
            Assert.That(effectBytes, Is.EqualTo(0), "bytes the effect path allocated over 60 frames");
        }

        private MatchView BeginWith(string defense, string wave)
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();

            return TheMatchOnScreen.Begin(
                Spawn(GetType().Name),
                StreamingContent.ReadMap(),
                StreamingContent.ReadRuleset(),
                types,
                TowerLayout.Parse("score defense", defense, types),
                wave == null ? StreamingContent.ReadWave(types) : WaveScript.Parse("heavy wave", wave, types),
                TheMatchOnScreen.Seed);
        }

        private static string Picture(MatchView view)
        {
            var lines = new List<string>();

            foreach (Renderer renderer in view.GetComponentsInChildren<Renderer>(false))
            {
                if (!renderer.enabled)
                {
                    continue;
                }

                Transform drawn = renderer.transform;

                if (drawn.lossyScale.sqrMagnitude < 1e-10f)
                {
                    continue;
                }

                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);

                lines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} {1:F3} {2:F3} {3:F3} {4:F2} {5:F2} {6:F2} {7:F3} {8:F3} {9:F3} {10:F3} {11:F3}",
                    renderer.name,
                    drawn.position.x, drawn.position.y, drawn.position.z,
                    drawn.eulerAngles.x, drawn.eulerAngles.y, drawn.eulerAngles.z,
                    drawn.lossyScale.x, drawn.lossyScale.y, drawn.lossyScale.z,
                    block.GetFloat("_Fade"), block.GetFloat("_Age")));
            }

            lines.Sort(System.StringComparer.Ordinal);

            var picture = new StringBuilder();

            foreach (string line in lines)
            {
                picture.AppendLine(line);
            }

            return picture.ToString();
        }

        private sealed class FireRecorder : IMatchEvents
        {
            public readonly List<int> Fired = new List<int>();

            public void TowerFired(int towerId, int targetId)
            {
                if (!Fired.Contains(towerId))
                {
                    Fired.Add(towerId);
                }
            }

            public void CreepDamaged(int creepId, int amount) { }

            public void CreepDied(int creepId) { }

            public void CreepLeaked(int creepId) { }

            public void CreepTransformed(int creepId, int typeId) { }

            public void CreepRaised(int creepId, int raisedCreepId) { }

            public void BountyPaid(int creepId, int gold) { }

            public void ProjectileOrphaned(int projectileId) { }

            public void CreepOvertook(int creepId, int overtakenCreepId) { }

            public void BlastLanded(int centreId, int radiusMilliHex, BubblePayload payload) { }

            public void AuraPulsed(int emitterId, int radiusMilliHex, BubblePayload payload) { }
            public void OrderFired(int orderId, int column, int row, int tick, int radiusMilliHex) { }
        }
    }
}
