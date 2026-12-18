using System;
using System.Globalization;

namespace Sim
{
    public readonly struct TimedOrder : IEquatable<TimedOrder>
    {
        public const int GreatestOrderId = 65535;

        public const int LatestTick = int.MaxValue;

        private TimedOrder(int orderId, int column, int row, int tick)
        {
            OrderId = orderId;
            Column = column;
            Row = row;
            Tick = tick;
        }

        public int OrderId { get; }

        public int Column { get; }

        public int Row { get; }

        public int Tick { get; }

        public static TimedOrder Of(int orderId, int column, int row, int tick)
        {
            if (orderId < 1 || orderId > GreatestOrderId)
            {
                throw new SimulationException(
                    "An order names order id "
                    + orderId.ToString(CultureInfo.InvariantCulture)
                    + ". An order id is a u16 counted from one, so zero and anything past "
                    + GreatestOrderId.ToString(CultureInfo.InvariantCulture)
                    + " name no order anybody could give.");
            }

            if (column < BuildAction.LeastCoordinate
                || column > BuildAction.GreatestCoordinate
                || row < BuildAction.LeastCoordinate
                || row > BuildAction.GreatestCoordinate)
            {
                throw new SimulationException(
                    "An order names column "
                    + column.ToString(CultureInfo.InvariantCulture)
                    + ", row "
                    + row.ToString(CultureInfo.InvariantCulture)
                    + ". A cell is two signed 16-bit coordinates, because that is what a record stores one as.");
            }

            if (tick < 0)
            {
                throw new SimulationException(
                    "An order is given at tick "
                    + tick.ToString(CultureInfo.InvariantCulture)
                    + ". Ticks are counted from zero at the start of the wave, so a negative one is an order "
                    + "given before the fight it is about began.");
            }

            return new TimedOrder(orderId, column, row, tick);
        }

        public static bool operator ==(TimedOrder a, TimedOrder b) => a.Equals(b);

        public static bool operator !=(TimedOrder a, TimedOrder b) => !a.Equals(b);

        public bool Equals(TimedOrder other) =>
            OrderId == other.OrderId && Column == other.Column && Row == other.Row && Tick == other.Tick;

        public override bool Equals(object? obj) => obj is TimedOrder other && Equals(other);

        public override int GetHashCode() => ((OrderId * 31 ^ Column) * 31 ^ Row) * 31 ^ Tick;

        public override string ToString() =>
            "order "
            + OrderId.ToString(CultureInfo.InvariantCulture)
            + " at column "
            + Column.ToString(CultureInfo.InvariantCulture)
            + ", row "
            + Row.ToString(CultureInfo.InvariantCulture)
            + " on tick "
            + Tick.ToString(CultureInfo.InvariantCulture);
    }
}
