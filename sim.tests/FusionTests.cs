namespace Sim.Tests;

public sealed class FusionTests
{
    private const int Soldier = 11;

    private const int Sergeant = 15;

    private const int Druid = 28;

    private const int Elder = 29;

    private const int Archer = 3;

    private const int Ranger = 14;

    private const int Cleric = 23;

    private const int Bishop = 24;

    private const int Paladin = 20;

    private const int Templar = 21;

    private const int Engineer = 35;

    private const int Artificer = 36;

    private const int Snare = 50;

    private const int Volley = 51;

    private const int SignalFlare = 52;

    private static readonly (int First, int Second, int Result)[] TheThreeFusions =
    {
        (Ranger, Bishop, Volley),
        (Sergeant, Elder, Snare),
        (Templar, Artificer, SignalFlare),
    };

    private static readonly (int Root, int Middle, int Column, int Row)[] TheSixParents =
    {
        (Archer, Ranger, 5, 2),
        (Cleric, Bishop, 6, 2),
        (Soldier, Sergeant, 3, 3),
        (Druid, Elder, 4, 3),
        (Paladin, Templar, 1, 2),
        (Engineer, Artificer, 2, 2),
    };

    [Fact]
    public void The_committed_ladder_names_three_fusions_one_for_each_pairing_of_attack_types()
    {
        UnitTypeTable types = TheMatch.Types();
        UpgradeLadder ladder = TheLadder.Committed(types);

        Assert.Equal(
            TheThreeFusions,
            ladder.Merges.Select(merge => (merge.First, merge.Second, merge.Result)).ToArray());

        var pairings = new HashSet<(AttackType, AttackType)>();

        foreach ((int first, int second, int result) in TheThreeFusions)
        {
            AttackType one = types.ById(first).AttackType;
            AttackType other = types.ById(second).AttackType;

            Assert.NotEqual(one, other);
            Assert.True(pairings.Add(one < other ? (one, other) : (other, one)));
            Assert.Contains(types.ById(result).AttackType, new[] { one, other });
        }

        Assert.Equal(3, pairings.Count);
        Assert.Equal(
            new[] { AttackType.Magic, AttackType.Pierce, AttackType.Impact },
            TheThreeFusions.Select(fusion => types.ById(fusion.Result).AttackType).ToArray());
    }

    [Fact]
    public void Every_fusion_joins_two_middle_rungs_and_is_neither_placed_nor_upgraded_into()
    {
        UnitTypeTable types = TheMatch.Types();
        UpgradeLadder ladder = TheLadder.Committed(types);

        foreach ((int first, int second, int result) in TheThreeFusions)
        {
            foreach (int parent in new[] { first, second })
            {
                Assert.Contains(ladder.Edges, edge => edge.To == parent && edge.Price == EdgePrice.Gold);
                Assert.Contains(ladder.Edges, edge => edge.From == parent && edge.Price == EdgePrice.CapstoneToken);
            }

            Assert.Equal(UnitRole.Placed, types.ById(result).Role);
            Assert.True(ladder.IsResultOfAMerge(result));
            Assert.False(ladder.IsTargetOfAnEdge(result));
            Assert.DoesNotContain(ladder.Edges, edge => edge.From == result);
        }
    }

    [Fact]
    public void Every_fusion_does_what_neither_of_its_parents_does()
    {
        UnitTypeTable types = TheMatch.Types();

        UnitType snare = types.ById(Snare);

        Assert.Equal(BubbleOrigin.Target, snare.Bubble.Origin);
        Assert.Equal(BubblePayload.Speed, snare.Bubble.Payload);
        Assert.Equal(1500, snare.Bubble.RadiusMilliHex);
        Assert.Equal(-25, snare.Bubble.Magnitude);
        Assert.All(
            new[] { Sergeant, Elder },
            parent => Assert.True(types.ById(parent).Bubble.ReachesOnlyItsCentre));

        UnitType mark = types.ById(Volley);

        Assert.Equal(3, mark.Targets);
        Assert.Equal(BubblePayload.Armour, mark.Bubble.Payload);
        Assert.Equal(-20, mark.Bubble.Magnitude);
        Assert.Equal(types.ById(Ranger).RangeMilliHex, mark.RangeMilliHex);
        Assert.All(new[] { Ranger, Bishop }, parent => Assert.Equal(1, types.ById(parent).Targets));

        UnitType flare = types.ById(SignalFlare);

        Assert.Equal(BubbleOrigin.Target, flare.Bubble.Origin);
        Assert.Equal(BubbleAffects.Friend, flare.Bubble.Affects);
        Assert.Equal(BubblePayload.Cooldown, flare.Bubble.Payload);
        Assert.Equal(-25, flare.Bubble.Magnitude);
        Assert.Equal(BubbleOrigin.Self, types.ById(Templar).Bubble.Origin);
        Assert.False(types.ById(Artificer).Bubble.Present);
    }

    [Fact]
    public void Every_fusion_costs_about_what_its_two_parents_cost_together()
    {
        UnitTypeTable types = TheMatch.Types();
        CostTable costs = CostTable.From(TheRuleset.Committed(), types);

        foreach ((int first, int second, int result) in TheThreeFusions)
        {
            int parents = costs.PriceOf(Purchase.Unit(first)) + costs.PriceOf(Purchase.Unit(second));

            Assert.InRange(costs.PriceOf(Purchase.Unit(result)), parents, parents + 1);
        }
    }

    [Fact]
    public void A_run_that_merges_each_pair_fires_all_three_fusions_and_sells_one_for_everything_it_cost()
    {
        Run run = Fresh();

        run.Advance(BuildPhase.Of());
        run.Advance(BuildPhase.Of());

        BuildPhase roots = BuildPhase.Of();
        BuildPhase middles = BuildPhase.Of();

        foreach ((int root, int middle, int column, int row) in TheSixParents)
        {
            roots = roots.With(BuildAction.Of(ActionKind.Place, root, column, row));
            middles = middles.With(BuildAction.Of(ActionKind.Upgrade, middle, column, row));
        }

        run.Advance(roots);
        run.Advance(middles);

        for (int round = 5; round <= 8; round++)
        {
            run.Advance(BuildPhase.Of());
        }

        Assert.Equal(3, run.CapstoneTokens);

        IReadOnlyList<BuildAction> offered = BuildPhase.MergesOn(run.Board, run.Ladder);
        BuildPhase merging = BuildPhase.Of();
        var paid = new Dictionary<int, int>();

        for (int pair = 0; pair < TheSixParents.Length; pair += 2)
        {
            (_, int first, int column, int row) = TheSixParents[pair];
            (_, int second, int otherColumn, int otherRow) = TheSixParents[pair + 1];
            int result = TheThreeFusions.Single(fusion => fusion.First == Math.Min(first, second)
                && fusion.Second == Math.Max(first, second)).Result;

            Assert.Contains(
                offered,
                option => option.TypeId == result
                    && option.Column == column
                    && option.Row == row
                    && option.OtherColumn == otherColumn
                    && option.OtherRow == otherRow);

            paid[result] = run.Board.PlacementOn(column, row).GetValueOrDefault().Gold
                + run.Board.PlacementOn(otherColumn, otherRow).GetValueOrDefault().Gold;
            merging = merging.With(BuildAction.Merge(result, column, row, otherColumn, otherRow));
        }

        RoundReport merged = run.Advance(merging);

        Assert.Equal(3, merged.Build.CapstoneTokensSpent);
        Assert.Equal(0, run.CapstoneTokens);

        for (int pair = 0; pair < TheSixParents.Length; pair += 2)
        {
            (_, _, int column, int row) = TheSixParents[pair];
            (_, _, int otherColumn, int otherRow) = TheSixParents[pair + 1];

            Assert.Null(run.Board.TypeOn(otherColumn, otherRow));
            Assert.True(run.Board.TypeOn(column, row)!.Id >= Snare);
        }

        RoundReview review = RoundReview.Of(run, run.Round - 1);

        Assert.Equal(3, review.Towers.Count);

        foreach (TowerTally tower in review.Towers)
        {
            Assert.Equal(paid[tower.Type.Id], tower.GoldSpent);
            Assert.Equal(1, tower.CapstonesSpent);
            Assert.True(tower.Damage > 0, tower.Type.Label + " dealt no damage in the round it was merged.");
        }

        Assert.All(
            review.Towers.Where(tower => tower.Type.Id != SignalFlare),
            tower => Assert.True(tower.Effects > 0, tower.Type.Label + " landed no slow or strip."));

        Assert.Equal(6, RoundReview.Of(run, run.Round - 2).Towers.Count);

        (_, _, int soldColumn, int soldRow) = TheSixParents[2];
        int held = run.Purse.Gold;
        RoundReport sold = run.Advance(
            BuildPhase.Of().With(BuildAction.Of(ActionKind.Sell, Snare, soldColumn, soldRow)));

        Assert.Equal(-1, sold.Build.CapstoneTokensSpent);
        Assert.Equal(held + paid[Snare], sold.Build.Purse.Gold);
        Assert.Null(run.Board.TypeOn(soldColumn, soldRow));
    }

    [Fact]
    public void A_signal_flare_hastens_a_tower_standing_near_where_its_shell_lands()
    {
        UnitTypeTable types = TheRun.UnkillableTypes();
        HexMap map = TheMatch.Map();
        WaveScript wave = TheMatch.Wave(types);
        (int column, int row) = (4, 3);
        (int flareColumn, int flareRow) = NearestFreeCellAfter(map, column, row);

        int alone = ShotsByTheFirstTower(map, types, wave, $"tower 3 {column} {row}\n");
        int beside = ShotsByTheFirstTower(
            map, types, wave, $"tower 3 {column} {row}\ntower {SignalFlare} {flareColumn} {flareRow}\n");

        Assert.True(alone > 0, "The archer never fired.");
        Assert.True(
            beside > alone,
            $"The archer fired {beside} times beside a signal flare and {alone} times alone.");
    }

    private static int ShotsByTheFirstTower(HexMap map, UnitTypeTable types, WaveScript wave, string defense)
    {
        var match = new Match(map, TheRuleset.Committed(), TowerLayout.Parse(defense, types), wave, TheMatch.Seed);
        var log = new TheMatch.EventLog();

        match.Resolve(log);

        int shots = 0;

        for (int index = 0; index < log.Count; index++)
        {
            if (log.Kinds[index] == "fired" && log.Subjects[index] == 1)
            {
                shots++;
            }
        }

        return shots;
    }

    private static (int Column, int Row) NearestFreeCellAfter(HexMap map, int column, int row)
    {
        Hex centre = Hex.FromOddRowOffset(column, row);

        for (int distance = 1; distance < 4; distance++)
        {
            for (int other = 0; other < map.Height; other++)
            {
                for (int across = 0; across < map.Width; across++)
                {
                    if ((other > row || (other == row && across > column))
                        && map.IsBuildable(across, other)
                        && Hex.FromOddRowOffset(across, other).DistanceTo(centre) == distance)
                    {
                        return (across, other);
                    }
                }
            }
        }

        throw new InvalidOperationException("No free cell near the archer.");
    }

    private static Run Fresh()
    {
        UnitTypeTable types = TheMatch.Types();

        return new Run(
            TheMatch.Map(),
            TheRuleset.Committed(),
            types,
            TheLadder.Committed(types),
            TheRun.Pool(types),
            TheRun.Seed,
            waves: 10,
            fieldSize: 2,
            deathEndsTheRun: false);
    }
}
