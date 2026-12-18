namespace Sim.Tests;

public class MergeTests
{
    private const int Archer = 3;

    private const int Mage = 4;

    private const int Soldier = 11;

    private const int Barbarian = 17;

    private const int Paladin = 20;

    private const int Templar = 21;

    private const int Rogue = 32;

    private const int Column = 0;

    private const int Row = 0;

    private const int NextColumn = 1;

    private const int NextRow = 0;

    private const int FarColumn = 3;

    private const int FarRow = 0;

    private const string Merges = "merge 3 3 20\nmerge 3 11 17\nmerge 3 31 32\n";

    [Fact]
    public void A_ladder_reads_merge_rows_and_a_ladder_without_them_hashes_as_it_always_did()
    {
        UnitTypeTable types = TheMatch.Types();
        UpgradeLadder committed = TheLadder.Of(TheLadder.CommittedTextWithoutMerges(), types);
        UpgradeLadder merging = Ladder(types);

        Assert.Empty(committed.Merges);
        Assert.Equal(committed.ContentHash, TheLadder.Of(TheLadder.CommittedTextWithoutMerges(), types).ContentHash);
        Assert.NotEqual(committed.ContentHash, merging.ContentHash);
        Assert.Equal(committed.Edges, merging.Edges);
        Assert.Equal(3, merging.Merges.Count);
        Assert.True(merging.HasMerge(Archer, Soldier, Barbarian));
        Assert.True(merging.HasMerge(Soldier, Archer, Barbarian));
        Assert.True(merging.HasMerge(Archer, Archer, Paladin));
        Assert.False(merging.HasMerge(Archer, Mage, Barbarian));
        Assert.True(merging.IsResultOfAMerge(Paladin));
        Assert.False(merging.IsResultOfAMerge(Archer));
        Assert.NotEqual(
            merging.ContentHash,
            TheLadder.Of(TheLadder.CommittedTextWithoutMerges() + "merge 3 3 20\nmerge 3 11 18\n", types).ContentHash);
    }

    [Theory]
    [InlineData("merge 11 3 17\n", "the smaller id is written first")]
    [InlineData("merge 3 11 11\n", "does not exceed its sources")]
    [InlineData("merge 3 11 17\nmerge 3 3 20\n", "ascend strictly")]
    [InlineData("merge 3 3 20\nmerge 3 3 20\n", "ascend strictly")]
    [InlineData("merge 3 11\n", "merge")]
    public void A_merge_row_that_is_not_canonical_is_refused(string rows, string said)
    {
        ContentException thrown = Assert.Throws<ContentException>(
            () => TheLadder.Of(TheLadder.CommittedTextWithoutMerges() + rows, TheMatch.Types()));

        Assert.Contains(said, thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_merge_row_in_a_gold_only_ladder_is_refused()
    {
        ContentException thrown = Assert.Throws<ContentException>(
            () => TheLadder.Of("layout 1\nupgrade 3 14\nmerge 3 3 20\n", TheMatch.Types()));

        Assert.Contains("'merge' row", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_merge_spends_one_capstone_and_no_gold_and_keeps_the_first_cells_placement()
    {
        Run run = Fresh();
        int archer = run.Costs.PriceOf(Purchase.Unit(Archer));
        Build placed = Resolved(run, TwoArchers(), 2 * archer);

        Build merged = Resolved(
            run,
            BuildPhase.Of().With(BuildAction.Merge(Paladin, Column, Row, NextColumn, NextRow)),
            0,
            placed.Board,
            tokens: 1);

        Placement standing = merged.Board.PlacementOn(Column, Row).GetValueOrDefault();

        Assert.Equal(1, merged.Board.Count);
        Assert.Equal(Paladin, standing.Type.Id);
        Assert.Equal(1, standing.Id);
        Assert.Equal(2 * archer, standing.Gold);
        Assert.Equal(1, standing.CapstoneTokens);
        Assert.True(merged.Board.IsFree(NextColumn, NextRow));
        Assert.Equal(1, merged.CapstoneTokensSpent);
        Assert.Equal(0, merged.Spent);
        Assert.Equal(0, merged.Defense);

        Build next = Resolved(
            run,
            BuildPhase.Of().With(BuildAction.Of(ActionKind.Place, Archer, NextColumn, NextRow)),
            archer,
            merged.Board);

        Assert.Equal(3, next.Board.PlacementOn(NextColumn, NextRow).GetValueOrDefault().Id);
    }

    [Fact]
    public void Selling_a_merged_tower_refunds_both_towers_gold_and_every_capstone_including_the_merges()
    {
        Run run = Fresh();
        int archer = run.Costs.PriceOf(Purchase.Unit(Archer));
        int soldier = run.Costs.PriceOf(Purchase.Unit(Soldier));
        int ranger = run.Costs.PriceOf(Purchase.Unit(14));

        Build built = Resolved(
            run,
            BuildPhase
                .Of()
                .With(BuildAction.Of(ActionKind.Place, Archer, Column, Row))
                .With(BuildAction.Of(ActionKind.Upgrade, 14, Column, Row))
                .With(BuildAction.Of(ActionKind.Upgrade, 31, Column, Row))
                .With(BuildAction.Of(ActionKind.Place, Archer, NextColumn, NextRow))
                .With(BuildAction.Of(ActionKind.Place, Soldier, FarColumn, FarRow)),
            (2 * archer) + ranger + soldier,
            tokens: 1);

        Build merged = Resolved(
            run,
            BuildPhase.Of().With(BuildAction.Merge(Rogue, NextColumn, NextRow, Column, Row)),
            0,
            Resolved(
                run,
                BuildPhase.Of().With(BuildAction.Of(ActionKind.Sell, Soldier, FarColumn, FarRow)),
                0,
                built.Board).Board,
            tokens: 1);

        Assert.Equal(Rogue, merged.Board.TypeOn(NextColumn, NextRow)?.Id);
        Assert.Equal(2, merged.Board.PlacementOn(NextColumn, NextRow).GetValueOrDefault().CapstoneTokens);

        Build sold = Resolved(
            run,
            BuildPhase.Of().With(BuildAction.Of(ActionKind.Sell, Rogue, NextColumn, NextRow)),
            0,
            merged.Board);

        Assert.Equal((2 * archer) + ranger, sold.Purse.Gold);
        Assert.Equal(-((2 * archer) + ranger), sold.Defense);
        Assert.Equal(-2, sold.CapstoneTokensSpent);
        Assert.Equal(0, sold.Board.Count);
    }

    [Fact]
    public void A_merge_of_two_cells_that_do_not_touch_is_refused()
    {
        Run run = Fresh();
        Board board = Board.Empty
            .Place(run.Types.ById(Archer), Column, Row)
            .Place(run.Types.ById(Archer), FarColumn, FarRow);

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => Resolved(
                run,
                BuildPhase.Of().With(BuildAction.Merge(Paladin, Column, Row, FarColumn, FarRow)),
                0,
                board,
                tokens: 1));

        Assert.Contains("which are not neighbours", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_merge_naming_a_cell_with_none_of_your_towers_on_it_is_refused()
    {
        Run run = Fresh();
        Board board = Board.Empty.Place(run.Types.ById(Archer), Column, Row);

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => Resolved(
                run,
                BuildPhase.Of().With(BuildAction.Merge(Paladin, Column, Row, NextColumn, NextRow)),
                0,
                board,
                tokens: 1));

        Assert.Contains("where none of your towers stands", thrown.Message, StringComparison.Ordinal);
        Assert.Contains("column 1, row 0", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_merge_naming_one_cell_twice_is_refused()
    {
        Run run = Fresh();
        Board board = Board.Empty.Place(run.Types.ById(Archer), Column, Row);

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => Resolved(
                run,
                BuildPhase.Of().With(BuildAction.Merge(Paladin, Column, Row, Column, Row)),
                0,
                board,
                tokens: 1));

        Assert.Contains("twice", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_merge_the_ladder_does_not_name_is_refused()
    {
        Run run = Fresh();
        Board board = Board.Empty
            .Place(run.Types.ById(Archer), Column, Row)
            .Place(run.Types.ById(Mage), NextColumn, NextRow);

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => Resolved(
                run,
                BuildPhase.Of().With(BuildAction.Merge(Paladin, Column, Row, NextColumn, NextRow)),
                0,
                board,
                tokens: 1));

        Assert.Contains("carries no merge of that pair", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_merge_without_a_capstone_token_is_refused()
    {
        Run run = Fresh();
        Board board = Board.Empty
            .Place(run.Types.ById(Archer), Column, Row)
            .Place(run.Types.ById(Archer), NextColumn, NextRow);

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => Resolved(
                run,
                BuildPhase.Of().With(BuildAction.Merge(Paladin, Column, Row, NextColumn, NextRow)),
                1000,
                board,
                tokens: 0));

        Assert.Contains("costs a capstone token the round does not hold", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_merge_result_is_never_placed_outright_and_climbs_an_ordinary_edge_out_of_it()
    {
        Run run = Fresh();
        int templar = run.Costs.PriceOf(Purchase.Unit(Templar));

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => Resolved(
                run,
                BuildPhase.Of().With(BuildAction.Of(ActionKind.Place, Paladin, Column, Row)),
                1000));

        Assert.Contains("is the result of a merge", thrown.Message, StringComparison.Ordinal);

        Board standing = Board.Empty.Place(run.Types.ById(Archer), Column, Row);

        Assert.Throws<SimulationException>(
            () => Resolved(
                run,
                BuildPhase.Of().With(BuildAction.Of(ActionKind.Upgrade, Paladin, Column, Row)),
                1000,
                standing));

        Board merged = Resolved(
            run,
            BuildPhase.Of().With(BuildAction.Merge(Paladin, Column, Row, NextColumn, NextRow)),
            0,
            standing.Place(run.Types.ById(Archer), NextColumn, NextRow),
            tokens: 1).Board;

        Build climbed = Resolved(
            run,
            BuildPhase.Of().With(BuildAction.Of(ActionKind.Upgrade, Templar, Column, Row)),
            templar,
            merged);

        Assert.Equal(Templar, climbed.Board.TypeOn(Column, Row)?.Id);
    }

    [Fact]
    public void The_legal_merges_of_a_board_are_every_touching_pair_the_ladder_names_in_both_orientations()
    {
        Run run = Fresh();
        Board board = Board.Empty
            .Place(run.Types.ById(Archer), Column, Row)
            .Place(run.Types.ById(Archer), NextColumn, NextRow)
            .Place(run.Types.ById(Soldier), 2, 0)
            .Place(run.Types.ById(Archer), FarColumn + 3, FarRow);

        IReadOnlyList<BuildAction> merges = BuildPhase.MergesOn(board, run.Ladder);

        Assert.Equal(
            new[]
            {
                BuildAction.Merge(Paladin, Column, Row, NextColumn, NextRow),
                BuildAction.Merge(Paladin, NextColumn, NextRow, Column, Row),
                BuildAction.Merge(Barbarian, NextColumn, NextRow, 2, 0),
                BuildAction.Merge(Barbarian, 2, 0, NextColumn, NextRow),
            },
            merges);
    }

    [Theory]
    [InlineData(0, 0, 1, 0, true)]
    [InlineData(0, 0, 0, 1, true)]
    [InlineData(0, 0, -1, 1, true)]
    [InlineData(0, 0, 1, 1, false)]
    [InlineData(1, 1, 1, 0, true)]
    [InlineData(1, 1, 2, 0, true)]
    [InlineData(1, 1, 0, 0, false)]
    [InlineData(0, 0, 2, 0, false)]
    [InlineData(0, 0, 0, 0, false)]
    public void Two_cells_touch_where_their_hexes_are_one_step_apart(
        int column, int row, int otherColumn, int otherRow, bool touching)
    {
        Assert.Equal(touching, Board.AreAdjacent(column, row, otherColumn, otherRow));
        Assert.Equal(
            Hex.FromOddRowOffset(column, row).DistanceTo(Hex.FromOddRowOffset(otherColumn, otherRow)) == 1,
            touching);
    }

    [Fact]
    public void Capstone_tokens_granted_at_rounds_three_six_and_nine_are_spent_by_a_merge_and_returned_by_its_sell()
    {
        Run run = Fresh();
        int archer = run.Costs.PriceOf(Purchase.Unit(Archer));

        run.Advance(TwoArchers());
        run.Advance(BuildPhase.Of());

        Assert.Equal(1, run.CapstoneTokens);

        RoundReport merged = run.Advance(
            BuildPhase.Of().With(BuildAction.Merge(Paladin, Column, Row, NextColumn, NextRow)));

        Assert.Equal(1, merged.Build.CapstoneTokensSpent);
        Assert.Equal(0, run.CapstoneTokens);

        run.Advance(BuildPhase.Of());
        run.Advance(BuildPhase.Of());

        Assert.Equal(1, run.CapstoneTokens);

        int held = run.Purse.Gold;
        RoundReport sold = run.Advance(
            BuildPhase.Of().With(BuildAction.Of(ActionKind.Sell, Paladin, Column, Row)));

        Assert.Equal(-1, sold.Build.CapstoneTokensSpent);
        Assert.Equal(held + (2 * archer), sold.Build.Purse.Gold);
        Assert.Equal(2, run.CapstoneTokens);

        run.Advance(BuildPhase.Of());
        run.Advance(BuildPhase.Of());

        Assert.Equal(3, run.CapstoneTokens);
    }

    [Fact]
    public void A_stream_carrying_a_merge_round_trips_and_replays_to_the_rounds_it_recorded()
    {
        var commands = new List<RecordCommand>
        {
            RecordCommand.Of(1, TwoArchers()),
            RecordCommand.Of(2, BuildPhase.Of()),
            RecordCommand.Of(
                3,
                BuildPhase.Of().With(BuildAction.Merge(Paladin, NextColumn, NextRow, Column, Row))),
        };

        (byte[] bytes, IReadOnlyList<RoundReport> rounds) = CommandStream.Recorded(Fresh(), commands);
        CommandStream read = CommandStream.FromBytes(bytes);

        Assert.Equal(RecordFormat.CommandVersion, read.Header.FormatVersion);
        Assert.Equal(commands, read.Commands);
        Assert.Equal(bytes, read.ToBytes());

        IReadOnlyList<RoundReport> replayed = read.Replay(Fresh());

        Assert.Equal(rounds.Select(round => round.ToString()), replayed.Select(round => round.ToString()));
        Assert.Equal(Paladin, replayed[2].Build.Board.TypeOn(NextColumn, NextRow)?.Id);
        Assert.Equal(2, replayed[2].Build.Board.PlacementOn(NextColumn, NextRow).GetValueOrDefault().Id);

        Assert.Throws<RetiredRecordException>(() => read.Replay(TheBuild.Fresh(deathEndsTheRun: false)));
    }

    [Fact]
    public void A_merge_is_refused_by_the_stream_walk_before_a_round_is_played_when_no_token_is_held()
    {
        var commands = new List<RecordCommand>
        {
            RecordCommand.Of(1, TwoArchers()),
            RecordCommand.Of(
                2,
                BuildPhase.Of().With(BuildAction.Merge(Paladin, Column, Row, NextColumn, NextRow))),
        };
        Run run = Fresh();
        byte[] bytes = CommandStream.Of(run, commands).ToBytes();

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => CommandStream.FromBytes(bytes).Replay(run));

        Assert.Contains("capstone token", thrown.Message, StringComparison.Ordinal);
        Assert.Equal(0, run.Round);
    }

    [Fact]
    public void After_a_merge_the_review_tallies_the_merged_tower_under_the_first_placement_and_past_rounds_keep_both()
    {
        Run run = Fresh();
        int archer = run.Costs.PriceOf(Purchase.Unit(Archer));

        run.Advance(TwoArchers());
        run.Advance(BuildPhase.Of());
        run.Advance(BuildPhase.Of().With(BuildAction.Merge(Paladin, NextColumn, NextRow, Column, Row)));

        RoundReview before = RoundReview.Of(run, 1);
        RoundReview after = RoundReview.Of(run, 2);

        Assert.Equal(new[] { 1, 2 }, before.Towers.Select(tower => tower.Placement).OrderBy(id => id));
        Assert.All(before.Towers, tower => Assert.Equal(archer, tower.GoldSpent));

        TowerTally merged = Assert.Single(after.Towers);

        Assert.Equal(2, merged.Placement);
        Assert.Equal(Paladin, merged.Type.Id);
        Assert.Equal(NextColumn, merged.Column);
        Assert.Equal(2 * archer, merged.GoldSpent);
        Assert.Equal(1, merged.CapstonesSpent);
    }

    [Fact]
    public void A_script_parses_and_prints_a_merge()
    {
        IReadOnlyList<RecordCommand> parsed = CommandScript.Parse(
            "build    1   0 0\nplace    1  3   0  0\nplace    1  3   1  0\nmerge    1  20  0  0  1  0\n");

        Assert.Equal("merge", CommandScript.WordFor(ActionKind.Merge));
        Assert.Equal(BuildAction.Merge(Paladin, Column, Row, NextColumn, NextRow), parsed[0].Actions[2]);

        string printed = PlayedScript.Of(new[] { parsed[0].ToPhase() });

        Assert.Contains("merge", printed, StringComparison.Ordinal);
        Assert.Equal(parsed, CommandScript.Parse(printed));
    }

    [Fact]
    public void A_merge_action_is_made_with_two_cells_and_never_by_its_kind_alone()
    {
        Assert.Throws<SimulationException>(() => BuildAction.Of(ActionKind.Merge, Paladin, Column, Row));
        Assert.NotEqual(
            BuildAction.Merge(Paladin, Column, Row, NextColumn, NextRow),
            BuildAction.Merge(Paladin, NextColumn, NextRow, Column, Row));
    }

    private static BuildPhase TwoArchers() =>
        BuildPhase
            .Of()
            .With(BuildAction.Of(ActionKind.Place, Archer, Column, Row))
            .With(BuildAction.Of(ActionKind.Place, Archer, NextColumn, NextRow));

    private static UpgradeLadder Ladder(UnitTypeTable types) =>
        TheLadder.Of(TheLadder.CommittedTextWithoutMerges() + Merges, types);

    private static Run Fresh()
    {
        UnitTypeTable types = TheMatch.Types();

        return new Run(
            TheMatch.Map(),
            TheRuleset.Committed(),
            types,
            Ladder(types),
            TheRun.Pool(types),
            TheRun.Seed,
            waves: 10,
            fieldSize: 2,
            deathEndsTheRun: false);
    }

    private static Build Resolved(Run run, BuildPhase phase, int gold, Board? board = null, int tokens = 0) =>
        phase.Resolve(
            run.Round + 1,
            run.Carrying,
            run.Ladder,
            Purse.Holding(gold),
            tokens,
            run.Costs,
            run.Types,
            run.Map,
            run.Rules,
            board ?? run.Board);
}
