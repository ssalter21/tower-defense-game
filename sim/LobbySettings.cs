using System;
using System.Collections.Generic;
using System.Text;

namespace Sim
{
    public sealed class LobbySettings
    {
        public const string NameKey = "name";

        public const string FolderKey = "folder";

        public const string MasterVolumeKey = "master-volume";

        public const string MusicVolumeKey = "music-volume";

        public const string EffectsVolumeKey = "effects-volume";

        public const int LoudestVolume = 100;

        public const string QualityKey = "quality";

        public const string FullscreenKey = "fullscreen";

        private const char Remark = '#';

        private readonly List<Line> _lines;

        private LobbySettings(List<Line> lines)
        {
            _lines = lines;
        }

        public static LobbySettings Empty => Parse(NameKey + "\n" + FolderKey + "\n");

        public string Name => Value(NameKey) ?? string.Empty;

        public string Folder => Value(FolderKey) ?? string.Empty;

        public int Volume(string key, int fallback)
        {
            string? written = Value(key);

            if (written is null || !int.TryParse(written, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int volume))
            {
                return Clamp(fallback);
            }

            return Clamp(volume);
        }

        private static int Clamp(int volume) => volume < 0 ? 0 : volume > LoudestVolume ? LoudestVolume : volume;

        public LobbySettings WithVolume(string key, int volume) =>
            With(key, Clamp(volume).ToString(System.Globalization.CultureInfo.InvariantCulture));

        public string? Identity => LobbyNaming.IdentityOf(Name);

        public bool IsComplete => Identity is object && Folder.Length > 0;

        public IReadOnlyList<string> Keys
        {
            get
            {
                var keys = new List<string>();

                for (int index = 0; index < _lines.Count; index++)
                {
                    if (_lines[index].Key is string key && !keys.Contains(key))
                    {
                        keys.Add(key);
                    }
                }

                return keys;
            }
        }

        public static LobbySettings Parse(string text)
        {
            if (text is null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            var lines = new List<Line>();
            string[] raw = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int count = raw.Length;

            if (count > 0 && raw[count - 1].Length == 0)
            {
                count--;
            }

            for (int index = 0; index < count; index++)
            {
                lines.Add(Line.Of(raw[index]));
            }

            return new LobbySettings(lines);
        }

        public string? Value(string key)
        {
            RequireKey(key);

            for (int index = _lines.Count - 1; index >= 0; index--)
            {
                if (string.Equals(_lines[index].Key, key, StringComparison.Ordinal))
                {
                    return _lines[index].Value;
                }
            }

            return null;
        }

        public LobbySettings With(string key, string value)
        {
            RequireKey(key);

            if (value is null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0)
            {
                throw new SimulationException(
                    "The setting '"
                    + key
                    + "' was given a value that runs over more than one line. The settings file holds one "
                    + "setting to a line, so a line break inside a value would be read back as a second "
                    + "setting nobody wrote.");
            }

            string trimmed = value.Trim();
            var lines = new List<Line>();
            bool placed = false;

            for (int index = 0; index < _lines.Count; index++)
            {
                Line line = _lines[index];

                if (!string.Equals(line.Key, key, StringComparison.Ordinal))
                {
                    lines.Add(line);
                }
                else if (!placed)
                {
                    lines.Add(Line.Setting(key, trimmed));
                    placed = true;
                }
            }

            if (!placed)
            {
                lines.Add(Line.Setting(key, trimmed));
            }

            return new LobbySettings(lines);
        }

        public string ToText()
        {
            var text = new StringBuilder();

            for (int index = 0; index < _lines.Count; index++)
            {
                text.Append(_lines[index].Text).Append('\n');
            }

            return text.ToString();
        }

        private static void RequireKey(string key)
        {
            if (key is null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            if (key.Length == 0 || key[0] == Remark || HasSpace(key))
            {
                throw new SimulationException(
                    "'"
                    + key
                    + "' cannot be a setting's name. A line of the settings file is a name, a space and a "
                    + "value, so a name is one word that does not start with "
                    + Remark
                    + ".");
            }
        }

        private static bool HasSpace(string text)
        {
            for (int index = 0; index < text.Length; index++)
            {
                if (char.IsWhiteSpace(text[index]))
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class Line
        {
            private Line(string text, string? key, string value)
            {
                Text = text;
                Key = key;
                Value = value;
            }

            public string Text { get; }

            public string? Key { get; }

            public string Value { get; }

            public static Line Setting(string key, string value) =>
                new Line(value.Length == 0 ? key : key + " " + value, key, value);

            public static Line Of(string text)
            {
                string trimmed = text.Trim();

                if (trimmed.Length == 0 || trimmed[0] == Remark)
                {
                    return new Line(text, null, string.Empty);
                }

                int space = 0;

                while (space < trimmed.Length && !char.IsWhiteSpace(trimmed[space]))
                {
                    space++;
                }

                string key = trimmed.Substring(0, space);
                string value = trimmed.Substring(space).Trim();

                return new Line(text, key, value);
            }
        }
    }
}
