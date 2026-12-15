using System.Globalization;
using Sim;

namespace View
{
    public static class SellWords
    {
        public const string Sell = "Sell";

        public static string Refund(int gold) => "+" + RosterNames.Gold(gold);

        public static string Line(int gold) =>
            "Selling gives back everything this tower cost: " + RosterNames.Gold(gold) + ".";
    }

    public static class GroundWords
    {
        public const string RangeHex = "Range hex";

        public const string DamageHex = "Damage hex";

        public static string Of(MapCell cell, Ruleset rules)
        {
            if (rules is null)
            {
                return string.Empty;
            }

            switch (cell)
            {
                case MapCell.RangeBonus:
                    return RangeHex + ": a tower here shoots "
                        + Hexes(rules.RangeBonusMilliHex) + " further.";
                case MapCell.DamageBonus:
                    return DamageHex + ": a tower here deals "
                        + rules.DamageBonusPercent.ToString(CultureInfo.InvariantCulture) + "% more damage.";
                default:
                    return string.Empty;
            }
        }

        private static string Hexes(int milliHex)
        {
            string count = (milliHex / 1000f).ToString("0.#", CultureInfo.InvariantCulture);

            return count + (milliHex == 1000 ? " hex" : " hexes");
        }
    }
}
