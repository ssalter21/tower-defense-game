namespace Sim.Tests;

public static class TheOrders
{
    public const int Slow = 1;

    public const int Strip = 2;

    public const int Strike = 3;

    public static string CommittedText() => File.ReadAllText(RepoLayout.OrdersFile);

    public static OrderTable Committed() => OrderTable.Parse(CommittedText());

    public static UnitTypeTable Types() => TheMatch.Types().WithOrders(Committed());

    public static UnitTypeTable RunTypes() => TheModifiers.Types().WithOrders(Committed());

    public static Run Fresh(ulong seed = TheRun.Seed, int fieldSize = 2, int waves = Run.DefaultWaves)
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
            deathEndsTheRun: false);
    }

    public static (int Column, int Row) RoadCell(HexMap map, int index)
    {
        Hex.ToOddRowOffset(map.Route[index], out int column, out int row);

        return (column, row);
    }
}
