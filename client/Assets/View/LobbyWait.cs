using System;
using System.Collections.Generic;
using System.Globalization;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class LobbyWait : MonoBehaviour
    {
        public const string WaitingTitle = "Waiting for the others";

        public const string PlayingTitle = "Playing out the wave";

        public const string StoppedTitle = "The lobby stopped";

        public const string SavingLine = "Saving your round to the lobby folder.";

        public const string DonePrefix = "Done with wave ";

        public const string StillBuildingPrefix = "Still building: ";

        public const string OneMoreLine = "Waiting for 1 more player to join.";

        public const string FolderPrefix = "Lobby folder: ";

        public const string MatchesLeftPrefix = "Matches left to play: ";

        public const string BackLabel = "Back to menu";

        private const int PanelSortingOrder = 3;

        private const float CardWidth = 1000f;

        private const float CardPadding = 40f;

        private const int TitleSize = 40;

        private const int LineSize = 28;

        private const int SmallSize = 20;

        private const float BackWidth = 280f;

        private const float BackHeight = 64f;

        private static readonly Color CardColor = new Color(0.06f, 0.07f, 0.09f, 0.96f);

        private static readonly Color ProblemColor = new Color(1f, 0.62f, 0.45f, 1f);

        private static readonly Color QuietColor = new Color(0.62f, 0.66f, 0.72f, 1f);

        private RunLoop _loop;

        private PanelSettings _panel;

        private VisualElement _screen;

        public Label Title { get; private set; }

        public Label Done { get; private set; }

        public Label Waiting { get; private set; }

        public Label Joining { get; private set; }

        public Label Problem { get; private set; }

        public Label Folder { get; private set; }

        public Button Back { get; private set; }

        public UIDocument Document { get; private set; }

        public bool IsShown => _screen.style.display != DisplayStyle.None;

        public static string MorePlayersLine(int more) =>
            more == 1
                ? OneMoreLine
                : "Waiting for " + more.ToString(CultureInfo.InvariantCulture) + " more players to join.";

        public static LobbyWait Build(Transform parent, RunLoop loop)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (loop == null) throw new ArgumentNullException(nameof(loop));

            var host = new GameObject("LobbyWait");
            host.transform.SetParent(parent, worldPositionStays: false);

            var wait = host.AddComponent<LobbyWait>();
            wait._loop = loop;
            wait.Assemble(host.AddComponent<UIDocument>());

            return wait;
        }

        public void Follow()
        {
            bool shown = _loop.Mode == RunMode.Waiting;

            _screen.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

            if (!shown)
            {
                return;
            }

            LobbySession lobby = _loop.Lobby;
            LobbyBarrier barrier = lobby.Barrier;

            Title.text = lobby.Step == LobbyStep.Stopped ? StoppedTitle
                : lobby.Step == LobbyStep.Settling || lobby.Step == LobbyStep.Ready ? PlayingTitle
                : WaitingTitle;

            Done.text = lobby.Step == LobbyStep.Writing ? SavingLine
                : lobby.Step == LobbyStep.Settling || lobby.Step == LobbyStep.Ready
                    ? MatchesLeftPrefix + Number(lobby.Lobby.MatchesToResolve - lobby.Lobby.MatchesResolved)
                : lobby.Done.Count > 0 ? DonePrefix + Number(lobby.Stage) + ": " + Names(lobby.Done, lobby.Lobby.Me)
                : string.Empty;

            bool waiting = lobby.Step == LobbyStep.Waiting && barrier != null && !barrier.IsClear;

            Waiting.text = waiting && barrier.WaitingFor.Count > 0
                ? StillBuildingPrefix + Names(barrier.WaitingFor, lobby.Lobby.Me)
                : string.Empty;

            Joining.text = waiting && barrier.MorePlayersNeeded > 0
                ? MorePlayersLine(barrier.MorePlayersNeeded)
                : string.Empty;

            Problem.text = lobby.Problem ?? string.Empty;
            Folder.text = FolderPrefix + lobby.Folder.Path;

            Show(Done);
            Show(Waiting);
            Show(Joining);
            Show(Problem);
        }

        private void Update() => Follow();

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private static void Show(Label line) =>
            line.style.display = line.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;

        private static string Names(IReadOnlyList<string> players, string me)
        {
            var names = new List<string>(players.Count);

            foreach (string player in players)
            {
                names.Add(player == me ? player + " " + ScoreSheet.YouMark : player);
            }

            return string.Join(", ", names);
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        private void Assemble(UIDocument document)
        {
            _panel = RuntimePanel.Settings("Lobby wait panel", PanelSortingOrder);

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _screen = RuntimePanel.Backdrop("LobbyWait");
            _screen.style.top = RunHeader.BarHeight;
            _screen.style.display = DisplayStyle.None;
            document.rootVisualElement.Add(_screen);

            var card = new VisualElement { name = "WaitCard" };
            card.style.width = CardWidth;
            card.style.paddingLeft = CardPadding;
            card.style.paddingRight = CardPadding;
            card.style.paddingTop = CardPadding;
            card.style.paddingBottom = CardPadding;
            card.style.backgroundColor = CardColor;
            card.style.alignItems = Align.Center;
            _screen.Add(card);

            Title = AddLine(card, "Title", TitleSize, RuntimePanel.LabelColor);
            Done = AddLine(card, "Done", LineSize, RuntimePanel.LabelColor);
            Waiting = AddLine(card, "WaitingFor", LineSize, RuntimePanel.LabelColor);
            Joining = AddLine(card, "Joining", LineSize, RuntimePanel.LabelColor);
            Problem = AddLine(card, "Problem", LineSize, ProblemColor);
            Folder = AddLine(card, "Folder", SmallSize, QuietColor);

            Back = RuntimePanel.ControlButton("Back", BackLabel, () => _loop.LeaveTheLobby(), BackWidth, BackHeight, LineSize);
            Back.style.marginTop = CardPadding;
            card.Add(Back);

            card.Add(Unsigned.Mark(string.Join(", ", WaitingTitle, PlayingTitle, StoppedTitle, BackLabel)));
        }

        private static Label AddLine(VisualElement card, string name, int size, Color color)
        {
            var line = new Label { name = name, pickingMode = PickingMode.Ignore };

            line.style.color = color;
            line.style.fontSize = size;
            line.style.marginTop = RuntimePanel.ControlGap;
            line.style.maxWidth = CardWidth - 2f * CardPadding;
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(line);

            return line;
        }
    }
}
