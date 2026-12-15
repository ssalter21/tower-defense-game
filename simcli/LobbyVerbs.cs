using System.Text;
using Sim;

namespace Sim.Cli;

public static partial class Program
{
    private const string LobbyOption = "lobby";

    private const string NameOption = "name";

    private const string SettingsOption = "settings";

    private const int MaximumPlayers = 64;

    private const int MaximumWaitSeconds = 86400;

    private const int DefaultWaitSeconds = 600;

    private const int PollMilliseconds = 100;

    private static string[] LobbyUsage => new[]
    {
        "  lobby-run  --seed <number> (--lobby <directory> --name <player> | --settings <file>)",
        "             [--policy <name>] [--creep <id>] [--players <number>] [--wait-seconds <number>]",
        "             " + RunContentUsage,
        "             [--waves <number>] [--no-death] [--generated-map [--terrain <file>]]",
        string.Empty,
        "         Plays a whole run as one player of a lobby whose folder is",
        "         --lobby: each round is written there under the player's name,",
        "         then the run waits at the barrier until everybody present has",
        "         written theirs, then resolves against all of them and prints the",
        "         score. --players is how many must be at stage 1 before anybody",
        "         starts (two if left out). --settings reads the name and the",
        "         folder out of a lobby settings file instead.",
        string.Empty,
        "  lobby-score --lobby <directory> --name <player> [--players <number>]",
        "              " + RunContentUsage,
        "              [--waves <number>] [--no-death]",
        string.Empty,
        "         Reads a lobby folder as the named player saw it, stage after",
        "         stage until a barrier would wait, and prints each stage's score.",
    };

    private static int LobbyRun(Arguments arguments)
    {
        (string directory, string name) = LobbyOf(arguments);
        RunContent content = ContentOf(arguments, arguments.RequiredUnsigned("seed"));
        Run run = content.Fresh(arguments.RequiredUnsigned("seed"), ShapeOf(arguments));
        var lobby = new Lobby(run, name, arguments.Optional("players", Lobby.SmallestLobby, Lobby.SmallestLobby, MaximumPlayers));
        var folder = new LobbyFolder(directory);
        string policyName = arguments.Optional("policy") ?? EvenShare;
        BuildPolicy policy = PolicyOf(policyName);
        int creep = arguments.Optional("creep", FirstCreep(content.Types), 1, MaximumCreeps);
        int patience = arguments.Optional("wait-seconds", DefaultWaitSeconds, 0, MaximumWaitSeconds);

        Console.Out.Write("lobby      " + folder.Directory + " as " + lobby.Me + "\n");

        while (!run.IsOver)
        {
            BuildPhase phase = policy(run, creep);
            LobbyRound round = lobby.Round(phase);

            if (!round.IsStorable)
            {
                throw new SimulationException(
                    policyName + " composed a round the lobby cannot store: " + round.Refusal);
            }

            LobbyWrite written = folder.Write(round);

            if (written == LobbyWrite.Taken)
            {
                throw new IOException(round.Taken);
            }

            Console.Out.Write(
                (written == LobbyWrite.Write ? "wrote      " : "found      ") + round.FileName + "\n");

            LobbyBarrier barrier = Waited(lobby, folder, patience);

            Console.Out.Write(barrier.ToString() + "\n");

            lobby.Advance(phase);
            Say(ScoreLines(lobby.Score()));
        }

        Console.Out.Write(RunSummary.Outcome(run) + "\n");

        return 0;
    }

    private static int LobbyScore(Arguments arguments)
    {
        (string directory, string name) = LobbyOf(arguments);
        RunContent content = ContentOf(arguments, null);
        Run run = content.Fresh(0, ShapeOf(arguments));
        var lobby = new Lobby(run, name, arguments.Optional("players", Lobby.SmallestLobby, Lobby.SmallestLobby, MaximumPlayers));
        IReadOnlyList<LobbyFile> files = new LobbyFolder(directory).Files();

        for (int stage = RoundRecord.FirstStage; run.Waves == Purse.RoundCapLifted || stage <= run.Waves; stage++)
        {
            LobbyBarrier barrier;

            try
            {
                barrier = lobby.Barrier(stage, files);
            }
            catch (SimulationException ended)
            {
                Console.Out.Write("stage " + PlainText.Number(stage) + ": " + ended.Message + "\n");
                break;
            }

            Console.Out.Write(barrier.ToString() + "\n");

            if (!barrier.IsClear)
            {
                break;
            }

            Say(ScoreLines(lobby.Score(stage)));
        }

        return 0;
    }

    private static (string Directory, string Name) LobbyOf(Arguments arguments)
    {
        string? path = arguments.Optional(SettingsOption);
        LobbySettings settings = path is null ? LobbySettings.Empty : LobbySettings.Parse(File.ReadAllText(path));
        string directory = arguments.Optional(LobbyOption) ?? settings.Folder;
        string name = arguments.Optional(NameOption) ?? settings.Name;

        if (directory.Length == 0 || name.Length == 0)
        {
            throw new UsageException(
                $"'{arguments.Verb}' needs a lobby folder and a player's name: --{LobbyOption} and "
                + $"--{NameOption}, or a --{SettingsOption} file that holds both.");
        }

        return (directory, name);
    }

    private static LobbyBarrier Waited(Lobby lobby, LobbyFolder folder, int patience)
    {
        long deadline = Environment.TickCount64 + (patience * 1000L);
        string said = string.Empty;

        while (true)
        {
            LobbyBarrier barrier = lobby.Barrier(folder.Files());

            if (barrier.IsClear)
            {
                return barrier;
            }

            string line = barrier.ToString();

            if (!string.Equals(line, said, StringComparison.Ordinal))
            {
                Console.Out.Write(line + "\n");
                Console.Out.Flush();
                said = line;
            }

            if (Environment.TickCount64 >= deadline)
            {
                throw new TimeoutException(
                    "Gave up after "
                    + PlainText.Number(patience)
                    + " seconds at the barrier, "
                    + line
                    + string.Concat(barrier.NotYetReadable.Select(sentence => "\n  " + sentence)));
            }

            Thread.Sleep(PollMilliseconds);
        }
    }

    private static IReadOnlyList<string> ScoreLines(LobbyScore score)
    {
        var lines = new List<string>();

        foreach ((string scope, IReadOnlyList<LobbyMetric> metrics) in new[] { ("round", score.Round), ("run", score.Run) })
        {
            foreach (LobbyMetric metric in metrics)
            {
                var line = new StringBuilder()
                    .Append("score      stage ")
                    .Append(PlainText.Number(score.Stage))
                    .Append(' ')
                    .Append(scope)
                    .Append(", ")
                    .Append(metric.Name)
                    .Append(metric.LowerIsBetter ? " (lower sits higher):" : ":");

                foreach (LobbyBar bar in metric.Bars)
                {
                    line.Append(' ')
                        .Append(bar.IsMine ? "*" : string.Empty)
                        .Append(bar.Player)
                        .Append(' ')
                        .Append(PlainText.Number(bar.Value));

                    if (bar.Percentile is int percentile)
                    {
                        line.Append(" (").Append(PlainText.Number(percentile)).Append("%)");
                    }
                }

                lines.Add(line.ToString());
            }
        }

        return lines;
    }
}
