using Sim.Cli;

namespace Sim.Tests;

public class VantageTests
{
    private const int Soldier = 11;

    private const string RoadAndARangeHex = """
        S#######E
        ....R....
        ....R....

        aaaaaaaaa
        aaaaaaaaa
        aaaaaaaaa
        """;

    private const string RoadAndADamageHex = """
        S#######E
        ....D....
        .........

        aaaaaaaaa
        aaaaaaaaa
        aaaaaaaaa
        """;

    private const string RoadAndBothBonusHexes = """
        S#######E
        ....R....
        ....D....

        aaaaaaaaa
        aaaaaaaaa
        aaaaaaaaa
        """;

    private const string TheSameRoadOnPlainGround = """
        S#######E
        .........
        .........

        aaaaaaaaa
        aaaaaaaaa
        aaaaaaaaa
        """;

    private const string AWalkerAndATowerAtOneHex = """
        unit 1 walker moving 1000 27 0 0 0 0 0 0 none 0 4
        unit 3 bolt   placed 0 0 1000 6 3 2 9 15 hitscan 0 0
        """;

    private const string OneWalker = "order 0 1 1 0";

    [Fact]
    public void The_committed_ruleset_states_the_vantage_row()
    {
        Ruleset rules = TheRuleset.Committed();

        Assert.Equal(1000, rules.RangeBonusMilliHex);
        Assert.Equal(25, rules.DamageBonusPercent);
    }

    [Fact]
    public void A_ruleset_without_the_vantage_row_refuses()
    {
        ContentException thrown = Assert.Throws<ContentException>(
            () => Ruleset.Parse(TheRuleset.Without("vantage")));

        Assert.Contains("vantage", thrown.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("vantage -1 25")]
    [InlineData("vantage 100001 25")]
    [InlineData("vantage 1000 -1")]
    [InlineData("vantage 1000 1001")]
    [InlineData("vantage 1000")]
    public void A_vantage_row_out_of_range_or_short_refuses(string row)
    {
        Assert.Throws<ContentException>(
            () => Ruleset.Parse(PlantedText.Replace(TheRuleset.Minimal, "vantage 1000 25", row)));
    }

    [Fact]
    public void The_vantage_numbers_move_the_ruleset_hash()
    {
        Ruleset minimal = Ruleset.Parse(TheRuleset.Minimal);

        Assert.NotEqual(
            minimal.ContentHash,
            Ruleset.Parse(PlantedText.Replace(TheRuleset.Minimal, "vantage 1000 25", "vantage 1001 25")).ContentHash);
        Assert.NotEqual(
            minimal.ContentHash,
            Ruleset.Parse(PlantedText.Replace(TheRuleset.Minimal, "vantage 1000 25", "vantage 1000 26")).ContentHash);
    }

    [Fact]
    public void Bonus_hexes_parse_as_their_own_kinds_and_are_buildable()
    {
        HexMap range = HexMap.Parse("range map", RoadAndARangeHex);
        HexMap damage = HexMap.Parse("damage map", RoadAndADamageHex);

        Assert.Equal(MapCell.RangeBonus, range.CellAt(4, 1));
        Assert.Equal(MapCell.DamageBonus, damage.CellAt(4, 1));
        Assert.True(range.IsBuildable(4, 1));
        Assert.True(damage.IsBuildable(4, 1));
    }

    [Theory]
    [InlineData((byte)MapCell.RangeBonus)]
    [InlineData((byte)MapCell.DamageBonus)]
    public void The_cell_bytes_accept_each_bonus_kind(byte kind)
    {
        HexMap map = HexMap.Parse("plain map", TheSameRoadOnPlainGround);
        byte[] cells = map.ToCellBytes();
        cells[map.Width + 4] = kind;

        HexMap read = HexMap.FromCells("inlined", map.Width, map.Height, cells, map.ToLevelBytes());

        Assert.Equal((MapCell)kind, read.CellAt(4, 1));
    }

    [Fact]
    public void A_tower_on_a_range_hex_covers_the_route_one_hex_further()
    {
        UnitTypeTable types = UnitTypeTable.Parse("vantage units", AWalkerAndATowerAtOneHex);
        TowerLayout layout = TowerLayout.Parse("vantage defense", "tower 3 4 1", types);

        TowerCoverage plain = TowerCoverage.For(
            HexMap.Parse("plain map", TheSameRoadOnPlainGround), TheRuleset.Committed(), layout);
        TowerCoverage raised = TowerCoverage.For(
            HexMap.Parse("range map", RoadAndARangeHex), TheRuleset.Committed(), layout);

        Assert.Equal(1, plain.IntervalCount(0));
        Assert.Equal(Fix64.FromInt(4), plain.IntervalStart(0, 0));
        Assert.Equal(Fix64.FromInt(5), plain.IntervalEnd(0, 0));

        Assert.Equal(1, raised.IntervalCount(0));
        Assert.Equal(Fix64.FromInt(3), raised.IntervalStart(0, 0));
        Assert.Equal(Fix64.FromInt(6), raised.IntervalEnd(0, 0));
    }

    [Fact]
    public void A_range_hex_lets_a_tower_reach_a_route_it_otherwise_could_not()
    {
        UnitType bolt = UnitTypeTable.Parse("vantage units", AWalkerAndATowerAtOneHex).ById(3);

        Footing plain = Footing.Of(
            HexMap.Parse("plain map", TheSameRoadOnPlainGround), TheRuleset.Committed(), bolt, 4, 2);
        Footing raised = Footing.Of(
            HexMap.Parse("range map", RoadAndARangeHex), TheRuleset.Committed(), bolt, 4, 2);

        Assert.True(plain.Possible);
        Assert.False(plain.ReachesRoute);
        Assert.True(raised.Sound);
    }

    [Fact]
    public void A_range_hex_adds_the_ruleset_bonus_to_the_attack_range_and_nothing_else_does()
    {
        UnitType bolt = UnitTypeTable.Parse("vantage units", AWalkerAndATowerAtOneHex).ById(3);
        HexMap map = HexMap.Parse("range map", RoadAndARangeHex);
        Ruleset rules = TheRuleset.Committed();

        Assert.Equal(bolt.RangeMilliHex + rules.RangeBonusMilliHex, Footing.RangeOf(map, rules, bolt, 4, 1));
        Assert.Equal(bolt.RangeMilliHex, Footing.RangeOf(map, rules, bolt, 3, 1));
        Assert.Equal(
            bolt.RangeMilliHex,
            Footing.RangeOf(HexMap.Parse("damage map", RoadAndADamageHex), rules, bolt, 4, 1));
    }

    [Fact]
    public void A_tower_on_a_damage_hex_deals_a_quarter_more_of_the_same_roll()
    {
        int plain = FirstHit(TheSameRoadOnPlainGround);
        int boosted = FirstHit(RoadAndADamageHex);

        Assert.InRange(plain, 9, 15);
        Assert.Equal(plain * 125 / 100, boosted);
    }

    [Fact]
    public void Bonus_hexes_take_a_build_phase_placement()
    {
        Run run = TheBuild.Fresh();
        HexMap map = HexMap.Parse("both map", RoadAndBothBonusHexes);

        Build built = BuildPhase
            .Of()
            .With(BuildAction.Of(ActionKind.Place, Soldier, 4, 1))
            .With(BuildAction.Of(ActionKind.Place, Soldier, 4, 2))
            .Resolve(
                run.Round + 1,
                run.Carrying,
                run.Ladder,
                Purse.Holding(1000),
                0,
                run.Costs,
                run.Types,
                map,
                run.Rules,
                Board.Empty);

        Assert.Equal(MapCell.DamageBonus, map.CellAt(4, 2));
        Assert.Equal(2, built.Board.Count);
    }

    [Fact]
    public void The_board_drawing_and_the_map_picture_draw_bonus_hexes()
    {
        HexMap range = HexMap.Parse("range map", RoadAndARangeHex);
        HexMap damage = HexMap.Parse("damage map", RoadAndADamageHex);
        HexMap plain = HexMap.Parse("plain map", TheSameRoadOnPlainGround);
        UpgradeLadder ladder = TheLadder.Committed(TheMatch.Types());

        string[] drawn = BoardMap.ToText(range, Board.Empty, ladder).Split('\n');
        string[] drawnDamage = BoardMap.ToText(damage, Board.Empty, ladder).Split('\n');

        Assert.StartsWith("1....R....", drawn[2].Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.StartsWith("1....D....", drawnDamage[2].Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.NotEqual(MapPicture.ToSvg(plain), MapPicture.ToSvg(range));
        Assert.NotEqual(MapPicture.ToSvg(plain), MapPicture.ToSvg(damage));
        Assert.NotEqual(MapPicture.ToSvg(range), MapPicture.ToSvg(damage));
    }

    private static int FirstHit(string map)
    {
        UnitTypeTable types = UnitTypeTable.Parse("vantage units", AWalkerAndATowerAtOneHex);
        var match = new Match(
            HexMap.Parse("vantage map", map),
            TheRuleset.Committed(),
            TowerLayout.Parse("vantage defense", "tower 3 4 1", types),
            WaveScript.Parse("vantage wave", OneWalker, types),
            20261215UL);
        var events = new TheMatch.EventLog();

        match.Resolve(events);

        return events.Amounts[events.Kinds.IndexOf("damaged")];
    }
}
