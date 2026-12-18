using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    /// <summary>
    /// The two views of the Offence and Defence Results Screen, and the control
    /// that moves between them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A round is two matches and this picks which one is drawn.</b> A wave
    /// is resolved against every opponent in both directions and both are
    /// scored — the offence is what feeds the purse, the defence is what health
    /// is spent on — so both fights have already happened by the time this bar
    /// is on screen. Pressing either button rebuilds a match that was resolved
    /// when the round was committed. See <see cref="RunLoop.Watch"/>, which is
    /// the whole of what a press does.
    /// </para>
    /// <para>
    /// <b>Defence is the default and it is the core loop.</b> You build towers,
    /// you press Done, and what you watch is those towers against somebody
    /// else's wave. Offence is the other half of the same round: the wave you
    /// composed, walking into somebody else's defence. It is reachable because
    /// it is already simulated and a player who spent a purse on a wave should
    /// be able to see what it did — but it is not what the screen opens on,
    /// which is #206.
    /// </para>
    /// <para>
    /// <b>The player's spelling and the simulation's are different on purpose.</b>
    /// The labels here are British — "Offence", "Defence" — like the rest of
    /// this project's prose. The simulation's identifiers are not:
    /// <c>Side.Attacking</c>, <c>Side.Defending</c> and <c>RoundOrders.Defense</c>
    /// are spelled the other way and stay that way, along with
    /// <c>content/defense.txt</c> and the golden files named after it. This bar
    /// is where the two meet, and the seam is cheaper than renaming a record
    /// format for a spelling.
    /// </para>
    /// <para>
    /// <b>It is not a mode and it is not a forecast.</b> Switching does not
    /// advance the run, does not touch the phase being composed and cannot
    /// reach the simulation with anything: what it asks for is a copy of a
    /// fight that is already over. ADR-0051.
    /// </para>
    /// <para>
    /// <b>Words, and no picture.</b> There is no icon, no glyph and no thumbnail
    /// standing in for a side — the same rule the wave bar and the tower palette
    /// live under, and the same open seam. No type ids on screen and none of the
    /// record's vocabulary either.
    /// </para>
    /// <para>
    /// <b>Built once and hidden rather than built per round.</b> The match under
    /// it is torn down and stood up again on every switch, so a bar that came
    /// and went with the match would be a bar destroying itself from inside its
    /// own button callback. It follows the loop instead, exactly as
    /// <see cref="RunHeader"/> does.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class ResultsSwitch : MonoBehaviour
    {
        /// <summary>What the button that shows your towers says.</summary>
        public const string DefenceLabel = "Defence";

        /// <summary>What the button that shows your wave says.</summary>
        public const string OffenceLabel = "Offence";

        public const string AgainstLabel = "Against";

        public const string OpponentName = "Opponent";

        private const float OpponentWidth = 200f;

        private readonly List<Button> _opponentButtons = new List<Button>();

        private readonly HashSet<Button> _hovered = new HashSet<Button>();

        private readonly Dictionary<Button, ChromeIcon> _icons = new Dictionary<Button, ChromeIcon>();

        private VisualElement _against;

        private const int PanelSortingOrder = 2;

        public const float BarHeight = ChromeTheme.Size.ButtonHeight + ChromeTheme.Space.S * 2f;

        private const float TabHeight = ChromeTheme.Size.ButtonHeight;

        private RunLoop _loop;

        private PanelSettings _panel;

        /// <summary>The row the two buttons sit in.</summary>
        private VisualElement _row;

        /// <summary>Your towers against an opponent's wave. The default.</summary>
        public Button Defence { get; private set; }

        /// <summary>Your wave against an opponent's defence.</summary>
        public Button Offence { get; private set; }

        /// <summary>The panel the row is drawn on.</summary>
        public UIDocument Document { get; private set; }

        /// <summary>
        /// Whether the row is on screen, which is exactly while a round is being
        /// watched.
        /// </summary>
        /// <remarks>
        /// A reader of the style rather than a second copy of it: a bool kept
        /// beside the display value could disagree with what is drawn, and the
        /// thing worth asserting is what is drawn.
        /// </remarks>
        public bool IsUp => _row.style.display == DisplayStyle.Flex;

        /// <summary>
        /// Builds the row under <paramref name="parent"/>, following
        /// <paramref name="loop"/>.
        /// </summary>
        public static ResultsSwitch Build(Transform parent, RunLoop loop)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (loop == null) throw new ArgumentNullException(nameof(loop));

            var host = new GameObject("ResultsSwitch");
            host.transform.SetParent(parent, worldPositionStays: false);

            var control = host.AddComponent<ResultsSwitch>();
            control.Assemble(host.AddComponent<UIDocument>(), loop);

            return control;
        }

        /// <summary>
        /// Puts the row back in step with the loop: up only while a round is
        /// being watched, and lit on whichever of the two is on screen.
        /// </summary>
        public void Follow()
        {
            bool watching = _loop.Mode == RunMode.Watching && _loop.Puzzle == null;

            _row.style.display = watching ? DisplayStyle.Flex : DisplayStyle.None;

            Paint(Defence, !_loop.WatchingAttack);
            Paint(Offence, _loop.WatchingAttack);

            FollowOpponents(watching);
        }

        private void FollowOpponents(bool watching)
        {
            IReadOnlyList<string> opponents = _loop.Opponents;
            bool choosing = watching && _against != null && opponents.Count > 1;

            if (_against == null)
            {
                return;
            }

            _against.style.display = choosing ? DisplayStyle.Flex : DisplayStyle.None;

            if (!choosing)
            {
                return;
            }

            if (!SameNames(opponents))
            {
                RebuildOpponents(opponents);
            }

            for (int index = 0; index < _opponentButtons.Count; index++)
            {
                Paint(_opponentButtons[index], index == _loop.Opponent);
            }
        }

        private bool SameNames(IReadOnlyList<string> opponents)
        {
            if (opponents.Count != _opponentButtons.Count)
            {
                return false;
            }

            for (int index = 0; index < opponents.Count; index++)
            {
                if (_opponentButtons[index].tooltip != opponents[index])
                {
                    return false;
                }
            }

            return true;
        }

        private void RebuildOpponents(IReadOnlyList<string> opponents)
        {
            foreach (Button button in _opponentButtons)
            {
                _icons.Remove(button);
                _hovered.Remove(button);
                button.parent.RemoveFromHierarchy();
            }

            _opponentButtons.Clear();

            for (int index = 0; index < opponents.Count; index++)
            {
                int opponent = index;
                Button button = AddButton(_against, OpponentName + index, opponents[index], IconKind.Opponent, () => _loop.Pick(opponent));

                button.tooltip = opponents[index];
                button.style.maxWidth = OpponentWidth;
                button.style.overflow = Overflow.Hidden;
                button.style.textOverflow = TextOverflow.Ellipsis;
                button.style.whiteSpace = WhiteSpace.NoWrap;
                _opponentButtons.Add(button);
            }
        }

        public IReadOnlyList<Button> OpponentButtons => _opponentButtons;

        private void Update() => Follow();

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private void Assemble(UIDocument document, RunLoop loop)
        {
            _loop = loop;
            _panel = RuntimePanel.Settings("Results panel", PanelSortingOrder);

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _row = Row();
            document.rootVisualElement.Add(_row);

            // Defence first, because it is what the screen opens on and what
            // the health beside it is spent on. The screen's name reads the
            // other way round; the order the player presses them in follows the
            // default rather than the title.
            Defence = AddButton(_row, DefenceLabel, DefenceLabel, IconKind.Defence, () => loop.Watch(attacking: false));
            Offence = AddButton(_row, OffenceLabel, OffenceLabel, IconKind.Offence, () => loop.Watch(attacking: true));

            if (!loop.InLobby)
            {
                Follow();

                return;
            }

            _against = new VisualElement { name = "Against", pickingMode = PickingMode.Ignore };
            _against.style.flexDirection = FlexDirection.Row;
            _against.style.alignItems = Align.Center;

            VisualElement divider = ChromeTheme.Divider();
            divider.style.marginLeft = ChromeTheme.Space.S;
            divider.style.marginRight = ChromeTheme.Space.L;
            _against.Add(divider);

            Label against = ChromeTheme.Label(ChromeTheme.Caps(AgainstLabel), TextRole.Caption, "AgainstCaption");
            against.style.marginRight = ChromeTheme.Space.M;
            _against.Add(against);
            _row.Add(_against);

            Follow();
        }

        private static VisualElement Row()
        {
            var row = new VisualElement { name = "Results" };

            ChromeTheme.Surface(row);
            ChromeTheme.DropShadow(row, ChromeTheme.Radius.L);
            ChromeTheme.Pad(row, ChromeTheme.Space.S, ChromeTheme.Space.S);
            row.style.position = Position.Absolute;
            row.style.left = RuntimePanel.Margin;
            row.style.top = RunHeader.BarHeight;
            row.style.height = BarHeight;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;

            return row;
        }

        private Button AddButton(VisualElement row, string name, string label, IconKind kind, Action pressed)
        {
            var button = new Button(pressed) { name = name, text = label };

            ChromeTheme.NoChrome(button);
            ChromeTheme.Text(button, TextRole.Label);
            button.style.height = TabHeight;
            button.style.flexShrink = 0f;
            button.style.paddingLeft = ChromeTheme.Space.M + ChromeTheme.Size.Icon + ChromeTheme.Space.S;
            button.style.paddingRight = ChromeTheme.Space.L;
            button.style.marginRight = ChromeTheme.Space.XS;
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            ChromeTheme.Rounded(button, ChromeTheme.Radius.M);
            button.style.borderBottomLeftRadius = 0f;
            button.style.borderBottomRightRadius = 0f;
            button.style.borderBottomWidth = ChromeTheme.Size.Underline;
            ChromeMotion.Transitions(button, ChromeTheme.Motion.Fast, "background-color", "color", "border-bottom-color");

            var tab = new VisualElement { name = name + "Tab", pickingMode = PickingMode.Ignore };
            tab.style.flexShrink = 0f;
            tab.style.marginRight = ChromeTheme.Space.XS;
            button.style.marginRight = 0f;
            tab.Add(button);

            ChromeIcon icon = ChromeIcons.Of(kind, ChromeTheme.Size.Icon, ChromeTheme.Palette.TextMuted);
            icon.style.position = Position.Absolute;
            icon.style.left = ChromeTheme.Space.M;
            icon.style.top = (TabHeight - ChromeTheme.Size.Underline - ChromeTheme.Size.Icon) * 0.5f;
            tab.Add(icon);
            _icons[button] = icon;

            button.RegisterCallback<PointerEnterEvent>(_ => _hovered.Add(button));
            button.RegisterCallback<PointerLeaveEvent>(_ => _hovered.Remove(button));

            row.Add(tab);

            return button;
        }

        private void Paint(Button tab, bool lit)
        {
            tab.style.backgroundColor = lit
                ? ChromeTheme.Palette.Raised
                : _hovered.Contains(tab) ? ChromeTheme.Palette.Highlight : ChromeTheme.Palette.Clear;
            tab.style.color = lit ? ChromeTheme.Palette.Text : ChromeTheme.Palette.TextMuted;
            tab.style.borderBottomColor = lit ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.Clear;

            if (_icons.TryGetValue(tab, out ChromeIcon icon))
            {
                icon.Tint = lit ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.TextMuted;
            }
        }
    }
}
