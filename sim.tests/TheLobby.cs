namespace Sim.Tests;

public sealed class TheLobby
{
    private readonly SortedDictionary<string, byte[]?> _files = new(StringComparer.Ordinal);

    public static Lobby Player(string name, ulong seed, int waves = 3, Ruleset? rules = null, int smallest = Lobby.SmallestLobby)
    {
        UnitTypeTable types = TheMatch.Types();
        var run = new Run(
            TheMatch.Map(),
            rules ?? TheRuleset.Committed(),
            types,
            TheLadder.Committed(types),
            TheRun.Pool(types),
            seed,
            waves);

        return new Lobby(run, name, smallest);
    }

    public static BuildPhase Decision(Lobby lobby, int creep = 0) =>
        EvenShareBot.Decide(
            lobby.Run,
            lobby.Run.Types.Types.Where(type => type.Role == UnitRole.Moving).ElementAt(creep).Id);

    public IReadOnlyList<LobbyFile> Files => _files.Select(file => new LobbyFile(file.Key, file.Value)).ToList();

    public byte[]? this[string name]
    {
        get => _files.TryGetValue(name, out byte[]? bytes) ? bytes : null;
        set => _files[name] = value;
    }

    public void Remove(string name) => _files.Remove(name);

    public LobbyWrite Write(LobbyRound round)
    {
        Assert.True(round.IsStorable, round.Refusal);

        LobbyWrite verdict = round.Against(this[round.FileName]);

        if (verdict == LobbyWrite.Write)
        {
            _files[round.FileName] = round.Bytes;
        }

        return verdict;
    }

    public BuildPhase Commit(Lobby lobby) => Commit(lobby, Decision(lobby));

    public BuildPhase Commit(Lobby lobby, BuildPhase phase)
    {
        Assert.Equal(LobbyWrite.Write, Write(lobby.Round(phase)));

        return phase;
    }

    public void PlayStage(params Lobby[] lobbies) => PlayStage(lobby => Decision(lobby), lobbies);

    public void PlayStage(Func<Lobby, BuildPhase> decide, params Lobby[] lobbies)
    {
        var phases = lobbies.Select(lobby => Commit(lobby, decide(lobby))).ToArray();

        for (int index = 0; index < lobbies.Length; index++)
        {
            LobbyBarrier barrier = lobbies[index].Barrier(Files);

            Assert.True(barrier.IsClear, barrier.ToString());
        }

        for (int index = 0; index < lobbies.Length; index++)
        {
            lobbies[index].Advance(phases[index]);
        }
    }
}
