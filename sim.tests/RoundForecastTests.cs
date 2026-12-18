namespace Sim.Tests;

public class RoundForecastTests
{
    private const int Archer = 3;

    private const int Minion = 1;

    [Fact]
    public void A_forecast_of_a_solo_round_is_the_round_that_is_then_played_and_moves_nothing()
    {
        Run run = TheModifiers.Fresh(TheModifiers.SeedOffering(2, TheModifiers.Forecast), fieldSize: 3);

        run.Advance(BuildPhase.Of(WaveSlot.Of(Minion, 2)).With(BuildAction.Of(ActionKind.Place, Archer, 0, 0)));

        BuildPhase phase = BuildPhase.Of(WaveSlot.Of(Minion, 3)).Picking(TheModifiers.Forecast);

        int gold = run.Purse.Gold;
        int health = run.Health;

        RoundForecast forecast = run.Forecast(phase);

        Assert.Equal(1, run.Round);
        Assert.Equal(gold, run.Purse.Gold);
        Assert.Equal(health, run.Health);
        Assert.Empty(run.Picks);
        Assert.Equal(2, forecast.Round);
        Assert.Equal(3, forecast.Pairings.Count);

        RoundReport played = run.Advance(phase);

        Assert.Equal(played.Outcome.LeakCostTaken, forecast.Outcome.LeakCostTaken);
        Assert.Equal(played.Outcome.LeakCostDealt, forecast.Outcome.LeakCostDealt);
        Assert.Equal(played.Outcome.BountyEarned, forecast.Outcome.BountyEarned);
        Assert.Equal(
            RoundReview.Of(run, 1).Creeps.Sum(creep => creep.Leaked),
            forecast.Pairings.Sum(pairing => pairing.YourLeaked));
        Assert.Equal(
            forecast.Outcome.LeakCostTaken,
            forecast.Pairings.Sum(pairing => pairing.LeakCostTaken) / forecast.Pairings.Count);
    }

    [Fact]
    public void A_forecast_against_a_named_field_plays_each_of_it_and_refuses_an_empty_one()
    {
        Run run = TheModifiers.Fresh(TheRun.Seed);
        RoundOrders[] field = { TheRun.Orders(run.Types), TheRun.Orders(run.Types) };

        RoundForecast forecast = run.Forecast(BuildPhase.Of(WaveSlot.Of(Minion, 1)), field);

        Assert.Equal(2, forecast.Pairings.Count);
        Assert.Equal(0, run.Round);
        Assert.Throws<SimulationException>(() => run.Forecast(BuildPhase.Of(), new RoundOrders[0]));
    }

    [Fact]
    public void A_forecast_refuses_a_phase_the_round_would_refuse()
    {
        Run run = TheModifiers.Fresh(TheRun.Seed);

        Assert.Throws<SimulationException>(() => run.Forecast(BuildPhase.Of().Picking(TheModifiers.Forecast)));
    }
}
