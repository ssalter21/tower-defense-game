using System;
using System.Globalization;
using System.IO;
using Sim;
using UnityEngine;

namespace View
{
    public sealed class LaunchSettings
    {
        public const string FileName = "settings.txt";

        public const string ArgumentName = "-settings";

        public const string PlayersKey = "players";

        public const string InstallKey = "install";

        public const string InstallStem = "player-";

        public const int FewestPlayers = Lobby.SmallestLobby;

        public const int MostPlayers = 8;

        public const string NoName = "Type a name to play in a lobby.";

        public const string NameWithoutLetters = "A name needs at least one letter or digit.";

        public const string FiledAs = "Your rounds are saved as ";

        public const string NoFolder = "Set a lobby folder in Settings to play in a lobby.";

        public const string FolderMissing = "The lobby folder can't be found. Check the path in Settings.";

        private static LaunchSettings _forThisLaunch;

        private LobbySettings _file = LobbySettings.Empty;

        public static LaunchSettings ForThisLaunch => _forThisLaunch ??= Load(PathForThisLaunch());

        public string FilePath { get; private set; }

        public string SaveProblem { get; private set; }

        public string PlayerName
        {
            get => _file.Name;
            set => _file = _file.With(LobbySettings.NameKey, OneLine(value));
        }

        public string LobbyFolder
        {
            get => string.IsNullOrWhiteSpace(_file.Folder) ? Application.persistentDataPath : _file.Folder;
            set => _file = _file.With(LobbySettings.FolderKey, OneLine(value));
        }

        public string LobbyFolderAsWritten => _file.Folder;

        public int Players
        {
            get
            {
                string written = _file.Value(PlayersKey);

                return int.TryParse(written, NumberStyles.Integer, CultureInfo.InvariantCulture, out int players)
                    ? Math.Min(MostPlayers, Math.Max(FewestPlayers, players))
                    : FewestPlayers;
            }
            set => _file = _file.With(
                PlayersKey,
                Math.Min(MostPlayers, Math.Max(FewestPlayers, value)).ToString(CultureInfo.InvariantCulture));
        }

        public int MasterVolume
        {
            get => _file.Volume(LobbySettings.MasterVolumeKey, SoundDirector.DefaultMaster);
            set => _file = _file.WithVolume(LobbySettings.MasterVolumeKey, value);
        }

        public int MusicVolume
        {
            get => _file.Volume(LobbySettings.MusicVolumeKey, SoundDirector.DefaultMusic);
            set => _file = _file.WithVolume(LobbySettings.MusicVolumeKey, value);
        }

        public int EffectsVolume
        {
            get => _file.Volume(LobbySettings.EffectsVolumeKey, SoundDirector.DefaultEffects);
            set => _file = _file.WithVolume(LobbySettings.EffectsVolumeKey, value);
        }

        public string Identity => _file.Identity;

        public string FilingName
        {
            get
            {
                if (Identity != null)
                {
                    return Identity;
                }

                string install = LobbyNaming.IdentityOf(_file.Value(InstallKey) ?? string.Empty);

                if (install == null)
                {
                    install = InstallStem + Guid.NewGuid().ToString("N").Substring(0, 8);
                    _file = _file.With(InstallKey, install);
                    Save();
                }

                return install;
            }
        }

        public string NameProblem =>
            PlayerName.Length == 0 ? NoName
            : Identity == null ? NameWithoutLetters
            : null;

        public string NameReading => NameProblem ?? FiledAs + Identity + ".";

        public string LobbyProblem
        {
            get
            {
                if (NameProblem != null) return NameProblem;
                if (LobbyFolderAsWritten.Length == 0) return NoFolder;

                return FolderExists(LobbyFolderAsWritten) ? null : FolderMissing;
            }
        }

        public LobbySeat Seat() =>
            LobbyProblem == null ? new LobbySeat(PlayerName, LobbyFolderAsWritten, Players) : null;

        public static LaunchSettings Load(string path)
        {
            var settings = new LaunchSettings { FilePath = path };

            if (path == null)
            {
                return settings;
            }

            try
            {
                if (File.Exists(path))
                {
                    settings._file = LobbySettings.Parse(File.ReadAllText(path));
                }
            }
            catch (Exception unreadable) when (unreadable is IOException
                || unreadable is UnauthorizedAccessException
                || unreadable is SimulationException)
            {
                settings._file = LobbySettings.Empty;
            }

            return settings;
        }

        public bool Save()
        {
            if (FilePath == null)
            {
                return true;
            }

            try
            {
                string folder = Path.GetDirectoryName(FilePath);

                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                File.WriteAllText(FilePath, _file.ToText());
                SaveProblem = null;

                return true;
            }
            catch (Exception unwritable) when (unwritable is IOException
                || unwritable is UnauthorizedAccessException
                || unwritable is ArgumentException
                || unwritable is NotSupportedException)
            {
                SaveProblem = "Settings could not be saved: " + unwritable.Message;

                return false;
            }
        }

        public static string PathForThisLaunch() => PathFrom(Environment.GetCommandLineArgs(), Application.persistentDataPath);

        public static string PathFrom(string[] arguments, string fallbackFolder)
        {
            for (int index = 0; arguments != null && index < arguments.Length - 1; index++)
            {
                if (string.Equals(arguments[index], ArgumentName, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(arguments[index + 1]))
                {
                    try
                    {
                        return Path.GetFullPath(arguments[index + 1]);
                    }
                    catch (Exception unusable) when (unusable is ArgumentException
                        || unusable is NotSupportedException
                        || unusable is PathTooLongException
                        || unusable is System.Security.SecurityException)
                    {
                        break;
                    }
                }
            }

            return Path.Combine(fallbackFolder, FileName);
        }

        private static bool FolderExists(string folder)
        {
            try
            {
                return Directory.Exists(folder);
            }
            catch (Exception unusable) when (unusable is ArgumentException || unusable is IOException)
            {
                return false;
            }
        }

        private static string OneLine(string value) =>
            (value ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
    }

    public sealed class LobbySeat
    {
        public LobbySeat(string playerName, string folder, int players)
        {
            PlayerName = playerName ?? throw new ArgumentNullException(nameof(playerName));
            Folder = folder ?? throw new ArgumentNullException(nameof(folder));
            Players = players;
        }

        public string PlayerName { get; }

        public string Folder { get; }

        public int Players { get; }
    }
}
