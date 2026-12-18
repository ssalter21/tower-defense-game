using System;
using System.Collections.Generic;
using Sim;

namespace View
{
    public sealed class HexWheelWedge
    {
        private static readonly IReadOnlyList<HexWheelWedge> Nothing = Array.Empty<HexWheelWedge>();

        public HexWheelWedge(
            UnitType type,
            string price,
            bool refused,
            IReadOnlyList<HexWheelWedge> outward,
            bool sent = false,
            bool takeable = true,
            bool capstone = false,
            int gold = 0,
            string hit = null,
            UnitType against = null,
            string fuses = null,
            UnitType joins = null,
            int partnerColumn = -1,
            int partnerRow = -1)
        {
            Type = type ?? throw new ArgumentNullException(nameof(type));
            Word = RosterNames.Of(type);
            Price = price ?? string.Empty;
            Refused = refused;
            Sent = sent;
            Takeable = takeable && !refused;
            Capstone = capstone;
            Outward = outward ?? Nothing;
            Gold = gold;
            Hit = hit ?? string.Empty;
            Against = against;
            Fuses = fuses ?? string.Empty;
            Joins = joins;
            PartnerColumn = partnerColumn;
            PartnerRow = partnerRow;
        }

        private HexWheelWedge()
        {
            Word = string.Empty;
            Price = string.Empty;
            Undesigned = true;
            Capstone = true;
            Outward = Nothing;
        }

        private HexWheelWedge(UnitType type, int refund, bool takeable)
        {
            Type = type ?? throw new ArgumentNullException(nameof(type));
            Word = SellWords.Sell;
            Price = SellWords.Refund(refund);
            Refund = refund;
            Sells = true;
            Takeable = takeable;
            Outward = Nothing;
        }

        public UnitType Type { get; }

        public bool Sells { get; }

        public int Refund { get; }

        public string Word { get; }

        public string Price { get; }

        public bool Refused { get; }

        public bool Undesigned { get; }

        public bool Sent { get; }

        public bool Takeable { get; }

        public bool Capstone { get; }

        public IReadOnlyList<HexWheelWedge> Outward { get; }

        public int Gold { get; }

        public string Hit { get; } = string.Empty;

        public UnitType Against { get; }

        public string Fuses { get; } = string.Empty;

        public UnitType Joins { get; }

        public bool Merges => Joins != null;

        public int PartnerColumn { get; } = -1;

        public int PartnerRow { get; } = -1;

        public static HexWheelWedge Unfilled() => new HexWheelWedge();

        public static HexWheelWedge Selling(UnitType standing, int refund, bool takeable) =>
            new HexWheelWedge(standing, refund, takeable);
    }

    public static class HexWheelChoices
    {
        public static IReadOnlyList<HexWheelWedge> EveryRoot(ComposedRound round)
        {
            var wedges = new List<HexWheelWedge>();

            foreach (UnitType root in Required(round).Palette)
            {
                wedges.Add(new HexWheelWedge(
                    root,
                    RosterNames.Gold(round.PriceOf(root)),
                    !round.CanAfford(root),
                    null,
                    gold: round.PriceOf(root),
                    hit: HitOf(round, root),
                    against: round.Against));
            }

            return wedges;
        }

        public static IReadOnlyList<HexWheelWedge> EveryRoot(ComposedRound round, int column, int row)
        {
            var wedges = new List<HexWheelWedge>();

            foreach (UnitType root in Required(round).Palette)
            {
                wedges.Add(new HexWheelWedge(
                    root,
                    RosterNames.Gold(round.PriceOf(root)),
                    !round.CanAfford(root),
                    null,
                    takeable: round.Allows(BuildAction.Of(ActionKind.Place, root.Id, column, row)),
                    gold: round.PriceOf(root),
                    hit: HitOf(round, root),
                    against: round.Against));
            }

            return wedges;
        }

        public static IReadOnlyList<HexWheelWedge> At(ComposedRound round, int column, int row)
        {
            if (!Opens(round, column, row))
            {
                return Array.Empty<HexWheelWedge>();
            }

            return round.StandingOn(column, row) is null
                ? EveryRoot(round, column, row)
                : Upgrades(round, round.Ladder, column, row);
        }

        public static bool Opens(ComposedRound round, int column, int row)
        {
            HexMap map = Required(round).Map;

            if (column < 0 || row < 0 || column >= map.Width || row >= map.Height)
            {
                return false;
            }

            UnitType standing = round.StandingOn(column, row);

            if (!(standing is null))
            {
                return true;
            }

            foreach (UnitType root in round.Palette)
            {
                if (Footing.Of(map, round.Rules, root, column, row).Possible)
                {
                    return true;
                }
            }

            return false;
        }

        public static IReadOnlyList<HexWheelWedge> AffordableRoots(ComposedRound round)
        {
            var wedges = new List<HexWheelWedge>();

            foreach (UnitType root in Required(round).Palette)
            {
                if (round.CanAfford(root))
                {
                    wedges.Add(new HexWheelWedge(
                        root,
                        RosterNames.Gold(round.PriceOf(root)),
                        false,
                        null,
                        gold: round.PriceOf(root),
                        hit: HitOf(round, root),
                        against: round.Against));
                }
            }

            return wedges;
        }

        public static IReadOnlyList<HexWheelWedge> RootsWithLadders(ComposedRound round, UpgradeLadder ladder, UnitTypeTable types)
        {
            if (ladder is null) throw new ArgumentNullException(nameof(ladder));
            if (types is null) throw new ArgumentNullException(nameof(types));

            var wedges = new List<HexWheelWedge>();

            foreach (UnitType root in Required(round).Palette)
            {
                wedges.Add(new HexWheelWedge(
                    root,
                    RosterNames.Gold(round.PriceOf(root)),
                    !round.CanAfford(root),
                    Climb(round, ladder, types, root),
                    gold: round.PriceOf(root),
                    hit: HitOf(round, root),
                    against: round.Against));
            }

            return wedges;
        }

        public static IReadOnlyList<HexWheelWedge> Upgrades(ComposedRound round, UpgradeLadder ladder, int column, int row)
        {
            if (ladder is null) throw new ArgumentNullException(nameof(ladder));

            var wedges = new List<HexWheelWedge>();
            UnitType standing = Required(round).StandingOn(column, row);

            if (standing is null)
            {
                return wedges;
            }

            bool capstoneOffered = false;

            foreach (UpgradeEdge edge in ladder.Edges)
            {
                if (edge.From != standing.Id)
                {
                    continue;
                }

                UnitType rung = round.TypeOf(edge.To);
                bool capstone = ladder.IsCapstoneEdge(edge.From, edge.To);
                capstoneOffered |= capstone;

                wedges.Add(new HexWheelWedge(
                    rung,
                    capstone ? RosterNames.CapstoneToken() : RosterNames.Gold(round.PriceOf(rung)),
                    capstone ? round.CapstoneTokens < 1 : !round.CanAfford(rung),
                    null,
                    takeable: round.Allows(BuildAction.Of(ActionKind.Upgrade, rung.Id, column, row)),
                    capstone: capstone,
                    gold: round.RefundOn(column, row) + (capstone ? 0 : round.PriceOf(rung)),
                    hit: HitOf(round, rung),
                    against: round.Against,
                    fuses: FusionWords.Of(ladder, round.TypeOf, rung)));
            }

            foreach (BuildAction merge in BuildPhase.MergesOn(round.Board, ladder))
            {
                if (merge.Column != column || merge.Row != row)
                {
                    continue;
                }

                UnitType result = round.TypeOf(merge.TypeId);

                wedges.Add(new HexWheelWedge(
                    result,
                    RosterNames.CapstoneToken(),
                    round.CapstoneTokens < 1,
                    null,
                    takeable: round.Allows(merge),
                    capstone: true,
                    gold: round.RefundOn(column, row) + round.RefundOn(merge.OtherColumn, merge.OtherRow),
                    hit: HitOf(round, result),
                    against: round.Against,
                    joins: round.StandingOn(merge.OtherColumn, merge.OtherRow),
                    partnerColumn: merge.OtherColumn,
                    partnerRow: merge.OtherRow));
            }

            if (!capstoneOffered && CapstoneAbove(ladder, standing.Id))
            {
                wedges.Add(HexWheelWedge.Unfilled());
            }

            wedges.Add(HexWheelWedge.Selling(
                standing,
                round.RefundOn(column, row),
                round.Allows(BuildAction.Of(ActionKind.Sell, standing.Id, column, row))));

            return wedges;
        }

        public static IReadOnlyList<HexWheelWedge> Creeps(ComposedRound round)
        {
            var wedges = new List<HexWheelWedge>();

            for (int index = 0; index < Required(round).Slots.Count; index++)
            {
                wedges.Add(new HexWheelWedge(round.CreepIn(index), RosterNames.Count(round.Slots[index].Count), false, null, sent: true));
            }

            foreach (UnitType creep in round.Sendable(round.Slots.Count))
            {
                wedges.Add(new HexWheelWedge(creep, RosterNames.Gold(round.PriceOf(creep)), false, null));
            }

            return wedges;
        }

        private static IReadOnlyList<HexWheelWedge> Climb(
            ComposedRound round, UpgradeLadder ladder, UnitTypeTable types, UnitType root)
        {
            var rungs = new List<HexWheelWedge>();
            var seen = new HashSet<int> { root.Id };
            int from = root.Id;
            int gold = round.PriceOf(root);

            while (NextEdge(ladder, from, out UpgradeEdge edge) && seen.Add(edge.To))
            {
                UnitType rung = types.ById(edge.To);
                bool capstone = ladder.IsCapstoneEdge(edge.From, edge.To);
                gold += capstone ? 0 : round.PriceOf(rung);

                rungs.Add(new HexWheelWedge(
                    rung,
                    capstone ? RosterNames.CapstoneToken() : RosterNames.Gold(round.PriceOf(rung)),
                    false,
                    null,
                    capstone: capstone,
                    gold: gold,
                    hit: HitOf(round, rung),
                    against: round.Against,
                    fuses: FusionWords.Of(ladder, types.ById, rung)));

                from = edge.To;
            }

            return rungs;
        }

        private static bool CapstoneAbove(UpgradeLadder ladder, int typeId)
        {
            var seen = new HashSet<int> { typeId };
            var frontier = new Queue<int>();
            frontier.Enqueue(typeId);

            while (frontier.Count > 0)
            {
                int from = frontier.Dequeue();

                foreach (UpgradeEdge edge in ladder.Edges)
                {
                    if (edge.From != from)
                    {
                        continue;
                    }

                    if (ladder.IsCapstoneEdge(edge.From, edge.To))
                    {
                        return true;
                    }

                    if (seen.Add(edge.To))
                    {
                        frontier.Enqueue(edge.To);
                    }
                }
            }

            return false;
        }

        private static bool NextEdge(UpgradeLadder ladder, int from, out UpgradeEdge found)
        {
            foreach (UpgradeEdge edge in ladder.Edges)
            {
                if (edge.From == from)
                {
                    found = edge;

                    return true;
                }
            }

            found = default;

            return false;
        }

        public static string HitOf(ComposedRound round, UnitType tower) =>
            BuildFigures.HitOf(Required(round).Rules, tower, round.Against);

        private static ComposedRound Required(ComposedRound round) =>
            round ?? throw new ArgumentNullException(nameof(round));
    }
}
