using Sim;

namespace Sim.Cli;

internal sealed class LobbyFolder
{
    private const string Partial = ".partial";

    private readonly string _directory;

    public LobbyFolder(string directory)
    {
        _directory = directory;
    }

    public string Directory => _directory;

    public IReadOnlyList<LobbyFile> Files()
    {
        if (!System.IO.Directory.Exists(_directory))
        {
            return new LobbyFile[0];
        }

        string[] paths = System.IO.Directory.GetFiles(_directory, "*" + LobbyNaming.Extension);
        var files = new List<LobbyFile>(paths.Length);

        Array.Sort(paths, StringComparer.Ordinal);

        foreach (string path in paths)
        {
            files.Add(new LobbyFile(Path.GetFileName(path), Opened(path)));
        }

        return files;
    }

    public LobbyWrite Write(LobbyRound round)
    {
        string path = Path.Combine(_directory, round.FileName);
        byte[]? existing = Opened(path);
        LobbyWrite verdict = existing is null && File.Exists(path) ? LobbyWrite.Taken : round.Against(existing);

        if (verdict != LobbyWrite.Write)
        {
            return verdict;
        }

        System.IO.Directory.CreateDirectory(_directory);

        string partial = path + Partial;

        File.WriteAllBytes(partial, round.Bytes);

        try
        {
            File.Move(partial, path, overwrite: false);

            return LobbyWrite.Write;
        }
        catch (IOException) when (File.Exists(path))
        {
            File.Delete(partial);

            return round.Against(Opened(path)) == LobbyWrite.AlreadyThere ? LobbyWrite.AlreadyThere : LobbyWrite.Taken;
        }
    }

    private static byte[]? Opened(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
