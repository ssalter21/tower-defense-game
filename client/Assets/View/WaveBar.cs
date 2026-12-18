using System;
using System.Collections.Generic;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    /// <summary>
    /// What is being sent: an ordered row of boxes along the bottom of the
    /// screen, one per creep in the wave, dragged into the order they arrive
    /// in.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The row grows as it is filled, and nothing bounds it.</b> It opens as
    /// one empty box; filling the last one appends another behind it, and
    /// emptying a box takes it out and closes the gap. The width that once came
    /// from the round -- two slots, then three, then four -- was deleted with
    /// the anchors by #179, and a fixed row here would put that gate back in
    /// through the interface after the rules had let it go. The purse is the
    /// only scarcity there is on this side, so the row is honest about being
    /// unbounded.
    /// </para>
    /// <para>
    /// <b>The boxes scroll sideways once there are more than the screen is
    /// wide.</b> The roster's forty-four rows made that a played round rather
    /// than a possibility -- seventeen creeps and the trailing empty box want
    /// 3280 panel units of the 1872 between the margins, and #270 photographed
    /// the eleventh box cut in half. The boxes sit in a horizontal
    /// <see cref="ScrollView"/>, the toolkit's own answer and the one that holds
    /// at any count: the wheel scrolls it, a scroller appears under the boxes
    /// only once they overflow, and a redraw scrolls the trailing empty box into
    /// view so the one box a creep is added through is never off screen. It is a
    /// holding answer -- the sitting that signed it (#285) said the chrome as a
    /// whole waits on a direction nobody has yet given -- so the boxes keep
    /// their size and their type and nothing else about the row moves.
    /// </para>
    /// <para>
    /// <b>Position is arrival order, so dragging is a decision.</b>
    /// <see cref="BuildPhase"/> gives slot one's creeps the front of the column
    /// and each slot behind it the ticks the slots above it take -- see
    /// ADR-0051, which rejected sorting the bar at record time precisely because
    /// it would have left a drag that changed nothing. The box dragged to the
    /// front is the creep that walks out first.
    /// </para>
    /// <para>
    /// <b>Nothing here decides what is legal.</b> A box's list is
    /// <see cref="ComposedRound.Sendable"/>, which resolves a candidate wave and
    /// throws the <see cref="Sim.Build"/> away; so a creep another box already sends
    /// is absent because <c>Resolve</c> refuses a duplicate, and one the purse
    /// cannot cover after the towers have been paid for is absent because there
    /// is one wallet. Neither rule is written on this side. See ADR-0051.
    /// </para>
    /// <para>
    /// <b>Banking is not said here.</b> Unspent gold earns interest, so sending
    /// less is an investment -- but with no fixed row there is no empty slot
    /// left behind to read as a deliberate one, and a bar that editorialised
    /// about it would be forecasting. It is a purse fact and it belongs to the
    /// header's gold.
    /// </para>
    /// <para>
    /// <b>Built in code on a panel of its own</b>, like the playback bar and the
    /// wheel, and for the same reason: chrome dragged into a scene is chrome
    /// in serialized YAML whose diffs cannot be read. Its sorting order is below
    /// the wheel's, so an open wheel is over the bar.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class WaveBar : MonoBehaviour
    {
        private const int PanelSortingOrder = 2;

        public const float StepperSize = 26f;

        private const float CardHeight = ChromeTheme.Space.S * 2f + ChromeTheme.Size.Portrait + ChromeTheme.Space.XS + ChromeTheme.Type.Label + ChromeTheme.Space.XS + StepperSize + ChromeTheme.Space.XS + StepperSize;

        private const float ListPortrait = 28f;

        private const float ScrollerAllowance = ChromeTheme.Space.L;

        private const float StripHeight = CardHeight + ScrollerAllowance;

        public const float BarHeight = ChromeTheme.Size.Inset + ChromeTheme.Space.S + StripHeight + ChromeTheme.Space.XS;

        private const float EmptyBoxWidth = ChromeTheme.Size.Portrait + ChromeTheme.Space.L;

        private const float RowWidth = 340f;

        private const float ListWidth = RowWidth + ChromeTheme.Space.S * 2f;

        private const int RowsPerColumn = 12;

        private const float ListSlack = ChromeTheme.Border.Bevel * 2f;

        private const float ArrowSize = ChromeTheme.Space.L;

        public const float DragSlack = 6f;

        private const string WorthLead = "of ";

        private readonly List<VisualElement> _boxes = new List<VisualElement>();

        private Label _charge;

        private Label _worth;

        private int _hovered = -1;

        private readonly List<Button> _choices = new List<Button>();

        private readonly List<UnitType> _choiceCreeps = new List<UnitType>();

        private CreepCard _card;

        /// <summary>The creeps the open list is offering.</summary>
        private readonly List<UnitType> _offered = new List<UnitType>();

        private ComposedRound _round;

        private PanelSettings _panel;

        private VisualElement _row;

        private ScrollView _scroller;

        private VisualElement _fadeStart;

        private VisualElement _fadeEnd;

        private VisualElement _list;

        private bool _listing;

        private int _listingAt;

        private int _from = -1;

        private int _to = -1;

        private float _grabbedAt;

        private float _offset;

        private bool _moved;

        /// <summary>Raised whenever the composed wave changed.</summary>
        /// <remarks>
        /// The bar writes the wave itself, as <see cref="BuildInput"/> writes
        /// the board: one writer each, and both of them go through
        /// <see cref="ComposedRound"/>. What this is for is everything else on
        /// screen that a wave costing gold makes stale -- the palette's prices
        /// above all, because one purse buys both halves and a creep bought is a
        /// tower no longer affordable.
        /// </remarks>
        public event Action Changed;

        /// <summary>The panel the row is drawn on.</summary>
        public UIDocument Document { get; private set; }

        /// <summary>The strip the boxes scroll along.</summary>
        public ScrollView Scroller => _scroller;

        /// <summary>
        /// Every box, in the order they are laid out: one per filled slot, and
        /// the trailing empty one last. Always at least one.
        /// </summary>
        public IReadOnlyList<VisualElement> Boxes => _boxes;

        /// <summary>The buttons of the open list, in the order it shows them.</summary>
        public IReadOnlyList<Button> Choices => _choices;

        public CreepCard Card => _card;

        /// <summary>Whether a box's list is on screen.</summary>
        public bool IsListing => _listing;

        public void Inspect(int index)
        {
            if (index < 0 || index >= _round.Slots.Count || index >= _boxes.Count || _from >= 0)
            {
                return;
            }

            UnitType creep = _round.CreepIn(index);
            VisualElement box = _boxes[index];
            _round.Against = creep;
            _card.Show(creep, _round.PriceOf(creep), _round.CrossingSeconds(creep), _round.CrossingSeconds(PickedRows.BaseOf(creep)));
            _card.PlaceWith(() => _card.Above(box.worldBound, Document.rootVisualElement.worldBound));
        }

        public void InspectChoice(int choice)
        {
            if (!_listing || choice < 0 || choice >= _choiceCreeps.Count || _choiceCreeps[choice] is null)
            {
                return;
            }

            UnitType creep = _choiceCreeps[choice];
            Button row = _choices[choice];
            _round.Against = creep;
            _card.Show(creep, _round.PriceOf(creep), _round.CrossingSeconds(creep), _round.CrossingSeconds(PickedRows.BaseOf(creep)));
            _card.PlaceWith(() => _card.Beside(_list.worldBound, row.worldBound, Document.rootVisualElement.worldBound));
        }

        public void StopInspecting() => _card.Hide();

        public void Increase(int index)
        {
            if (index < 0 || index >= _round.Slots.Count)
            {
                return;
            }

            if (!_round.CanSendMore(index))
            {
                _round.Refuse();

                return;
            }

            Close();
            _round.SendMore(index);
            SoundDirector.Play(Sound.AddCreep);
            Redraw();
        }

        public void Decrease(int index)
        {
            if (index < 0 || index >= _round.Slots.Count || !_round.CanSendFewer(index))
            {
                return;
            }

            Close();
            _card.Hide();
            _round.SendFewer(index);
            SoundDirector.Play(Sound.Drop);
            Redraw();
        }

        /// <summary>Which box the open list belongs to.</summary>
        public int ListingAt => _listingAt;

        /// <summary>Whether a box is being dragged.</summary>
        public bool IsDragging => _from >= 0;

        /// <summary>The box being dragged, meaningless while nothing is.</summary>
        public int DraggingFrom => _from;

        /// <summary>Where a drop would put it, meaningless while nothing is dragged.</summary>
        public int DraggingTo => _to;

        /// <summary>
        /// Builds the bar under <paramref name="parent"/>, showing the wave
        /// <paramref name="round"/> has composed.
        /// </summary>
        public static WaveBar Build(Transform parent, ComposedRound round)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (round == null) throw new ArgumentNullException(nameof(round));

            var host = new GameObject("WaveBar");
            host.transform.SetParent(parent, worldPositionStays: false);

            var bar = host.AddComponent<WaveBar>();
            bar.Assemble(host.AddComponent<UIDocument>(), round);

            return bar;
        }

        /// <summary>
        /// Opens the list of what may go in a box. Closes again where nothing
        /// may -- a box with no legal creep left offers none, which is what
        /// prevention means here.
        /// </summary>
        public void Open(int index)
        {
            if (_round.IsFixed || index < 0 || index >= _boxes.Count)
            {
                return;
            }

            IReadOnlyList<UnitType> creeps = _round.Sendable(index);
            bool filled = index < _round.Slots.Count;

            if (creeps.Count == 0 && !filled)
            {
                Close();

                return;
            }

            _listing = true;
            _listingAt = index;

            DrawList(index, creeps, filled);
        }

        /// <summary>Takes the list off the screen.</summary>
        public void Close()
        {
            _listing = false;
            _choices.Clear();
            _choiceCreeps.Clear();
            _offered.Clear();
            _card.Hide();
            _list.Clear();
            _list.style.display = DisplayStyle.None;
        }

        /// <summary>
        /// Puts one of a creep in the box the list is open on: what its button
        /// does, and the one way a creep reaches the wave.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A creep the open list is not offering is ignored rather than passed
        /// on, and the box is the open list's rather than the caller's. The list
        /// holds only what resolved, so that is the whole of what prevention
        /// means at this box; a method that would hand any creep at all to the
        /// composed round would be a second door into it, past the one thing
        /// that checked.
        /// </para>
        /// <para>
        /// Matched by id and never by reference, because a type id names one row of
        /// <c>content/units.txt</c> for ever, and two readings of that file
        /// produce two objects for one row.
        /// </para>
        /// </remarks>
        public void Choose(UnitType creep)
        {
            if (!_listing || creep is null)
            {
                return;
            }

            UnitType sent = null;

            foreach (UnitType offered in _offered)
            {
                if (offered.Id == creep.Id)
                {
                    sent = offered;
                }
            }

            if (sent is null)
            {
                return;
            }

            int box = _listingAt;

            Close();
            _round.Send(box, sent);
            SoundDirector.Play(Sound.AddCreep);
            Redraw();
        }

        /// <summary>Sends one more of what the open list's box holds.</summary>
        public void More()
        {
            if (!_listing || !_round.CanSendMore(_listingAt))
            {
                return;
            }

            int box = _listingAt;

            Close();
            _round.SendMore(box);
            SoundDirector.Play(Sound.AddCreep);
            Redraw();
        }

        /// <summary>
        /// Sends one fewer. At one this empties the box, which takes it out of
        /// the row — unless the box holds creeps the round carries, which are a
        /// floor it does not lower past.
        /// </summary>
        public void Fewer()
        {
            if (!_listing || _listingAt >= _round.Slots.Count || !_round.CanSendFewer(_listingAt))
            {
                return;
            }

            int box = _listingAt;

            Close();
            _round.SendFewer(box);
            SoundDirector.Play(Sound.Drop);
            Redraw();
        }

        /// <summary>
        /// A press landed on a box, at a point in the panel's own coordinates.
        /// </summary>
        /// <remarks>
        /// <b>The devices are read in the pointer callbacks and everything else
        /// takes arguments</b>, the same split <see cref="BuildInput"/> and
        /// <see cref="OrbitCameraRig"/> use: this, <see cref="Drag"/> and
        /// <see cref="Release"/> are what the class actually does, and a test
        /// drives a rearrangement through exactly the path a hand does with no
        /// device attached.
        /// </remarks>
        public void Grab(int index, float panelX)
        {
            if (_round.IsFixed || index < 0 || index >= _round.Slots.Count)
            {
                return;
            }

            _from = index;
            _card.Hide();
            SoundDirector.Play(Sound.Grab);
            _to = index;
            _grabbedAt = panelX;
            _offset = 0f;
            _moved = false;

            Restyle();
        }

        /// <summary>
        /// The pointer moved while a box was held. Marks where a drop would put
        /// it.
        /// </summary>
        public void Drag(float panelX)
        {
            if (_from < 0)
            {
                return;
            }

            _offset = panelX - _grabbedAt;

            if (Mathf.Abs(_offset) > DragSlack)
            {
                _moved = true;
            }

            _to = _moved ? Landing(panelX) : _from;

            Restyle();
        }

        /// <summary>
        /// The box was let go. A press that never travelled is a click, and a
        /// click opens the box's list.
        /// </summary>
        public void Release()
        {
            if (_from < 0)
            {
                return;
            }

            int from = _from;
            int to = _to;
            bool moved = _moved;

            _from = -1;
            _to = -1;
            _offset = 0f;
            _moved = false;

            if (!moved)
            {
                Restyle();
                Open(from);

                return;
            }

            if (from == to)
            {
                Restyle();

                return;
            }

            Close();
            _round.Rearrange(from, to);
            SoundDirector.Play(Sound.Drop);
            Redraw();
        }

        /// <summary>
        /// Whether the pointer is over this panel's chrome -- the row or an open
        /// list -- rather than over the board behind it.
        /// </summary>
        public bool Covers(Vector2 screenPoint) => RuntimePanel.Covers(Document, screenPoint);

        /// <summary>
        /// Where a drop at a point in the panel's own coordinates would put the
        /// held box: how many of the boxes that are staying put it has been
        /// carried past.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Counted, never indexed, and that is the whole of the arithmetic.</b>
        /// <see cref="ComposedRound.Rearrange"/> takes the box out of the row
        /// and then puts it back, so what it is handed is a position in the row
        /// <i>without</i> it — which is exactly how many of the others the
        /// pointer has passed. Taking the index of the last box whose middle was
        /// passed is the same number only while the held box is to the left of
        /// it, because removing it shifts everything after it down by one and
        /// nothing before it. So a rightward drag came out right and a leftward
        /// one landed a box too far left: grab the last of three, drop it
        /// between the first two, and it went to the front.
        /// </para>
        /// <para>
        /// <b>The held box is skipped rather than measured.</b> It is carried
        /// under the pointer, so its drawn middle travels with the thing being
        /// compared against it — and it is not one of the boxes a landing is
        /// counted among, because it is the one being placed. The trailing empty
        /// box is not counted either: there is nothing in it to arrive before.
        /// </para>
        /// </remarks>
        public int Landing(float panelX)
        {
            int landing = 0;

            for (int index = 0; index < _round.Slots.Count && index < _boxes.Count; index++)
            {
                if (index != _from && panelX > _boxes[index].worldBound.center.x)
                {
                    landing++;
                }
            }

            return landing;
        }

        /// <summary>
        /// The settings object is made here rather than loaded, so it is
        /// destroyed here too -- nothing else holds it and an orphaned one
        /// outlives the play session that made it.
        /// </summary>
        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        // ---------------------------------------------------------------
        // Building
        // ---------------------------------------------------------------

        private Label _caption;

        private void Assemble(UIDocument document, ComposedRound round)
        {
            _round = round;
            _card = new CreepCard();
            _panel = RuntimePanel.Settings("Wave panel", PanelSortingOrder);

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _row = Row();
            document.rootVisualElement.Add(_row);

            VisualElement tray = Tray();
            _row.Add(tray);

            _scroller = Strip();
            tray.Add(_scroller);
            AddFades();
            tray.Add(Summary());
            tray.Add(Marked());

            _list = ListPanel();
            document.rootVisualElement.Add(_list);
            _list.RegisterCallback<GeometryChangedEvent>(_ => FollowList());
            _scroller.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => FollowList());
            document.rootVisualElement.Add(_card.Card);

            Redraw();
        }

        private static VisualElement Row()
        {
            var row = new VisualElement { name = "Wave", pickingMode = PickingMode.Ignore };

            row.style.position = Position.Absolute;
            row.style.left = 0f;
            row.style.right = 0f;
            row.style.bottom = 0f;
            row.style.height = BarHeight;
            row.style.paddingLeft = RuntimePanel.Margin;
            row.style.paddingRight = RuntimePanel.Margin;
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.alignItems = Align.FlexEnd;

            return row;
        }

        private static VisualElement Tray()
        {
            var tray = new VisualElement { name = "Tray" };

            ChromeTheme.Surface(tray);
            ChromeTheme.DropShadow(tray, ChromeTheme.Radius.L);
            tray.style.borderBottomWidth = 0f;
            tray.style.borderBottomLeftRadius = 0f;
            tray.style.borderBottomRightRadius = 0f;
            tray.style.flexDirection = FlexDirection.Row;
            tray.style.alignItems = Align.Center;
            tray.style.flexShrink = 1f;
            tray.style.minWidth = 0f;
            tray.style.maxWidth = Length.Percent(100f);
            tray.style.paddingTop = ChromeTheme.Space.S;
            tray.style.paddingBottom = ChromeTheme.Space.XS;
            tray.style.paddingLeft = ChromeTheme.Space.M;
            tray.style.paddingRight = ChromeTheme.Space.XL;

            return tray;
        }

        private static ScrollView Strip()
        {
            var scroller = new ScrollView(ScrollViewMode.Horizontal) { name = "Scroller" };

            scroller.style.flexShrink = 1f;
            scroller.style.minWidth = 0f;
            scroller.style.height = StripHeight;
            scroller.horizontalScrollerVisibility = ScrollerVisibility.Auto;
            scroller.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroller.contentContainer.style.flexDirection = FlexDirection.Row;
            scroller.contentContainer.style.alignItems = Align.FlexStart;
            Slim(scroller.horizontalScroller);

            return scroller;
        }

        private void AddFades()
        {
            var fades = new VisualElement { name = "Fades", pickingMode = PickingMode.Ignore };
            fades.style.position = Position.Absolute;
            fades.style.left = 0f;
            fades.style.right = 0f;
            fades.style.top = 0f;
            fades.style.height = CardHeight;
            _scroller.hierarchy.Add(fades);

            _fadeStart = ChromeTheme.EdgeFade("FadeStart", true, ChromeTheme.Palette.InkSolid);
            _fadeEnd = ChromeTheme.EdgeFade("FadeEnd", false, ChromeTheme.Palette.InkSolid);
            fades.Add(_fadeStart);
            fades.Add(_fadeEnd);
            _fadeStart.Add(Cue(true));
            _fadeEnd.Add(Cue(false));

            _scroller.horizontalScroller.valueChanged += _ => FollowFades();
            _scroller.horizontalScroller.slider.RegisterCallback<ChangeEvent<float>>(_ => FollowFades());
            _scroller.RegisterCallback<GeometryChangedEvent>(_ => FollowFades());
            _scroller.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => FollowFades());
            FollowFades();
        }

        private static VisualElement Cue(bool start)
        {
            ChromeIcon arrow = ChromeIcons.Of(IconKind.Arrow, ChromeTheme.Size.IconLarge, ChromeTheme.Palette.Gold);
            arrow.pickingMode = PickingMode.Ignore;
            arrow.style.position = Position.Absolute;
            arrow.style.top = Length.Percent(50f);
            arrow.style.marginTop = -ChromeTheme.Size.IconLarge * 0.5f;

            if (start)
            {
                arrow.style.left = 0f;
                arrow.style.rotate = new Rotate(180f);
            }
            else
            {
                arrow.style.right = 0f;
            }

            return arrow;
        }

        private void FollowFades()
        {
            float overflow = _scroller.contentContainer.layout.width - _scroller.contentViewport.layout.width;
            float offset = _scroller.scrollOffset.x;
            bool scrolls = overflow > 1f;

            _fadeStart.style.display = scrolls && offset > 1f ? DisplayStyle.Flex : DisplayStyle.None;
            _fadeEnd.style.display = scrolls && offset < overflow - 1f ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void Slim(Scroller scroller)
        {
            scroller.lowButton.style.display = DisplayStyle.None;
            scroller.highButton.style.display = DisplayStyle.None;
            scroller.style.height = ScrollerAllowance - ChromeTheme.Space.XS;
            scroller.style.marginTop = ChromeTheme.Space.XS;
            scroller.style.backgroundColor = ChromeTheme.Palette.Clear;
            ChromeTheme.BorderWidth(scroller, 0f);

            Slider slider = scroller.slider;
            slider.style.marginLeft = 0f;
            slider.style.marginRight = 0f;
            slider.style.marginTop = 0f;
            slider.style.marginBottom = 0f;
            slider.style.left = 0f;
            slider.style.right = 0f;

            VisualElement tracker = slider.Q(className: BaseSlider<float>.trackerUssClassName);

            if (tracker != null)
            {
                tracker.style.backgroundColor = ChromeTheme.Palette.Well;
                ChromeTheme.BorderWidth(tracker, 0f);
                tracker.style.top = Length.Percent(50f);
                tracker.style.height = ChromeTheme.Space.XS;
                tracker.style.marginTop = -ChromeTheme.Space.XS * 0.5f;
                ChromeTheme.Rounded(tracker, ChromeTheme.Space.XS * 0.5f);
            }

            VisualElement dragger = slider.Q(className: BaseSlider<float>.draggerUssClassName);

            if (dragger != null)
            {
                dragger.style.backgroundColor = ChromeTheme.Palette.Trim;
                ChromeTheme.BorderWidth(dragger, 0f);
                dragger.style.top = Length.Percent(50f);
                dragger.style.height = ChromeTheme.Space.S - ChromeTheme.Border.Strong;
                dragger.style.marginTop = -(ChromeTheme.Space.S - ChromeTheme.Border.Strong) * 0.5f;
                ChromeTheme.Rounded(dragger, ChromeTheme.Border.Bevel);
            }

            VisualElement border = slider.Q(className: BaseSlider<float>.draggerBorderUssClassName);

            if (border != null)
            {
                border.style.display = DisplayStyle.None;
            }
        }

        private static VisualElement Marked()
        {
            Label mark = Unsigned.Mark(string.Join(", ", ChromeTheme.Caps(ScoreSheet.ThisWaveLabel), WorthLead.Trim()));
            mark.style.position = Position.Absolute;
            mark.style.right = ChromeTheme.Space.XL;
            mark.style.bottom = Length.Percent(100f);
            mark.style.marginBottom = ChromeTheme.Space.XS;
            mark.style.fontSize = ChromeTheme.Type.Caption;
            mark.style.backgroundColor = ChromeTheme.Palette.Ink;
            ChromeTheme.Rounded(mark, ChromeTheme.Radius.S);
            return mark;
        }

        private VisualElement Summary()
        {
            var summary = new VisualElement { name = "Summary", pickingMode = PickingMode.Ignore };
            summary.style.flexDirection = FlexDirection.Row;
            summary.style.alignItems = Align.Center;
            summary.style.flexShrink = 0f;
            summary.style.marginBottom = ScrollerAllowance * 0.5f;

            summary.Add(ChromeTheme.Divider());

            var column = new VisualElement { name = "Cost", pickingMode = PickingMode.Ignore };
            column.style.justifyContent = Justify.Center;
            summary.Add(column);

            _caption = ChromeTheme.Label(ChromeTheme.Caps(ScoreSheet.ThisWaveLabel), TextRole.Caption, "CostCaption");
            column.Add(_caption);

            var figure = new VisualElement { name = "CostFigure", pickingMode = PickingMode.Ignore };
            figure.style.flexDirection = FlexDirection.Row;
            figure.style.alignItems = Align.Center;
            figure.style.marginTop = ChromeTheme.Space.XS;
            column.Add(figure);

            ChromeIcon gold = ChromeIcons.Of(IconKind.Gold, ChromeTheme.Size.Icon, ChromeTheme.Palette.Gold);
            gold.style.marginRight = ChromeTheme.Space.S;
            figure.Add(gold);

            _charge = ChromeTheme.Label(string.Empty, TextRole.Heading, "Charge");
            _charge.style.color = ChromeTheme.Palette.Gold;
            figure.Add(_charge);

            _worth = ChromeTheme.Label(string.Empty, TextRole.Small, "Worth");
            column.Add(_worth);

            return summary;
        }

        private void Redraw()
        {
            int before = _boxes.Count;
            Vector2 offset = _scroller.scrollOffset;

            _scroller.Clear();
            _boxes.Clear();
            _hovered = -1;
            _card.Hide();

            IReadOnlyList<WaveSlot> slots = _round.Slots;

            for (int index = 0; index < slots.Count; index++)
            {
                AddBox(index, _round.CreepIn(index), slots[index].Count);
            }

            if (!_round.IsFixed)
            {
                AddEmptyBox(slots.Count);
            }

            Restyle();
            Recost();

            bool grew = _boxes.Count > before;

            _scroller.schedule.Execute(() =>
            {
                if (grew)
                {
                    _scroller.ScrollTo(_boxes[_boxes.Count - 1]);
                }
                else
                {
                    _scroller.scrollOffset = offset;
                }
            });

            Changed?.Invoke();
        }

        private void Recost()
        {
            int charge = _round.WaveCharge();
            int worth = _round.WaveWorth();

            _charge.text = RosterNames.Gold(charge);

            bool carried = worth != charge;
            _worth.text = carried ? WorthLead + RosterNames.Gold(worth) : string.Empty;
            _worth.style.display = carried ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void AddBox(int index, UnitType creep, int count)
        {
            if (index > 0)
            {
                _scroller.Add(Arrow());
            }

            VisualElement box = Box(ChromeTheme.Size.Card, "Box " + RosterNames.Of(creep));
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.FlexStart;
            box.style.paddingTop = ChromeTheme.Space.S;

            var tile = new VisualElement { name = "Tile", pickingMode = PickingMode.Ignore };
            tile.style.width = ChromeTheme.Size.Portrait;
            tile.style.height = ChromeTheme.Size.Portrait;
            tile.style.flexShrink = 0f;
            tile.style.backgroundColor = ChromeTheme.Palette.Well;
            ChromeTheme.Rounded(tile, ChromeTheme.Radius.M);
            ChromeTheme.Outline(tile, ChromeTheme.Palette.TrimQuiet);
            tile.style.overflow = Overflow.Hidden;
            box.Add(tile);

            VisualElement picture = RosterThumbnails.Of(creep);

            if (picture != null)
            {
                tile.Add(picture);
            }

            Label name = ChromeTheme.Label(RosterNames.Of(creep), TextRole.Small, "Name");
            name.style.color = ChromeTheme.Palette.Text;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.unityTextAlign = TextAnchor.MiddleCenter;
            name.style.marginTop = ChromeTheme.Space.XS;
            name.style.maxWidth = ChromeTheme.Size.Card - ChromeTheme.Space.M;
            name.style.overflow = Overflow.Hidden;
            name.style.textOverflow = TextOverflow.Ellipsis;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            box.Add(name);

            Label order = ChromeTheme.Badge(
                (_round.ReleasePosition(index) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ChromeTheme.Palette.Gold,
                ChromeTheme.Palette.GoldInk,
                "Order");
            Corner(order, left: true);
            box.Add(order);

            int held = _round.HoldOf(index);
            Label starts = ChromeTheme.Badge(
                OrderWords.Clock(_round.FirstReleaseOf(index)),
                held > 0 ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.Control,
                held > 0 ? ChromeTheme.Palette.InkSolid : ChromeTheme.Palette.Text,
                "Starts");
            Corner(starts, left: false);
            box.Add(starts);

            box.Add(Stepper(index, creep, count));
            box.Add(HoldStepper(index, held));

            int grabbed = index;

            box.RegisterCallback<PointerDownEvent>(pointer =>
            {
                box.CapturePointer(pointer.pointerId);
                Grab(grabbed, pointer.position.x);
            });

            box.RegisterCallback<PointerMoveEvent>(pointer => Drag(pointer.position.x));

            box.RegisterCallback<PointerUpEvent>(pointer => box.ReleasePointer(pointer.pointerId));

            box.RegisterCallback<PointerCaptureOutEvent>(_ => Release());

            box.RegisterCallback<PointerEnterEvent>(_ =>
            {
                _hovered = grabbed;
                Restyle();

                if (!_listing)
                {
                    Inspect(grabbed);
                }
            });

            box.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (_hovered == grabbed)
                {
                    _hovered = -1;
                    Restyle();

                    if (!_listing)
                    {
                        StopInspecting();
                    }
                }
            });

            _scroller.Add(box);
            _boxes.Add(box);
        }

        private static void Corner(VisualElement badge, bool left)
        {
            badge.style.position = Position.Absolute;
            badge.style.top = ChromeTheme.Space.XS;

            if (left)
            {
                badge.style.left = ChromeTheme.Space.XS;
            }
            else
            {
                badge.style.right = ChromeTheme.Space.XS;
            }
        }

        private VisualElement Stepper(int index, UnitType creep, int count)
        {
            var row = new VisualElement { name = "Stepper", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.width = ChromeTheme.Size.Card - ChromeTheme.Space.S * 2f;
            row.style.height = StepperSize;
            row.style.flexShrink = 0f;
            row.style.marginTop = ChromeTheme.Space.XS;

            bool fewer = _round.CanSendFewer(index);
            bool more = _round.CanSendMore(index);

            row.Add(Steppable(StepButton("Fewer", IconKind.Minus, fewer ? ChromeTheme.Palette.Text : ChromeTheme.Palette.TextDim, () => Decrease(index))));

            var middle = new VisualElement { name = "Tally", pickingMode = PickingMode.Ignore };
            middle.style.flexDirection = FlexDirection.Row;
            middle.style.alignItems = Align.Center;
            middle.style.flexShrink = 1f;
            middle.style.minWidth = 0f;
            row.Add(middle);

            Label sending = ChromeTheme.Label(RosterNames.Count(count), TextRole.Small, "Sending");
            sending.style.color = ChromeTheme.Palette.Text;
            sending.style.unityFontStyleAndWeight = FontStyle.Bold;
            sending.style.marginRight = ChromeTheme.Space.XS;
            middle.Add(sending);

            Label cost = ChromeTheme.Label(RosterNames.Gold(_round.PriceOf(creep, count)), TextRole.Caption, "SlotCost");
            cost.style.letterSpacing = 0f;
            cost.style.color = ChromeTheme.Palette.Gold;
            cost.style.whiteSpace = WhiteSpace.NoWrap;
            middle.Add(cost);

            row.Add(Steppable(StepButton("More", IconKind.Plus, more ? ChromeTheme.Palette.Gold : ChromeTheme.Palette.TextDim, () => Increase(index))));

            return row;
        }

        public void HoldLonger(int index) => HoldBy(index, OrderWords.HoldStepTicks);

        public void HoldShorter(int index) => HoldBy(index, -OrderWords.HoldStepTicks);

        private void HoldBy(int index, int ticks)
        {
            if (index < 0 || index >= _round.Slots.Count)
            {
                return;
            }

            int next = _round.HoldOf(index) + ticks;

            if (!_round.CanHold(index, next))
            {
                _round.Refuse();

                return;
            }

            Close();
            _round.Hold(index, next);
            SoundDirector.Play(Sound.Click);
            Redraw();
        }

        private VisualElement HoldStepper(int index, int held)
        {
            var row = new VisualElement { name = "Hold", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.width = ChromeTheme.Size.Card - ChromeTheme.Space.S * 2f;
            row.style.height = StepperSize;
            row.style.flexShrink = 0f;
            row.style.marginTop = ChromeTheme.Space.XS;

            bool shorter = _round.CanHold(index, held - OrderWords.HoldStepTicks);
            bool longer = _round.CanHold(index, held + OrderWords.HoldStepTicks);

            row.Add(Steppable(StepButton("HoldShorter", IconKind.Minus, shorter ? ChromeTheme.Palette.Text : ChromeTheme.Palette.TextDim, () => HoldShorter(index))));

            Label words = ChromeTheme.Label(OrderWords.HoldOf(held), TextRole.Caption, "HoldTime");
            words.style.letterSpacing = 0f;
            words.style.whiteSpace = WhiteSpace.NoWrap;
            words.style.color = held > 0 ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.TextMuted;
            row.Add(words);

            row.Add(Steppable(StepButton("HoldLonger", IconKind.Plus, longer ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.TextDim, () => HoldLonger(index))));

            return row;
        }

        private VisualElement Steppable(VisualElement button)
        {
            if (_round.IsFixed)
            {
                button.style.visibility = Visibility.Hidden;
            }

            return button;
        }

        public void Caption(string words) => _caption.text = ChromeTheme.Caps(words);

        private static Button StepButton(string name, IconKind kind, Color tint, Action pressed)
        {
            var button = new Button(pressed) { name = name, text = string.Empty };

            ChromeTheme.NoChrome(button);
            button.style.width = StepperSize;
            button.style.height = StepperSize;
            button.style.flexShrink = 0f;
            button.style.paddingLeft = 0f;
            button.style.paddingRight = 0f;
            button.style.paddingTop = 0f;
            button.style.paddingBottom = 0f;
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;
            ChromeTheme.Rounded(button, ChromeTheme.Radius.Pill);
            ChromeTheme.Outline(button, ChromeTheme.Palette.TrimQuiet);
            ChromeTheme.Interactive(
                button,
                ChromeTheme.Palette.Control,
                ChromeTheme.Palette.ControlHover,
                ChromeTheme.Palette.ControlPress,
                ChromeTheme.Palette.Control);

            ChromeIcon icon = ChromeIcons.Of(kind, ChromeTheme.Size.Icon * 0.7f, tint);
            button.Add(icon);

            button.RegisterCallback<PointerDownEvent>(pointer => pointer.StopPropagation());

            return button;
        }

        private static VisualElement Arrow()
        {
            ChromeIcon arrow = ChromeIcons.Of(IconKind.Arrow, ArrowSize, ChromeTheme.Palette.TextDim);
            arrow.style.alignSelf = Align.Center;
            arrow.style.marginLeft = ChromeTheme.Space.XS;
            arrow.style.marginRight = ChromeTheme.Space.XS;
            return arrow;
        }

        private void AddEmptyBox(int index)
        {
            VisualElement box = Box(EmptyBoxWidth, "Empty box");
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.marginLeft = index > 0 ? ChromeTheme.Space.M : 0f;
            ChromeTheme.Outline(box, ChromeTheme.Palette.Trim);
            ChromeTheme.Interactive(
                box,
                ChromeTheme.Palette.Control,
                ChromeTheme.Palette.ControlHover,
                ChromeTheme.Palette.ControlPress,
                ChromeTheme.Palette.Control);

            Label plus = ChromeTheme.Label("+", TextRole.Title, "Plus");
            plus.style.color = ChromeTheme.Palette.Gold;
            plus.style.unityTextAlign = TextAnchor.MiddleCenter;
            box.Add(plus);

            box.RegisterCallback<PointerDownEvent>(_ => Open(index));

            _scroller.Add(box);
            _boxes.Add(box);
        }

        private static VisualElement Box(float width, string name)
        {
            var box = new VisualElement { name = name };

            box.style.width = width;
            box.style.height = CardHeight;
            box.style.flexShrink = 0f;
            box.style.flexDirection = FlexDirection.Column;
            box.style.backgroundColor = ChromeTheme.Palette.Raised;
            ChromeTheme.Rounded(box, ChromeTheme.Radius.M);
            ChromeTheme.Outline(box, ChromeTheme.Palette.TrimQuiet);

            return box;
        }

        private void Restyle()
        {
            for (int index = 0; index < _boxes.Count && index < _round.Slots.Count; index++)
            {
                VisualElement box = _boxes[index];
                bool held = index == _from;
                bool target = _from >= 0 && index == _to && !held;

                box.style.backgroundColor = held
                    ? ChromeTheme.Palette.MineDeep
                    : target || (_from < 0 && index == _hovered) ? ChromeTheme.Palette.ControlHover : ChromeTheme.Palette.Raised;

                ChromeTheme.BorderColor(
                    box,
                    held ? ChromeTheme.Palette.Mine : target ? ChromeTheme.Palette.Gold : ChromeTheme.Palette.TrimQuiet);

                box.style.translate = new Translate(held ? _offset : 0f, 0f);
            }
        }

        private void FollowList()
        {
            if (_listing)
            {
                Place(_listingAt);
            }
        }

        private static VisualElement ListPanel()
        {
            var list = new VisualElement { name = "List" };

            list.style.position = Position.Absolute;
            list.style.width = ListWidth;
            list.style.flexDirection = FlexDirection.Row;
            list.style.flexWrap = Wrap.NoWrap;
            list.style.alignItems = Align.FlexStart;
            ChromeTheme.Surface(list, ChromeTheme.Radius.M);
            list.style.backgroundColor = ChromeTheme.Palette.InkSolid;
            ChromeTheme.Pad(list, ChromeTheme.Space.S, ChromeTheme.Space.S);
            list.style.paddingRight = 0f;
            ChromeTheme.DropShadow(list, ChromeTheme.Radius.M);
            list.style.display = DisplayStyle.None;

            return list;
        }

        private void DrawList(int index, IReadOnlyList<UnitType> creeps, bool filled)
        {
            _list.Clear();
            _choices.Clear();
            _choiceCreeps.Clear();
            _offered.Clear();
            _card.Hide();
            _list.style.display = DisplayStyle.Flex;

            if (filled)
            {
                if (_round.CanSendMore(index))
                {
                    UnitType creep = _round.CreepIn(index);

                    AddChoice("One more   " + RosterNames.Gold(_round.PriceOf(creep)), More, null);
                }

                if (_round.CanSendFewer(index))
                {
                    AddChoice("One fewer", Fewer, null);
                }
            }

            foreach (UnitType creep in creeps)
            {
                UnitType chosen = creep;

                AddChoice(
                    RosterNames.Of(creep) + "   " + RosterNames.Gold(_round.PriceOf(creep)),
                    () => Choose(chosen),
                    creep);

                _offered.Add(creep);
            }

            int columns = _choices.Count > RowsPerColumn ? 2 : 1;
            int perColumn = (_choices.Count + columns - 1) / columns;
            _list.style.width = ChromeTheme.Space.S + columns * (RowWidth + ChromeTheme.Space.S) + ListSlack;
            _list.style.height = StyleKeyword.Auto;

            for (int column = 0; column < columns; column++)
            {
                var rows = new VisualElement { name = "Column" };
                rows.style.flexDirection = FlexDirection.Column;
                rows.style.flexShrink = 0f;

                for (int row = column * perColumn; row < Mathf.Min(_choices.Count, (column + 1) * perColumn); row++)
                {
                    rows.Add(_choices[row]);
                }

                _list.Add(rows);
            }

            Place(index);
        }

        private void AddChoice(string wording, Action taken, UnitType creep)
        {
            var button = new Button { name = wording, text = wording };

            ChromeTheme.StyleButton(button, ButtonRole.Secondary, -1f, ChromeTheme.Size.ButtonHeightSmall);
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.style.whiteSpace = WhiteSpace.NoWrap;
            button.style.width = RowWidth;
            button.style.paddingLeft = ChromeTheme.Space.M;
            button.style.paddingRight = ChromeTheme.Space.M;
            button.style.marginTop = 0f;
            button.style.marginBottom = ChromeTheme.Space.XS;
            button.style.marginRight = ChromeTheme.Space.S;
            button.clicked += taken;

            if (!(creep is null))
            {
                VisualElement tile = HexWheelReadout.Tile(creep, ListPortrait, ChromeTheme.Palette.TrimQuiet);
                tile.style.position = Position.Absolute;
                tile.style.left = ChromeTheme.Space.XS;
                tile.style.top = (ChromeTheme.Size.ButtonHeightSmall - ListPortrait) * 0.5f - ChromeTheme.Border.Hairline;
                ChromeTheme.Rounded(tile, ChromeTheme.Radius.S);
                button.Add(tile);
                button.style.paddingLeft = ChromeTheme.Space.XS + ListPortrait + ChromeTheme.Space.S;

                int choice = _choices.Count;
                button.RegisterCallback<PointerEnterEvent>(_ => InspectChoice(choice));
                button.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (_card.IsShown && ReferenceEquals(_card.Showing, creep))
                    {
                        StopInspecting();
                    }
                });
            }

            _choices.Add(button);
            _choiceCreeps.Add(creep);
        }

        private void Place(int index)
        {
            if (index < 0 || index >= _boxes.Count)
            {
                return;
            }

            Rect box = _boxes[index].worldBound;
            Rect panel = _list.parent.worldBound;

            if (float.IsNaN(box.yMin) || float.IsNaN(panel.height) || panel.height <= 0f)
            {
                return;
            }

            float width = _list.style.width.value.value;

            _list.style.left = Mathf.Max(RuntimePanel.Margin, Mathf.Min(box.xMin, panel.width - width - RuntimePanel.Margin));
            _list.style.bottom = panel.height - box.yMin + ChromeTheme.Space.S;
        }
    }
}
