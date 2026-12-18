using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class MainMenu : MonoBehaviour
    {
        public const string Title = "Tower Defense";

        public const string StartLabel = "Play solo";

        public const string LobbyLabel = "Play in a lobby";

        public const string ResumeLabel = "Resume";

        public const string SettingsLabel = "Settings";

        public const string QuitLabel = "Quit";

        private const int PanelSortingOrder = 4;

        private MatchRoot _root;

        private Func<ulong> _seeds;

        private MatchArt _art;

        private LaunchSettings _launch;

        private PanelSettings _panel;

        private VisualElement _screen;

        private VisualElement _column;

        private VisualElement _heading;

        private bool _shown = true;

        public Button StartButton { get; private set; }

        public Button LobbyButton { get; private set; }

        public Label LobbyReason { get; private set; }

        public Button PuzzlesButton { get; private set; }

        public PuzzleList Puzzles { get; private set; }

        public static bool OpenPuzzlesNext { get; set; }

        public Button SettingsButton { get; private set; }

        public Button QuitButton { get; private set; }

        public SettingsScreen Settings { get; private set; }

        public UIDocument Document { get; private set; }

        public Label TitleText { get; private set; }

        public Label BoardText { get; private set; }

        public bool IsShown => _shown;

        private bool RunIsGoing => _root.Loop != null;

        public static MainMenu Build(MatchRoot root, ulong seed, MatchArt art, LaunchSettings launch) =>
            Build(root, () => seed, art, launch);

        public static MainMenu Build(MatchRoot root, Func<ulong> seeds, MatchArt art, LaunchSettings launch)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (seeds == null) throw new ArgumentNullException(nameof(seeds));
            if (art == null) throw new ArgumentNullException(nameof(art));
            if (launch == null) throw new ArgumentNullException(nameof(launch));

            var host = new GameObject("MainMenu");
            host.transform.SetParent(root.transform, worldPositionStays: false);

            var menu = host.AddComponent<MainMenu>();
            menu._root = root;
            menu._seeds = seeds;
            menu._art = art;
            menu._launch = launch;
            menu.Assemble(host.AddComponent<UIDocument>());

            if (OpenPuzzlesNext)
            {
                OpenPuzzlesNext = false;
                menu.OpenPuzzles();
            }

            return menu;
        }

        public void StartRun()
        {
            Show(false);
            _root.BeginRun(_seeds(), _launch.LobbyFolder, _art, generatedMap: true);
        }

        public void StartLobbyRun()
        {
            LobbySeat seat = _launch.Seat();

            if (seat == null || RunIsGoing)
            {
                FollowLobby();

                return;
            }

            ulong? seed = new LobbyDirectory(seat.Folder).Seed(_seeds);

            if (!seed.HasValue)
            {
                FollowLobby();

                return;
            }

            Show(false);
            _root.BeginLobbyRun(seed.Value, seat, _art, generatedMap: true);
        }

        public void Pause()
        {
            StartButton.text = ResumeLabel;
            _heading.style.display = DisplayStyle.None;
            _screen.style.backgroundColor = ChromeTheme.Palette.Scrim;
            Show(true);
        }

        public void FollowLobby()
        {
            bool going = RunIsGoing;
            string problem = going ? null : _launch.LobbyProblem;

            LobbyButton.style.display = going ? DisplayStyle.None : DisplayStyle.Flex;
            LobbyButton.SetEnabled(problem == null);
            LobbyReason.text = problem ?? string.Empty;
            LobbyReason.style.display = problem == null ? DisplayStyle.None : DisplayStyle.Flex;
            bool seeded = going && _root.Loop.Puzzle == null;
            BoardText.text = seeded ? RunSeeds.Shown(_root.Loop.Run.Seed) : string.Empty;
            BoardText.style.display = seeded ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Resume() => Show(false);

        public void OpenPuzzles()
        {
            if (RunIsGoing)
            {
                OpenPuzzlesNext = true;
                _root.ReturnToMenu();

                return;
            }

            Show(false);
            Puzzles.Open();
        }

        public void PlayPuzzle(PuzzleEntry entry)
        {
            Show(false);
            _root.BeginPuzzle(entry, _art);
        }

        public void OpenSettings()
        {
            Show(false);
            Settings.Open();
        }

        public void Quit() => Application.Quit();

        private void Update()
        {
            if (EscapePressed() && (RunIsGoing || Puzzles.IsShown))
            {
                Escape();
            }

            if (_root.Pointer != null)
            {
                _root.Pointer.enabled = !Settings.IsShown && !IsShown && !Puzzles.IsShown;
            }
        }

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private static bool EscapePressed() =>
            Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        public void Escape()
        {
            if (Settings.IsShown)
            {
                Settings.Close();
            }
            else if (Puzzles.IsShown)
            {
                Puzzles.Close();
            }
            else if (IsShown)
            {
                Resume();
            }
            else if (_root.Pointer == null || !_root.Pointer.Dismiss())
            {
                Pause();
            }
        }

        private void StartOrResume()
        {
            if (RunIsGoing)
            {
                Resume();
            }
            else
            {
                StartRun();
            }
        }

        private void Show(bool shown)
        {
            bool rising = shown && !_shown;
            _shown = shown;
            ChromeMotion.Show(_screen, shown, 0f);

            if (!shown)
            {
                return;
            }

            if (rising)
            {
                _column.style.display = DisplayStyle.None;
                ChromeMotion.Show(_column, true);
            }

            FollowLobby();
        }

        private void Assemble(UIDocument document)
        {
            _panel = RuntimePanel.Settings("Main menu panel", PanelSortingOrder);

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _screen = RuntimePanel.Backdrop("Menu");
            _screen.style.backgroundColor = ChromeTheme.Palette.ScrimLight;
            document.rootVisualElement.Add(_screen);

            _column = new VisualElement { name = "MenuColumn", pickingMode = PickingMode.Ignore };
            _column.style.alignItems = Align.Center;
            _screen.Add(_column);

            _heading = Heading();
            _column.Add(_heading);

            VisualElement sheet = ChromeTheme.Panel("MenuSheet");
            sheet.pickingMode = PickingMode.Ignore;
            sheet.style.width = ChromeTheme.Size.MenuSheet;
            ChromeTheme.Pad(sheet, ChromeTheme.Space.XXL, ChromeTheme.Space.XXXL);
            sheet.style.alignItems = Align.Stretch;
            _column.Add(sheet);

            StartButton = AddButton(sheet, "Start", StartLabel, StartOrResume, ButtonRole.Primary);
            LobbyButton = AddButton(sheet, "Lobby", LobbyLabel, StartLobbyRun, ButtonRole.Secondary);
            LobbyReason = ChromeTheme.Label(string.Empty, TextRole.Small, "LobbyReason");
            LobbyReason.style.whiteSpace = WhiteSpace.Normal;
            LobbyReason.style.unityTextAlign = TextAnchor.MiddleCenter;
            LobbyReason.style.marginTop = -ChromeTheme.Space.S;
            LobbyReason.style.marginBottom = ChromeTheme.Space.M;
            sheet.Add(LobbyReason);
            PuzzlesButton = AddButton(sheet, "Puzzles", PuzzleWords.MenuLabel, OpenPuzzles, ButtonRole.Secondary);
            SettingsButton = AddButton(sheet, "Settings", SettingsLabel, OpenSettings, ButtonRole.Secondary);
            QuitButton = AddButton(sheet, "Quit", QuitLabel, Quit, ButtonRole.Secondary);
            QuitButton.style.marginBottom = 0f;

            Label mark = Unsigned.Quiet(Title + ", " + StartLabel + ", " + LobbyLabel + ", " + ResumeLabel + ", " + SettingsLabel + ", " + QuitLabel + ", " + RunSeeds.BoardWord.Trim());
            mark.style.width = ChromeTheme.Size.Sheet;
            ChromeTheme.OverScene(mark);
            _column.Add(mark);

            BoardText = ChromeTheme.Label(string.Empty, TextRole.Small, "Board");
            BoardText.style.unityTextAlign = TextAnchor.MiddleCenter;
            BoardText.style.marginTop = ChromeTheme.Space.S;
            ChromeTheme.OverScene(BoardText);
            _column.Add(BoardText);

            Settings = SettingsScreen.Build(_root.transform, _launch);
            Settings.Closed += () => Show(true);

            Puzzles = PuzzleList.Build(
                _root.transform,
                PuzzleShelf.SolutionsIn(_launch.LobbyFolder),
                PuzzleShelf.PlayerOf(_launch),
                PlayPuzzle);
            Puzzles.Closed += () => Show(true);

            FollowLobby();
        }

        private VisualElement Heading()
        {
            var heading = new VisualElement { name = "Heading", pickingMode = PickingMode.Ignore };
            heading.style.alignItems = Align.Center;
            heading.style.marginBottom = ChromeTheme.Space.XXL;

            TitleText = ChromeTheme.Label(ChromeTheme.Caps(Title), TextRole.Display, "Title");
            TitleText.style.paddingLeft = ChromeTheme.Type.DisplayTracking;
            ChromeTheme.OverScene(TitleText);
            heading.Add(TitleText);

            var rule = new VisualElement { name = "Rule", pickingMode = PickingMode.Ignore };
            rule.style.width = ChromeTheme.Size.RuleWidth;
            rule.style.height = ChromeTheme.Size.Rule;
            rule.style.marginTop = ChromeTheme.Space.S;
            rule.style.backgroundColor = ChromeTheme.Palette.Trim;
            ChromeTheme.Rounded(rule, ChromeTheme.Radius.Pill);
            heading.Add(rule);

            return heading;
        }

        private static Button AddButton(VisualElement sheet, string name, string text, Action pressed, ButtonRole role)
        {
            Button button = ChromeTheme.Button(name, text, pressed, role, -1f, ChromeTheme.Size.ButtonHeightLarge);
            button.style.fontSize = ChromeTheme.Type.Heading;
            button.style.marginBottom = ChromeTheme.Space.L;
            sheet.Add(button);

            return button;
        }
    }
}
