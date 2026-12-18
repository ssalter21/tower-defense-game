using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sim
{
    public sealed class TerrainRules
    {
        private const int MostHexes = 64;

        private const int MostRange = 100000;

        private const int MostCount = 10000;

        private static readonly Row[] Rows =
        {
            new Row(
                "size",
                new Column("the width", 1, MostHexes),
                new Column("the height", 1, MostHexes)),
            new Row(
                "road",
                new Column("the shortest road", 2, MostHexes * MostHexes),
                new Column("the longest road", 2, MostHexes * MostHexes)),
            new Row("road-step", new Column("the steepest road step", 0, HexMap.LevelCount - 1)),
            new Row("slope", new Column("the steepest slope", 0, HexMap.LevelCount - 1)),
            new Row(
                "pocket",
                new Column("the pocket range", 1, MostRange),
                new Column("the pocket cap", 0, MostCount)),
            new Row("relief", new Column("the least relief", 0, HexMap.LevelCount - 1)),
            new Row(
                "ridge",
                new Column("the ridge range", 1, MostRange),
                new Column("the fewest hidden road hexes", 0, MostCount)),
            new Row(
                "hills",
                new Column("the fewest hills", 1, MostCount),
                new Column("the most hills", 1, MostCount),
                new Column("the longest hill", 1, MostHexes)),
            new Row(
                "bonus",
                new Column("the fewest bonus hexes", 0, MostCount),
                new Column("the most bonus hexes", 0, MostCount),
                new Column("the top pockets", 0, MostCount)),
            new Row(
                "water",
                new Column("the water margin", 0, HexMap.LevelCount - 1),
                new Column("the smallest body of water", 1, MostCount)),
            new Row("forest", new Column("the smallest clump of forest", 1, MostCount)),
            new Row("rock", new Column("the rock margin", 0, HexMap.LevelCount - 1)),
            new Row(
                "scenery",
                new Column("the forest clumps", 0, MostCount),
                new Column("the clump size", 1, MostCount),
                new Column("the lake size", 0, MostCount),
                new Column("the rocks", 0, MostCount)),
            new Row("attempts", new Column("the most attempts", 1, MostCount)),
        };

        private readonly int[] _values;

        private TerrainRules(int[] values)
        {
            _values = values;
        }

        public int Width => _values[0];

        public int Height => _values[1];

        public int ShortestRoad => _values[2];

        public int LongestRoad => _values[3];

        public int SteepestRoadStep => _values[4];

        public int SteepestSlope => _values[5];

        public int PocketRangeMilliHex => _values[6];

        public int PocketCap => _values[7];

        public int LeastRelief => _values[8];

        public int RidgeRangeMilliHex => _values[9];

        public int FewestHiddenRoadHexes => _values[10];

        public int FewestHills => _values[11];

        public int MostHills => _values[12];

        public int LongestHill => _values[13];

        public int FewestBonusHexes => _values[14];

        public int MostBonusHexes => _values[15];

        public int TopPockets => _values[16];

        public int WaterMargin => _values[17];

        public int SmallestWaterBody => _values[18];

        public int SmallestForestClump => _values[19];

        public int RockMargin => _values[20];

        public int ForestClumps => _values[21];

        public int ClumpSize => _values[22];

        public int LakeSize => _values[23];

        public int Rocks => _values[24];

        public int MostAttempts => _values[25];

        public static TerrainRules Parse(string text) => Parse("terrain", text);

        public static TerrainRules ParseUtf8(byte[] utf8) => ParseUtf8("terrain", utf8);

        public static TerrainRules ParseUtf8(string source, byte[] utf8) =>
            Parse(source, DataText.FromUtf8(source, utf8));

        public static TerrainRules Parse(string source, string text)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            var values = new int[ColumnCount()];
            var seen = new bool[Rows.Length];

            foreach (DataText.Row row in DataText.Rows(source, text))
            {
                int which = RowIndex(source, row);

                if (seen[which])
                {
                    throw new ContentException(
                        source,
                        row.Line,
                        "is a second '"
                        + row.Keyword
                        + "' row. Each rule of the terrain is stated once, or the one in force is whichever "
                        + "was read last.");
                }

                seen[which] = true;
                Column[] columns = Rows[which].Columns;
                DataText.RequireFieldCount(source, row.Line, row.Keyword, columns.Length + 1, row.Fields);
                int first = FirstColumn(which);

                for (int column = 0; column < columns.Length; column++)
                {
                    values[first + column] = DataText.IntegerInRange(
                        source,
                        row.Line,
                        columns[column].Name,
                        row.Fields[column + 1],
                        columns[column].Minimum,
                        columns[column].Maximum);
                }

                RequireOrdered(source, row, values, first);
            }

            for (int which = 0; which < Rows.Length; which++)
            {
                if (!seen[which])
                {
                    throw new ContentException(
                        source,
                        0,
                        "has no '"
                        + Rows[which].Keyword
                        + "' row. Every rule a generated map is held to is stated in this file, so a missing "
                        + "one is a number nobody authored rather than a default.");
                }
            }

            return new TerrainRules(values);
        }

        private static void RequireOrdered(string source, DataText.Row row, int[] values, int first)
        {
            bool ranged = row.Keyword == "road" || row.Keyword == "hills" || row.Keyword == "bonus";

            if (ranged && values[first] > values[first + 1])
            {
                throw new ContentException(
                    source,
                    row.Line,
                    "a '"
                    + row.Keyword
                    + "' row states a least of "
                    + values[first].ToString(CultureInfo.InvariantCulture)
                    + " above a most of "
                    + values[first + 1].ToString(CultureInfo.InvariantCulture)
                    + ", which no map can meet.");
            }
        }

        private static int RowIndex(string source, DataText.Row row)
        {
            for (int index = 0; index < Rows.Length; index++)
            {
                if (string.Equals(row.Keyword, Rows[index].Keyword, StringComparison.Ordinal))
                {
                    return index;
                }
            }

            var words = new List<string>();

            for (int index = 0; index < Rows.Length; index++)
            {
                words.Add(Rows[index].Keyword);
            }

            throw DataText.NoSuchRow(source, row.Line, row.Keyword, words.ToArray());
        }

        private static int FirstColumn(int which)
        {
            int first = 0;

            for (int index = 0; index < which; index++)
            {
                first += Rows[index].Columns.Length;
            }

            return first;
        }

        private static int ColumnCount() => FirstColumn(Rows.Length);

        private sealed class Row
        {
            internal Row(string keyword, params Column[] columns)
            {
                Keyword = keyword;
                Columns = columns;
            }

            internal string Keyword { get; }

            internal Column[] Columns { get; }
        }

        private readonly struct Column
        {
            internal Column(string name, int minimum, int maximum)
            {
                Name = name;
                Minimum = minimum;
                Maximum = maximum;
            }

            internal string Name { get; }

            internal int Minimum { get; }

            internal int Maximum { get; }
        }
    }
}
