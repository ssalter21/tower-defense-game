using System.Collections.Generic;

namespace Sim
{
    public sealed class TowerTally
    {
        internal TowerTally(
            int placement,
            UnitType type,
            int column,
            int row,
            int goldSpent,
            int capstonesSpent,
            long damage,
            int kills,
            int effects)
        {
            Placement = placement;
            Type = type;
            Column = column;
            Row = row;
            GoldSpent = goldSpent;
            CapstonesSpent = capstonesSpent;
            Damage = damage;
            Kills = kills;
            Effects = effects;
        }

        public int Placement { get; }

        public UnitType Type { get; }

        public int Column { get; }

        public int Row { get; }

        public int GoldSpent { get; }

        public int CapstonesSpent { get; }

        public long Damage { get; }

        public int Kills { get; }

        public int Effects { get; }

        public TowerTally JoinedBy(TowerTally other) =>
            other is null
                ? this
                : new TowerTally(
                    Placement,
                    Type,
                    Column,
                    Row,
                    GoldSpent + other.GoldSpent,
                    CapstonesSpent + other.CapstonesSpent,
                    Damage + other.Damage,
                    Kills + other.Kills,
                    Effects + other.Effects);

        public BubblePayload EffectPayload =>
            Type.Bubble.Payload == BubblePayload.Damage ? BubblePayload.None : Type.Bubble.Payload;
    }

    public sealed class CreepTally
    {
        internal CreepTally(
            UnitType type,
            int sent,
            int furthestThousandths,
            int averageThousandths,
            int leaked,
            int leakCost)
        {
            Type = type;
            Sent = sent;
            FurthestThousandths = furthestThousandths;
            AverageThousandths = averageThousandths;
            Leaked = leaked;
            LeakCost = leakCost;
        }

        public UnitType Type { get; }

        public int Sent { get; }

        public int FurthestThousandths { get; }

        public int AverageThousandths { get; }

        public int Leaked { get; }

        public int LeakCost { get; }
    }

    public sealed class OrderTally
    {
        internal OrderTally(PlacedOrder order, long damage, int kills, int effects)
        {
            Type = order.Type;
            Column = order.Column;
            Row = order.Row;
            Tick = order.Tick;
            Damage = damage;
            Kills = kills;
            Effects = effects;
        }

        public OrderType Type { get; }

        public int Column { get; }

        public int Row { get; }

        public int Tick { get; }

        public long Damage { get; }

        public int Kills { get; }

        public int Effects { get; }
    }

    public sealed class RoundReview
    {
        private readonly TowerTally[] _towers;

        private readonly CreepTally[] _creeps;

        private readonly OrderTally[] _orders;

        internal RoundReview(
            int round,
            int waves,
            int leaked,
            int killed,
            TowerTally[] towers,
            CreepTally[] creeps,
            OrderTally[] orders)
        {
            Round = round;
            Waves = waves;
            Leaked = leaked;
            Killed = killed;
            _towers = towers;
            _creeps = creeps;
            _orders = orders;
        }

        public static RoundReview Of(Run run, int round)
        {
            if (run is null)
            {
                throw new System.ArgumentNullException(nameof(run));
            }

            return run.ReviewAt(round);
        }

        public int Round { get; }

        public int Waves { get; }

        public int Leaked { get; }

        public int Killed { get; }

        public IReadOnlyList<TowerTally> Towers => _towers;

        public IReadOnlyList<CreepTally> Creeps => _creeps;

        public IReadOnlyList<OrderTally> Orders => _orders;

        public int LeakCost
        {
            get
            {
                int total = 0;

                for (int index = 0; index < _creeps.Length; index++)
                {
                    total += _creeps[index].LeakCost;
                }

                return total;
            }
        }

        public long Damage
        {
            get
            {
                long total = 0;

                for (int index = 0; index < _towers.Length; index++)
                {
                    total += _towers[index].Damage;
                }

                return total;
            }
        }
    }
}
