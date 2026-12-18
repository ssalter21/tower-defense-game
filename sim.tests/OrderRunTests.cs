namespace Sim.Tests;

public class OrderRunTests
{
    private const int Minion = 1;

    private const int Scout = 2;

    private const int Archer = 3;

    private static BuildPhase Building() =>
        BuildPhase.Of(WaveSlot.Of(Minion, 2)).With(BuildAction.Of(ActionKind.Place, Archer, 6, 2));

    private static TimedOrder StrikeOnTheRoad(HexMap map, int index, int tick)
    {
        (int column, int row) = TheOrders.RoadCell(map, index);

        return TimedOrder.Of(TheOrders.Strike, column, row, tick);
    }

    private static int FirstArrivalOnTheRoad(int index)
    {
        Run twin = TheOrders.Fresh();

        twin.Advance(Building());

        WaveScript theirs = twin.MatchAt(0, 0, attacking: false).Wave;
        (int column, int row) = TheOrders.RoadCell(twin.Map, index);

        return Arrival.OnHex(twin.Map, theirs, column, row)[0].First;
    }

    [Fact]
    public void A_round_gives_at_most_two_orders()
    {
        Run run = TheOrders.Fresh();
        BuildPhase phase = Building()
            .Ordering(StrikeOnTheRoad(run.Map, 3, 10))
            .Ordering(StrikeOnTheRoad(run.Map, 3, 20))
            .Ordering(StrikeOnTheRoad(run.Map, 3, 30));

        SimulationException thrown = Assert.Throws<SimulationException>(() => run.Advance(phase));

        Assert.Contains("gives 3 orders. A round gives at most 2", thrown.Message, StringComparison.Ordinal);
        Assert.Equal(0, run.Round);
    }

    [Theory]
    [InlineData(9, 0, 0, 0, "No order has id 9")]
    [InlineData(TheOrders.Strike, 500, 0, 0, "off the")]
    [InlineData(TheOrders.Strike, 0, 0, OrderTable.LatestTick + 1, "from 0 to 9000")]
    public void An_order_nobody_could_give_is_refused_before_anything_moves(
        int id, int column, int row, int tick, string named)
    {
        Run run = TheOrders.Fresh();
        int gold = run.Purse.Gold;

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => run.Advance(Building().Ordering(TimedOrder.Of(id, column, row, tick))));

        Assert.Contains(named, thrown.Message, StringComparison.Ordinal);
        Assert.Equal(gold, run.Purse.Gold);
    }

    [Fact]
    public void A_run_on_content_with_no_order_table_refuses_an_order_by_id()
    {
        Run run = TheBuild.Fresh();

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => run.Advance(BuildPhase.Of().Ordering(TimedOrder.Of(1, 0, 0, 0))));

        Assert.Contains("The orders are none at all", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Orders_are_kept_in_the_order_their_ticks_come_round_and_can_be_taken_back()
    {
        BuildPhase phase = BuildPhase.Of()
            .Ordering(TimedOrder.Of(1, 0, 0, 50))
            .Ordering(TimedOrder.Of(2, 0, 0, 10))
            .Ordering(TimedOrder.Of(3, 0, 0, 50));

        Assert.Equal(new[] { 2, 1, 3 }, phase.Orders.Select(order => order.OrderId));
        Assert.Equal(new[] { 2, 3 }, phase.WithoutOrder(1).Orders.Select(order => order.OrderId));
    }

    [Fact]
    public void A_delay_holds_its_slot_back_exactly_that_many_ticks()
    {
        Run run = TheOrders.Fresh();
        BuildPhase phase = BuildPhase.Of(WaveSlot.Of(Minion, 2)).Delaying(0, 300);

        Assert.Equal(300, phase.FirstReleaseOf(0));

        run.Advance(phase);

        Match match = run.MatchAt(0, 0, attacking: true);

        Assert.Equal(300, match.Wave.Orders[0].TickOffset);

        match.Advance(299);
        Assert.Empty(match.PullSnapshot().Creeps);

        match.Advance(1);
        Assert.Single(match.PullSnapshot().Creeps);
    }

    [Fact]
    public void A_delayed_slot_releases_behind_a_later_one_and_the_wave_is_held_in_release_order()
    {
        Run run = TheOrders.Fresh();
        BuildPhase phase = BuildPhase.Of(WaveSlot.Of(Minion, 2, 500), WaveSlot.Of(Scout, 1));

        Assert.Equal(500, phase.FirstReleaseOf(0));
        Assert.Equal(2 * Match.SpawnIntervalTicks, phase.FirstReleaseOf(1));

        WaveScript wave = run.Advance(phase).Build.Wave;

        Assert.Equal(new[] { Scout, Minion }, wave.Orders.Select(order => order.TypeId));
        Assert.Equal(new[] { 2 * Match.SpawnIntervalTicks, 500 }, wave.Orders.Select(order => order.TickOffset));
    }

    [Fact]
    public void A_delay_past_the_longest_is_refused()
    {
        Run run = TheOrders.Fresh();

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => run.Advance(BuildPhase.Of(WaveSlot.Of(Minion, 1, BuildPhase.LongestDelay + 1))));

        Assert.Contains("from 0 to 1800 ticks", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_creep_of_the_roster_held_back_the_longest_delay_still_ends_its_match()
    {
        UnitTypeTable types = TheOrders.Types();
        HexMap map = TheMatch.Map();

        foreach (UnitType type in types.Types.Where(type => type.Role == UnitRole.Moving && type.Cost > 0))
        {
            WaveScript wave = WaveScript.Parse(
                "held back",
                "order " + BuildPhase.LongestDelay + " " + type.Id + " 3 0",
                types);

            MatchResult result = new Match(map, TheRuleset.Committed(), TowerLayout.Nothing, wave, 1).Resolve();

            Assert.True(result.FinalTick > BuildPhase.LongestDelay, type.Label);
        }

        Run run = TheOrders.Fresh();
        RoundReport report = run.Advance(
            BuildPhase.Of(WaveSlot.Of(Minion, 5), WaveSlot.Of(Scout, 4, BuildPhase.LongestDelay)));

        Assert.Equal(BuildPhase.LongestDelay + (5 * Match.SpawnIntervalTicks), report.Build.Wave.Orders[1].TickOffset);
        Assert.True(run.MatchAt(0, 0, attacking: true).Resolve().FinalTick > BuildPhase.LongestDelay + (8 * Match.SpawnIntervalTicks));
    }

    [Fact]
    public void A_stored_round_carries_its_orders_and_its_held_back_wave_and_replays_the_same_matches()
    {
        Run run = TheOrders.Fresh();
        TimedOrder strike = StrikeOnTheRoad(run.Map, 4, 200);
        (int column, int row) = TheOrders.RoadCell(run.Map, 6);
        TimedOrder slow = TimedOrder.Of(TheOrders.Slow, column, row, 150);

        run.Advance(Building().Delaying(0, 90).Ordering(strike).Ordering(slow));

        IReadOnlyList<StorableRound> stored = RecordedRun.Of(run, run.Map, run.Types);
        RoundRecord record = RoundRecord.FromBytes("round", stored[0].Bytes);
        RoundOrders read = record.ToOrders(run.Types, run.Map);
        RoundOrders sent = run.Sent[0];

        Assert.Equal(new[] { slow, strike }, record.Orders);
        Assert.Equal(sent.Defense.GivenOrders, read.Defense.GivenOrders);
        Assert.Equal(90, read.Wave.Orders[0].TickOffset);

        WaveScript theirs = run.MatchAt(0, 0, attacking: false).Wave;
        Match original = new Match(run.Map, run.Rules, sent.FieldedDefense, theirs, 5);
        Match replayed = new Match(run.Map, run.Rules, read.FieldedDefense, theirs, 5);

        Assert.Equal(original.Resolve(), replayed.Resolve());
        Assert.Equal(original.DamageByOrder, replayed.DamageByOrder);
    }

    [Fact]
    public void A_command_stream_with_orders_and_delays_replays_the_rounds_it_was_played_as()
    {
        int arrives = FirstArrivalOnTheRoad(4);
        Run played = TheOrders.Fresh();
        var phases = new[]
        {
            Building().Ordering(StrikeOnTheRoad(played.Map, 4, arrives)),
            BuildPhase.Of(WaveSlot.Of(Minion, 2, 600), WaveSlot.Of(Scout, 3)).Ordering(StrikeOnTheRoad(played.Map, 2, 40)),
        };
        var commands = new List<RecordCommand>();
        var outcomes = new List<RoundOutcome>();

        for (int index = 0; index < phases.Length; index++)
        {
            commands.Add(RecordCommand.Of(index + 1, phases[index]));
        }

        CommandStream stream = CommandStream.FromBytes(CommandStream.Of(played, commands).ToBytes());

        foreach (BuildPhase phase in phases)
        {
            outcomes.Add(played.Advance(phase).Outcome);
        }

        IReadOnlyList<RoundReport> replayed = stream.Replay(TheOrders.Fresh());

        Assert.Equal(outcomes, replayed.Select(report => report.Outcome));
        Assert.Equal(commands, stream.Commands);
    }

    [Fact]
    public void A_forecast_plays_the_orders_and_the_review_tallies_what_each_did()
    {
        int arrives = FirstArrivalOnTheRoad(4);
        Run forecast = TheOrders.Fresh();
        Run played = TheOrders.Fresh();
        BuildPhase phase = Building().Ordering(StrikeOnTheRoad(played.Map, 4, arrives));

        RoundForecast foreseen = forecast.Forecast(phase);
        RoundReport report = played.Advance(phase);
        RoundReview review = RoundReview.Of(played, 0);

        Assert.Equal(report.Outcome, foreseen.Outcome);
        Assert.Single(review.Orders);
        Assert.Equal(TheOrders.Strike, review.Orders[0].Type.Id);
        Assert.Equal(arrives, review.Orders[0].Tick);
        Assert.True(review.Orders[0].Damage > 0, "The strike landed on nothing.");

        long damage = 0;

        for (int opponent = 0; opponent < review.Waves; opponent++)
        {
            Match match = played.MatchAt(0, opponent, attacking: false);

            match.Resolve();
            damage += match.DamageByOrder[0];
        }

        Assert.Equal(damage, review.Orders[0].Damage);
    }

    [Fact]
    public void A_strike_counts_every_body_it_hits_as_caught()
    {
        int arrives = FirstArrivalOnTheRoad(4);
        Run played = TheOrders.Fresh();

        played.Advance(Building().Ordering(StrikeOnTheRoad(played.Map, 4, arrives)));

        RoundReview review = RoundReview.Of(played, 0);
        int hit = 0;

        for (int opponent = 0; opponent < review.Waves; opponent++)
        {
            Match match = played.MatchAt(0, opponent, attacking: false);

            match.Resolve();
            hit += match.EffectsByOrder[0];
        }

        Assert.True(review.Orders[0].Effects > 0, "The strike caught nobody.");
        Assert.Equal(hit, review.Orders[0].Effects);
    }
}

public class OrderCommandLineTests
{
    [Fact]
    public void The_orders_verb_prints_the_table_and_the_limits()
    {
        CommandLineResult printed = TheCommandLine.Invoke("orders", "--orders", RepoLayout.OrdersFile).Succeeded();

        Assert.Contains("1 slow: -50% speed for 300 ticks on every enemy within 2 hexes of the hex", printed.Output, StringComparison.Ordinal);
        Assert.Contains("2 strip: -50% armour for 300 ticks", printed.Output, StringComparison.Ordinal);
        Assert.Contains("3 strike: 1000 damage to every enemy within 1 hex of the hex", printed.Output, StringComparison.Ordinal);
        Assert.Contains("at most 2 a round", printed.Output, StringComparison.Ordinal);
        Assert.Contains("from 0 to 1800 ticks", printed.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_script_giving_an_order_and_holding_a_slot_back_records_and_replays()
    {
        string scratch = TheCommandLine.Scratch("record-run-orders");
        string script = Path.Combine(scratch, "commands.txt");
        string written = Path.Combine(scratch, "run.commands");
        (int column, int row) = TheOrders.RoadCell(TheMatch.Map(), 4);

        File.WriteAllText(
            script,
            "build 1 1 2\nplace 1 3 6 2\ndelay 1 1 90\norder 1 3 " + column + " " + row + " 120\n"
            + "order 1 1 " + column + " " + row + " 60\n");

        TheCommandLine.Invoke(
            new[]
            {
                "record-run",
                "--script", script,
                "--seed", TheCommandLine.RunSeed.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "--out", written,
            }.Concat(TheCommandLine.RunContent))
            .Succeeded();

        RecordCommand first = CommandStream.FromBytes(File.ReadAllBytes(written)).Commands[0];

        Assert.Equal(new[] { 1, 3 }, first.Orders.Select(order => order.OrderId));
        Assert.Equal(90, first.Slots[0].Delay);

        TheCommandLine.Invoke(new[] { "play-run", "--commands", written }.Concat(TheCommandLine.RunContent)).Succeeded();
    }
}
