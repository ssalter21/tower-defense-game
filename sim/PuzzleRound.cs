using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sim
{
    public enum PuzzleStanding
    {
        Unsolved = 0,
        Solved = 1,
        Bronze = 2,
        Par = 3,
        BeyondPar = 4,
    }

    public sealed class PuzzleVerdict
    {
        internal PuzzleVerdict(Puzzle puzzle, Run run, BuildPhase answer, RoundReport report, bool solved, int score, int second, int third)
        {
            Puzzle = puzzle;
            Run = run;
            Answer = answer;
            Report = report;
            Solved = solved;
            Score = score;
            Second = second;
            Third = third;
            Standing = solved ? puzzle.StandingOf(score) : PuzzleStanding.Unsolved;
        }

        public Puzzle Puzzle { get; }

        public Run Run { get; }

        public BuildPhase Answer { get; }

        public RoundReport Report { get; }

        public bool Solved { get; }

        public int Score { get; }

        public int Second { get; }

        public int Third { get; }

        public PuzzleStanding Standing { get; }

        public int Par => Puzzle.Par;

        public int Bronze => Puzzle.Bronze;

        public override string ToString() =>
            (Solved ? "solved" : "unsolved")
            + ", score "
            + Score.ToString(CultureInfo.InvariantCulture)
            + " ("
            + Standing.ToString()
            + "; par "
            + Par.ToString(CultureInfo.InvariantCulture)
            + ", bronze "
            + Bronze.ToString(CultureInfo.InvariantCulture)
            + ")";
    }

    public sealed class PuzzleRound
    {
        private const int SetupGold = 1000000;

        private const int SetupTokens = 99;

        internal PuzzleRound(Puzzle puzzle, PuzzleContent content, HexMap map)
        {
            Puzzle = puzzle;
            Content = content;
            Map = map;

            Build setup = puzzle.Setup.ToPhase().Resolve(
                Puzzle.SetupWave,
                WaveScript.Nothing,
                content.Ladder,
                Sim.Purse.Holding(SetupGold),
                SetupTokens,
                content.Costs,
                content.Types,
                map,
                content.Rules,
                Board.Empty);

            if (puzzle.Kind == PuzzleKind.Hold)
            {
                StartingBoard = setup.Board.Unpaid();
                Opponent = RoundOrders.Of(TowerLayout.Nothing, setup.Wave);
            }
            else
            {
                StartingBoard = Board.Empty;
                Opponent = RoundOrders.Of(setup.Layout, WaveScript.Nothing);
            }
        }

        public Puzzle Puzzle { get; }

        public PuzzleContent Content { get; }

        public HexMap Map { get; }

        public Board StartingBoard { get; }

        public RoundOrders Opponent { get; }

        public Run Fresh() =>
            new Run(
                Map,
                Content.Rules,
                Content.Types,
                Content.Ladder,
                Opponent,
                Puzzle.Seed,
                StartingBoard,
                Puzzle.Purse,
                Puzzle.Capstones,
                Puzzle.Picks);

        public RoundForecast Forecast(BuildPhase answer)
        {
            RequireFits(answer);

            return Fresh().Forecast(answer);
        }

        public PuzzleVerdict Judge(BuildPhase answer)
        {
            RequireFits(answer);

            Run run = Fresh();
            RoundReport report = run.Advance(answer);

            if (Puzzle.Kind == PuzzleKind.Hold)
            {
                return new PuzzleVerdict(
                    Puzzle,
                    run,
                    answer,
                    report,
                    report.Outcome.LeakCostTaken == 0,
                    report.Build.Spent,
                    report.Build.CapstoneTokensSpent,
                    answer.Orders.Count);
            }

            return new PuzzleVerdict(
                Puzzle,
                run,
                answer,
                report,
                report.Outcome.LeakCostDealt > 0,
                report.Outcome.LeakCostDealt,
                report.Build.Purse.Gold,
                0);
        }

        public PuzzleVerdict Judge(PuzzleSolution solution)
        {
            if (solution is null)
            {
                throw new ArgumentNullException(nameof(solution));
            }

            if (solution.PuzzleId != Puzzle.Id || solution.PuzzleIdentity != Puzzle.Identity)
            {
                throw new SimulationException(
                    "A solution to puzzle "
                    + solution.PuzzleId.ToString(CultureInfo.InvariantCulture)
                    + " stamped "
                    + solution.PuzzleIdentity.ToString("X16", CultureInfo.InvariantCulture)
                    + " was handed to "
                    + Puzzle.ToString()
                    + ", stamped "
                    + Puzzle.Identity.ToString("X16", CultureInfo.InvariantCulture)
                    + ". A solution answers the one puzzle it was played against.");
            }

            return Judge(solution.Answer);
        }

        public void RequireFits(BuildPhase answer)
        {
            if (answer is null)
            {
                throw new ArgumentNullException(nameof(answer));
            }

            if (answer.Picks.Count > 0)
            {
                throw new SimulationException(
                    "A puzzle answer picks a modifier. A puzzle's picks in force are part of the puzzle, so its answer picks nothing.");
            }

            if (Puzzle.Kind == PuzzleKind.Hold)
            {
                for (int index = 0; index < answer.Slots.Count; index++)
                {
                    if (!answer.Slots[index].IsEmpty)
                    {
                        throw new SimulationException(
                            "A hold puzzle's answer sends a wave. Holding is building: place, upgrade, merge, sell and give orders, and send nothing.");
                    }
                }

                return;
            }

            if (answer.Actions.Count > 0 || answer.Orders.Count > 0)
            {
                throw new SimulationException(
                    "A break puzzle's answer builds or gives orders. Breaking is composing the wave: its slots, its counts and its delays, and nothing on the board.");
            }

            for (int index = 0; index < answer.Slots.Count && Puzzle.Sends.Count > 0; index++)
            {
                WaveSlot slot = answer.Slots[index];
                bool listed = false;

                for (int creep = 0; creep < Puzzle.Sends.Count; creep++)
                {
                    listed |= Puzzle.Sends[creep] == slot.TypeId;
                }

                if (!slot.IsEmpty && !listed)
                {
                    throw new SimulationException(
                        "A break puzzle's answer sends creep "
                        + slot.TypeId.ToString(CultureInfo.InvariantCulture)
                        + ", which is not one of the creeps this puzzle lets its player send.");
                }
            }
        }
    }

    public sealed class PuzzleSolution
    {
        public const int Layout = 1;

        private const string LayoutWord = "layout";

        private const string SolutionWord = "solution";

        private PuzzleSolution(int puzzleId, ulong identity, string player, BuildPhase answer)
        {
            PuzzleId = puzzleId;
            PuzzleIdentity = identity;
            Player = player;
            Answer = answer;
        }

        public int PuzzleId { get; }

        public ulong PuzzleIdentity { get; }

        public string Player { get; }

        public BuildPhase Answer { get; }

        public static PuzzleSolution Of(Puzzle puzzle, string player, BuildPhase answer)
        {
            if (puzzle is null)
            {
                throw new ArgumentNullException(nameof(puzzle));
            }

            if (answer is null)
            {
                throw new ArgumentNullException(nameof(answer));
            }

            DataText.Label("solution", 0, "the player's name", player ?? throw new ArgumentNullException(nameof(player)));

            return new PuzzleSolution(puzzle.Id, puzzle.Identity, player, answer);
        }

        public static string FileNameOf(int puzzleId, string player) =>
            puzzleId.ToString("00", CultureInfo.InvariantCulture) + "-" + LobbyNaming.RequireIdentity(player) + ".solution.txt";

        public static PuzzleSolution Parse(string source, string text)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            string[] lines = DataText.SplitLines(text ?? throw new ArgumentNullException(nameof(text)));
            int? layout = null;
            int? id = null;
            ulong identity = 0;
            string player = string.Empty;

            foreach (DataText.Row row in DataText.Rows(source, text))
            {
                if (string.Equals(row.Keyword, LayoutWord, StringComparison.Ordinal))
                {
                    DataText.RequireFieldCount(source, row.Line, LayoutWord, 2, row.Fields);
                    layout = DataText.IntegerInRange(source, row.Line, "the layout", row.Fields[1], Layout, Layout);
                    lines[row.Line - 1] = string.Empty;
                }
                else if (string.Equals(row.Keyword, SolutionWord, StringComparison.Ordinal))
                {
                    DataText.RequireFieldCount(source, row.Line, SolutionWord, 4, row.Fields);
                    id = DataText.IntegerInRange(source, row.Line, "the puzzle id", row.Fields[1], 1, 99);
                    identity = DataText.Hex64(source, row.Line, "the puzzle stamp", row.Fields[2]);
                    player = DataText.Label(source, row.Line, "the player's name", row.Fields[3]);
                    lines[row.Line - 1] = string.Empty;
                }
            }

            if (!layout.HasValue || !id.HasValue)
            {
                throw new ContentException(source, 0, "has no 'layout' row or no 'solution' row, and a solution names its puzzle.");
            }

            IReadOnlyList<RecordCommand> commands = CommandScript.Parse(source, string.Join("\n", lines));

            if (commands.Count != 1 || commands[0].Wave != Puzzle.SetupWave)
            {
                throw new ContentException(source, 0, "answers more than one round. A puzzle is one round, so a solution is one build row of wave 1.");
            }

            return new PuzzleSolution(id.Value, identity, player, commands[0].ToPhase());
        }

        public string ToText() =>
            "layout     "
            + Layout.ToString(CultureInfo.InvariantCulture)
            + "\nsolution   "
            + PuzzleId.ToString(CultureInfo.InvariantCulture)
            + " "
            + PuzzleIdentity.ToString("X16", CultureInfo.InvariantCulture)
            + " "
            + Player
            + "\n"
            + PlayedScript.Of(new[] { Answer });
    }

    public sealed class PuzzleScores
    {
        private readonly int[] _scores;

        private PuzzleScores(int[] scores, int unsolved, int skipped)
        {
            _scores = scores;
            Unsolved = unsolved;
            Skipped = skipped;
        }

        public IReadOnlyList<int> Scores => _scores;

        public int Unsolved { get; }

        public int Skipped { get; }

        public static PuzzleScores Of(PuzzleRound round, IReadOnlyList<string> records)
        {
            if (round is null)
            {
                throw new ArgumentNullException(nameof(round));
            }

            if (records is null)
            {
                throw new ArgumentNullException(nameof(records));
            }

            var marks = new PuzzleMark[records.Count];

            for (int index = 0; index < records.Count; index++)
            {
                marks[index] = PuzzleMark.Of(round, "solution " + index.ToString(CultureInfo.InvariantCulture), records[index]);
            }

            return Of(round.Puzzle, marks);
        }

        public static PuzzleScores Of(Puzzle puzzle, IReadOnlyList<PuzzleMark> marks)
        {
            if (puzzle is null)
            {
                throw new ArgumentNullException(nameof(puzzle));
            }

            if (marks is null)
            {
                throw new ArgumentNullException(nameof(marks));
            }

            var scores = new List<int>();
            int unsolved = 0;
            int skipped = 0;

            for (int index = 0; index < marks.Count; index++)
            {
                if (marks[index].Skipped)
                {
                    skipped++;
                }
                else if (!marks[index].Solved)
                {
                    unsolved++;
                }
                else
                {
                    Insert(scores, marks[index].Score, puzzle);
                }
            }

            return new PuzzleScores(scores.ToArray(), unsolved, skipped);
        }

        public int Solved => _scores.Length;

        public int BetterThan(Puzzle puzzle, int score)
        {
            if (puzzle is null)
            {
                throw new ArgumentNullException(nameof(puzzle));
            }

            int better = 0;

            for (int index = 0; index < _scores.Length; index++)
            {
                if (puzzle.Beats(_scores[index], score))
                {
                    better++;
                }
            }

            return better;
        }

        private static void Insert(List<int> scores, int score, Puzzle puzzle)
        {
            int at = scores.Count;

            while (at > 0 && puzzle.Beats(score, scores[at - 1]))
            {
                at--;
            }

            scores.Insert(at, score);
        }
    }

    public readonly struct PuzzleMark
    {
        private PuzzleMark(bool skipped, bool solved, int score)
        {
            Skipped = skipped;
            Solved = solved;
            Score = score;
        }

        public bool Skipped { get; }

        public bool Solved { get; }

        public int Score { get; }

        public static PuzzleMark Of(PuzzleRound round, string source, string record)
        {
            if (round is null)
            {
                throw new ArgumentNullException(nameof(round));
            }

            try
            {
                PuzzleVerdict verdict = round.Judge(PuzzleSolution.Parse(source, record ?? string.Empty));

                return new PuzzleMark(false, verdict.Solved, verdict.Solved ? verdict.Score : 0);
            }
            catch (ContentException)
            {
                return new PuzzleMark(true, false, 0);
            }
            catch (SimulationException)
            {
                return new PuzzleMark(true, false, 0);
            }
        }
    }
}
