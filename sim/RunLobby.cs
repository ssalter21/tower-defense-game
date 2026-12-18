using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sim
{
    public sealed partial class Run
    {
        internal RoundOrders Compose(BuildPhase phase)
        {
            if (phase is null)
            {
                throw new ArgumentNullException(nameof(phase));
            }

            RequireUnfinished();

            int[] held = PicksAfter(Round + 1, _held, phase.Picks);
            Build build = phase.Resolve(
                Round + 1, Carrying, Ladder, Purse, CapstoneTokens, Costs, Types, Map, Rules, Board);

            return RoundOrders.Of(build.Layout, build.Wave, held, Types);
        }

        internal RoundReport Advance(BuildPhase phase, LobbyField lobby)
        {
            if (phase is null)
            {
                throw new ArgumentNullException(nameof(phase));
            }

            if (lobby is null)
            {
                throw new ArgumentNullException(nameof(lobby));
            }

            if (lobby.Stage != Round + 1)
            {
                throw new SimulationException(
                    "A lobby's field at stage "
                    + lobby.Stage.ToString(CultureInfo.InvariantCulture)
                    + " was handed to round "
                    + (Round + 1).ToString(CultureInfo.InvariantCulture)
                    + " of this run. A round is fought against the rounds stored at its own stage, so a "
                    + "field from any other stage is a barrier that was cleared for a different round.");
            }

            int[] held = PicksAfter(Round + 1, _held, phase.Picks);
            Build build = phase.Resolve(
                Round + 1, Carrying, Ladder, Purse, CapstoneTokens, Costs, Types, Map, Rules, Board);
            RoundOrders orders = RoundOrders.Of(build.Layout, build.Wave, held, Types);

            RequireUnfinished();
            RequireStoredAs(orders, lobby);

            (RoundOutcome outcome, WavePayment payment, FieldDraw field) = Play(
                orders, build.Purse, build.CapstoneTokensSpent, build.Board, lobby);

            return new RoundReport(outcome, build, payment, field);
        }

        private (RoundOutcome Outcome, FieldDraw Field) LobbyResolved(RoundOrders orders, LobbyField lobby)
        {
            var members = new RoundOrders[lobby.Size];
            var drawn = new int[lobby.Size];
            long dealt = 0;
            long taken = 0;
            long earned = 0;

            for (int index = 0; index < members.Length; index++)
            {
                LobbyMember them = lobby.Others[index];

                dealt += lobby.Pairings.Scored(0, index + 1).LeakCost;

                (int cost, int bounty) = lobby.Pairings.Scored(index + 1, 0);

                taken += cost;
                earned += bounty;
                members[index] = them.Orders;
                drawn[index] = index;
            }

            return (LobbyPairing.Averaged(dealt, taken, earned, members.Length), new FieldDraw(members, drawn));
        }

        internal RoundForecast LobbyForecast(LobbyMember mine, IReadOnlyList<LobbyMember> others, int stage)
        {
            if (others.Count == 0)
            {
                throw new SimulationException(
                    "A lobby forecast was asked for against nobody. A lobby round is resolved against "
                    + "everyone else present, so a forecast with no one else has no match to play.");
            }

            var pairings = new PairingForecast[others.Count];
            long dealt = 0;
            long taken = 0;
            long earned = 0;

            for (int index = 0; index < others.Count; index++)
            {
                LobbyMember them = others[index];
                Match defending = LobbyPairing.Match(Map, Rules, stage, them, mine);
                Match attacking = LobbyPairing.Match(Map, Rules, stage, mine, them);
                (int cost, int bounty) = Scored(defending, them.Orders.Wave, Costs);
                (int dealtHere, _) = Scored(attacking, mine.Orders.Wave, Costs);

                pairings[index] = new PairingForecast(defending.LeakedBodies.Count, cost, attacking.LeakedBodies.Count, dealtHere);
                dealt += dealtHere;
                taken += cost;
                earned += bounty;
            }

            return new RoundForecast(stage, pairings, LobbyPairing.Averaged(dealt, taken, earned, others.Count));
        }

        private Match LobbyMatchAt(LobbyField lobby, int round, int opponent, bool attacking)
        {
            if (opponent < 0 || opponent >= lobby.Size)
            {
                throw new SimulationException(
                    "This run was asked for the match against opponent "
                    + opponent.ToString(CultureInfo.InvariantCulture)
                    + " of round "
                    + round.ToString(CultureInfo.InvariantCulture)
                    + ", which was fought in a lobby of "
                    + lobby.Size.ToString(CultureInfo.InvariantCulture)
                    + " others. A lobby round is resolved against everyone present and nobody else, so "
                    + "this is a pairing the round never fought.");
            }

            LobbyMember them = lobby.Others[opponent];

            return attacking
                ? LobbyPairing.Match(Map, Rules, lobby.Stage, lobby.Mine, them)
                : LobbyPairing.Match(Map, Rules, lobby.Stage, them, lobby.Mine);
        }

        private void RequireStoredAs(RoundOrders orders, LobbyField lobby)
        {
            StorableRound composed = RecordedRun.Round(
                orders, lobby.Stage, Map, Types, lobby.Mine.MapHandle, halvesMayBeEmpty: true);

            if (composed.IsStorable && RecordId.Of(composed.Bytes) == lobby.Mine.Id)
            {
                return;
            }

            throw new SimulationException(
                "The round this run composed at stage "
                + lobby.Stage.ToString(CultureInfo.InvariantCulture)
                + " is not the round the lobby folder holds under "
                + lobby.Mine.Player
                + ". Everybody else resolves against the round in the folder, so a run that played a "
                + "different one would report numbers no other machine agrees with.");
        }
    }
}
