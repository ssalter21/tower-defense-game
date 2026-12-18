using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sim;
using UnityEngine.UIElements;
using View;

namespace Tests.PlayMode
{
    public sealed class PuzzlePlayTests : ViewTest
    {
        private const int Hold = 1;

        private const int Break = 2;

        private const int WoundingPart = 6;

        private const string Player = "you";

        [Test]
        public void TheListShowsTheTwelveAndTodaysPuzzle()
        {
            Func<DateTime> today = PuzzleList.Today;
            PuzzleList.Today = BreakDay;

            try
            {
                MatchRoot root = Playfield();
                MainMenu menu = root.OpenMenu(TheMatchOnScreen.Seed, TheMatchOnScreen.Art(), new LaunchSettings { LobbyFolder = Folder() });

                Assert.That(menu.PuzzlesButton.text, Is.EqualTo(PuzzleWords.MenuLabel));

                menu.OpenPuzzles();
                menu.Puzzles.WaitUntilRead();

                Assert.That(menu.Puzzles.IsShown, Is.True);
                Assert.That(menu.Puzzles.Rows, Has.Count.EqualTo(PuzzleShelf.Count));
                Assert.That(menu.Puzzles.Entries.Select(entry => entry.Puzzle.Id), Is.EqualTo(Enumerable.Range(1, PuzzleShelf.Count)));
                Assert.That(menu.Puzzles.Rows.All(row => row.enabledSelf), Is.True, "Every puzzle is open from the start.");
                Assert.That(menu.Puzzles.Rows.Select(row => row.Q<Label>("Standing").text), Is.All.EqualTo(PuzzleWords.NotTried));
                Assert.That(menu.Puzzles.Daily, Is.Not.Null);
                Assert.That(menu.Puzzles.Daily.IsPlayable, Is.True);
                Assert.That(menu.Puzzles.Daily.Puzzle.Label, Is.EqualTo(PuzzleShelf.DailyLabel(BreakDay())));
                Assert.That(menu.Puzzles.DailyRow.enabledSelf, Is.True);
            }
            finally
            {
                PuzzleList.Today = today;
            }
        }

        [Test]
        public void AHoldShowsItsWaveFixedAndComposesNone()
        {
            PuzzleEntry entry = Entry(Hold);
            (MatchRoot root, RunLoop loop) = Open(entry);
            ComposedRound round = root.Composing;
            int slots = entry.Setup.Slots.Count(slot => !slot.IsEmpty);

            Assert.That(entry.Puzzle.Kind, Is.EqualTo(PuzzleKind.Hold));
            Assert.That(round.SendsNothing, Is.True);
            Assert.That(round.Sendable(0), Is.Empty);
            Assert.That(round.HasOffer, Is.False);
            Assert.That(root.Wave.Boxes, Has.Count.EqualTo(slots), "Every incoming slot, and no empty box to fill.");

            root.Wave.Open(0);

            Assert.That(root.Wave.IsListing, Is.False);
            Assert.That(loop.Picks, Is.Null);
            Assert.That(loop.Orders, Is.Not.Null);
            Assert.That(loop.Header.Goal.text, Is.EqualTo(PuzzleWords.Banner(entry.Puzzle)));
            Assert.That(loop.Header.Goal.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(loop.Gold, Is.EqualTo(entry.Puzzle.Purse));
            Assert.That(loop.ActionLabel, Is.EqualTo(PuzzleWords.TryIt));
        }

        [Test]
        public void ABreakShowsItsDefenseAndOffersOnlyItsRoster()
        {
            PuzzleEntry entry = Entry(Break);
            (MatchRoot root, RunLoop loop) = Open(entry);
            ComposedRound round = root.Composing;
            Board defense = entry.DefenseBoard;

            Assert.That(entry.Puzzle.Kind, Is.EqualTo(PuzzleKind.Break));
            Assert.That(round.BuildsNothing, Is.True);
            Assert.That(round.Roster.Select(creep => creep.Id), Is.EquivalentTo(entry.Puzzle.Sends));
            Assert.That(round.Sendable(0).Select(creep => creep.Id), Is.SubsetOf(entry.Puzzle.Sends));
            Assert.That(round.Palette, Is.Empty);
            Assert.That(round.Board.Count, Is.EqualTo(defense.Count));
            Assert.That(root.Building.Towers, Has.Count.EqualTo(defense.Count), "The defense stands on the board to be read.");
            Assert.That(round.PinnedOrders.Count(), Is.EqualTo(entry.Setup.Orders.Count()));
            Assert.That(round.CanOrderMore, Is.False);
            Assert.That(loop.Orders, Is.Null);
            Assert.That(loop.Picks, Is.Null);
        }

        [Test]
        public void TheParAnswerOfAHoldScoresPar() => ParScoresPar(Hold);

        [Test]
        public void TheParAnswerOfABreakScoresPar() => ParScoresPar(Break);

        private void ParScoresPar(int id)
        {
            PuzzleEntry entry = Entry(id);
            (MatchRoot root, RunLoop loop) = Open(entry);

            Try(root, loop, entry.ParAnswer);

            Assert.That(loop.Verdict.Solved, Is.True, entry.Puzzle.ToString());
            Assert.That(loop.Verdict.Score, Is.EqualTo(entry.Puzzle.Par));
            Assert.That(loop.Verdict.Standing, Is.EqualTo(PuzzleStanding.Par));
            Assert.That(loop.Sheet.IsShown, Is.True);
            Assert.That(loop.Sheet.Title.text, Is.EqualTo(PuzzleResult.Heading(loop.Verdict)));
            Assert.That(loop.Sheet.PuzzleResult.Score.text, Is.EqualTo(PuzzleWords.Score(entry.Puzzle, entry.Puzzle.Par)));
            Assert.That(loop.Sheet.PuzzleResult.Marks, Does.Contain(PuzzleWords.ParMark + " " + PuzzleWords.Number(entry.Puzzle.Par)));
            Assert.That(loop.Sheet.PuzzleResult.Marks, Does.Contain(PuzzleWords.BronzeMark + " " + PuzzleWords.Number(entry.Puzzle.Bronze)));
            Assert.That(loop.Sheet.PuzzleResult.ChartShown, Is.False, "One answer is marks alone, not an empty chart.");
            Assert.That(loop.Sheet.PuzzleResult.Answers.text, Is.EqualTo(PuzzleWords.OnlyYours));
            Assert.That(loop.Sheet.PuzzleResult.ParButton.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(new[] { loop.Sheet.PuzzleResult.RetryButton, loop.Sheet.PuzzleResult.ResetButton, loop.Sheet.PuzzleResult.ParButton, loop.Sheet.PuzzleResult.ListButton }.Select(button => button.panel), Is.All.Not.Null, "Every button is on the sheet.");
        }

        [Test]
        public void RetryKeepsTheTriedBoardAndResetRestoresTheStart()
        {
            PuzzleEntry entry = Entry(Hold);
            (MatchRoot root, RunLoop loop) = Open(entry);
            BuildPhase par = entry.ParAnswer;

            Try(root, loop, par);
            loop.Retry();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Building));
            Assert.That(root.Composing.Phase.Actions.Count(), Is.EqualTo(par.Actions.Count()));
            Assert.That(root.Composing.Phase.Orders.Count(), Is.EqualTo(par.Orders.Count()));
            Assert.That(root.Composing.Board.Count, Is.EqualTo(loop.Verdict.Report.Build.Board.Count));
            Assert.That(root.Building.Towers, Has.Count.EqualTo(root.Composing.Board.Count));
            Assert.That(root.Composing.LastRound, Is.Not.Null, "The tried round's figures are on the board.");

            loop.Press();
            loop.Press();
            loop.Reset();

            Assert.That(root.Composing.Phase.Actions, Is.Empty);
            Assert.That(root.Composing.Phase.Orders, Is.Empty);
            Assert.That(root.Composing.Board.Count, Is.EqualTo(entry.Round.StartingBoard.Count));
            Assert.That(loop.Gold, Is.EqualTo(entry.Puzzle.Purse));
        }

        [Test]
        public void AFailedHoldSaysWhatGotThroughAndWhatItCost()
        {
            PuzzleEntry entry = Entry(Hold);
            (MatchRoot root, RunLoop loop) = Open(entry);

            Try(root, loop, BuildPhase.Of().With(entry.ParAnswer.Actions.Take(WoundingPart).ToList()));

            Assert.That(loop.Verdict.Solved, Is.False);
            Assert.That(loop.Sheet.Title.text, Is.EqualTo(PuzzleWords.NotSolved));

            var leaks = PuzzleResult.LeaksOf(loop.Run);
            Sim.Match match = loop.Run.MatchAt(0, RunLoop.WatchedOpponent, attacking: false);
            match.Resolve();
            int full = match.LeakedBodies.Sum(body => loop.Run.Costs.PriceOf(Purchase.Unit(match.Wave.Orders[body.OrderIndex].Type.Id)));

            Assert.That(leaks, Is.Not.Empty);
            Assert.That(match.LeakedBodies.Any(body => body.Health < body.MaxHealth), Is.True, "A creep got through wounded.");
            Assert.That(leaks.Sum(leak => leak.Health), Is.LessThan(full), "A wounded creep costs the health it kept, not its price.");
            Assert.That(leaks.Sum(leak => leak.Health), Is.EqualTo(loop.Verdict.Report.Outcome.LeakCostTaken));
            Assert.That(loop.Sheet.PuzzleResult.Leaks, Has.Count.EqualTo(leaks.Count));
            Assert.That(loop.Sheet.PuzzleResult.ParButton.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(File.Exists(entry.OwnPath), Is.False, "An unsolved answer is not saved.");
        }

        [Test]
        public void ABestScoreIsSavedAndReadBack()
        {
            string folder = Folder();
            PuzzleEntry entry = Entry(Break, folder);
            (MatchRoot root, RunLoop loop) = Open(entry);

            Try(root, loop, entry.ParAnswer);

            Assert.That(loop.SavedBest, Is.True);
            Assert.That(File.Exists(entry.OwnPath), Is.True);
            Assert.That(Path.GetFileName(entry.OwnPath), Is.EqualTo(PuzzleSolution.FileNameOf(Break, Player)));

            PuzzleEntry again = Entry(Break, folder);

            Assert.That(again.Best, Is.Not.Null);
            Assert.That(again.Best.Score, Is.EqualTo(entry.Puzzle.Par));
            Assert.That(PuzzleList.StandingOf(again), Is.EqualTo(PuzzleWords.Best(again.Puzzle, PuzzleStanding.Par, entry.Puzzle.Par)));
            Assert.That(again.ShowsPar, Is.True);
        }

        [Test]
        public void TheHistogramOfThreeAnswersLightsThePlayers()
        {
            string folder = Folder();
            PuzzleEntry entry = Entry(Break, folder);
            BuildPhase par = entry.ParAnswer;

            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, PuzzleSolution.FileNameOf(Break, "ben")), PuzzleSolution.Of(entry.Puzzle, "ben", par).ToText());
            File.WriteAllText(Path.Combine(folder, PuzzleSolution.FileNameOf(Break, "cy")), PuzzleSolution.Of(entry.Puzzle, "cy", par).ToText());

            (MatchRoot root, RunLoop loop) = Open(entry);

            Try(root, loop, par);

            PuzzleResult result = loop.Sheet.PuzzleResult;

            Assert.That(loop.Scores.Solved, Is.EqualTo(3));
            Assert.That(result.ChartShown, Is.True);
            Assert.That(result.Answers.text, Does.StartWith(PuzzleWords.Held(3)));
            Assert.That(result.LitBin, Is.InRange(0, result.Bins.Count - 1));
            Assert.That(result.Bins[result.LitBin].style.backgroundColor.value, Is.EqualTo(ChromeTheme.Palette.Mine));
            Assert.That(result.Bins.Where((bin, index) => index != result.LitBin).Select(bin => bin.style.backgroundColor.value), Is.All.EqualTo(ChromeTheme.Palette.Bar));
        }

        [Test]
        public void ABestThatCannotBeSavedSaysWhyAndStillOffersThePar()
        {
            string blocked = Folder();
            Directory.CreateDirectory(Path.GetDirectoryName(blocked));
            File.WriteAllText(blocked, "a file where the folder would be");
            PuzzleEntry entry = Entry(Break, blocked);
            (MatchRoot root, RunLoop loop) = Open(entry);

            Try(root, loop, entry.ParAnswer);

            Assert.That(loop.Verdict.Solved, Is.True);
            Assert.That(loop.SavedBest, Is.False);
            Assert.That(loop.SaveProblem, Is.Not.Null.And.Not.Empty);
            Assert.That(loop.Sheet.PuzzleResult.Saved.text, Is.EqualTo(loop.SaveProblem));
            Assert.That(loop.Sheet.PuzzleResult.ParButton.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(entry.Best, Is.Null);
        }

        [Test]
        public void TheFolderIsJudgedOnceAndOnlyAChangedAnswerIsJudgedAgain()
        {
            string folder = Folder();
            PuzzleEntry entry = Entry(Break, folder);
            BuildPhase par = entry.ParAnswer;
            string ben = Path.Combine(folder, PuzzleSolution.FileNameOf(Break, "ben"));

            Directory.CreateDirectory(folder);
            File.WriteAllText(ben, PuzzleSolution.Of(entry.Puzzle, "ben", par).ToText());
            File.WriteAllText(Path.Combine(folder, PuzzleSolution.FileNameOf(Break, "cy")), PuzzleSolution.Of(entry.Puzzle, "cy", par).ToText());

            int before = PuzzleEntry.MarksJudged;

            Assert.That(entry.Scores().Solved, Is.EqualTo(2));
            Assert.That(PuzzleEntry.MarksJudged - before, Is.EqualTo(2));
            Assert.That(entry.Scores().Solved, Is.EqualTo(2));
            Assert.That(PuzzleEntry.MarksJudged - before, Is.EqualTo(2), "Unchanged answers are not judged again.");

            File.WriteAllText(ben, "not an answer");

            PuzzleScores changed = entry.Scores();

            Assert.That(PuzzleEntry.MarksJudged - before, Is.EqualTo(3));
            Assert.That(changed.Solved, Is.EqualTo(1));
            Assert.That(changed.Skipped, Is.EqualTo(1));
        }

        [Test]
        public void TodaysPuzzleIsCachedByDate()
        {
            string folder = Folder();
            string cache = PuzzleShelf.DailyCacheIn(folder);
            DateTime day = BreakDay();
            PuzzleContent content = PuzzleShelf.Content();

            PuzzleEntry made = PuzzleShelf.Daily(content, day, cache, folder, Player);
            string path = PuzzleShelf.DailyPath(cache, day);

            Assert.That(made.IsPlayable, Is.True);
            Assert.That(made.IsDaily, Is.True);
            Assert.That(File.Exists(path), Is.True);

            DateTime written = File.GetLastWriteTimeUtc(path);
            PuzzleEntry cached = PuzzleShelf.Daily(content, day, cache, folder, Player);

            Assert.That(File.GetLastWriteTimeUtc(path), Is.EqualTo(written), "Read back rather than made again.");
            Assert.That(cached.Puzzle.Identity, Is.EqualTo(made.Puzzle.Identity));
            Assert.That(cached.ParAnswer, Is.Not.Null);
            Assert.That(Path.GetFileName(cached.OwnPath), Is.EqualTo(PuzzleShelf.DailyLabel(day) + "-" + Player + PuzzleShelf.SolutionTail));
        }

        [Test]
        public void MovedContentIsSkippedAndSaysSo()
        {
            string folder = Folder();
            string puzzles = Path.Combine(folder, "shelf");
            Directory.CreateDirectory(puzzles);

            var texts = PuzzleShelf.Texts(PuzzleShelf.Directory);
            (string source, string text, string par) = texts[0];
            string moved = Regex.Replace(text, @"(?m)^(content\s+)[0-9A-Fa-f]{16}", "${1}0123456789ABCDEF");

            File.WriteAllText(Path.Combine(puzzles, "01.txt"), moved);
            File.WriteAllText(Path.Combine(puzzles, "02.txt"), texts[1].Text);

            PuzzleEntry entry = PuzzleEntry.Of(source, moved, par, PuzzleShelf.Content(), folder, Player);

            Assert.That(entry.IsPlayable, Is.False);
            Assert.That(entry.Problem, Is.EqualTo(PuzzleWords.Moved));

            Directory.CreateDirectory(Path.Combine(folder, "answers"));
            PuzzleEntry other = Entry(Break, Path.Combine(folder, "answers"));
            File.WriteAllText(other.OwnPath, texts[2].Par.Replace(" par\n", " " + Player + "\n").Replace(" par\r\n", " " + Player + "\r\n"));
            other.ReadBest();

            Assert.That(other.Best, Is.Null);
            Assert.That(other.BestProblem, Is.EqualTo(PuzzleWords.AnswerMoved));

            Func<DateTime> today = PuzzleList.Today;
            PuzzleList.Today = BreakDay;

            try
            {
                PuzzleList list = PuzzleList.Build(
                    Spawn("List").transform, puzzles, folder, Player, PuzzleShelf.DailyCacheIn(folder), PuzzleShelf.Content, _ => { });
                list.Open();
                list.WaitUntilRead();

                Assert.That(list.Rows, Has.Count.EqualTo(2));
                Assert.That(list.Rows[0].enabledSelf, Is.False);
                Assert.That(list.Rows[0].Q<Label>("Goal").text, Is.EqualTo(PuzzleWords.Moved));
                Assert.That(list.Rows[1].enabledSelf, Is.True);

                list.Choose(0);

                Assert.That(list.IsShown, Is.True, "A skipped puzzle does not open.");
            }
            finally
            {
                PuzzleList.Today = today;
            }
        }

        private static DateTime BreakDay()
        {
            var day = new DateTime(2026, 12, 18);

            while (PuzzleMaker.DaysFromCivil(day.Year, day.Month, day.Day) % 2 == 0)
            {
                day = day.AddDays(1);
            }

            return day;
        }

        private string Folder()
        {
            string folder = Path.Combine(Scratch(), Guid.NewGuid().ToString("N"));

            return folder;
        }

        private PuzzleEntry Entry(int id) => Entry(id, Folder());

        private static PuzzleEntry Entry(int id, string folder)
        {
            var found = PuzzleShelf.Texts(PuzzleShelf.Directory).First(text => text.Source == Puzzle.FileNameOf(id));
            PuzzleEntry entry = PuzzleEntry.Of(found.Source, found.Text, found.Par, PuzzleShelf.Content(), folder, Player);
            entry.ReadBest();

            Assert.That(entry.IsPlayable, Is.True, entry.Problem);

            return entry;
        }

        private (MatchRoot Root, RunLoop Loop) Open(PuzzleEntry entry)
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginPuzzle(entry, TheMatchOnScreen.Art());

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Building));

            return (root, loop);
        }

        private static void Try(MatchRoot root, RunLoop loop, BuildPhase answer)
        {
            if (answer != null)
            {
                root.Composing.Adopt(answer);
            }

            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Watching));
            Assert.That(loop.ActionLabel, Is.EqualTo(PuzzleWords.SeeResult));

            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Scoring));
            Assert.That(loop.ActionLabel, Is.EqualTo(PuzzleWords.Retry));

            loop.Sheet.Follow();
        }
    }
}
