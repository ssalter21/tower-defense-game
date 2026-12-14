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

        private const float SheetPadding = 32f;

        private const float MetricWidth = 540f;

        private const float MetricGap = 24f;

        private const float NameWidth = 200f;

        private const float YouWidth = 56f;

        private const float ValueWidth = 90f;

        private const float BarHeight = 22f;

        public const float RowHeight = 30f;

        private const int TitleSize = 36;

        private const int SectionSize = 26;

        private const int MetricSize = 24;

        private const int RowSize = 20;

        private static readonly Color SheetColor = new Color(0.06f, 0.07f, 0.09f, 0.96f);

        private static readonly Color MetricColor = new Color(0.1f, 0.12f, 0.15f, 1f);

        private static readonly Color TrackColor = new Color(0.16f, 0.18f, 0.22f, 1f);

        private static readonly Color TheirColor = new Color(0.45f, 0.53f, 0.64f, 1f);

        private static readonly Color MineColor = new Color(1f, 0.78f, 0.28f, 1f);

        private static readonly Color QuietColor = new Color(0.62f, 0.66f, 0.72f, 1f);

        private readonly List<VisualElement> _metrics = new List<VisualElement>();

        private RunLoop _loop;

        private PanelSettings _panel;

        private VisualElement _screen;

        private ScrollView _sections;

        private LobbyScore _drawn;

        private RunMode _drawnMode;

        public Label Title { get; private set; }

        public Label Subtitle { get; private set; }

        public IReadOnlyList<VisualElement> Metrics => _metrics;

        public VisualElement Sheet { get; private set; }

        public UIDocument Document { get; private set; }

        public bool IsShown => _screen.style.display != DisplayStyle.None;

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

        public void Follow()
        {
            RunMode mode = _loop.Mode;
            bool shown = mode == RunMode.Scoring || mode == RunMode.Over;

            _screen.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

            if (!shown || (ReferenceEquals(_drawn, _loop.Score) && _drawnMode == mode && _metrics.Count > 0))
            {
                return;
            }

            Redraw(mode, _loop.Score);
        }

        private void Update() => Follow();

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private void Redraw(RunMode mode, LobbyScore score)
        {
            _drawn = score;
            _drawnMode = mode;
            _metrics.Clear();
            _sections.Clear();

            bool over = mode == RunMode.Over;

            Title.text = over ? OverTitle : WavePrefix + _loop.Run.Round.ToString(CultureInfo.InvariantCulture);
            Subtitle.text = over ? _loop.LobbyEnding : _loop.ScoreProblem ?? string.Empty;
            Subtitle.style.display = Subtitle.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;

            if (score == null)
            {
                if (over && _loop.ScoreProblem != null)
                {
                    Subtitle.text = _loop.LobbyEnding + "\n" + _loop.ScoreProblem;
                }

                return;
            }

            if (!over)
            {
                AddSection(ThisWaveLabel, score.Round);
            }

            AddSection(over ? WholeRunLabel : SoFarLabel, score.Run);
        }

        private void AddSection(string label, IReadOnlyList<LobbyMetric> metrics)
        {
            var heading = new Label(label) { name = "Section", pickingMode = PickingMode.Ignore };
            heading.style.color = RuntimePanel.LabelColor;
            heading.style.fontSize = SectionSize;
            heading.style.marginTop = RuntimePanel.ControlGap;
            heading.style.marginBottom = RuntimePanel.ControlGap;
            heading.style.flexShrink = 0f;
            heading.style.alignSelf = Align.Center;
            _sections.Add(heading);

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

        private static VisualElement MetricCard(LobbyMetric metric)
        {
            var card = new VisualElement { name = MetricName, pickingMode = PickingMode.Ignore };
            card.style.width = MetricWidth;
            card.style.marginLeft = MetricGap / 2f;
            card.style.marginRight = MetricGap / 2f;
            card.style.marginBottom = MetricGap;
            card.style.paddingLeft = RuntimePanel.ControlGap * 1.5f;
            card.style.paddingRight = RuntimePanel.ControlGap * 1.5f;
            card.style.paddingTop = RuntimePanel.ControlGap;
            card.style.paddingBottom = RuntimePanel.ControlGap;
            card.style.backgroundColor = MetricColor;
            card.style.flexShrink = 0f;

            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.style.flexDirection = FlexDirection.Row;
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.alignItems = Align.FlexEnd;
            head.style.marginBottom = RuntimePanel.ControlGap;

            var name = new Label(Heading(metric)) { name = "Heading", pickingMode = PickingMode.Ignore };
            name.style.color = RuntimePanel.LabelColor;
            name.style.fontSize = MetricSize;

            var direction = new Label(Direction(metric)) { name = DirectionName, pickingMode = PickingMode.Ignore };
            direction.style.color = QuietColor;
            direction.style.fontSize = RowSize;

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
            Color color = bar.IsMine ? MineColor : TheirColor;

            var row = new VisualElement { name = BarName, pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = RowHeight;
            row.style.flexShrink = 0f;

            var player = new Label(bar.Player) { name = PlayerName, pickingMode = PickingMode.Ignore };
            player.style.width = NameWidth;
            player.style.flexShrink = 0f;
            player.style.overflow = Overflow.Hidden;
            player.style.textOverflow = TextOverflow.Ellipsis;
            player.style.whiteSpace = WhiteSpace.NoWrap;
            player.style.color = bar.IsMine ? MineColor : RuntimePanel.LabelColor;
            player.style.fontSize = RowSize;
            player.style.unityFontStyleAndWeight = bar.IsMine ? FontStyle.Bold : FontStyle.Normal;

            var you = new Label(bar.IsMine ? YouMark : string.Empty) { pickingMode = PickingMode.Ignore };
            you.style.width = YouWidth;
            you.style.flexShrink = 0f;
            you.style.color = MineColor;
            you.style.fontSize = RowSize;

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.flexGrow = 1f;
            track.style.height = BarHeight;
            track.style.backgroundColor = TrackColor;

            var fill = new VisualElement { name = FillName, pickingMode = PickingMode.Ignore };
            fill.style.height = BarHeight;
            fill.style.width = Length.Percent(most <= 0 ? 0f : 100f * Math.Max(0, bar.Value) / most);
            fill.style.backgroundColor = color;
            track.Add(fill);

            var value = new Label(Value(bar.Value)) { name = ValueName, pickingMode = PickingMode.Ignore };
            value.style.width = ValueWidth;
            value.style.flexShrink = 0f;
            value.style.color = bar.IsMine ? MineColor : RuntimePanel.LabelColor;
            value.style.fontSize = RowSize;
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
            _screen.style.display = DisplayStyle.None;
            _screen.pickingMode = PickingMode.Ignore;
            document.rootVisualElement.Add(_screen);

            Sheet = new VisualElement { name = "ScoreSheet", pickingMode = PickingMode.Ignore };
            Sheet.style.paddingLeft = SheetPadding;
            Sheet.style.paddingRight = SheetPadding;
            Sheet.style.paddingTop = SheetPadding / 2f;
            Sheet.style.paddingBottom = SheetPadding / 2f;
            Sheet.style.backgroundColor = SheetColor;
            Sheet.style.alignItems = Align.Center;
            Sheet.style.width = 3f * (MetricWidth + MetricGap) + 2f * SheetPadding + RuntimePanel.ControlGap;
            Sheet.style.maxWidth = Length.Percent(100f);
            Sheet.style.maxHeight = Length.Percent(100f);
            _screen.Add(Sheet);

            Title = new Label { name = "Title", pickingMode = PickingMode.Ignore };
            Title.style.color = RuntimePanel.LabelColor;
            Title.style.fontSize = TitleSize;
            Title.style.flexShrink = 0f;
            Sheet.Add(Title);

            Subtitle = new Label { name = "Subtitle", pickingMode = PickingMode.Ignore };
            Subtitle.style.color = QuietColor;
            Subtitle.style.fontSize = SectionSize;
            Subtitle.style.whiteSpace = WhiteSpace.Normal;
            Subtitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            Sheet.Add(Subtitle);

            _sections = new ScrollView(ScrollViewMode.Vertical) { name = "Sections" };
            _sections.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _sections.style.alignSelf = Align.Stretch;
            _sections.style.flexShrink = 1f;
            Sheet.Add(_sections);

            Sheet.Add(Unsigned.Mark(string.Join(", ", OverTitle, ThisWaveLabel, SoFarLabel, WholeRunLabel,
                HigherIsBetter, LowerIsBetter, YouMark)));
        }
    }
}
