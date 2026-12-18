using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sim
{
    public sealed class PuzzleRefusedException : SimulationException
    {
        public PuzzleRefusedException(string message)
            : base(message)
        {
        }
    }

    public sealed class PuzzleMade
    {
        internal PuzzleMade(Puzzle puzzle, BuildPhase par, int evaluations, int firstFound)
        {
            Puzzle = puzzle;
            ParAnswer = par;
            Evaluations = evaluations;
            FirstFound = firstFound;
        }

        public Puzzle Puzzle { get; }

        public BuildPhase ParAnswer { get; }

        public int Evaluations { get; }

        public int FirstFound { get; }

        public PuzzleSolution ParSolution => PuzzleSolution.Of(Puzzle, "par", ParAnswer);
    }

    public static class PuzzleMaker
    {
        public const int FirstStep = 1;

        public const int LastStep = 6;

        public const int DailyStep = 3;

        public const int DailyId = 99;

        public const int DailyAttempts = 24;

        public const int HoldFloor = 60;

        public const int HoldCeiling = 3000;

        public const int HoldBudgetStep = 10;

        private const string MakeLabel = "puzzle-make/1";

        private const string DailyLabel = "puzzle-daily/1";

        private const int SearchPurse = 1000000;

        private const int OrderHexes = 8;

        private static readonly int[] HoldWaveGold = { 120, 200, 240, 300, 360, 420 };

        private static readonly int[] HoldCapstones = { 0, 0, 0, 1, 0, 1 };

        private static readonly int[] HoldDelay = { 0, 0, 0, 0, 0, 300 };

        private static readonly int[] BreakDefenseGold = { 120, 160, 220, 300, 380, 460 };

        private static readonly int[] BreakPurse = { 150, 200, 250, 300, 350, 400 };

        private static readonly int[] BreakCapstones = { 0, 0, 0, 1, 1, 2 };

        private static readonly int[] BreakOrders = { 0, 2, 0, 0, 1, 2 };

        private static readonly int[] Delays = { 150, 300, 600, 900, 1200 };

        private static readonly int[] BreakRoster = { 3, 3, 4, 4, 5, 5 };

        private static readonly string[] HoldLabels = { "one-line", "fast-feet", "armour", "token", "orders", "held-back" };

        private static readonly string[] BreakLabels = { "counter", "dodge", "mix", "capstone", "slowed", "fortress" };

        public static string LabelOf(PuzzleKind kind, int step) =>
            (kind == PuzzleKind.Hold ? HoldLabels : BreakLabels)[RequireStep(step) - 1];

        public static PuzzleMade Make(PuzzleContent content, ulong seed, PuzzleKind kind, int step, int id) =>
            Make(content, seed, kind, step, id, LabelOf(kind, step));

        public static PuzzleMade Make(PuzzleContent content, ulong seed, PuzzleKind kind, int step, int id, string label)
        {
            if (content is null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            RequireStep(step);

            var search = new Search(content, seed, kind, step, id, label);

            return kind == PuzzleKind.Hold ? search.Hold() : search.Break();
        }

        public static PuzzleMade Daily(PuzzleContent content, int year, int month, int day)
        {
            long days = DaysFromCivil(year, month, day);
            PuzzleKind kind = (days & 1) == 0 ? PuzzleKind.Hold : PuzzleKind.Break;
            string label = "daily-"
                + year.ToString("0000", CultureInfo.InvariantCulture)
                + "-"
                + month.ToString("00", CultureInfo.InvariantCulture)
                + "-"
                + day.ToString("00", CultureInfo.InvariantCulture);
            var refusals = new List<string>();

            for (int attempt = 0; attempt < DailyAttempts; attempt++)
            {
                ulong seed = Hash64.Start(DailyLabel).Add(days).Add(attempt).Value;

                try
                {
                    return Make(content, seed, kind, DailyStep, DailyId, label);
                }
                catch (PuzzleRefusedException refused)
                {
                    refusals.Add(refused.Message);
                }
            }

            throw new PuzzleRefusedException(
                "No daily puzzle could be made for " + label + " in " + DailyAttempts.ToString(CultureInfo.InvariantCulture)
                + " attempts. The last refusal: " + refusals[refusals.Count - 1]);
        }

        public static long DaysFromCivil(int year, int month, int day)
        {
            if (month < 1 || month > 12 || day < 1 || day > 31 || year < 1 || year > 9999)
            {
                throw new SimulationException(
                    "The date " + year.ToString(CultureInfo.InvariantCulture) + "-" + month.ToString(CultureInfo.InvariantCulture)
                    + "-" + day.ToString(CultureInfo.InvariantCulture) + " is not a calendar date this game has a daily for.");
            }

            long y = month <= 2 ? year - 1 : year;
            long era = y / 400;
            long yearOfEra = y - (era * 400);
            long dayOfYear = ((153 * (month + (month > 2 ? -3 : 9))) + 2) / 5 + day - 1;
            long dayOfEra = (yearOfEra * 365) + (yearOfEra / 4) - (yearOfEra / 100) + dayOfYear;

            return (era * 146097) + dayOfEra - 719468;
        }

        private static int RequireStep(int step)
        {
            if (step < FirstStep || step > LastStep)
            {
                throw new SimulationException(
                    "A puzzle was asked for at step " + step.ToString(CultureInfo.InvariantCulture)
                    + ". Steps run from " + FirstStep.ToString(CultureInfo.InvariantCulture)
                    + " to " + LastStep.ToString(CultureInfo.InvariantCulture) + ", easy to hard.");
            }

            return step;
        }

        private sealed class Search
        {
            private readonly PuzzleContent _content;

            private readonly ulong _seed;

            private readonly PuzzleKind _kind;

            private readonly int _step;

            private readonly int _id;

            private readonly string _label;

            private readonly HexMap _map;

            private readonly ulong _stamp;

            private readonly Pcg32 _dice;

            private readonly UnitType[] _creeps;

            private int _evaluations;

            private int[] _sends = new int[0];

            internal Search(PuzzleContent content, ulong seed, PuzzleKind kind, int step, int id, string label)
            {
                _content = content;
                _seed = seed;
                _kind = kind;
                _step = step;
                _id = id;
                _label = label;
                _map = content.MapFor(seed);
                _stamp = content.StampUnder(_map);
                _dice = new Pcg32(Hash64.Start(MakeLabel).Add(unchecked((long)seed)).Add((int)kind, step).Value);
                _creeps = Sendable(content);
            }

            internal PuzzleMade Hold()
            {
                int index = _step - 1;
                UnitType first = PickCreep(index);
                BuildPhase setup = BuildPhase.Of(SlotOf(first, HoldWaveGold[index] / (HoldDelay[index] > 0 ? 2 : 1)));

                if (HoldDelay[index] > 0)
                {
                    UnitType second = PickOther(first);

                    setup = BuildPhase.Of(
                        SlotOf(first, HoldWaveGold[index] / 2),
                        SlotOf(second, HoldWaveGold[index] / 2)).Delaying(1, HoldDelay[index]);
                }
                else if (_step == 4)
                {
                    UnitType second = PickOther(first);

                    setup = BuildPhase.Of(SlotOf(first, HoldWaveGold[index] / 2), SlotOf(second, HoldWaveGold[index] / 2));
                }

                int capstones = HoldCapstones[index];
                PuzzleRound scratch = Round(setup, SearchPurse, capstones, 0, 0);

                if (Holds(scratch, BuildPhase.Of(), out _))
                {
                    throw Refused("the wave leaks nothing against an empty board, so there is nothing to hold");
                }

                BuildPhase? best = null;
                int bestScore = int.MaxValue;
                int failed = 0;
                int budget = HoldBudgetStep * 2;

                while (budget <= HoldCeiling)
                {
                    if (WallHolds(scratch, budget, capstones, out BuildPhase answer, out int score))
                    {
                        best = answer;
                        bestScore = score;
                        break;
                    }

                    failed = budget;
                    budget *= 2;
                }

                if (best is null)
                {
                    throw Refused("the scripted wall could not hold the wave for " + HoldCeiling.ToString(CultureInfo.InvariantCulture) + " gold, so no solution is known");
                }

                while (budget - failed > HoldBudgetStep)
                {
                    int middle = RoundUp((failed + budget) / 2, HoldBudgetStep);

                    if (middle >= budget)
                    {
                        break;
                    }

                    if (WallHolds(scratch, middle, capstones, out BuildPhase answer, out int score))
                    {
                        budget = middle;

                        if (score < bestScore)
                        {
                            best = answer;
                            bestScore = score;
                        }
                    }
                    else
                    {
                        failed = middle;
                    }
                }

                int firstFound = bestScore;

                (best, bestScore) = Dropped(scratch, best, bestScore);

                if (_step >= 5)
                {
                    (best, bestScore) = Ordered(scratch, best, bestScore, first);
                }

                if (bestScore < HoldFloor)
                {
                    throw Refused("par is " + bestScore.ToString(CultureInfo.InvariantCulture) + " gold, under the floor of " + HoldFloor.ToString(CultureInfo.InvariantCulture) + ", so it is trivially held");
                }

                int bronze = bestScore + Larger(10, RoundUp(bestScore / 4, 5));
                int purse = RoundUp(bestScore * 3 / 2, 10);

                return Finished(setup, purse, capstones, bestScore, bronze, best, firstFound);
            }

            internal PuzzleMade Break()
            {
                int index = _step - 1;
                int purse = BreakPurse[index];
                int tokens = BreakCapstones[index];
                IReadOnlyList<BuildAction> wall = CoverThenUpgradeBot.Decide(
                    _map, _content.Rules, _content.Types, _content.Costs, _content.Ladder,
                    Board.Empty, Purse.Holding(BreakDefenseGold[index] * 2), tokens);

                if (wall.Count == 0)
                {
                    throw Refused("the scripted wall built nothing on this map");
                }

                BuildPhase setup = BuildPhase.Of().With(wall);

                for (int order = 0; order < BreakOrders[index]; order++)
                {
                    setup = setup.Ordering(OrderOnTheRoad(order, BreakOrders[index]));
                }

                UnitType[] roster = Roster(BreakRoster[index]);
                var sends = new List<int>();

                for (int creep = 0; creep < roster.Length; creep++)
                {
                    sends.Add(roster[creep].Id);
                }

                _sends = ModifierTable.Ascending(sends);

                PuzzleRound scratch = Round(setup, purse, 0, 0, 0);
                var singles = new List<(BuildPhase Answer, int Score)>();

                for (int creep = 0; creep < roster.Length; creep++)
                {
                    BuildPhase answer = BuildPhase.Of(SlotOf(roster[creep], purse));

                    if (Dealt(scratch, answer, out int score))
                    {
                        singles.Add((answer, score));
                    }
                }

                if (singles.Count == 0)
                {
                    throw Refused("no creep on the roster can be sent with this purse");
                }

                SortDescending(singles);

                (BuildPhase best, int bestScore) = singles[0];
                int firstFound = bestScore;
                int top = singles.Count < 4 ? singles.Count : 4;

                for (int a = 0; a < top; a++)
                {
                    for (int b = 0; b < top; b++)
                    {
                        if (a == b)
                        {
                            continue;
                        }

                        UnitType one = TypeOf(singles[a].Answer);
                        UnitType other = TypeOf(singles[b].Answer);

                        for (int third = 1; third <= 2; third++)
                        {
                            int share = purse * third / 3;
                            BuildPhase answer = BuildPhase.Of(SlotOf(one, share), SlotOf(other, purse - share));

                            if (Dealt(scratch, answer, out int score) && score > bestScore)
                            {
                                best = answer;
                                bestScore = score;
                            }
                        }
                    }
                }

                bool improved = true;

                while (improved)
                {
                    improved = false;

                    for (int slot = 0; slot < best.Slots.Count; slot++)
                    {
                        for (int delay = 0; delay < Delays.Length; delay++)
                        {
                            if (best.Slots[slot].Delay == Delays[delay])
                            {
                                continue;
                            }

                            BuildPhase answer = best.Delaying(slot, Delays[delay]);

                            if (Dealt(scratch, answer, out int score) && score > bestScore)
                            {
                                best = answer;
                                bestScore = score;
                                improved = true;
                            }
                        }
                    }
                }

                if (bestScore == 0)
                {
                    throw Refused("no wave the search composed got anything through, so no solution is known");
                }

                int bronze = bestScore * 3 / 4;
                int median = singles[singles.Count / 2].Score;

                if (median >= bronze)
                {
                    throw Refused(
                        "half the roster sent alone already deals "
                        + median.ToString(CultureInfo.InvariantCulture)
                        + ", past the bronze line of "
                        + bronze.ToString(CultureInfo.InvariantCulture)
                        + ", so it is trivially broken");
                }

                return Finished(setup, purse, 0, bestScore, bronze, best, firstFound);
            }

            private bool WallHolds(PuzzleRound round, int budget, int capstones, out BuildPhase answer, out int score)
            {
                IReadOnlyList<BuildAction> actions = CoverThenUpgradeBot.Decide(
                    _map, _content.Rules, _content.Types, _content.Costs, _content.Ladder,
                    round.StartingBoard, Purse.Holding(budget * 2), capstones);

                answer = BuildPhase.Of().With(actions);

                return Holds(round, answer, out score);
            }

            private PuzzleMade Finished(BuildPhase setup, int purse, int capstones, int par, int bronze, BuildPhase answer, int firstFound)
            {
                Puzzle puzzle = Puzzle.Of(_id, _label, _kind, _seed, purse, capstones, new int[0], _sends, par, bronze, _stamp, setup);
                PuzzleVerdict proof = puzzle.OpenOn(_content, _map).Judge(answer);

                if (!proof.Solved || proof.Score != par)
                {
                    throw Refused("its par answer scored " + proof.Score.ToString(CultureInfo.InvariantCulture) + " when it was proved, where the search found " + par.ToString(CultureInfo.InvariantCulture));
                }

                bool delayed = false;

                for (int slot = 0; slot < answer.Slots.Count; slot++)
                {
                    delayed |= answer.Slots[slot].Delay > 0;
                }

                if (_kind == PuzzleKind.Hold && _step == 5 && answer.Orders.Count == 0)
                {
                    throw Refused("the orders step's par answer gives no order, so it does not teach one");
                }

                if (_kind == PuzzleKind.Break && _step == 2 && !delayed)
                {
                    throw Refused("the dodge step's par answer holds no slot back, so it does not teach one");
                }

                return new PuzzleMade(puzzle, answer, _evaluations, firstFound);
            }

            private PuzzleRound Round(BuildPhase setup, int purse, int capstones, int par, int bronze) =>
                Puzzle.Of(_id, _label, _kind, _seed, purse, capstones, new int[0], _sends, par, bronze, _stamp, setup).OpenOn(_content, _map);

            private (BuildPhase Answer, int Score) Dropped(PuzzleRound round, BuildPhase best, int bestScore)
            {
                bool improved = true;

                while (improved)
                {
                    improved = false;

                    for (int index = best.Actions.Count - 1; index >= 0 && !improved; index--)
                    {
                        for (int alone = 0; alone < 2 && !improved; alone++)
                        {
                            BuildPhase answer = Without(best, index, alone == 0);

                            if (Holds(round, answer, out int score) && score < bestScore)
                            {
                                best = answer;
                                bestScore = score;
                                improved = true;
                            }
                        }
                    }
                }

                return (best, bestScore);
            }

            private (BuildPhase Answer, int Score) Ordered(PuzzleRound round, BuildPhase best, int bestScore, UnitType walker)
            {
                IReadOnlyList<Hex> route = _map.Route;
                OrderTable orders = _content.Types.Orders;

                for (int given = best.Orders.Count; given < OrderTable.MostARound; given++)
                {
                    BuildPhase found = best;
                    int foundScore = bestScore;

                    for (int type = 0; type < orders.Rows.Count; type++)
                    {
                        for (int candidate = 0; candidate < OrderHexes * 3; candidate++)
                        {
                            int hex = 1 + (candidate / 3);
                            Hex.ToOddRowOffset(route[route.Count * hex / (OrderHexes + 1)], out int column, out int row);
                            int tick = Arrival.TickReaching(_map, walker, round.Opponent.Wave.Orders[0].Count * Match.SpawnIntervalTicks * (candidate % 3) / 2, column, row);

                            if (tick < 0 || tick > OrderTable.LatestTick || !Fits(best, tick))
                            {
                                continue;
                            }

                            BuildPhase answer;

                            try
                            {
                                answer = best.Ordering(TimedOrder.Of(orders.Rows[type].Id, column, row, tick));
                            }
                            catch (SimulationException)
                            {
                                continue;
                            }

                            (BuildPhase dropped, int score) = Dropped(round, answer, int.MaxValue);

                            if (Holds(round, dropped, out score) && score < foundScore)
                            {
                                found = dropped;
                                foundScore = score;
                            }
                        }
                    }

                    if (foundScore >= bestScore)
                    {
                        break;
                    }

                    best = found;
                    bestScore = foundScore;
                }

                return (best, bestScore);
            }

            private static bool Fits(BuildPhase phase, int tick)
            {
                for (int index = 0; index < phase.Orders.Count; index++)
                {
                    if (phase.Orders[index].Tick > tick)
                    {
                        return false;
                    }
                }

                return true;
            }

            private TimedOrder OrderOnTheRoad(int index, int count)
            {
                IReadOnlyList<Hex> route = _map.Route;
                OrderTable orders = _content.Types.Orders;
                OrderType type = orders.Rows[(int)_dice.NextBelow((uint)orders.Rows.Count)];
                Hex.ToOddRowOffset(route[route.Count * (index + 1) / (count + 2)], out int column, out int row);
                UnitType walker = _creeps[(int)_dice.NextBelow((uint)_creeps.Length)];
                int tick = Arrival.TickReaching(_map, walker, 0, column, row);

                return TimedOrder.Of(type.Id, column, row, tick < 0 ? 0 : tick);
            }

            private bool Holds(PuzzleRound round, BuildPhase answer, out int score)
            {
                score = 0;

                try
                {
                    _evaluations++;
                    PuzzleVerdict verdict = round.Judge(answer);
                    score = verdict.Score;

                    return verdict.Solved;
                }
                catch (SimulationException)
                {
                    return false;
                }
            }

            private bool Dealt(PuzzleRound round, BuildPhase answer, out int score)
            {
                score = 0;

                try
                {
                    _evaluations++;
                    score = round.Judge(answer).Score;

                    return true;
                }
                catch (SimulationException)
                {
                    return false;
                }
            }

            private static BuildPhase Without(BuildPhase phase, int dropped, bool alone)
            {
                BuildAction gone = phase.Actions[dropped];
                var kept = new List<BuildAction>();

                for (int index = 0; index < phase.Actions.Count; index++)
                {
                    BuildAction action = phase.Actions[index];
                    bool sameCell = action.Column == gone.Column && action.Row == gone.Row;

                    if (index == dropped || (!alone && index > dropped && sameCell))
                    {
                        continue;
                    }

                    kept.Add(action);
                }

                BuildPhase rebuilt = BuildPhase.Of().With(kept);

                for (int index = 0; index < phase.Orders.Count; index++)
                {
                    rebuilt = rebuilt.Ordering(phase.Orders[index]);
                }

                return rebuilt;
            }

            private UnitType PickCreep(int index)
            {
                var pool = new List<UnitType>();

                for (int creep = 0; creep < _creeps.Length; creep++)
                {
                    UnitType type = _creeps[creep];
                    bool fits = index switch
                    {
                        0 => _content.Costs.PriceOf(Purchase.Unit(type.Id)) <= CheapestPrices(),
                        1 => type.SpeedMilliHexPerTick >= MedianSpeed(),
                        2 => type.Armour >= MedianArmour(),
                        _ => true,
                    };

                    if (fits)
                    {
                        pool.Add(type);
                    }
                }

                return pool[(int)_dice.NextBelow((uint)pool.Count)];
            }

            private UnitType[] Roster(int size)
            {
                var roster = new List<UnitType>();

                while (roster.Count < size && roster.Count < _creeps.Length)
                {
                    UnitType type = _creeps[(int)_dice.NextBelow((uint)_creeps.Length)];

                    if (!roster.Contains(type))
                    {
                        roster.Add(type);
                    }
                }

                return roster.ToArray();
            }

            private UnitType PickOther(UnitType first)
            {
                UnitType other = first;

                while (other.Id == first.Id)
                {
                    other = _creeps[(int)_dice.NextBelow((uint)_creeps.Length)];
                }

                return other;
            }

            private int CheapestPrices()
            {
                var prices = new List<int>();

                for (int index = 0; index < _creeps.Length; index++)
                {
                    InsertAscending(prices, _content.Costs.PriceOf(Purchase.Unit(_creeps[index].Id)));
                }

                return prices[2 < prices.Count ? 2 : prices.Count - 1];
            }

            private int MedianSpeed()
            {
                var speeds = new List<int>();

                for (int index = 0; index < _creeps.Length; index++)
                {
                    InsertAscending(speeds, _creeps[index].SpeedMilliHexPerTick);
                }

                return speeds[speeds.Count / 2];
            }

            private int MedianArmour()
            {
                var armours = new List<int>();

                for (int index = 0; index < _creeps.Length; index++)
                {
                    InsertAscending(armours, _creeps[index].Armour);
                }

                return armours[armours.Count / 2];
            }

            private WaveSlot SlotOf(UnitType type, int gold)
            {
                int price = _content.Costs.PriceOf(Purchase.Unit(type.Id));
                int count = gold / price;

                return WaveSlot.Of(type.Id, count < 1 ? 1 : count > WaveSlot.Largest ? WaveSlot.Largest : count);
            }

            private UnitType TypeOf(BuildPhase answer) => _content.Types.ById(answer.Slots[0].TypeId);

            private PuzzleRefusedException Refused(string why) =>
                new PuzzleRefusedException(
                    "No " + Puzzle.KindWord(_kind) + " puzzle at step " + _step.ToString(CultureInfo.InvariantCulture)
                    + " on seed " + _seed.ToString(CultureInfo.InvariantCulture) + ": " + why + ".");

            private static UnitType[] Sendable(PuzzleContent content)
            {
                var sendable = new List<UnitType>();
                IReadOnlyList<UnitType> types = content.Types.Types;

                for (int index = 0; index < types.Count; index++)
                {
                    if (types[index].Role == UnitRole.Moving && content.Costs.PriceOf(Purchase.Unit(types[index].Id)) > 0)
                    {
                        sendable.Add(types[index]);
                    }
                }

                return sendable.ToArray();
            }

            private static bool Same(IReadOnlyList<BuildAction> one, IReadOnlyList<BuildAction> other)
            {
                if (one.Count != other.Count)
                {
                    return false;
                }

                for (int index = 0; index < one.Count; index++)
                {
                    if (one[index] != other[index])
                    {
                        return false;
                    }
                }

                return true;
            }

            private static void SortDescending(List<(BuildPhase Answer, int Score)> scored)
            {
                for (int index = 1; index < scored.Count; index++)
                {
                    (BuildPhase, int) held = scored[index];
                    int at = index;

                    while (at > 0 && scored[at - 1].Score < held.Item2)
                    {
                        scored[at] = scored[at - 1];
                        at--;
                    }

                    scored[at] = held;
                }
            }

            private static void InsertAscending(List<int> values, int value)
            {
                int at = values.Count;

                while (at > 0 && values[at - 1] > value)
                {
                    at--;
                }

                values.Insert(at, value);
            }

            private static int RoundUp(int value, int step) => (value + step - 1) / step * step;

            private static int Larger(int one, int other) => one > other ? one : other;
        }
    }
}
