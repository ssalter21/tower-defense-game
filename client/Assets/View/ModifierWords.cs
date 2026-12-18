using System;
using System.Collections.Generic;
using System.Globalization;
using Sim;

namespace View
{
    public static class ModifierWords
    {
        public const string HelpsTowers = "Your towers";

        public const string HelpsWave = "Your wave";

        public const string HelpsGold = "Your gold";

        public const string HelpsChoices = "Your choices";

        public const string OfferTitle = "Choose one for the rest of the run";

        public const string OfferLine = "Look at your board first if you like. You can change your choice until you press Done.";

        public const string TakeNone = "Take none";

        public const string TookNone = "Taking none this round";

        public const string Chosen = "Chosen";

        public const string HeldTitle = "Your picks";

        public static string Name(Modifier modifier) =>
            modifier is null ? string.Empty : RosterNames.Of(modifier.Label);

        public static string Helps(Modifier modifier)
        {
            if (modifier is null)
            {
                return string.Empty;
            }

            switch (modifier.Kind)
            {
                case ModifierKind.Towers: return HelpsTowers;
                case ModifierKind.Creeps: return HelpsWave;
                case ModifierKind.Purse: return HelpsGold;
                default: return HelpsChoices;
            }
        }

        public static string Line(Modifier modifier, ModifierTable table, Ruleset rules)
        {
            if (modifier is null)
            {
                return string.Empty;
            }

            switch (modifier.Kind)
            {
                case ModifierKind.Towers:
                    return "Your " + SetOf(modifier, DamageMatrix.AttackWordList, "towers") + " " + TowerStat(modifier);
                case ModifierKind.Creeps:
                    return "Your " + SetOf(modifier, ArmourWords, "creeps") + " " + CreepStat(modifier);
                case ModifierKind.Purse:
                    return PurseLine(modifier, table, rules);
                default:
                    return "Once in the run, see how this round would go before you press Done";
            }
        }

        public static string Held(IReadOnlyList<int> picks, ModifierTable table)
        {
            if (picks is null || table is null || picks.Count == 0)
            {
                return string.Empty;
            }

            var names = new List<string>();

            foreach (int id in picks)
            {
                names.Add(Name(table.ById(id)));
            }

            return HeldTitle + ": " + string.Join(", ", names);
        }

        public static string NextOffer(int wave)
        {
            foreach (int round in ModifierTable.OfferRounds)
            {
                if (round > wave)
                {
                    return "Next choice: wave " + Number(round);
                }
            }

            return string.Empty;
        }

        private static readonly string[] ArmourWords = { "swift", "armoured", "arcane" };

        private static string SetOf(Modifier modifier, IReadOnlyList<string> words, string noun) =>
            modifier.Set == Modifier.Every || modifier.Set < 0 || modifier.Set >= words.Count
                ? noun
                : words[modifier.Set] + " " + noun;

        private static string TowerStat(Modifier modifier)
        {
            int size = Math.Abs(modifier.Percent);

            switch (modifier.Stat)
            {
                case ModifiedStat.Damage:
                    return (modifier.Percent > 0 ? "hit " + Percent(size) + " harder" : "hit " + Percent(size) + " softer");
                case ModifiedStat.Range:
                    return (modifier.Percent > 0 ? "reach " + Percent(size) + " further" : "reach " + Percent(size) + " less far");
                case ModifiedStat.Cooldown:
                    return modifier.Percent < 0
                        ? "wait " + Percent(size) + " less between shots"
                        : "wait " + Percent(size) + " longer between shots";
                default:
                    return Signed(modifier.Percent) + " " + modifier.Stat.ToString().ToLowerInvariant();
            }
        }

        private static string CreepStat(Modifier modifier)
        {
            int size = Math.Abs(modifier.Percent);

            switch (modifier.Stat)
            {
                case ModifiedStat.Health:
                    return "have " + Percent(size) + (modifier.Percent > 0 ? " more health" : " less health");
                case ModifiedStat.Speed:
                    return "move " + Percent(size) + (modifier.Percent > 0 ? " faster" : " slower");
                case ModifiedStat.Armour:
                    return "have " + Percent(size) + (modifier.Percent > 0 ? " more armour" : " less armour");
                default:
                    return Signed(modifier.Percent) + " " + modifier.Stat.ToString().ToLowerInvariant();
            }
        }

        private static string PurseLine(Modifier modifier, ModifierTable table, Ruleset rules)
        {
            if (rules is null || table is null)
            {
                return Signed(modifier.Percent) + " " + modifier.Rule.ToString().ToLowerInvariant();
            }

            Ruleset after = table.Under(rules, new[] { modifier.Id });

            switch (modifier.Rule)
            {
                case ModifiedRule.Bonus:
                    return "Creeps of yours that get through pay you "
                        + Percent(after.BonusPercentOfLeakCost) + " of their cost, not "
                        + Percent(rules.BonusPercentOfLeakCost);
                case ModifiedRule.Income:
                    return "Your gold each wave is " + Number(after.IncomeBasePerWave)
                        + ", not " + Number(rules.IncomeBasePerWave);
                case ModifiedRule.Interest:
                    return "Your interest each wave is " + Percent(after.InterestPercentPerWave)
                        + ", not " + Percent(rules.InterestPercentPerWave);
                default:
                    return Signed(modifier.Percent) + " " + modifier.Rule.ToString().ToLowerInvariant();
            }
        }

        private static string Percent(int value) => Number(value) + "%";

        private static string Signed(int value) => (value > 0 ? "+" : string.Empty) + Percent(value);

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
