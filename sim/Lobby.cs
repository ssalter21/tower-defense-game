using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sim
{
    public sealed class Lobby
    {
        public const int SmallestLobby = 2;

        private readonly List<LobbyField> _cleared = new List<LobbyField>();

        private readonly List<SortedDictionary<string, RoundOutcome>> _outcomes =
            new List<SortedDictionary<string, RoundOutcome>>();

        public Lobby(Run run, string playerName, int smallest = SmallestLobby)
        {
            Run = run ?? throw new ArgumentNullException(nameof(run));
            Me = LobbyNaming.RequireIdentity(playerName ?? throw new ArgumentNullException(nameof(playerName)));

            if (smallest < SmallestLobby)
            {
                throw new SimulationException(
                    "A lobby was told to start with "
                    + smallest.ToString(CultureInfo.InvariantCulture)
                    + " players. A lobby round is fought against everybody else present, so a lobby that "
                    + "starts with fewer than "
                    + SmallestLobby.ToString(CultureInfo.InvariantCulture)
                    + " would start a round against nobody.");
            }

            Smallest = smallest;
        }

        public Run Run { get; }

        public string Me { get; }

        public int Smallest { get; }

        public int Stage => Run.Round + 1;

        public int Cleared => _cleared.Count;

        public LobbyRound Round(BuildPhase phase, int mapHandle = GhostRecord.NoMapHandle)
        {
            RoundOrders orders = Run.Compose(phase);
            int stage = Stage;

            return new LobbyRound(
                Me, stage, RecordedRun.Round(orders, stage, Run.Map, Run.Types, mapHandle, halvesMayBeEmpty: true));
        }

        public RoundForecast Forecast(BuildPhase phase, int mapHandle = GhostRecord.NoMapHandle)
        {
            if (phase is null)
            {
                throw new ArgumentNullException(nameof(phase));
            }

            IReadOnlyList<LobbyMember> others = FieldAt(Run.Round).Others;
            RoundOrders orders = Run.Compose(phase);
            StorableRound round = RecordedRun.Round(orders, Stage, Run.Map, Run.Types, mapHandle, halvesMayBeEmpty: true);

            if (!round.IsStorable)
            {
                var against = new RoundOrders[others.Count];

                for (int index = 0; index < against.Length; index++)
                {
                    against[index] = others[index].Orders;
                }

                return Run.Forecast(phase, against);
            }

            return Run.LobbyForecast(new LobbyMember(Me, RecordId.Of(round.Bytes), orders, mapHandle), others, Stage);
        }

        public LobbyBarrier Barrier(IReadOnlyList<LobbyFile> files) => Barrier(Stage, files);

        public LobbyBarrier Barrier(int stage, IReadOnlyList<LobbyFile> files)
        {
            if (files is null)
            {
                throw new ArgumentNullException(nameof(files));
            }

            RequireReachable(stage);

            if (stage <= Cleared)
            {
                return LobbyBarrier.Clear(_cleared[stage - 1]);
            }

            SortedDictionary<string, SortedDictionary<int, LobbyFile>> folder = Filed(files);
            List<string> expected = Expected(stage, folder);
            var waiting = new List<string>();
            var unreadable = new List<string>();
            var members = new SortedDictionary<string, LobbyMember>(StringComparer.Ordinal);

            for (int index = 0; index < expected.Count; index++)
            {
                string player = expected[index];
                string? refusal = Read(player, stage, folder, out LobbyMember? member);

                if (member is object)
                {
                    members.Add(player, member);
                    continue;
                }

                waiting.Add(player);

                if (refusal is object)
                {
                    unreadable.Add(refusal);
                }
            }

            int more = stage == RoundRecord.FirstStage && expected.Count < Smallest ? Smallest - expected.Count : 0;

            if (waiting.Count > 0 || more > 0)
            {
                return LobbyBarrier.Waiting(stage, waiting, more, unreadable);
            }

            var others = new List<LobbyMember>();

            for (int index = 0; index < expected.Count; index++)
            {
                if (!string.Equals(expected[index], Me, StringComparison.Ordinal))
                {
                    others.Add(members[expected[index]]);
                }
            }

            var field = new LobbyField(stage, members[Me], others.ToArray(), Run);

            _cleared.Add(field);

            return LobbyBarrier.Clear(field);
        }

        public LobbyField FieldAt(int stage)
        {
            RequireCleared(stage);

            return _cleared[stage - 1];
        }

        public int MatchesResolved
        {
            get
            {
                int resolved = 0;

                for (int index = 0; index < _cleared.Count; index++)
                {
                    resolved += _cleared[index].Pairings.Resolved;
                }

                return resolved;
            }
        }

        public int MatchesToResolve
        {
            get
            {
                int owed = 0;

                for (int index = 0; index < _cleared.Count; index++)
                {
                    owed += _cleared[index].Pairings.Owed;
                }

                return owed;
            }
        }

        public bool IsSettled => MatchesResolved == MatchesToResolve;

        public bool Settle(int ticks)
        {
            if (ticks < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(ticks),
                    "A lobby settles forwards: a budget of "
                    + ticks.ToString(CultureInfo.InvariantCulture)
                    + " ticks is less than none, and none is already a call that does nothing.");
            }

            int left = ticks;

            for (int index = 0; index < _cleared.Count; index++)
            {
                if (!_cleared[index].Pairings.Settle(ref left))
                {
                    return false;
                }
            }

            return true;
        }

        public RoundReport Advance(BuildPhase phase) => Run.Advance(phase, FieldAt(Stage));

        public LobbyScore Score() => Score(Run.Round);

        public LobbyScore Score(int stage)
        {
            RequireCleared(stage);

            LobbyField field = _cleared[stage - 1];
            SortedDictionary<string, RoundOutcome> round = OutcomesAt(stage);
            List<string> present = Sorted(round.Keys);
            List<string> everyone = EveryoneThrough(stage);
            var dealt = new int[present.Count];
            var taken = new int[present.Count];

            for (int index = 0; index < present.Count; index++)
            {
                dealt[index] = round[present[index]].LeakCostDealt;
                taken[index] = round[present[index]].LeakCostTaken;
            }

            var runDealt = new int[everyone.Count];
            var runTaken = new int[everyone.Count];
            var health = new int[everyone.Count];

            for (int index = 0; index < everyone.Count; index++)
            {
                RunOutcome outcome = OutcomeThrough(everyone[index], stage);

                runDealt[index] = outcome.LeakCostDealt;
                runTaken[index] = outcome.LeakCostTaken;
                health[index] = outcome.HealthRemaining;
            }

            return new LobbyScore(
                field.Stage,
                Me,
                new[]
                {
                    LobbyMetric.Of(LobbyMetric.LeakCostDealt, false, present, dealt, Me),
                    LobbyMetric.Of(LobbyMetric.LeakCostTaken, true, present, taken, Me),
                },
                new[]
                {
                    LobbyMetric.Of(LobbyMetric.LeakCostDealt, false, everyone, runDealt, Me),
                    LobbyMetric.Of(LobbyMetric.LeakCostTaken, true, everyone, runTaken, Me),
                    LobbyMetric.Of(LobbyMetric.HealthRemaining, false, everyone, health, Me),
                });
        }

        public RunOutcome OutcomeThrough(string player, int stage)
        {
            RequireCleared(stage);

            var rounds = new List<RoundOutcome>();

            for (int at = RoundRecord.FirstStage; at <= stage; at++)
            {
                if (OutcomesAt(at).TryGetValue(player, out RoundOutcome outcome))
                {
                    rounds.Add(outcome);
                }
            }

            return RunOutcome.Of(Run.Rules.HealthPoolGold, rounds, Run.Waves, Run.DeathEndsTheRun);
        }

        private static SortedDictionary<string, SortedDictionary<int, LobbyFile>> Filed(IReadOnlyList<LobbyFile> files)
        {
            var folder = new SortedDictionary<string, SortedDictionary<int, LobbyFile>>(StringComparer.Ordinal);

            for (int index = 0; index < files.Count; index++)
            {
                LobbyFile? file = files[index];

                if (file is null || !LobbyNaming.TryParse(file.Name, out string player, out int stage))
                {
                    continue;
                }

                if (!folder.TryGetValue(player, out SortedDictionary<int, LobbyFile>? stages))
                {
                    stages = new SortedDictionary<int, LobbyFile>();
                    folder.Add(player, stages);
                }

                if (!stages.ContainsKey(stage))
                {
                    stages.Add(stage, file);
                }
            }

            return folder;
        }

        private List<string> Expected(int stage, SortedDictionary<string, SortedDictionary<int, LobbyFile>> folder)
        {
            var expected = new List<string>();

            if (stage == RoundRecord.FirstStage)
            {
                foreach (KeyValuePair<string, SortedDictionary<int, LobbyFile>> player in folder)
                {
                    if (player.Value.ContainsKey(RoundRecord.FirstStage))
                    {
                        expected.Add(player.Key);
                    }
                }
            }
            else
            {
                foreach (LobbyMember member in _cleared[stage - 2].Everyone)
                {
                    bool mine = string.Equals(member.Player, Me, StringComparison.Ordinal);
                    bool present = folder.TryGetValue(member.Player, out SortedDictionary<int, LobbyFile>? stages)
                        && stages.ContainsKey(RoundRecord.FirstStage);

                    if ((mine || present) && OutcomeThrough(member.Player, stage - 1).Ending == RunEnding.Unfinished)
                    {
                        expected.Add(member.Player);
                    }
                    else if (mine)
                    {
                        throw new SimulationException(
                            Me
                            + "'s run ended at stage "
                            + (stage - 1).ToString(CultureInfo.InvariantCulture)
                            + ", and the barrier was asked about stage "
                            + stage.ToString(CultureInfo.InvariantCulture)
                            + ". A run that is over plays no more rounds, so there is nothing for it to wait "
                            + "for.");
                    }
                }
            }

            if (!expected.Contains(Me))
            {
                expected.Add(Me);
            }

            return Sorted(expected);
        }

        private string? Read(
            string player,
            int stage,
            SortedDictionary<string, SortedDictionary<int, LobbyFile>> folder,
            out LobbyMember? member)
        {
            member = null;

            if (!folder.TryGetValue(player, out SortedDictionary<int, LobbyFile>? stages)
                || !stages.TryGetValue(stage, out LobbyFile? file))
            {
                return null;
            }

            if (file.Bytes is null)
            {
                return file.Name + " is in the folder and could not be opened yet.";
            }

            string? refusal;
            RoundRecord? record;
            RoundOrders? orders;

            try
            {
                refusal = StoredRounds.Read(
                    file.Name, file.Bytes, Run.Map, Run.Types, halvesMayBeEmpty: true, out record, out orders);
            }
            catch (SimulationException fault)
            {
                return file.Name + ": " + fault.Message;
            }

            if (refusal is object || record is null || orders is null)
            {
                return refusal ?? file.Name + " did not read.";
            }

            if (record.Stage != stage)
            {
                return file.Name
                    + " is named for stage "
                    + stage.ToString(CultureInfo.InvariantCulture)
                    + " and holds a round of stage "
                    + record.Stage.ToString(CultureInfo.InvariantCulture)
                    + ".";
            }

            member = new LobbyMember(player, RecordId.Of(file.Bytes), orders, record.MapHandle);

            return null;
        }

        private SortedDictionary<string, RoundOutcome> OutcomesAt(int stage)
        {
            while (_outcomes.Count < stage)
            {
                _outcomes.Add(Resolved(_cleared[_outcomes.Count]));
            }

            return _outcomes[stage - 1];
        }

        private SortedDictionary<string, RoundOutcome> Resolved(LobbyField field)
        {
            List<LobbyMember> everyone = field.Everyone;
            var outcomes = new SortedDictionary<string, RoundOutcome>(StringComparer.Ordinal);
            var scored = new (int LeakCost, int Bounty)[everyone.Count, everyone.Count];

            for (int sending = 0; sending < everyone.Count; sending++)
            {
                for (int standing = 0; standing < everyone.Count; standing++)
                {
                    if (sending != standing)
                    {
                        scored[sending, standing] = field.Pairings.Scored(sending, standing);
                    }
                }
            }

            for (int index = 0; index < everyone.Count; index++)
            {
                long dealt = 0;
                long taken = 0;
                long earned = 0;

                for (int other = 0; other < everyone.Count; other++)
                {
                    if (other == index)
                    {
                        continue;
                    }

                    dealt += scored[index, other].LeakCost;
                    taken += scored[other, index].LeakCost;
                    earned += scored[other, index].Bounty;
                }

                outcomes.Add(
                    everyone[index].Player,
                    LobbyPairing.Averaged(dealt, taken, earned, everyone.Count - 1));
            }

            return outcomes;
        }

        private List<string> EveryoneThrough(int stage)
        {
            var everyone = new List<string>();

            for (int at = 0; at < stage; at++)
            {
                foreach (LobbyMember member in _cleared[at].Everyone)
                {
                    if (!everyone.Contains(member.Player))
                    {
                        everyone.Add(member.Player);
                    }
                }
            }

            return Sorted(everyone);
        }

        private static List<string> Sorted(IEnumerable<string> players)
        {
            var sorted = new List<string>();

            foreach (string player in players)
            {
                int at = sorted.Count;

                while (at > 0 && string.CompareOrdinal(sorted[at - 1], player) > 0)
                {
                    at--;
                }

                sorted.Insert(at, player);
            }

            return sorted;
        }

        private void RequireReachable(int stage)
        {
            if (stage < RoundRecord.FirstStage || stage > Cleared + 1)
            {
                throw new SimulationException(
                    "The lobby's barrier was asked about stage "
                    + stage.ToString(CultureInfo.InvariantCulture)
                    + " with "
                    + Cleared.ToString(CultureInfo.InvariantCulture)
                    + " stages cleared. A barrier clears one stage after another, so the next one it can "
                    + "be asked about is stage "
                    + (Cleared + 1).ToString(CultureInfo.InvariantCulture)
                    + ".");
            }

            if (Run.Waves != Purse.RoundCapLifted && stage > Run.Waves)
            {
                throw new SimulationException(
                    "The lobby's barrier was asked about stage "
                    + stage.ToString(CultureInfo.InvariantCulture)
                    + " of a run of "
                    + Run.Waves.ToString(CultureInfo.InvariantCulture)
                    + " waves. There is no round past the last wave to wait for.");
            }
        }

        private void RequireCleared(int stage)
        {
            if (stage >= RoundRecord.FirstStage && stage <= Cleared)
            {
                return;
            }

            throw new SimulationException(
                "The lobby was asked about stage "
                + stage.ToString(CultureInfo.InvariantCulture)
                + ", and "
                + Cleared.ToString(CultureInfo.InvariantCulture)
                + " stages have cleared the barrier. Who a stage was fought against is fixed when its "
                + "barrier clears, so a stage that has not cleared has no field and no score yet.");
        }
    }
}
