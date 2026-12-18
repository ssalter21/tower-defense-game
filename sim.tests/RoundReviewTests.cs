namespace Sim.Tests;

public class RoundReviewTests
{
    private const int FirstCapstoneRound = 3;

    private const int ArcherId = 3;

    private const int RangerId = 14;

    private const int OverwatchId = 31;

    private const int TokenColumn = 0;

    private const int TokenRow = 0;

    [Fact]
    public void A_match_credits_its_towers_exactly_the_health_its_creeps_lost()
    {
        UnitTypeTable types = TheMatch.Types();
        Match match = TheMatch.Fresh();
        long lost = HealthLost(match, types);

        Assert.True(lost > 0);
        Assert.Equal(lost, match.DamageByTower.Sum());
        Assert.Equal(match.Killed, match.KillsByTower.Sum());
    }

    [Fact]
    public void A_tower_that_never_fires_scores_zero()
    {
        UnitTypeTable types = TheMatch.Types();
        HexMap map = TheMatch.Map();
        TowerLayout committed = TheMatch.Layout(types);
        UnitType shooter = committed.Towers[0].Type;

        (Match match, int idle) = WithAnIdleTower(map, types, committed, shooter);
        var fired = new FiredLog();

        match.Resolve(fired);

        Assert.DoesNotContain(idle + 1, fired.Towers);
        Assert.Equal(0L, match.DamageByTower[idle]);
        Assert.Equal(0, match.KillsByTower[idle]);
        Assert.Equal(0, match.EffectsByTower[idle]);
        Assert.True(match.DamageByTower.Sum() > 0);
    }

    [Fact]
    public void An_aura_that_quickens_a_neighbour_is_credited_and_one_alone_is_not()
    {
        UnitTypeTable types = TheMatch.Types();
        HexMap map = TheMatch.Map();
        TowerLayout committed = TheMatch.Layout(types);
        UnitType paladin = types.Types.First(type => type.Label == "paladin");
        PlacedTower first = committed.Towers[0];

        Assert.Equal(BubblePayload.Cooldown, paladin.Bubble.Payload);

        Match alone = WithPaladin(map, types, committed, paladin, out int lonely, neighbour: null);

        Assert.DoesNotContain(committed.Towers, tower => tower.Hex != first.Hex && tower.Hex.DistanceTo(first.Hex) <= 2);
        Assert.Equal(0, alone.EffectsByTower[lonely]);

        for (int row = 0; row < map.Height; row++)
        {
            for (int column = 0; column < map.Width; column++)
            {
                Match beside;
                int at;

                try
                {
                    beside = WithPaladin(map, types, committed, paladin, out at, neighbour: (column, row));
                }
                catch (SimulationException)
                {
                    continue;
                }
                catch (ContentException)
                {
                    continue;
                }

                if (beside.Layout.Towers.Count(tower => tower.Hex.DistanceTo(first.Hex) == 1) == 0)
                {
                    continue;
                }

                Assert.True(beside.EffectsByTower[at] > 0);

                return;
            }
        }

        throw new InvalidOperationException("No cell beside the first committed tower takes a tower.");
    }

    private static Match WithPaladin(
        HexMap map,
        UnitTypeTable types,
        TowerLayout committed,
        UnitType paladin,
        out int at,
        (int Column, int Row)? neighbour)
    {
        Board board = Board.Empty;
        PlacedTower first = committed.Towers[0];

        for (int index = 0; index < committed.Count; index++)
        {
            PlacedTower tower = committed.Towers[index];

            board = board.Place(index == 0 ? paladin : tower.Type, tower.Column, tower.Row);
        }

        if (neighbour is (int column, int row))
        {
            if (!board.IsFree(column, row))
            {
                throw new SimulationException("taken");
            }

            board = board.Place(committed.Towers[1].Type, column, row);
        }

        TowerLayout layout = board.Layout();

        if (neighbour is (int c, int r)
            && layout.Towers.First(tower => tower.Column == c && tower.Row == r).Hex.DistanceTo(first.Hex) != 1)
        {
            throw new SimulationException("not beside");
        }

        var match = new Match(map, TheRuleset.Committed(), layout, TheMatch.Wave(types), TheMatch.Seed);

        at = Enumerable.Range(0, layout.Count).First(index => layout.Towers[index].Hex == first.Hex);
        match.Resolve();

        return match;
    }

    [Fact]
    public void A_match_unadvanced_has_credited_nobody()
    {
        Match match = TheMatch.Fresh();

        Assert.All(match.DamageByTower, damage => Assert.Equal(0L, damage));
        Assert.All(match.KillsByTower, kills => Assert.Equal(0, kills));
        Assert.Equal(match.Layout.Count, match.DamageByTower.Count);
    }

    [Fact]
    public void The_same_match_twice_credits_the_same_towers_the_same_amounts()
    {
        Match first = TheMatch.Fresh();
        Match second = TheMatch.Fresh();

        first.Resolve();
        second.Resolve();

        Assert.Equal(first.DamageByTower, second.DamageByTower);
        Assert.Equal(first.KillsByTower, second.KillsByTower);
        Assert.Equal(first.EffectsByTower, second.EffectsByTower);
        Assert.Equal(first.StateHash, second.StateHash);
    }

    [Fact]
    public void Counting_the_towers_moves_no_hash()
    {
        Match counted = TheMatch.Fresh();
        Match watched = TheMatch.Fresh();

        counted.Resolve();
        TheMatch.Watched(watched, int.MaxValue);

        Assert.Equal(watched.StateHash, counted.StateHash);
    }

    [Fact]
    public void A_review_adds_up_every_wave_the_defense_stood_against()
    {
        Run run = Fortified(rounds: 3, fieldSize: 3);
        int round = run.Round - 1;
        RoundReview review = RoundReview.Of(run, round);

        long damage = 0;
        int kills = 0;
        int leaked = 0;
        int killed = 0;

        for (int opponent = 0; opponent < review.Waves; opponent++)
        {
            Match match = run.MatchAt(round, opponent, attacking: false);

            match.Resolve();
            damage += match.DamageByTower.Sum();
            kills += match.KillsByTower.Sum();
            leaked += match.Leaked;
            killed += match.Killed;
        }

        Assert.Equal(3, review.Waves);
        Assert.Equal(run.Sent[round].Defense.Count, review.Towers.Count);
        Assert.Equal(damage, review.Damage);
        Assert.Equal(kills, review.Towers.Sum(tower => tower.Kills));
        Assert.Equal(leaked, review.Leaked);
        Assert.Equal(killed, review.Killed);
        Assert.True(review.Damage > 0);
    }

    [Fact]
    public void A_review_is_the_same_however_often_it_is_asked_for()
    {
        Run run = Fortified(rounds: 2, fieldSize: 2);
        RoundReview first = RoundReview.Of(run, 1);
        RoundReview second = RoundReview.Of(run, 1);

        Assert.Equal(first.Towers.Select(tower => tower.Damage), second.Towers.Select(tower => tower.Damage));
        Assert.Equal(first.Towers.Select(tower => tower.Kills), second.Towers.Select(tower => tower.Kills));
        Assert.Equal(first.Leaked, second.Leaked);
    }

    [Fact]
    public void A_review_is_worked_out_once_and_kept()
    {
        Run run = Fortified(rounds: 2, fieldSize: 2);

        Assert.Same(RoundReview.Of(run, 1), RoundReview.Of(run, 1));
        Assert.NotSame(RoundReview.Of(run, 0), RoundReview.Of(run, 1));
    }

    [Fact]
    public void A_review_moves_nothing_the_run_holds()
    {
        Run reviewed = Fortified(rounds: 2, fieldSize: 2);
        Run untouched = Fortified(rounds: 2, fieldSize: 2);

        RoundReview.Of(reviewed, 0);
        RoundReview.Of(reviewed, 1);
        reviewed.Advance(TheBuild.Fortifying(reviewed));
        untouched.Advance(TheBuild.Fortifying(untouched));

        Assert.Equal(untouched.Outcome.ToString(), reviewed.Outcome.ToString());
        Assert.Equal(untouched.Purse.Gold, reviewed.Purse.Gold);
    }

    [Fact]
    public void A_tower_is_charged_every_gold_rung_it_climbed_and_no_gold_for_a_capstone()
    {
        Run run = TheRun.Fresh(waves: 10, fieldSize: 1, deathEndsTheRun: false);

        while (run.Round < FirstCapstoneRound - 1)
        {
            run.Advance(TheBuild.BuyingNothing(run));
        }

        run.Advance(TheBuild.BuyingNothing(run)
            .With(BuildAction.Of(ActionKind.Place, ArcherId, TokenColumn, TokenRow))
            .With(BuildAction.Of(ActionKind.Upgrade, RangerId, TokenColumn, TokenRow))
            .With(BuildAction.Of(ActionKind.Upgrade, OverwatchId, TokenColumn, TokenRow)));

        TowerTally tower = Assert.Single(RoundReview.Of(run, run.Round - 1).Towers);

        Assert.Equal(OverwatchId, tower.Type.Id);
        Assert.Equal(1, tower.Placement);
        Assert.Equal(
            run.Costs.PriceOf(Purchase.Unit(ArcherId)) + run.Costs.PriceOf(Purchase.Unit(RangerId)),
            tower.GoldSpent);
        Assert.Equal(1, tower.CapstonesSpent);
    }

    [Fact]
    public void A_tower_built_in_an_earlier_round_keeps_what_was_spent_on_it()
    {
        Run run = Fortified(rounds: 3, fieldSize: 1);

        for (int round = 0; round < run.Round; round++)
        {
            RoundReview review = RoundReview.Of(run, round);

            foreach (TowerTally tower in review.Towers)
            {
                Assert.Equal(run.Costs.PriceOf(Purchase.Unit(tower.Type.Id)), tower.GoldSpent);
            }
        }

        Assert.True(RoundReview.Of(run, run.Round - 1).Towers.Count > 0);
    }

    [Fact]
    public void A_round_that_has_not_been_played_has_no_review()
    {
        Run run = TheRun.Fresh(waves: 3, fieldSize: 1);

        Assert.Throws<SimulationException>(() => RoundReview.Of(run, 0));
        Assert.Throws<SimulationException>(() => RoundReview.Of(run, -1));
    }

    private static Run Fortified(int rounds, int fieldSize)
    {
        Run run = TheRun.Fresh(waves: 10, fieldSize: fieldSize, deathEndsTheRun: false);

        for (int round = 0; round < rounds; round++)
        {
            run.Advance(TheBuild.Fortifying(run));
        }

        return run;
    }

    private static long HealthLost(Match match, UnitTypeTable types)
    {
        var seen = new Dictionary<int, (int TypeId, int Hp)>();
        long lost = 0;

        while (!match.IsFinished)
        {
            match.Advance(1);

            foreach (CreepSnapshot creep in match.PullSnapshot().Creeps)
            {
                int before = seen.TryGetValue(creep.Id, out (int TypeId, int Hp) last) && last.TypeId == creep.TypeId
                    ? last.Hp
                    : types.ById(creep.TypeId).MaxHp;

                if (creep.Hp < before)
                {
                    lost += before - creep.Hp;
                }

                seen[creep.Id] = (creep.TypeId, creep.Hp);
            }
        }

        return lost;
    }

    private static (Match Match, int Idle) WithAnIdleTower(
        HexMap map,
        UnitTypeTable types,
        TowerLayout committed,
        UnitType shooter)
    {
        for (int row = 0; row < map.Height; row++)
        {
            for (int column = 0; column < map.Width; column++)
            {
                Board board = Board.Empty;
                bool taken = false;

                foreach (PlacedTower tower in committed.Towers)
                {
                    board = board.Place(tower.Type, tower.Column, tower.Row);
                    taken = taken || (tower.Column == column && tower.Row == row);
                }

                if (taken)
                {
                    continue;
                }

                TowerLayout alone = Board.Empty.Place(shooter, column, row).Layout();

                if (TowerCoverage.For(map, TheRuleset.Committed(), alone).IntervalCount(0) > 0)
                {
                    continue;
                }

                TowerLayout layout = board.Place(shooter, column, row).Layout();
                Match match;

                try
                {
                    match = new Match(map, TheRuleset.Committed(), layout, TheMatch.Wave(types), TheMatch.Seed);
                }
                catch (SimulationException)
                {
                    continue;
                }
                catch (ContentException)
                {
                    continue;
                }

                for (int index = 0; index < layout.Count; index++)
                {
                    if (layout.Towers[index].Column == column && layout.Towers[index].Row == row)
                    {
                        return (match, index);
                    }
                }
            }
        }

        throw new InvalidOperationException("The committed map has no cell a tower could stand on and reach nothing from.");
    }

    private sealed class FiredLog : IMatchEvents
    {
        public HashSet<int> Towers { get; } = new();

        public void TowerFired(int towerId, int targetId) => Towers.Add(towerId);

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
