using System;
using System.Globalization;
using System.Security.Cryptography;

namespace View
{
    public static class RunSeeds
    {
        public const string BoardWord = "Board ";

        public static ulong Fresh()
        {
            var bytes = new byte[4];

            using (RandomNumberGenerator source = RandomNumberGenerator.Create())
            {
                source.GetBytes(bytes);
            }

            uint drawn = BitConverter.ToUInt32(bytes, 0);

            return drawn == 0 ? 1UL : drawn;
        }

        public static string Shown(ulong seed) => BoardWord + seed.ToString(CultureInfo.InvariantCulture);
    }
}
