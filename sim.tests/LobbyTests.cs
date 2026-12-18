namespace Sim.Tests;

public class LobbyTests
{
    [Theory]
    [InlineData("Sam", "sam")]
    [InlineData("sam", "sam")]
    [InlineData("SAM", "sam")]
    [InlineData("S.A.M", "s-a-m")]
    [InlineData("  Ann  Lee!! ", "ann-lee")]
    [InlineData("sam-2", "sam-2")]
    [InlineData("Zoë", "zo")]
    [InlineData("CON", "con-")]
    [InlineData("lpt1", "lpt1-")]
    [InlineData("a.b..c", "a-b-c")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123", "abcdefghijklmnopqrstuvwx")]
    [InlineData("abcdefghijklmnopqrstuvw x", "abcdefghijklmnopqrstuvwx")]
    public void A_name_is_filed_under_one_spelling_every_machine_derives(string name, string identity)
    {
        Assert.Equal(identity, LobbyNaming.IdentityOf(name));
        Assert.Equal(identity, LobbyNaming.IdentityOf(identity));
        Assert.True(LobbyNaming.IsCanonical(identity));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("!!!")]
    [InlineData("李")]
    public void A_name_with_nothing_to_file_it_under_is_refused(string name)
    {
        Assert.Null(LobbyNaming.IdentityOf(name));
        Assert.Throws<SimulationException>(() => new Lobby(TheRun.Fresh(), name));
    }

    [Theory]
    [InlineData("sam", 1, "sam.stage-01.round")]
    [InlineData("sam-2", 3, "sam-2.stage-03.round")]
    [InlineData("con-", 10, "con-.stage-10.round")]
    [InlineData("ann", 100, "ann.stage-100.round")]
    public void A_file_name_says_whose_round_it_is_and_at_which_stage(string identity, int stage, string file)
    {
        Assert.Equal(file, LobbyNaming.FileName(identity, stage));
        Assert.True(LobbyNaming.TryParse(file, out string parsed, out int at));
        Assert.Equal(identity, parsed);
        Assert.Equal(stage, at);
    }

    [Theory]
    [InlineData("sam.stage-1.round")]
    [InlineData("sam.stage-001.round")]
    [InlineData("Sam.stage-01.round")]
    [InlineData("sam.stage-00.round")]
    [InlineData("sam.stage-01.ROUND")]
    [InlineData("sam.stage-01.round.tmp")]
    [InlineData(".stage-01.round")]
    [InlineData("sam.stage-.round")]
    [InlineData("sam.stage-0x.round")]
    [InlineData("0123456789ABCDEF.round")]
    [InlineData("sam stage-01.round")]
    public void A_file_not_named_the_one_way_is_nobody_s_round(string file)
    {
        Assert.False(LobbyNaming.TryParse(file, out _, out _));
    }

    [Fact]
    public void A_name_that_begins_another_name_is_still_a_different_player()
    {
        Assert.True(LobbyNaming.TryParse(LobbyNaming.FileName("sam", 2), out string first, out _));
        Assert.True(LobbyNaming.TryParse(LobbyNaming.FileName("sam-2", 2), out string second, out _));
        Assert.True(LobbyNaming.TryParse(LobbyNaming.FileName("sams", 2), out string third, out _));

        Assert.Equal(new[] { "sam", "sam-2", "sams" }, new[] { first, second, third });
    }

    [Fact]
    public void Settings_read_a_name_and_a_folder_and_keep_every_line_they_do_not_know()
    {
        string text =
            "# written by hand\r\n"
            + "name   Sam Salter\r\n"
            + "folder D:\\Shared Drive\\td lobby\r\n"
            + "\r\n"
            + "window-x 40\r\n"
            + "master-volume 80\r\n";

        LobbySettings settings = LobbySettings.Parse(text);

        Assert.Equal("Sam Salter", settings.Name);
        Assert.Equal("sam-salter", settings.Identity);
        Assert.Equal("D:\\Shared Drive\\td lobby", settings.Folder);
        Assert.Equal("40", settings.Value("window-x"));
        Assert.Equal("80", settings.Value(LobbySettings.MasterVolumeKey));
        Assert.Null(settings.Value(LobbySettings.MusicVolumeKey));
        Assert.True(settings.IsComplete);

        LobbySettings changed = settings
            .With(LobbySettings.MasterVolumeKey, "55")
            .With(LobbySettings.FullscreenKey, "on");

        Assert.Equal(
            "# written by hand\n"
            + "name   Sam Salter\n"
            + "folder D:\\Shared Drive\\td lobby\n"
            + "\n"
            + "window-x 40\n"
            + "master-volume 55\n"
            + "fullscreen on\n",
            changed.ToText());

        Assert.Equal(changed.ToText(), LobbySettings.Parse(changed.ToText()).ToText());
        Assert.Equal("80", settings.Value(LobbySettings.MasterVolumeKey));
    }

    [Fact]
    public void Settings_read_three_volumes_as_whole_percentages_and_fall_back_on_anything_else()
    {
        LobbySettings settings = LobbySettings.Parse("# mine\nmaster-volume 80\nmusic-volume loud\neffects-volume 250\nwindow-x 40\n");

        Assert.Equal(80, settings.Volume(LobbySettings.MasterVolumeKey, 50));
        Assert.Equal(60, settings.Volume(LobbySettings.MusicVolumeKey, 60));
        Assert.Equal(100, settings.Volume(LobbySettings.EffectsVolumeKey, 80));
        Assert.Equal(70, LobbySettings.Empty.Volume(LobbySettings.EffectsVolumeKey, 70));

        LobbySettings changed = settings.WithVolume(LobbySettings.MusicVolumeKey, -5).WithVolume(LobbySettings.EffectsVolumeKey, 35);

        Assert.Equal(0, changed.Volume(LobbySettings.MusicVolumeKey, 60));
        Assert.Equal(35, LobbySettings.Parse(changed.ToText()).Volume(LobbySettings.EffectsVolumeKey, 80));
        Assert.Equal("# mine\nmaster-volume 80\nmusic-volume 0\neffects-volume 35\nwindow-x 40\n", changed.ToText());
    }

    [Fact]
    public void Settings_with_no_name_or_no_folder_say_they_are_not_ready()
    {
        Assert.False(LobbySettings.Empty.IsComplete);
        Assert.Equal("name\nfolder\n", LobbySettings.Empty.ToText());
        Assert.False(LobbySettings.Empty.With(LobbySettings.NameKey, "Sam").IsComplete);
        Assert.False(LobbySettings.Empty.With(LobbySettings.NameKey, "!!").With(LobbySettings.FolderKey, "x").IsComplete);
        Assert.True(LobbySettings.Empty.With(LobbySettings.NameKey, "Sam").With(LobbySettings.FolderKey, "x").IsComplete);
        Assert.Equal("x", LobbySettings.Parse("folder w\nfolder x\n").Folder);
        Assert.Throws<SimulationException>(() => LobbySettings.Empty.With(LobbySettings.NameKey, "a\nfolder b"));
        Assert.Throws<SimulationException>(() => LobbySettings.Empty.With("two words", "x"));
    }

    [Fact]
    public void A_round_is_never_written_over_another_player_s_and_a_collision_is_refused()
    {
        var folder = new TheLobby();
        Lobby sam = TheLobby.Player("Sam", 1);
        Lobby other = TheLobby.Player("sam", 2);
        LobbyRound first = sam.Round(TheLobby.Decision(sam));
        LobbyRound second = other.Round(TheLobby.Decision(other, creep: 1));

        Assert.Equal(first.FileName, second.FileName);
        Assert.Equal(LobbyWrite.Write, folder.Write(first));
        Assert.Equal(LobbyWrite.AlreadyThere, folder.Write(first));
        Assert.Equal(LobbyWrite.Taken, folder.Write(second));
        Assert.Equal(first.Bytes, folder[first.FileName]);
        Assert.Contains("never written over", second.Taken);
    }

    [Fact]
    public void A_player_who_builds_nothing_and_sends_nothing_commits_and_is_met_and_scored()
    {
        var folder = new TheLobby();
        Lobby ann = TheLobby.Player("ann", 1);
        Lobby bob = TheLobby.Player("bob", 2);
        BuildPhase idle = TheBuild.BuyingNothing(ann.Run);
        LobbyRound empty = ann.Round(idle);

        Assert.True(empty.IsStorable);
        Assert.Null(empty.Refusal);
        Assert.Equal(LobbyWrite.Write, folder.Write(empty));

        BuildPhase busy = folder.Commit(bob);

        Assert.True(ann.Barrier(folder.Files).IsClear);
        Assert.True(bob.Barrier(folder.Files).IsClear);

        LobbyMember met = Assert.Single(bob.FieldAt(1).Others);

        Assert.Equal("ann", met.Player);
        Assert.Equal(0, met.Orders.Defense.Count);
        Assert.Equal(0, met.Orders.Wave.Count);

        RoundReport annReport = ann.Advance(idle);
        RoundReport bobReport = bob.Advance(busy);

        Assert.Equal(0, annReport.Outcome.LeakCostDealt);
        Assert.True(bobReport.Outcome.LeakCostDealt > 0);
        Assert.Equal(bobReport.Outcome.LeakCostDealt, annReport.Outcome.LeakCostTaken);
        Assert.Equal(0, bobReport.Outcome.LeakCostTaken);
        Assert.Equal(Bars(ann.Score()), Bars(bob.Score()));
    }

    [Fact]
    public void A_wall_with_no_towers_behind_a_wave_is_a_round_the_folder_holds()
    {
        var folder = new TheLobby();
        Lobby ann = TheLobby.Player("ann", 1);
        Lobby bob = TheLobby.Player("bob", 2);
        BuildPhase open = TheBuild.Shopping(ann.Run);

        folder.Commit(ann, open);
        folder.Commit(bob);

        Assert.True(bob.Barrier(folder.Files).IsClear);

        RoundOrders read = Assert.Single(bob.FieldAt(1).Others).Orders;

        Assert.Equal(0, read.Defense.Count);
        Assert.True(read.Wave.Count > 0);
        Assert.Throws<RecordException>(
            () => GhostRecord.FromBytes(GhostRecord.Of(ann.Run.Map, read.Defense, ann.Run.Types, 0).ToBytes()));
    }

    [Fact]
    public void Every_pairing_is_resolved_once_however_often_a_stage_is_advanced_scored_and_waited_on()
    {
        var folder = new TheLobby();
        Lobby[] lobby = { TheLobby.Player("ann", 1), TheLobby.Player("bob", 2), TheLobby.Player("cat", 3) };
        int pairings = lobby.Length * (lobby.Length - 1);

        BuildPhase[] phases = lobby.Select(player => folder.Commit(player)).ToArray();

        Assert.All(lobby, player => Assert.True(player.Barrier(folder.Files).IsClear));
        Assert.All(lobby, player => Assert.Equal(0, player.MatchesResolved));

        for (int index = 0; index < lobby.Length; index++)
        {
            lobby[index].Advance(phases[index]);

            Assert.Equal(2 * (lobby.Length - 1), lobby[index].MatchesResolved);
        }

        folder.PlayStage(lobby);

        foreach (Lobby player in lobby)
        {
            player.Score(1);
            player.Score(2);
            player.Score();
            player.OutcomeThrough(player.Me, 2);
            player.Barrier(1, folder.Files);
            player.Barrier(2, folder.Files);

            Assert.Equal(2 * pairings, player.MatchesResolved);
            Assert.Equal(2 * pairings, player.MatchesToResolve);
            Assert.True(player.IsSettled);
        }
    }

    [Fact]
    public void A_stage_settled_a_few_ticks_at_a_time_scores_what_it_scores_all_at_once()
    {
        var slow = new TheLobby();
        var fast = new TheLobby();
        Lobby[] settling = { TheLobby.Player("ann", 1), TheLobby.Player("bob", 2), TheLobby.Player("cat", 3) };
        Lobby[] blocking = { TheLobby.Player("ann", 1), TheLobby.Player("bob", 2), TheLobby.Player("cat", 3) };

        BuildPhase[] phases = settling.Select(player => slow.Commit(player)).ToArray();

        Assert.All(settling, player => Assert.True(player.Barrier(slow.Files).IsClear));

        Lobby sam = settling[0];
        int calls = 0;
        int resolved = 0;

        while (!sam.Settle(200))
        {
            Assert.InRange(sam.MatchesResolved, resolved, sam.MatchesToResolve - 1);
            resolved = sam.MatchesResolved;
            calls++;
        }

        Assert.True(calls > sam.MatchesToResolve, "Every match settled inside one budget, so nothing was spread out.");
        Assert.True(sam.IsSettled);
        Assert.True(sam.Settle(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => sam.Settle(-1));

        for (int index = 0; index < settling.Length; index++)
        {
            settling[index].Advance(phases[index]);
        }

        fast.PlayStage(blocking);

        Assert.Equal(Bars(blocking[0].Score()), Bars(sam.Score()));
        Assert.Equal(sam.MatchesToResolve, sam.MatchesResolved);
    }

    [Fact]
    public void A_lobby_of_one_waits_for_somebody_else_to_join()
    {
        var folder = new TheLobby();
        Lobby sam = TheLobby.Player("sam", 1);

        folder.Commit(sam);

        LobbyBarrier barrier = sam.Barrier(folder.Files);

        Assert.False(barrier.IsClear);
        Assert.Empty(barrier.WaitingFor);
        Assert.Equal(1, barrier.MorePlayersNeeded);
        Assert.Equal(0, sam.Cleared);
    }

    [Fact]
    public void The_barrier_names_who_is_still_being_waited_for()
    {
        var folder = new TheLobby();
        Lobby ann = TheLobby.Player("ann", 1);
        Lobby bob = TheLobby.Player("bob", 2);
        Lobby cat = TheLobby.Player("cat", 3);

        folder.PlayStage(ann, bob, cat);
        folder.Commit(ann);

        LobbyBarrier barrier = ann.Barrier(folder.Files);

        Assert.False(barrier.IsClear);
        Assert.Equal(new[] { "bob", "cat" }, barrier.WaitingFor);
        Assert.Equal("stage 2: waiting for bob, cat", barrier.ToString());

        folder.Commit(cat);

        Assert.Equal(new[] { "bob" }, ann.Barrier(folder.Files).WaitingFor);
    }

    [Fact]
    public void Everyone_present_at_stage_one_is_waited_for_and_my_own_round_has_to_be_there_too()
    {
        var folder = new TheLobby();
        Lobby ann = TheLobby.Player("ann", 1);
        Lobby bob = TheLobby.Player("bob", 2);

        folder.Commit(bob);

        Assert.Equal(new[] { "ann" }, ann.Barrier(folder.Files).WaitingFor);

        folder.Commit(ann);

        LobbyBarrier clear = ann.Barrier(folder.Files);

        Assert.True(clear.IsClear);
        Assert.Equal("stage 1: clear, against 1 (bob)", clear.ToString());
    }

    [Fact]
    public void A_half_written_round_is_not_there_yet_and_never_throws_out_of_the_barrier()
    {
        Lobby bob = TheLobby.Player("bob", 2);
        byte[] whole = bob.Round(TheLobby.Decision(bob)).Bytes;
        string name = LobbyNaming.FileName("bob", 1);

        for (int length = 0; length < whole.Length; length++)
        {
            var folder = new TheLobby();
            Lobby ann = TheLobby.Player("ann", 1);

            folder.Commit(ann);
            folder[name] = whole.Take(length).ToArray();

            LobbyBarrier barrier = ann.Barrier(folder.Files);

            Assert.False(barrier.IsClear);
            Assert.Equal(new[] { "bob" }, barrier.WaitingFor);
            Assert.Single(barrier.NotYetReadable);
        }

        var unopened = new TheLobby();
        Lobby cat = TheLobby.Player("cat", 3);

        unopened.Commit(cat);
        unopened[name] = null;

        Assert.Equal(new[] { "bob" }, cat.Barrier(unopened.Files).WaitingFor);
    }

    [Fact]
    public void A_round_filed_under_the_wrong_stage_is_not_that_stage_s_round()
    {
        var folder = new TheLobby();
        Lobby ann = TheLobby.Player("ann", 1);
        Lobby bob = TheLobby.Player("bob", 2);

        folder.PlayStage(ann, bob);
        folder.Commit(ann);
        folder[LobbyNaming.FileName("bob", 2)] = folder[LobbyNaming.FileName("bob", 1)];

        LobbyBarrier barrier = ann.Barrier(folder.Files);

        Assert.Equal(new[] { "bob" }, barrier.WaitingFor);
        Assert.Contains("holds a round of stage 1", Assert.Single(barrier.NotYetReadable));
    }

    [Fact]
    public void A_player_who_joins_late_is_not_waited_for_and_one_whose_files_are_removed_is_let_go()
    {
        var folder = new TheLobby();
        Lobby ann = TheLobby.Player("ann", 1);
        Lobby bob = TheLobby.Player("bob", 2);
        Lobby cat = TheLobby.Player("cat", 3);
        Lobby dan = TheLobby.Player("dan", 4);

        folder.PlayStage(ann, bob, cat);
        folder.Commit(dan);
        folder.Commit(ann);
        folder.Commit(bob);

        Assert.Equal(new[] { "cat" }, ann.Barrier(folder.Files).WaitingFor);

        folder.Remove(LobbyNaming.FileName("cat", 1));

        LobbyBarrier barrier = ann.Barrier(folder.Files);

        Assert.True(barrier.IsClear, barrier.ToString());
        Assert.Equal(new[] { "bob" }, barrier.Field!.Others.Select(member => member.Player));
    }

    [Fact]
    public void A_barrier_is_asked_about_one_stage_after_another()
    {
        var folder = new TheLobby();
        Lobby ann = TheLobby.Player("ann", 1);
        Lobby bob = TheLobby.Player("bob", 2);

        Assert.Throws<SimulationException>(() => ann.Barrier(2, folder.Files));
        Assert.Throws<SimulationException>(() => ann.Barrier(0, folder.Files));

        folder.PlayStage(ann, bob);

        Assert.Same(ann.FieldAt(1), ann.Barrier(1, folder.Files).Field);
        Assert.Throws<SimulationException>(() => ann.Barrier(3, folder.Files));
        Assert.Throws<SimulationException>(() => ann.Advance(TheLobby.Decision(ann)));
    }

    [Fact]
    public void A_run_that_plays_a_round_other_than_the_one_in_the_folder_is_refused()
    {
        var folder = new TheLobby();
        Lobby ann = TheLobby.Player("ann", 1);
        Lobby bob = TheLobby.Player("bob", 2);

        folder.Commit(ann);
        folder.Commit(bob);
        Assert.True(ann.Barrier(folder.Files).IsClear);

        Assert.Throws<SimulationException>(() => ann.Advance(TheLobby.Decision(ann, creep: 1)));
        Assert.Equal(0, ann.Run.Round);
    }

    [Fact]
    public void K_is_everyone_present_and_the_pool_tops_nothing_up()
    {
        var folder = new TheLobby();
        Lobby[] lobby = { TheLobby.Player("ann", 1), TheLobby.Player("bob", 2), TheLobby.Player("cat", 3) };
        BuildPhase[] phases = lobby.Select(player => folder.Commit(player)).ToArray();

        Assert.All(lobby, player => Assert.True(player.Barrier(folder.Files).IsClear));

        RoundReport report = lobby[0].Advance(phases[0]);

        Assert.Equal(2, report.Field.Members.Count);
        Assert.Equal(0, report.Field.Canned);
        Assert.Equal(new[] { 0, 1 }, report.Field.Drawn);
        Assert.Equal(new[] { "bob", "cat" }, lobby[0].FieldAt(1).Others.Select(member => member.Player));
    }

    [Fact]
    public void Every_machine_comes_to_the_same_numbers_and_mine_are_my_run_s()
    {
        var folder = new TheLobby();
        Lobby[] lobby = { TheLobby.Player("ann", 11), TheLobby.Player("bob", 22), TheLobby.Player("cat", 33) };

        for (int stage = 1; stage <= 3; stage++)
        {
            folder.PlayStage(lobby);
        }

        for (int stage = 1; stage <= 3; stage++)
        {
            LobbyScore[] sheets = lobby.Select(player => player.Score(stage)).ToArray();

            for (int index = 0; index < lobby.Length; index++)
            {
                LobbyScore sheet = sheets[index];
                RoundOutcome mine = lobby[index].Run.Outcome.Rounds[stage - 1];
                RunOutcome through = RunOutcome.Of(
                    lobby[index].Run.Rules.HealthPoolGold,
                    lobby[index].Run.Outcome.Rounds.Take(stage).ToList(),
                    lobby[index].Run.Waves,
                    lobby[index].Run.DeathEndsTheRun);

                Assert.Equal(stage, sheet.Stage);
                Assert.Equal(lobby[index].Me, sheet.Me);
                Assert.Equal(mine.LeakCostDealt, Metric(sheet.Round, LobbyMetric.LeakCostDealt).Mine!.Value);
                Assert.Equal(mine.LeakCostTaken, Metric(sheet.Round, LobbyMetric.LeakCostTaken).Mine!.Value);
                Assert.Equal(through.LeakCostDealt, Metric(sheet.Run, LobbyMetric.LeakCostDealt).Mine!.Value);
                Assert.Equal(through.HealthRemaining, Metric(sheet.Run, LobbyMetric.HealthRemaining).Mine!.Value);
                Assert.Equal(Bars(sheets[0]), Bars(sheet));
            }
        }

        Assert.Contains(
            lobby,
            player => player.Run.Outcome.Rounds.Any(round => round.LeakCostDealt > 0 || round.LeakCostTaken > 0));
    }

    [Fact]
    public void A_lobby_round_s_matches_can_be_rebuilt_and_come_to_what_was_scored()
    {
        var folder = new TheLobby();
        Lobby ann = TheLobby.Player("ann", 1);
        Lobby bob = TheLobby.Player("bob", 2);

        folder.PlayStage(ann, bob);

        Match attacking = ann.Run.MatchAt(0, 0, attacking: true);
        Match defending = bob.Run.MatchAt(0, 0, attacking: false);

        Assert.Equal(attacking.Resolve().RollingStateHash, defending.Resolve().RollingStateHash);
        Assert.Throws<SimulationException>(() => ann.Run.MatchAt(0, 1, attacking: true));
    }

    [Fact]
    public void The_score_lists_every_player_in_one_order_with_mine_lit_and_never_adds_them_up()
    {
        var folder = new TheLobby();
        Lobby[] lobby = { TheLobby.Player("cat", 3), TheLobby.Player("ann", 1), TheLobby.Player("bob", 2) };

        folder.PlayStage(lobby);

        LobbyScore sheet = lobby[0].Score();

        Assert.Equal(
            new[] { LobbyMetric.LeakCostDealt, LobbyMetric.LeakCostTaken },
            sheet.Round.Select(metric => metric.Name));
        Assert.Equal(
            new[] { LobbyMetric.LeakCostDealt, LobbyMetric.LeakCostTaken, LobbyMetric.HealthRemaining },
            sheet.Run.Select(metric => metric.Name));

        foreach (LobbyMetric metric in sheet.Round.Concat(sheet.Run))
        {
            Assert.Equal(new[] { "ann", "bob", "cat" }, metric.Bars.Select(bar => bar.Player));
            Assert.Equal("cat", Assert.Single(metric.Bars, bar => bar.IsMine).Player);
            Assert.All(metric.Bars, bar => Assert.InRange(bar.Percentile!.Value, 0, 100));
            Assert.Equal(metric.Name == LobbyMetric.LeakCostTaken, metric.LowerIsBetter);
        }
    }

    [Fact]
    public void A_position_is_the_share_of_the_others_a_number_beats_in_the_direction_the_metric_reads()
    {
        PerformanceField field = PerformanceField.Of(new[] { 10, 20, 30, 40 });

        Assert.Equal(50, field.PercentileOf(25));
        Assert.Equal(50, field.PercentileUnder(25));
        Assert.Equal(100, field.PercentileUnder(0));
        Assert.Equal(0, field.PercentileUnder(40));
        Assert.Equal(25, field.PercentileOf(20));
    }

    [Fact]
    public void A_player_whose_run_has_ended_is_not_waited_for()
    {
        int[] taken = Seated(TheRuleset.Committed())
            .Select(player => player.Run.Outcome.Rounds[0].LeakCostTaken)
            .ToArray();

        Assert.True(taken.Min() < taken.Max(), "Every seat took the same at stage 1, so nobody can be told apart.");

        Ruleset fragile = Ruleset.Parse(PlantedText.Replace(
            TheRuleset.CommittedText(),
            "health        800",
            "health        " + taken.Max().ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var folder = new TheLobby();
        Lobby[] lobby = Seated(fragile, folder);
        string[] alive = lobby.Where(player => !player.Run.IsOver).Select(player => player.Me).ToArray();

        Assert.NotEmpty(alive);
        Assert.True(alive.Length < lobby.Length, "Nobody died at stage 1, so this proves nothing.");

        foreach (Lobby player in lobby)
        {
            Assert.Equal(player.Run.IsOver, player.OutcomeThrough(player.Me, 1).Ending != RunEnding.Unfinished);

            if (player.Run.IsOver)
            {
                Assert.Throws<SimulationException>(() => player.Barrier(folder.Files));
                continue;
            }

            Assert.Equal(
                alive.OrderBy(name => name, StringComparer.Ordinal),
                player.Barrier(folder.Files).WaitingFor);
        }
    }

    private static Lobby[] Seated(Ruleset rules, TheLobby? folder = null)
    {
        folder ??= new TheLobby();

        Lobby[] lobby = Enumerable.Range(0, 4)
            .Select(seat => TheLobby.Player("p" + seat, (ulong)seat + 1, rules: rules))
            .ToArray();

        folder.PlayStage(player => TheLobby.Decision(player, Array.IndexOf(lobby, player) % 2), lobby);

        return lobby;
    }

    private static LobbyMetric Metric(IReadOnlyList<LobbyMetric> metrics, string name) =>
        metrics.Single(metric => metric.Name == name);

    private static IEnumerable<string> Bars(LobbyScore sheet) =>
        sheet.Round.Concat(sheet.Run)
            .SelectMany(metric => metric.Bars.Select(bar => metric.Name + " " + bar.Player + " " + bar.Value));
}

public sealed class LobbyForecastTests
{
    [Fact]
    public void A_lobby_forecast_plays_last_wave_s_rounds_on_the_lobby_s_seeds_and_never_on_the_run_s_own()
    {
        (Lobby one, RoundForecast first, RoundForecast oldOne) = ForecastAtStageTwo(1);
        (Lobby other, RoundForecast second, RoundForecast oldOther) = ForecastAtStageTwo(99);

        Assert.Equal(2, first.Round);
        Assert.Single(first.Pairings);
        Assert.Equal(Figures(first), Figures(second));
        Assert.NotEqual(Figures(oldOne), Figures(oldOther));
        Assert.NotEqual(one.Run.Seed, other.Run.Seed);
    }

    private static (Lobby Lobby, RoundForecast Forecast, RoundForecast RunSeeded) ForecastAtStageTwo(ulong seed)
    {
        var folder = new TheLobby();
        Lobby ann = TheLobby.Player("ann", seed);
        Lobby bob = TheLobby.Player("bob", 2);

        folder.PlayStage(ann, bob);

        BuildPhase phase = TheLobby.Decision(ann);
        RoundOrders[] against = ann.FieldAt(1).Others.Select(member => member.Orders).ToArray();

        return (ann, ann.Forecast(phase), ann.Run.Forecast(phase, against));
    }

    private static string Figures(RoundForecast forecast) =>
        string.Join(
            ";",
            forecast.Pairings.Select(pairing => pairing.TheirLeaked + "," + pairing.LeakCostTaken + "," + pairing.YourLeaked + "," + pairing.LeakCostDealt))
        + "|" + forecast.Outcome.LeakCostDealt + "," + forecast.Outcome.LeakCostTaken + "," + forecast.Outcome.BountyEarned;
}
