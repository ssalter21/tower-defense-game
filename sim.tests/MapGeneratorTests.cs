namespace Sim.Tests;

public class MapGeneratorTests
{
    private const int Minion = 1;

    private const int ValidatedSeeds = 500;

    private static readonly Lazy<(HexMap Map, int Attempts)[]> LazyGenerated = new(GenerateMany);

    private static (HexMap Map, int Attempts)[] Generated => LazyGenerated.Value;

    private static TerrainRules Terrain() => TerrainRules.Parse(File.ReadAllText(RepoLayout.TerrainFile));

    private static TerrainRules TerrainWith(string row, string replacement)
    {
        string text = File.ReadAllText(RepoLayout.TerrainFile);

        Assert.Contains(row, text, StringComparison.Ordinal);

        return TerrainRules.Parse(text.Replace(row, replacement, StringComparison.Ordinal));
    }

    private static (HexMap Map, int Attempts)[] GenerateMany()
    {
        TerrainRules terrain = Terrain();
        Ruleset rules = TheRuleset.Committed();
        var generated = new (HexMap Map, int Attempts)[ValidatedSeeds];

        Parallel.For(0, ValidatedSeeds, seed =>
        {
            HexMap map = MapGenerator.Generate(terrain, rules, (ulong)seed, out int attempts);
            generated[seed] = (map, attempts);
        });

        return generated;
    }

    [Fact]
    public void The_pocket_range_is_the_commonest_range_among_the_towers_a_player_places_outright()
    {
        UnitTypeTable types = TheMatch.Types();
        UpgradeLadder ladder = TheLadder.Committed(types);
        var reachedByUpgrade = new HashSet<int>(ladder.Edges.Select(edge => edge.To));

        int commonest = types.Types
            .Where(type => type.Role == UnitRole.Placed && !reachedByUpgrade.Contains(type.Id))
            .GroupBy(type => type.RangeMilliHex)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .First()
            .Key;

        Assert.Equal(commonest, Terrain().PocketRangeMilliHex);
    }

    [Fact]
    public void The_pocket_cap_is_below_the_worst_pocket_on_the_committed_map()
    {
        TerrainRules terrain = Terrain();
        HexMap committed = HexMap.Parse(File.ReadAllText(RepoLayout.MapFile));
        int worst = PocketsOf(terrain, TheRuleset.Committed(), committed, withBonus: true).Max();

        Assert.Equal(5, worst);
        Assert.True(terrain.PocketCap < worst);
        Assert.Contains(TerrainConstraint.PocketCap, MapGenerator.Check(terrain, TheRuleset.Committed(), committed));
    }

    [Fact]
    public void Every_one_of_five_hundred_seeds_yields_a_map_every_rule_holds_on_within_the_attempt_limit()
    {
        TerrainRules terrain = Terrain();
        Ruleset rules = TheRuleset.Committed();

        for (int seed = 0; seed < Generated.Length; seed++)
        {
            (HexMap map, int attempts) = Generated[seed];

            Assert.InRange(attempts, 1, terrain.MostAttempts);
            Assert.True(Broken(terrain, rules, map).Count == 0, "seed " + seed + ": " + string.Join(", ", Broken(terrain, rules, map)));
            Assert.Empty(MapGenerator.Check(terrain, rules, map));
        }
    }

    [Fact]
    public void Distinct_seeds_give_distinct_maps()
    {
        Assert.Equal(Generated.Length, Generated.Select(generated => generated.Map.MapHash).Distinct().Count());
    }

    [Fact]
    public void Unbuildable_ground_sits_on_better_pockets_than_the_ground_left_open()
    {
        TerrainRules terrain = Terrain();
        Ruleset rules = TheRuleset.Committed();
        long closedTotal = 0;
        long closedCount = 0;
        long openTotal = 0;
        long openCount = 0;

        foreach ((HexMap map, _) in Generated)
        {
            int[] bare = PocketsOf(terrain, rules, map, withBonus: false);

            for (int row = 0; row < map.Height; row++)
            {
                for (int column = 0; column < map.Width; column++)
                {
                    MapCell cell = map.CellAt(column, row);
                    int score = bare[(row * map.Width) + column];

                    if (MapCells.IsCorridor(cell))
                    {
                        continue;
                    }

                    if (MapCells.IsBuildable(cell))
                    {
                        openTotal += score;
                        openCount++;
                    }
                    else
                    {
                        closedTotal += score;
                        closedCount++;
                    }
                }
            }
        }

        Assert.True(closedTotal * openCount > openTotal * closedCount);
    }

    [Fact]
    public void A_map_writes_out_as_text_that_reads_back_to_the_same_hash()
    {
        HexMap committed = HexMap.Parse(File.ReadAllText(RepoLayout.MapFile));

        Assert.Equal(committed.MapHash, HexMap.Parse(committed.ToText()).MapHash);

        for (int seed = 0; seed < 20; seed++)
        {
            HexMap map = Generated[seed].Map;

            Assert.Equal(map.MapHash, HexMap.Parse(map.ToText()).MapHash);
        }
    }

    [Fact]
    public void The_same_seed_draws_the_same_map_and_a_run_seed_draws_through_its_own_salt()
    {
        TerrainRules terrain = Terrain();
        Ruleset rules = TheRuleset.Committed();

        Assert.Equal(Generated[7].Map.MapHash, MapGenerator.Generate(terrain, rules, 7).MapHash);
        Assert.Equal(
            MapGenerator.Generate(terrain, rules, MapGenerator.MapSeedOf(7)).MapHash,
            MapGenerator.ForRun(terrain, rules, 7).MapHash);
        Assert.NotEqual(Generated[7].Map.MapHash, MapGenerator.ForRun(terrain, rules, 7).MapHash);
    }

    [Fact]
    public void A_seed_that_finds_no_map_within_the_attempt_limit_is_refused()
    {
        string text = File.ReadAllText(RepoLayout.TerrainFile)
            .Replace("ridge     3200      3", "ridge     3200   1000", StringComparison.Ordinal)
            .Replace("attempts   400", "attempts     3", StringComparison.Ordinal);

        Assert.Throws<SimulationException>(() =>
            MapGenerator.Generate(TerrainRules.Parse(text), TheRuleset.Committed(), 1));
    }

    [Theory]
    [InlineData("size        19     13\n", "")]
    [InlineData("size        19     13", "size 0 13")]
    [InlineData("road        45     60", "road 60 45")]
    [InlineData("slope        1", "slope        1\nslope 1")]
    [InlineData("slope        1", "slope 1 2")]
    [InlineData("slope        1", "slant 1")]
    public void The_terrain_file_refuses_a_missing_repeated_unknown_or_out_of_range_row(string row, string replacement)
    {
        string text = File.ReadAllText(RepoLayout.TerrainFile);

        Assert.Contains(row, text, StringComparison.Ordinal);
        Assert.Throws<ContentException>(() => TerrainRules.Parse(text.Replace(row, replacement, StringComparison.Ordinal)));
    }

    [Fact]
    public void Size_is_refused_on_a_board_of_another_shape()
    {
        HexMap small = HexMap.Parse("small", "S###E\n.....\n\naaaaa\naaaaa\n");

        Assert.Contains(TerrainConstraint.Size, MapGenerator.Check(Terrain(), TheRuleset.Committed(), small));
    }

    [Fact]
    public void RoadLength_is_refused_outside_the_band()
    {
        Assert.Empty(MapGenerator.Check(Terrain(), TheRuleset.Committed(), Generated[1].Map));
        Assert.Contains(
            TerrainConstraint.RoadLength,
            MapGenerator.Check(TerrainWith("road        45     60", "road 2 3"), TheRuleset.Committed(), Generated[1].Map));
    }

    [Fact]
    public void RoadEdges_is_refused_on_the_committed_map_which_enters_and_leaves_on_the_top_edge()
    {
        HexMap committed = HexMap.Parse(File.ReadAllText(RepoLayout.MapFile));

        Assert.Contains(TerrainConstraint.RoadEdges, MapGenerator.Check(Terrain(), TheRuleset.Committed(), committed));
    }

    [Fact]
    public void RoadStep_is_refused_where_the_road_climbs_two_levels_even_when_the_slope_allows_it()
    {
        HexMap steep = HexMap.Parse("steep", "S###E\n.....\n\naacaa\naabaa\n");
        IReadOnlyList<TerrainConstraint> failed =
            MapGenerator.Check(TerrainWith("slope        1", "slope 2"), TheRuleset.Committed(), steep);

        Assert.Contains(TerrainConstraint.RoadStep, failed);
        Assert.DoesNotContain(TerrainConstraint.Slope, failed);
    }

    [Fact]
    public void Slope_is_refused_where_two_touching_hexes_off_the_road_differ_by_two_levels()
    {
        HexMap steep = HexMap.Parse("steep", "S###E\n.....\n\naaaaa\naacaa\n");
        IReadOnlyList<TerrainConstraint> failed = MapGenerator.Check(Terrain(), TheRuleset.Committed(), steep);

        Assert.Contains(TerrainConstraint.Slope, failed);
        Assert.DoesNotContain(TerrainConstraint.RoadStep, failed);
    }

    [Fact]
    public void PocketCap_is_refused_where_a_range_hex_reaches_too_much_road_with_its_bonus()
    {
        TerrainRules terrain = Terrain();
        Ruleset rules = TheRuleset.Committed();
        HexMap map = Generated[1].Map;
        int[] bare = PocketsOf(terrain, rules, map, withBonus: false);
        HexMap? boosted = null;

        for (int index = 0; index < bare.Length && boosted is null; index++)
        {
            if (map.CellAt(index % map.Width, index / map.Width) != MapCell.Ground)
            {
                continue;
            }

            HexMap candidate = Mutated(map, (kinds, _) => kinds[index] = (byte)MapCell.RangeBonus);

            if (PocketsOf(terrain, rules, candidate, withBonus: true)[index] > terrain.PocketCap)
            {
                boosted = candidate;
            }
        }

        Assert.NotNull(boosted);
        IReadOnlyList<TerrainConstraint> failed = MapGenerator.Check(terrain, rules, boosted!);

        Assert.Contains(TerrainConstraint.PocketCap, failed);
        Assert.DoesNotContain(TerrainConstraint.PocketsUnbuildable, failed);
    }

    [Fact]
    public void PocketsUnbuildable_is_refused_where_a_hex_over_the_cap_is_opened_to_building()
    {
        TerrainRules terrain = Terrain();
        Ruleset rules = TheRuleset.Committed();
        HexMap map = Generated[1].Map;
        int[] bare = PocketsOf(terrain, rules, map, withBonus: false);
        int over = Array.FindIndex(bare, score => score > terrain.PocketCap);

        Assert.True(over >= 0);
        Assert.False(map.IsBuildable(over % map.Width, over / map.Width));

        HexMap opened = Mutated(map, (kinds, _) => kinds[over] = (byte)MapCell.Ground);

        Assert.Contains(TerrainConstraint.PocketsUnbuildable, MapGenerator.Check(terrain, rules, opened));
    }

    [Fact]
    public void Relief_is_refused_on_a_flat_board()
    {
        HexMap flat = Mutated(Generated[1].Map, (_, levels) => Array.Fill(levels, (byte)0));

        Assert.Contains(TerrainConstraint.Relief, MapGenerator.Check(Terrain(), TheRuleset.Committed(), flat));
    }

    [Fact]
    public void Ridge_is_refused_where_no_hill_hides_enough_road_and_sight_is_what_hides_it()
    {
        TerrainRules terrain = Terrain();
        HexMap map = Generated[1].Map;
        HexMap flat = Mutated(map, (_, levels) => Array.Fill(levels, (byte)0));

        Assert.True(HiddenRoad(map, terrain.RidgeRangeMilliHex) >= terrain.FewestHiddenRoadHexes);
        Assert.Equal(0, HiddenRoad(flat, terrain.RidgeRangeMilliHex));
        Assert.Contains(TerrainConstraint.Ridge, MapGenerator.Check(terrain, TheRuleset.Committed(), flat));
    }

    [Fact]
    public void BonusCount_is_refused_on_a_board_with_no_bonus_hex()
    {
        HexMap plain = Mutated(Generated[1].Map, (kinds, _) =>
        {
            for (int index = 0; index < kinds.Length; index++)
            {
                if (kinds[index] == (byte)MapCell.RangeBonus || kinds[index] == (byte)MapCell.DamageBonus)
                {
                    kinds[index] = (byte)MapCell.Ground;
                }
            }
        });

        Assert.Contains(TerrainConstraint.BonusCount, MapGenerator.Check(Terrain(), TheRuleset.Committed(), plain));
    }

    [Fact]
    public void BonusApart_is_refused_where_two_bonus_hexes_touch()
    {
        HexMap map = Generated[1].Map;
        int beside = -1;

        for (int index = 0; index < map.Width * map.Height && beside < 0; index++)
        {
            MapCell cell = map.CellAt(index % map.Width, index / map.Width);

            if (cell == MapCell.RangeBonus || cell == MapCell.DamageBonus)
            {
                beside = Neighbours(map, index).FirstOrDefault(
                    neighbour => map.CellAt(neighbour % map.Width, neighbour / map.Width) == MapCell.Ground,
                    -1);
            }
        }

        Assert.True(beside >= 0);
        HexMap touching = Mutated(map, (kinds, _) => kinds[beside] = (byte)MapCell.DamageBonus);

        Assert.Contains(TerrainConstraint.BonusApart, MapGenerator.Check(Terrain(), TheRuleset.Committed(), touching));
    }

    [Fact]
    public void BonusOffTopPockets_is_refused_where_a_bonus_hex_stands_on_the_best_pocket()
    {
        TerrainRules terrain = Terrain();
        Ruleset rules = TheRuleset.Committed();
        HexMap map = Generated[1].Map;
        int[] bare = PocketsOf(terrain, rules, map, withBonus: false);
        int best = -1;

        for (int index = 0; index < bare.Length; index++)
        {
            if (map.CellAt(index % map.Width, index / map.Width) == MapCell.Ground && (best < 0 || bare[index] > bare[best]))
            {
                best = index;
            }
        }

        HexMap topped = Mutated(map, (kinds, _) => kinds[best] = (byte)MapCell.DamageBonus);

        Assert.Contains(TerrainConstraint.BonusOffTopPockets, MapGenerator.Check(terrain, rules, topped));
    }

    [Fact]
    public void WaterLow_is_refused_where_water_stands_on_the_highest_ground()
    {
        HexMap map = Generated[1].Map;
        int high = HighestGround(map);
        int beside = Neighbours(map, high).First(neighbour => !MapCells.IsCorridor(CellOf(map, neighbour)));
        HexMap flooded = Mutated(map, (kinds, _) =>
        {
            kinds[high] = (byte)MapCell.Water;
            kinds[beside] = (byte)MapCell.Water;
        });

        Assert.Contains(TerrainConstraint.WaterLow, MapGenerator.Check(Terrain(), TheRuleset.Committed(), flooded));
    }

    [Fact]
    public void WaterBodies_is_refused_for_a_lone_hex_of_water()
    {
        TerrainRules terrain = Terrain();
        HexMap map = Generated[1].Map;
        int lowest = map.ToLevelBytes().Min();
        int lone = LoneGround(map, MapCell.Water, index => map.ToLevelBytes()[index] <= lowest + terrain.WaterMargin);
        HexMap puddle = Mutated(map, (kinds, _) => kinds[lone] = (byte)MapCell.Water);
        IReadOnlyList<TerrainConstraint> failed = MapGenerator.Check(terrain, TheRuleset.Committed(), puddle);

        Assert.Contains(TerrainConstraint.WaterBodies, failed);
        Assert.DoesNotContain(TerrainConstraint.WaterLow, failed);
    }

    [Fact]
    public void ForestClumps_is_refused_for_a_lone_tree()
    {
        HexMap map = Generated[1].Map;
        int lone = LoneGround(map, MapCell.Forest, _ => true);
        HexMap tree = Mutated(map, (kinds, _) => kinds[lone] = (byte)MapCell.Forest);

        Assert.Contains(TerrainConstraint.ForestClumps, MapGenerator.Check(Terrain(), TheRuleset.Committed(), tree));
    }

    [Fact]
    public void RockHigh_is_refused_for_rock_on_the_lowest_ground()
    {
        HexMap map = Generated[1].Map;
        int lowest = map.ToLevelBytes().Min();
        int low = LoneGround(map, MapCell.Rock, index => map.ToLevelBytes()[index] == lowest);
        HexMap boulder = Mutated(map, (kinds, _) => kinds[low] = (byte)MapCell.Rock);

        Assert.Contains(TerrainConstraint.RockHigh, MapGenerator.Check(Terrain(), TheRuleset.Committed(), boulder));
    }

    [Fact]
    public void RoadRamp_is_refused_where_the_road_climbs_on_a_bend()
    {
        HexMap bend = HexMap.Parse("bend", "S#...\n.##E.\n\naaaaa\nabbba\n");
        HexMap straight = HexMap.Parse("straight", "S###E\n.....\n\naabbb\naabbb\n");

        Assert.Contains(TerrainConstraint.RoadRamp, MapGenerator.Check(Terrain(), TheRuleset.Committed(), bend));
        Assert.DoesNotContain(TerrainConstraint.RoadRamp, MapGenerator.Check(Terrain(), TheRuleset.Committed(), straight));
    }

    [Fact]
    public void RoadRamp_is_refused_where_one_hex_would_climb_both_ways()
    {
        HexMap dip = HexMap.Parse("dip", "S###E\n.....\n\nbbabb\nbbabb\n");

        Assert.Contains(TerrainConstraint.RoadRamp, MapGenerator.Check(Terrain(), TheRuleset.Committed(), dip));
    }

    [Fact]
    public void RoadVerge_is_refused_where_ground_beside_the_road_stands_above_it()
    {
        HexMap banked = HexMap.Parse("banked", "S###E\n.....\n\naaaaa\naabaa\n");
        HexMap level = HexMap.Parse("level", "S###E\n.....\n\naaaaa\naaaaa\n");

        Assert.Contains(TerrainConstraint.RoadVerge, MapGenerator.Check(Terrain(), TheRuleset.Committed(), banked));
        Assert.DoesNotContain(TerrainConstraint.RoadVerge, MapGenerator.Check(Terrain(), TheRuleset.Committed(), level));
    }

    [Fact]
    public void WaterBank_is_refused_where_a_lake_or_the_road_beside_it_steps()
    {
        HexMap lake = HexMap.Parse("lake", "S###E\n.....\n.~~..\n\naaaaa\naaaaa\naabaa\n");
        HexMap shore = HexMap.Parse("shore", "S###E\n.~~..\n\nbbbbb\naaaaa\n");
        HexMap flat = HexMap.Parse("flat", "S###E\n.~~..\n\naaaaa\naaaaa\n");

        Assert.Contains(TerrainConstraint.WaterBank, MapGenerator.Check(Terrain(), TheRuleset.Committed(), lake));
        Assert.Contains(TerrainConstraint.WaterBank, MapGenerator.Check(Terrain(), TheRuleset.Committed(), shore));
        Assert.DoesNotContain(TerrainConstraint.WaterBank, MapGenerator.Check(Terrain(), TheRuleset.Committed(), flat));
    }

    [Fact]
    public void Generated_roads_still_climb()
    {
        int climbing = Generated.Count(generated =>
            generated.Map.Route.Select(step => generated.Map.LevelAt(step)).Distinct().Count() > 2);

        Assert.InRange(climbing, Generated.Length / 2, Generated.Length);
    }

    [Fact]
    public void The_cover_then_upgrade_bot_plays_a_whole_canned_run_legally_on_generated_maps()
    {
        TerrainRules terrain = Terrain();
        Ruleset rules = TheRuleset.Committed();
        UnitTypeTable types = TheMatch.Types();
        UpgradeLadder ladder = TheLadder.Committed(types);
        var boards = Enumerable.Range(1, 10).Select(seed => MapGenerator.ForRun(terrain, rules, (ulong)seed)).ToArray();
        var played = new Run[boards.Length];

        Parallel.For(0, boards.Length, index =>
        {
            HexMap board = boards[index];
            var run = new Run(
                board,
                rules,
                types,
                ladder,
                FieldPool.Canned(board, rules, types, ladder, TowerLayout.Nothing, TheRun.FieldWave(types)),
                (ulong)(index + 1));

            while (!run.IsOver)
            {
                run.Advance(EvenShareBot.Decide(run, Minion));
            }

            played[index] = run;
        });

        for (int index = 0; index < played.Length; index++)
        {
            Assert.True(played[index].IsOver);
            Assert.NotEmpty(played[index].Outcome.Rounds);

            foreach (PlacedTower tower in played[index].Board.Layout().Towers)
            {
                Assert.True(Footing.Of(boards[index], rules, tower.Type, tower.Column, tower.Row).Possible);
            }
        }
    }

    [Fact]
    public void The_map_verb_prints_the_map_a_run_with_that_seed_is_played_on()
    {
        CommandLineResult printed = TheCommandLine.Invoke(
            new[] { "map", "--seed", "42" }.Concat(TheCommandLine.RunContent)).Succeeded();

        Assert.StartsWith("// The map a run with seed 42", printed.Output, StringComparison.Ordinal);
        Assert.Equal(
            MapGenerator.ForRun(Terrain(), TheRuleset.Committed(), 42).MapHash,
            HexMap.Parse(printed.Output).MapHash);
    }

    [Fact]
    public void A_run_verb_plays_on_the_generated_map_when_asked()
    {
        string pool = TheCommandLine.Scratch("generated-map");

        TheCommandLine.Invoke(
            new[] { "store-run", "--seed", "9", "--pool", pool, "--waves", "2", "--generated-map" }
                .Concat(TheCommandLine.RunContent)).Succeeded();

        CommandLineResult refused = TheCommandLine.Invoke(
            new[] { "lobby-score", "--lobby", pool, "--name", "Bob", "--generated-map" }
                .Concat(TheCommandLine.RunContent));

        Assert.NotEqual(0, refused.ExitCode);
        Assert.Contains("plays no seed of its own", refused.Error, StringComparison.Ordinal);
    }

    private static HexMap Mutated(HexMap map, Action<byte[], byte[]> change)
    {
        byte[] kinds = map.ToCellBytes();
        byte[] levels = map.ToLevelBytes();

        change(kinds, levels);

        return HexMap.FromCells("mutated", map.Width, map.Height, kinds, levels);
    }

    private static MapCell CellOf(HexMap map, int index) => map.CellAt(index % map.Width, index / map.Width);

    private static int HighestGround(HexMap map)
    {
        byte[] levels = map.ToLevelBytes();
        int best = -1;

        for (int index = 0; index < levels.Length; index++)
        {
            if (CellOf(map, index) == MapCell.Ground && (best < 0 || levels[index] > levels[best]))
            {
                best = index;
            }
        }

        return best;
    }

    private static int LoneGround(HexMap map, MapCell kind, Func<int, bool> wanted)
    {
        for (int index = 0; index < map.Width * map.Height; index++)
        {
            if (CellOf(map, index) == MapCell.Ground
                && wanted(index)
                && Neighbours(map, index).All(neighbour => CellOf(map, neighbour) != kind))
            {
                return index;
            }
        }

        throw new InvalidOperationException("No lone ground hex for " + kind + " on this map.");
    }

    private static IEnumerable<int> Neighbours(HexMap map, int index)
    {
        Hex hex = Hex.FromOddRowOffset(index % map.Width, index / map.Width);

        for (int direction = 0; direction < Hex.DirectionCount; direction++)
        {
            Hex.ToOddRowOffset(hex.Neighbour(direction), out int column, out int row);

            if (column >= 0 && row >= 0 && column < map.Width && row < map.Height)
            {
                yield return (row * map.Width) + column;
            }
        }
    }

    private static bool Shoots(HexMap map, int fromColumn, int fromRow, int range, Hex target)
    {
        Hex from = Hex.FromOddRowOffset(fromColumn, fromRow);

        return Reach.Shoots(from, map.LevelAt(from), range, target, map.LevelAt(target)) && Sight.Clear(map, from, target);
    }

    private static int[] PocketsOf(TerrainRules terrain, Ruleset rules, HexMap map, bool withBonus)
    {
        var scores = new int[map.Width * map.Height];

        for (int index = 0; index < scores.Length; index++)
        {
            int column = index % map.Width;
            int row = index / map.Width;
            MapCell cell = map.CellAt(column, row);

            if (MapCells.IsCorridor(cell))
            {
                scores[index] = -1;
                continue;
            }

            int range = withBonus && cell == MapCell.RangeBonus
                ? terrain.PocketRangeMilliHex + rules.RangeBonusMilliHex
                : terrain.PocketRangeMilliHex;

            scores[index] = map.Route.Count(step => Shoots(map, column, row, range, step));
        }

        return scores;
    }

    private static int HiddenRoad(HexMap map, int range)
    {
        int hidden = 0;

        foreach (Hex step in map.Route)
        {
            bool hiddenFromSomewhere = false;

            for (int index = 0; index < map.Width * map.Height && !hiddenFromSomewhere; index++)
            {
                int column = index % map.Width;
                int row = index / map.Width;
                Hex from = Hex.FromOddRowOffset(column, row);

                hiddenFromSomewhere = map.IsBuildable(column, row)
                    && Reach.Shoots(from, map.LevelAt(from), range, step, map.LevelAt(step))
                    && !Sight.Clear(map, from, step);
            }

            hidden += hiddenFromSomewhere ? 1 : 0;
        }

        return hidden;
    }

    private static List<int> BodySizes(HexMap map, MapCell kind)
    {
        var seen = new bool[map.Width * map.Height];
        var sizes = new List<int>();

        for (int index = 0; index < seen.Length; index++)
        {
            if (seen[index] || CellOf(map, index) != kind)
            {
                continue;
            }

            var queue = new Queue<int>();
            queue.Enqueue(index);
            seen[index] = true;
            int size = 0;

            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                size++;

                foreach (int neighbour in Neighbours(map, at))
                {
                    if (!seen[neighbour] && CellOf(map, neighbour) == kind)
                    {
                        seen[neighbour] = true;
                        queue.Enqueue(neighbour);
                    }
                }
            }

            sizes.Add(size);
        }

        return sizes;
    }

    private static List<string> Broken(TerrainRules terrain, Ruleset rules, HexMap map)
    {
        var broken = new List<string>();
        byte[] levels = map.ToLevelBytes();
        int count = map.Width * map.Height;
        int lowest = levels.Min();
        int highest = levels.Max();

        if (map.Width != terrain.Width || map.Height != terrain.Height)
        {
            broken.Add("size");
        }

        if (map.Route.Count < terrain.ShortestRoad || map.Route.Count > terrain.LongestRoad)
        {
            broken.Add("road length " + map.Route.Count);
        }

        Hex.ToOddRowOffset(map.Spawn, out int spawnColumn, out _);
        Hex.ToOddRowOffset(map.Exit, out int exitColumn, out _);

        if (spawnColumn != 0 || exitColumn != map.Width - 1)
        {
            broken.Add("road edges");
        }

        for (int step = 1; step < map.Route.Count; step++)
        {
            if (Math.Abs(map.LevelAt(map.Route[step]) - map.LevelAt(map.Route[step - 1])) > terrain.SteepestRoadStep)
            {
                broken.Add("road step at " + step);
            }
        }

        for (int step = 0; step < map.Route.Count; step++)
        {
            int here = map.LevelAt(map.Route[step]);
            int[] beside = new[] { step - 1, step + 1 }.Where(other => other >= 0 && other < map.Route.Count).ToArray();
            int above = beside.Count(other => map.LevelAt(map.Route[other]) > here);
            bool straight = beside.Length == 2
                && map.Route[step - 1].Q + map.Route[step + 1].Q == 2 * map.Route[step].Q
                && map.Route[step - 1].R + map.Route[step + 1].R == 2 * map.Route[step].R;

            if (above == 2 || (above == 1 && !straight))
            {
                broken.Add("road climbs without a ramp at " + step);
            }
        }

        for (int index = 0; index < count; index++)
        {
            int[] roads = Neighbours(map, index).Where(neighbour => MapCells.IsCorridor(CellOf(map, neighbour))).ToArray();

            if (!MapCells.IsCorridor(CellOf(map, index)) && roads.Length > 0 && roads.All(road => levels[road] != levels[index]))
            {
                broken.Add("verge off the road at " + index);
            }

            if (CellOf(map, index) == MapCell.Water
                && (roads.Any(road => levels[road] != levels[index])
                    || Neighbours(map, index).Any(neighbour =>
                        CellOf(map, neighbour) == MapCell.Water && levels[neighbour] != levels[index])))
            {
                broken.Add("stepped water at " + index);
            }
        }

        for (int index = 0; index < count; index++)
        {
            if (Neighbours(map, index).Any(neighbour => Math.Abs(levels[index] - levels[neighbour]) > terrain.SteepestSlope))
            {
                broken.Add("slope at " + index);
            }
        }

        int[] scores = PocketsOf(terrain, rules, map, withBonus: true);
        int[] bare = PocketsOf(terrain, rules, map, withBonus: false);
        var open = new List<int>();

        for (int index = 0; index < count; index++)
        {
            MapCell cell = CellOf(map, index);

            if (MapCells.IsBuildable(cell))
            {
                open.Add(bare[index]);

                if (scores[index] > terrain.PocketCap)
                {
                    broken.Add("pocket cap at " + index);
                }

                if (bare[index] > terrain.PocketCap)
                {
                    broken.Add("open pocket at " + index);
                }
            }
        }

        if (highest - lowest < terrain.LeastRelief)
        {
            broken.Add("relief");
        }

        if (HiddenRoad(map, terrain.RidgeRangeMilliHex) < terrain.FewestHiddenRoadHexes)
        {
            broken.Add("ridge");
        }

        open.Sort((a, b) => b.CompareTo(a));
        int threshold = terrain.TopPockets == 0 ? int.MaxValue : open[terrain.TopPockets - 1];
        int ranges = 0;
        int damages = 0;

        for (int index = 0; index < count; index++)
        {
            MapCell cell = CellOf(map, index);

            if (cell != MapCell.RangeBonus && cell != MapCell.DamageBonus)
            {
                continue;
            }

            ranges += cell == MapCell.RangeBonus ? 1 : 0;
            damages += cell == MapCell.DamageBonus ? 1 : 0;

            if (Neighbours(map, index).Any(neighbour => CellOf(map, neighbour) is MapCell.RangeBonus or MapCell.DamageBonus))
            {
                broken.Add("bonus touching at " + index);
            }

            if (bare[index] >= threshold)
            {
                broken.Add("bonus on a top pocket at " + index);
            }
        }

        if (ranges + damages < terrain.FewestBonusHexes || ranges + damages > terrain.MostBonusHexes || ranges == 0 || damages == 0)
        {
            broken.Add("bonus count");
        }

        for (int index = 0; index < count; index++)
        {
            if (CellOf(map, index) == MapCell.Water && levels[index] > lowest + terrain.WaterMargin)
            {
                broken.Add("high water at " + index);
            }

            if (CellOf(map, index) == MapCell.Rock && levels[index] < highest - terrain.RockMargin)
            {
                broken.Add("low rock at " + index);
            }
        }

        if (BodySizes(map, MapCell.Water).Any(size => size < terrain.SmallestWaterBody))
        {
            broken.Add("small water");
        }

        if (BodySizes(map, MapCell.Forest).Any(size => size < terrain.SmallestForestClump))
        {
            broken.Add("small forest");
        }

        return broken;
    }
}
