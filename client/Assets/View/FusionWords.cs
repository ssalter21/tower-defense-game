using System;
using System.Collections.Generic;
using Sim;

namespace View
{
    public static class FusionWords
    {
        public static string Of(UpgradeLadder ladder, Func<int, UnitType> typeOf, UnitType type)
        {
            if (ladder is null || typeOf is null || type is null)
            {
                return string.Empty;
            }

            var lines = new List<string>();

            foreach (MergeEdge merge in ladder.Merges)
            {
                int other = merge.First == type.Id ? merge.Second : merge.Second == type.Id ? merge.First : -1;

                if (other < 0)
                {
                    continue;
                }

                lines.Add(Line(typeOf(other), typeOf(merge.Result)));
            }

            return string.Join(" ", lines);
        }

        public static string Line(UnitType partner, UnitType result) =>
            "Beside " + WithArticle(partner) + ", fuses into " + WithArticle(result) + " for a capstone.";

        private static string WithArticle(UnitType type)
        {
            string name = RosterNames.Of(type);

            return ("AEIOU".IndexOf(name.Length > 0 ? name[0] : 'x') >= 0 ? "an " : "a ") + name;
        }

        public static string Joining(UnitType partner) =>
            "Joins the " + RosterNames.Of(partner) + " on the marked hex, which is freed. Both towers' gold stays in it.";

        public static string NoCapstone => "Needs a capstone, and none is held.";
    }
}
