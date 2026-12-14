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

        internal LobbyField(int stage, LobbyMember mine, LobbyMember[] others)
        {
            Stage = stage;
            Mine = mine;
            _others = others;
        }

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
                standing.Orders.Defense,
                sending.Orders.Wave,
                Seed(stage, sending.Id, standing.Id));

        public static (int LeakCost, int Bounty) Scored(
            HexMap map,
            Ruleset rules,
            CostTable costs,
            int stage,
            LobbyMember sending,
            LobbyMember standing) =>
            Run.Scored(Match(map, rules, stage, sending, standing), sending.Orders.Wave, costs);

        public static RoundOutcome Averaged(long dealt, long taken, long earned, int opponents) =>
            opponents == 0
                ? new RoundOutcome(0, 0, 0)
                : new RoundOutcome(
                    (int)(dealt / opponents),
                    (int)(taken / opponents),
                    (int)(earned / opponents));
    }
}
