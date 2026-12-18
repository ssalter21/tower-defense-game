using System;
using System.Collections.Generic;

namespace Sim
{
    public sealed class PairingForecast
    {
        internal PairingForecast(int theirLeaked, int leakCostTaken, int yourLeaked, int leakCostDealt)
        {
            TheirLeaked = theirLeaked;
            LeakCostTaken = leakCostTaken;
            YourLeaked = yourLeaked;
            LeakCostDealt = leakCostDealt;
        }

        public int TheirLeaked { get; }

        public int LeakCostTaken { get; }

        public int YourLeaked { get; }

        public int LeakCostDealt { get; }
    }

    public sealed class RoundForecast
    {
        private readonly PairingForecast[] _pairings;

        internal RoundForecast(int round, PairingForecast[] pairings, RoundOutcome outcome)
        {
            Round = round;
            _pairings = pairings;
            Outcome = outcome;
        }

        public int Round { get; }

        public IReadOnlyList<PairingForecast> Pairings => _pairings;

        public RoundOutcome Outcome { get; }
    }

    public sealed partial class Run
    {
        public RoundForecast Forecast(BuildPhase phase) => Forecasted(phase, FieldFor(Round).Members);

        public RoundForecast Forecast(BuildPhase phase, RoundOrders[] against)
        {
            if (against is null)
            {
                throw new ArgumentNullException(nameof(against));
            }

            return Forecasted(phase, against);
        }

        private RoundForecast Forecasted(BuildPhase phase, IReadOnlyList<RoundOrders> against)
        {
            if (against.Count == 0)
            {
                throw new SimulationException(
                    "A forecast was asked for against nobody. A round is resolved against at least one "
                    + "opponent, so a forecast with no field has no match to play.");
            }

            RoundOrders orders = Compose(phase);
            int round = Round;
            var pairings = new PairingForecast[against.Count];
            long dealt = 0;
            long taken = 0;
            long earned = 0;

            for (int index = 0; index < against.Count; index++)
            {
                (int leakedIn, int cost, int bounty) = Played(orders, against[index], round, index, Side.Defending);
                (int leakedOut, int dealtHere, _) = Played(orders, against[index], round, index, Side.Attacking);

                pairings[index] = new PairingForecast(leakedIn, cost, leakedOut, dealtHere);
                dealt += dealtHere;
                taken += cost;
                earned += bounty;
            }

            var outcome = new RoundOutcome(
                (int)(dealt / against.Count),
                (int)(taken / against.Count),
                (int)(earned / against.Count));

            return new RoundForecast(round + 1, pairings, outcome);
        }

        private (int Leaked, int LeakCost, int Bounty) Played(
            RoundOrders sent,
            RoundOrders against,
            int round,
            int opponent,
            Side side)
        {
            Match match = MatchFor(sent, against, round, opponent, side);
            (int cost, int bounty) = Scored(match, Walking(sent, against, side), Costs);

            return (match.LeakedBodies.Count, cost, bounty);
        }
    }
}
