using System.Diagnostics;
using System.Globalization;
using System.Text;
using Sim;

namespace Sim.Cli;

public static partial class Program
{
    private const string PuzzlesOption = "puzzles";

    private static readonly string[] PuzzleContentOptions =
    {
        ContentDirectoryOption,
        RunContentFiles.Units.Option,
        RunContentFiles.Upgrades.Option,
        RunContentFiles.Modifiers.Option,
        RunContentFiles.Orders.Option,
        RunContentFiles.Rules.Option,
        RunContentFiles.Terrain.Option,
    };

    private static string[] PuzzleUsage => new[]
    {
        string.Empty,
        "  puzzle-make  --seed <number> --kind hold|break --step <1-6> --id <1-99> --out <directory>",
        "               [--label <word>] [--tries <number>] (--content <directory> | each file named)",
        string.Empty,
        "         Draws one puzzle from the seed, proves it solvable by search and",
        "         writes it with its par answer. A seed it refuses moves on to the",
        "         next one, --tries times (one if left out). Runs at below-normal",
        "         priority on one thread.",
        string.Empty,
        "  puzzle-run   --puzzle <file> (--solution <file> | --script <file>) (--content ...)",
        string.Empty,
        "         Plays an answer to a puzzle and prints the verdict. --script is a",
        "         command script of one build row of wave 1.",
        string.Empty,
        "  puzzle-list  --puzzles <directory> [--content ...]",
        string.Empty,
        "         Lists the puzzles in a directory with their kinds and pars, and",
        "         with --content whether the content has moved under each.",
        string.Empty,
        "  puzzle-daily --date <yyyy-mm-dd> [--out <file>] (--content ...)",
        string.Empty,
        "         Makes the day's puzzle and says how long that took.",
    };

    private static int PuzzleMake(Arguments arguments)
    {
        LowerPriority();

        PuzzleContent content = PuzzleContentOf(arguments);
        ulong seed = arguments.RequiredUnsigned("seed");
        PuzzleKind kind = KindOf(arguments.Required("kind"));
        int step = arguments.Optional("step", 0, PuzzleMaker.FirstStep, PuzzleMaker.LastStep);
        int id = arguments.Optional("id", 0, 1, PuzzleMaker.DailyId - 1);
        int tries = arguments.Optional("tries", 1, 1, 1000);
        string? label = arguments.Optional("label");
        string folder = arguments.Required("out");

        if (step == 0 || id == 0)
        {
            throw new UsageException("'puzzle-make' needs --step and --id.");
        }

        for (int attempt = 0; attempt < tries; attempt++)
        {
            ulong tried = unchecked(seed + (ulong)attempt);
            Stopwatch clock = Stopwatch.StartNew();

            try
            {
                PuzzleMade made = label is null
                    ? PuzzleMaker.Make(content, tried, kind, step, id)
                    : PuzzleMaker.Make(content, tried, kind, step, id, label);

                Directory.CreateDirectory(folder);
                Write(Path.Combine(folder, Sim.Puzzle.FileNameOf(id)), made.Puzzle.ToText());
                Write(Path.Combine(folder, Sim.Puzzle.SolutionFileNameOf(id)), made.ParSolution.ToText());
                Console.Out.Write(
                    "made       " + made.Puzzle + " on seed " + tried.ToString(PlainText.Culture)
                    + ", first found " + made.FirstFound.ToString(PlainText.Culture)
                    + ", " + made.Evaluations.ToString(PlainText.Culture) + " rounds played in "
                    + clock.ElapsedMilliseconds.ToString(PlainText.Culture) + " ms\n");

                return 0;
            }
            catch (PuzzleRefusedException refused)
            {
                Console.Out.Write("refused    " + refused.Message + "\n");
            }
        }

        return Refuse("No puzzle was made in " + tries.ToString(PlainText.Culture) + " seeds.", withUsage: false);
    }

    private static int PuzzleRun(Arguments arguments)
    {
        PuzzleContent content = PuzzleContentOf(arguments);
        string puzzleFile = arguments.Required("puzzle");
        Sim.Puzzle puzzle = Sim.Puzzle.Parse(puzzleFile, File.ReadAllText(puzzleFile));
        PuzzleRound round = puzzle.Open(content);
        string? solution = arguments.Optional("solution");
        PuzzleVerdict verdict;

        if (solution is not null)
        {
            verdict = round.Judge(PuzzleSolution.Parse(solution, File.ReadAllText(solution)));
        }
        else
        {
            string script = arguments.Required("script");
            IReadOnlyList<RecordCommand> commands = CommandScript.Parse(script, File.ReadAllText(script));

            if (commands.Count != 1 || commands[0].Wave != Sim.Puzzle.SetupWave)
            {
                throw new UsageException("--script answers a puzzle with one build row of wave 1, and this one has " + commands.Count.ToString(PlainText.Culture) + ".");
            }

            verdict = round.Judge(commands[0].ToPhase());
        }

        Console.Out.Write(VerdictText(verdict));

        return 0;
    }

    private static int PuzzleList(Arguments arguments)
    {
        string folder = arguments.Required(PuzzlesOption);
        PuzzleContent? content = arguments.Given(ContentDirectoryOption) || arguments.Given(RunContentFiles.Units.Option)
            ? PuzzleContentOf(arguments)
            : null;
        var listed = new StringBuilder();

        foreach (string file in PuzzleFiles(folder))
        {
            Sim.Puzzle puzzle = Sim.Puzzle.Parse(Path.GetFileName(file), File.ReadAllText(file));
            string moved = string.Empty;

            if (content is not null)
            {
                try
                {
                    puzzle.Open(content);
                    moved = "  current";
                }
                catch (PuzzleContentMovedException)
                {
                    moved = "  CONTENT MOVED";
                }
            }

            listed.Append(puzzle.Id.ToString("00", CultureInfo.InvariantCulture))
                .Append("  ").Append(Sim.Puzzle.KindWord(puzzle.Kind).PadRight(6))
                .Append(puzzle.Label.PadRight(12))
                .Append("par ").Append(puzzle.Par.ToString(PlainText.Culture).PadRight(6))
                .Append("bronze ").Append(puzzle.Bronze.ToString(PlainText.Culture).PadRight(6))
                .Append("purse ").Append(puzzle.Purse.ToString(PlainText.Culture))
                .Append(moved)
                .Append('\n');
        }

        Console.Out.Write(listed.ToString());

        return 0;
    }

    private static int PuzzleDaily(Arguments arguments)
    {
        LowerPriority();

        PuzzleContent content = PuzzleContentOf(arguments);
        string date = arguments.Required("date");
        string[] parts = date.Split('-');

        if (parts.Length != 3
            || !int.TryParse(parts[0], NumberStyles.None, PlainText.Culture, out int year)
            || !int.TryParse(parts[1], NumberStyles.None, PlainText.Culture, out int month)
            || !int.TryParse(parts[2], NumberStyles.None, PlainText.Culture, out int day))
        {
            throw new UsageException("--date is '" + date + "', which is not written yyyy-mm-dd.");
        }

        Stopwatch clock = Stopwatch.StartNew();
        PuzzleMade made = PuzzleMaker.Daily(content, year, month, day);
        long took = clock.ElapsedMilliseconds;
        string? output = arguments.Optional("out");

        if (output is null)
        {
            Console.Out.Write(made.Puzzle.ToText());
        }
        else
        {
            Write(output, made.Puzzle.ToText());
        }

        Console.Out.Write("made       " + made.Puzzle + " in " + took.ToString(PlainText.Culture) + " ms\n");

        return 0;
    }

    private static IEnumerable<string> PuzzleFiles(string folder)
    {
        var files = new List<string>();

        foreach (string file in Directory.GetFiles(folder, "*" + Sim.Puzzle.FileExtension))
        {
            if (!file.EndsWith(Sim.Puzzle.SolutionExtension, StringComparison.Ordinal))
            {
                files.Add(file);
            }
        }

        files.Sort(StringComparer.Ordinal);

        return files;
    }

    private static string VerdictText(PuzzleVerdict verdict)
    {
        bool hold = verdict.Puzzle.Kind == PuzzleKind.Hold;

        return "puzzle     " + verdict.Puzzle + "\n"
            + "verdict    " + (verdict.Solved ? "solved" : "not solved") + ", " + verdict.Standing + "\n"
            + "score      " + verdict.Score.ToString(PlainText.Culture) + (hold ? " gold spent\n" : " leak cost dealt\n")
            + (hold
                ? "capstones  " + verdict.Second.ToString(PlainText.Culture) + " used\n"
                    + "orders     " + verdict.Third.ToString(PlainText.Culture) + " given\n"
                : "unspent    " + verdict.Second.ToString(PlainText.Culture) + " gold\n")
            + "par        " + verdict.Par.ToString(PlainText.Culture) + "\n"
            + "bronze     " + verdict.Bronze.ToString(PlainText.Culture) + "\n";
    }

    private static PuzzleKind KindOf(string word) =>
        word switch
        {
            "hold" => PuzzleKind.Hold,
            "break" => PuzzleKind.Break,
            _ => throw new UsageException("--kind is '" + word + "'; a puzzle is hold or break."),
        };

    private static PuzzleContent PuzzleContentOf(Arguments arguments) =>
        PuzzleContent.FromTexts(
            TextOf(arguments, RunContentFiles.Units),
            TextOf(arguments, RunContentFiles.Upgrades),
            TextOf(arguments, RunContentFiles.Modifiers),
            TextOf(arguments, RunContentFiles.Orders),
            TextOf(arguments, RunContentFiles.Rules),
            TextOf(arguments, RunContentFiles.Terrain));

    private static void LowerPriority()
    {
        try
        {
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
        catch (PlatformNotSupportedException)
        {
        }
    }
}
