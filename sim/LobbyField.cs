using System;
using System.Collections.Generic;

namespace Sim
{
    public sealed class LobbyFile
    {
        public LobbyFile(string name, byte[]? bytes)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Bytes = bytes;
        }

        public string Name { get; }

        public byte[]? Bytes { get; }
    }

    public sealed class LobbyMember
    {
        internal LobbyMember(string player, Hash64 id, RoundOrders orders, int mapHandle)
        {
            Player = player;
            Id = id;
            Orders = orders;
            MapHandle = mapHandle;
        }

        public string Player { get; }

        public Hash64 Id { get; }

        public RoundOrders Orders { get; }

        public int MapHandle { get; }
    }

    public sealed class LobbyField
    {
        private readonly LobbyMember[] _others;

        internal LobbyField(int stage, LobbyMember mine, LobbyMember[] others, Run run)
        {
            Stage = stage;
            Mine = mine;
            _others = others;
            Pairings = new LobbyPairings(run.Map, run.Rules, run.Costs, stage, Everyone);
        }

        internal LobbyPairings Pairings { get; }

        public int Stage { get; }

        public LobbyMember Mine { get; }

        public IReadOnlyList<LobbyMember> Others => _others;

        public int Size => _others.Length;

        internal List<LobbyMember> Everyone
        {
            get
            {
                var everyone = new List<LobbyMember> { Mine };

                everyone.AddRange(_others);

                return everyone;
            }
        }
    }

    internal sealed class LobbyPairings
    {
        private readonly HexMap _map;

        private readonly Ruleset _rules;

        private readonly CostTable _costs;

        private readonly int _stage;

        private readonly LobbyMember[] _everyone;

        private readonly (int LeakCost, int Bounty)[,] _scored;

        private readonly bool[,] _settled;

        private readonly Match?[,] _running;

        internal LobbyPairings(HexMap map, Ruleset rules, CostTable costs, int stage, List<LobbyMember> everyone)
        {
            _map = map;
            _rules = rules;
            _costs = costs;
            _stage = stage;
            _everyone = everyone.ToArray();
            _scored = new (int LeakCost, int Bounty)[_everyone.Length, _everyone.Length];
            _settled = new bool[_everyone.Length, _everyone.Length];
            _running = new Match?[_everyone.Length, _everyone.Length];
            Owed = _everyone.Length * (_everyone.Length - 1);
        }

        public int Owed { get; }

        public int Resolved { get; private set; }

        public bool IsSettled => Resolved == Owed;

        public (int LeakCost, int Bounty) Scored(int sending, int standing)
        {
            Settle(sending, standing, int.MaxValue, out _);

            return _scored[sending, standing];
        }

        public bool Settle(ref int ticks)
        {
            for (int sending = 0; sending < _everyone.Length; sending++)
            {
                for (int standing = 0; standing < _everyone.Length; standing++)
                {
                    if (sending == standing)
                    {
                        continue;
                    }

                    bool settled = Settle(sending, standing, ticks, out int ran);

                    ticks -= ran;

                    if (!settled)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private bool Settle(int sending, int standing, int ticks, out int ran)
        {
            ran = 0;

            if (_settled[sending, standing])
            {
                return true;
            }

            Match match = _running[sending, standing]
                ?? LobbyPairing.Match(_map, _rules, _stage, _everyone[sending], _everyone[standing]);

            ran = match.Advance(ticks);

            if (!match.IsFinished)
            {
                _running[sending, standing] = match;

                return false;
            }

            _scored[sending, standing] = Run.Scored(match, _everyone[sending].Orders.Wave, _costs);
            _settled[sending, standing] = true;
            _running[sending, standing] = null;
            Resolved++;

            return true;
        }
    }

    internal static class LobbyPairing
    {
        private const string MatchLabel = "lobby-match/1";

        public static ulong Seed(int stage, Hash64 wave, Hash64 wall) =>
            Hash64.Start(MatchLabel)
                .Add(stage)
                .Add(unchecked((long)wave.Value))
                .Add(unchecked((long)wall.Value))
                .Value;

        public static Match Match(
            HexMap map,
            Ruleset rules,
            int stage,
            LobbyMember sending,
            LobbyMember standing) =>
            new Match(
                map,
                rules,
                standing.Orders.FieldedDefense,
                sending.Orders.FieldedWave,
                Seed(stage, sending.Id, standing.Id));

        public static RoundOutcome Averaged(long dealt, long taken, long earned, int opponents) =>
            opponents == 0
                ? new RoundOutcome(0, 0, 0)
                : new RoundOutcome(
                    (int)(dealt / opponents),
                    (int)(taken / opponents),
                    (int)(earned / opponents));
    }
}
