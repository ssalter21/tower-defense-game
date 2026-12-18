using System;
using System.Collections.Generic;

namespace Sim
{
    public readonly struct SlotArrival
    {
        internal SlotArrival(int index, UnitType type, int count, int first, int last)
        {
            Index = index;
            Type = type;
            Count = count;
            First = first;
            Last = last;
        }

        public int Index { get; }

        public UnitType Type { get; }

        public int Count { get; }

        public int First { get; }

        public int Last { get; }
    }

    public static class Arrival
    {
        public const int OffTheRoad = -1;

        public static int RouteIndexOf(HexMap map, int column, int row)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            if (!map.IsOnTheGrid(column, row))
            {
                return OffTheRoad;
            }

            Hex hex = Hex.FromOddRowOffset(column, row);
            IReadOnlyList<Hex> route = map.Route;

            for (int index = 0; index < route.Count; index++)
            {
                if (route[index] == hex)
                {
                    return index;
                }
            }

            return OffTheRoad;
        }

        public static int TickReaching(HexMap map, UnitType type, int releaseTick, int column, int row)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            int index = RouteIndexOf(map, column, row);

            return index == OffTheRoad ? OffTheRoad : TickReaching(type, releaseTick, index);
        }

        public static IReadOnlyList<SlotArrival> OnHex(HexMap map, WaveScript wave, int column, int row)
        {
            if (wave is null)
            {
                throw new ArgumentNullException(nameof(wave));
            }

            int index = RouteIndexOf(map, column, row);

            if (index == OffTheRoad)
            {
                return Array.Empty<SlotArrival>();
            }

            var arrivals = new SlotArrival[wave.Count];

            for (int order = 0; order < arrivals.Length; order++)
            {
                UnitOrder sent = wave.Orders[order];
                int first = TickReaching(sent.Type, sent.TickOffset, index);

                arrivals[order] = new SlotArrival(
                    order,
                    sent.Type,
                    sent.Count,
                    first,
                    first + (Match.SpawnIntervalTicks * (sent.Count - 1)));
            }

            return arrivals;
        }

        public static IReadOnlyList<SlotArrival> OfSlots(
            HexMap map,
            BuildPhase phase,
            UnitTypeTable typesInForce,
            int column,
            int row)
        {
            if (phase is null)
            {
                throw new ArgumentNullException(nameof(phase));
            }

            if (typesInForce is null)
            {
                throw new ArgumentNullException(nameof(typesInForce));
            }

            int index = RouteIndexOf(map, column, row);

            if (index == OffTheRoad)
            {
                return Array.Empty<SlotArrival>();
            }

            var arrivals = new List<SlotArrival>();

            for (int slot = 0; slot < phase.Slots.Count; slot++)
            {
                WaveSlot filled = phase.Slots[slot];

                if (filled.IsEmpty)
                {
                    continue;
                }

                UnitType type = typesInForce.ById(filled.TypeId);
                int first = TickReaching(type, phase.FirstReleaseOf(slot), index);

                arrivals.Add(new SlotArrival(
                    slot,
                    type,
                    filled.Count,
                    first,
                    first + (Match.SpawnIntervalTicks * (filled.Count - 1))));
            }

            return arrivals;
        }

        private static int TickReaching(UnitType type, int releaseTick, int routeIndex)
        {
            if (type.SpeedMilliHexPerTick <= 0)
            {
                throw new SimulationException(
                    type.ToString() + " has no speed, so it reaches no hex of the road but the first.");
            }

            long step = Fix64.FromRatio(type.SpeedMilliHexPerTick, 1000).Raw;
            long needed = Fix64.FromInt(routeIndex).Raw;
            long moves = (needed + step - 1) / step;

            return releaseTick + (moves > 0 ? (int)(moves - 1) : 0);
        }
    }
}
