using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Sim;

namespace View
{
    public sealed class PuzzleEntry
    {
        private PuzzleEntry(Puzzle puzzle, PuzzleRound round, string problem, string parText, string folder, string prefix, string player)
        {
            Puzzle = puzzle;
            Round = round;
            Problem = problem;
            ParText = parText;
            Folder = folder;
            Prefix = prefix;
            Player = player;
        }

        public Puzzle Puzzle { get; }

        public PuzzleRound Round { get; }

        public string Problem { get; }

        public string ParText { get; }

        public string Folder { get; }

        public string Prefix { get; }

        public string Player { get; }

        public bool IsPlayable => Round != null;

        public bool IsDaily => Puzzle != null && Puzzle.Id == PuzzleMaker.DailyId;

        public PuzzleVerdict Best { get; private set; }

        public string BestProblem { get; private set; }

        public string OwnPath => Path.Combine(Folder, Prefix + Player + PuzzleShelf.SolutionTail);

        public static PuzzleEntry Of(string source, string text, string parText, PuzzleContent content, string folder, string player)
        {
            Puzzle puzzle;

            try
            {
                puzzle = Puzzle.Parse(source, text);
            }
            catch (Exception fault) when (fault is SimulationException || fault is ContentException)
            {
                return new PuzzleEntry(null, null, PuzzleWords.Unreadable, parText, folder, string.Empty, player);
            }

            return Of(puzzle, parText, content, folder, player);
        }

        public static PuzzleEntry Of(Puzzle puzzle, string parText, PuzzleContent content, string folder, string player)
        {
            if (puzzle == null) throw new ArgumentNullException(nameof(puzzle));

            string prefix = PuzzleShelf.PrefixOf(puzzle);

            try
            {
                return new PuzzleEntry(puzzle, puzzle.Open(content), null, parText, folder, prefix, player);
            }
            catch (PuzzleContentMovedException)
            {
                return new PuzzleEntry(puzzle, null, PuzzleWords.Moved, parText, folder, prefix, player);
            }
        }

        public BuildPhase ParAnswer
        {
            get
            {
                if (ParText == null || !IsPlayable)
                {
                    return null;
                }

                try
                {
                    return PuzzleSolution.Parse(Puzzle.SolutionFileNameOf(Puzzle.Id), ParText).Answer;
                }
                catch (Exception fault) when (fault is SimulationException || fault is ContentException)
                {
                    return null;
                }
            }
        }

        public BuildPhase Setup => Puzzle.Setup.ToPhase();

        public Board DefenseBoard =>
            Setup.Resolve(
                Puzzle.SetupWave,
                WaveScript.Nothing,
                Round.Content.Ladder,
                Purse.Holding(SetupGold),
                SetupTokens,
                Round.Content.Costs,
                Round.Content.Types,
                Round.Map,
                Round.Content.Rules,
                Board.Empty).Board;

        private const int SetupGold = 1000000;

        private const int SetupTokens = 99;

        public PuzzleStanding Reached { get; private set; }

        public bool ShowsPar => ParAnswer != null && (Reached >= PuzzleStanding.Bronze || (Best != null && Best.Standing >= PuzzleStanding.Bronze));

        public void ReadBest()
        {
            Best = null;
            BestProblem = null;

            if (!IsPlayable || !File.Exists(OwnPath))
            {
                return;
            }

            try
            {
                PuzzleVerdict verdict = Round.Judge(PuzzleSolution.Parse(OwnPath, File.ReadAllText(OwnPath)));
                Best = verdict.Solved ? verdict : null;
            }
            catch (Exception fault) when (fault is SimulationException || fault is ContentException)
            {
                BestProblem = PuzzleWords.AnswerMoved;
            }
            catch (Exception fault) when (fault is IOException || fault is UnauthorizedAccessException)
            {
                BestProblem = PuzzleWords.AnswerUnreadable;
            }
        }

        public bool Record(PuzzleVerdict verdict)
        {
            if (verdict == null) throw new ArgumentNullException(nameof(verdict));

            if (verdict.Solved && verdict.Standing > Reached)
            {
                Reached = verdict.Standing;
            }

            if (!verdict.Solved || (Best != null && !Puzzle.Beats(verdict.Score, Best.Score)))
            {
                return false;
            }

            Directory.CreateDirectory(Folder);
            File.WriteAllText(OwnPath, PuzzleSolution.Of(Puzzle, Player, verdict.Answer).ToText());
            Best = verdict;
            BestProblem = null;

            return true;
        }

        public PuzzleScores Scores()
        {
            var marks = new List<PuzzleMark>();

            if (Directory.Exists(Folder))
            {
                foreach (string path in Directory.GetFiles(Folder, Prefix + "*" + PuzzleShelf.SolutionTail).OrderBy(path => path, StringComparer.Ordinal))
                {
                    marks.Add(MarkOf(path));
                }
            }

            return PuzzleScores.Of(Puzzle, marks);
        }

        public static int MarksJudged { get; private set; }

        private static readonly Dictionary<(string Path, DateTime Written, long Length, ulong Puzzle), PuzzleMark> Marked =
            new Dictionary<(string Path, DateTime Written, long Length, ulong Puzzle), PuzzleMark>();

        private PuzzleMark MarkOf(string path)
        {
            (string, DateTime, long, ulong) key;
            string text;

            try
            {
                var file = new FileInfo(path);
                key = (path, file.LastWriteTimeUtc, file.Length, Puzzle.Identity);

                if (Marked.TryGetValue(key, out PuzzleMark known))
                {
                    return known;
                }

                text = File.ReadAllText(path);
            }
            catch (Exception fault) when (fault is IOException || fault is UnauthorizedAccessException)
            {
                return PuzzleMark.Of(Round, path, string.Empty);
            }

            MarksJudged++;
            PuzzleMark mark = PuzzleMark.Of(Round, path, text);
            Marked[key] = mark;

            return mark;
        }
    }

    public static class PuzzleShelf
    {
        public const string FolderName = "puzzles";

        public const string SolutionsFolderName = "puzzles";

        public const string DailyFolderName = "daily";

        public const string SolutionTail = ".solution.txt";

        public const int Count = 12;

        public static string Directory => Path.Combine(StreamingContent.Directory, FolderName);

        public static string SolutionsIn(string lobbyFolder) => Path.Combine(lobbyFolder, SolutionsFolderName);

        public static string DailyCacheIn(string solutions) => Path.Combine(solutions, DailyFolderName);

        public static string PrefixOf(Puzzle puzzle) =>
            puzzle.Id == PuzzleMaker.DailyId
                ? puzzle.Label + "-"
                : puzzle.Id.ToString("00", CultureInfo.InvariantCulture) + "-";

        public static string PlayerOf(LaunchSettings launch) => launch?.FilingName ?? "you";

        public static PuzzleContent Content() =>
            PuzzleContent.FromTexts(
                Text(StreamingContent.UnitsFileName),
                Text(StreamingContent.UpgradesFileName),
                Text(StreamingContent.ModifiersFileName),
                Text(StreamingContent.OrdersFileName),
                Text(StreamingContent.RulesetFileName),
                Text(StreamingContent.TerrainFileName));

        public static IReadOnlyList<(string Source, string Text, string Par)> Texts(string directory)
        {
            var texts = new List<(string, string, string)>();

            foreach (string path in System.IO.Directory.GetFiles(directory, "*" + Puzzle.FileExtension).OrderBy(path => path, StringComparer.Ordinal))
            {
                if (path.EndsWith(Puzzle.SolutionExtension, StringComparison.Ordinal))
                {
                    continue;
                }

                string par = path.Substring(0, path.Length - Puzzle.FileExtension.Length) + Puzzle.SolutionExtension;
                texts.Add((Path.GetFileName(path), File.ReadAllText(path), File.Exists(par) ? File.ReadAllText(par) : null));
            }

            return texts;
        }

        public static IReadOnlyList<PuzzleEntry> Read(
            IReadOnlyList<(string Source, string Text, string Par)> texts,
            PuzzleContent content,
            string folder,
            string player)
        {
            var entries = new List<PuzzleEntry>();

            foreach ((string source, string text, string par) in texts)
            {
                PuzzleEntry entry = PuzzleEntry.Of(source, text, par, content, folder, player);
                entry.ReadBest();
                entries.Add(entry);
            }

            return entries;
        }

        public static string DailyLabel(DateTime day) =>
            "daily-" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static string DailyPath(string cache, DateTime day) => Path.Combine(cache, DailyLabel(day) + Puzzle.FileExtension);

        public static PuzzleEntry Daily(PuzzleContent content, DateTime day, string cache, string folder, string player)
        {
            string path = DailyPath(cache, day);
            string parPath = Path.Combine(cache, DailyLabel(day) + Puzzle.SolutionExtension);

            if (File.Exists(path) && File.Exists(parPath))
            {
                PuzzleEntry cached = PuzzleEntry.Of(Path.GetFileName(path), File.ReadAllText(path), File.ReadAllText(parPath), content, folder, player);

                if (cached.IsPlayable)
                {
                    cached.ReadBest();

                    return cached;
                }
            }

            PuzzleMade made = PuzzleMaker.Daily(content, day.Year, day.Month, day.Day);
            string puzzleText = made.Puzzle.ToText();
            string parText = made.ParSolution.ToText();

            System.IO.Directory.CreateDirectory(cache);
            Settle(parPath, parText);
            Settle(path, puzzleText);

            PuzzleEntry entry = PuzzleEntry.Of(made.Puzzle, parText, content, folder, player);
            entry.ReadBest();

            return entry;
        }

        private static void Settle(string path, string text)
        {
            string written = path + "." + Guid.NewGuid().ToString("N") + ".part";

            try
            {
                File.WriteAllText(written, text);
                if (File.Exists(path))
                {
                    File.Replace(written, path, null);
                }
                else
                {
                    File.Move(written, path);
                }
            }
            catch (Exception fault) when (fault is IOException || fault is UnauthorizedAccessException)
            {
                if (File.Exists(written))
                {
                    File.Delete(written);
                }
            }
        }

        private static string Text(string fileName) => File.ReadAllText(StreamingContent.PathOf(fileName));
    }
}
