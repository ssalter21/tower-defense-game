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

        private RunLoop _loop;

        private PanelSettings _panel;

        private VisualElement _screen;

        private VisualElement _card;

        private VisualElement _players;

        private string _listed;

        private bool _shown;

        private bool _everyoneIn;

        public Label Title { get; private set; }

        public Label Done { get; private set; }

        public Label Waiting { get; private set; }

        public Label Joining { get; private set; }

        public Label Problem { get; private set; }

        public Label Folder { get; private set; }

        public Button Back { get; private set; }

        public UIDocument Document { get; private set; }

        public VisualElement Players => _players;

        public bool IsShown => _shown;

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

            if (shown != _shown)
            {
                _shown = shown;
                ChromeMotion.Show(_screen, shown, 0f);

                if (shown)
                {
                    _card.style.display = DisplayStyle.None;
                    ChromeMotion.Show(_card, true);
                }
            }

            if (!shown)
            {
                return;
            }

            LobbySession lobby = _loop.Lobby;
            LobbyBarrier barrier = lobby.Barrier;
            bool everyoneIn = lobby.Step == LobbyStep.Settling || lobby.Step == LobbyStep.Ready;

            if (everyoneIn && !_everyoneIn)
            {
                SoundDirector.Play(Sound.EveryoneIn);
            }

            _everyoneIn = everyoneIn;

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

            bool listing = lobby.Step != LobbyStep.Writing
                && lobby.Step != LobbyStep.Settling
                && lobby.Step != LobbyStep.Ready
                && lobby.Done.Count > 0;

            List(listing ? lobby.Done : Array.Empty<string>(), Waiting.text.Length > 0 ? barrier.WaitingFor : Array.Empty<string>(), lobby.Stage, lobby.Lobby.Me);

            Show(Done, !listing);
            Show(Waiting, false);
            Show(Joining, true);
            Show(Problem, true);
        }

        private void List(IReadOnlyList<string> done, IReadOnlyList<string> building, int stage, string me)
        {
            string listed = string.Join("\n", done) + "\t" + string.Join("\n", building) + "\t" + Number(stage) + "\t" + me;

            if (listed == _listed)
            {
                return;
            }

            _listed = listed;
            _players.Clear();

            if (done.Count > 0)
            {
                _players.Add(Group(DonePrefix + Number(stage), done, me, true));
            }

            if (building.Count > 0)
            {
                _players.Add(Group(StillBuildingPrefix.TrimEnd(' ', ':'), building, me, false));
            }

            _players.style.display = _players.childCount == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static VisualElement Group(string caption, IReadOnlyList<string> players, string me, bool done)
        {
            var group = new VisualElement { name = done ? "DoneGroup" : "BuildingGroup", pickingMode = PickingMode.Ignore };
            group.style.flexGrow = 1f;
            group.style.flexBasis = 0f;
            group.style.maxWidth = ChromeTheme.Size.Sheet * 0.5f - ChromeTheme.Space.XXL;
            group.style.marginLeft = ChromeTheme.Space.S;
            group.style.marginRight = ChromeTheme.Space.S;

            Label head = ChromeTheme.Label(ChromeTheme.Caps(caption), TextRole.Caption, "Caption");
            head.style.marginBottom = ChromeTheme.Space.S;
            group.Add(head);

            foreach (string player in players)
            {
                group.Add(PlayerRow(player, player == me, done));
            }

            return group;
        }

        private static VisualElement PlayerRow(string player, bool mine, bool done)
        {
            var row = new VisualElement { name = mine ? "Mine" : "Player", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = ChromeTheme.Size.Row;
            row.style.marginBottom = ChromeTheme.Space.XS;
            row.style.paddingLeft = ChromeTheme.Space.M;
            row.style.paddingRight = ChromeTheme.Space.M;
            row.style.backgroundColor = mine ? ChromeTheme.Fade(ChromeTheme.Palette.MineDeep, 0.55f) : ChromeTheme.Palette.Raised;
            ChromeTheme.Rounded(row, ChromeTheme.Radius.M);
            ChromeTheme.Outline(row, mine ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.Highlight);

            var dot = new VisualElement { name = "Dot", pickingMode = PickingMode.Ignore };
            dot.style.width = ChromeTheme.Space.S;
            dot.style.height = ChromeTheme.Space.S;
            dot.style.marginRight = ChromeTheme.Space.M;
            dot.style.flexShrink = 0f;
            dot.style.backgroundColor = done ? ChromeTheme.Palette.Gold : ChromeTheme.Palette.TextDim;
            ChromeTheme.Rounded(dot, ChromeTheme.Radius.Pill);
            row.Add(dot);

            Label name = ChromeTheme.Label(player, TextRole.Body, "Name");
            name.style.flexGrow = 1f;
            name.style.flexShrink = 1f;
            name.style.overflow = Overflow.Hidden;
            name.style.textOverflow = TextOverflow.Ellipsis;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            name.style.color = mine ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.Text;
            name.style.unityFontStyleAndWeight = mine ? FontStyle.Bold : FontStyle.Normal;
            row.Add(name);

            if (mine)
            {
                Label you = ChromeTheme.Label(ScoreSheet.YouMark, TextRole.Small, "You");
                you.style.color = ChromeTheme.Palette.Mine;
                you.style.flexShrink = 0f;
                you.style.marginLeft = ChromeTheme.Space.S;
                row.Add(you);
            }

            return row;
        }

        private void Update() => Follow();

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private static void Show(Label line, bool allowed) =>
            line.style.display = !allowed || line.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;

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

            _card = ChromeTheme.Panel("WaitCard");
            _card.pickingMode = PickingMode.Ignore;
            _card.style.width = ChromeTheme.Size.Sheet;
            _card.style.maxHeight = Length.Percent(100f);
            _card.style.alignItems = Align.Center;
            _screen.Add(_card);

            Title = AddLine(_card, "Title", TextRole.Title);
            Done = AddLine(_card, "Done", TextRole.Body);
            Done.style.color = ChromeTheme.Palette.TextMuted;

            _players = new VisualElement { name = "Players", pickingMode = PickingMode.Ignore };
            _players.style.flexDirection = FlexDirection.Row;
            _players.style.alignSelf = Align.Stretch;
            _players.style.justifyContent = Justify.Center;
            _players.style.marginTop = ChromeTheme.Space.XL;
            _players.style.display = DisplayStyle.None;
            _card.Add(_players);

            Waiting = AddLine(_card, "WaitingFor", TextRole.Body);
            Joining = AddLine(_card, "Joining", TextRole.Body);
            Joining.style.color = ChromeTheme.Palette.Gold;
            Joining.style.marginTop = ChromeTheme.Space.L;
            Problem = AddLine(_card, "Problem", TextRole.Body);
            Problem.style.color = ChromeTheme.Palette.Danger;
            Folder = AddLine(_card, "Folder", TextRole.Body);
            Folder.style.color = ChromeTheme.Palette.TextDim;
            Folder.style.marginTop = ChromeTheme.Space.XL;

            Back = ChromeTheme.Button("Back", BackLabel, () => _loop.LeaveTheLobby(), ButtonRole.Secondary, ChromeTheme.Size.Menu * 0.7f);
            Back.style.marginTop = ChromeTheme.Space.L;
            _card.Add(Back);

            _card.Add(Unsigned.Quiet(string.Join(", ", WaitingTitle, PlayingTitle, StoppedTitle, BackLabel)));
        }

        private static Label AddLine(VisualElement card, string name, TextRole role)
        {
            Label line = ChromeTheme.Label(string.Empty, role, name);
            line.style.marginTop = ChromeTheme.Space.S;
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(line);

            return line;
        }
    }
}
