using System;
using System.Globalization;
using Sim;

namespace View
{
    public static class PuzzleWords
    {
        public const string MenuLabel = "Puzzles";

        public const string ListTitle = "Puzzles";

        public const string ListHint = "Every puzzle is open. Each is one wave with everything fixed but your answer.";

        public const string Reading = "Reading the puzzles…";

        public const string Daily = "Today's puzzle";

        public const string Making = "Making today's puzzle…";

        public const string CouldNotMake = "Today's puzzle could not be made: ";

        public const string Moved = "Made under different content, so it is skipped. Make it again to play it.";

        public const string Unreadable = "This puzzle file can't be read, so it is skipped.";

        public const string AnswerMoved = "Your saved answer no longer plays under this content, so it is skipped.";

        public const string AnswerUnreadable = "Your saved answer can't be read just now, so it is skipped.";

        public const string CouldNotRead = "The puzzles could not be read: ";

        public const string Back = "Back";

        public const string Play = "Play";

        public const string TryIt = "Try it";

        public const string SeeResult = "See the result";

        public const string Retry = "Retry";

        public const string Reset = "Reset";

        public const string ShowPar = "Show par answer";

        public const string BackToList = "Back to list";

        public const string Solved = "Solved";

        public const string NotSolved = "Not solved";

        public const string NotTried = "Not tried";

        public const string YourBest = "Your best ";

        public const string IncomingWave = "Incoming wave";

        public const string GotThrough = "Got through";

        public const string ParMark = "Par";

        public const string BronzeMark = "Bronze";

        public const string YouMark = "You";

        public const string Answers = "Answers in the folder";

        public const string OnlyYours = "Only your answer so far. Friends who share your lobby folder add theirs.";

        public const string NoneYet = "No solved answers in the folder yet.";

        public const string Saved = "Saved as your best.";

        public const string NotBetter = "Your best stays as it was.";

        public static string KindName(PuzzleKind kind) => kind == PuzzleKind.Hold ? "Hold" : "Break";

        public static string Goal(PuzzleKind kind) =>
            kind == PuzzleKind.Hold
                ? "Let nothing through, spending as little gold as you can."
                : "Get creeps through, taking as much health as you can.";

        public static string Measure(PuzzleKind kind) =>
            kind == PuzzleKind.Hold ? "gold spent, lower is better" : "health taken, higher is better";

        public static string Unit(PuzzleKind kind) => kind == PuzzleKind.Hold ? " gold spent" : " health taken";

        public static string Banner(Puzzle puzzle) =>
            KindName(puzzle.Kind)
            + ": "
            + Goal(puzzle.Kind)
            + "  Score: "
            + Measure(puzzle.Kind)
            + ".  Par "
            + Number(puzzle.Par)
            + ", bronze "
            + Number(puzzle.Bronze)
            + ".";

        public static string Title(Puzzle puzzle) =>
            puzzle.Id == PuzzleMaker.DailyId ? Daily : "Puzzle " + Number(puzzle.Id);

        public static string Label(Puzzle puzzle) => puzzle.Label.Replace('-', ' ');

        public static string DayOf(Puzzle puzzle) =>
            DateTime.TryParseExact(puzzle.Label, "'daily-'yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime day)
                ? day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)
                : Label(puzzle);

        public static string Score(Puzzle puzzle, int score) => Number(score) + Unit(puzzle.Kind);

        public static string Standing(PuzzleStanding standing)
        {
            switch (standing)
            {
                case PuzzleStanding.BeyondPar: return "Beyond par";
                case PuzzleStanding.Par: return "Par";
                case PuzzleStanding.Bronze: return "Bronze";
                case PuzzleStanding.Solved: return "Solved";
                default: return "Unsolved";
            }
        }

        public static string Best(Puzzle puzzle, PuzzleStanding standing, int score) =>
            YourBest + Standing(standing).ToLowerInvariant() + ", " + Score(puzzle, score);

        public static string Missed(Puzzle puzzle, long taken) =>
            puzzle.Kind == PuzzleKind.Hold ? taken.ToString("N0", CultureInfo.InvariantCulture) + " health got through" : "Nothing got through";

        public static string Seconds(Puzzle puzzle, int second, int third) =>
            puzzle.Kind == PuzzleKind.Hold
                ? "Capstones used " + Number(second) + "   Orders given " + Number(third)
                : "Gold left " + Number(second);

        public static string Leak(string creep, int count, int health) =>
            Number(count) + " × " + creep + ", " + Number(health) + " health";

        public static string Held(int answers) =>
            Number(answers) + (answers == 1 ? " answer" : " answers") + " in the folder";

        public static string Ahead(int better) =>
            better == 0 ? "Nobody in the folder beats it." : Number(better) + (better == 1 ? " answer beats it." : " answers beat it.");

        public static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

        public static string Words() =>
            string.Join(", ", MenuLabel, ListHint, Reading, Daily, Making, CouldNotMake, Moved, Unreadable, AnswerMoved, AnswerUnreadable, CouldNotRead, Saved, NotBetter, NoneYet, "health got through", "Nothing got through", TryIt, SeeResult, Retry, Reset, ShowPar, BackToList, Solved, NotSolved, NotTried, IncomingWave, GotThrough, ParMark, BronzeMark, OnlyYours, KindName(PuzzleKind.Hold), KindName(PuzzleKind.Break), Goal(PuzzleKind.Hold), Goal(PuzzleKind.Break));
    }
}
