using System;
using System.Globalization;
using System.Text;

namespace Sim
{
    public static class LobbyNaming
    {
        public const string Extension = ".round";

        public const int LongestName = 24;

        private const string StageMark = ".stage-";

        private const char Gap = '-';

        private static readonly string[] Reserved =
        {
            "con", "prn", "aux", "nul",
            "com0", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
            "lpt0", "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9",
        };

        public static string? IdentityOf(string playerName)
        {
            if (playerName is null)
            {
                throw new ArgumentNullException(nameof(playerName));
            }

            var kept = new StringBuilder();
            bool gapPending = false;

            for (int index = 0; index < playerName.Length && kept.Length < LongestName; index++)
            {
                char character = Lowered(playerName[index]);

                if (IsKept(character))
                {
                    if (gapPending && kept.Length > 0 && kept.Length < LongestName - 1)
                    {
                        kept.Append(Gap);
                    }

                    kept.Append(character);
                    gapPending = false;
                }
                else
                {
                    gapPending = true;
                }
            }

            string identity = kept.ToString().TrimEnd(Gap);

            if (identity.Length == 0)
            {
                return null;
            }

            return IsReserved(identity) ? identity + Gap : identity;
        }

        public static string RequireIdentity(string playerName)
        {
            string? identity = IdentityOf(playerName);

            if (identity is null)
            {
                throw new SimulationException(
                    "The name '"
                    + playerName
                    + "' has no letter from A to Z and no digit in it. A lobby files each player's rounds "
                    + "under their name, and a name is kept to those characters so that every machine's "
                    + "folder spells it the same way.");
            }

            return identity;
        }

        public static string FileName(string identity, int stage)
        {
            RequireCanonical(identity);
            RequireStage(stage);

            return identity + StageMark + StageText(stage) + Extension;
        }

        public static bool TryParse(string fileName, out string identity, out int stage)
        {
            identity = string.Empty;
            stage = 0;

            if (fileName is null || !fileName.EndsWith(Extension, StringComparison.Ordinal))
            {
                return false;
            }

            string stem = fileName.Substring(0, fileName.Length - Extension.Length);
            int mark = stem.IndexOf(StageMark, StringComparison.Ordinal);

            if (mark <= 0)
            {
                return false;
            }

            string named = stem.Substring(0, mark);
            string digits = stem.Substring(mark + StageMark.Length);

            if (!IsCanonical(named) || !TryStage(digits, out int parsed))
            {
                return false;
            }

            identity = named;
            stage = parsed;

            return true;
        }

        public static bool IsCanonical(string identity) =>
            identity is object
            && identity.Length > 0
            && string.Equals(IdentityOf(identity), identity, StringComparison.Ordinal);

        private static bool TryStage(string digits, out int stage)
        {
            stage = 0;

            if (digits.Length == 0 || digits.Length > 5)
            {
                return false;
            }

            for (int index = 0; index < digits.Length; index++)
            {
                if (digits[index] < '0' || digits[index] > '9')
                {
                    return false;
                }
            }

            int parsed = int.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);

            if (parsed < RoundRecord.FirstStage
                || parsed > RoundRecord.DeepestStage
                || !string.Equals(StageText(parsed), digits, StringComparison.Ordinal))
            {
                return false;
            }

            stage = parsed;

            return true;
        }

        private static string StageText(int stage) => stage.ToString("D2", CultureInfo.InvariantCulture);

        private static char Lowered(char character) =>
            character >= 'A' && character <= 'Z' ? (char)(character - 'A' + 'a') : character;

        private static bool IsKept(char character) =>
            (character >= 'a' && character <= 'z') || (character >= '0' && character <= '9');

        private static bool IsReserved(string identity)
        {
            for (int index = 0; index < Reserved.Length; index++)
            {
                if (string.Equals(Reserved[index], identity, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static void RequireCanonical(string identity)
        {
            if (!IsCanonical(identity))
            {
                throw new SimulationException(
                    "'"
                    + identity
                    + "' is not a lobby name as LobbyNaming.IdentityOf spells one. A round is filed under "
                    + "the spelling every machine derives from the player's name, so a file named any other "
                    + "way is a file the barrier would never count.");
            }
        }

        private static void RequireStage(int stage)
        {
            if (stage < RoundRecord.FirstStage || stage > RoundRecord.DeepestStage)
            {
                throw new SimulationException(
                    "A lobby round was asked for at stage "
                    + stage.ToString(CultureInfo.InvariantCulture)
                    + ". Stages count from "
                    + RoundRecord.FirstStage.ToString(CultureInfo.InvariantCulture)
                    + " to "
                    + RoundRecord.DeepestStage.ToString(CultureInfo.InvariantCulture)
                    + ".");
            }
        }
    }
}
