namespace Sim.Tests;

public class SellTests
{
    private const int Archer = 3;

    private const int Mage = 4;

    private const int Ranger = 14;

    private const int Overwatch = 31;

    private const int Column = 0;

    private const int Row = 0;

    private const int OtherColumn = 6;

    private const int OtherRow = 2;

    [Fact]
    public void A_sell_in_the_phase_that_placed_refunds_exactly_the_place_price()
    {
        Run run = TheBuild.Fresh();
        int archer = run.Costs.PriceOf(Purchase.Unit(Archer));

        Build built = Resolved(
            run,
            BuildPhase
                .Of()
                .With(BuildAction.Of(ActionKind.Place, Archer, Column, Row))
                .With(BuildAction.Of(ActionKind.Sell, Archer, Column, Row)),
            archer);

        Assert.Equal(archer, built.Purse.Gold);
        Assert.Equal(0, built.Spent);
        Assert.Equal(0, built.Defense);
        Assert.Equal(0, built.Board.Count);
    }

    [Fact]
    public void A_sell_in_a_later_phase_refunds_the_place_and_every_gold_upgrade()
    {
        Run run = TheBuild.Fresh();
        int archer = run.Costs.PriceOf(Purchase.Unit(Archer));
        int ranger = run.Costs.PriceOf(Purchase.Unit(Ranger));

        Build climbed = Resolved(
            run,
            BuildPhase
                .Of()
                .With(BuildAction.Of(ActionKind.Place, Archer, Column, Row))
                .With(BuildAction.Of(ActionKind.Upgrade, Ranger, Column, Row)),
            archer + ranger);

        Placement standing = climbed.Board.PlacementOn(Column, Row).GetValueOrDefault();

        Assert.Equal(archer + ranger, standing.Gold);
        Assert.Equal(0, standing.CapstoneTokens);

        Build sold = Resolved(
            run,
            BuildPhase.Of().With(BuildAction.Of(ActionKind.Sell, Ranger, Column, Row)),
            0,
            climbed.Board);

        Assert.Equal(archer + ranger, sold.Purse.Gold);
        Assert.Equal(-(archer + ranger), sold.Spent);
        Assert.Equal(-(archer + ranger), sold.Defense);
        Assert.Equal(0, sold.CapstoneTokensSpent);
        Assert.True(sold.Board.IsFree(Column, Row));
    }

    [Fact]
    public void A_sold_capstone_returns_its_token_and_the_token_buys_a_capstone_again()
    {
        Run run = TheBuild.Fresh();
        int archer = run.Costs.PriceOf(Purchase.Unit(Archer));
        int ranger = run.Costs.PriceOf(Purchase.Unit(Ranger));

        Build climbed = Resolved(
            run,
            BuildPhase
                .Of()
                .With(BuildAction.Of(ActionKind.Place, Archer, Column, Row))
                .With(BuildAction.Of(ActionKind.Upgrade, Ranger, Column, Row))
                .With(BuildAction.Of(ActionKind.Upgrade, Overwatch, Column, Row)),
            archer + ranger,
            tokens: 1);

        Assert.Equal(1, climbed.Board.PlacementOn(Column, Row).GetValueOrDefault().CapstoneTokens);

        Build sold = Resolved(
            run,
            BuildPhase.Of().With(BuildAction.Of(ActionKind.Sell, Overwatch, Column, Row)),
            0,
            climbed.Board);

        Assert.Equal(-1, sold.CapstoneTokensSpent);
        Assert.Equal(archer + ranger, sold.Purse.Gold);

        Build moved = Resolved(
            run,
            BuildPhase
                .Of()
                .With(BuildAction.Of(ActionKind.Sell, Overwatch, Column, Row))
                .With(BuildAction.Of(ActionKind.Place, Archer, OtherColumn, OtherRow))
                .With(BuildAction.Of(ActionKind.Upgrade, Ranger, OtherColumn, OtherRow))
                .With(BuildAction.Of(ActionKind.Upgrade, Overwatch, OtherColumn, OtherRow)),
            0,
            climbed.Board);

        Assert.Equal(0, moved.CapstoneTokensSpent);
        Assert.Equal(0, moved.Spent);
        Assert.Equal(0, moved.Purse.Gold);
        Assert.Equal(Overwatch, moved.Board.TypeOn(OtherColumn, OtherRow)?.Id);
        Assert.True(moved.Board.IsFree(Column, Row));
    }

    [Fact]
    public void A_sell_of_a_cell_nothing_stands_on_is_refused()
    {
        Run run = TheBuild.Fresh();

        SimulationException refused = Assert.Throws<SimulationException>(() => Resolved(
            run,
            BuildPhase.Of().With(BuildAction.Of(ActionKind.Sell, Archer, Column, Row)),
            1000));

        Assert.Contains("A build phase at wave 1 cannot act. A sell names column 0, row 0, where nothing stands", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_sell_naming_a_type_other_than_the_one_standing_is_refused()
    {
        Run run = TheBuild.Fresh();
        Board standing = run.Board.Place(run.Types.ById(Archer), Column, Row, 40);

        SimulationException refused = Assert.Throws<SimulationException>(() => Resolved(
            run,
            BuildPhase.Of().With(BuildAction.Of(ActionKind.Sell, Mage, Column, Row)),
            0,
            standing));

        Assert.Contains("cannot act. A sell names", refused.Message, StringComparison.Ordinal);
        Assert.Contains("stands. A sell names the type it expects to find", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_sell_then_a_place_on_the_same_cell_in_one_phase_is_a_move_and_takes_a_new_id()
    {
        Run run = TheBuild.Fresh();
        int archer = run.Costs.PriceOf(Purchase.Unit(Archer));
        Board standing = run.Board.Place(run.Types.ById(Archer), Column, Row, archer);

        Build moved = Resolved(
            run,
            BuildPhase
                .Of()
                .With(BuildAction.Of(ActionKind.Sell, Archer, Column, Row))
                .With(BuildAction.Of(ActionKind.Place, Archer, Column, Row)),
            0,
            standing);

        Assert.Equal(0, moved.Purse.Gold);
        Assert.Equal(0, moved.Spent);
        Assert.Equal(1, moved.Board.Count);
        Assert.Equal(2, moved.Board.PlacementOn(Column, Row).GetValueOrDefault().Id);
    }

    [Fact]
    public void An_id_a_sold_placement_held_is_never_issued_again()
    {
        UnitType archer = TheMatch.Types().ById(Archer);

        Board board = Board.Empty
            .Place(archer, Column, Row)
            .Place(archer, OtherColumn, OtherRow)
            .Sell(archer, OtherColumn, OtherRow)
            .Place(archer, OtherColumn, OtherRow);

        Assert.Equal(new[] { 1, 3 }, board.Placements.Select(placement => placement.Id));

        Board emptied = board.Sell(archer, Column, Row).Sell(archer, OtherColumn, OtherRow);

        Assert.Equal(0, emptied.Count);
        Assert.Equal(4, emptied.Place(archer, Column, Row).Placements[0].Id);
        Assert.Equal(
            board.Layout().Towers.Select(tower => (tower.Column, tower.Row)),
            Board.Empty.Place(archer, OtherColumn, OtherRow).Place(archer, Column, Row).Layout().Towers
                .Select(tower => (tower.Column, tower.Row)));
    }

    [Fact]
    public void A_stream_carrying_a_sell_round_trips_at_the_current_version_and_replays_to_the_same_rounds()
    {
        Run recorded = TheCommands.Fresh();
        var commands = new List<RecordCommand>(TheCommands.Decisions(recorded));

        commands[0] = commands[0].With(BuildAction.Of(ActionKind.Place, Archer, Column, Row));
        commands[1] = commands[1]
            .With(BuildAction.Of(ActionKind.Sell, Archer, Column, Row))
            .With(BuildAction.Of(ActionKind.Place, Archer, OtherColumn, OtherRow));

        (byte[] bytes, IReadOnlyList<RoundReport> rounds) = CommandStream.Recorded(recorded, commands);
        CommandStream read = CommandStream.FromBytes(bytes);

        Assert.Equal(RecordFormat.CommandVersion, read.Header.FormatVersion);
        Assert.Equal(ActionKind.Sell, read.Commands[1].Actions[0].Kind);
        Assert.Equal(bytes, read.ToBytes());

        IReadOnlyList<RoundReport> replayed = read.Replay(TheCommands.Fresh());

        Assert.Equal(
            rounds.Select(round => round.ToString()),
            replayed.Select(round => round.ToString()));
        Assert.Equal(0, rounds[1].Build.Defense);
        Assert.True(rounds[1].Build.Board.IsFree(Column, Row));
        Assert.Equal(2, rounds[1].Build.Board.PlacementOn(OtherColumn, OtherRow).GetValueOrDefault().Id);
    }

    [Fact]
    public void A_script_parses_and_prints_the_sell()
    {
        IReadOnlyList<RecordCommand> parsed = CommandScript.Parse(
            "build    1   0 0\nplace    1  3   6  2\nsell     1  3   6  2\n");

        Assert.Equal("sell", CommandScript.WordFor(ActionKind.Sell));
        Assert.Equal(BuildAction.Of(ActionKind.Sell, Archer, OtherColumn, OtherRow), parsed[0].Actions[1]);

        string printed = PlayedScript.Of(new[] { parsed[0].ToPhase() });

        Assert.Contains("sell", printed, StringComparison.Ordinal);
        Assert.Equal(parsed, CommandScript.Parse(printed));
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
