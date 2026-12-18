namespace Sim.Tests;

public class OrderTests
{
    private const string ACorridor = """
        S########E
        ..........

        aaaaaaaaaa
        aaaaaaaaaa
        """;

    private const string TheFixtures = """
        layout 7
        unit  1 walker   moving 2000    28 0 0 0 0 0 0 none 0 4 30 none armoured 50 0   1 none none none 0 none 0 0 none none 0 7 none 100
        unit  2 immune   moving 2000    28 0 0 0 0 0 0 none 0 4 30 none armoured 50 0   1 none none none 0 none 0 0 none none 0 0 slow 100
        unit  3 shielded moving 2000    28 0 0 0 0 0 0 none 0 4 30 none armoured 0  400 1 none none none 0 none 0 0 none none 0 0 none 100
        unit 10 plain    placed 0       0  4000 30 0 0 100 100 hitscan 0 0 40 pierce none 0 0 1 none none none 0 none 0 0 none none 0 0 none 100
        """;

    private const string TheOrderFixtures = """
        layout 1
        effect 1 slow   0    speed  -50  60
        effect 2 strip  0    armour -50  60
        strike 3 strike 0    1000
        effect 4 halt   0    speed  -100 600
        strike 5 wide   1000 300
        """;

    private const int Walker = 1;

    private const int Immune = 2;

    private const int Shielded = 3;

    private const int WalkerSpeed = 28;

    private const int WalkerHp = 2000;

    private const ulong Seed = 0x0DE75u;

    private static readonly HexMap Map = HexMap.Parse("orders map", ACorridor);

    private static UnitTypeTable Types() =>
        UnitTypeTable.Parse("orders", TheFixtures).WithOrders(OrderTable.Parse("orders", TheOrderFixtures));

    private static Match Corridor(string wave, params TimedOrder[] given)
    {
        UnitTypeTable types = Types();

        return new Match(
            Map,
            TheRuleset.Committed(),
            TowerLayout.Nothing.Giving(types.Orders.Placed(given, Map)),
            WaveScript.Parse("orders wave", wave, types),
            Seed);
    }

    private static int ReachingHex(int column, int releaseTick = 0) =>
        Arrival.TickReaching(Map, Types().ById(Walker), releaseTick, column, 0);

    [Fact]
    public void The_committed_table_holds_a_slow_a_strip_and_a_strike()
    {
        OrderTable orders = TheOrders.Committed();

        Assert.Equal(3, orders.Count);
        Assert.Equal("slow", orders.ById(TheOrders.Slow).Label);
        Assert.Equal(BubblePayload.Speed, orders.ById(TheOrders.Slow).Payload);
        Assert.Equal(-50, orders.ById(TheOrders.Slow).Magnitude);
        Assert.Equal(300, orders.ById(TheOrders.Slow).DurationTicks);
        Assert.Equal(2000, orders.ById(TheOrders.Slow).RadiusMilliHex);
        Assert.Equal("strip", orders.ById(TheOrders.Strip).Label);
        Assert.Equal(BubblePayload.Armour, orders.ById(TheOrders.Strip).Payload);
        Assert.Equal("strike", orders.ById(TheOrders.Strike).Label);
        Assert.True(orders.ById(TheOrders.Strike).Strikes);
        Assert.Equal(1000, orders.ById(TheOrders.Strike).Damage);
        Assert.Equal(1000, orders.ById(TheOrders.Strike).RadiusMilliHex);
    }

    [Theory]
    [InlineData("effect 1 slow 0 speed -50 60\n", "layout")]
    [InlineData("layout 1\neffect 1 slow 0 speed 50 60\n", "percentage")]
    [InlineData("layout 1\neffect 1 slow 0 speed 0 60\n", "percentage")]
    [InlineData("layout 1\neffect 1 slow 0 cooldown -50 60\n", "stat")]
    [InlineData("layout 1\neffect 1 slow 0 speed -50 0\n", "duration")]
    [InlineData("layout 1\nstrike 1 strike 0 0\n", "damage")]
    [InlineData("layout 1\nstrike 2 a 0 10\nstrike 1 b 0 10\n", "after id")]
    [InlineData("layout 1\nstrike 1 Strike 0 10\n", "lowercase")]
    [InlineData("layout 1\nstrike 1 strike 9000 10\n", "radius")]
    [InlineData("layout 1\nslow 1 strike 0 10\n", "slow")]
    public void A_table_the_reader_cannot_use_is_refused_naming_why(string text, string named)
    {
        ContentException thrown = Assert.Throws<ContentException>(() => OrderTable.Parse("orders", text));

        Assert.Contains(named, thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_table_folds_nothing_into_the_content_hash()
    {
        UnitTypeTable types = TheMatch.Types();

        Assert.Same(types, types.WithOrders(OrderTable.Parse("layout 1\n")));
        Assert.NotEqual(types.ContentHash, types.WithOrders(TheOrders.Committed()).ContentHash);
    }

    [Fact]
    public void A_strike_lands_on_the_tick_it_names_and_not_the_tick_before()
    {
        int arrives = ReachingHex(2);
        Match early = Corridor("order 0 1 1 0", TimedOrder.Of(3, 2, 0, arrives - 1));
        Match onTime = Corridor("order 0 1 1 0", TimedOrder.Of(3, 2, 0, arrives));

        early.Resolve();
        onTime.Advance(arrives);

        Assert.Equal(WalkerHp, onTime.PullSnapshot().Creeps[0].Hp);

        onTime.Advance(1);

        Assert.Equal(WalkerHp - 1000, onTime.PullSnapshot().Creeps[0].Hp);
        Assert.Equal(0, early.DamageByOrder[0]);
        Assert.Equal(1000, onTime.DamageByOrder[0]);
    }

    [Fact]
    public void A_strike_reaches_only_its_own_hex_at_no_radius_and_its_neighbours_at_one()
    {
        int arrives = ReachingHex(2);
        Match narrow = Corridor("order 0 1 1 0", TimedOrder.Of(3, 3, 0, arrives));
        Match wide = Corridor("order 0 1 1 0", TimedOrder.Of(5, 3, 0, arrives));

        narrow.Resolve();
        wide.Advance(arrives + 1);

        Assert.Equal(0, narrow.DamageByOrder[0]);
        Assert.Equal(WalkerHp - 300, wide.PullSnapshot().Creeps[0].Hp);
    }

    [Fact]
    public void A_strike_ignores_armour_and_spends_a_shield_first()
    {
        int arrives = ReachingHex(2);
        Match armoured = Corridor("order 0 1 1 0", TimedOrder.Of(3, 2, 0, arrives));
        Match shielded = Corridor("order 0 3 1 0", TimedOrder.Of(3, 2, 0, arrives));

        armoured.Advance(arrives + 1);
        shielded.Advance(arrives + 1);

        Assert.Equal(WalkerHp - 1000, armoured.PullSnapshot().Creeps[0].Hp);
        Assert.Equal(WalkerHp - 600, shielded.PullSnapshot().Creeps[0].Hp);
        Assert.Equal(0, shielded.PullSnapshot().Creeps[0].Shield);
    }

    [Fact]
    public void Two_strikes_kill_and_the_kill_is_credited_to_the_order_and_pays_its_bounty()
    {
        int arrives = ReachingHex(2);
        var log = new TheMatch.EventLog();
        Match match = Corridor(
            "order 0 1 1 0",
            TimedOrder.Of(3, 2, 0, arrives),
            TimedOrder.Of(3, 2, 0, arrives + 1));

        match.Advance(int.MaxValue, log);

        Assert.Equal(1, match.Killed);
        Assert.Equal(new long[] { 1000, 1000 }, match.DamageByOrder);
        Assert.Equal(new[] { 0, 1 }, match.KillsByOrder);
        Assert.Equal(7, match.Bounty);
        Assert.Equal(2, log.CountOf("order"));
    }

    [Fact]
    public void A_slow_lands_on_the_body_in_its_area_and_passes_a_body_immune_to_slows()
    {
        int arrives = ReachingHex(2);
        Match slowed = Corridor("order 0 1 1 0", TimedOrder.Of(1, 2, 0, arrives));
        Match passed = Corridor("order 0 2 1 0", TimedOrder.Of(1, 2, 0, arrives));

        slowed.Advance(arrives + 1);
        passed.Advance(arrives + 1);

        Assert.Equal(-50, slowed.PullSnapshot().Creeps[0].SpeedMagnitude);
        Assert.Equal(1, slowed.EffectsByOrder[0]);
        Assert.Equal(0, passed.PullSnapshot().Creeps[0].SpeedMagnitude);
        Assert.Equal(0, passed.EffectsByOrder[0]);
    }

    [Fact]
    public void A_slow_never_takes_a_body_below_the_speed_floor()
    {
        int arrives = ReachingHex(2);
        Match halted = Corridor("order 0 1 1 0", TimedOrder.Of(4, 2, 0, arrives));

        halted.Advance(arrives + 1);
        long before = halted.PullSnapshot().Creeps[0].DistanceAlongPath.Raw;
        halted.Advance(1);
        long walked = halted.PullSnapshot().Creeps[0].DistanceAlongPath.Raw - before;

        Assert.Equal(Fix64.FromRatio(Effects.FloorSpeed(WalkerSpeed), 1000).Raw, walked);
        Assert.True(halted.Resolve().FinalTick > 0);
    }

    [Fact]
    public void A_strip_lands_on_the_body_in_its_area_and_not_on_the_one_behind_it()
    {
        int arrives = ReachingHex(2);
        Match match = Corridor("order 0 1 2 0", TimedOrder.Of(2, 2, 0, arrives));

        match.Advance(arrives + 1);
        CreepSnapshot[] creeps = match.PullSnapshot().Creeps.ToArray();

        Assert.Equal(-50, creeps[0].ArmourMagnitude);
        Assert.Equal(0, creeps[1].ArmourMagnitude);
        Assert.Equal(1, match.EffectsByOrder[0]);
    }

    [Fact]
    public void An_order_announces_itself_once_with_its_hex_its_tick_and_its_radius()
    {
        var events = new OrderLog();
        Match match = Corridor("order 0 1 1 0", TimedOrder.Of(5, 4, 1, 77));

        match.Advance(int.MaxValue, events);

        Assert.Equal(new[] { (5, 4, 1, 77, 1000) }, events.Fired);
    }

    [Fact]
    public void An_order_given_after_the_match_has_ended_fires_on_nothing_and_moves_nothing()
    {
        UnitTypeTable types = TheOrders.Types();
        HexMap map = TheMatch.Map();
        (int column, int row) = TheOrders.RoadCell(map, 3);
        TowerLayout layout = TheMatch.Layout(types)
            .Giving(types.Orders.Placed(new[] { TimedOrder.Of(TheOrders.Strike, column, row, OrderTable.LatestTick) }, map));

        MatchResult result = new Match(map, TheRuleset.Committed(), layout, TheMatch.Wave(types), TheMatch.Seed).Resolve();
        GoldenTrace trace = TheMatch.Trace();

        Assert.Equal(trace.FinalTick, result.FinalTick);
        Assert.Equal(trace.At(trace.FinalTick), result.RollingStateHash);
    }

    [Fact]
    public void The_arrival_query_is_the_tick_an_order_first_finds_the_body_on_that_hex()
    {
        UnitType walker = Types().ById(Walker);

        for (int column = 1; column < 9; column++)
        {
            Match match = Corridor("order 0 1 1 0");
            int first = -1;

            while (first < 0)
            {
                match.Advance(1);

                if (match.PullSnapshot().Creeps[0].DistanceAlongPath.ToIntFloor() >= column)
                {
                    first = match.Tick - 1;
                }
            }

            Assert.Equal(first, Arrival.TickReaching(Map, walker, 0, column, 0));
        }

        Assert.Equal(Arrival.OffTheRoad, Arrival.TickReaching(Map, walker, 0, 3, 1));
        Assert.Equal(Arrival.OffTheRoad, Arrival.TickReaching(Map, walker, 0, 30, 0));
    }

    [Fact]
    public void The_arrival_query_gives_each_slots_first_and_last_body_and_a_release_shifts_both()
    {
        UnitTypeTable types = Types();
        WaveScript wave = WaveScript.Parse("orders wave", "order 0 1 3 0\norder 500 2 2 0", types);
        IReadOnlyList<SlotArrival> arrivals = Arrival.OnHex(Map, wave, 4, 0);
        int alone = ReachingHex(4);

        Assert.Equal(2, arrivals.Count);
        Assert.Equal(alone, arrivals[0].First);
        Assert.Equal(alone + (2 * Match.SpawnIntervalTicks), arrivals[0].Last);
        Assert.Equal(alone + 500, arrivals[1].First);
        Assert.Equal(alone + 500 + Match.SpawnIntervalTicks, arrivals[1].Last);
        Assert.Empty(Arrival.OnHex(Map, wave, 4, 1));
    }

    [Fact]
    public void The_arrival_query_answers_per_slot_of_a_phase_even_where_a_delay_reorders_the_wave()
    {
        UnitTypeTable types = Types();
        BuildPhase phase = BuildPhase.Of(WaveSlot.Of(Walker, 2, 500), WaveSlot.Empty, WaveSlot.Of(Immune, 1));
        IReadOnlyList<SlotArrival> arrivals = Arrival.OfSlots(Map, phase, types, 4, 0);
        int alone = ReachingHex(4);

        Assert.Equal(new[] { 0, 2 }, arrivals.Select(arrival => arrival.Index));
        Assert.Equal(alone + 500, arrivals[0].First);
        Assert.Equal(alone + 500 + Match.SpawnIntervalTicks, arrivals[0].Last);
        Assert.Equal(alone + (2 * Match.SpawnIntervalTicks), arrivals[1].First);
        Assert.Equal(Immune, arrivals[1].Type.Id);
    }

    private sealed class OrderLog : IMatchEvents
    {
        public List<(int Id, int Column, int Row, int Tick, int Radius)> Fired { get; } = new();

        public void OrderFired(int orderId, int column, int row, int tick, int radiusMilliHex) =>
            Fired.Add((orderId, column, row, tick, radiusMilliHex));

        public void TowerFired(int towerId, int targetId)
        {
        }

        public void CreepDamaged(int creepId, int amount)
        {
        }

        public void CreepDied(int creepId)
        {
        }

        public void CreepLeaked(int creepId)
        {
        }

        public void CreepTransformed(int creepId, int typeId)
        {
        }

        public void CreepRaised(int creepId, int raisedCreepId)
        {
        }

        public void BountyPaid(int creepId, int gold)
        {
        }

        public void ProjectileOrphaned(int projectileId)
        {
        }

        public void CreepOvertook(int creepId, int overtakenCreepId)
        {
        }

        public void BlastLanded(int centreId, int radiusMilliHex, BubblePayload payload)
        {
        }

        public void AuraPulsed(int emitterId, int radiusMilliHex, BubblePayload payload)
        {
        }
    }
}
