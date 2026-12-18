using System.Globalization;
using Sim;

namespace View
{
    public static class BuildFigures
    {
        public const string PerSecondLabel = "Damage per second";

        public const string PerGoldLabel = "Per second per gold";

        public const string HitPrefix = "Hit on ";

        public const string WedgeHitPrefix = "Hit ";

        public const string HealthPerGoldLabel = "Health per gold";

        public const string CrossingLabel = "Crosses the board";

        public const string LastWaveLabel = "Last wave";

        public static float PerSecond(UnitType tower)
        {
            if (tower is null || tower.DamageMax <= 0)
            {
                return 0f;
            }

            float meanRoll = (tower.DamageMin + tower.DamageMax) * 0.5f;
            int targets = tower.Targets < 1 ? 1 : tower.Targets;

            return meanRoll * targets * Match.TicksPerSecond / Rates.AttackPeriodTicks(tower);
        }

        public static string PerSecondOf(UnitType tower) =>
            PerSecond(tower).ToString("0", CultureInfo.InvariantCulture);

        public static string PerGoldOf(UnitType tower, int gold) =>
            gold <= 0 ? string.Empty : (PerSecond(tower) / gold).ToString("0.00", CultureInfo.InvariantCulture);

        public static bool CanHit(UnitType tower, UnitType creep) =>
            !(tower is null)
            && !(creep is null)
            && tower.DamageMax > 0
            && (tower.AttackType == AttackType.None) == (creep.ArmourType == ArmourType.None);

        public static string HitOf(Ruleset rules, UnitType tower, UnitType creep)
        {
            if (rules is null || !CanHit(tower, creep))
            {
                return string.Empty;
            }

            int low = DamageModel.OneShot(rules, tower, creep, tower.DamageMin);
            int high = DamageModel.OneShot(rules, tower, creep, tower.DamageMax);

            return low == high
                ? high.ToString(CultureInfo.InvariantCulture)
                : low.ToString(CultureInfo.InvariantCulture) + "–" + high.ToString(CultureInfo.InvariantCulture);
        }

        public static string HealthPerGoldOf(UnitType creep, int price) =>
            creep is null || price <= 0
                ? string.Empty
                : ((float)creep.MaxHp / price).ToString("0.0", CultureInfo.InvariantCulture);

        public static string SecondsOf(float seconds) => seconds.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
