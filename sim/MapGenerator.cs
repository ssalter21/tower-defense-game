using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sim
{
    public enum TerrainConstraint
    {
        Size,
        RoadLength,
        RoadEdges,
        RoadStep,
        Slope,
        PocketCap,
        PocketsUnbuildable,
        Relief,
        Ridge,
        BonusCount,
        BonusApart,
        BonusOffTopPockets,
        WaterLow,
        WaterBodies,
        ForestClumps,
        RockHigh,
        RoadRamp,
        RoadVerge,
        WaterBank,
    }

    public static class MapGenerator
    {
        private const string RunMapLabel = "run-map/1";

        private const string Source = "generated map";

        private const int SearchBudget = 20000;

        public static HexMap ForRun(TerrainRules terrain, Ruleset rules, ulong runSeed) =>
            Generate(terrain, rules, MapSeedOf(runSeed));

        public static ulong MapSeedOf(ulong runSeed) =>
            Hash64.Start(RunMapLabel).Add(unchecked((long)runSeed)).Value;

        public static HexMap Generate(TerrainRules terrain, Ruleset rules, ulong seed) =>
            Generate(terrain, rules, seed, out _);

        public static HexMap Generate(TerrainRules terrain, Ruleset rules, ulong seed, out int attempts)
        {
            if (terrain is null)
            {
                throw new ArgumentNullException(nameof(terrain));
            }

            if (rules is null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            var master = new Pcg32(seed);

            for (int attempt = 1; attempt <= terrain.MostAttempts; attempt++)
            {
                ulong candidateSeed = ((ulong)master.NextUInt() << 32) | master.NextUInt();
                HexMap? candidate = Candidate(terrain, rules, new Pcg32(candidateSeed));

                if (candidate is object && Check(terrain, rules, candidate).Count == 0)
                {
                    attempts = attempt;
                    return candidate;
                }
            }

            throw new SimulationException(
                "No map from seed "
                + seed.ToString(CultureInfo.InvariantCulture)
                + " met every terrain rule within "
                + terrain.MostAttempts.ToString(CultureInfo.InvariantCulture)
                + " attempts. The rules in the terrain file ask for more than this board can give, or the "
                + "attempt limit there is too low for them.");
        }

        public static IReadOnlyList<TerrainConstraint> Check(TerrainRules terrain, Ruleset rules, HexMap map)
        {
            if (terrain is null)
            {
                throw new ArgumentNullException(nameof(terrain));
            }

            if (rules is null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            var failed = new List<TerrainConstraint>();
            int width = map.Width;
            int count = width * map.Height;
            int[][] around = Around(width, map.Height);
            byte[] levels = map.ToLevelBytes();
            byte[] kinds = map.ToCellBytes();

            if (width != terrain.Width || map.Height != terrain.Height)
            {
                failed.Add(TerrainConstraint.Size);
            }

            if (map.Route.Count < terrain.ShortestRoad || map.Route.Count > terrain.LongestRoad)
            {
                failed.Add(TerrainConstraint.RoadLength);
            }

            Hex.ToOddRowOffset(map.Spawn, out int spawnColumn, out _);
            Hex.ToOddRowOffset(map.Exit, out int exitColumn, out _);

            if (spawnColumn != 0 || exitColumn != width - 1)
            {
                failed.Add(TerrainConstraint.RoadEdges);
            }

            for (int step = 1; step < map.Route.Count; step++)
            {
                if (Magnitude(map.LevelAt(map.Route[step]) - map.LevelAt(map.Route[step - 1])) > terrain.SteepestRoadStep)
                {
                    failed.Add(TerrainConstraint.RoadStep);
                    break;
                }
            }

            if (!Graded(levels, around, terrain.SteepestSlope))
            {
                failed.Add(TerrainConstraint.Slope);
            }

            if (!Ramped(map))
            {
                failed.Add(TerrainConstraint.RoadRamp);
            }

            if (!Verged(kinds, levels, around))
            {
                failed.Add(TerrainConstraint.RoadVerge);
            }

            if (!Banked(kinds, levels, around))
            {
                failed.Add(TerrainConstraint.WaterBank);
            }

            int[] scores = PocketScores(terrain, rules, map);
            int[] bareScores = PocketScores(terrain, rules, Bare(map));
            bool overCap = false;
            bool overCapBuildable = false;

            for (int index = 0; index < count; index++)
            {
                overCap |= scores[index] > terrain.PocketCap;
                overCapBuildable |= bareScores[index] > terrain.PocketCap && MapCells.IsBuildable((MapCell)kinds[index]);
            }

            if (overCap)
            {
                failed.Add(TerrainConstraint.PocketCap);
            }

            if (overCapBuildable)
            {
                failed.Add(TerrainConstraint.PocketsUnbuildable);
            }

            int lowest = Lowest(levels);
            int highest = Highest(levels);

            if (highest - lowest < terrain.LeastRelief)
            {
                failed.Add(TerrainConstraint.Relief);
            }

            if (HiddenRoadHexes(map, terrain.RidgeRangeMilliHex) < terrain.FewestHiddenRoadHexes)
            {
                failed.Add(TerrainConstraint.Ridge);
            }

            CheckBonuses(terrain, kinds, around, bareScores, failed);

            bool waterHigh = false;
            bool rockLow = false;

            for (int index = 0; index < count; index++)
            {
                waterHigh |= kinds[index] == (byte)MapCell.Water && levels[index] > lowest + terrain.WaterMargin;
                rockLow |= kinds[index] == (byte)MapCell.Rock && levels[index] < highest - terrain.RockMargin;
            }

            if (waterHigh)
            {
                failed.Add(TerrainConstraint.WaterLow);
            }

            if (SmallestBody(kinds, around, MapCell.Water) < terrain.SmallestWaterBody)
            {
                failed.Add(TerrainConstraint.WaterBodies);
            }

            if (SmallestBody(kinds, around, MapCell.Forest) < terrain.SmallestForestClump)
            {
                failed.Add(TerrainConstraint.ForestClumps);
            }

            if (rockLow)
            {
                failed.Add(TerrainConstraint.RockHigh);
            }

            return failed;
        }

        public static int[] PocketScores(TerrainRules terrain, Ruleset rules, HexMap map)
        {
            if (terrain is null)
            {
                throw new ArgumentNullException(nameof(terrain));
            }

            if (rules is null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            var scores = new int[map.Width * map.Height];

            for (int row = 0; row < map.Height; row++)
            {
                for (int column = 0; column < map.Width; column++)
                {
                    int index = (row * map.Width) + column;

                    scores[index] = map.IsBuildable(column, row)
                        ? Reached(map, column, row, RangeAt(map, rules, terrain.PocketRangeMilliHex, column, row))
                        : -1;
                }
            }

            return scores;
        }

        public static HexMap Bare(HexMap map)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            byte[] kinds = map.ToCellBytes();

            for (int index = 0; index < kinds.Length; index++)
            {
                if (!MapCells.IsCorridor((MapCell)kinds[index]))
                {
                    kinds[index] = (byte)MapCell.Ground;
                }
            }

            return HexMap.FromCells(Source, map.Width, map.Height, kinds, map.ToLevelBytes());
        }

        public static int HiddenRoadHexes(HexMap map, int rangeMilliHex)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            int hidden = 0;

            for (int step = 0; step < map.Route.Count; step++)
            {
                if (HiddenFromSomewhere(map, rangeMilliHex, map.Route[step]))
                {
                    hidden++;
                }
            }

            return hidden;
        }

        private static bool HiddenFromSomewhere(HexMap map, int rangeMilliHex, Hex target)
        {
            int targetLevel = map.LevelAt(target);

            for (int row = 0; row < map.Height; row++)
            {
                for (int column = 0; column < map.Width; column++)
                {
                    if (!map.IsBuildable(column, row))
                    {
                        continue;
                    }

                    Hex from = Hex.FromOddRowOffset(column, row);

                    if (Reach.Shoots(from, map.LevelAt(column, row), rangeMilliHex, target, targetLevel)
                        && !Sight.Clear(map, from, target))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void CheckBonuses(
            TerrainRules terrain,
            byte[] kinds,
            int[][] around,
            int[] bareScores,
            List<TerrainConstraint> failed)
        {
            int ranges = 0;
            int damages = 0;
            bool touching = false;

            for (int index = 0; index < kinds.Length; index++)
            {
                if (!IsBonus(kinds[index]))
                {
                    continue;
                }

                ranges += kinds[index] == (byte)MapCell.RangeBonus ? 1 : 0;
                damages += kinds[index] == (byte)MapCell.DamageBonus ? 1 : 0;

                foreach (int neighbour in around[index])
                {
                    touching |= IsBonus(kinds[neighbour]);
                }
            }

            int total = ranges + damages;

            if (total < terrain.FewestBonusHexes
                || total > terrain.MostBonusHexes
                || (terrain.FewestBonusHexes >= 2 && (ranges == 0 || damages == 0)))
            {
                failed.Add(TerrainConstraint.BonusCount);
            }

            if (touching)
            {
                failed.Add(TerrainConstraint.BonusApart);
            }

            int threshold = TopThreshold(kinds, bareScores, terrain.TopPockets);

            for (int index = 0; index < kinds.Length; index++)
            {
                if (IsBonus(kinds[index]) && bareScores[index] >= threshold)
                {
                    failed.Add(TerrainConstraint.BonusOffTopPockets);
                    return;
                }
            }
        }

        private static int TopThreshold(byte[] kinds, int[] bareScores, int top)
        {
            if (top == 0)
            {
                return int.MaxValue;
            }

            var standing = new List<int>();

            for (int index = 0; index < kinds.Length; index++)
            {
                if (MapCells.IsBuildable((MapCell)kinds[index]))
                {
                    standing.Add(bareScores[index]);
                }
            }

            if (standing.Count < top)
            {
                return int.MinValue;
            }

            Sort(standing, (a, b) => a < b);

            return standing[standing.Count - top];
        }

        private static int Magnitude(int value) => value < 0 ? -value : value;

        private static int Larger(int a, int b) => a > b ? a : b;

        private static int Smaller(int a, int b) => a < b ? a : b;

        private static void Sort(List<int> items, Func<int, int, bool> before)
        {
            for (int index = 1; index < items.Count; index++)
            {
                int held = items[index];
                int at = index;

                while (at > 0 && before(held, items[at - 1]))
                {
                    items[at] = items[at - 1];
                    at--;
                }

                items[at] = held;
            }
        }

        private static bool IsBonus(byte kind) =>
            kind == (byte)MapCell.RangeBonus || kind == (byte)MapCell.DamageBonus;

        private static int SmallestBody(byte[] kinds, int[][] around, MapCell kind)
        {
            var seen = new bool[kinds.Length];
            int smallest = int.MaxValue;

            for (int index = 0; index < kinds.Length; index++)
            {
                if (kinds[index] == (byte)kind && !seen[index])
                {
                    int size = Body(index, around, seen, cell => kinds[cell] == (byte)kind).Count;
                    smallest = size < smallest ? size : smallest;
                }
            }

            return smallest;
        }

        private static List<int> Body(int start, int[][] around, bool[] seen, Func<int, bool> member)
        {
            var body = new List<int> { start };
            seen[start] = true;

            for (int next = 0; next < body.Count; next++)
            {
                foreach (int neighbour in around[body[next]])
                {
                    if (!seen[neighbour] && member(neighbour))
                    {
                        seen[neighbour] = true;
                        body.Add(neighbour);
                    }
                }
            }

            return body;
        }

        private static bool Graded(byte[] levels, int[][] around, int steepest)
        {
            for (int index = 0; index < levels.Length; index++)
            {
                foreach (int neighbour in around[index])
                {
                    if (Magnitude(levels[index] - levels[neighbour]) > steepest)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool Ramped(HexMap map)
        {
            for (int step = 0; step < map.Route.Count; step++)
            {
                int here = map.LevelAt(map.Route[step]);
                bool climbsBack = step > 0 && map.LevelAt(map.Route[step - 1]) > here;
                bool climbsOn = step + 1 < map.Route.Count && map.LevelAt(map.Route[step + 1]) > here;

                if ((climbsBack && climbsOn) || ((climbsBack || climbsOn) && !Straight(map.Route, step)))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Straight(IReadOnlyList<Hex> route, int step) =>
            step > 0
            && step + 1 < route.Count
            && route[step - 1].DistanceTo(route[step + 1]) == 2
            && OppositeEdges(route[step - 1], route[step], route[step + 1]);

        private static bool OppositeEdges(Hex before, Hex at, Hex after)
        {
            for (int direction = 0; direction < Hex.DirectionCount; direction++)
            {
                if (at.Neighbour(direction) == after)
                {
                    return at.Neighbour((direction + (Hex.DirectionCount / 2)) % Hex.DirectionCount) == before;
                }
            }

            return false;
        }

        private static bool Verged(byte[] kinds, byte[] levels, int[][] around)
        {
            for (int index = 0; index < kinds.Length; index++)
            {
                if (MapCells.IsCorridor((MapCell)kinds[index]))
                {
                    continue;
                }

                bool beside = false;
                bool level = false;

                foreach (int neighbour in around[index])
                {
                    if (MapCells.IsCorridor((MapCell)kinds[neighbour]))
                    {
                        beside = true;
                        level |= levels[neighbour] == levels[index];
                    }
                }

                if (beside && !level)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Banked(byte[] kinds, byte[] levels, int[][] around)
        {
            for (int index = 0; index < kinds.Length; index++)
            {
                if (kinds[index] == (byte)MapCell.Water && !LiesLevel(index, kinds, levels, around))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool LiesLevel(int index, byte[] kinds, byte[] levels, int[][] around)
        {
            foreach (int neighbour in around[index])
            {
                bool joins = kinds[neighbour] == (byte)MapCell.Water || MapCells.IsCorridor((MapCell)kinds[neighbour]);

                if (joins && levels[neighbour] != levels[index])
                {
                    return false;
                }
            }

            return true;
        }

        private static int RangeAt(HexMap map, Ruleset rules, int rangeMilliHex, int column, int row) =>
            map.CellAt(column, row) == MapCell.RangeBonus ? rangeMilliHex + rules.RangeBonusMilliHex : rangeMilliHex;

        private static int Reached(HexMap map, int column, int row, int rangeMilliHex)
        {
            Hex from = Hex.FromOddRowOffset(column, row);
            int reached = 0;

            for (int step = 0; step < map.Route.Count; step++)
            {
                if (Footing.Reaches(map, from, rangeMilliHex, map.Route[step]))
                {
                    reached++;
                }
            }

            return reached;
        }

        private static HexMap? Candidate(TerrainRules terrain, Ruleset rules, Pcg32 dice)
        {
            int width = terrain.Width;
            int height = terrain.Height;
            int[][] around = Around(width, height);
            List<int>? road = Road(terrain, around, dice);

            if (road is null)
            {
                return null;
            }

            byte[] levels = Levels(terrain, dice);
            Grade(terrain, road, levels);
            var kinds = new byte[width * height];

            for (int step = 0; step < road.Count; step++)
            {
                kinds[road[step]] = (byte)MapCell.Route;
            }

            kinds[road[0]] = (byte)MapCell.Spawn;
            kinds[road[road.Count - 1]] = (byte)MapCell.Exit;

            HexMap bare = HexMap.FromCells(Source, width, height, (byte[])kinds.Clone(), levels);
            int[] bareScores = PocketScores(terrain, rules, bare);
            var land = new Land(terrain, kinds, levels, around, bareScores, dice);

            if (!land.CoverPockets())
            {
                return null;
            }

            land.Dress();

            if (!land.PlaceBonuses(bare, rules))
            {
                return null;
            }

            return HexMap.FromCells(Source, width, height, kinds, levels);
        }

        private static List<int>? Road(TerrainRules terrain, int[][] around, Pcg32 dice)
        {
            int width = terrain.Width;
            int height = terrain.Height;

            if (width < 2 || height < 3)
            {
                return null;
            }

            int start = dice.NextInRange(1, height - 1) * width;
            var onRoad = new bool[width * height];
            var road = new List<int> { start };
            var options = new List<int[]> { Shuffled(around[start], dice) };
            var tried = new List<int> { 0 };
            onRoad[start] = true;

            for (int budget = SearchBudget; budget > 0 && road.Count > 0; budget--)
            {
                int top = road.Count - 1;

                if (tried[top] == options[top].Length)
                {
                    onRoad[road[top]] = false;
                    road.RemoveAt(top);
                    options.RemoveAt(top);
                    tried.RemoveAt(top);
                    continue;
                }

                int next = options[top][tried[top]];
                tried[top]++;
                int column = next % width;
                int row = next / width;

                if (column == 0 || row == 0 || row == height - 1 || onRoad[next] || Touches(next, road[top], onRoad, around))
                {
                    continue;
                }

                int length = road.Count + 1;

                if (column == width - 1)
                {
                    if (length >= terrain.ShortestRoad && length <= terrain.LongestRoad)
                    {
                        road.Add(next);
                        return road;
                    }

                    continue;
                }

                if (length + (width - 1 - column) > terrain.LongestRoad)
                {
                    continue;
                }

                road.Add(next);
                onRoad[next] = true;
                options.Add(Shuffled(around[next], dice));
                tried.Add(0);
            }

            return null;
        }

        private static bool Touches(int cell, int tail, bool[] onRoad, int[][] around)
        {
            foreach (int neighbour in around[cell])
            {
                if (onRoad[neighbour] && neighbour != tail)
                {
                    return true;
                }
            }

            return false;
        }

        private static int[] Shuffled(int[] cells, Pcg32 dice)
        {
            var shuffled = (int[])cells.Clone();

            for (int index = shuffled.Length - 1; index > 0; index--)
            {
                int swap = (int)dice.NextBelow((uint)(index + 1));
                int held = shuffled[index];
                shuffled[index] = shuffled[swap];
                shuffled[swap] = held;
            }

            return shuffled;
        }

        private static byte[] Levels(TerrainRules terrain, Pcg32 dice)
        {
            int width = terrain.Width;
            int height = terrain.Height;
            int top = HexMap.LevelCount - 1;
            int relief = terrain.LeastRelief < top ? terrain.LeastRelief : top;
            int floor = dice.NextInRange(0, top - relief + 1);
            var levels = new int[width * height];

            for (int index = 0; index < levels.Length; index++)
            {
                levels[index] = floor;
            }

            int hills = dice.NextInRange(terrain.FewestHills, terrain.MostHills + 1);

            for (int hill = 0; hill < hills; hill++)
            {
                int peak = dice.NextInRange(floor + relief, top + 1);
                Hex crest = Hex.FromOddRowOffset(dice.NextInRange(0, width), dice.NextInRange(0, height));
                int direction = dice.NextInRange(0, Hex.DirectionCount);
                int length = dice.NextInRange(1, terrain.LongestHill + 1);

                for (int step = 0; step < length; step++)
                {
                    Raise(levels, width, height, crest, peak);
                    crest = crest.Neighbour(direction);
                }
            }

            var bytes = new byte[levels.Length];

            for (int index = 0; index < levels.Length; index++)
            {
                bytes[index] = (byte)(levels[index] > top ? top : levels[index]);
            }

            return bytes;
        }

        private static void Raise(int[] levels, int width, int height, Hex crest, int peak)
        {
            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    int rise = peak - crest.DistanceTo(Hex.FromOddRowOffset(column, row));
                    int index = (row * width) + column;

                    if (rise > levels[index])
                    {
                        levels[index] = rise;
                    }
                }
            }
        }

        private static void Grade(TerrainRules terrain, List<int> road, byte[] levels)
        {
            var route = new Hex[road.Count];

            for (int step = 0; step < road.Count; step++)
            {
                route[step] = Hex.FromOddRowOffset(road[step] % terrain.Width, road[step] / terrain.Width);
            }

            int[] graded = GradedRoad(route, road, levels);

            for (int index = 0; index < levels.Length; index++)
            {
                Hex at = Hex.FromOddRowOffset(index % terrain.Width, index / terrain.Width);
                int least = 0;
                int most = HexMap.LevelCount - 1;

                for (int step = 0; step < route.Length; step++)
                {
                    int slack = Larger(at.DistanceTo(route[step]) - 1, 0) * terrain.SteepestSlope;
                    least = Larger(least, graded[step] - slack);
                    most = Smaller(most, graded[step] + slack);
                }

                levels[index] = (byte)Larger(least, Smaller(levels[index], most));
            }

            for (int step = 0; step < road.Count; step++)
            {
                levels[road[step]] = (byte)graded[step];
            }
        }

        private static int[] GradedRoad(Hex[] route, List<int> road, byte[] wanted)
        {
            const int Levels = HexMap.LevelCount;
            const int States = Levels * 2;
            const int Never = int.MaxValue / 2;
            var cost = new int[route.Length][];
            var from = new int[route.Length][];

            for (int step = 0; step < route.Length; step++)
            {
                cost[step] = new int[States];
                from[step] = new int[States];
                bool straight = Straight(route, step);
                bool straightBefore = step > 0 && Straight(route, step - 1);

                for (int state = 0; state < States; state++)
                {
                    int level = state / 2;
                    bool climbsBack = state % 2 == 1;
                    int best = step == 0 && !climbsBack ? 0 : Never;

                    if (step > 0 && climbsBack && straight && level + 1 < Levels)
                    {
                        for (int before = (level + 1) * 2; before < (level + 2) * 2; before++)
                        {
                            Cheaper(cost[step - 1], before, ref best, ref from[step][state]);
                        }
                    }

                    if (step > 0 && !climbsBack)
                    {
                        Cheaper(cost[step - 1], level * 2, ref best, ref from[step][state]);
                        Cheaper(cost[step - 1], (level * 2) + 1, ref best, ref from[step][state]);

                        if (level > 0 && straightBefore)
                        {
                            Cheaper(cost[step - 1], (level - 1) * 2, ref best, ref from[step][state]);
                        }
                    }

                    cost[step][state] = best >= Never ? Never : best + Magnitude(level - wanted[road[step]]);
                }
            }

            int last = 0;
            int least = Never;

            for (int state = 0; state < States; state++)
            {
                if (cost[route.Length - 1][state] < least)
                {
                    least = cost[route.Length - 1][state];
                    last = state;
                }
            }

            var graded = new int[route.Length];

            for (int step = route.Length - 1; step >= 0; step--)
            {
                graded[step] = last / 2;
                last = from[step][last];
            }

            return graded;
        }

        private static void Cheaper(int[] cost, int state, ref int best, ref int from)
        {
            if (cost[state] < best)
            {
                best = cost[state];
                from = state;
            }
        }

        private static int Lowest(byte[] levels)
        {
            int lowest = int.MaxValue;

            for (int index = 0; index < levels.Length; index++)
            {
                lowest = levels[index] < lowest ? levels[index] : lowest;
            }

            return lowest;
        }

        private static int Highest(byte[] levels)
        {
            int highest = int.MinValue;

            for (int index = 0; index < levels.Length; index++)
            {
                highest = levels[index] > highest ? levels[index] : highest;
            }

            return highest;
        }

        private static int[][] Around(int width, int height)
        {
            var around = new int[width * height][];
            var found = new List<int>(Hex.DirectionCount);

            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    found.Clear();
                    Hex hex = Hex.FromOddRowOffset(column, row);

                    for (int direction = 0; direction < Hex.DirectionCount; direction++)
                    {
                        Hex.ToOddRowOffset(hex.Neighbour(direction), out int neighbourColumn, out int neighbourRow);

                        if (neighbourColumn >= 0 && neighbourRow >= 0 && neighbourColumn < width && neighbourRow < height)
                        {
                            found.Add((neighbourRow * width) + neighbourColumn);
                        }
                    }

                    around[(row * width) + column] = found.ToArray();
                }
            }

            return around;
        }

        private sealed class Land
        {
            private readonly TerrainRules _terrain;

            private readonly byte[] _kinds;

            private readonly byte[] _levels;

            private readonly int[][] _around;

            private readonly int[] _bareScores;

            private readonly Pcg32 _dice;

            private readonly int _lowest;

            private readonly int _highest;

            internal Land(TerrainRules terrain, byte[] kinds, byte[] levels, int[][] around, int[] bareScores, Pcg32 dice)
            {
                _terrain = terrain;
                _kinds = kinds;
                _levels = levels;
                _around = around;
                _bareScores = bareScores;
                _dice = dice;
                _lowest = Lowest(levels);
                _highest = Highest(levels);
            }

            internal bool CoverPockets()
            {
                var over = new List<int>();

                for (int index = 0; index < _kinds.Length; index++)
                {
                    if (_kinds[index] == (byte)MapCell.Ground && _bareScores[index] > _terrain.PocketCap)
                    {
                        over.Add(index);
                    }
                }

                Sort(over, (a, b) => _bareScores[a] > _bareScores[b] || (_bareScores[a] == _bareScores[b] && a < b));

                foreach (int index in over)
                {
                    if (_kinds[index] != (byte)MapCell.Ground)
                    {
                        continue;
                    }

                    if (IsHigh(index))
                    {
                        _kinds[index] = (byte)MapCell.Rock;
                    }
                    else if (!(HoldsWater(index) && Grow(index, MapCell.Water, _terrain.SmallestWaterBody, HoldsWater))
                        && !Grow(index, MapCell.Forest, _terrain.SmallestForestClump, Anywhere))
                    {
                        return false;
                    }
                }

                return true;
            }

            internal void Dress()
            {
                int clump = Larger(_terrain.ClumpSize, _terrain.SmallestForestClump);

                for (int count = 0; count < _terrain.ForestClumps; count++)
                {
                    int seed = Pick(index => _bareScores[index] >= 1);

                    if (seed >= 0)
                    {
                        Grow(seed, MapCell.Forest, clump, Anywhere);
                    }
                }

                if (_terrain.LakeSize > 0)
                {
                    int seed = Pick(HoldsWater);

                    if (seed >= 0)
                    {
                        Grow(seed, MapCell.Water, Larger(_terrain.LakeSize, _terrain.SmallestWaterBody), HoldsWater);
                    }
                }

                for (int count = 0; count < _terrain.Rocks; count++)
                {
                    int seed = Pick(IsHigh);

                    if (seed >= 0)
                    {
                        _kinds[seed] = (byte)MapCell.Rock;
                    }
                }
            }

            internal bool PlaceBonuses(HexMap bare, Ruleset rules)
            {
                int count = _dice.NextInRange(_terrain.FewestBonusHexes, _terrain.MostBonusHexes + 1);
                int threshold = TopThreshold(_kinds, _bareScores, _terrain.TopPockets);
                int boosted = _terrain.PocketRangeMilliHex + rules.RangeBonusMilliHex;

                for (int placed = 0; placed < count; placed++)
                {
                    MapCell kind = placed == 0
                        ? MapCell.RangeBonus
                        : placed == 1 || _dice.NextBelow(2) == 0 ? MapCell.DamageBonus : MapCell.RangeBonus;

                    int seed = Pick(index =>
                    {
                        if (_bareScores[index] >= threshold || TouchesBonus(index))
                        {
                            return false;
                        }

                        if (kind == MapCell.DamageBonus)
                        {
                            return _bareScores[index] >= 1;
                        }

                        int reached = Reached(bare, index % bare.Width, index / bare.Width, boosted);

                        return reached >= 1 && reached <= _terrain.PocketCap;
                    });

                    if (seed < 0)
                    {
                        return false;
                    }

                    _kinds[seed] = (byte)kind;
                }

                return true;
            }

            private bool TouchesBonus(int index)
            {
                foreach (int neighbour in _around[index])
                {
                    if (IsBonus(_kinds[neighbour]))
                    {
                        return true;
                    }
                }

                return false;
            }

            private static bool Anywhere(int index) => true;

            private bool IsLow(int index) => _levels[index] <= _lowest + _terrain.WaterMargin;

            private bool HoldsWater(int index) => IsLow(index) && LiesLevel(index, _kinds, _levels, _around);

            private bool IsHigh(int index) => _levels[index] >= _highest - _terrain.RockMargin;

            private int Pick(Func<int, bool> wanted)
            {
                var choices = new List<int>();

                for (int index = 0; index < _kinds.Length; index++)
                {
                    if (_kinds[index] == (byte)MapCell.Ground && wanted(index))
                    {
                        choices.Add(index);
                    }
                }

                return choices.Count == 0 ? -1 : choices[(int)_dice.NextBelow((uint)choices.Count)];
            }

            private bool Grow(int start, MapCell kind, int size, Func<int, bool> allowed)
            {
                var added = new List<int> { start };
                _kinds[start] = (byte)kind;

                while (true)
                {
                    List<int> body = Body(start, _around, new bool[_kinds.Length], cell => _kinds[cell] == (byte)kind);

                    if (body.Count >= size)
                    {
                        return true;
                    }

                    int best = -1;

                    foreach (int cell in body)
                    {
                        foreach (int neighbour in _around[cell])
                        {
                            if (_kinds[neighbour] == (byte)MapCell.Ground
                                && allowed(neighbour)
                                && (best < 0
                                    || _bareScores[neighbour] > _bareScores[best]
                                    || (_bareScores[neighbour] == _bareScores[best] && neighbour < best)))
                            {
                                best = neighbour;
                            }
                        }
                    }

                    if (best < 0)
                    {
                        foreach (int cell in added)
                        {
                            _kinds[cell] = (byte)MapCell.Ground;
                        }

                        return false;
                    }

                    _kinds[best] = (byte)kind;
                    added.Add(best);
                }
            }
        }
    }
}
