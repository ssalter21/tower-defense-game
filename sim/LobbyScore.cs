using System.Collections.Generic;

namespace Sim
{
    public sealed class LobbyBar
    {
        internal LobbyBar(string player, int value, bool isMine, int? percentile)
        {
            Player = player;
            Value = value;
            IsMine = isMine;
            Percentile = percentile;
        }

        public string Player { get; }

        public int Value { get; }

        public bool IsMine { get; }

        public int? Percentile { get; }
    }

    public sealed class LobbyMetric
    {
        public const string LeakCostDealt = "leak cost dealt";

        public const string LeakCostTaken = "leak cost taken";

        public const string HealthRemaining = "health remaining";

        private readonly LobbyBar[] _bars;

        private LobbyMetric(string name, bool lowerIsBetter, LobbyBar[] bars)
        {
            Name = name;
            LowerIsBetter = lowerIsBetter;
            _bars = bars;
        }

        public string Name { get; }

        public bool LowerIsBetter { get; }

        public IReadOnlyList<LobbyBar> Bars => _bars;

        public LobbyBar? Mine
        {
            get
            {
                for (int index = 0; index < _bars.Length; index++)
                {
                    if (_bars[index].IsMine)
                    {
                        return _bars[index];
                    }
                }

                return null;
            }
        }

        internal static LobbyMetric Of(
            string name,
            bool lowerIsBetter,
            IReadOnlyList<string> players,
            IReadOnlyList<int> values,
            string me)
        {
            var bars = new LobbyBar[players.Count];

            for (int index = 0; index < bars.Length; index++)
            {
                var others = new List<int>();

                for (int other = 0; other < bars.Length; other++)
                {
                    if (other != index)
                    {
                        others.Add(values[other]);
                    }
                }

                PerformanceField field = PerformanceField.Of(others);
                int? percentile = !field.IsPresent
                    ? (int?)null
                    : lowerIsBetter
                        ? field.PercentileUnder(values[index])
                        : field.PercentileOf(values[index]);

                bars[index] = new LobbyBar(
                    players[index],
                    values[index],
                    string.Equals(players[index], me, System.StringComparison.Ordinal),
                    percentile);
            }

            return new LobbyMetric(name, lowerIsBetter, bars);
        }
    }

    public sealed class LobbyScore
    {
        private readonly LobbyMetric[] _round;

        private readonly LobbyMetric[] _run;

        internal LobbyScore(int stage, string me, LobbyMetric[] round, LobbyMetric[] run)
        {
            Stage = stage;
            Me = me;
            _round = round;
            _run = run;
        }

        public int Stage { get; }

        public string Me { get; }

        public IReadOnlyList<LobbyMetric> Round => _round;

        public IReadOnlyList<LobbyMetric> Run => _run;
    }
}
