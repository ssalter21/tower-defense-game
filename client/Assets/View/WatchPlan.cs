using System;
using System.Collections.Generic;
using Sim;

namespace View
{
    public sealed class WatchPlan
    {
        public const int WindowTicks = 10;

        public const float QuietSpeed = 4f;

        public const float FightSpeed = 1f;

        public const float BeatSpeed = 0.25f;

        public const int BeatTicksBefore = 3;

        public const int BeatTicksAfter = 8;

        public const float OctavesPerTick = 0.05f;

        public const float BeatOctavesPerTick = 0.25f;

        public const float FullInterest = 0.5f;

        public const float KillInterest = 0.5f;

        public const float EngagedInterest = 0.25f;

        public const float HoldSeconds = 4f;

        public const float MoveHexes = 3f;

        public const int ShakeTicks = 12;

        public const int PulseTicks = 20;

        public const int KillFlashTicks = 8;

        public const int OrderTicksAfter = Match.TicksPerSecond;

        private readonly long[] _damage;

        private readonly int[] _kills;

        private readonly int[] _leaks;

        private readonly int[] _engaged;

        private readonly float[] _focus;

        private readonly float[] _lead;

        private readonly int[] _leakTicks;

        private readonly int[][] _killTicksByTower;

        private readonly float[] _speeds;

        private readonly float[] _subjects;

        private readonly int[] _orderTicks;

        private readonly float[] _orderPlaces;

        public WatchPlan(
            int finalTick,
            float routeLength,
            int lastKillTick,
            long[] damage,
            int[] kills,
            int[] leaks,
            int[] engaged,
            float[] focus,
            float[] lead,
            int[] leakTicks,
            int[][] killTicksByTower,
            int[] orderTicks = null,
            float[] orderPlaces = null)
        {
            int windows = WindowOf(finalTick) + 1;

            if (damage == null || kills == null || leaks == null || engaged == null || focus == null || lead == null
                || damage.Length != windows || kills.Length != windows || leaks.Length != windows
                || engaged.Length != windows || focus.Length != windows || lead.Length != windows)
            {
                throw new ArgumentException(
                    "A plan of " + finalTick + " ticks has " + windows + " windows of " + WindowTicks
                    + " ticks, and every per-window list has to have exactly that many.");
            }

            FinalTick = finalTick;
            RouteLength = routeLength;
            LastKillTick = lastKillTick;
            _damage = damage;
            _kills = kills;
            _leaks = leaks;
            _engaged = engaged;
            _focus = focus;
            _lead = lead;
            _leakTicks = leakTicks ?? throw new ArgumentNullException(nameof(leakTicks));
            _killTicksByTower = killTicksByTower ?? throw new ArgumentNullException(nameof(killTicksByTower));
            _orderTicks = orderTicks ?? Array.Empty<int>();
            _orderPlaces = orderPlaces ?? new float[_orderTicks.Length];

            if (_orderPlaces.Length != _orderTicks.Length)
            {
                throw new ArgumentException("Every order the plan watches needs one place on the road, or NaN for none.");
            }

            _speeds = Paced();
            _subjects = Cut();
        }

        public int FinalTick { get; }

        public float RouteLength { get; }

        public int LastKillTick { get; }

        public int FirstLeakTick => _leakTicks.Length > 0 ? _leakTicks[0] : -1;

        public int Leaks => _leakTicks.Length;

        public int Windows => _damage.Length;

        public IReadOnlyList<int> LeakTicks => _leakTicks;

        public IReadOnlyList<int> OrderTicks => _orderTicks;

        public bool AroundAnOrder(int tick)
        {
            foreach (int order in _orderTicks)
            {
                if (tick >= order - OrderMarks.CountdownTicks && tick <= order + OrderTicksAfter)
                {
                    return true;
                }
            }

            return false;
        }

        public static int WindowOf(int tick) => Math.Max(0, tick) / WindowTicks;

        public static WatchPlan Of(Match match)
        {
            if (match is null) throw new ArgumentNullException(nameof(match));

            if (match.Tick != 0)
            {
                throw new ArgumentException(
                    "A plan is read off a match from its first tick, and this one has already been advanced.",
                    nameof(match));
            }

            var damage = new List<long>();
            var kills = new List<int>();
            var leaks = new List<int>();
            var engaged = new List<int>();
            var focus = new List<float>();
            var lead = new List<float>();
            var leakTicks = new List<int>();
            int towers = match.Layout.Count;
            var killTicks = new List<int>[towers];

            for (int tower = 0; tower < towers; tower++)
            {
                killTicks[tower] = new List<int>();
            }

            var lastKills = new int[towers];
            var distances = new Dictionary<int, float>();
            long dealt = 0;
            int killed = 0;
            int leaked = 0;
            int lastKill = -1;

            while (!match.IsFinished)
            {
                match.Advance(1);

                int tick = match.Tick;
                int window = WindowOf(tick);

                while (damage.Count <= window)
                {
                    damage.Add(0);
                    kills.Add(0);
                    leaks.Add(0);
                    engaged.Add(0);
                    focus.Add(float.NaN);
                    lead.Add(float.NaN);
                }

                long dealtNow = 0;
                IReadOnlyList<long> byTower = match.DamageByTower;

                for (int tower = 0; tower < byTower.Count; tower++)
                {
                    dealtNow += byTower[tower];
                }

                damage[window] += dealtNow - dealt;
                dealt = dealtNow;

                if (match.Killed > killed)
                {
                    kills[window] += match.Killed - killed;
                    killed = match.Killed;
                    lastKill = tick;
                }

                IReadOnlyList<int> killsByTower = match.KillsByTower;

                for (int tower = 0; tower < killsByTower.Count && tower < towers; tower++)
                {
                    if (killsByTower[tower] > lastKills[tower])
                    {
                        lastKills[tower] = killsByTower[tower];
                        killTicks[tower].Add(tick);
                    }
                }

                for (; leaked < match.Leaked; leaked++)
                {
                    leaks[window]++;
                    leakTicks.Add(tick);
                }

                if (tick % WindowTicks == WindowTicks / 2 || match.IsFinished)
                {
                    Sample(match.PullSnapshot(), distances, out int shooting, out float aimed, out float front);
                    engaged[window] = shooting;
                    focus[window] = aimed;
                    lead[window] = front;
                }
            }

            while (damage.Count <= WindowOf(match.Tick))
            {
                damage.Add(0);
                kills.Add(0);
                leaks.Add(0);
                engaged.Add(0);
                focus.Add(float.NaN);
                lead.Add(float.NaN);
            }

            var orderTicks = new List<int>();
            var orderPlaces = new List<float>();

            foreach (PlacedOrder order in match.Layout.Orders)
            {
                if (order.Tick >= match.Tick)
                {
                    continue;
                }

                int index = Arrival.RouteIndexOf(match.Map, order.Column, order.Row);
                orderTicks.Add(order.Tick);
                orderPlaces.Add(index == Arrival.OffTheRoad ? float.NaN : index);
            }

            var killTicksByTower = new int[towers][];

            for (int tower = 0; tower < towers; tower++)
            {
                killTicksByTower[tower] = killTicks[tower].ToArray();
            }

            return new WatchPlan(
                match.Tick,
                SimUnits.ToFloat(match.RouteLength),
                lastKill,
                damage.ToArray(),
                kills.ToArray(),
                leaks.ToArray(),
                engaged.ToArray(),
                focus.ToArray(),
                lead.ToArray(),
                leakTicks.ToArray(),
                killTicksByTower,
                orderTicks.ToArray(),
                orderPlaces.ToArray());
        }

        private static void Sample(
            Snapshot snapshot,
            Dictionary<int, float> distances,
            out int shooting,
            out float aimed,
            out float front)
        {
            distances.Clear();
            front = float.NaN;

            foreach (CreepSnapshot creep in snapshot.Creeps)
            {
                float distance = SimUnits.ToFloat(creep.DistanceAlongPath);
                distances[creep.Id] = distance;

                if (float.IsNaN(front) || distance > front)
                {
                    front = distance;
                }
            }

            shooting = 0;
            float sum = 0f;

            foreach (TowerSnapshot tower in snapshot.Towers)
            {
                if (distances.TryGetValue(tower.TargetId, out float distance))
                {
                    shooting++;
                    sum += distance;
                }
            }

            aimed = shooting > 0 ? sum / shooting : float.NaN;
        }

        public long DamageIn(int window) => _damage[window];

        public int KillsIn(int window) => _kills[window];

        public int LeaksIn(int window) => _leaks[window];

        public int EngagedIn(int window) => _engaged[window];

        public float FocusIn(int window) => _focus[window];

        public float LeadIn(int window) => _lead[window];

        public float Interest(int window)
        {
            long peak = 1;

            for (int index = 0; index < _damage.Length; index++)
            {
                peak = Math.Max(peak, _damage[index]);
            }

            return InterestOf(window, peak);
        }

        private float InterestOf(int window, long peak)
        {
            float interest = (float)_damage[window] / peak;

            if (_kills[window] > 0) interest = Math.Max(interest, KillInterest);
            if (_engaged[window] > 0) interest = Math.Max(interest, EngagedInterest);
            if (_leaks[window] > 0) interest = 1f;

            return Math.Min(1f, interest);
        }

        public float SpeedAt(int tick) =>
            _speeds.Length == 0 ? FightSpeed : _speeds[Math.Max(0, Math.Min(tick, _speeds.Length - 1))];

        public bool HasSubjectAt(int tick) => !float.IsNaN(SubjectAt(tick));

        public float SubjectAt(int tick) =>
            _subjects.Length == 0 ? float.NaN : _subjects[Math.Min(WindowOf(tick), _subjects.Length - 1)];

        public int LeakedBy(int tick)
        {
            int count = 0;

            while (count < _leakTicks.Length && _leakTicks[count] <= tick)
            {
                count++;
            }

            return count;
        }

        public float TicksSinceLeak(int tick, float alpha)
        {
            int leaked = LeakedBy(tick);

            return leaked == 0 ? float.PositiveInfinity : tick - _leakTicks[leaked - 1] + alpha;
        }

        public float ShakeAt(int tick, float alpha)
        {
            float age = TicksSinceLeak(tick, alpha);

            if (age >= ShakeTicks)
            {
                return 0f;
            }

            float left = 1f - (age / ShakeTicks);

            return left * left;
        }

        public float PulseAt(int tick, float alpha)
        {
            float age = TicksSinceLeak(tick, alpha);

            return age >= PulseTicks ? 0f : 1f - (age / PulseTicks);
        }

        public bool KilledRecently(int tower, int tick)
        {
            if (tower < 0 || tower >= _killTicksByTower.Length)
            {
                return false;
            }

            foreach (int kill in _killTicksByTower[tower])
            {
                if (kill <= tick && tick - kill < KillFlashTicks)
                {
                    return true;
                }
            }

            return false;
        }

        public float RealSecondsBetween(int fromTick, int toTick)
        {
            float seconds = 0f;

            for (int tick = Math.Max(0, fromTick); tick < toTick; tick++)
            {
                seconds += 1f / (Match.TicksPerSecond * SpeedAt(tick));
            }

            return seconds;
        }

        private float[] Paced()
        {
            int ticks = FinalTick + 1;
            var target = new float[ticks];
            long peak = 1;

            for (int index = 0; index < _damage.Length; index++)
            {
                peak = Math.Max(peak, _damage[index]);
            }

            float quiet = (float)Math.Log(QuietSpeed, 2.0);
            float fight = (float)Math.Log(FightSpeed, 2.0);

            for (int tick = 0; tick < ticks; tick++)
            {
                int window = WindowOf(tick);
                float interest = window < _damage.Length ? InterestOf(window, peak) : 0f;
                float share = AroundAnOrder(tick) ? 1f : Math.Min(1f, interest / FullInterest);

                target[tick] = quiet + ((fight - quiet) * share);
            }

            Envelope(target, OctavesPerTick);

            var beat = new float[ticks];

            for (int tick = 0; tick < ticks; tick++)
            {
                beat[tick] = float.PositiveInfinity;
            }

            Beat(beat, FirstLeakTick);
            Beat(beat, LastKillTick);
            Envelope(beat, BeatOctavesPerTick);

            var speeds = new float[ticks];

            for (int tick = 0; tick < ticks; tick++)
            {
                speeds[tick] = (float)Math.Pow(2.0, Math.Min(target[tick], beat[tick]));
            }

            return speeds;
        }

        private bool OrderPlaceIn(int window, out float place)
        {
            int start = window * WindowTicks;
            int end = start + WindowTicks - 1;

            for (int index = 0; index < _orderTicks.Length; index++)
            {
                int from = _orderTicks[index] - OrderMarks.CountdownTicks;
                int to = _orderTicks[index] + OrderTicksAfter;

                if (end >= from && start <= to && !float.IsNaN(_orderPlaces[index]))
                {
                    place = _orderPlaces[index];

                    return true;
                }
            }

            place = float.NaN;

            return false;
        }

        private static void Beat(float[] beat, int tick)
        {
            if (tick < 0)
            {
                return;
            }

            float slow = (float)Math.Log(BeatSpeed, 2.0);
            int last = beat.Length - 1;
            int from = Math.Max(0, Math.Min(tick - BeatTicksBefore, last - BeatTicksBefore - BeatTicksAfter));

            for (int at = from; at <= Math.Min(last, from + BeatTicksBefore + BeatTicksAfter); at++)
            {
                beat[at] = slow;
            }
        }

        private static void Envelope(float[] values, float rate)
        {
            for (int tick = 1; tick < values.Length; tick++)
            {
                values[tick] = Math.Min(values[tick], values[tick - 1] + rate);
            }

            for (int tick = values.Length - 2; tick >= 0; tick--)
            {
                values[tick] = Math.Min(values[tick], values[tick + 1] + rate);
            }
        }

        private float[] Cut()
        {
            var subjects = new float[_damage.Length];
            float current = float.NaN;
            float held = 0f;
            float quiet = 0f;
            int lastKillWindow = LastKillTick < 0 ? -1 : WindowOf(LastKillTick);

            for (int window = 0; window < subjects.Length; window++)
            {
                int start = window * WindowTicks;
                float seconds = RealSecondsBetween(start, Math.Min(start + WindowTicks, FinalTick + 1));
                float candidate = _focus[window];

                held += seconds;

                if (_leaks[window] > 0 || (window + 1 < _leaks.Length && _leaks[window + 1] > 0))
                {
                    current = RouteLength;
                    held = 0f;
                    quiet = 0f;
                }
                else if (OrderPlaceIn(window, out float place))
                {
                    current = place;
                    held = 0f;
                    quiet = 0f;
                }
                else if (window == lastKillWindow)
                {
                    current = float.IsNaN(candidate) ? (float.IsNaN(_lead[window]) ? current : _lead[window]) : candidate;
                    held = 0f;
                    quiet = 0f;
                }
                else if (!float.IsNaN(candidate))
                {
                    quiet = 0f;

                    if (float.IsNaN(current) || (held >= HoldSeconds && Math.Abs(candidate - current) > MoveHexes))
                    {
                        current = candidate;
                        held = 0f;
                    }
                }
                else
                {
                    quiet += seconds;

                    if (!float.IsNaN(current) && held >= HoldSeconds && quiet >= HoldSeconds)
                    {
                        current = float.NaN;
                        held = 0f;
                    }
                }

                subjects[window] = current;
            }

            return subjects;
        }
    }
}
