using System.Collections.Generic;
using System.Globalization;

namespace Sim
{
    public sealed partial class Run
    {
        private static readonly int[] NothingSpent = new int[0];

        private readonly List<int[]> _spentByPlacement = new List<int[]>();

        private readonly List<int[]> _capstonesByPlacement = new List<int[]>();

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
            TowerLayout defense = _sent[round].Defense;
            var damage = new long[defense.Count];
            var kills = new int[defense.Count];
            var effects = new int[defense.Count];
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
            }

            Board board = _boards[round];
            int[] spent = _spentByPlacement[round];
            int[] capstones = _capstonesByPlacement[round];
            var towers = new TowerTally[defense.Count];

            for (int tower = 0; tower < defense.Count; tower++)
            {
                PlacedTower placed = defense.Towers[tower];
                int placement = PlacementOn(board, placed.Column, placed.Row);

                towers[tower] = new TowerTally(
                    placement,
                    placed.Type,
                    placed.Column,
                    placed.Row,
                    placement > 0 && placement <= spent.Length ? spent[placement - 1] : 0,
                    placement > 0 && placement <= capstones.Length ? capstones[placement - 1] : 0,
                    damage[tower],
                    kills[tower],
                    effects[tower]);
            }

            return new RoundReview(round, opponents, leaked, killed, towers, CreepTallies(round, opponents));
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

        private (int[] Gold, int[] Capstones) SpentAfter(BuildPhase phase)
        {
            int[] before = _spentByPlacement.Count == 0 ? NothingSpent : _spentByPlacement[_spentByPlacement.Count - 1];
            int[] capstonesBefore = _capstonesByPlacement.Count == 0
                ? NothingSpent
                : _capstonesByPlacement[_capstonesByPlacement.Count - 1];
            IReadOnlyList<Placement> standing = Board.Placements;
            var columns = new List<int>();
            var rows = new List<int>();
            var types = new List<int>();
            var spent = new List<int>();
            var capstones = new List<int>();

            for (int index = 0; index < standing.Count; index++)
            {
                columns.Add(standing[index].Column);
                rows.Add(standing[index].Row);
                types.Add(standing[index].Type.Id);
                spent.Add(index < before.Length ? before[index] : 0);
                capstones.Add(index < capstonesBefore.Length ? capstonesBefore[index] : 0);
            }

            IReadOnlyList<BuildAction> actions = phase.Actions;

            for (int index = 0; index < actions.Count; index++)
            {
                BuildAction action = actions[index];
                int price = Costs.PriceOf(Purchase.Unit(action.TypeId), 1);

                if (action.Kind == ActionKind.Place)
                {
                    columns.Add(action.Column);
                    rows.Add(action.Row);
                    types.Add(action.TypeId);
                    spent.Add(price);
                    capstones.Add(0);

                    continue;
                }

                for (int at = 0; at < columns.Count; at++)
                {
                    if (columns[at] != action.Column || rows[at] != action.Row)
                    {
                        continue;
                    }

                    if (Ladder.IsCapstoneEdge(types[at], action.TypeId))
                    {
                        capstones[at]++;
                    }
                    else
                    {
                        spent[at] += price;
                    }

                    types[at] = action.TypeId;

                    break;
                }
            }

            return (spent.ToArray(), capstones.ToArray());
        }

        private static int PlacementOn(Board board, int column, int row)
        {
            IReadOnlyList<Placement> placements = board.Placements;

            for (int index = 0; index < placements.Count; index++)
            {
                if (placements[index].Column == column && placements[index].Row == row)
                {
                    return placements[index].Id;
                }
            }

            return 0;
        }
    }
}
