using System;
using System.Collections.Generic;
using System.Globalization;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class OrdersChrome : MonoBehaviour
    {
        public const float MaxWidth = 800f;

        public const float ChipWidth = 256f;

        public const float KindWidth = 128f;

        public const float TrackHeight = 30f;

        public const float MarkerSize = 18f;

        private readonly List<Button> _chips = new List<Button>();

        private readonly List<VisualElement> _markers = new List<VisualElement>();

        private readonly List<string> _walking = new List<string>();

        private readonly List<Button> _kinds = new List<Button>();

        private RunLoop _loop;

        private VisualElement _band;

        private VisualElement _kindRow;

        private ComposedRound _shown;

        private string _shownKey;

        private int _dragging = -1;

        public VisualElement Panel { get; private set; }

        public Label CountCaption { get; private set; }

        public Label Hint { get; private set; }

        public IReadOnlyList<Button> Chips => _chips;

        public VisualElement Timeline { get; private set; }

        public VisualElement Track { get; private set; }

        public IReadOnlyList<VisualElement> Markers => _markers;

        public VisualElement ArrivalMark { get; private set; }

        public Label ArrivalLabel { get; private set; }

        public Label TimeLabel { get; private set; }

        public Button RemoveButton { get; private set; }

        public Button MoveButton { get; private set; }

        public Button ArrivalButton { get; private set; }

        public VisualElement Walking { get; private set; }

        public Label WalkingTitle { get; private set; }

        public IReadOnlyList<string> WalkingRows => _walking;

        public IReadOnlyList<Button> KindChips => _kinds;

        public Button WalkingToggle { get; private set; }

        public bool WalkingOpen { get; private set; }

        public Label YourWave { get; private set; }

        public int ArrivalTick { get; private set; } = Arrival.OffTheRoad;

        public static OrdersChrome Build(RunHeader header, RunLoop loop)
        {
            if (header == null) throw new ArgumentNullException(nameof(header));
            if (loop == null) throw new ArgumentNullException(nameof(loop));

            var host = new GameObject("OrdersChrome");
            host.transform.SetParent(header.transform, worldPositionStays: false);

            var chrome = host.AddComponent<OrdersChrome>();
            chrome.Assemble(header.Document.rootVisualElement, loop);

            return chrome;
        }

        private ComposedRound Composing =>
            _loop.Mode == RunMode.Building && _loop.Composing != null && _loop.Composing.OrderTypes.Count > 0
                ? _loop.Composing
                : null;

        public void Choose(int orderId)
        {
            ComposedRound round = Composing;

            if (round == null)
            {
                return;
            }

            OrderType type = round.OrderTypes.ById(orderId);

            if (ReferenceEquals(round.Aiming, type) && round.Moving < 0)
            {
                round.StopAiming();
            }
            else
            {
                round.Aim(type);
                SoundDirector.Play(round.Aiming == null ? Sound.Refusal : Sound.Click);
            }

            Follow();
        }

        public void Cancel()
        {
            Composing?.StopAiming();
            Follow();
        }

        public void Select(int index)
        {
            ComposedRound round = Composing;

            if (round == null || index < 0 || index >= round.Orders.Count)
            {
                return;
            }

            round.Selected = index;
            Follow();
        }

        public void SetTime(int ticks)
        {
            ComposedRound round = Composing;

            if (round == null || round.Selected < 0)
            {
                return;
            }

            round.Retime(round.Selected, ticks);
            Follow();
        }

        public void Nudge(int ticks)
        {
            ComposedRound round = Composing;

            if (round == null || round.Selected < 0 || round.Selected >= round.Orders.Count)
            {
                return;
            }

            SetTime(round.Orders[round.Selected].Tick + ticks);
        }

        public void FireOnArrival()
        {
            if (ArrivalTick != Arrival.OffTheRoad)
            {
                SetTime(ArrivalTick);
            }
        }

        public void Remove()
        {
            ComposedRound round = Composing;

            if (round == null || round.Selected < 0)
            {
                return;
            }

            round.Unorder(round.Selected);
            SoundDirector.Play(Sound.Drop);
            Follow();
        }

        public void Move()
        {
            ComposedRound round = Composing;

            if (round == null || round.Selected < 0)
            {
                return;
            }

            round.AimMove(round.Selected);
            Follow();
        }

        public void ToggleWalking()
        {
            WalkingOpen = !WalkingOpen;
            Follow();
        }

        public void ChooseTiming(UnitType creep)
        {
            ComposedRound round = Composing;

            if (round == null || creep is null)
            {
                return;
            }

            round.Timing = creep;
            Follow();
        }

        public static int TickAt(float share) =>
            Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(share) * OrderWords.TimelineTicks / OrderWords.SecondTicks), 0, OrderWords.TimelineTicks / OrderWords.SecondTicks)
            * OrderWords.SecondTicks;

        public static float ShareOf(int tick) => Mathf.Clamp01((float)tick / OrderWords.TimelineTicks);

        public bool Spot(out int column, out int row)
        {
            ComposedRound round = Composing;
            column = -1;
            row = -1;

            if (round == null)
            {
                return false;
            }

            if (round.Aiming != null)
            {
                column = round.PointingColumn;
                row = round.PointingRow;

                return round.IsPointing;
            }

            if (round.Selected >= 0 && round.Selected < round.Orders.Count)
            {
                column = round.Orders[round.Selected].Column;
                row = round.Orders[round.Selected].Row;

                return true;
            }

            return false;
        }

        private void Update() => Follow();

        public void Follow()
        {
            ComposedRound round = Composing;

            bool wheelOpen = round != null && _loop.Root != null && _loop.Root.Wheel != null && _loop.Root.Wheel.IsOpen;
            _band.style.display = round != null && !wheelOpen ? DisplayStyle.Flex : DisplayStyle.None;

            if (round == null)
            {
                _shown = null;
                _shownKey = null;
                _dragging = -1;

                return;
            }

            if (round != _shown)
            {
                _shown = round;
                _shownKey = null;
                BuildChips(round);
            }

            if (round.Selected >= round.Orders.Count)
            {
                round.Selected = round.Orders.Count - 1;
            }

            if (round.Selected < 0 && round.Orders.Count > 0 && round.Aiming == null)
            {
                round.Selected = round.Orders.Count - 1;
            }

            bool spotted = Spot(out int column, out int row);
            string key = string.Join(
                "/",
                round.Version.ToString(CultureInfo.InvariantCulture),
                round.Selected.ToString(CultureInfo.InvariantCulture),
                column.ToString(CultureInfo.InvariantCulture),
                row.ToString(CultureInfo.InvariantCulture),
                round.PointingColumn.ToString(CultureInfo.InvariantCulture),
                round.PointingRow.ToString(CultureInfo.InvariantCulture),
                round.Timing?.Id.ToString(CultureInfo.InvariantCulture) ?? "-",
                WalkingOpen ? "open" : "shut");

            if (key == _shownKey)
            {
                return;
            }

            _shownKey = key;
            FollowChips(round);
            FollowTimeline(round, spotted, column, row);
            FollowWalking(round, spotted, column, row);
        }

        private void FollowChips(ComposedRound round)
        {
            CountCaption.text = ChromeTheme.Caps(OrderWords.Title + "  " + OrderWords.Count(round.Orders.Count));

            for (int index = 0; index < _chips.Count; index++)
            {
                OrderType type = round.OrderTypes.Rows[index];
                bool aimed = ReferenceEquals(round.Aiming, type);
                Button chip = _chips[index];

                chip.SetEnabled(round.CanOrderMore || aimed);
                ChromeTheme.Outline(chip, aimed ? OrderWords.TintOf(type) : ChromeTheme.Palette.TrimQuiet, aimed ? ChromeTheme.Border.Strong : ChromeTheme.Border.Hairline);
            }

            if (round.Aiming != null)
            {
                Hint.text = (round.Moving >= 0 ? OrderWords.Moving : OrderWords.Aiming) + OrderWords.Name(round.Aiming);
                Hint.style.color = OrderWords.TintOf(round.Aiming);
            }
            else if (!round.CanOrderMore)
            {
                Hint.text = OrderWords.Full;
                Hint.style.color = ChromeTheme.Palette.TextMuted;
            }
            else
            {
                Hint.text = OrderWords.Hint;
                Hint.style.color = ChromeTheme.Palette.TextMuted;
            }
        }

        private void FollowTimeline(ComposedRound round, bool spotted, int column, int row)
        {
            bool shown = round.Orders.Count > 0 || round.Aiming != null;
            Timeline.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

            while (_markers.Count < round.Orders.Count)
            {
                _markers.Add(Marker(_markers.Count));
            }

            for (int index = 0; index < _markers.Count; index++)
            {
                VisualElement marker = _markers[index];

                if (index >= round.Orders.Count)
                {
                    marker.style.display = DisplayStyle.None;

                    continue;
                }

                TimedOrder order = round.Orders[index];
                OrderType type = round.OrderTypes.ById(order.OrderId);
                bool selected = index == round.Selected;
                float size = selected ? MarkerSize + ChromeTheme.Space.XS : MarkerSize;

                marker.style.display = DisplayStyle.Flex;
                marker.style.left = Length.Percent(100f * ShareOf(order.Tick));
                marker.style.width = size;
                marker.style.height = size;
                marker.style.marginLeft = -size * 0.5f;
                marker.style.marginTop = -size * 0.5f;
                marker.style.backgroundColor = OrderWords.TintOf(type);
                ChromeTheme.Outline(marker, selected ? ChromeTheme.Palette.Text : ChromeTheme.Palette.InkSolid, ChromeTheme.Border.Strong);
                ((Label)marker[0]).text = OrderWords.Name(type).Substring(0, 1);
            }

            bool hasSelected = round.Selected >= 0 && round.Selected < round.Orders.Count;

            if (round.Aiming != null)
            {
                TimeLabel.text = round.Moving >= 0 ? OrderWords.Moving + OrderWords.Name(round.Aiming) : OrderWords.Aiming + OrderWords.Name(round.Aiming);
            }
            else if (hasSelected)
            {
                TimedOrder order = round.Orders[round.Selected];
                TimeLabel.text = OrderWords.Name(round.OrderTypes.ById(order.OrderId)) + "  " + OrderWords.FiresAt + OrderWords.Clock(order.Tick);
            }
            else
            {
                TimeLabel.text = string.Empty;
            }

            bool editable = hasSelected && round.Aiming == null;
            RemoveButton.SetEnabled(editable);
            MoveButton.SetEnabled(editable);

            ArrivalTick = spotted && round.Timing != null ? round.WalkingTick(round.Timing, column, row) : Arrival.OffTheRoad;
            bool arrives = ArrivalTick != Arrival.OffTheRoad && ArrivalTick <= OrderWords.TimelineTicks;

            ArrivalMark.style.display = arrives ? DisplayStyle.Flex : DisplayStyle.None;
            ArrivalMark.style.left = Length.Percent(100f * ShareOf(Math.Max(0, ArrivalTick)));
            ArrivalLabel.text = arrives ? RosterNames.Of(round.Timing) + OrderWords.Arrives + OrderWords.Clock(ArrivalTick) : string.Empty;
            ArrivalButton.SetEnabled(arrives && editable);
        }

        private void FollowWalking(ComposedRound round, bool spotted, int column, int row)
        {
            _walking.Clear();
            _kinds.Clear();
            _kindRow.Clear();

            bool road = spotted && Arrival.RouteIndexOf(round.Map, column, row) != Arrival.OffTheRoad;

            Walking.style.display = spotted || round.IsPointing ? DisplayStyle.Flex : DisplayStyle.None;
            WalkingTitle.style.display = spotted ? DisplayStyle.Flex : DisplayStyle.None;
            _kindRow.style.display = spotted ? DisplayStyle.Flex : DisplayStyle.None;
            WalkingTitle.text = ChromeTheme.Caps(OrderWords.WalkingTitle) + "   " + (road ? OrderWords.WalkingLine : OrderWords.OffRoad);

            if (road)
            {
                foreach (UnitType creep in round.Roster)
                {
                    int tick = round.WalkingTick(creep, column, row);
                    string words = OrderWords.Clock(tick) + " " + RosterNames.Of(creep);
                    _walking.Add(words);

                    UnitType kind = creep;
                    bool chosen = round.Timing != null && round.Timing.Id == creep.Id;
                    var button = new Button(() => ChooseTiming(kind)) { name = "Kind", text = words };
                    Chip(button, chosen);
                    button.style.display = WalkingOpen || chosen ? DisplayStyle.Flex : DisplayStyle.None;
                    _kindRow.Add(button);
                    _kinds.Add(button);
                }
            }

            WalkingToggle.text = WalkingOpen ? OrderWords.OnlyChosen : OrderWords.AllCreeps(round.Roster.Count);
            WalkingToggle.style.display = road && round.Roster.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;

            YourWave.text = round.IsPointing ? WaveLine(round, round.PointingColumn, round.PointingRow) : string.Empty;
            YourWave.style.display = YourWave.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public static string WaveLine(ComposedRound round, int column, int row)
        {
            if (Arrival.RouteIndexOf(round.Map, column, row) == Arrival.OffTheRoad)
            {
                return string.Empty;
            }

            var lines = new List<string>();

            foreach (SlotArrival slot in round.SlotsReaching(column, row))
            {
                lines.Add(
                    RosterNames.Of(round.InForce(slot.Type)) + " " + RosterNames.Count(slot.Count) + " "
                    + OrderWords.Clock(slot.First)
                    + (slot.Last != slot.First ? "-" + OrderWords.Clock(slot.Last) : string.Empty));
            }

            return lines.Count == 0 ? string.Empty : (round.Incoming != null ? OrderWords.IncomingWave : OrderWords.YourWave) + string.Join("  ·  ", lines);
        }

        private static void Chip(Button button, bool chosen)
        {
            ChromeTheme.NoChrome(button);
            button.style.fontSize = ChromeTheme.Type.Caption;
            button.style.color = chosen ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.TextMuted;
            button.style.unityFontStyleAndWeight = chosen ? FontStyle.Bold : FontStyle.Normal;
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.style.minWidth = KindWidth;
            button.style.height = ChromeTheme.Type.Caption + ChromeTheme.Space.XS;
            button.style.paddingLeft = ChromeTheme.Space.XS;
            button.style.paddingRight = ChromeTheme.Space.XS;
            button.style.paddingTop = 0f;
            button.style.paddingBottom = 0f;
            button.style.whiteSpace = WhiteSpace.NoWrap;
            ChromeTheme.Rounded(button, ChromeTheme.Radius.S);
            ChromeTheme.Interactive(
                button,
                chosen ? ChromeTheme.Palette.Well : ChromeTheme.Palette.Clear,
                ChromeTheme.Palette.ControlHover,
                ChromeTheme.Palette.ControlPress,
                ChromeTheme.Palette.Clear,
                scales: false);
        }

        private void BuildChips(ComposedRound round)
        {
            foreach (Button chip in _chips)
            {
                chip.RemoveFromHierarchy();
            }

            _chips.Clear();

            foreach (OrderType type in round.OrderTypes.Rows)
            {
                int id = type.Id;
                var chip = new Button(() => Choose(id)) { name = "Order " + OrderWords.Name(type), text = string.Empty };

                ChromeTheme.NoChrome(chip);
                chip.style.width = ChipWidth;
                chip.style.flexShrink = 1f;
                chip.style.flexDirection = FlexDirection.Column;
                chip.style.alignItems = Align.FlexStart;
                chip.style.marginRight = ChromeTheme.Space.S;
                ChromeTheme.Pad(chip, ChromeTheme.Space.XS, ChromeTheme.Space.S);
                ChromeTheme.Rounded(chip, ChromeTheme.Radius.M);
                ChromeTheme.Interactive(
                    chip,
                    ChromeTheme.Palette.Control,
                    ChromeTheme.Palette.ControlHover,
                    ChromeTheme.Palette.ControlPress,
                    ChromeTheme.Palette.Raised,
                    scales: false);

                var head = new VisualElement { name = "Head", pickingMode = PickingMode.Ignore };
                head.style.flexDirection = FlexDirection.Row;
                head.style.alignItems = Align.Center;
                chip.Add(head);

                var swatch = new VisualElement { name = "Swatch", pickingMode = PickingMode.Ignore };
                swatch.style.width = ChromeTheme.Space.M;
                swatch.style.height = ChromeTheme.Space.M;
                swatch.style.marginRight = ChromeTheme.Space.XS;
                swatch.style.backgroundColor = OrderWords.TintOf(type);
                ChromeTheme.Rounded(swatch, ChromeTheme.Radius.Pill);
                head.Add(swatch);

                Label name = ChromeTheme.Label(OrderWords.Name(type), TextRole.Body, "Name");
                name.style.unityFontStyleAndWeight = FontStyle.Bold;
                name.style.color = ChromeTheme.Palette.Text;
                head.Add(name);

                Label line = ChromeTheme.Label(OrderWords.Line(type), TextRole.Caption, "Line");
                line.style.letterSpacing = 0f;
                line.style.whiteSpace = WhiteSpace.Normal;
                line.style.color = ChromeTheme.Palette.TextMuted;
                chip.Add(line);

                _chipRow.Add(chip);
                _chips.Add(chip);
            }
        }

        private VisualElement _chipRow;

        private VisualElement Marker(int index)
        {
            var marker = new VisualElement { name = "OrderMarker", pickingMode = PickingMode.Position };
            marker.style.position = Position.Absolute;
            marker.style.top = Length.Percent(50f);
            marker.style.alignItems = Align.Center;
            marker.style.justifyContent = Justify.Center;
            ChromeTheme.Rounded(marker, ChromeTheme.Radius.Pill);

            Label letter = ChromeTheme.Label(string.Empty, TextRole.Caption, "Letter");
            letter.style.color = ChromeTheme.Palette.InkSolid;
            letter.style.unityFontStyleAndWeight = FontStyle.Bold;
            letter.style.letterSpacing = 0f;
            marker.Add(letter);

            int held = index;
            marker.RegisterCallback<PointerDownEvent>(pointer =>
            {
                Select(held);
                _dragging = held;
                Track.CapturePointer(pointer.pointerId);
                pointer.StopPropagation();
            });

            Track.Add(marker);

            return marker;
        }

        private void Drag(Vector2 local)
        {
            float width = Track.layout.width;

            if (_dragging < 0 || float.IsNaN(width) || width <= 0f)
            {
                return;
            }

            int tick = TickAt(local.x / width);
            ComposedRound round = Composing;

            if (round != null && round.Selected >= 0 && round.Orders[round.Selected].Tick != tick)
            {
                SetTime(tick);
            }
        }

        private static Button Small(string name, string text, Action pressed)
        {
            Button button = ChromeTheme.Button(name, text, pressed, ButtonRole.Quiet, -1f, ChromeTheme.Size.ButtonHeightSmall);
            button.style.paddingLeft = ChromeTheme.Space.XS;
            button.style.paddingRight = ChromeTheme.Space.XS;
            button.style.marginLeft = ChromeTheme.Space.XS / 2f;
            button.style.flexShrink = 0f;

            return button;
        }

        private void Assemble(VisualElement root, RunLoop loop)
        {
            _loop = loop;

            _band = new VisualElement { name = "OrdersBand", pickingMode = PickingMode.Ignore };
            _band.style.position = Position.Absolute;
            _band.style.left = ChromeTheme.Size.Inset + PicksChrome.ColumnWidth + ChromeTheme.Space.L;
            _band.style.right = ChromeTheme.Size.Inset + PicksChrome.ForecastWidth + ChromeTheme.Space.L;
            _band.style.bottom = WaveBar.BarHeight + ChromeTheme.Space.S;
            _band.style.alignItems = Align.Center;
            root.Add(_band);

            Panel = ChromeTheme.Panel("OrdersPanel", ChromeTheme.Radius.M);
            Panel.pickingMode = PickingMode.Position;
            Panel.style.width = Length.Percent(100f);
            Panel.style.maxWidth = MaxWidth;
            ChromeTheme.Pad(Panel, ChromeTheme.Space.S, ChromeTheme.Space.M);
            _band.Add(Panel);

            Walking = new VisualElement { name = "Walking", pickingMode = PickingMode.Ignore };
            Walking.style.marginBottom = ChromeTheme.Space.S;
            Panel.Add(Walking);

            WalkingTitle = ChromeTheme.Label(string.Empty, TextRole.Caption, "WalkingTitle");
            WalkingTitle.style.color = ChromeTheme.Palette.Mine;
            Walking.Add(WalkingTitle);

            _kindRow = new VisualElement { name = "Kinds", pickingMode = PickingMode.Ignore };
            _kindRow.style.flexDirection = FlexDirection.Row;
            _kindRow.style.flexWrap = Wrap.Wrap;
            Walking.Add(_kindRow);

            WalkingToggle = new Button(ToggleWalking) { name = "WalkingToggle" };
            Chip(WalkingToggle, false);
            WalkingToggle.style.color = ChromeTheme.Palette.Text;
            WalkingToggle.style.unityFontStyleAndWeight = FontStyle.Bold;
            WalkingToggle.style.alignSelf = Align.FlexStart;
            Walking.Add(WalkingToggle);

            YourWave = ChromeTheme.Label(string.Empty, TextRole.Small, "YourWave");
            YourWave.style.whiteSpace = WhiteSpace.Normal;
            YourWave.style.color = ChromeTheme.Palette.Text;
            YourWave.style.marginTop = ChromeTheme.Space.XS;
            Walking.Add(YourWave);

            Timeline = new VisualElement { name = "Timeline", pickingMode = PickingMode.Ignore };
            Timeline.style.marginBottom = ChromeTheme.Space.S;
            Panel.Add(Timeline);

            var timeHead = new VisualElement { name = "TimeHead", pickingMode = PickingMode.Ignore };
            timeHead.style.flexDirection = FlexDirection.Row;
            timeHead.style.alignItems = Align.Center;
            Timeline.Add(timeHead);

            TimeLabel = ChromeTheme.Label(string.Empty, TextRole.Body, "Time");
            TimeLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            TimeLabel.style.marginRight = ChromeTheme.Space.M;
            timeHead.Add(TimeLabel);

            ArrivalLabel = ChromeTheme.Label(string.Empty, TextRole.Small, "ArrivalLabel");
            ArrivalLabel.style.color = ChromeTheme.Palette.Mine;
            ArrivalLabel.style.flexGrow = 1f;
            ArrivalLabel.style.flexShrink = 1f;
            ArrivalLabel.style.minWidth = 0f;
            ArrivalLabel.style.overflow = Overflow.Hidden;
            ArrivalLabel.style.textOverflow = TextOverflow.Ellipsis;
            ArrivalLabel.style.whiteSpace = WhiteSpace.NoWrap;
            timeHead.Add(ArrivalLabel);

            foreach (int step in OrderWords.Steps)
            {
                int by = step;
                timeHead.Add(Small("Step " + OrderWords.Step(step), OrderWords.Step(step), () => Nudge(by)));
            }

            ArrivalButton = Small("FireOnArrival", OrderWords.AtArrival, FireOnArrival);
            timeHead.Add(ArrivalButton);
            MoveButton = Small("MoveOrder", OrderWords.Move, Move);
            timeHead.Add(MoveButton);
            RemoveButton = Small("RemoveOrder", OrderWords.Remove, Remove);
            timeHead.Add(RemoveButton);

            Track = new VisualElement { name = "Track", pickingMode = PickingMode.Position };
            Track.style.height = TrackHeight;
            Track.style.marginTop = ChromeTheme.Space.XS;
            Track.style.marginLeft = MarkerSize;
            Track.style.marginRight = MarkerSize;
            Timeline.Add(Track);

            var rail = new VisualElement { name = "Rail", pickingMode = PickingMode.Ignore };
            rail.style.position = Position.Absolute;
            rail.style.left = 0f;
            rail.style.right = 0f;
            rail.style.top = Length.Percent(50f);
            rail.style.height = ChromeTheme.Space.XS;
            rail.style.marginTop = -ChromeTheme.Space.XS * 0.5f;
            rail.style.backgroundColor = ChromeTheme.Palette.Well;
            ChromeTheme.Outline(rail, ChromeTheme.Palette.TrimQuiet);
            Track.Add(rail);

            int minutes = OrderWords.TimelineTicks / (60 * OrderWords.SecondTicks);
            var scale = new VisualElement { name = "Scale", pickingMode = PickingMode.Ignore };
            scale.style.height = ChromeTheme.Type.Caption + ChromeTheme.Space.XS;
            scale.style.marginLeft = MarkerSize;
            scale.style.marginRight = MarkerSize;
            Timeline.Add(scale);

            for (int half = 0; half <= minutes * 2; half++)
            {
                int tick = half * 30 * OrderWords.SecondTicks;
                var notch = new VisualElement { name = "Notch", pickingMode = PickingMode.Ignore };
                notch.style.position = Position.Absolute;
                notch.style.left = Length.Percent(100f * ShareOf(tick));
                notch.style.top = Length.Percent(50f);
                notch.style.width = 1f;
                notch.style.height = half % 2 == 0 ? ChromeTheme.Space.M : ChromeTheme.Space.S;
                notch.style.marginTop = half % 2 == 0 ? -ChromeTheme.Space.M * 0.5f : -ChromeTheme.Space.S * 0.5f;
                notch.style.backgroundColor = ChromeTheme.Palette.TrimQuiet;
                Track.Add(notch);

                if (half % 2 != 0)
                {
                    continue;
                }

                Label at = ChromeTheme.Label(OrderWords.Clock(tick), TextRole.Caption, "Minute");
                at.style.position = Position.Absolute;
                at.style.left = Length.Percent(100f * ShareOf(tick));
                at.style.width = 40f;
                at.style.marginLeft = -20f;
                at.style.letterSpacing = 0f;
                at.style.unityTextAlign = TextAnchor.UpperCenter;
                at.style.color = ChromeTheme.Palette.TextDim;
                scale.Add(at);
            }

            ArrivalMark = new VisualElement { name = "ArrivalMark", pickingMode = PickingMode.Ignore };
            ArrivalMark.style.position = Position.Absolute;
            ArrivalMark.style.top = 0f;
            ArrivalMark.style.bottom = 0f;
            ArrivalMark.style.width = 3f;
            ArrivalMark.style.marginLeft = -1.5f;
            ArrivalMark.style.backgroundColor = ChromeTheme.Palette.Mine;
            ArrivalMark.style.display = DisplayStyle.None;
            Track.Add(ArrivalMark);


            Track.RegisterCallback<PointerDownEvent>(pointer =>
            {
                ComposedRound round = Composing;

                if (round == null || round.Selected < 0 || round.Aiming != null)
                {
                    return;
                }

                _dragging = round.Selected;
                Track.CapturePointer(pointer.pointerId);
                Drag(pointer.localPosition);
            });
            Track.RegisterCallback<PointerMoveEvent>(pointer =>
            {
                if (Track.HasPointerCapture(pointer.pointerId))
                {
                    Drag(Track.WorldToLocal(pointer.position));
                }
            });
            Track.RegisterCallback<PointerUpEvent>(pointer => Track.ReleasePointer(pointer.pointerId));
            Track.RegisterCallback<PointerCaptureOutEvent>(_ => _dragging = -1);

            var captions = new VisualElement { name = "Captions", pickingMode = PickingMode.Ignore };
            captions.style.flexDirection = FlexDirection.Row;
            captions.style.alignItems = Align.Center;
            Panel.Add(captions);

            CountCaption = ChromeTheme.Label(string.Empty, TextRole.Caption, "OrdersCount");
            CountCaption.style.letterSpacing = ChromeTheme.Type.CaptionTracking;
            CountCaption.style.marginRight = ChromeTheme.Space.M;
            captions.Add(CountCaption);

            Hint = ChromeTheme.Label(string.Empty, TextRole.Small, "OrdersHint");
            Hint.style.flexGrow = 1f;
            Hint.style.flexShrink = 1f;
            Hint.style.whiteSpace = WhiteSpace.Normal;
            captions.Add(Hint);

            _chipRow = new VisualElement { name = "OrderChips", pickingMode = PickingMode.Ignore };
            _chipRow.style.flexDirection = FlexDirection.Row;
            _chipRow.style.alignItems = Align.Stretch;
            _chipRow.style.marginTop = ChromeTheme.Space.XS;
            Panel.Add(_chipRow);

            Panel.Add(Unsigned.Quiet(OrderWords.Title + ", the names, lines, timeline and holds"));

            Follow();
        }
    }
}
