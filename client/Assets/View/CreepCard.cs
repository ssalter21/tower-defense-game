using System.Collections.Generic;
using System.Globalization;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public sealed class CreepCard
    {
        public const string HealthLabel = "Health";

        public const string ShieldLabel = "Shield";

        public const string ArmourLabel = "Armour";

        public const string SpeedLabel = "Speed";

        public const string LeakLabel = "Max leak";

        public const string BountyLabel = "Bounty";

        public const string SpeedUnit = "hex/s";

        public const string LeakUnit = "health";

        public const string BountyUnit = "gold";

        private const float MilliHexPerHex = 1000f;

        private readonly VisualElement _card;

        private readonly VisualElement _body;

        public CreepCard()
        {
            _card = new VisualElement { name = "CreepCard", pickingMode = PickingMode.Ignore };
            ChromeTheme.Surface(_card, ChromeTheme.Radius.L);
            ChromeTheme.DropShadow(_card, ChromeTheme.Radius.L);
            ChromeTheme.Pad(_card, ChromeTheme.Space.L, ChromeTheme.Space.L);
            _card.style.backgroundColor = ChromeTheme.Palette.InkSolid;
            _card.style.position = Position.Absolute;
            _card.style.width = ChromeTheme.Size.Readout;
            _card.style.display = DisplayStyle.None;

            _body = new VisualElement { name = "Body", pickingMode = PickingMode.Ignore };
            _card.Add(_body);

            _card.Add(HexWheelReadout.CardMark());

            _card.RegisterCallback<GeometryChangedEvent>(_ => Replace());
            _card.schedule.Execute(Replace).Every(RefollowMilliseconds);
        }

        private const long RefollowMilliseconds = 50;

        private System.Action _placement;

        public void PlaceWith(System.Action placement)
        {
            _placement = placement;
            Replace();
        }

        private void Replace()
        {
            if (IsShown)
            {
                _placement?.Invoke();
            }
        }

        public VisualElement Card => _card;

        public bool IsShown => _card.style.display == DisplayStyle.Flex;

        public UnitType Showing { get; private set; }

        public string Effect { get; private set; } = string.Empty;

        public string Flavour { get; private set; } = string.Empty;

        public void Show(UnitType creep, int price) => Show(creep, price, -1f);

        public void Show(UnitType creep, int price, float crossingSeconds) => Show(creep, price, crossingSeconds, crossingSeconds);

        public void Show(UnitType creep, int price, float crossingSeconds, float crossingBefore)
        {
            if (creep is null)
            {
                Hide();

                return;
            }

            Showing = creep;
            _body.Clear();
            _body.Add(Heading(creep, price));

            Flavour = FlavourWords.Of(creep);

            if (Flavour.Length > 0)
            {
                _body.Add(FlavourWords.Line(Flavour));
            }

            Effect = EffectWords.Joined(creep);

            foreach (string line in EffectWords.Of(creep))
            {
                _body.Add(HexWheelReadout.EffectLine(line));
            }

            var rule = new VisualElement { name = "Rule", pickingMode = PickingMode.Ignore };
            rule.style.height = ChromeTheme.Border.Hairline;
            rule.style.marginTop = ChromeTheme.Space.M;
            rule.style.marginBottom = ChromeTheme.Space.S;
            rule.style.backgroundColor = ChromeTheme.Palette.TrimQuiet;
            _body.Add(rule);

            var figures = new VisualElement { name = "Figures", pickingMode = PickingMode.Ignore };

            foreach (VisualElement figure in Figures(creep, price, crossingSeconds, crossingBefore))
            {
                figures.Add(figure);
            }

            _body.Add(figures);
            _card.style.visibility = Visibility.Hidden;
            _card.style.display = DisplayStyle.Flex;
        }

        public void Hide()
        {
            _placement = null;
            Showing = null;
            Effect = string.Empty;
            Flavour = string.Empty;
            _body.Clear();
            _card.style.display = DisplayStyle.None;
        }

        public void Above(Rect anchor, Rect area)
        {
            if (!Usable(anchor) || !Usable(area))
            {
                return;
            }

            float width = ChromeTheme.Size.Readout;
            float height = Height();
            float left = Mathf.Clamp(anchor.center.x - (width * 0.5f), RuntimePanel.Margin, Mathf.Max(RuntimePanel.Margin, area.width - RuntimePanel.Margin - width));
            float top = Mathf.Max(RuntimePanel.Margin, anchor.yMin - ChromeTheme.Space.S - height);

            _card.style.left = left;
            _card.style.top = top;
            _card.style.visibility = Visibility.Visible;
        }

        public void Beside(Rect list, Rect row, Rect area)
        {
            if (!Usable(list) || !Usable(row) || !Usable(area))
            {
                return;
            }

            float width = ChromeTheme.Size.Readout;
            float height = Height();
            bool right = list.xMax + ChromeTheme.Space.S + width <= area.width - RuntimePanel.Margin;
            float left = right ? list.xMax + ChromeTheme.Space.S : list.xMin - ChromeTheme.Space.S - width;
            float top = Mathf.Clamp(row.center.y - (height * 0.5f), RuntimePanel.Margin, Mathf.Max(RuntimePanel.Margin, area.height - RuntimePanel.Margin - height));

            _card.style.left = Mathf.Max(RuntimePanel.Margin, left);
            _card.style.top = top;
            _card.style.visibility = Visibility.Visible;
        }

        public static string HealthOf(UnitType creep) => Number(creep.MaxHp);

        public static string SpeedOf(UnitType creep) =>
            (creep.SpeedMilliHexPerTick * Match.TicksPerSecond / MilliHexPerHex).ToString("0.##", CultureInfo.InvariantCulture);

        public static string ArmourWord(ArmourType armour) => armour.ToString();

        private static bool Usable(Rect rect) =>
            !float.IsNaN(rect.x) && !float.IsNaN(rect.y) && rect.width > 0f && rect.height > 0f;

        private float Height()
        {
            float height = _card.layout.height;

            return float.IsNaN(height) || height <= 0f ? ChromeTheme.Size.Readout : height;
        }

        private static VisualElement Heading(UnitType creep, int price)
        {
            var heading = new VisualElement { name = "Heading", pickingMode = PickingMode.Ignore };
            heading.style.flexDirection = FlexDirection.Row;
            heading.style.alignItems = Align.Center;

            VisualElement tile = HexWheelReadout.Tile(creep, ChromeTheme.Size.PortraitLarge, ChromeTheme.Palette.Trim);
            tile.style.marginRight = ChromeTheme.Space.M;
            heading.Add(tile);

            var words = new VisualElement { name = "Words", pickingMode = PickingMode.Ignore };
            words.style.flexGrow = 1f;
            words.style.flexShrink = 1f;
            heading.Add(words);

            Label name = ChromeTheme.Label(RosterNames.Of(creep), TextRole.Heading, "Name");
            name.style.whiteSpace = WhiteSpace.Normal;
            words.Add(name);

            var cost = new VisualElement { name = "Cost", pickingMode = PickingMode.Ignore };
            cost.style.flexDirection = FlexDirection.Row;
            cost.style.alignItems = Align.Center;
            cost.style.marginTop = ChromeTheme.Space.XS;
            words.Add(cost);

            ChromeIcon coin = ChromeIcons.Of(IconKind.Gold, ChromeTheme.Size.Icon * 0.8f, ChromeTheme.Palette.Gold);
            coin.style.marginRight = ChromeTheme.Space.XS;
            cost.Add(coin);

            Label figure = ChromeTheme.Label(RosterNames.Gold(price), TextRole.Body, "Price");
            figure.style.color = ChromeTheme.Palette.Gold;
            figure.style.unityFontStyleAndWeight = FontStyle.Bold;
            cost.Add(figure);

            if (creep.ArmourType != ArmourType.None)
            {
                Label armour = ChromeTheme.Badge(
                    ChromeTheme.Caps(ArmourWord(creep.ArmourType)),
                    ChromeTheme.Palette.Control,
                    ChromeTheme.Palette.Text,
                    "ArmourType");
                armour.style.alignSelf = Align.FlexStart;
                armour.style.marginTop = ChromeTheme.Space.S;
                armour.style.letterSpacing = ChromeTheme.Type.CaptionTracking;
                ChromeTheme.Outline(armour, ChromeTheme.Palette.TrimQuiet);
                words.Add(armour);
            }

            return heading;
        }

        private static IEnumerable<VisualElement> Figures(UnitType creep, int price, float crossingSeconds, float crossingBefore)
        {
            yield return HexWheelReadout.Figure(IconKind.Health, HealthLabel, HealthOf(creep), string.Empty, PickedRows.Was(creep, HealthOf));

            if (price > 0)
            {
                yield return HexWheelReadout.Figure(IconKind.Health, BuildFigures.HealthPerGoldLabel, BuildFigures.HealthPerGoldOf(creep, price), string.Empty, PickedRows.Was(creep, row => BuildFigures.HealthPerGoldOf(row, price)));
            }

            if (creep.Shield > 0)
            {
                yield return HexWheelReadout.Figure(IconKind.Defence, ShieldLabel, Number(creep.Shield), string.Empty);
            }

            if (creep.Armour != 0)
            {
                yield return HexWheelReadout.Figure(IconKind.Defence, ArmourLabel, Number(creep.Armour), string.Empty, PickedRows.Was(creep, row => Number(row.Armour)));
            }

            yield return HexWheelReadout.Figure(IconKind.Faster, SpeedLabel, SpeedOf(creep), SpeedUnit, PickedRows.Was(creep, SpeedOf));

            if (crossingSeconds > 0f)
            {
                yield return HexWheelReadout.Figure(IconKind.Faster, BuildFigures.CrossingLabel, BuildFigures.SecondsOf(crossingSeconds), HexWheelReadout.SecondsUnit, CrossingWas(crossingSeconds, crossingBefore));
            }
            yield return HexWheelReadout.Figure(IconKind.Leak, LeakLabel, Number(creep.Cost), LeakUnit);

            if (creep.Bounty > 0)
            {
                yield return HexWheelReadout.Figure(IconKind.Gold, BountyLabel, Number(creep.Bounty), BountyUnit);
            }
        }

        private static string CrossingWas(float now, float before)
        {
            string was = BuildFigures.SecondsOf(before);

            return was == BuildFigures.SecondsOf(now) ? string.Empty : was;
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
