using System;
using System.Collections.Generic;
using System.Globalization;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class ScoreSheet : MonoBehaviour
    {
        public const string YouMark = "(you)";

        public const string WavePrefix = "Wave ";

        public const string OverTitle = "The run is over";

        public const string ThisWaveLabel = "This wave";

        public const string SoFarLabel = "The run so far";

        public const string WholeRunLabel = "The whole run";

        public const string HigherIsBetter = "Higher is better";

        public const string LowerIsBetter = "Lower is better";

        public const string MetricName = "Metric";

        public const string BarName = "Bar";

        public const string PlayerName = "Player";

        public const string FillName = "Fill";

        public const string ValueName = "Value";

        public const string DirectionName = "Direction";

        private const int PanelSortingOrder = 3;

        private const float MetricWidth = 420f;

        private const float NameWidth = 156f;

        private const float YouWidth = 44f;

        private const float ValueWidth = 76f;

        public const float RowHeight = ChromeTheme.Size.Row - ChromeTheme.Space.XS;

        private readonly List<VisualElement> _metrics = new List<VisualElement>();

        private RunLoop _loop;

        private PanelSettings _panel;

        private VisualElement _screen;

        private ScrollView _sections;

        private LobbyScore _drawn;

        private PuzzleVerdict _drawnVerdict;

        private RunMode _drawnMode;

        private int _drawnRound = -1;

        private bool _drawnOnce;

        private bool _shown;

        public Label Title { get; private set; }

        public Label Subtitle { get; private set; }

        public Label Picks { get; private set; }

        public IReadOnlyList<VisualElement> Metrics => _metrics;

        public VisualElement Sheet { get; private set; }

        public UIDocument Document { get; private set; }

        public TowerReviewSection Towers { get; private set; }

        public WaveReviewSection Wave { get; private set; }

        public OrderReviewSection Orders { get; private set; }

        public Run Reviewing { get; set; }

        public PuzzleResult PuzzleResult { get; private set; }

        public ScrollView Sections => _sections;

        public bool IsShown => _shown;

        public static ScoreSheet Build(Transform parent, RunLoop loop)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (loop == null) throw new ArgumentNullException(nameof(loop));

            var host = new GameObject("ScoreSheet");
            host.transform.SetParent(parent, worldPositionStays: false);

            var sheet = host.AddComponent<ScoreSheet>();
            sheet._loop = loop;
            sheet.Assemble(host.AddComponent<UIDocument>());

            return sheet;
        }

        public static string Direction(LobbyMetric metric) => metric.LowerIsBetter ? LowerIsBetter : HigherIsBetter;

        public static string Heading(LobbyMetric metric) =>
            metric.Name.Length == 0
                ? metric.Name
                : char.ToUpperInvariant(metric.Name[0]) + metric.Name.Substring(1);

        public static string Value(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

        public static string Value(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

        public void Follow()
        {
            RunMode mode = _loop.Mode;
            bool shown = mode == RunMode.Scoring || (mode == RunMode.Over && _loop.InLobby);

            if (shown != _shown)
            {
                _shown = shown;
                ChromeMotion.Show(_screen, shown, 0f);

                if (shown)
                {
                    Sheet.style.display = DisplayStyle.None;
                    ChromeMotion.Show(Sheet, true);
                    SoundDirector.Play(Sound.BarLand);
                }
            }

            Run reviewed = Reviewing ?? _loop.Run;

            if (!shown
                || (_drawnOnce
                    && ReferenceEquals(_drawn, _loop.Score)
                    && _drawnMode == mode
                    && _drawnRound == reviewed.Round
                    && ReferenceEquals(_drawnVerdict, _loop.Verdict)))
            {
                return;
            }

            Redraw(mode, _loop.Score);
        }

        public void Redraw() => Redraw(_loop.Mode, _loop.Score);

        private void Update() => Follow();

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private void Redraw(RunMode mode, LobbyScore score)
        {
            Run reviewed = Reviewing ?? _loop.Run;

            _drawn = score;
            _drawnVerdict = _loop.Verdict;
            _drawnMode = mode;
            _drawnRound = reviewed.Round;
            _drawnOnce = true;
            _metrics.Clear();
            _sections.Clear();

            bool over = mode == RunMode.Over;

            Title.text = over ? OverTitle : WavePrefix + _loop.Run.Round.ToString(CultureInfo.InvariantCulture);
            Subtitle.text = over ? _loop.LobbyEnding : _loop.ScoreProblem ?? string.Empty;
            Subtitle.style.display = Subtitle.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            Picks.text = ModifierWords.Held(reviewed.Picks, reviewed.Modifiers);
            Picks.style.display = Picks.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;

            if (_loop.Puzzle != null && _loop.Verdict != null)
            {
                Puzzle puzzle = _loop.Puzzle.Puzzle;

                Title.text = PuzzleResult.Heading(_loop.Verdict);
                Title.style.color = _loop.Verdict.Solved ? ChromeTheme.Palette.Text : ChromeTheme.Palette.Danger;
                Subtitle.text = PuzzleWords.Title(puzzle) + "  ·  " + PuzzleWords.Label(puzzle) + "  ·  " + PuzzleWords.Banner(puzzle);
                Subtitle.style.display = DisplayStyle.Flex;
                _sections.Add(PuzzleResult.Root);
                PuzzleResult.Follow(_loop);
                AddTowers(reviewed);

                return;
            }

            if (score == null)
            {
                if (over && _loop.ScoreProblem != null)
                {
                    Subtitle.text = _loop.LobbyEnding + "\n" + _loop.ScoreProblem;
                }

                AddTowers(reviewed);

                return;
            }

            if (!over)
            {
                AddSection(ThisWaveLabel, score.Round);
            }

            AddTowers(reviewed);
            AddSection(over ? WholeRunLabel : SoFarLabel, score.Run);
        }

        private void AddTowers(Run reviewed)
        {
            if (reviewed.Round == 0)
            {
                return;
            }

            _sections.Add(SectionHead(TowerReviewSection.SectionLabel));
            _sections.Add(Towers.Root);
            _sections.Add(SectionHead(WaveReviewSection.SectionLabel));
            _sections.Add(Wave.Root);
            _sections.Add(SectionHead(OrderWords.SectionLabel));
            _sections.Add(Orders.Root);
            Towers.Follow(reviewed);
        }

        private void AddSection(string label, IReadOnlyList<LobbyMetric> metrics)
        {
            _sections.Add(SectionHead(label));

            var row = new VisualElement { name = "Row", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.justifyContent = Justify.Center;
            row.style.flexShrink = 0f;
            _sections.Add(row);

            foreach (LobbyMetric metric in metrics)
            {
                VisualElement drawn = MetricCard(metric);
                row.Add(drawn);
                _metrics.Add(drawn);
            }
        }

        private static VisualElement SectionHead(string label)
        {
            var heading = new VisualElement { name = "SectionHead", pickingMode = PickingMode.Ignore };
            heading.style.flexDirection = FlexDirection.Row;
            heading.style.alignItems = Align.Center;
            heading.style.justifyContent = Justify.Center;
            heading.style.flexShrink = 0f;
            heading.style.marginTop = ChromeTheme.Space.L;
            heading.style.marginBottom = ChromeTheme.Space.M;
            heading.style.marginLeft = ChromeTheme.Space.M;
            heading.style.marginRight = ChromeTheme.Space.M;

            heading.Add(Rule());
            Label words = ChromeTheme.Label(ChromeTheme.Caps(label), TextRole.Caption, "Section");
            words.style.color = ChromeTheme.Palette.Gold;
            words.style.marginLeft = ChromeTheme.Space.L;
            words.style.marginRight = ChromeTheme.Space.L;
            heading.Add(words);
            heading.Add(Rule());

            return heading;
        }

        private static VisualElement Rule()
        {
            var rule = new VisualElement { name = "Rule", pickingMode = PickingMode.Ignore };
            rule.style.width = ChromeTheme.Size.RuleWidth;
            rule.style.height = ChromeTheme.Border.Strong;
            rule.style.backgroundColor = ChromeTheme.Palette.TrimQuiet;
            return rule;
        }

        private static VisualElement MetricCard(LobbyMetric metric)
        {
            var card = new VisualElement { name = MetricName, pickingMode = PickingMode.Ignore };
            card.style.width = MetricWidth;
            card.style.marginLeft = ChromeTheme.Space.M;
            card.style.marginRight = ChromeTheme.Space.M;
            card.style.marginBottom = ChromeTheme.Space.L;
            ChromeTheme.Pad(card, ChromeTheme.Space.M, ChromeTheme.Space.L);
            card.style.backgroundColor = ChromeTheme.Palette.Raised;
            ChromeTheme.Rounded(card, ChromeTheme.Radius.M);
            ChromeTheme.Outline(card, ChromeTheme.Palette.Highlight);
            card.style.borderTopColor = ChromeTheme.Palette.TrimQuiet;
            card.style.flexShrink = 0f;

            var head = new VisualElement { name = "Head", pickingMode = PickingMode.Ignore };
            head.style.flexDirection = FlexDirection.Row;
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.alignItems = Align.Center;
            head.style.marginBottom = ChromeTheme.Space.S;

            Label name = ChromeTheme.Label(Heading(metric), TextRole.Label, "Heading");

            Label direction = ChromeTheme.Label(ChromeTheme.Caps(Direction(metric)), TextRole.Caption, DirectionName);
            direction.style.color = ChromeTheme.Palette.TextDim;

            head.Add(name);
            head.Add(direction);
            card.Add(head);

            int most = 0;

            foreach (LobbyBar bar in metric.Bars)
            {
                most = Math.Max(most, bar.Value);
            }

            foreach (LobbyBar bar in metric.Bars)
            {
                card.Add(BarRow(bar, most));
            }

            return card;
        }

        private static VisualElement BarRow(LobbyBar bar, int most)
        {
            Color ink = bar.IsMine ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.Text;

            var row = new VisualElement { name = BarName, pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = RowHeight;
            row.style.flexShrink = 0f;

            Label player = ChromeTheme.Label(bar.Player, TextRole.Body, PlayerName);
            player.style.width = NameWidth;
            player.style.flexShrink = 0f;
            player.style.overflow = Overflow.Hidden;
            player.style.textOverflow = TextOverflow.Ellipsis;
            player.style.whiteSpace = WhiteSpace.NoWrap;
            player.style.color = ink;
            player.style.unityFontStyleAndWeight = bar.IsMine ? FontStyle.Bold : FontStyle.Normal;

            Label you = ChromeTheme.Label(bar.IsMine ? YouMark : string.Empty, TextRole.Small, "You");
            you.style.width = YouWidth;
            you.style.flexShrink = 0f;
            you.style.color = ChromeTheme.Palette.Mine;

            var track = new VisualElement { name = "Track", pickingMode = PickingMode.Ignore };
            track.style.flexGrow = 1f;
            track.style.height = ChromeTheme.Size.Bar;
            track.style.backgroundColor = ChromeTheme.Palette.Well;
            track.style.overflow = Overflow.Hidden;
            ChromeTheme.Rounded(track, ChromeTheme.Size.Bar * 0.5f);

            var fill = new VisualElement { name = FillName, pickingMode = PickingMode.Ignore };
            fill.style.height = Length.Percent(100f);
            fill.style.width = Length.Percent(most <= 0 ? 0f : 100f * Math.Max(0, bar.Value) / most);
            fill.style.backgroundColor = bar.IsMine ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.Bar;
            ChromeTheme.Rounded(fill, ChromeTheme.Size.Bar * 0.5f);
            track.Add(fill);

            Label value = ChromeTheme.Label(Value(bar.Value), TextRole.Label, ValueName);
            value.style.width = ValueWidth;
            value.style.flexShrink = 0f;
            value.style.color = ink;
            value.style.unityTextAlign = TextAnchor.MiddleRight;

            row.Add(player);
            row.Add(you);
            row.Add(track);
            row.Add(value);

            return row;
        }

        private void Assemble(UIDocument document)
        {
            _panel = RuntimePanel.Settings("Score panel", PanelSortingOrder);

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _screen = RuntimePanel.Backdrop("Scores");
            _screen.style.top = RunHeader.BarHeight;
            _screen.style.paddingBottom = ChromeTheme.Size.Inset;
            _screen.style.display = DisplayStyle.None;
            _screen.pickingMode = PickingMode.Ignore;
            document.rootVisualElement.Add(_screen);

            Sheet = ChromeTheme.Panel("ScoreSheet");
            Sheet.pickingMode = PickingMode.Ignore;
            ChromeTheme.Pad(Sheet, ChromeTheme.Space.XL, ChromeTheme.Space.XL);
            Sheet.style.alignItems = Align.Center;
            Sheet.style.width = 3f * (MetricWidth + 2f * ChromeTheme.Space.M) + 2f * ChromeTheme.Space.XL + ChromeTheme.Space.M;
            Sheet.style.maxWidth = Length.Percent(100f);
            Sheet.style.maxHeight = Length.Percent(100f);
            _screen.Add(Sheet);

            Title = ChromeTheme.Label(string.Empty, TextRole.Title, "Title");
            Title.style.flexShrink = 0f;
            Sheet.Add(Title);

            Subtitle = ChromeTheme.Label(string.Empty, TextRole.Body, "Subtitle");
            Subtitle.style.color = ChromeTheme.Palette.TextMuted;
            Subtitle.style.marginTop = ChromeTheme.Space.XS;
            Subtitle.style.whiteSpace = WhiteSpace.Normal;
            Subtitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            Sheet.Add(Subtitle);

            Picks = ChromeTheme.Label(string.Empty, TextRole.Body, "Picks");
            Picks.style.color = ChromeTheme.Palette.Pick;
            Picks.style.marginTop = ChromeTheme.Space.XS;
            Picks.style.whiteSpace = WhiteSpace.Normal;
            Picks.style.unityTextAlign = TextAnchor.MiddleCenter;
            Sheet.Add(Picks);

            _sections = new ScrollView(ScrollViewMode.Vertical) { name = "Sections" };
            _sections.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _sections.style.alignSelf = Align.Stretch;
            _sections.style.flexShrink = 1f;
            Sheet.Add(_sections);

            if (_loop.Puzzle != null)
            {
                PuzzleResult = new PuzzleResult(_loop);
            }

            Towers = new TowerReviewSection();
            Wave = new WaveReviewSection();
            Orders = new OrderReviewSection();
            Towers.Drawn += Wave.Show;
            Towers.Drawn += Orders.Show;

            Sheet.Add(Unsigned.Quiet(string.Join(", ", OverTitle, ThisWaveLabel, SoFarLabel, WholeRunLabel,
                HigherIsBetter, LowerIsBetter, YouMark) + ", " + TowerReviewSection.Words() + ", " + WaveReviewSection.Words() + ", " + OrderWords.Words()));
        }
    }
}
