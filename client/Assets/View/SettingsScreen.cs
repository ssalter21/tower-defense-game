using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sim;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class SettingsScreen : MonoBehaviour
    {
        public const string CostName = "Cost";

        public const string PlayerNameLabel = "Player name";

        public const string LobbyFolderLabel = "Lobby folder";

        public const string PlayersLabel = "Lobby size";

        public const string ReadingName = "Reading";

        public const string DisplayLabel = "Display";

        public const string ResolutionLabel = "Resolution";

        public const string BackLabel = "Back";

        public const string SoundLabel = "Sound";

        public const string MasterLabel = "Master";

        public const string MusicLabel = "Music";

        public const string EffectsLabel = "Effects";

        public const string SoundCost = "Honoured the moment a slider moves, and saved in the settings file.";

        private const float VolumeLabelWidth = 96f;

        private const float VolumeValueWidth = 48f;

        public const string FullScreenChoice = "Full screen";

        public const string WindowedChoice = "Windowed";

        public const string PlayerNameCost =
            "Honoured. In a lobby your rounds are saved under this name, and the others see it. Saved in the "
            + "settings file.";

        public const string LobbyFolderCost =
            "Honoured. A lobby is a folder every player can reach: each round is saved there. A solo run "
            + "keeps its rounds and its script here too. Saved in the settings file.";

        public const string PlayersCost =
            "Honoured. How many players the first wave waits for. Everyone in the lobby should pick the same "
            + "number. Saved in the settings file.";

        public const string DisplayCost =
            "Honoured the moment it changes, and the player remembers it between launches.";

        public const string ResolutionCost =
            "Honoured the moment it changes, and the player remembers it between launches. Windowed, the "
            + "window keeps this size: letting it be dragged is one project setting.";

        private const int PanelSortingOrder = 5;

        private const int NameLength = 40;

        private readonly List<VisualElement> _rows = new List<VisualElement>();

        private LaunchSettings _launch;

        private PanelSettings _panel;

        private VisualElement _screen;

        private VisualElement _card;

        private bool _shown;

        private Resolution[] _resolutions;

        public event Action Closed;

        public TextField PlayerName { get; private set; }

        public TextField LobbyFolder { get; private set; }

        public Label NameReading { get; private set; }

        public DropdownField Players { get; private set; }

        public DropdownField Display { get; private set; }

        public DropdownField ScreenSize { get; private set; }

        public Button Back { get; private set; }

        public SliderInt MasterVolume { get; private set; }

        public SliderInt MusicVolume { get; private set; }

        public SliderInt EffectsVolume { get; private set; }

        public IReadOnlyList<VisualElement> Rows => _rows;

        public UIDocument Document { get; private set; }

        public bool IsShown => _shown;

        public static SettingsScreen Build(Transform parent, LaunchSettings launch)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (launch == null) throw new ArgumentNullException(nameof(launch));

            var host = new GameObject("SettingsScreen");
            host.transform.SetParent(parent, worldPositionStays: false);

            var screen = host.AddComponent<SettingsScreen>();
            screen._launch = launch;
            screen.Assemble(host.AddComponent<UIDocument>());

            return screen;
        }

        public void Open()
        {
            PlayerName.SetValueWithoutNotify(_launch.PlayerName);
            LobbyFolder.SetValueWithoutNotify(_launch.LobbyFolderAsWritten);
            Players.SetValueWithoutNotify(PlayersText(_launch.Players));
            MasterVolume.value = _launch.MasterVolume;
            MusicVolume.value = _launch.MusicVolume;
            EffectsVolume.value = _launch.EffectsVolume;
            FollowName();
            _shown = true;
            ChromeMotion.Show(_screen, true, 0f);
            _card.style.display = DisplayStyle.None;
            ChromeMotion.Show(_card, true);
        }

        public void Close()
        {
            _shown = false;
            ChromeMotion.Show(_screen, false, 0f);
            _launch.Save();
            Closed?.Invoke();
        }

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private void Assemble(UIDocument document)
        {
            _panel = RuntimePanel.Settings("Settings panel", PanelSortingOrder);

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _screen = RuntimePanel.Backdrop("SettingsBackdrop");
            _screen.style.display = DisplayStyle.None;
            document.rootVisualElement.Add(_screen);

            VisualElement card = Card();
            _card = card;
            _screen.Add(card);

            Label heading = ChromeTheme.Label(MainMenu.SettingsLabel, TextRole.Title, "Heading");
            heading.style.marginBottom = ChromeTheme.Space.L;
            card.Add(heading);

            PlayerName = new TextField { value = _launch.PlayerName, maxLength = NameLength };
            PlayerName.RegisterValueChangedCallback(changed =>
            {
                _launch.PlayerName = changed.newValue;
                FollowName();
            });
            AddRow(card, "PlayerName", PlayerNameLabel, PlayerName, PlayerNameCost);

            NameReading = ChromeTheme.Label(string.Empty, TextRole.Body, ReadingName);
            NameReading.style.marginTop = ChromeTheme.Space.XS;
            NameReading.style.whiteSpace = WhiteSpace.Normal;
            NameReading.style.unityFontStyleAndWeight = FontStyle.Bold;
            _rows[_rows.Count - 1].Q("Field").Insert(1, NameReading);
            FollowName();

            LobbyFolder = new TextField { value = _launch.LobbyFolderAsWritten };
            LobbyFolder.RegisterValueChangedCallback(changed => _launch.LobbyFolder = changed.newValue);
            AddRow(card, "LobbyFolder", LobbyFolderLabel, LobbyFolder, LobbyFolderCost);

            var sizes = new List<string>();

            for (int players = LaunchSettings.FewestPlayers; players <= LaunchSettings.MostPlayers; players++)
            {
                sizes.Add(PlayersText(players));
            }

            Players = new DropdownField(sizes, PlayersText(_launch.Players));
            Players.RegisterValueChangedCallback(changed => _launch.Players = LaunchSettings.FewestPlayers + Players.index);
            AddRow(card, "Players", PlayersLabel, Players, PlayersCost);

            Display = new DropdownField(
                new List<string> { FullScreenChoice, WindowedChoice },
                Screen.fullScreenMode == FullScreenMode.Windowed ? WindowedChoice : FullScreenChoice);
            Display.RegisterValueChangedCallback(changed => Screen.fullScreenMode = ModeFor(changed.newValue));
            AddRow(card, "Display", DisplayLabel, Display, DisplayCost);

            _resolutions = OfferedResolutions();
            ScreenSize = new DropdownField(_resolutions.Select(Text).ToList(), CurrentSizeIndex());
            ScreenSize.RegisterValueChangedCallback(_ => ApplySize(_resolutions[ScreenSize.index]));
            AddRow(card, "Resolution", ResolutionLabel, ScreenSize, ResolutionCost);

            var volumes = new VisualElement { name = "Volumes", pickingMode = PickingMode.Ignore };
            MasterVolume = AddVolume(volumes, "MasterVolume", MasterLabel, _launch.MasterVolume, volume => _launch.MasterVolume = volume);
            MusicVolume = AddVolume(volumes, "MusicVolume", MusicLabel, _launch.MusicVolume, volume => _launch.MusicVolume = volume);
            EffectsVolume = AddVolume(volumes, "EffectsVolume", EffectsLabel, _launch.EffectsVolume, volume => _launch.EffectsVolume = volume);
            AddRow(card, "Sound", SoundLabel, volumes, SoundCost);

            Back = ChromeTheme.Button("Back", BackLabel, Close, ButtonRole.Primary, ChromeTheme.Size.Menu * 0.6f);
            Back.style.alignSelf = Align.FlexEnd;
            Back.style.marginTop = ChromeTheme.Space.XL;
            card.Add(Back);

            Label mark = Unsigned.Quiet(string.Join(", ", MainMenu.SettingsLabel, PlayerNameLabel, LobbyFolderLabel, PlayersLabel, DisplayLabel,
                FullScreenChoice, WindowedChoice, ResolutionLabel, SoundLabel, MasterLabel, MusicLabel, EffectsLabel, BackLabel));
            card.Add(mark);
        }

        private void FollowName()
        {
            NameReading.text = _launch.NameReading;
            NameReading.style.color = _launch.NameProblem == null ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.Danger;
        }

        private static string PlayersText(int players) => players.ToString(System.Globalization.CultureInfo.InvariantCulture);

        private static FullScreenMode ModeFor(string choice) =>
            choice == WindowedChoice ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;

        private static void ApplySize(Resolution size) =>
            Screen.SetResolution(size.width, size.height, Screen.fullScreenMode);

        private static Resolution[] OfferedResolutions()
        {
            var current = new Resolution { width = Screen.width, height = Screen.height };

            return Screen.resolutions
                .Append(current)
                .GroupBy(size => (size.width, size.height))
                .Select(sizes => sizes.First())
                .OrderBy(size => size.width)
                .ThenBy(size => size.height)
                .ToArray();
        }

        private int CurrentSizeIndex() =>
            Array.FindIndex(_resolutions, size => size.width == Screen.width && size.height == Screen.height);

        private static string Text(Resolution size) => size.width + " x " + size.height;

        private SliderInt AddVolume(VisualElement volumes, string name, string text, int volume, Action<int> keep)
        {
            var line = new VisualElement { name = name + "Line", pickingMode = PickingMode.Ignore };
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            line.style.height = ChromeTheme.Size.Field;

            Label label = ChromeTheme.Label(text, TextRole.Body, "Name");
            label.style.width = VolumeLabelWidth;
            label.style.flexShrink = 0f;

            var slider = new SliderInt(0, LobbySettings.LoudestVolume) { name = name };
            slider.style.flexGrow = 1f;
            slider.style.flexShrink = 1f;
            slider.style.minWidth = 0f;
            slider.style.marginLeft = 0f;
            slider.style.marginRight = ChromeTheme.Space.M;
            VisualElement fill = StyleSlider(slider);

            Label value = ChromeTheme.Label(string.Empty, TextRole.Body, "Value");
            value.style.width = VolumeValueWidth;
            value.style.flexShrink = 0f;
            value.style.unityTextAlign = TextAnchor.MiddleRight;
            value.style.color = ChromeTheme.Palette.Gold;

            void Show(int shown)
            {
                value.text = shown.ToString(System.Globalization.CultureInfo.InvariantCulture);
                fill.style.width = Length.Percent(shown);
            }

            slider.SetValueWithoutNotify(volume);
            Show(volume);
            slider.RegisterValueChangedCallback(changed =>
            {
                keep(changed.newValue);
                Show(changed.newValue);
                SoundDirector.Instance?.ApplyVolumes(_launch);
            });

            line.Add(label);
            line.Add(slider);
            line.Add(value);
            volumes.Add(line);

            return slider;
        }

        private static VisualElement StyleSlider(SliderInt slider)
        {
            VisualElement track = slider.Q(className: BaseSlider<int>.trackerUssClassName);
            track.style.backgroundColor = ChromeTheme.Palette.Well;
            ChromeTheme.Outline(track, ChromeTheme.Palette.TrimQuiet);
            ChromeTheme.Rounded(track, ChromeTheme.Size.Track * 0.5f);
            track.style.height = ChromeTheme.Size.Track;
            track.style.top = Length.Percent(50f);
            track.style.marginTop = -ChromeTheme.Size.Track * 0.5f;
            track.style.overflow = Overflow.Hidden;

            var fill = new VisualElement { name = "Fill", pickingMode = PickingMode.Ignore };
            fill.style.position = Position.Absolute;
            fill.style.left = 0f;
            fill.style.top = 0f;
            fill.style.bottom = 0f;
            fill.style.backgroundColor = ChromeTheme.Palette.Gold;
            track.Add(fill);

            VisualElement handle = slider.Q(className: BaseSlider<int>.draggerUssClassName);
            handle.style.backgroundColor = ChromeTheme.Palette.Text;
            ChromeTheme.Outline(handle, ChromeTheme.Palette.Gold, ChromeTheme.Border.Strong);
            ChromeTheme.Rounded(handle, ChromeTheme.Size.Handle * 0.5f);
            handle.style.width = ChromeTheme.Size.Handle;
            handle.style.height = ChromeTheme.Size.Handle;
            handle.style.top = Length.Percent(50f);
            handle.style.marginTop = -ChromeTheme.Size.Handle * 0.5f;

            return fill;
        }

        private void AddRow(VisualElement card, string name, string text, VisualElement control, string cost)
        {
            var row = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexStart;
            row.style.paddingTop = ChromeTheme.Space.L;
            row.style.paddingBottom = ChromeTheme.Space.L;
            row.style.borderTopWidth = _rows.Count == 0 ? 0f : ChromeTheme.Border.Hairline;
            row.style.borderTopColor = ChromeTheme.Palette.TrimQuiet;

            Label label = ChromeTheme.Label(ChromeTheme.Caps(text), TextRole.Caption, "Caption");
            label.style.width = ChromeTheme.Size.FormLabel;
            label.style.flexShrink = 0f;
            label.style.height = ChromeTheme.Size.Field;
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            label.style.color = ChromeTheme.Palette.Text;

            var field = new VisualElement { name = "Field", pickingMode = PickingMode.Ignore };
            field.style.flexGrow = 1f;
            field.style.flexShrink = 1f;

            StyleControl(control);

            Label costLabel = ChromeTheme.Label(cost, TextRole.Body, CostName);
            costLabel.style.marginTop = ChromeTheme.Space.S;
            costLabel.style.whiteSpace = WhiteSpace.Normal;

            field.Add(control);
            field.Add(costLabel);
            row.Add(label);
            row.Add(field);
            card.Add(row);

            _rows.Add(row);
        }

        private static void StyleControl(VisualElement control)
        {
            if (control.name == "Volumes")
            {
                return;
            }

            ChromeTheme.NoChrome(control);
            control.style.height = ChromeTheme.Size.Field;
            control.style.flexShrink = 0f;

            VisualElement input = control.Q(className: BaseField<string>.inputUssClassName) ?? control;

            ChromeTheme.NoChrome(input);
            ChromeTheme.Text(input, TextRole.Body);
            input.style.flexGrow = 1f;
            input.style.height = ChromeTheme.Size.Field;
            input.style.paddingLeft = ChromeTheme.Space.M;
            input.style.paddingRight = ChromeTheme.Space.M;
            ChromeTheme.Rounded(input, ChromeTheme.Radius.M);
            ChromeTheme.Outline(input, ChromeTheme.Palette.TrimQuiet);
            input.style.borderBottomColor = ChromeTheme.Palette.Highlight;

            bool dropdown = control is DropdownField;
            Color fill = dropdown ? ChromeTheme.Palette.Control : ChromeTheme.Palette.Well;
            ChromeTheme.Interactive(input, fill, ChromeTheme.Palette.ControlHover, ChromeTheme.Palette.ControlPress, ChromeTheme.Palette.Well, scales: false);

            foreach (TextElement text in input.Query<TextElement>().ToList())
            {
                ChromeTheme.Text(text, TextRole.Body);
                text.style.unityTextAlign = TextAnchor.MiddleLeft;
            }

            VisualElement arrow = control.Q(className: BasePopupField<string, string>.arrowUssClassName);

            if (arrow != null)
            {
                arrow.style.unityBackgroundImageTintColor = ChromeTheme.Palette.Gold;
            }

            if (dropdown)
            {
                ChromeTheme.DropdownMenus(control);
            }

            control.RegisterCallback<FocusInEvent>(_ => ChromeTheme.BorderColor(input, ChromeTheme.Palette.Trim));
            control.RegisterCallback<FocusOutEvent>(_ =>
            {
                ChromeTheme.BorderColor(input, ChromeTheme.Palette.TrimQuiet);
                input.style.borderBottomColor = ChromeTheme.Palette.Highlight;
            });
        }

        private static VisualElement Card()
        {
            VisualElement card = ChromeTheme.Panel("Settings");
            card.pickingMode = PickingMode.Ignore;
            card.style.width = ChromeTheme.Size.Form;
            card.style.maxHeight = Length.Percent(100f);
            return card;
        }
    }
}
