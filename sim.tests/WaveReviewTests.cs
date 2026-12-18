namespace Sim.Tests;

public class WaveReviewTests
{
    private const int ArcherId = 3;

    private const int MinionId = 1;

    [Fact]
    public void A_match_ends_every_body_it_sent_exactly_once()
    {
        Match match = TheMatch.Fresh();

        match.Resolve();

        for (int order = 0; order < match.Wave.Count; order++)
        {
            Assert.Equal(match.Wave.Orders[order].Count, match.EndedByOrder[order]);
        }
    }

    [Fact]
    public void A_body_that_leaked_went_the_whole_road_and_no_body_went_further()
    {
        Match match = TheMatch.Fresh();

        match.Resolve();

        Assert.True(match.Leaked > 0);

        for (int order = 0; order < match.Wave.Count; order++)
        {
            Assert.True(match.FurthestByOrder[order] <= match.RouteLength);
            Assert.True(match.TravelledByOrder[order].Raw <= match.RouteLength.Raw * match.EndedByOrder[order]);

            if (match.LeakedByOrder[order] > 0)
            {
                Assert.Equal(match.RouteLength, match.FurthestByOrder[order]);
            }
        }
    }

    [Fact]
    public void A_match_unadvanced_has_counted_no_body()
    {
        Match match = TheMatch.Fresh();

        Assert.All(match.EndedByOrder, ended => Assert.Equal(0, ended));
        Assert.All(match.FurthestByOrder, furthest => Assert.Equal(Fix64.Zero, furthest));
        Assert.Equal(match.Wave.Count, match.TravelledByOrder.Count);
    }

    [Fact]
    public void Counting_the_wave_moves_no_hash()
    {
        Match counted = TheMatch.Fresh();
        Match watched = TheMatch.Fresh();

        counted.Resolve();
        TheMatch.Watched(watched, int.MaxValue);

        Assert.Equal(watched.StateHash, counted.StateHash);
        Assert.Equal(TheMatch.FinalTickOfTheCommittedRun, counted.Tick);
        Assert.Equal(TheMatch.LeakedInTheCommittedRun, counted.Leaked);
    }

    [Fact]
    public void A_review_of_the_wave_charges_what_the_round_charged()
    {
        Run run = TheRun.Fresh(waves: 10, fieldSize: 3, deathEndsTheRun: false);
        RoundReport report = run.Advance(TheBuild.Fortifying(run));
        RoundReview review = RoundReview.Of(run, 0);

        Assert.NotEmpty(review.Creeps);
        Assert.Equal(report.Outcome.LeakCostDealt, review.LeakCost / review.Waves);
    }

    [Fact]
    public void A_review_of_the_wave_counts_every_body_sent_against_every_defense()
    {
        Run run = TheRun.Fresh(waves: 10, fieldSize: 2, deathEndsTheRun: false);

        run.Advance(TheBuild.Fortifying(run));

        RoundReview review = RoundReview.Of(run, 0);
        int sent = 0;
        int leaked = 0;

        for (int opponent = 0; opponent < review.Waves; opponent++)
        {
            Match match = run.MatchAt(0, opponent, attacking: true);

            match.Resolve();
            sent += match.Wave.TotalUnits;
            leaked += match.LeakedByOrder.Sum();
        }

        Assert.Equal(sent, review.Creeps.Sum(creep => creep.Sent));
        Assert.Equal(leaked, review.Creeps.Sum(creep => creep.Leaked));
        Assert.Equal(review.Creeps.Count, review.Creeps.Select(creep => creep.Type.Id).Distinct().Count());
        Assert.All(review.Creeps, creep =>
        {
            Assert.InRange(creep.AverageThousandths, 0, creep.FurthestThousandths);
            Assert.InRange(creep.FurthestThousandths, 0, 1000);
        });
    }

    [Fact]
    public void One_shot_against_a_creep_is_the_damage_expression_on_its_armour()
    {
        UnitTypeTable types = TheMatch.Types();
        Ruleset rules = TheRuleset.Committed();
        UnitType archer = types.ById(ArcherId);

        foreach (UnitType creep in types.Types.Where(type => type.SpeedMilliHexPerTick > 0))
        {
            Assert.Equal(
                DamageModel.Dealt(rules, archer.DamageMax, 0, archer.AttackType, creep.ArmourType, creep.Armour),
                DamageModel.OneShot(rules, archer, creep, archer.DamageMax));
        }
    }

    [Fact]
    public void A_tower_with_a_creep_in_reach_fires_once_a_period()
    {
        UnitTypeTable types = TheMatch.Types();
        HexMap map = TheMatch.Map();
        UnitType archer = types.ById(ArcherId);
        PlacedTower first = TheMatch.Layout(types).Towers[0];
        TowerLayout layout = Board.Empty.Place(archer, first.Column, first.Row).Layout();
        var match = new Match(map, TheRuleset.Committed(), layout, TheMatch.Wave(types), TheMatch.Seed);
        var fired = new FiredTicks(match);

        while (!match.IsFinished)
        {
            match.Advance(1, fired);
        }

        int shortest = fired.Ticks.Zip(fired.Ticks.Skip(1), (before, after) => after - before).Min();

        Assert.True(fired.Ticks.Count > 2);
        Assert.Equal(Rates.AttackPeriodTicks(archer), shortest);
    }

    [Fact]
    public void A_creep_crosses_an_empty_board_in_its_crossing_ticks()
    {
        UnitTypeTable types = TheMatch.Types();
        HexMap map = TheMatch.Map();
        WaveScript wave = WaveScript.Parse("order 30 " + MinionId + " 1 0\n", types);
        var match = new Match(map, TheRuleset.Committed(), TowerLayout.Nothing, wave, TheMatch.Seed);
        int appeared = -1;

        while (match.Leaked == 0)
        {
            match.Advance(1);

            if (appeared < 0 && match.PullSnapshot().Creeps.Count > 0)
            {
                appeared = match.Tick;
            }
        }

        Assert.Equal(Rates.CrossingTicks(map, types.ById(MinionId)), match.Tick - appeared);
    }

    private sealed class FiredTicks : IMatchEvents
    {
        private readonly Match _match;

        public FiredTicks(Match match) => _match = match;

        public List<int> Ticks { get; } = new();

        public void TowerFired(int towerId, int targetId) => Ticks.Add(_match.Tick);

        public void CreepDamaged(int creepId, int amount)
        {
        }

        public void CreepDied(int creepId)
        {
        }

        public void CreepLeaked(int creepId)
        {
        }

        public void CreepTransformed(int creepId, int typeId)
        {
        }

        public void CreepRaised(int creepId, int raisedCreepId)
        {
        }

        public void BountyPaid(int creepId, int gold)
        {
        }

        public void ProjectileOrphaned(int projectileId)
        {
        }

        public void CreepOvertook(int creepId, int overtakenCreepId)
        {
        }

        public void BlastLanded(int centreId, int radiusMilliHex, BubblePayload payload)
        {
        }

        public void AuraPulsed(int emitterId, int radiusMilliHex, BubblePayload payload)
        {
        }

        public void OrderFired(int orderId, int column, int row, int tick, int radiusMilliHex)
        {
        }
    }
}
