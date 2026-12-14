using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class MainMenu : MonoBehaviour
    {
        public const string StartLabel = "Play solo";

        public const string LobbyLabel = "Play in a lobby";

        public const string ResumeLabel = "Resume";

        public const string SettingsLabel = "Settings";

        public const string QuitLabel = "Quit";

        private const int PanelSortingOrder = 4;

        private const float ButtonWidth = 420f;

        private const float ButtonHeight = 72f;

        private const int ButtonFontSize = 32;

        private const int ReasonFontSize = 22;

        private MatchRoot _root;

        private ulong _seed;

        private MatchArt _art;

        private LaunchSettings _launch;

        private PanelSettings _panel;

        private VisualElement _screen;

        public Button StartButton { get; private set; }

        public Button LobbyButton { get; private set; }

        public Label LobbyReason { get; private set; }

        public Button SettingsButton { get; private set; }

        public Button QuitButton { get; private set; }

        public SettingsScreen Settings { get; private set; }

        public UIDocument Document { get; private set; }

        public bool IsShown => _screen.style.display != DisplayStyle.None;

        private bool RunIsGoing => _root.Loop != null;

        public static MainMenu Build(MatchRoot root, ulong seed, MatchArt art, LaunchSettings launch)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (art == null) throw new ArgumentNullException(nameof(art));
            if (launch == null) throw new ArgumentNullException(nameof(launch));

            var host = new GameObject("MainMenu");
            host.transform.SetParent(root.transform, worldPositionStays: false);

            var menu = host.AddComponent<MainMenu>();
            menu._root = root;
            menu._seed = seed;
            menu._art = art;
            menu._launch = launch;
            menu.Assemble(host.AddComponent<UIDocument>());

            return menu;
        }

        public void StartRun()
        {
            Show(false);
            _root.BeginRun(_seed, _launch.LobbyFolder, _art);
        }

        public void StartLobbyRun()
        {
            LobbySeat seat = _launch.Seat();

            if (seat == null || RunIsGoing)
            {
                FollowLobby();

                return;
            }

            Show(false);
            _root.BeginLobbyRun(_seed, seat, _art);
        }

        public void Pause()
        {
            StartButton.text = ResumeLabel;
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
        }

        public void Resume() => Show(false);

        public void OpenSettings()
        {
            Show(false);
            Settings.Open();
        }

        public void Quit() => Application.Quit();

        private void Update()
        {
            if (RunIsGoing && EscapePressed())
            {
                Escape();
            }

            if (_root.Pointer != null)
            {
                _root.Pointer.enabled = !Settings.IsShown && !IsShown;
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
            _screen.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

            if (shown)
            {
                FollowLobby();
            }
        }

        private void Assemble(UIDocument document)
        {
            _panel = RuntimePanel.Settings("Main menu panel", PanelSortingOrder);

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _screen = RuntimePanel.Backdrop("Menu");
            document.rootVisualElement.Add(_screen);

            StartButton = AddButton(_screen, "Start", StartLabel, StartOrResume);
            LobbyButton = AddButton(_screen, "Lobby", LobbyLabel, StartLobbyRun);
            LobbyReason = new Label { name = "LobbyReason", pickingMode = PickingMode.Ignore };
            LobbyReason.style.color = RuntimePanel.LabelColor;
            LobbyReason.style.fontSize = ReasonFontSize;
            LobbyReason.style.maxWidth = ButtonWidth * 2f;
            LobbyReason.style.whiteSpace = WhiteSpace.Normal;
            LobbyReason.style.unityTextAlign = TextAnchor.MiddleCenter;
            LobbyReason.style.marginTop = -RuntimePanel.ControlGap / 2f;
            LobbyReason.style.marginBottom = RuntimePanel.ControlGap;
            _screen.Add(LobbyReason);
            SettingsButton = AddButton(_screen, "Settings", SettingsLabel, OpenSettings);
            QuitButton = AddButton(_screen, "Quit", QuitLabel, Quit);
            _screen.Add(Unsigned.Mark(StartLabel + ", " + LobbyLabel + ", " + ResumeLabel + ", " + SettingsLabel + ", " + QuitLabel));

            Settings = SettingsScreen.Build(_root.transform, _launch);
            Settings.Closed += () => Show(true);

            FollowLobby();
        }

        private static Button AddButton(VisualElement screen, string name, string text, Action pressed)
        {
            Button button = RuntimePanel.ControlButton(name, text, pressed, ButtonWidth, ButtonHeight, ButtonFontSize);
            button.style.marginBottom = RuntimePanel.ControlGap;
            screen.Add(button);

            return button;
        }
    }
}
