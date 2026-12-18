using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Sim;

namespace View
{
    public sealed class LobbyDirectory
    {
        public const string SeedFileName = "lobby.seed";

        private const string Partial = ".partial";

        public LobbyDirectory(string path)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
        }

        public string Path { get; }

        public LobbyReading Read(int stage)
        {
            string[] paths;

            try
            {
                if (!Directory.Exists(Path))
                {
                    return LobbyReading.Missing(stage);
                }

                paths = Directory.GetFiles(Path, "*" + LobbyNaming.Extension);
            }
            catch (Exception unreachable) when (Unreachable(unreachable))
            {
                return LobbyReading.Missing(stage);
            }

            Array.Sort(paths, StringComparer.Ordinal);

            var files = new List<LobbyFile>(paths.Length);

            foreach (string path in paths)
            {
                string name = System.IO.Path.GetFileName(path);

                if (!LobbyNaming.TryParse(name, out _, out int filedAt))
                {
                    continue;
                }

                files.Add(new LobbyFile(name, filedAt == stage ? Opened(path) : null));
            }

            return LobbyReading.Found(stage, files);
        }

        public ulong? Seed(Func<ulong> fresh)
        {
            if (fresh == null) throw new ArgumentNullException(nameof(fresh));

            string path = System.IO.Path.Combine(Path, SeedFileName);
            ulong? found = SeedIn(path);

            if (found.HasValue)
            {
                return found;
            }

            string partial = path + "." + Guid.NewGuid().ToString("N") + Partial;

            try
            {
                File.WriteAllText(partial, fresh().ToString(CultureInfo.InvariantCulture));
                File.Move(partial, path);
            }
            catch (Exception lost) when (Unreachable(lost))
            {
            }
            finally
            {
                TryDelete(partial);
            }

            return SeedIn(path);
        }

        private static ulong? SeedIn(string path)
        {
            byte[] bytes = Opened(path);

            if (bytes == null)
            {
                return null;
            }

            string text = System.Text.Encoding.UTF8.GetString(bytes).Trim();

            return ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed) && seed > 0
                ? seed
                : (ulong?)null;
        }

        public LobbyWrite Write(LobbyRound round)
        {
            if (round == null) throw new ArgumentNullException(nameof(round));

            string path = System.IO.Path.Combine(Path, round.FileName);
            byte[] existing = Opened(path);
            LobbyWrite verdict = existing == null && File.Exists(path) ? LobbyWrite.Taken : round.Against(existing);

            if (verdict != LobbyWrite.Write)
            {
                return verdict;
            }

            string partial = path + "." + Guid.NewGuid().ToString("N") + Partial;

            File.WriteAllBytes(partial, round.Bytes);

            try
            {
                File.Move(partial, path);

                return LobbyWrite.Write;
            }
            catch (IOException) when (File.Exists(path))
            {
                return round.Against(Opened(path)) == LobbyWrite.AlreadyThere ? LobbyWrite.AlreadyThere : LobbyWrite.Taken;
            }
            finally
            {
                TryDelete(partial);
            }
        }

        private static byte[] Opened(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                using (var stream = new FileStream(
                    path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var copy = new MemoryStream())
                {
                    stream.CopyTo(copy);

                    return copy.ToArray();
                }
            }
            catch (Exception unreadable) when (Unreachable(unreadable))
            {
                return null;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception stuck) when (Unreachable(stuck))
            {
            }
        }

        private static bool Unreachable(Exception fault) =>
            fault is IOException
            || fault is UnauthorizedAccessException
            || fault is ArgumentException
            || fault is NotSupportedException
            || fault is System.Security.SecurityException;
    }

    public sealed class LobbyReading
    {
        private LobbyReading(int stage, bool folderFound, IReadOnlyList<LobbyFile> files)
        {
            Stage = stage;
            FolderFound = folderFound;
            Files = files;
        }

        public int Stage { get; }

        public bool FolderFound { get; }

        public IReadOnlyList<LobbyFile> Files { get; }

        public IReadOnlyList<string> FiledAt(int stage)
        {
            var players = new List<string>();

            foreach (LobbyFile file in Files)
            {
                if (LobbyNaming.TryParse(file.Name, out string player, out int filedAt)
                    && filedAt == stage
                    && !players.Contains(player))
                {
                    players.Add(player);
                }
            }

            return players;
        }

        public static LobbyReading Found(int stage, IReadOnlyList<LobbyFile> files) =>
            new LobbyReading(stage, true, files);

        public static LobbyReading Missing(int stage) =>
            new LobbyReading(stage, false, new LobbyFile[0]);
    }
}
