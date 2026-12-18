using Sim.Cli;

namespace Sim.Tests;

public class UnbuildableGroundTests
{
    private const int Soldier = 11;

    private const string RoadThroughTheWilds = """
        ~~~~~~~~~
        S#######E
        TT^..^TT^

        aaaaaaaaa
        aaaaaaaaa
        aaaaaaaaa
        """;

    [Fact]
    public void Water_forest_and_rock_parse_as_their_own_kinds_and_leave_the_corridor_alone()
    {
        HexMap map = HexMap.Parse("wild map", RoadThroughTheWilds);

        Assert.Equal(MapCell.Water, map.CellAt(0, 0));
        Assert.Equal(MapCell.Forest, map.CellAt(0, 2));
        Assert.Equal(MapCell.Rock, map.CellAt(2, 2));
        Assert.Equal(MapCell.Ground, map.CellAt(3, 2));
        Assert.Equal(9, map.Route.Count);

        Assert.False(map.IsBuildable(0, 0));
        Assert.False(map.IsBuildable(0, 2));
        Assert.False(map.IsBuildable(2, 2));
        Assert.False(map.IsBuildable(1, 1));
        Assert.True(map.IsBuildable(3, 2));
    }

    [Fact]
    public void A_map_of_only_the_old_kinds_hashes_exactly_as_it_did()
    {
        HexMap committed = HexMap.Parse(File.ReadAllText(RepoLayout.MapFile));

        Assert.Equal(
            committed.MapHash,
            HexMap.FromCells(
                "map", committed.Width, committed.Height, committed.ToCellBytes(), committed.ToLevelBytes()).MapHash);
    }

    [Theory]
    [InlineData((byte)MapCell.Water)]
    [InlineData((byte)MapCell.Forest)]
    [InlineData((byte)MapCell.Rock)]
    public void The_cell_bytes_accept_each_unbuildable_kind(byte kind)
    {
        HexMap map = HexMap.Parse("wild map", RoadThroughTheWilds);
        byte[] cells = map.ToCellBytes();
        cells[(2 * map.Width) + 3] = kind;

        HexMap read = HexMap.FromCells("inlined", map.Width, map.Height, cells, map.ToLevelBytes());

        Assert.Equal((MapCell)kind, read.CellAt(3, 2));
        Assert.NotEqual(map.MapHash, read.MapHash);
    }

    [Fact]
    public void The_cell_bytes_refuse_the_byte_after_the_last_kind()
    {
        HexMap map = HexMap.Parse("wild map", RoadThroughTheWilds);
        byte[] cells = map.ToCellBytes();
        cells[0] = (byte)MapCell.DamageBonus + 1;

        ContentException thrown = Assert.Throws<ContentException>(
            () => HexMap.FromCells("inlined", map.Width, map.Height, cells, map.ToLevelBytes()));

        Assert.Contains("8 for a damage", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_map_character_names_the_new_ones_in_its_refusal()
    {
        ContentException thrown = Assert.Throws<ContentException>(
            () => HexMap.Parse("wild map", RoadThroughTheWilds.Replace("~", "w", StringComparison.Ordinal)));

        Assert.Contains("'~' for water", thrown.Message, StringComparison.Ordinal);
        Assert.Contains("'T' for forest", thrown.Message, StringComparison.Ordinal);
        Assert.Contains("'^' for rock", thrown.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, 0, "water")]
    [InlineData(0, 2, "forest")]
    [InlineData(2, 2, "rock")]
    public void A_footing_on_unbuildable_ground_is_impossible_and_says_which_ground(
        int column, int row, string kind)
    {
        HexMap map = HexMap.Parse("wild map", RoadThroughTheWilds);

        Footing footing = Footing.Of(map, TheRuleset.Committed(), TheMatch.Types().ById(Soldier), column, row);

        Assert.False(footing.Possible);
        Assert.False(footing.Sound);
        Assert.Contains("which is a " + kind + " hex", footing.Fault, StringComparison.Ordinal);
    }

    [Fact]
    public void A_footing_beside_them_on_plain_ground_still_stands()
    {
        HexMap map = HexMap.Parse("wild map", RoadThroughTheWilds);

        Assert.True(Footing.Of(map, TheRuleset.Committed(), TheMatch.Types().ById(Soldier), 3, 2).Sound);
    }

    [Fact]
    public void A_build_phase_placing_on_water_is_refused()
    {
        Run run = TheBuild.Fresh();
        HexMap map = HexMap.Parse("wild map", RoadThroughTheWilds);

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => Resolved(run, map, BuildPhase.Of().With(BuildAction.Of(ActionKind.Place, Soldier, 4, 0))));

        Assert.Contains("water", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_defense_file_standing_a_tower_on_forest_refuses_to_load()
    {
        HexMap map = HexMap.Parse("wild map", RoadThroughTheWilds);
        UnitTypeTable types = TheMatch.Types();

        ContentException thrown = Assert.Throws<ContentException>(
            () => TowerCoverage.For(map, TheRuleset.Committed(), TowerLayout.Parse("wild defense", "tower 11 1 2", types)));

        Assert.Contains("forest", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_scripted_defense_builds_only_on_buildable_ground()
    {
        Run run = TheBuild.Fresh();
        HexMap map = HexMap.Parse("wild map", RoadThroughTheWilds);

        IReadOnlyList<BuildAction> actions = CoverThenUpgradeBot.Decide(
            map, run.Rules, run.Types, run.Costs, run.Ladder, Board.Empty, Purse.Holding(1000), 0);

        Assert.Contains(actions, action => action.Kind == ActionKind.Place);

        foreach (BuildAction action in actions)
        {
            Assert.True(map.IsBuildable(action.Column, action.Row));
        }

        Build built = Resolved(run, map, BuildPhase.Of().With(actions), 1000);

        Assert.True(built.Board.Count > 0);
    }

    [Fact]
    public void The_board_drawing_writes_each_kind_with_its_map_character()
    {
        HexMap map = HexMap.Parse("wild map", RoadThroughTheWilds);
        UnitTypeTable types = TheMatch.Types();

        string[] drawn = BoardMap.ToText(map, Board.Empty, TheLadder.Committed(types)).Split('\n');

        Assert.StartsWith("0~~~~~~~~~", drawn[1].Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.StartsWith("2TT^..^TT^", drawn[3].Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void The_map_picture_fills_each_kind_apart_from_ground()
    {
        HexMap wild = HexMap.Parse("wild map", RoadThroughTheWilds);
        HexMap plain = HexMap.Parse(
            "plain map",
            RoadThroughTheWilds
                .Replace("~", ".", StringComparison.Ordinal)
                .Replace("T", ".", StringComparison.Ordinal)
                .Replace("^", ".", StringComparison.Ordinal));

        Assert.NotEqual(MapPicture.ToSvg(plain), MapPicture.ToSvg(wild));
        Assert.Equal(
            MapPicture.ToSvg(plain).Split("<polygon").Length,
            MapPicture.ToSvg(wild).Split("<polygon").Length);
    }

    private static Build Resolved(Run run, HexMap map, BuildPhase phase, int gold = 1000) =>
        phase.Resolve(
            run.Round + 1,
            run.Carrying,
            run.Ladder,
            Purse.Holding(gold),
            0,
            run.Costs,
            run.Types,
            map,
            run.Rules,
            Board.Empty);
}
