using System.Collections.Generic;
using System.Globalization;

namespace Sim
{
    public sealed partial class Run
    {
        private readonly List<Board> _boards = new List<Board>();

        private readonly List<RoundReview?> _reviews = new List<RoundReview?>();

        internal int OpponentsAt(int round)
        {
            RequirePlayed(round);

            return _lobbies[round] is LobbyField lobby ? lobby.Size : FieldSize;
        }

        internal RoundReview ReviewAt(int round)
        {
            RequirePlayed(round);

            while (_reviews.Count <= round)
            {
                _reviews.Add(null);
            }

            if (_reviews[round] is RoundReview kept)
            {
                return kept;
            }

            RoundReview review = Reviewed(round);
            _reviews[round] = review;

            return review;
        }

        private RoundReview Reviewed(int round)
        {
            int opponents = OpponentsAt(round);
            TowerLayout defense = _sent[round].FieldedDefense;
            var damage = new long[defense.Count];
            var kills = new int[defense.Count];
            var effects = new int[defense.Count];
            var orderDamage = new long[defense.Orders.Count];
            var orderKills = new int[defense.Orders.Count];
            var orderEffects = new int[defense.Orders.Count];
            int leaked = 0;
            int killed = 0;

            for (int opponent = 0; opponent < opponents; opponent++)
            {
                Match match = MatchAt(round, opponent, attacking: false);

                match.Resolve();
                leaked += match.Leaked;
                killed += match.Killed;

                for (int tower = 0; tower < defense.Count; tower++)
                {
                    damage[tower] += match.DamageByTower[tower];
                    kills[tower] += match.KillsByTower[tower];
                    effects[tower] += match.EffectsByTower[tower];
                }

                for (int order = 0; order < defense.Orders.Count; order++)
                {
                    orderDamage[order] += match.DamageByOrder[order];
                    orderKills[order] += match.KillsByOrder[order];
                    orderEffects[order] += match.EffectsByOrder[order];
                }
            }

            Board board = _boards[round];
            var towers = new TowerTally[defense.Count];

            for (int tower = 0; tower < defense.Count; tower++)
            {
                PlacedTower placed = defense.Towers[tower];
                Placement standing = board.PlacementOn(placed.Column, placed.Row).GetValueOrDefault();

                towers[tower] = new TowerTally(
                    standing.Id,
                    placed.Type,
                    placed.Column,
                    placed.Row,
                    standing.Gold,
                    standing.CapstoneTokens,
                    damage[tower],
                    kills[tower],
                    effects[tower]);
            }

            var orders = new OrderTally[defense.Orders.Count];

            for (int order = 0; order < orders.Length; order++)
            {
                orders[order] = new OrderTally(
                    defense.Orders[order], orderDamage[order], orderKills[order], orderEffects[order]);
            }

            return new RoundReview(round, opponents, leaked, killed, towers, CreepTallies(round, opponents), orders);
        }

        private CreepTally[] CreepTallies(int round, int opponents)
        {
            var counts = new List<CreepCount>();

            for (int opponent = 0; opponent < opponents; opponent++)
            {
                Match match = MatchAt(round, opponent, attacking: true);

                match.Resolve();

                IReadOnlyList<UnitOrder> orders = match.Wave.Orders;

                for (int order = 0; order < orders.Count; order++)
                {
                    CreepCount.For(counts, orders[order].Type).Walked(match, order);
                }

                IReadOnlyList<LeakedBody> bodies = match.LeakedBodies;

                for (int index = 0; index < bodies.Count; index++)
                {
                    LeakedBody body = bodies[index];
                    UnitType type = orders[body.OrderIndex].Type;
                    UnitType? priced = body.Raised ? type.Raises : type;

                    CreepCount.For(counts, type).Leaked(body, priced is null ? 0 : Costs.PriceOf(Purchase.Unit(priced.Id)));
                }
            }

            var tallies = new CreepTally[counts.Count];

            for (int index = 0; index < tallies.Length; index++)
            {
                tallies[index] = counts[index].Tally();
            }

            return tallies;
        }

        private sealed class CreepCount
        {
            private readonly UnitType _type;

            private int _sent;

            private int _furthest;

            private long _thousandths;

            private int _leaked;

            private long _cost;

            private CreepCount(UnitType type) => _type = type;

            public static CreepCount For(List<CreepCount> counts, UnitType type)
            {
                for (int index = 0; index < counts.Count; index++)
                {
                    if (ReferenceEquals(counts[index]._type, type))
                    {
                        return counts[index];
                    }
                }

                var added = new CreepCount(type);
                counts.Add(added);

                return added;
            }

            public void Walked(Match match, int order)
            {
                long route = match.RouteLength.Raw;

                _sent += match.EndedByOrder[order];

                if (route <= 0)
                {
                    return;
                }

                _thousandths += match.TravelledByOrder[order].Raw * 1000L / route;

                int share = Rates.ShareInThousandths(match.FurthestByOrder[order], match.RouteLength);

                if (share > _furthest)
                {
                    _furthest = share;
                }
            }

            public void Leaked(LeakedBody body, int price)
            {
                if (!body.Raised)
                {
                    _leaked++;
                }

                _cost += body.CostAt(price);
            }

            public CreepTally Tally() =>
                new CreepTally(
                    _type,
                    _sent,
                    _furthest,
                    _sent == 0 ? 0 : (int)(_thousandths / _sent),
                    _leaked,
                    _cost > int.MaxValue ? int.MaxValue : (int)_cost);
        }

        private void RequirePlayed(int round)
        {
            if (round >= 0 && round < _sent.Count)
            {
                return;
            }

            throw new SimulationException(
                "This run was asked to review round "
                + round.ToString(CultureInfo.InvariantCulture)
                + ", and "
                + _sent.Count.ToString(CultureInfo.InvariantCulture)
                + " rounds have resolved. Only a round that has been played has towers to review, and rounds "
                + "are indexed as Sent is, from zero.");
        }
    }
}
