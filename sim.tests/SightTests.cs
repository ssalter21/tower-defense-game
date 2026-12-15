namespace Sim.Tests;

public class SightTests
{
    private const string AFlatRoad = """
        S#####E
        .......
        .......

        aaaaaaa
        aaaaaaa
        aaaaaaa
        """;

    private const string AHillBesideTheRoad = """
        S#####E
        .......
        .......

        aaaaaaa
        aaeaaaa
        aaaaaaa
        """;

    private const string AHillLevelWithTheTower = """
        S#####E
        .......
        .......

        aaaaaaa
        aaccaaa
        aaaaaaa
        """;

    private const string AHillOneAboveTheTower = """
        S#####E
        .......
        .......

        aaaaaaa
        aadcaaa
        aaaaaaa
        """;

    private const string AHillOnEachSide = """
        S#####E
        .......
        .......

        aaaaaaa
        aaeaeaa
        aaaaaaa
        """;

    private const string ARaisedRoadCell = """
        S#####E
        .......
        .......

        aaaeaaa
        aaaaaaa
        aaaaaaa
        """;

    private const string ARidgeAlongTheRoad = """
        S#####E
        .......
        .......

        aaaaaaa
        eeeeeee
        aaaaaaa
        """;

    private const string Units = """
        layout 5
        unit  1  walker  moving  100000  27  0     0  0  0  0  0  none     0  4  4   none    armoured  0  0  1  none  none    none    0   none      0    0   none  none  0
        unit  3  bolt    placed  0       0   3000  5  2  1  4  9  hitscan  0  0  20  pierce  none      0  0  1  none  none    none    0   none      0    0   none  none  0
        unit  4  sweep   placed  0       0   1000  5  2  1  4  9  hitscan  0  0  20  pierce  none      0  0  1  3000  self    enemy   0   damage    0    0   none  none  0
        unit  5  blast   placed  0       0   1000  5  2  1  4  9  hitscan  0  0  20  pierce  none      0  0  1  3000  target  enemy   0   damage    0    0   none  none  0
        unit  6  frost   placed  0       0   1000  5  2  1  4  9  hitscan  0  0  20  pierce  none      0  0  1  3000  self    enemy   10  speed     -40  20  none  none  0
        unit  7  rally   placed  0       0   1000  5  2  1  4  9  hitscan  0  0  20  pierce  none      0  0  1  2000  self    friend  10  cooldown  -10  20  none  none  0
        unit  8  bolt2   placed  0       0   2000  5  2  1  4  9  hitscan  0  0  20  pierce  none      0  0  1  none  none    none    0   none      0    0   none  none  0
        """;

    private const string AColumnOfWalkers = "order 0 1 6 0";

    private const ulong Seed = 20261215UL;

    public static IEnumerable<object[]> Axes() =>
        Enumerable.Range(0, Hex.DirectionCount).Select(direction => new object[] { direction });

    [Theory]
    [MemberData(nameof(Axes))]
    public void A_line_along_an_axis_is_the_hexes_on_that_axis(int direction)
    {
        var from = new Hex(3, -2);
        Hex to = from;

        for (int step = 0; step < 5; step++)
        {
            to = to.Neighbour(direction);
        }

        IReadOnlyList<Hex> line = Sight.Line(from, to);
        Hex expected = from;

        Assert.Equal(4, line.Count);

        foreach (Hex between in line)
        {
            expected = expected.Neighbour(direction);
            Assert.Equal(expected, between);
        }
    }

    [Fact]
    public void A_line_through_a_tie_point_takes_the_same_side_every_time()
    {
        var from = new Hex(0, 0);
        var to = new Hex(1, 1);

        IReadOnlyList<Hex> first = Sight.Line(from, to);

        Assert.Equal(new[] { new Hex(1, 0) }, first);

        for (int call = 0; call < 10; call++)
        {
            Assert.Equal(first, Sight.Line(from, to));
        }

        Assert.Equal(first, Sight.Line(to, from));
    }

    [Fact]
    public void A_line_names_only_the_hexes_strictly_between_its_ends()
    {
        var from = new Hex(0, 0);

        Assert.Empty(Sight.Line(from, from));
        Assert.Empty(Sight.Line(from, from.Neighbour(2)));
        Assert.DoesNotContain(from, Sight.Line(from, new Hex(4, -1)));
        Assert.DoesNotContain(new Hex(4, -1), Sight.Line(from, new Hex(4, -1)));
        Assert.Equal(3, Sight.Line(from, new Hex(4, -1)).Count);
    }

    [Fact]
    public void Neither_end_of_the_line_ever_blocks_it()
    {
        HexMap map = HexMap.Parse("raised road", ARaisedRoadCell);
        Hex onTheGround = Hex.FromOddRowOffset(3, 1);
        Hex raised = Hex.FromOddRowOffset(3, 0);

        Assert.Equal(4, map.LevelAt(raised));
        Assert.True(Sight.Clear(map, onTheGround, raised));
        Assert.True(Sight.Clear(map, raised, onTheGround));
        Assert.True(Sight.Clear(map, onTheGround, onTheGround));
    }

    [Fact]
    public void A_hex_at_the_towers_own_level_does_not_block_and_one_above_it_does()
    {
        Hex tower = Hex.FromOddRowOffset(3, 1);
        Hex beyond = Hex.FromOddRowOffset(1, 0);
        HexMap level = HexMap.Parse("level", AHillLevelWithTheTower);
        HexMap higher = HexMap.Parse("higher", AHillOneAboveTheTower);

        Assert.Contains(Hex.FromOddRowOffset(2, 1), Sight.Line(tower, beyond));
        Assert.Equal(2, level.LevelAt(tower));
        Assert.Equal(2, level.LevelAt(Hex.FromOddRowOffset(2, 1)));
        Assert.Equal(2, higher.LevelAt(tower));
        Assert.Equal(3, higher.LevelAt(Hex.FromOddRowOffset(2, 1)));

        Assert.True(Sight.Clear(level, tower, beyond));
        Assert.False(Sight.Clear(higher, tower, beyond));
    }
    [Fact]
    public void A_line_that_leaves_the_grid_is_not_blocked_by_what_is_not_there()
    {
        HexMap map = HexMap.Parse("ridge", ARidgeAlongTheRoad);

        Assert.True(Sight.Clear(map, Hex.FromOddRowOffset(0, 2), Hex.FromOddRowOffset(-3, 2)));
    }

    [Theory]
    [InlineData(AFlatRoad, new[] { 1, 6 })]
    [InlineData(AHillBesideTheRoad, new[] { 2, 6 })]
    [InlineData(AHillOnEachSide, new[] { 2, 5 })]
    [InlineData(ARaisedRoadCell, new[] { 1, 1, 3, 6 })]
    public void A_hill_removes_exactly_the_route_cells_it_hides_from_coverage(string map, int[] runs)
    {
        UnitTypeTable types = UnitTypeTable.Parse("sight units", Units);
        TowerCoverage coverage = TowerCoverage.For(
            HexMap.Parse("sight map", map),
            TheRuleset.Committed(),
            TowerLayout.Parse("sight defense", "tower 3 3 1", types));

        var spelled = new List<int>();

        for (int interval = 0; interval < coverage.IntervalCount(0); interval++)
        {
            spelled.Add(WholeOf(coverage.IntervalStart(0, interval)));
            spelled.Add(WholeOf(coverage.IntervalEnd(0, interval)));
        }

        Assert.Equal(runs, spelled);
    }

    [Fact]
    public void A_tower_that_sees_the_route_only_through_a_ridge_does_not_reach_it()
    {
        UnitType bolt = UnitTypeTable.Parse("sight units", Units).ById(8);

        Footing flat = Footing.Of(HexMap.Parse("flat", AFlatRoad), TheRuleset.Committed(), bolt, 3, 2);
        Footing hidden = Footing.Of(HexMap.Parse("ridge", ARidgeAlongTheRoad), TheRuleset.Committed(), bolt, 3, 2);

        Assert.True(flat.Sound);
        Assert.True(hidden.Possible);
        Assert.False(hidden.ReachesRoute);
        Assert.Contains("hills", hidden.Fault, StringComparison.Ordinal);
    }

    [Fact]
    public void A_defense_file_tower_that_sees_no_route_is_refused_as_today()
    {
        UnitTypeTable types = UnitTypeTable.Parse("sight units", Units);

        Assert.Throws<ContentException>(
            () => TowerCoverage.For(
                HexMap.Parse("ridge", ARidgeAlongTheRoad),
                TheRuleset.Committed(),
                TowerLayout.Parse("sight defense", "tower 8 3 2", types)));
    }

    [Fact]
    public void A_sweep_centred_on_the_tower_does_not_land_on_a_body_the_hill_hides()
    {
        int flat = Landings(AFlatRoad, "tower 4 3 1");
        int hidden = Landings(AHillBesideTheRoad, "tower 4 3 1");

        Assert.True(hidden < flat, $"the hill hid nothing from the sweep: {hidden} landings against {flat}.");
    }

    [Fact]
    public void A_blast_centred_on_the_target_spreads_whatever_the_tower_can_see()
    {
        int flat = Landings(AFlatRoad, "tower 5 3 1");
        int hidden = Landings(AHillBesideTheRoad, "tower 5 3 1");
        int fired = Fired(AFlatRoad, "tower 5 3 1");

        Assert.Equal(flat, hidden);
        Assert.True(flat > fired, $"the blast reached only what it was aimed at: {flat} landings for {fired} shots.");
    }

    [Fact]
    public void An_aura_from_a_tower_does_not_reach_a_walker_the_hill_hides()
    {
        int flat = FirstTickSlowed(AFlatRoad);
        int hidden = FirstTickSlowed(AHillBesideTheRoad);

        Assert.True(flat > 0, "the aura never slowed the walker at all, so this proves nothing.");
        Assert.True(hidden > flat, $"the walker was slowed on tick {hidden} behind the hill and {flat} on the flat.");
    }

    [Fact]
    public void An_aura_from_a_tower_reaches_another_tower_over_a_hill()
    {
        HexMap map = HexMap.Parse("hill between towers", AHillBesideTheRoad);
        UnitTypeTable types = UnitTypeTable.Parse("sight units", Units);

        Assert.False(Sight.Clear(map, Hex.FromOddRowOffset(1, 1), Hex.FromOddRowOffset(3, 1)));

        var match = new Match(
            map,
            TheRuleset.Committed(),
            TowerLayout.Parse("sight defense", "tower 7 1 1\ntower 3 3 1", types),
            WaveScript.Parse("sight wave", AColumnOfWalkers, types),
            Seed);

        bool rallied = false;

        for (int tick = 0; tick < 40 && !match.IsFinished; tick++)
        {
            match.Advance(1);
            rallied = rallied || match.PullSnapshot().Towers[1].CooldownMagnitude == -10;
        }

        Assert.True(rallied, "the aura never reached the tower across the hill.");
    }

    private static int WholeOf(Fix64 value)
    {
        int whole = 0;

        while (Fix64.FromInt(whole + 1).Raw <= value.Raw)
        {
            whole++;
        }

        return whole;
    }

    private static int Landings(string map, string defense)
    {
        TheMatch.EventLog log = Played(map, defense);

        return log.IndicesOf("damaged").Length;
    }

    private static int Fired(string map, string defense) => Played(map, defense).IndicesOf("fired").Length;

    private static TheMatch.EventLog Played(string map, string defense)
    {
        UnitTypeTable types = UnitTypeTable.Parse("sight units", Units);
        var log = new TheMatch.EventLog();

        new Match(
            HexMap.Parse("sight map", map),
            TheRuleset.Committed(),
            TowerLayout.Parse("sight defense", defense, types),
            WaveScript.Parse("sight wave", AColumnOfWalkers, types),
            Seed).Resolve(log);

        return log;
    }

    private static int FirstTickSlowed(string map)
    {
        UnitTypeTable types = UnitTypeTable.Parse("sight units", Units);
        var match = new Match(
            HexMap.Parse("sight map", map),
            TheRuleset.Committed(),
            TowerLayout.Parse("sight defense", "tower 6 3 1", types),
            WaveScript.Parse("sight wave", "order 0 1 1 0", types),
            Seed);

        while (!match.IsFinished)
        {
            match.Advance(1);
            Snapshot snapshot = match.PullSnapshot();

            if (snapshot.Creeps.Count > 0 && snapshot.Creeps[0].SpeedMagnitude != 0)
            {
                return snapshot.Tick;
            }
        }

        return -1;
    }
}
