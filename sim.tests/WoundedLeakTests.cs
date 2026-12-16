using System.Globalization;

namespace Sim.Tests;

public class WoundedLeakTests
{
    private const int Minion = 1;

    private const int Necromancer = 38;

    private const int Vampire = 43;

    private const int CursedVillager = 47;

    private const int Purse = 4000;

    [Theory]
    [InlineData(10, 1550, 1550, 10)]
    [InlineData(10, 775, 1550, 5)]
    [InlineData(15, 50, 100, 8)]
    [InlineData(15, 51, 100, 8)]
    [InlineData(15, 49, 100, 8)]
    [InlineData(21, 1, 2800, 1)]
    [InlineData(1, 1, 1000000, 1)]
    [InlineData(90, 8999, 9000, 90)]
    [InlineData(0, 700, 1550, 0)]
    public void A_leak_costs_its_price_times_the_health_left_over_the_pool_rounded_up(
        int price,
        int health,
        int pool,
        int cost)
    {
        Assert.Equal(cost, LeakedBody.Cost(price, health, pool));
    }

    [Fact]
    public void An_unhurt_leak_costs_exactly_its_price_as_it_always_did()
    {
        Run run = Round(TowerLayout.Nothing, Minion, 20);
        Match match = Attacking(run);

        Assert.Equal(20, match.LeakedBodies.Count);
        Assert.All(match.LeakedBodies, body => Assert.Equal(body.MaxHealth, body.Health));
        Assert.Equal(20 * run.Costs.PriceOf(Purchase.Unit(Minion)), run.Outcome.Rounds[0].LeakCostDealt);
    }

    [Fact]
    public void A_wounded_leak_costs_only_its_remaining_share()
    {
        Run run = Round(TheMatch.Layout(TheMatch.Types()), Minion, 60);
        Match match = Attacking(run);
        int price = run.Costs.PriceOf(Purchase.Unit(Minion));

        Assert.Contains(match.LeakedBodies, body => body.Health < body.MaxHealth);
        Assert.Equal(ByHand(run, match), run.Outcome.Rounds[0].LeakCostDealt);
        Assert.True(
            run.Outcome.Rounds[0].LeakCostDealt < match.LeakedBodies.Count * price,
            "Every Minion that leaked was charged its full price, so a wound bought the defense nothing.");
        Assert.All(match.LeakedBodies, body => Assert.True(body.CostAt(price) >= 1));
    }

    [Fact]
    public void A_shield_is_not_health_so_spending_it_saves_nothing()
    {
        UnitTypeTable types = TheMatch.Types();
        UnitType vampire = types.ById(Vampire);
        Run run = Round(TheMatch.Layout(types), Vampire, 40);
        Match match = run.MatchAt(0, 0, attacking: true);
        var last = new Dictionary<int, CreepSnapshot>();

        while (!match.IsFinished)
        {
            foreach (CreepSnapshot creep in match.PullSnapshot().Creeps)
            {
                last[creep.Id] = creep;
            }

            match.Advance(1);
        }

        int price = run.Costs.PriceOf(Purchase.Unit(Vampire));
        LeakedBody[] shieldOnly = match.LeakedBodies
            .Where(body => body.Health == body.MaxHealth && last[body.Id].Shield < vampire.Shield)
            .ToArray();

        Assert.True(vampire.Shield > 0);
        Assert.NotEmpty(shieldOnly);
        Assert.All(shieldOnly, body => Assert.Equal(price, body.CostAt(price)));
        Assert.All(match.LeakedBodies, body => Assert.Equal(last[body.Id].Hp, body.Health));
        Assert.Equal(ByHand(run, match), run.Outcome.Rounds[0].LeakCostDealt);
    }

    [Fact]
    public void A_body_that_changed_row_is_charged_its_sent_price_over_its_new_pool()
    {
        UnitTypeTable types = TheMatch.Types();
        UnitType villager = types.ById(CursedVillager);
        UnitType werewolf = villager.Becomes!;
        Run run = Round(TheMatch.Layout(types), CursedVillager, 60);
        Match match = Attacking(run);
        int price = run.Costs.PriceOf(Purchase.Unit(CursedVillager));
        LeakedBody[] changed = match.LeakedBodies.Where(body => body.MaxHealth == werewolf.MaxHp).ToArray();

        Assert.NotEqual(villager.MaxHp, werewolf.MaxHp);
        Assert.NotEmpty(changed);
        Assert.Contains(changed, body => body.Health < body.MaxHealth);
        Assert.Equal(
            match.LeakedBodies.Sum(body => Ceiling(price, body.Health, body.MaxHealth)),
            run.Outcome.Rounds[0].LeakCostDealt);
    }

    [Fact]
    public void A_raised_body_is_charged_its_own_rows_price_over_its_own_pool()
    {
        UnitTypeTable types = TheMatch.Types();
        UnitType necromancer = types.ById(Necromancer);
        UnitType raised = necromancer.Raises!;
        Run run = Round(TheMatch.Layout(types), Necromancer, 12);
        Match match = Attacking(run);
        LeakedBody[] bodies = match.LeakedBodies.Where(body => body.Raised).ToArray();

        Assert.NotEmpty(bodies);
        Assert.All(bodies, body => Assert.Equal(raised.MaxHp, body.MaxHealth));
        Assert.Contains(bodies, body => body.Health < body.MaxHealth);

        int sentPrice = run.Costs.PriceOf(Purchase.Unit(Necromancer));
        int raisedPrice = run.Costs.PriceOf(Purchase.Unit(raised.Id));

        Assert.Equal(
            match.LeakedBodies.Sum(body => Ceiling(body.Raised ? raisedPrice : sentPrice, body.Health, body.MaxHealth)),
            run.Outcome.Rounds[0].LeakCostDealt);
    }

    [Fact]
    public void What_a_defender_loses_is_what_the_attacker_dealt()
    {
        var folder = new TheLobby();
        Lobby ann = TheLobby.Player("ann", 1);
        Lobby bob = TheLobby.Player("bob", 2);
        BuildPhase annDecision = folder.Commit(ann);
        BuildPhase bobDecision = folder.Commit(bob);

        Assert.True(ann.Barrier(folder.Files).IsClear);
        Assert.True(bob.Barrier(folder.Files).IsClear);

        RoundReport annReport = ann.Advance(annDecision);
        RoundReport bobReport = bob.Advance(bobDecision);

        Assert.True(annReport.Outcome.LeakCostDealt + bobReport.Outcome.LeakCostDealt > 0);
        Assert.Equal(annReport.Outcome.LeakCostDealt, bobReport.Outcome.LeakCostTaken);
        Assert.Equal(bobReport.Outcome.LeakCostDealt, annReport.Outcome.LeakCostTaken);
        Assert.Equal(ann.Run.Outcome.HealthPoolGold - annReport.Outcome.LeakCostTaken, ann.Run.Health);
    }

    [Fact]
    public void A_round_with_wounded_leaks_resolves_and_replays_to_the_same_numbers()
    {
        Run played = Round(TheMatch.Layout(TheMatch.Types()), Minion, 60);
        Run again = Round(TheMatch.Layout(TheMatch.Types()), Minion, 60);
        Match first = Attacking(played);
        Match second = Attacking(again);

        Assert.Contains(first.LeakedBodies, body => body.Health < body.MaxHealth);
        Assert.Equal(Bodies(first), Bodies(second));
        Assert.Equal(played.Outcome.Rounds, again.Outcome.Rounds);

        Run committed = TheCommands.Fresh();
        IReadOnlyList<RecordCommand> decisions = TheCommands.Decisions(committed);
        CommandStream stream = CommandStream.FromBytes(CommandStream.Of(committed, decisions).ToBytes());
        Run fromStream = TheCommands.Fresh();
        Run direct = TheCommands.Fresh();

        stream.Replay(fromStream);

        foreach (RecordCommand decision in decisions)
        {
            direct.Advance(decision.ToPhase());
        }

        Assert.Equal(direct.Outcome.Rounds, fromStream.Outcome.Rounds);
        Assert.Equal(direct.Health, fromStream.Health);
    }

    private static Run Round(TowerLayout defense, int creep, int count)
    {
        UnitTypeTable types = TheMatch.Types();
        Ruleset rules = Ruleset.Parse(PlantedText.Replace(
            TheRuleset.CommittedText(),
            "purse         100",
            "purse       " + Purse.ToString(CultureInfo.InvariantCulture)));
        var run = new Run(
            TheMatch.Map(),
            rules,
            types,
            TheLadder.Committed(types),
            FieldPool.Of(new[] { RoundOrders.Of(defense, TheRun.FieldWave(types)) }),
            TheRun.Seed,
            waves: 1,
            fieldSize: 1);

        run.Advance(BuildPhase.Of(WaveSlot.Of(creep, count)));

        return run;
    }

    private static Match Attacking(Run run)
    {
        Match match = run.MatchAt(0, 0, attacking: true);

        match.Resolve();

        return match;
    }

    private static int ByHand(Run run, Match match)
    {
        WaveScript wave = run.Sent[0].Wave;
        int cost = 0;

        foreach (LeakedBody body in match.LeakedBodies)
        {
            UnitType sent = wave.Orders[body.OrderIndex].Type;
            UnitType row = body.Raised ? sent.Raises! : sent;

            cost += Ceiling(run.Costs.PriceOf(Purchase.Unit(row.Id)), body.Health, body.MaxHealth);
        }

        return cost;
    }

    private static int Ceiling(int price, int health, int pool) =>
        (int)((((long)price * health) + pool - 1) / pool);

    private static (int, int, bool, int, int)[] Bodies(Match match) => match.LeakedBodies
        .Select(body => (body.Id, body.OrderIndex, body.Raised, body.Health, body.MaxHealth))
        .ToArray();
}
