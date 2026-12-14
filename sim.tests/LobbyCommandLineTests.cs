using System.Diagnostics;

namespace Sim.Tests;

public class LobbyCommandLineTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(3);

    [Fact]
    public async Task A_second_player_pointed_at_the_same_folder_releases_the_first_from_the_barrier()
    {
        string lobby = TheCommandLine.Scratch("lobby-barrier");

        using Process ann = Started(LobbyRun(lobby, "Ann", 1, 180, "--waves", "2"));
        Task<string> annSaid = ann.StandardOutput.ReadToEndAsync();
        Task<string> annRefused = ann.StandardError.ReadToEndAsync();
        string first = Path.Combine(lobby, LobbyNaming.FileName("ann", 1));
        var clock = Stopwatch.StartNew();

        while (!File.Exists(first) && clock.Elapsed < Patience)
        {
            Thread.Sleep(50);
        }

        Assert.True(File.Exists(first), "The first player never wrote its round at stage 1.");
        Thread.Sleep(500);
        Assert.False(ann.HasExited, "The first player went on without anybody else in the lobby.");

        CommandLineResult bob = TheCommandLine.Invoke(LobbyRun(lobby, "Bob", 2, 180, "--waves", "2")).Succeeded();

        using var released = new CancellationTokenSource(Patience);

        await ann.WaitForExitAsync(released.Token);

        string said = await annSaid;

        Assert.True(ann.ExitCode == 0, await annRefused + said);
        Assert.Contains("stage 1: waiting for 1 more to join", said);
        Assert.Contains("stage 1: clear, against 1 (bob)", said);
        Assert.Contains("stage 2: clear, against 1 (bob)", said);
        Assert.Contains("stage 1: clear, against 1 (ann)", bob.Output);
        Assert.Equal(
            new[] { "ann.stage-01.round", "ann.stage-02.round", "bob.stage-01.round", "bob.stage-02.round" },
            Directory.GetFiles(lobby).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal));

        CommandLineResult read = TheCommandLine.Invoke(
            new[] { "lobby-score", "--lobby", lobby, "--name", "Bob", "--waves", "2" }.Concat(TheCommandLine.RunContent))
            .Succeeded();

        Assert.Contains("stage 2: clear, against 1 (ann)", read.Output);
        Assert.Contains("score      stage 2 run, health remaining:", read.Output);
    }

    [Fact]
    public void A_player_who_takes_a_name_already_in_the_folder_is_refused_and_writes_nothing_over_it()
    {
        string lobby = TheCommandLine.Scratch("lobby-collision");

        CommandLineResult waited = TheCommandLine.Invoke(LobbyRun(lobby, "Sam", 1, wait: 0));

        Assert.Equal(1, waited.ExitCode);
        Assert.Contains("Gave up after 0 seconds at the barrier, stage 1: waiting for 1 more to join", waited.Error);

        string path = Path.Combine(lobby, LobbyNaming.FileName("sam", 1));
        byte[] before = File.ReadAllBytes(path);
        string otherCreep = SecondCreep();

        CommandLineResult taken = TheCommandLine.Invoke(
            LobbyRun(lobby, "SAM", 2, 0, "--creep", otherCreep));

        Assert.Equal(1, taken.ExitCode);
        Assert.Contains("never written over", taken.Error);
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Single(Directory.GetFiles(lobby));
    }

    [Fact]
    public void A_settings_file_names_the_player_and_the_folder()
    {
        string scratch = TheCommandLine.Scratch("lobby-settings");
        string lobby = Path.Combine(scratch, "shared folder");
        string settings = Path.Combine(scratch, "settings.txt");

        File.WriteAllText(
            settings,
            LobbySettings.Parse(File.ReadAllText(RepoLayout.LobbySettingsFile))
                .With(LobbySettings.NameKey, "Dee Dee")
                .With(LobbySettings.FolderKey, lobby)
                .ToText());

        CommandLineResult waited = TheCommandLine.Invoke(
            new[] { "lobby-run", "--settings", settings, "--seed", "3", "--wait-seconds", "0" }
                .Concat(TheCommandLine.RunContent));

        Assert.Equal(1, waited.ExitCode);
        Assert.Contains("as dee-dee", waited.Output);
        Assert.True(File.Exists(Path.Combine(lobby, LobbyNaming.FileName("dee-dee", 1))));
    }

    private static IEnumerable<string> LobbyRun(string lobby, string name, ulong seed, int wait, params string[] extra) =>
        new[]
            {
                "lobby-run",
                "--lobby", lobby,
                "--name", name,
                "--seed", seed.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "--wait-seconds", wait.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }
            .Concat(extra)
            .Concat(TheCommandLine.RunContent);

    private static string SecondCreep() =>
        TheMatch.Types().Types
            .Where(type => type.Role == UnitRole.Moving)
            .ElementAt(1)
            .Id
            .ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static Process Started(IEnumerable<string> args)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = RepoLayout.Root,
        };

        startInfo.ArgumentList.Add(TheCommandLine.Program);

        foreach (string argument in args)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start the command line.");
    }
}
