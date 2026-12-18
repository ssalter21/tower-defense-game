using Sim;

namespace View
{
    public static class SightedReach
    {
        public static int RangeOf(HexMap map, Ruleset rules, UnitType type, int column, int row) =>
            rules is null ? type.RangeMilliHex : Footing.RangeOf(map, rules, type, column, row);

        public static bool Covers(HexMap map, Ruleset rules, UnitType type, int column, int row, Hex cell) =>
            Covers(map, Hex.FromOddRowOffset(column, row), RangeOf(map, rules, type, column, row), cell);

        public static bool Covers(HexMap map, Hex from, int rangeMilliHex, Hex cell) =>
            InRange(map, from, rangeMilliHex, cell) && Sight.Clear(map, from, cell);

        public static bool InRange(HexMap map, Hex from, int rangeMilliHex, Hex cell) =>
            Reach.Shoots(from, map.LevelAt(from), rangeMilliHex, cell, map.LevelAt(cell));
    }
}
