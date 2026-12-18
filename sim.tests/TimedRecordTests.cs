namespace Sim.Tests;

public class TimedRecordTests
{
    private const int Stage = 4;

    private static readonly TimedOrder Early = TimedOrder.Of(2, 5, 3, 90);

    private static readonly TimedOrder Late = TimedOrder.Of(1, -4, 7, 400);

    [Fact]
    public void A_command_carrying_a_merge_a_pick_an_order_and_a_delay_round_trips_through_the_current_version()
    {
        Run run = TheCommands.Fresh();
        IReadOnlyList<RecordCommand> commands = EveryShape(run);
        byte[] bytes = CommandStream.Of(run, commands).ToBytes();
        CommandStream read = CommandStream.FromBytes(bytes);

        Assert.Equal(5, read.Header.FormatVersion);
        Assert.Equal(commands, read.Commands);
        Assert.Equal(bytes, read.ToBytes());
        Assert.Equal(commands[1].ToPhase().Picks, read.Commands[1].ToPhase().Picks);
        Assert.Equal(commands[1].ToPhase().Orders, read.Commands[1].ToPhase().Orders);
        Assert.Equal(commands[1].ToPhase().Slots, read.Commands[1].ToPhase().Slots);

        int plain = CommandStream.Of(run, TheCommands.Decisions(run)).ToBytes().Length;

        Assert.Equal(
            plain
                + (2 * RecordFormat.ActionBytes)
                + RecordFormat.MergeCellBytes
                + (2 * RecordFormat.PickBytes)
                + (2 * RecordFormat.TimedOrderBytes),
            bytes.Length);
    }

    [Fact]
    public void The_frozen_command_stream_at_version_5_reads_back_every_shape_it_was_written_with()
    {
        string path = RepoLayout.GoldenCommandFile(5);
        byte[] frozen = File.ReadAllBytes(path);
        CommandStream read = CommandStream.FromBytes(Path.GetFileName(path), frozen);

        Assert.Equal(5, read.Header.FormatVersion);
        Assert.Equal(EveryShape(TheCommands.Fresh()), read.Commands);
        Assert.Equal(new[] { 7, 3 }, read.Commands[1].Picks);
        Assert.Equal(new[] { Early, Late }, read.Commands[1].Orders);
        Assert.Equal(135, read.Commands[1].Slots[0].Delay);
        Assert.Equal(BuildAction.Merge(20, 0, 0, 1, 0), read.Commands[1].Actions[0]);
        Assert.Equal(frozen, read.ToBytes());
    }

    [Fact]
    public void The_frozen_stored_round_at_version_1_reads_back_its_picks_and_orders()
    {
        string path = Path.Combine(RepoLayout.GoldenDirectory, "round-1.round");
        byte[] frozen = File.ReadAllBytes(path);
        RoundRecord read = RoundRecord.FromBytes(Path.GetFileName(path), frozen);

        Assert.Equal(1, read.Header.FormatVersion);
        Assert.Equal(Stage, read.Stage);
        Assert.Equal(new[] { 2, 9 }, read.Picks);
        Assert.Equal(new[] { Early, Late }, read.Orders);
        Assert.Equal(frozen, read.ToBytes());
    }

    [Fact]
    public void A_version_4_stream_writes_back_to_its_own_bytes_without_the_fields_version_5_added()
    {
        byte[] frozen = File.ReadAllBytes(RepoLayout.GoldenCommandFile(4));
        CommandStream read = CommandStream.FromBytes(frozen);

        Assert.Equal(4, read.Header.FormatVersion);
        Assert.Equal(frozen, read.ToBytes());
    }

    [Fact]
    public void A_pick_is_refused_when_a_round_is_played_as_not_supported_yet()
    {
        Run run = TheBuild.Fresh();

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => run.Advance(BuildPhase.Of().Picking(4)));

        Assert.Contains("Picking a modifier is not supported yet", thrown.Message, StringComparison.Ordinal);
        Assert.Equal(0, run.Round);
    }

    [Fact]
    public void An_order_is_refused_when_a_round_is_played_as_not_supported_yet()
    {
        Run run = TheBuild.Fresh();

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => run.Advance(BuildPhase.Of().Ordering(Early)));

        Assert.Contains("Timed orders are not supported yet", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_slot_delay_is_refused_when_a_round_is_played_as_not_supported_yet()
    {
        Run run = TheBuild.Fresh();
        UnitType creep = TheBuild.FirstCreep(run.Types);

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => run.Advance(BuildPhase.Of(WaveSlot.Of(creep.Id, 1, 45))));

        Assert.Contains("release delay is not supported yet", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_stored_stream_carrying_a_pick_is_refused_before_a_round_is_played()
    {
        Run run = TheCommands.Fresh();
        var commands = new List<RecordCommand>(TheCommands.Decisions(run));

        commands[2] = RecordCommand.Of(3, commands[2].ToPhase().Picking(1));

        CommandStream stream = CommandStream.FromBytes(CommandStream.Of(run, commands).ToBytes());

        Assert.Throws<SimulationException>(() => stream.Replay(run));
        Assert.Equal(0, run.Round);
    }

    [Fact]
    public void An_empty_slot_held_back_is_refused_where_the_bytes_are_read()
    {
        Run run = TheCommands.Fresh();
        byte[] bytes = CommandStream.Of(
            run,
            new[] { RecordCommand.Of(1, BuildPhase.Of(WaveSlot.Empty)) }).ToBytes();
        byte[] delayed = RecordBytes.WithU16(
            bytes, RecordBytes.CommandsOffset + RecordBytes.CommandSlotsOffset + RecordFormat.SlotBytes, 9);

        RecordException thrown = Assert.Throws<RecordException>(() => CommandStream.FromBytes(delayed));

        Assert.Contains("is empty and held back", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pick_of_modifier_zero_is_refused_where_the_bytes_are_read()
    {
        Run run = TheCommands.Fresh();
        byte[] bytes = CommandStream.Of(
            run,
            new[] { RecordCommand.Of(1, BuildPhase.Of(WaveSlot.Empty).Picking(5)) }).ToBytes();
        int pick = RecordBytes.CommandsOffset + RecordBytes.CommandSlotsOffset + RecordBytes.CommandSlotBytes + 2;

        RecordException thrown = Assert.Throws<RecordException>(
            () => CommandStream.FromBytes(RecordBytes.WithU16(bytes, pick, 0)));

        Assert.Contains("names modifier id 0", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Orders_out_of_tick_order_and_a_pick_made_twice_are_refused_where_a_command_is_made()
    {
        Assert.Throws<SimulationException>(
            () => RecordCommand.Of(1, BuildPhase.Of().Ordering(Late).Ordering(Early)));
        Assert.Throws<SimulationException>(
            () => RecordCommand.Of(1, BuildPhase.Of().Picking(2).Picking(2)));
        Assert.Throws<SimulationException>(() => TimedOrder.Of(0, 0, 0, 0));
        Assert.Throws<SimulationException>(() => TimedOrder.Of(1, 0, 0, -1));
        Assert.Throws<SimulationException>(() => WaveSlot.Of(1, 1, -1));
        Assert.Throws<SimulationException>(() => BuildPhase.Of().Picking(0));
    }

    [Fact]
    public void A_script_parses_and_prints_picks_orders_and_delays()
    {
        IReadOnlyList<RecordCommand> parsed = CommandScript.Parse(
            "build    1   2 10  1 5\n"
            + "delay    1  2  90\n"
            + "pick     1  6\n"
            + "order    1  2   5  3  90\n"
            + "order    1  1  -4  7  400\n");

        RecordCommand command = Assert.Single(parsed);

        Assert.Equal(new[] { WaveSlot.Of(2, 10), WaveSlot.Of(1, 5, 90) }, command.Slots);
        Assert.Equal(new[] { 6 }, command.Picks);
        Assert.Equal(new[] { Early, Late }, command.Orders);

        string printed = PlayedScript.Of(new[] { command.ToPhase() });

        Assert.Contains("delay", printed, StringComparison.Ordinal);
        Assert.Contains("pick", printed, StringComparison.Ordinal);
        Assert.Contains("order", printed, StringComparison.Ordinal);
        Assert.Equal(parsed, CommandScript.Parse(printed));
    }

    [Theory]
    [InlineData("build 1 2 10\ndelay 1 2 90\n", "fills no such slot")]
    [InlineData("build 1 2 10\norder 1 2 5 3 90\norder 1 1 5 3 30\n", "order their ticks come round")]
    [InlineData("build 1 2 10\npick 1 6 7\n", "pick")]
    [InlineData("build 1 2 10\npick 1 0\n", "modifier id")]
    public void A_script_row_for_a_pick_an_order_or_a_delay_that_cannot_be_recorded_is_refused(
        string script, string said)
    {
        ContentException thrown = Assert.Throws<ContentException>(() => CommandScript.Parse(script));

        Assert.Contains(said, thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_stored_round_carries_its_picks_and_orders_through_the_current_version()
    {
        UnitTypeTable types = TheMatch.Types();
        RoundRecord written = Timed(types);
        byte[] bytes = written.ToBytes();

        RoundRecord read = RoundRecord.FromBytes("round", bytes);

        Assert.Equal(1, read.Header.FormatVersion);
        Assert.Equal(new[] { 2, 9 }, read.Picks);
        Assert.Equal(new[] { Early, Late }, read.Orders);
        Assert.Equal(bytes, read.ToBytes());
        Assert.Equal(
            Plain(types).ToBytes().Length + (2 * RecordFormat.PickBytes) + (2 * RecordFormat.TimedOrderBytes),
            bytes.Length);
    }

    [Fact]
    public void A_stored_round_at_version_0_still_reads_with_no_picks_or_orders_and_writes_back_to_its_bytes()
    {
        UnitTypeTable types = TheMatch.Types();
        byte[] current = Plain(types).ToBytes();
        byte[] old = RecordBytes.WithU16(
            current.Take(current.Length - 4).ToArray(), RecordBytes.FormatVersionOffset, 0);

        RoundRecord read = RoundRecord.FromBytes("round", old);

        Assert.Equal(0, read.Header.FormatVersion);
        Assert.Empty(read.Picks);
        Assert.Empty(read.Orders);
        Assert.Equal(Stage, read.Stage);
        Assert.Equal(old, read.ToBytes());
        Assert.Throws<RecordException>(() => RoundRecord.FromBytes("round", current.Take(current.Length - 4).ToArray()));
    }

    [Fact]
    public void A_stored_round_refuses_picks_that_do_not_ascend()
    {
        UnitTypeTable types = TheMatch.Types();

        Assert.Throws<SimulationException>(
            () => RoundRecord.Of(
                TheMatch.Map(),
                TheMatch.Layout(types),
                TheMatch.Wave(types),
                types,
                Stage,
                GhostRecord.NoMapHandle,
                new[] { 9, 2 },
                Array.Empty<TimedOrder>()));
    }

    internal static IReadOnlyList<RecordCommand> EveryShape(Run run)
    {
        IReadOnlyList<RecordCommand> decisions = TheCommands.Decisions(run);
        WaveSlot[] slots = decisions[1].Slots.ToArray();

        slots[0] = slots[0].Delayed(135);

        BuildPhase phase = BuildPhase
            .Of(slots)
            .With(BuildAction.Merge(20, 0, 0, 1, 0))
            .With(BuildAction.Of(ActionKind.Place, 3, 9, 0))
            .Picking(7)
            .Picking(3)
            .Ordering(Early)
            .Ordering(Late);

        return new List<RecordCommand>(decisions) { [1] = RecordCommand.Of(2, phase) };
    }

    internal static RoundRecord Timed(UnitTypeTable types) =>
        RoundRecord.Of(
            TheMatch.Map(),
            TheMatch.Layout(types),
            TheMatch.Wave(types),
            types,
            Stage,
            GhostRecord.NoMapHandle,
            new[] { 2, 9 },
            new[] { Early, Late });

    private static RoundRecord Plain(UnitTypeTable types) =>
        RoundRecord.Of(
            TheMatch.Map(),
            TheMatch.Layout(types),
            TheMatch.Wave(types),
            types,
            Stage,
            GhostRecord.NoMapHandle);
}
