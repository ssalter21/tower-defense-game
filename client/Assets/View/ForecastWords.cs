using System.Collections.Generic;
using System.Globalization;
using Sim;

namespace View
{
    public static class ForecastWords
    {
        public const string Button = "Forecast";

        public const string Used = "Forecast used";

        public const string ShowAgain = "Show forecast";

        public const string ConfirmTitle = "Use your forecast?";

        public const string ConfirmLine =
            "It can be used once in the run. It plays this wave for your towers and your wave as they are now.";

        public const string UseIt = "Use it now";

        public const string NotNow = "Not now";

        public const string Close = "Close";

        public const string AgainstTheField = "Played against the same opponents this wave will meet.";

        public const string AgainstLastWave =
            "Played against the other players' towers and waves from last wave. This wave's are not in yet, so the real result may differ.";

        public const string Changed = "Your towers or wave have changed since this forecast. It shows what was forecast, not what you have now.";

        public const string TheirWave = "Their wave";

        public const string YourWave = "Your wave";

        public const string Columns = "through · health";

        public static string Title(int wave) => "Forecast for wave " + Number(wave);

        public static string Opponent(int index) => "Opponent " + Number(index + 1);

        public static string Cell(int leaked, int health) => Number(leaked) + " · " + Number(health);

        public static string HealthTotal(RoundOutcome outcome, int opponents) =>
            "You would lose " + Number(outcome.LeakCostTaken) + " health" + Averaged(opponents);

        public static string DealtTotal(RoundOutcome outcome, int opponents) =>
            "Your wave would cost them " + Number(outcome.LeakCostDealt) + " health" + Averaged(opponents);

        private static string Averaged(int opponents) =>
            opponents > 1 ? " (the average of the " + Number(opponents) + ")" : string.Empty;

        public static string NameAt(IReadOnlyList<string> names, int index) =>
            names != null && index < names.Count ? names[index] : Opponent(index);

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
