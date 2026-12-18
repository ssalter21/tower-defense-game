using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Sim
{
    public enum ModifierKind
    {
        Towers = 0,
        Creeps = 1,
        Purse = 2,
        Forecast = 3,
    }

    public enum ModifiedStat
    {
        None = 0,
        Damage = 1,
        Cooldown = 2,
        Range = 3,
        Health = 4,
        Speed = 5,
        Armour = 6,
    }

    public enum ModifiedRule
    {
        None = 0,
        Interest = 1,
        Income = 2,
        Bonus = 3,
    }

    public sealed class Modifier
    {
        public const int Every = -1;

        internal Modifier(int id, string label, ModifierKind kind, int set, ModifiedStat stat, ModifiedRule rule, int percent)
        {
            Id = id;
            Label = label;
            Kind = kind;
            Set = set;
            Stat = stat;
            Rule = rule;
            Percent = percent;
        }

        public int Id { get; }

        public string Label { get; }

        public ModifierKind Kind { get; }

        public int Set { get; }

        public ModifiedStat Stat { get; }

        public ModifiedRule Rule { get; }

        public int Percent { get; }

        public bool IsForecast => Kind == ModifierKind.Forecast;

        public bool Touches(UnitType type)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            switch (Kind)
            {
                case ModifierKind.Towers:
                    return type.Role == UnitRole.Placed
                        && type.AttackType != AttackType.None
                        && (Set == Every || (int)type.AttackType == Set);
                case ModifierKind.Creeps:
                    return type.Role == UnitRole.Moving
                        && type.ArmourType != ArmourType.None
                        && (Set == Every || (int)type.ArmourType == Set);
                default:
                    return false;
            }
        }

        public string Describe()
        {
            switch (Kind)
            {
                case ModifierKind.Towers:
                    return Signed() + " " + ModifierTable.StatWords[(int)Stat] + " on "
                        + (Set == Every ? "every tower" : DamageMatrix.AttackWords[Set] + " towers");
                case ModifierKind.Creeps:
                    return Signed() + " " + ModifierTable.StatWords[(int)Stat] + " on "
                        + (Set == Every ? "every creep" : DamageMatrix.ArmourWords[Set] + " creeps");
                case ModifierKind.Purse:
                    return Signed() + " " + ModifierTable.RuleWords[(int)Rule] + " in the holder's purse";
                default:
                    return "one forecast for the rest of the run";
            }
        }

        public override string ToString() =>
            Id.ToString(CultureInfo.InvariantCulture) + " " + Label + ": " + Describe();

        internal int Scaled(int value)
        {
            if (value <= 0)
            {
                return value;
            }

            long scaled = (long)value * (ModifierTable.Whole + Percent) / ModifierTable.Whole;

            return scaled < 1 ? 1 : scaled > int.MaxValue ? int.MaxValue : (int)scaled;
        }

        private string Signed() =>
            (Percent > 0 ? "+" : string.Empty) + Percent.ToString(CultureInfo.InvariantCulture) + "%";
    }

    public sealed class ModifierTable
    {
        public const int OfferSize = 3;

        public const int LeastPercent = -50;

        public const int GreatestPercent = 100;

        internal const int Whole = 100;

        public static readonly IReadOnlyList<int> OfferRounds = new[] { 2, 5, 8 };

        internal static readonly string[] StatWords =
            { "none", "damage", "cooldown", "range", "health", "speed", "armour" };

        internal static readonly string[] RuleWords = { "none", "interest", "income", "bonus" };

        private const string LayoutKeyword = "layout";

        private const int CurrentLayout = 1;

        private const string OfferLabel = "run-offer/1";

        private const int MinimumId = 1;

        private const int MaximumId = 65535;

        private static readonly string[] KindWords = { "towers", "creeps", "purse", "forecast" };

        private static readonly int[] FieldCounts = { 6, 6, 5, 3 };

        private static readonly ModifiedStat[] TowerStats =
            { ModifiedStat.Damage, ModifiedStat.Cooldown, ModifiedStat.Range };

        private static readonly ModifiedStat[] CreepStats =
            { ModifiedStat.Health, ModifiedStat.Speed, ModifiedStat.Armour };

        private static readonly int[] NoIds = new int[0];

        private readonly Modifier[] _rows;

        private ModifierTable(Modifier[] rows, Hash64 contentHash)
        {
            _rows = rows;
            ContentHash = contentHash;
        }

        public static ModifierTable Empty { get; } = new ModifierTable(new Modifier[0], Hash64.Start("modifiers/none"));

        public IReadOnlyList<Modifier> Rows => _rows;

        public int Count => _rows.Length;

        public Hash64 ContentHash { get; }

        public static ModifierTable Parse(string text) => Parse("modifiers", text);

        public static ModifierTable ParseUtf8(string source, byte[] utf8) =>
            Parse(source, DataText.FromUtf8(source, utf8));

        public static ModifierTable Parse(string source, string text)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            var rows = new List<Modifier>();
            bool declared = false;
            int previous = 0;

            foreach (DataText.Row row in DataText.Rows(source, text))
            {
                string[] fields = row.Fields;

                if (string.Equals(row.Keyword, LayoutKeyword, StringComparison.Ordinal))
                {
                    if (declared)
                    {
                        throw new ContentException(source, row.Line, "is a second '" + LayoutKeyword + "' row.");
                    }

                    DataText.RequireFieldCount(source, row.Line, LayoutKeyword, 2, fields);
                    DataText.IntegerInRange(source, row.Line, "the row layout", fields[1], CurrentLayout, CurrentLayout);
                    declared = true;
                    continue;
                }

                DataText.RequireRow(source, row, KindWords);

                if (!declared)
                {
                    throw new ContentException(
                        source,
                        row.Line,
                        "is a modifier above any '"
                        + LayoutKeyword
                        + "' row. The layout says how to read a row, so it is stated before the first of them.");
                }

                var kind = (ModifierKind)DataText.Keyword(source, row.Line, "the kind", row.Keyword, KindWords);

                DataText.RequireFieldCount(source, row.Line, row.Keyword, FieldCounts[(int)kind], fields);

                int id = DataText.IntegerInRange(source, row.Line, "the modifier id", fields[1], MinimumId, MaximumId);

                if (id <= previous)
                {
                    throw new ContentException(
                        source,
                        row.Line,
                        "names modifier id "
                        + id.ToString(CultureInfo.InvariantCulture)
                        + " after id "
                        + previous.ToString(CultureInfo.InvariantCulture)
                        + ". Ids ascend strictly down the file, so a repeat is a comparison against the row above "
                        + "and a pick stored in a record names one row and only ever that one.");
                }

                previous = id;

                rows.Add(ReadRow(source, row.Line, fields, kind, id, Lowercase(source, row.Line, fields[2])));
            }

            if (!declared)
            {
                throw new ContentException(
                    source,
                    0,
                    "has no '" + LayoutKeyword + "' row. A table with no modifiers in it is legal; one that does "
                    + "not say how its rows are written is not.");
            }

            Modifier[] read = rows.ToArray();

            return new ModifierTable(read, Fold(read));
        }

        public bool TryById(int id, out Modifier? modifier)
        {
            for (int index = 0; index < _rows.Length; index++)
            {
                if (_rows[index].Id == id)
                {
                    modifier = _rows[index];

                    return true;
                }
            }

            modifier = null;

            return false;
        }

        public Modifier ById(int id)
        {
            if (TryById(id, out Modifier? modifier))
            {
                return modifier!;
            }

            throw new SimulationException(
                "No modifier has id "
                + id.ToString(CultureInfo.InvariantCulture)
                + ". The modifiers are "
                + Listed()
                + ", and a pick of one nobody authored would be a rule change nobody could read.");
        }

        public static bool IsOfferRound(int round)
        {
            for (int index = 0; index < OfferRounds.Count; index++)
            {
                if (OfferRounds[index] == round)
                {
                    return true;
                }
            }

            return false;
        }

        public static string OfferRoundsInWords()
        {
            var words = new StringBuilder();

            for (int index = 0; index < OfferRounds.Count; index++)
            {
                words.Append(index == 0 ? string.Empty : index == OfferRounds.Count - 1 ? " and " : ", ")
                    .Append(OfferRounds[index].ToString(CultureInfo.InvariantCulture));
            }

            return words.ToString();
        }

        public IReadOnlyList<int> OfferAt(ulong seed, int round)
        {
            if (!IsOfferRound(round) || _rows.Length == 0)
            {
                return NoIds;
            }

            var shown = new List<int>();
            int[] offer = NoIds;

            for (int index = 0; index < OfferRounds.Count && OfferRounds[index] <= round; index++)
            {
                offer = Drawn(seed, OfferRounds[index], shown);
                shown.AddRange(offer);
            }

            return offer;
        }

        public int ForecastsIn(IReadOnlyList<int> picks)
        {
            if (picks is null)
            {
                throw new ArgumentNullException(nameof(picks));
            }

            int held = 0;

            for (int index = 0; index < picks.Count; index++)
            {
                if (ById(picks[index]).IsForecast)
                {
                    held++;
                }
            }

            return held;
        }

        public Ruleset Under(Ruleset rules, IReadOnlyList<int> picks)
        {
            if (rules is null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            if (picks is null)
            {
                throw new ArgumentNullException(nameof(picks));
            }

            Ruleset modified = rules;

            for (int index = 0; index < picks.Count; index++)
            {
                Modifier modifier = ById(picks[index]);

                if (modifier.Kind == ModifierKind.Purse)
                {
                    modified = modified.Scaled(modifier);
                }
            }

            return modified;
        }

        internal UnitType Applied(UnitType type, IReadOnlyList<int> picks)
        {
            int maxHp = type.MaxHp;
            int speed = type.SpeedMilliHexPerTick;
            int range = type.RangeMilliHex;
            int cooldown = type.CooldownTicks;
            int damageMin = type.DamageMin;
            int damageMax = type.DamageMax;
            int armour = type.Armour;

            for (int index = 0; index < picks.Count; index++)
            {
                Modifier modifier = ById(picks[index]);

                if (!modifier.Touches(type))
                {
                    continue;
                }

                switch (modifier.Stat)
                {
                    case ModifiedStat.Damage:
                        damageMin = modifier.Scaled(damageMin);
                        damageMax = modifier.Scaled(damageMax);
                        break;
                    case ModifiedStat.Cooldown:
                        cooldown = modifier.Scaled(cooldown);
                        break;
                    case ModifiedStat.Range:
                        range = modifier.Scaled(range);
                        break;
                    case ModifiedStat.Health:
                        maxHp = modifier.Scaled(maxHp);
                        break;
                    case ModifiedStat.Speed:
                        speed = modifier.Scaled(speed);
                        break;
                    case ModifiedStat.Armour:
                        armour = modifier.Scaled(armour);
                        break;
                }
            }

            return type.With(maxHp, speed, range, cooldown, damageMin, damageMax, armour);
        }

        internal bool TouchesAny(IReadOnlyList<UnitType> types, IReadOnlyList<int> picks)
        {
            for (int index = 0; index < picks.Count; index++)
            {
                Modifier modifier = ById(picks[index]);

                for (int row = 0; row < types.Count; row++)
                {
                    if (modifier.Touches(types[row]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public string ToText()
        {
            var text = new StringBuilder();

            for (int index = 0; index < _rows.Length; index++)
            {
                text.Append(_rows[index].ToString()).Append('\n');
            }

            return text.ToString();
        }

        private string Listed()
        {
            if (_rows.Length == 0)
            {
                return "none at all";
            }

            var ids = new string[_rows.Length];

            for (int index = 0; index < ids.Length; index++)
            {
                ids[index] = _rows[index].Id.ToString(CultureInfo.InvariantCulture);
            }

            return string.Join(", ", ids);
        }

        private int[] Drawn(ulong seed, int round, List<int> shown)
        {
            var fresh = new List<int>();
            var stale = new List<int>();

            for (int index = 0; index < _rows.Length; index++)
            {
                (shown.Contains(_rows[index].Id) ? stale : fresh).Add(_rows[index].Id);
            }

            var rng = new Pcg32(Hash64.Start(OfferLabel).Add(unchecked((long)seed)).Add(round).Value);
            int size = _rows.Length < OfferSize ? _rows.Length : OfferSize;
            var offer = new List<int>();

            while (offer.Count < size)
            {
                List<int> from = fresh.Count > 0 ? fresh : stale;
                int at = (int)rng.NextBelow((uint)from.Count);

                offer.Add(from[at]);
                from.RemoveAt(at);
            }

            return Ascending(offer);
        }

        internal static int[] Ascending(IReadOnlyList<int> values)
        {
            var sorted = new int[values.Count];

            for (int index = 0; index < sorted.Length; index++)
            {
                int value = values[index];
                int at = index;

                while (at > 0 && sorted[at - 1] > value)
                {
                    sorted[at] = sorted[at - 1];
                    at--;
                }

                sorted[at] = value;
            }

            return sorted;
        }

        private static Modifier ReadRow(string source, int line, string[] fields, ModifierKind kind, int id, string label)
        {
            switch (kind)
            {
                case ModifierKind.Towers:
                case ModifierKind.Creeps:
                {
                    string[] sets = kind == ModifierKind.Towers ? DamageMatrix.AttackWords : DamageMatrix.ArmourWords;
                    var setWords = new string[sets.Length + 1];

                    Array.Copy(sets, setWords, sets.Length);
                    setWords[sets.Length] = "all";

                    int set = DataText.Keyword(source, line, "the set", fields[3], setWords);
                    var stat = (ModifiedStat)DataText.Keyword(source, line, "the stat", fields[4], StatWords);
                    ModifiedStat[] allowed = kind == ModifierKind.Towers ? TowerStats : CreepStats;

                    if (Array.IndexOf(allowed, stat) < 0)
                    {
                        throw new ContentException(
                            source,
                            line,
                            "changes "
                            + fields[4]
                            + " on "
                            + fields[0]
                            + ", which is a stat "
                            + fields[0]
                            + " do not use. A '"
                            + fields[0]
                            + "' row changes one of: "
                            + string.Join(", ", Array.ConvertAll(allowed, word => StatWords[(int)word]))
                            + ".");
                    }

                    return new Modifier(
                        id,
                        label,
                        kind,
                        set == sets.Length ? Modifier.Every : set,
                        stat,
                        ModifiedRule.None,
                        Percent(source, line, fields[5]));
                }

                case ModifierKind.Purse:
                {
                    var rule = (ModifiedRule)DataText.Keyword(source, line, "the purse number", fields[3], RuleWords);

                    if (rule == ModifiedRule.None)
                    {
                        throw new ContentException(source, line, "changes no purse number.");
                    }

                    return new Modifier(id, label, kind, 0, ModifiedStat.None, rule, Percent(source, line, fields[4]));
                }

                default:
                    return new Modifier(id, label, kind, 0, ModifiedStat.None, ModifiedRule.None, 0);
            }
        }

        private static int Percent(string source, int line, string field)
        {
            int percent = DataText.IntegerInRange(source, line, "the percentage", field, LeastPercent, GreatestPercent);

            if (percent == 0)
            {
                throw new ContentException(
                    source,
                    line,
                    "changes its number by 0%, which is a modifier that changes nothing and would still be offered "
                    + "in place of one that does.");
            }

            return percent;
        }

        private static string Lowercase(string source, int line, string field)
        {
            string label = DataText.Label(source, line, "the label", field);

            for (int index = 0; index < label.Length; index++)
            {
                if (label[index] >= 'A' && label[index] <= 'Z')
                {
                    throw new ContentException(
                        source,
                        line,
                        "the label is '" + label + "', and a modifier's label is lowercase.");
                }
            }

            return label;
        }

        private static Hash64 Fold(Modifier[] rows)
        {
            Hash64 hash = Hash64.Start("modifiers/" + CurrentLayout.ToString(CultureInfo.InvariantCulture))
                .Add(rows.Length);

            for (int index = 0; index < rows.Length; index++)
            {
                Modifier row = rows[index];

                hash = hash
                    .Add(row.Id, (int)row.Kind)
                    .Add(row.Set, (int)row.Stat)
                    .Add((int)row.Rule, row.Percent);
            }

            return hash;
        }
    }
}
