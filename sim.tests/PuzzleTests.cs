namespace Sim.Tests;

public static class ThePuzzles
{
    public const int FirstHold = 1;

    public const int FirstBreak = 2;

    public const int WoundingPart = 6;

    public static string Directory => Path.Combine(RepoLayout.ContentDirectory, "puzzles");

    public static PuzzleContent Content() => Content(TheOrders.RunTypes());

    public static PuzzleContent Content(UnitTypeTable types)
    {
        UpgradeLadder ladder = TheLadder.Committed(types);

        return PuzzleContent.Of(
            types,
            ladder,
            TheRuleset.Committed(),
            TerrainRules.Parse(File.ReadAllText(RepoLayout.TerrainFile)));
    }

    public static PuzzleContent ContentOf(Func<string[], string, string[]> rewrite)
    {
        UnitTypeTable roster = TheRun.RetabledTypes(rewrite);
        UpgradeLadder ladder = UpgradeLadder.Parse(File.ReadAllText(RepoLayout.UpgradesFile), roster);
        UnitTypeTable types = roster
            .WithLadder(ladder)
            .WithModifiers(ModifierTable.Parse(File.ReadAllText(RepoLayout.ModifiersFile)))
            .WithOrders(TheOrders.Committed());

        return PuzzleContent.Of(types, ladder, TheRuleset.Committed(), TerrainRules.Parse(File.ReadAllText(RepoLayout.TerrainFile)));
    }

    public static string TextOf(int id) => File.ReadAllText(Path.Combine(Directory, Puzzle.FileNameOf(id)));

    public static Puzzle Committed(int id) => Puzzle.Parse(Puzzle.FileNameOf(id), TextOf(id));

    public static PuzzleSolution ParOf(int id) =>
        PuzzleSolution.Parse(Puzzle.SolutionFileNameOf(id), File.ReadAllText(Path.Combine(Directory, Puzzle.SolutionFileNameOf(id))));

    public static string[] CommittedFiles() =>
        System.IO.Directory.GetFiles(Directory, "*" + Puzzle.FileExtension)
            .Where(file => !file.EndsWith(Puzzle.SolutionExtension, StringComparison.Ordinal))
            .OrderBy(file => file, StringComparer.Ordinal)
            .ToArray();
}

public sealed class PuzzleFileTests
{
    [Fact]
    public void A_committed_puzzle_reads_back_from_its_own_writing()
    {
        Puzzle puzzle = ThePuzzles.Committed(ThePuzzles.FirstHold);
        Puzzle again = Puzzle.Parse(puzzle.ToText());

        Assert.Equal(puzzle.ToText(), again.ToText());
        Assert.Equal(puzzle.Identity, again.Identity);
        Assert.Equal(PuzzleKind.Hold, puzzle.Kind);
        Assert.Equal(ThePuzzles.FirstHold, puzzle.Id);
    }

    [Theory]
    [InlineData("par ", "", "no 'par' row")]
    [InlineData("map ", "map 1\nmap ", "second 'map' row")]
    [InlineData("build    1", "build    2", "one build row of wave 1")]
    public void A_puzzle_file_that_says_too_little_or_too_much_is_refused(string find, string replace, string expected)
    {
        string text = Spelled(ThePuzzles.TextOf(ThePuzzles.FirstHold), find, replace);

        ContentException refused = Assert.Throws<ContentException>(() => Puzzle.Parse("puzzle", text));

        Assert.Contains(expected, refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("puzzle", "puzzle 1 x guard", "the puzzle's kind")]
    [InlineData("bronze", "bronze 1", "The bronze line is the looser")]
    [InlineData("sends", "sends 1", "hold puzzle with a 'sends' row")]
    public void A_puzzle_row_spelled_wrong_is_refused(string row, string written, string expected)
    {
        string text = Rewritten(ThePuzzles.TextOf(ThePuzzles.FirstHold), line => line.StartsWith(row == "sends" ? "content" : row, StringComparison.Ordinal) ? (row == "sends" ? line + "\n" : string.Empty) + written : line);

        ContentException refused = Assert.Throws<ContentException>(() => Puzzle.Parse("puzzle", text));

        Assert.Contains(expected, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_hold_puzzle_that_sends_nothing_and_a_break_puzzle_that_sends_a_wave_are_refused()
    {
        string hold = Rewritten(ThePuzzles.TextOf(ThePuzzles.FirstHold), line => line.StartsWith("build", StringComparison.Ordinal) ? "build 1" : line);
        string broken = Rewritten(ThePuzzles.TextOf(ThePuzzles.FirstBreak), line => line.StartsWith("build", StringComparison.Ordinal) ? "build 1 1 5" : line);

        Assert.Contains("sends nothing", Assert.Throws<ContentException>(() => Puzzle.Parse("puzzle", hold)).Message, StringComparison.Ordinal);
        Assert.Contains("sends a wave", Assert.Throws<ContentException>(() => Puzzle.Parse("puzzle", broken)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_puzzle_made_under_other_content_says_so_when_it_is_opened()
    {
        string text = Rewritten(ThePuzzles.TextOf(ThePuzzles.FirstHold), line => line.StartsWith("content", StringComparison.Ordinal) ? "content    0123456789ABCDEF" : line);

        PuzzleContentMovedException moved = Assert.Throws<PuzzleContentMovedException>(() => Puzzle.Parse("puzzle", text).Open(ThePuzzles.Content()));

        Assert.Contains("Make the puzzle again", moved.Message, StringComparison.Ordinal);
        Assert.Equal(ThePuzzles.Committed(ThePuzzles.FirstHold).Stamp, moved.Found);
    }

    private static string Spelled(string text, string find, string replace)
    {
        int at = text.IndexOf("\n" + find, StringComparison.Ordinal);

        Assert.True(at >= 0, "No '" + find + "' row to respell.");

        if (replace.Length == 0)
        {
            int end = text.IndexOf('\n', at + 1);

            return text.Substring(0, at) + text.Substring(end);
        }

        return text.Substring(0, at + 1) + replace + text.Substring(at + 1 + find.Length);
    }

    private static string Rewritten(string text, Func<string, string> line) =>
        string.Join("\n", text.Split('\n').Select(line));
}

public sealed class PuzzlePlayTests
{
    [Fact]
    public void A_hold_puzzle_is_solved_by_its_par_answer_and_not_by_an_empty_board()
    {
        PuzzleRound round = ThePuzzles.Committed(ThePuzzles.FirstHold).Open(ThePuzzles.Content());

        PuzzleVerdict par = round.Judge(ThePuzzles.ParOf(ThePuzzles.FirstHold));
        PuzzleVerdict nothing = round.Judge(BuildPhase.Of());

        Assert.True(par.Solved);
        Assert.Equal(round.Puzzle.Par, par.Score);
        Assert.Equal(PuzzleStanding.Par, par.Standing);
        Assert.Equal(par.Report.Build.Spent, par.Score);
        Assert.False(nothing.Solved);
        Assert.Equal(PuzzleStanding.Unsolved, nothing.Standing);
        Assert.Equal(0, nothing.Score);
    }

    [Fact]
    public void Selling_a_tower_a_hold_puzzle_starts_with_refunds_nothing_so_gold_spent_never_goes_below_zero()
    {
        string text = ThePuzzles.TextOf(ThePuzzles.FirstHold).Replace("build    1   1 12", "build    1   1 12\nplace    1  35  13 7", StringComparison.Ordinal);
        PuzzleRound round = Puzzle.Parse("puzzle", text).Open(ThePuzzles.Content());

        PuzzleVerdict sold = round.Judge(BuildPhase.Of().With(BuildAction.Of(ActionKind.Sell, 35, 13, 7)));

        Assert.Single(round.StartingBoard.Placements);
        Assert.Equal(0, sold.Score);
        Assert.Equal(round.Puzzle.Purse, sold.Report.Build.Purse.Gold);
    }

    [Fact]
    public void A_hold_that_lets_wounded_creeps_through_is_charged_by_the_health_they_kept()
    {
        PuzzleRound round = ThePuzzles.Committed(ThePuzzles.FirstHold).Open(ThePuzzles.Content());
        BuildPhase answer = BuildPhase.Of().With(ThePuzzles.ParOf(ThePuzzles.FirstHold).Answer.Actions.Take(ThePuzzles.WoundingPart).ToList());

        PuzzleVerdict verdict = round.Judge(answer);
        Match match = verdict.Run.MatchAt(0, 0, attacking: false);
        match.Resolve();
        IReadOnlyList<LeakedBody> leaked = match.LeakedBodies;
        int[] prices = leaked.Select(body => round.Content.Costs.PriceOf(Purchase.Unit(match.Wave.Orders[body.OrderIndex].Type.Id))).ToArray();

        Assert.False(verdict.Solved);
        Assert.Contains(leaked, body => body.Health < body.MaxHealth);
        Assert.Equal(verdict.Report.Outcome.LeakCostTaken, leaked.Select((body, index) => body.CostAt(prices[index])).Sum());
        Assert.True(verdict.Report.Outcome.LeakCostTaken < prices.Sum());
    }

    [Fact]
    public void A_hold_answer_that_sends_a_wave_and_a_break_answer_that_builds_are_refused()
    {
        PuzzleRound hold = ThePuzzles.Committed(ThePuzzles.FirstHold).Open(ThePuzzles.Content());
        PuzzleRound broken = ThePuzzles.Committed(ThePuzzles.FirstBreak).Open(ThePuzzles.Content());

        Assert.Throws<SimulationException>(() => hold.Judge(BuildPhase.Of(WaveSlot.Of(1, 3))));
        Assert.Throws<SimulationException>(() => broken.Judge(BuildPhase.Of().With(BuildAction.Of(ActionKind.Place, 3, 0, 0))));
    }

    [Fact]
    public void A_break_puzzle_scores_the_leak_cost_a_wave_deals_and_its_par_answer_deals_par()
    {
        PuzzleRound round = ThePuzzles.Committed(ThePuzzles.FirstBreak).Open(ThePuzzles.Content());

        PuzzleVerdict par = round.Judge(ThePuzzles.ParOf(ThePuzzles.FirstBreak));
        PuzzleVerdict one = round.Judge(BuildPhase.Of(WaveSlot.Of(round.Puzzle.Sends[0], 1)));

        Assert.True(par.Solved);
        Assert.Equal(round.Puzzle.Par, par.Score);
        Assert.Equal(par.Report.Outcome.LeakCostDealt, par.Score);
        Assert.Equal(par.Report.Build.Purse.Gold, par.Second);
        Assert.True(one.Score < par.Score);
        Assert.False(round.Puzzle.Beats(one.Score, par.Score));
    }

    [Fact]
    public void Retrying_a_puzzle_plays_the_same_round_and_the_forecast_agrees_with_it()
    {
        PuzzleRound round = ThePuzzles.Committed(ThePuzzles.FirstHold).Open(ThePuzzles.Content());
        BuildPhase answer = ThePuzzles.ParOf(ThePuzzles.FirstHold).Answer;

        PuzzleVerdict first = round.Judge(answer);
        PuzzleVerdict second = round.Judge(answer);
        RoundForecast foreseen = round.Forecast(answer);

        Assert.Equal(first.Report.Outcome, second.Report.Outcome);
        Assert.Equal(first.Report.Outcome, foreseen.Outcome);
        Assert.Equal(0, RoundReview.Of(first.Run, 0).Leaked);
    }

    [Fact]
    public void A_solution_reads_back_from_its_text_and_replays_from_a_command_stream_to_the_same_score()
    {
        Puzzle puzzle = ThePuzzles.Committed(ThePuzzles.FirstHold);
        PuzzleRound round = puzzle.Open(ThePuzzles.Content());
        PuzzleSolution par = ThePuzzles.ParOf(ThePuzzles.FirstHold);
        PuzzleSolution again = PuzzleSolution.Parse("again", PuzzleSolution.Of(puzzle, "sam", par.Answer).ToText());

        Assert.Equal("sam", again.Player);
        Assert.Equal(puzzle.Identity, again.PuzzleIdentity);
        Assert.Equal(round.Judge(par).Score, round.Judge(again).Score);

        Run played = round.Fresh();
        byte[] bytes = CommandStream.Of(played, new[] { RecordCommand.Of(Puzzle.SetupWave, par.Answer) }).ToBytes();
        IReadOnlyList<RoundReport> replayed = CommandStream.FromBytes(bytes).Replay(played);

        Assert.Equal(round.Judge(par).Report.Outcome, replayed[0].Outcome);
        Assert.Equal(puzzle.Par, replayed[0].Build.Spent);
    }

    [Fact]
    public void A_solution_to_another_puzzle_is_refused()
    {
        PuzzleRound round = ThePuzzles.Committed(ThePuzzles.FirstHold).Open(ThePuzzles.Content());

        Assert.Throws<SimulationException>(() => round.Judge(ThePuzzles.ParOf(ThePuzzles.FirstBreak)));
    }

    [Fact]
    public void A_solution_file_is_named_by_the_lobby_spelling_of_its_player_and_a_name_with_nothing_to_spell_is_refused()
    {
        Assert.Equal("01-sam-o-neil-com1.solution.txt", PuzzleSolution.FileNameOf(1, "Sam O'Neil: \\com1?"));
        Assert.Equal("02-player-1a2b.solution.txt", PuzzleSolution.FileNameOf(2, "player-1a2b"));
        Assert.Throws<SimulationException>(() => PuzzleSolution.FileNameOf(1, "?*/"));
    }

    [Fact]
    public void A_folder_of_solutions_gives_the_verified_scores_best_first_and_counts_what_it_skipped()
    {
        Puzzle puzzle = ThePuzzles.Committed(ThePuzzles.FirstHold);
        PuzzleRound round = puzzle.Open(ThePuzzles.Content());
        BuildPhase par = ThePuzzles.ParOf(ThePuzzles.FirstHold).Answer;
        BuildPhase dearer = par.With(Enumerable.Range(0, round.Map.Width)
            .Select(across => (across, other: 0))
            .Concat(Enumerable.Range(0, round.Map.Width).Select(across => (across, other: round.Map.Height - 1)))
            .Where(cell => round.Map.IsBuildable(cell.across, cell.other)
                && par.Actions.All(action => action.Column != cell.across || action.Row != cell.other))
            .Take(1)
            .Select(cell => BuildAction.Of(ActionKind.Place, 3, cell.across, cell.other))
            .ToArray());

        var records = new[]
        {
            PuzzleSolution.Of(puzzle, "worse", dearer).ToText(),
            PuzzleSolution.Of(puzzle, "best", par).ToText(),
            PuzzleSolution.Of(puzzle, "nothing", BuildPhase.Of()).ToText(),
            "layout 1\nsolution 1 0000000000000000 stale\nbuild 1\n",
            "this is not a solution",
            ThePuzzles.ParOf(ThePuzzles.FirstBreak).ToText(),
        };

        PuzzleScores scores = PuzzleScores.Of(round, records);
        int worse = round.Judge(dearer).Score;

        Assert.True(worse > puzzle.Par);
        Assert.Equal(new[] { puzzle.Par, worse }, scores.Scores);
        Assert.Equal(1, scores.Unsolved);
        Assert.Equal(3, scores.Skipped);
        Assert.Equal(1, scores.BetterThan(puzzle, worse));
    }
}

public sealed class CommittedPuzzleTests
{
    [Fact]
    public void The_committed_set_is_twelve_puzzles_six_of_each_kind_alternating_from_a_hold()
    {
        Puzzle[] set = ThePuzzles.CommittedFiles()
            .Select(file => Puzzle.Parse(Path.GetFileName(file), File.ReadAllText(file)))
            .ToArray();

        Assert.Equal(Enumerable.Range(1, 12), set.Select(puzzle => puzzle.Id));
        Assert.All(set, puzzle => Assert.Equal(puzzle.Id % 2 == 1 ? PuzzleKind.Hold : PuzzleKind.Break, puzzle.Kind));
        Assert.All(set, puzzle => Assert.Equal(Puzzle.FileNameOf(puzzle.Id), Puzzle.FileNameOf(puzzle.Id)));
    }

    [Fact]
    public void Every_committed_puzzle_is_current_and_its_par_answer_solves_it_at_par()
    {
        PuzzleContent content = ThePuzzles.Content();

        foreach (string file in ThePuzzles.CommittedFiles())
        {
            Puzzle puzzle = Puzzle.Parse(Path.GetFileName(file), File.ReadAllText(file));
            PuzzleVerdict verdict = puzzle.Open(content).Judge(ThePuzzles.ParOf(puzzle.Id));

            Assert.True(verdict.Solved, puzzle + " is not solved by its par answer.");
            Assert.Equal(puzzle.Par, verdict.Score);
            Assert.Equal(PuzzleStanding.Par, verdict.Standing);
            Assert.Equal(puzzle.ToText(), File.ReadAllText(file).Replace("\r\n", "\n"));
        }
    }
}

public sealed class PuzzleMakerTests
{
    [Fact]
    public void The_generator_makes_the_same_puzzle_from_the_same_seed_and_proves_its_par()
    {
        PuzzleContent content = ThePuzzles.Content();

        PuzzleMade one = PuzzleMaker.Make(content, 101, PuzzleKind.Break, 1, ThePuzzles.FirstBreak);
        PuzzleMade other = PuzzleMaker.Make(content, 101, PuzzleKind.Break, 1, ThePuzzles.FirstBreak);

        Assert.Equal(one.Puzzle.ToText(), other.Puzzle.ToText());
        Assert.Equal(ThePuzzles.Committed(ThePuzzles.FirstBreak).ToText(), one.Puzzle.ToText());
        Assert.Throws<PuzzleRefusedException>(() => PuzzleMaker.Make(content, 100, PuzzleKind.Break, 1, ThePuzzles.FirstBreak));
        Assert.Equal(PlayedScript.Of(new[] { one.ParAnswer }), PlayedScript.Of(new[] { other.ParAnswer }));
        Assert.Equal(one.Puzzle.Par, one.Puzzle.Open(content).Judge(one.ParAnswer).Score);
    }

    [Fact]
    public void The_generator_refuses_a_wave_nothing_can_hold()
    {
        PuzzleContent content = ThePuzzles.ContentOf((fields, role) => role == "moving" ? TheRun.WithField(fields, 4, 100000000) : fields);

        PuzzleRefusedException refused = Assert.Throws<PuzzleRefusedException>(() => PuzzleMaker.Make(content, 1, PuzzleKind.Hold, 1, 1));

        Assert.Contains("could not hold", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_generator_refuses_a_wave_one_cheap_tower_holds()
    {
        PuzzleContent content = ThePuzzles.ContentOf((fields, role) => role == "moving" ? TheRun.WithField(fields, 4, 1) : fields);

        PuzzleRefusedException refused = Assert.Throws<PuzzleRefusedException>(() => PuzzleMaker.Make(content, 1, PuzzleKind.Hold, 1, 1));

        Assert.Contains("trivially held", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_generator_refuses_a_defense_nothing_gets_through()
    {
        PuzzleContent content = ThePuzzles.ContentOf((fields, role) => role == "moving" ? TheRun.WithField(TheRun.WithField(fields, 4, 1), 5, 1) : fields);

        PuzzleRefusedException refused = Assert.Throws<PuzzleRefusedException>(() => PuzzleMaker.Make(content, 101, PuzzleKind.Break, 1, ThePuzzles.FirstBreak));

        Assert.Contains("got anything through", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_generator_refuses_a_defense_any_creep_sent_alone_breaks()
    {
        PuzzleContent content = ThePuzzles.ContentOf((fields, role) => role == "moving" ? TheRun.WithField(fields, 4, 100000000) : fields);

        PuzzleRefusedException refused = Assert.Throws<PuzzleRefusedException>(() => PuzzleMaker.Make(content, 101, PuzzleKind.Break, 1, ThePuzzles.FirstBreak));

        Assert.Contains("trivially broken", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(2026, 12, 18)]
    [InlineData(2026, 12, 19)]
    [InlineData(2027, 1, 1)]
    public void The_daily_for_a_date_is_a_proved_puzzle_whose_kind_alternates_by_the_day(int year, int month, int day)
    {
        PuzzleContent content = ThePuzzles.Content();
        PuzzleMade daily = PuzzleMaker.Daily(content, year, month, day);
        long days = PuzzleMaker.DaysFromCivil(year, month, day);

        Assert.Equal(days % 2 == 0 ? PuzzleKind.Hold : PuzzleKind.Break, daily.Puzzle.Kind);
        Assert.Equal(PuzzleMaker.DailyId, daily.Puzzle.Id);
        Assert.Equal($"daily-{year:0000}-{month:00}-{day:00}", daily.Puzzle.Label);
        Assert.Equal(daily.Puzzle.Par, daily.Puzzle.Open(content).Judge(daily.ParAnswer).Score);
    }

    [Fact]
    public void Days_are_counted_from_the_first_of_january_1970()
    {
        Assert.Equal(0, PuzzleMaker.DaysFromCivil(1970, 1, 1));
        Assert.Equal(20805, PuzzleMaker.DaysFromCivil(2026, 12, 18));
        Assert.Equal(11016, PuzzleMaker.DaysFromCivil(2000, 2, 29));
        Assert.Throws<SimulationException>(() => PuzzleMaker.DaysFromCivil(2026, 2, 29));
        Assert.Throws<SimulationException>(() => PuzzleMaker.DaysFromCivil(2026, 4, 31));
    }
}

public sealed class PuzzleCommandLineTests
{
    [Fact]
    public void The_puzzle_list_names_every_committed_puzzle_as_current()
    {
        CommandLineResult listed = TheCommandLine.Invoke(
            "puzzle-list", "--puzzles", ThePuzzles.Directory, "--content", RepoLayout.ContentDirectory).Succeeded();

        Assert.Equal(12, listed.Output.Split('\n').Count(line => line.EndsWith("current", StringComparison.Ordinal)));
    }

    [Fact]
    public void The_puzzle_run_verb_plays_a_par_answer_to_par()
    {
        CommandLineResult played = TheCommandLine.Invoke(
            "puzzle-run",
            "--puzzle", Path.Combine(ThePuzzles.Directory, Puzzle.FileNameOf(ThePuzzles.FirstHold)),
            "--solution", Path.Combine(ThePuzzles.Directory, Puzzle.SolutionFileNameOf(ThePuzzles.FirstHold)),
            "--content", RepoLayout.ContentDirectory).Succeeded();

        Assert.Contains("verdict    solved, Par", played.Output, StringComparison.Ordinal);
    }
}
