using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Sim;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using View;

namespace Tests.PlayMode
{
    public sealed class LobbyPlayTests : ViewTest
    {
        private const int Stages = 3;

        private const string LongName = "Bartholomew Fitzgerald-Smythe the Third";

        [Test]
        public void TwoClientsOnOneFolderWaitForEachOtherAndAgreeOnEveryBar()
        {
            MatchRoot root = Playfield();
            string folder = FreshFolder("two");
            Run ana = root.RunOn(TheMatchOnScreen.Seed);
            Run bo = root.RunOn(TheMatchOnScreen.Seed);
            var first = new LobbySession(new Lobby(ana, "Ana"), new LobbyDirectory(folder));
            var second = new LobbySession(new Lobby(bo, "Bo"), new LobbyDirectory(folder));

            for (int stage = 1; stage <= Stages; stage++)
            {
                first.Commit(Composed(ana, build: true));
                Read(first);

                Assert.That(first.Step, Is.EqualTo(LobbyStep.Waiting), "Stage " + stage + ": the first waits.");

                if (stage == 1)
                {
                    Assert.That(first.Barrier.MorePlayersNeeded, Is.EqualTo(1));
                    Assert.That(first.Barrier.WaitingFor, Is.Empty);
                }
                else
                {
                    Assert.That(first.Barrier.WaitingFor, Is.EqualTo(new[] { "bo" }));
                }

                second.Commit(Composed(bo, build: stage != 1));
                Read(second);
                Read(first);

                Assert.That(first.Step, Is.EqualTo(LobbyStep.Settling).Or.EqualTo(LobbyStep.Ready));
                Assert.That(second.Step, Is.EqualTo(LobbyStep.Settling).Or.EqualTo(LobbyStep.Ready));

                Settled(first);
                Settled(second);
                first.Advance();
                second.Advance();

                SameBars(first.Lobby.Score(), second.Lobby.Score(), "Stage " + stage);
            }
        }

        [Test]
        public void ARoundAlreadyInTheFolderIsNeverWrittenOverAndTheNameIsSaidToBeTaken()
        {
            MatchRoot root = Playfield();
            string folder = FreshFolder("taken");
            Run mine = root.RunOn(TheMatchOnScreen.Seed);
            Run theirs = root.RunOn(TheMatchOnScreen.Seed);
            var first = new LobbySession(new Lobby(mine, "Sam"), new LobbyDirectory(folder));
            var second = new LobbySession(new Lobby(theirs, "SAM"), new LobbyDirectory(folder));

            first.Commit(Composed(mine, build: true));
            string path = Path.Combine(folder, LobbyNaming.FileName("sam", 1));
            byte[] written = File.ReadAllBytes(path);

            second.Commit(Composed(theirs, build: false));

            Assert.That(second.Step, Is.EqualTo(LobbyStep.Stopped));
            Assert.That(second.Problem, Is.EqualTo(LobbySession.Taken("sam", 1)));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(written), "The first round is untouched.");
            Assert.That(Directory.GetFiles(folder), Has.Length.EqualTo(1), "No partial file is left behind.");
        }

        [Test]
        public void AHalfWrittenRoundOrAMissingFolderIsWaitedOutAndSaidInPlainWords()
        {
            MatchRoot root = Playfield();
            string folder = FreshFolder("unreadable");
            Run mine = root.RunOn(TheMatchOnScreen.Seed);
            var session = new LobbySession(new Lobby(mine, "Ana"), new LobbyDirectory(folder));

            session.Commit(Composed(mine, build: true));
            File.WriteAllBytes(Path.Combine(folder, LobbyNaming.FileName("bo", 1)), new byte[] { 1, 2, 3 });
            Read(session);

            Assert.That(session.Step, Is.EqualTo(LobbyStep.Waiting));
            Assert.That(session.Problem, Is.EqualTo(LobbySession.StillCopying));

            Directory.Delete(folder, recursive: true);
            Read(session);

            Assert.That(session.Step, Is.EqualTo(LobbyStep.Waiting));
            Assert.That(session.Problem, Is.EqualTo(LobbySession.FolderGone));
            Assert.That(session.FolderFound, Is.False);
        }

        [UnityTest]
        public IEnumerator ALobbyRunWaitsNamesWhoIsMissingWatchesAnyOpponentAndScoresEveryPlayer()
        {
            MatchRoot root = Playfield();
            string folder = FreshFolder("three");
            RunLoop loop = root.BeginLobbyRun(
                TheMatchOnScreen.Seed, new LobbySeat("Ana", folder, 3), TheMatchOnScreen.Art());
            Run bo = root.RunOn(TheMatchOnScreen.Seed);
            Run cy = root.RunOn(TheMatchOnScreen.Seed);
            var second = new LobbySession(new Lobby(bo, "Bo", 3), new LobbyDirectory(folder));
            var third = new LobbySession(new Lobby(cy, "Cy", 3), new LobbyDirectory(folder));

            Compose(root, loop.Run);
            loop.Press();
            loop.PollNow();
            yield return null;

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Waiting));
            Assert.That(loop.Wait.IsShown, Is.True);
            Assert.That(loop.Header.Action.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(loop.Wait.Joining.text, Is.EqualTo(LobbyWait.MorePlayersLine(2)));

            second.Commit(Composed(bo, build: true));
            loop.PollNow();

            Assert.That(loop.Wait.Joining.text, Is.EqualTo(LobbyWait.OneMoreLine));

            third.Commit(Composed(cy, build: true));
            Read(second);
            Read(third);
            loop.PollNow();
            yield return null;

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Watching));
            Assert.That(loop.Wait.IsShown, Is.False);
            Assert.That(loop.Opponents, Is.EqualTo(new[] { "bo", "cy" }));
            Assert.That(loop.Switch.OpponentButtons, Has.Count.EqualTo(2));
            Assert.That(loop.Header.Action.text, Is.EqualTo(RunLoop.ScoresLabel));

            loop.Pick(1);

            Assert.That(loop.Opponent, Is.EqualTo(1));
            Assert.That(root.MatchView.IsRunning, Is.True);

            loop.Watch(attacking: true);
            loop.Press();
            yield return null;

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Scoring));
            Assert.That(loop.Sheet.IsShown, Is.True);
            Assert.That(loop.Sheet.Metrics, Has.Count.EqualTo(loop.Score.Round.Count + loop.Score.Run.Count));

            foreach (VisualElement metric in loop.Sheet.Metrics)
            {
                Assert.That(metric.Query<VisualElement>(ScoreSheet.BarName).ToList(), Has.Count.EqualTo(3));
                Assert.That(metric.Q<Label>(ScoreSheet.DirectionName).text, Is.Not.Empty);
            }

            Settled(second);
            Settled(third);
            second.Advance();
            third.Advance();

            SameBars(loop.Score, second.Lobby.Score(), "The loop and a second client");

            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Building));
            Assert.That(loop.Wave, Is.EqualTo(2));

            Compose(root, loop.Run);
            loop.Press();
            loop.PollNow();

            Assert.That(loop.Wait.Waiting.text, Does.Contain("bo").And.Contain("cy"));
        }

        [UnityTest]
        public IEnumerator LongNamesStayInsideTheirColumnsOnTheScoreSheet()
        {
            MatchRoot root = Playfield();
            string folder = FreshFolder("long");
            RunLoop loop = root.BeginLobbyRun(
                TheMatchOnScreen.Seed, new LobbySeat(LongName, folder, 2), TheMatchOnScreen.Art());
            foreach (string name in new[] { "Wolfeschlegelsteinhausenberger", "Al", "Bo", "Cy", "Di" })
            {
                Run other = root.RunOn(TheMatchOnScreen.Seed);
                new LobbySession(new Lobby(other, name), new LobbyDirectory(folder)).Commit(Composed(other, build: true));
            }

            Compose(root, loop.Run);
            loop.Press();
            loop.PollNow();
            loop.Press();
            yield return null;
            yield return null;

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Scoring));

            Rect sheet = loop.Sheet.Sheet.worldBound;
            Rect panel = loop.Sheet.Document.rootVisualElement.worldBound;

            Assert.That(sheet.xMin, Is.GreaterThanOrEqualTo(panel.xMin - 1f));
            Assert.That(sheet.xMax, Is.LessThanOrEqualTo(panel.xMax + 1f));
            Assert.That(sheet.yMax, Is.LessThanOrEqualTo(panel.yMax + 1f));

            foreach (VisualElement metric in loop.Sheet.Metrics)
            {
                Assert.That(metric.worldBound.xMin, Is.GreaterThanOrEqualTo(sheet.xMin - 1f));
                Assert.That(metric.worldBound.xMax, Is.LessThanOrEqualTo(sheet.xMax + 1f));
            }

            foreach (VisualElement metric in loop.Sheet.Metrics)
            {
                foreach (VisualElement bar in metric.Query<VisualElement>(ScoreSheet.BarName).ToList())
                {
                    Label player = bar.Q<Label>(ScoreSheet.PlayerName);
                    Label value = bar.Q<Label>(ScoreSheet.ValueName);

                    Assert.That(bar.resolvedStyle.height, Is.GreaterThanOrEqualTo(ScoreSheet.RowHeight - 2f), "No row is squashed.");
                    Assert.That(player.worldBound.xMax, Is.LessThanOrEqualTo(value.worldBound.xMin + 1f));
                    Assert.That(value.worldBound.xMax, Is.LessThanOrEqualTo(metric.worldBound.xMax + 1f));
                }
            }
        }

        private string FreshFolder(string name)
        {
            string folder = Path.Combine(Scratch(), name);

            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            Directory.CreateDirectory(folder);

            return folder;
        }

        private static void Read(LobbySession session) => session.Take(session.Folder.Read(session.Stage));

        private static void Settled(LobbySession session)
        {
            while (!session.Settle(int.MaxValue))
            {
                Assert.That(session.Step, Is.EqualTo(LobbyStep.Settling), session.Problem);
            }
        }

        private static BuildPhase Composed(Run run, bool build)
        {
            ComposedRound round = ComposedRound.For(run);

            if (build)
            {
                Build(round, run);
            }

            return round.Phase;
        }

        private static void Compose(MatchRoot root, Run run) => Build(root.Composing, run);

        private static void Build(ComposedRound round, Run run)
        {
            foreach (BuildAction action in CoverThenUpgradeBot.Decide(run))
            {
                round.Do(action);
            }

            IReadOnlyList<UnitType> sendable = round.Sendable(round.Slots.Count);

            if (sendable.Count > 0 && round.CanAfford(sendable[0]))
            {
                round.Send(round.Slots.Count, sendable[0]);
            }
        }

        private static void SameBars(LobbyScore mine, LobbyScore theirs, string what)
        {
            SameMetrics(mine.Round, theirs.Round, what + ", this wave");
            SameMetrics(mine.Run, theirs.Run, what + ", the run");
        }

        private static void SameMetrics(IReadOnlyList<LobbyMetric> mine, IReadOnlyList<LobbyMetric> theirs, string what)
        {
            Assert.That(theirs.Count, Is.EqualTo(mine.Count), what);

            for (int metric = 0; metric < mine.Count; metric++)
            {
                Assert.That(theirs[metric].Name, Is.EqualTo(mine[metric].Name), what);
                Assert.That(theirs[metric].LowerIsBetter, Is.EqualTo(mine[metric].LowerIsBetter), what);
                Assert.That(theirs[metric].Bars.Count, Is.EqualTo(mine[metric].Bars.Count), what);

                for (int bar = 0; bar < mine[metric].Bars.Count; bar++)
                {
                    LobbyBar a = mine[metric].Bars[bar];
                    LobbyBar b = theirs[metric].Bars[bar];
                    string which = what + ", " + mine[metric].Name + ", " + a.Player;

                    Assert.That(b.Player, Is.EqualTo(a.Player), which);
                    Assert.That(b.Value, Is.EqualTo(a.Value), which);
                    Assert.That(b.Percentile, Is.EqualTo(a.Percentile), which);
                }

                Assert.That(Mine(mine[metric]), Is.EqualTo(1), what + ": exactly one bar is mine.");
            }
        }

        private static int Mine(LobbyMetric metric)
        {
            int mine = 0;

            foreach (LobbyBar bar in metric.Bars)
            {
                if (bar.IsMine) mine++;
            }

            return mine;
        }
    }
}
