using System.Collections.Generic;
using System.Globalization;
using Sim;

namespace View
{
    public static class EffectWords
    {
        public const int FieldWideMilliHex = 20000;

        public static IReadOnlyList<string> Of(UnitType type)
        {
            var lines = new List<string>();

            if (type is null)
            {
                return lines;
            }

            if (type.Targets > 1)
            {
                lines.Add("Strikes " + type.Targets.ToString(CultureInfo.InvariantCulture) + " enemies at once");
            }

            string bubble = BubbleLine(type.Role, type.Bubble, type.AttackType == AttackType.Magic);

            if (bubble.Length > 0)
            {
                lines.Add(bubble);
            }

            if (!(type.Raises is null))
            {
                lines.Add("Raises a " + RosterNames.Of(type.Raises) + " as it walks");
            }

            if (type.ImmuneToSlow)
            {
                lines.Add("Immune to slows");
            }

            if (type.SightingPercent < UnitTypeTable.OrdinarySightingPercent)
            {
                lines.Add("Hard to spot: towers see it late");
            }

            if (!(type.Becomes is null))
            {
                lines.Add("Turns into a " + RosterNames.Of(type.Becomes) + " when struck");
            }

            return lines;
        }

        public static string Joined(UnitType type) => string.Join(". ", Of(type));

        private static string BubbleLine(UnitRole role, Bubble bubble, bool magic)
        {
            if (!bubble.Present)
            {
                return string.Empty;
            }

            bool tower = role == UnitRole.Placed;
            bool enemy = bubble.Affects == BubbleAffects.Enemy;
            bool towers = tower != enemy;
            string who = Who(bubble, towers, enemy);
            int magnitude = bubble.Magnitude;

            switch (bubble.Payload)
            {
                case BubblePayload.Damage:
                    return bubble.Origin == BubbleOrigin.Target
                        ? "Blasts the enemies around its target"
                        : "Strikes every enemy around it";

                case BubblePayload.Speed:
                    return magnitude < 0 ? (magic ? "Magically slows " : "Slows ") + who : "Hastens " + who;

                case BubblePayload.Cooldown:
                    return magnitude < 0
                        ? "Enhances the attack speed of " + who
                        : "Slows the attacks of " + who;

                case BubblePayload.Armour:
                    return magnitude < 0 ? "Weakens the armour of " + who : "Toughens the armour of " + who;

                case BubblePayload.Shield:
                    return "Shields " + who;

                default:
                    return string.Empty;
            }
        }

        private static string Who(Bubble bubble, bool towers, bool enemy)
        {
            string one = towers
                ? enemy ? "tower" : "allied tower"
                : enemy ? "enemy" : "allied creep";

            string many = towers ? one + "s" : enemy ? "enemies" : one + "s";

            if (bubble.Origin == BubbleOrigin.Target)
            {
                return bubble.ReachesOnlyItsCentre ? many + " it hits" : many + " around its target";
            }

            if (bubble.RadiusMilliHex >= FieldWideMilliHex)
            {
                return "every " + one + " on the field";
            }

            return "nearby " + many;
        }
    }
}
