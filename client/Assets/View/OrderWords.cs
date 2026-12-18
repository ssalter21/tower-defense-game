using System;
using System.Globalization;
using Sim;
using UnityEngine;

namespace View
{
    public static class OrderWords
    {
        public const string Title = "Orders";

        public const string Hint = "Placed before the wave, they fire by themselves at the time you set";

        public const string Aiming = "Choose a hex for ";

        public const string Moving = "Choose a new hex for ";

        public const string Cancel = "Cancel";

        public const string Remove = "Remove";

        public const string Move = "Move";

        public const string FiresAt = "Fires at ";

        public const string Full = "Two orders a round. Remove one to place another.";

        public const string WalkingTitle = "Walking time to this hex";

        public const string WalkingLine = "Released at 0:00, nothing slowing it";

        public const string OffRoad = "No creep walks on this hex";

        public const string Arrives = " arrives ";

        public const string OnlyChosen = "Only the chosen creep";

        public static string AllCreeps(int count) => "All " + Number(count) + " creeps";

        public const string AtArrival = "On arrival";

        public const string YourWave = "Your wave here: ";

        public const string IncomingWave = "Incoming wave here: ";

        public const string Hold = "Hold ";

        public const string NoHold = "No hold";

        public const string SectionLabel = "Your orders";

        public const string OrderHeading = "Order";

        public const string FiredHeading = "Fired at";

        public const string CaughtHeading = "Caught";

        public const string DamageHeading = "Damage";

        public const string KillsHeading = "Kills";

        public const string NothingGiven = "No orders were given this wave";

        public const int SecondTicks = Match.TicksPerSecond;

        public const int HoldStepTicks = 5 * SecondTicks;

        public const int TimelineTicks = 300 * SecondTicks;

        public static readonly int[] Steps = { -5 * SecondTicks, -SecondTicks, SecondTicks, 5 * SecondTicks };

        public static readonly Color SlowTint = ChromeTheme.Hex(0x6EC6FF);

        public static readonly Color StripTint = ChromeTheme.Hex(0xF0A040);

        public static readonly Color StrikeTint = ChromeTheme.Hex(0xFF5A4A);

        public static string Name(OrderType type) => type is null ? string.Empty : RosterNames.Of(type.Label);

        public static Color TintOf(OrderType type)
        {
            if (type is null || type.Strikes)
            {
                return StrikeTint;
            }

            return type.Payload == BubblePayload.Speed ? SlowTint : StripTint;
        }

        public static string Line(OrderType type)
        {
            if (type is null)
            {
                return string.Empty;
            }

            if (type.Strikes)
            {
                return Number(type.Damage) + " damage to creeps within " + Hexes(type.RadiusMilliHex);
            }

            string percent = Number(Math.Abs(type.Magnitude)) + "%";
            string seconds = Seconds(type.DurationTicks);
            string within = "Creeps within " + Hexes(type.RadiusMilliHex);

            return type.Payload == BubblePayload.Speed
                ? within + " move " + percent + " slower for " + seconds
                : within + " lose " + percent + " armour for " + seconds;
        }

        public static string Hexes(int milliHex)
        {
            string whole = (milliHex / 1000).ToString(CultureInfo.InvariantCulture);
            string part = milliHex % 1000 == 0
                ? string.Empty
                : "." + (milliHex % 1000).ToString("000", CultureInfo.InvariantCulture).TrimEnd('0');

            return whole + part + (milliHex == 1000 ? " hex" : " hexes");
        }

        public static string Seconds(int ticks) =>
            ticks % SecondTicks == 0
                ? (ticks / SecondTicks).ToString(CultureInfo.InvariantCulture) + " s"
                : (ticks / (float)SecondTicks).ToString("0.0", CultureInfo.InvariantCulture) + " s";

        public static string Clock(int ticks)
        {
            int whole = Math.Max(0, ticks) / SecondTicks;
            int tenths = Math.Max(0, ticks) % SecondTicks * 10 / SecondTicks;
            string clock = (whole / 60).ToString(CultureInfo.InvariantCulture) + ":"
                + (whole % 60).ToString("00", CultureInfo.InvariantCulture);

            return ticks % SecondTicks == 0 ? clock : clock + "." + tenths.ToString(CultureInfo.InvariantCulture);
        }

        public static string Step(int ticks) =>
            (ticks < 0 ? "-" : "+") + (Math.Abs(ticks) / SecondTicks).ToString(CultureInfo.InvariantCulture) + "s";

        public static string HoldOf(int ticks) => ticks <= 0 ? NoHold : Hold + Seconds(ticks);

        public static string Count(int placed) =>
            placed.ToString(CultureInfo.InvariantCulture) + " of "
            + OrderTable.MostARound.ToString(CultureInfo.InvariantCulture) + " placed";

        public static string Words() =>
            string.Join(", ", Title, Hint, Aiming, Moving, Cancel, Remove, Move, FiresAt, Full, WalkingTitle,
                WalkingLine, OffRoad, AtArrival, YourWave, Hold, NoHold, SectionLabel, OrderHeading, FiredHeading,
                CaughtHeading, DamageHeading, KillsHeading, NothingGiven, OnlyChosen, AllCreeps(2));

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
