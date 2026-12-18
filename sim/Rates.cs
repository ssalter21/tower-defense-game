using System;

namespace Sim
{
    public static class Rates
    {
        private const int MilliHexPerHex = 1000;

        public static int AttackPeriodTicks(UnitType tower)
        {
            if (tower is null)
            {
                throw new ArgumentNullException(nameof(tower));
            }

            return tower.WindupTicks + tower.BackswingTicks + tower.CooldownTicks + 1;
        }

        public static int CrossingTicks(HexMap map, UnitType creep)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            if (creep is null)
            {
                throw new ArgumentNullException(nameof(creep));
            }

            if (creep.SpeedMilliHexPerTick <= 0 || map.Route.Count < 2)
            {
                return 0;
            }

            long route = Fix64.FromInt(map.Route.Count - 1).Raw;
            long step = Fix64.FromRatio(creep.SpeedMilliHexPerTick, MilliHexPerHex).Raw;

            return (int)((route + step - 1) / step);
        }

        public static int ShareInThousandths(Fix64 part, Fix64 whole)
        {
            if (whole.Raw <= 0)
            {
                return 0;
            }

            long share = part.Raw * 1000L / whole.Raw;

            return share < 0 ? 0 : share > 1000 ? 1000 : (int)share;
        }
    }
}
