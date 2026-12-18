using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Sim
{
    public sealed class OrderType
    {
        internal OrderType(int id, string label, int radiusMilliHex, BubblePayload payload, int magnitude, int durationTicks, int damage)
        {
            Id = id;
            Label = label;
            RadiusMilliHex = radiusMilliHex;
            Payload = payload;
            Magnitude = magnitude;
            DurationTicks = durationTicks;
            Damage = damage;
            Bubble = payload == BubblePayload.Damage
                ? Bubble.Absent
                : Bubble.Of(radiusMilliHex, BubbleOrigin.Target, BubbleAffects.Enemy, 0, payload, magnitude, durationTicks);
        }

        public int Id { get; }

        public string Label { get; }

        public int RadiusMilliHex { get; }

        public BubblePayload Payload { get; }

        public int Magnitude { get; }

        public int DurationTicks { get; }

        public int Damage { get; }

        public bool Strikes => Payload == BubblePayload.Damage;

        internal Bubble Bubble { get; }

        public string Describe() =>
            Strikes
                ? Damage.ToString(CultureInfo.InvariantCulture)
                    + " damage to every enemy within "
                    + Hexes(RadiusMilliHex)
                    + " of the hex"
                : (Magnitude > 0 ? "+" : string.Empty)
                    + Magnitude.ToString(CultureInfo.InvariantCulture)
                    + "% "
                    + OrderTable.StatWords[Payload == BubblePayload.Speed ? 0 : 1]
                    + " for "
                    + DurationTicks.ToString(CultureInfo.InvariantCulture)
                    + " ticks on every enemy within "
                    + Hexes(RadiusMilliHex)
                    + " of the hex";

        public override string ToString() =>
            Id.ToString(CultureInfo.InvariantCulture) + " " + Label + ": " + Describe();

        private static string Hexes(int milliHex) =>
            (milliHex / 1000).ToString(CultureInfo.InvariantCulture)
            + (milliHex % 1000 == 0
                ? string.Empty
                : "." + (milliHex % 1000).ToString("000", CultureInfo.InvariantCulture).TrimEnd('0'))
            + (milliHex == 1000 ? " hex" : " hexes");
    }

    public readonly struct PlacedOrder : IEquatable<PlacedOrder>
    {
        internal PlacedOrder(OrderType type, int column, int row, int tick)
        {
            Type = type;
            Column = column;
            Row = row;
            Tick = tick;
            Hex = Hex.FromOddRowOffset(column, row);
        }

        public OrderType Type { get; }

        public int Column { get; }

        public int Row { get; }

        public int Tick { get; }

        public Hex Hex { get; }

        public TimedOrder Given => TimedOrder.Of(Type.Id, Column, Row, Tick);

        public bool Equals(PlacedOrder other) =>
            ReferenceEquals(Type, other.Type) && Column == other.Column && Row == other.Row && Tick == other.Tick;

        public override bool Equals(object? obj) => obj is PlacedOrder other && Equals(other);

        public override int GetHashCode() => ((Type.Id * 31 ^ Column) * 31 ^ Row) * 31 ^ Tick;

        public override string ToString() =>
            Type.Label
            + " at column "
            + Column.ToString(CultureInfo.InvariantCulture)
            + ", row "
            + Row.ToString(CultureInfo.InvariantCulture)
            + " on tick "
            + Tick.ToString(CultureInfo.InvariantCulture);
    }

    public sealed class OrderTable
    {
        public const int MostARound = 2;

        public const int LatestTick = 9000;

        public const int GreatestRadius = 5000;

        public const int LongestDuration = 1800;

        public const int GreatestDamage = 100000;

        internal static readonly string[] StatWords = { "speed", "armour" };

        private static readonly BubblePayload[] StatPayloads = { BubblePayload.Speed, BubblePayload.Armour };

        private const string LayoutKeyword = "layout";

        private const int CurrentLayout = 1;

        private const int MinimumId = 1;

        private static readonly string[] KindWords = { "effect", "strike" };

        private static readonly int[] FieldCounts = { 7, 5 };

        private readonly OrderType[] _rows;

        private OrderTable(OrderType[] rows, Hash64 contentHash)
        {
            _rows = rows;
            ContentHash = contentHash;
        }

        public static OrderTable Empty { get; } = new OrderTable(new OrderType[0], Hash64.Start("orders/none"));

        public IReadOnlyList<OrderType> Rows => _rows;

        public int Count => _rows.Length;

        public Hash64 ContentHash { get; }

        public static OrderTable Parse(string text) => Parse("orders", text);

        public static OrderTable ParseUtf8(string source, byte[] utf8) =>
            Parse(source, DataText.FromUtf8(source, utf8));

        public static OrderTable Parse(string source, string text)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            var rows = new List<OrderType>();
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
                        "is an order above any '"
                        + LayoutKeyword
                        + "' row. The layout says how to read a row, so it is stated before the first of them.");
                }

                int kind = DataText.Keyword(source, row.Line, "the kind", row.Keyword, KindWords);

                DataText.RequireFieldCount(source, row.Line, row.Keyword, FieldCounts[kind], fields);

                int id = DataText.IntegerInRange(source, row.Line, "the order id", fields[1], MinimumId, TimedOrder.GreatestOrderId);

                if (id <= previous)
                {
                    throw new ContentException(
                        source,
                        row.Line,
                        "names order id "
                        + id.ToString(CultureInfo.InvariantCulture)
                        + " after id "
                        + previous.ToString(CultureInfo.InvariantCulture)
                        + ". Ids ascend strictly down the file, because a record names an order by id.");
                }

                previous = id;

                string label = Lowercase(source, row.Line, fields[2]);
                int radius = DataText.IntegerInRange(source, row.Line, "the radius", fields[3], 0, GreatestRadius);

                rows.Add(kind == 0
                    ? Effect(source, row.Line, fields, id, label, radius)
                    : new OrderType(
                        id,
                        label,
                        radius,
                        BubblePayload.Damage,
                        0,
                        0,
                        DataText.IntegerInRange(source, row.Line, "the damage", fields[4], 1, GreatestDamage)));
            }

            if (!declared)
            {
                throw new ContentException(
                    source,
                    0,
                    "has no '" + LayoutKeyword + "' row. A table with no orders in it is legal; one that does "
                    + "not say how its rows are written is not.");
            }

            OrderType[] read = rows.ToArray();

            return new OrderTable(read, Fold(read));
        }

        public bool TryById(int id, out OrderType? order)
        {
            for (int index = 0; index < _rows.Length; index++)
            {
                if (_rows[index].Id == id)
                {
                    order = _rows[index];

                    return true;
                }
            }

            order = null;

            return false;
        }

        public OrderType ById(int id)
        {
            if (TryById(id, out OrderType? order))
            {
                return order!;
            }

            throw new SimulationException(
                "No order has id "
                + id.ToString(CultureInfo.InvariantCulture)
                + ". The orders are "
                + Listed()
                + ", and an order nobody authored is an effect nobody could read.");
        }

        public IReadOnlyList<PlacedOrder> Placed(IReadOnlyList<TimedOrder> given, HexMap map)
        {
            if (given is null)
            {
                throw new ArgumentNullException(nameof(given));
            }

            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            if (given.Count > MostARound)
            {
                throw new SimulationException(
                    "A round gives "
                    + given.Count.ToString(CultureInfo.InvariantCulture)
                    + " orders. A round gives at most "
                    + MostARound.ToString(CultureInfo.InvariantCulture)
                    + ", in any mix.");
            }

            var placed = new PlacedOrder[given.Count];

            for (int index = 0; index < placed.Length; index++)
            {
                TimedOrder order = given[index];
                OrderType type = ById(order.OrderId);

                if (!map.IsOnTheGrid(order.Column, order.Row))
                {
                    throw new SimulationException(
                        "An order of "
                        + type.Label
                        + " names column "
                        + order.Column.ToString(CultureInfo.InvariantCulture)
                        + ", row "
                        + order.Row.ToString(CultureInfo.InvariantCulture)
                        + ", which is off the "
                        + map.Width.ToString(CultureInfo.InvariantCulture)
                        + " by "
                        + map.Height.ToString(CultureInfo.InvariantCulture)
                        + " map. An order may name any hex of the board, road or not, and none off it.");
                }

                if (order.Tick > LatestTick)
                {
                    throw new SimulationException(
                        "An order of "
                        + type.Label
                        + " is given for tick "
                        + order.Tick.ToString(CultureInfo.InvariantCulture)
                        + ". An order fires on a tick from 0 to "
                        + LatestTick.ToString(CultureInfo.InvariantCulture)
                        + " of the round's fight.");
                }

                if (index > 0 && order.Tick < placed[index - 1].Tick)
                {
                    throw new SimulationException(
                        "An order of "
                        + type.Label
                        + " for tick "
                        + order.Tick.ToString(CultureInfo.InvariantCulture)
                        + " is given after one for tick "
                        + placed[index - 1].Tick.ToString(CultureInfo.InvariantCulture)
                        + ". Orders are given in the order their ticks come round.");
                }

                placed[index] = new PlacedOrder(type, order.Column, order.Row, order.Tick);
            }

            return placed;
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

        private static OrderType Effect(string source, int line, string[] fields, int id, string label, int radius)
        {
            int stat = DataText.Keyword(source, line, "the stat", fields[4], StatWords);
            int percent = DataText.IntegerInRange(source, line, "the percentage", fields[5], -100, -1);
            int duration = DataText.IntegerInRange(source, line, "the duration", fields[6], 1, LongestDuration);

            return new OrderType(id, label, radius, StatPayloads[stat], percent, duration, 0);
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
                        "the label is '" + label + "', and an order's label is lowercase.");
                }
            }

            return label;
        }

        private static Hash64 Fold(OrderType[] rows)
        {
            Hash64 hash = Hash64.Start("orders/" + CurrentLayout.ToString(CultureInfo.InvariantCulture))
                .Add(rows.Length);

            for (int index = 0; index < rows.Length; index++)
            {
                OrderType row = rows[index];

                hash = hash
                    .Add(row.Id, (int)row.Payload)
                    .Add(row.RadiusMilliHex, row.Magnitude)
                    .Add(row.DurationTicks, row.Damage);
            }

            return hash;
        }
    }
}
