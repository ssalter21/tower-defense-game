namespace Sim.Tests;

public static class TheModifiers
{
    public const int PierceDamage = 1;

    public const int MagicRange = 2;

    public const int ImpactSpeed = 3;

    public const int ArmouredHealth = 4;

    public const int SwiftSpeed = 5;

    public const int LeakBonus = 6;

    public const int Forecast = 7;

    public static string CommittedText() => File.ReadAllText(RepoLayout.ModifiersFile);

    public static ModifierTable Committed() => ModifierTable.Parse(CommittedText());

    public static UnitTypeTable Types() => TheMatch.Types().WithModifiers(Committed());

    public static Run Fresh(ulong seed, int fieldSize = 2, int waves = Run.DefaultWaves, bool deathEndsTheRun = false)
    {
        UnitTypeTable types = Types();

        return new Run(
            TheMatch.Map(),
            TheRuleset.Committed(),
            types,
            TheLadder.Committed(types),
            TheRun.Pool(types),
            seed,
            waves,
            fieldSize,
            deathEndsTheRun);
    }

    public static ulong SeedOffering(int round, int modifierId)
    {
        ModifierTable modifiers = Committed();

        for (ulong seed = 1; ; seed++)
        {
            if (modifiers.OfferAt(seed, round).Contains(modifierId))
            {
                return seed;
            }
        }
    }
}
