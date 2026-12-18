using System;
using System.Collections.Generic;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class DamageMeter : MonoBehaviour
    {
        public const string YourTowers = "Your towers";

        public const string TheirTowers = "Their towers";

        public const string NoTowers = "No towers";

        public const string MoreWord = " more";

        public const int Shown = 8;

        public const float Width = 300f;

        public const string RootName = "DamageMeter";

        public const string TitleName = "MeterTitle";

        public const string RowName = "MeterRow";

        public const string NameName = "MeterName";

        public const string FillName = "MeterFill";

        public const string FigureName = "MeterDamage";

        public const string MoreName = "MeterMore";

        private const float PortraitSize = ChromeTheme.Size.Row;

        private const float NameWidth = 92f;

        private const float FigureWidth = 64f;

        private readonly List<Slot> _slots = new List<Slot>();

        private readonly List<int> _order = new List<int>();

        private MatchView _view;

        private PlaybackController _playback;

        private PanelSettings _panel;

        private Label _title;

        private Label _more;

        private Label _none;

        public UIDocument Document { get; private set; }

        public VisualElement Root { get; private set; }

        public IReadOnlyList<int> Order => _order;

        public string Title
        {
            get => _title.text;
            set => _title.text = ChromeTheme.Caps(value ?? string.Empty);
        }

        public VisualElement RowAt(int rank) => rank >= 0 && rank < _slots.Count ? _slots[rank].Row : null;

        public bool Covers(Vector2 screenPoint) => RuntimePanel.Covers(Document, screenPoint);

        public static DamageMeter Build(Transform parent, MatchView view, PlaybackController playback)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (playback == null) throw new ArgumentNullException(nameof(playback));

            var host = new GameObject("DamageMeter");
            host.transform.SetParent(parent, worldPositionStays: false);

            var meter = host.AddComponent<DamageMeter>();
            meter.Assemble(host.AddComponent<UIDocument>(), view, playback);

            return meter;
        }

        public void Follow()
        {
            Match match = _view.Match;

            if (match == null)
            {
                return;
            }

            IReadOnlyList<long> damage = match.DamageByTower;
            int towers = damage.Count;

            _order.Clear();

            for (int tower = 0; tower < towers; tower++)
            {
                _order.Add(tower);
            }

            _order.Sort((left, right) =>
            {
                int byDamage = damage[right].CompareTo(damage[left]);

                return byDamage != 0 ? byDamage : left.CompareTo(right);
            });

            long best = towers > 0 ? damage[_order[0]] : 0;
            WatchPlan plan = _playback.Plan;
            int tick = _playback.Tick;

            for (int rank = 0; rank < _slots.Count; rank++)
            {
                Slot slot = _slots[rank];

                if (rank >= towers)
                {
                    slot.Row.style.display = DisplayStyle.None;

                    continue;
                }

                int tower = _order[rank];
                slot.Row.style.display = DisplayStyle.Flex;
                slot.Show(match.Layout.Towers[tower].Type);
                slot.Fill.style.width = Length.Percent(best <= 0 ? 0f : (float)(100.0 * Math.Max(0L, damage[tower]) / best));
                slot.Figure.text = ScoreSheet.Value(damage[tower]);

                bool killed = plan != null && plan.KilledRecently(tower, tick);
                slot.Row.style.backgroundColor = killed ? ChromeTheme.Fade(ChromeTheme.Palette.Gold, 0.22f) : ChromeTheme.Palette.Raised;
            }

            int hidden = Math.Max(0, towers - _slots.Count);
            _more.text = "+" + ScoreSheet.Value(hidden) + MoreWord;
            _more.style.display = hidden > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _none.style.display = towers == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void LateUpdate() => Follow();

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private void Assemble(UIDocument document, MatchView view, PlaybackController playback)
        {
            _view = view;
            _playback = playback;
            _panel = RuntimePanel.Settings("Damage meter panel");

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            Root = ChromeTheme.Panel(RootName, ChromeTheme.Radius.L);
            Root.pickingMode = PickingMode.Ignore;
            Root.style.position = Position.Absolute;
            Root.style.right = RuntimePanel.Margin;
            Root.style.top = RunHeader.BarHeight + ChromeTheme.Space.L;
            Root.style.width = Width;
            ChromeTheme.Pad(Root, ChromeTheme.Space.M, ChromeTheme.Space.M);
            document.rootVisualElement.Add(Root);

            _title = ChromeTheme.Label(ChromeTheme.Caps(YourTowers), TextRole.Caption, TitleName);
            _title.style.color = ChromeTheme.Palette.TextMuted;
            _title.style.marginBottom = ChromeTheme.Space.S;
            Root.Add(_title);

            for (int rank = 0; rank < Shown; rank++)
            {
                var slot = new Slot();
                _slots.Add(slot);
                Root.Add(slot.Row);
            }

            _more = ChromeTheme.Label(string.Empty, TextRole.Small, MoreName);
            _more.style.color = ChromeTheme.Palette.TextMuted;
            Root.Add(_more);

            _none = ChromeTheme.Label(NoTowers, TextRole.Small, "MeterNone");
            _none.style.color = ChromeTheme.Palette.TextMuted;
            Root.Add(_none);

            Follow();
        }

        private sealed class Slot
        {
            private readonly VisualElement _frame;

            private readonly Label _name;

            private UnitType _type;

            public Slot()
            {
                Row = new VisualElement { name = RowName, pickingMode = PickingMode.Ignore };
                Row.style.flexDirection = FlexDirection.Row;
                Row.style.alignItems = Align.Center;
                Row.style.flexShrink = 0f;
                Row.style.marginBottom = ChromeTheme.Space.XS;
                ChromeTheme.Pad(Row, ChromeTheme.Space.XS, ChromeTheme.Space.S);
                Row.style.backgroundColor = ChromeTheme.Palette.Raised;
                ChromeTheme.Rounded(Row, ChromeTheme.Radius.S);

                _frame = new VisualElement { name = "PortraitFrame", pickingMode = PickingMode.Ignore };
                _frame.style.width = PortraitSize;
                _frame.style.height = PortraitSize;
                _frame.style.flexShrink = 0f;
                _frame.style.marginRight = ChromeTheme.Space.S;
                _frame.style.backgroundColor = ChromeTheme.Palette.Well;
                ChromeTheme.Rounded(_frame, ChromeTheme.Radius.S);
                Row.Add(_frame);

                _name = ChromeTheme.Label(string.Empty, TextRole.Small, NameName);
                _name.style.width = NameWidth;
                _name.style.flexShrink = 0f;
                _name.style.overflow = Overflow.Hidden;
                _name.style.textOverflow = TextOverflow.Ellipsis;
                _name.style.whiteSpace = WhiteSpace.NoWrap;
                Row.Add(_name);

                var track = new VisualElement { name = "Track", pickingMode = PickingMode.Ignore };
                track.style.flexGrow = 1f;
                track.style.flexShrink = 1f;
                track.style.height = ChromeTheme.Size.Bar;
                track.style.marginLeft = ChromeTheme.Space.S;
                track.style.backgroundColor = ChromeTheme.Palette.Well;
                track.style.overflow = Overflow.Hidden;
                ChromeTheme.Rounded(track, ChromeTheme.Size.Bar * 0.5f);
                Row.Add(track);

                Fill = new VisualElement { name = FillName, pickingMode = PickingMode.Ignore };
                Fill.style.height = Length.Percent(100f);
                Fill.style.backgroundColor = ChromeTheme.Palette.Mine;
                ChromeTheme.Rounded(Fill, ChromeTheme.Size.Bar * 0.5f);
                track.Add(Fill);

                Figure = ChromeTheme.Label(string.Empty, TextRole.Small, FigureName);
                Figure.style.width = FigureWidth;
                Figure.style.flexShrink = 0f;
                Figure.style.unityTextAlign = TextAnchor.MiddleRight;
                Figure.style.whiteSpace = WhiteSpace.NoWrap;
                Row.Add(Figure);
            }

            public VisualElement Row { get; }

            public VisualElement Fill { get; }

            public Label Figure { get; }

            public void Show(UnitType type)
            {
                if (ReferenceEquals(type, _type))
                {
                    return;
                }

                _type = type;
                _name.text = RosterNames.Of(type);
                _frame.Clear();

                VisualElement portrait = RosterThumbnails.Of(type);

                if (portrait != null)
                {
                    _frame.Add(portrait);
                }
            }
        }
    }
}
