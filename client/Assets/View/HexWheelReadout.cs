using System.Globalization;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public sealed class HexWheelReadout
    {
        public const string DamageLabel = "Damage";

        public const string CooldownLabel = "Cooldown";

        public const string RangeLabel = "Range";

        public const string HexUnit = "hex";

        public const string SecondsUnit = "s";

        public const float Gap = ChromeTheme.Space.L;

        private const float MilliHexPerHex = 1000f;

        private readonly VisualElement _card;

        private readonly VisualElement _body;

        public HexWheelReadout()
        {
            _card = new VisualElement { name = "Readout", pickingMode = PickingMode.Ignore };
            ChromeTheme.Surface(_card, ChromeTheme.Radius.L);
            ChromeTheme.DropShadow(_card, ChromeTheme.Radius.L);
            ChromeTheme.Pad(_card, ChromeTheme.Space.L, ChromeTheme.Space.L);
            _card.style.backgroundColor = ChromeTheme.Palette.InkSolid;
            _card.style.position = Position.Absolute;
            _card.style.width = ChromeTheme.Size.Readout;
            _card.style.display = DisplayStyle.None;

            _body = new VisualElement { name = "Body", pickingMode = PickingMode.Ignore };
            _card.Add(_body);

            _card.Add(CardMark());
        }

        public const string CardMarkWords = "Card wording";

        public static Label CardMark()
        {
            Label mark = Unsigned.Mark(CardMarkWords);
            mark.style.fontSize = ChromeTheme.Type.Small;
            mark.style.whiteSpace = WhiteSpace.Normal;
            mark.style.marginTop = ChromeTheme.Space.M;
            mark.style.backgroundColor = ChromeTheme.Palette.Clear;
            ChromeTheme.Rounded(mark, ChromeTheme.Radius.S);
            return mark;
        }

        public static Label EffectLine(string words)
        {
            Label line = ChromeTheme.Label(words, TextRole.Body, "Effect");
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.color = ChromeTheme.Palette.Mine;
            line.style.unityFontStyleAndWeight = FontStyle.Italic;
            line.style.marginTop = ChromeTheme.Space.S;
            return line;
        }

        public VisualElement Card => _card;

        public string Effect { get; private set; } = string.Empty;

        public string Flavour { get; private set; } = string.Empty;

        public string Fusion { get; private set; } = string.Empty;

        public bool IsShown => _card.style.display == DisplayStyle.Flex;

        public UnitType Showing { get; private set; }

        public string Ground { get; private set; } = string.Empty;

        public void Show(HexWheelWedge wedge) => Show(wedge, string.Empty);

        public void Show(HexWheelWedge wedge, string ground)
        {
            if (wedge == null || wedge.Undesigned)
            {
                Hide();

                return;
            }

            Showing = wedge.Type;
            Fusion = string.Empty;
            _body.Clear();
            _body.Add(Heading(wedge));

            if (wedge.Sells)
            {
                Ground = string.Empty;
                Flavour = string.Empty;
                Effect = SellWords.Line(wedge.Refund);
                _body.Add(EffectLine(Effect));
                _card.style.display = DisplayStyle.Flex;

                return;
            }

            Ground = ground ?? string.Empty;

            if (Ground.Length > 0)
            {
                _body.Add(EffectLine(Ground));
            }

            Flavour = FlavourWords.Of(wedge.Type);

            if (Flavour.Length > 0)
            {
                _body.Add(FlavourWords.Line(Flavour));
            }

            Effect = EffectWords.Joined(wedge.Type);

            foreach (string line in EffectWords.Of(wedge.Type))
            {
                _body.Add(EffectLine(line));
            }

            Fusion = wedge.Merges
                ? FusionWords.Joining(wedge.Joins) + (wedge.Refused ? " " + FusionWords.NoCapstone : string.Empty)
                : wedge.Fuses;

            if (Fusion.Length > 0)
            {
                _body.Add(EffectLine(Fusion));
            }

            VisualElement figures = Figures(wedge);

            if (figures.childCount > 0)
            {
                var rule = new VisualElement { name = "Rule", pickingMode = PickingMode.Ignore };
                rule.style.height = ChromeTheme.Border.Hairline;
                rule.style.marginTop = ChromeTheme.Space.M;
                rule.style.marginBottom = ChromeTheme.Space.S;
                rule.style.backgroundColor = ChromeTheme.Palette.TrimQuiet;
                _body.Add(rule);
                _body.Add(figures);
            }

            _card.style.display = DisplayStyle.Flex;
        }

        public void Hide()
        {
            Showing = null;
            Ground = string.Empty;
            Effect = string.Empty;
            Flavour = string.Empty;
            Fusion = string.Empty;
            _body.Clear();
            _card.style.display = DisplayStyle.None;
        }

        public void Place(Vector2 centre, float wheelRadius, Rect area, float top, float bottom, float margin)
        {
            if (!IsShown)
            {
                return;
            }

            float width = ChromeTheme.Size.Readout;
            float height = _card.layout.height;

            if (float.IsNaN(height) || height <= 0f)
            {
                height = ChromeTheme.Size.Readout;
            }

            float rightRoom = area.width - (centre.x + wheelRadius + Gap) - margin;
            float leftRoom = centre.x - wheelRadius - Gap - margin;
            bool right = centre.x <= area.width * 0.5f ? rightRoom >= width || rightRoom >= leftRoom : leftRoom < width && rightRoom > leftRoom;
            float left = right ? centre.x + wheelRadius + Gap : centre.x - wheelRadius - Gap - width;

            left = Mathf.Clamp(left, margin, Mathf.Max(margin, area.width - margin - width));

            float lowest = top + margin;
            float highest = area.height - bottom - margin - height;
            float upper = lowest > highest ? lowest : Mathf.Clamp(centre.y - (height * 0.5f), lowest, highest);

            _card.style.left = left;
            _card.style.top = upper;
        }

        public static string DamageOf(UnitType type) =>
            type.DamageMin == type.DamageMax
                ? Number(type.DamageMax)
                : Number(type.DamageMin) + "–" + Number(type.DamageMax);

        public static string CooldownOf(UnitType type) =>
            (type.CooldownTicks / (float)Match.TicksPerSecond).ToString("0.##", CultureInfo.InvariantCulture);

        public static string RangeOf(UnitType type) =>
            (type.RangeMilliHex / MilliHexPerHex).ToString("0.#", CultureInfo.InvariantCulture);

        private static VisualElement Heading(HexWheelWedge wedge)
        {
            var heading = new VisualElement { name = "Heading", pickingMode = PickingMode.Ignore };
            heading.style.flexDirection = FlexDirection.Row;
            heading.style.alignItems = Align.Center;

            VisualElement tile = Tile(wedge.Type, ChromeTheme.Size.PortraitLarge, wedge.Capstone ? ChromeTheme.Palette.Capstone : ChromeTheme.Palette.Trim);
            tile.style.marginRight = ChromeTheme.Space.M;
            heading.Add(tile);

            var words = new VisualElement { name = "Words", pickingMode = PickingMode.Ignore };
            words.style.flexGrow = 1f;
            words.style.flexShrink = 1f;
            heading.Add(words);

            Label name = ChromeTheme.Label(wedge.Word, TextRole.Heading, "Name");
            name.style.whiteSpace = WhiteSpace.Normal;
            words.Add(name);

            var price = new VisualElement { name = "Cost", pickingMode = PickingMode.Ignore };
            price.style.flexDirection = FlexDirection.Row;
            price.style.alignItems = Align.Center;
            price.style.marginTop = ChromeTheme.Space.XS;
            words.Add(price);

            Color tint = wedge.Refused ? ChromeTheme.Palette.Danger : wedge.Capstone ? ChromeTheme.Palette.Capstone : ChromeTheme.Palette.Gold;
            ChromeIcon coin = ChromeIcons.Of(wedge.Capstone ? IconKind.Capstone : IconKind.Gold, ChromeTheme.Size.Icon * 0.8f, tint);
            coin.style.marginRight = ChromeTheme.Space.XS;
            price.Add(coin);

            Label cost = ChromeTheme.Label(wedge.Price, TextRole.Body, "Price");
            cost.style.color = tint;
            cost.style.unityFontStyleAndWeight = FontStyle.Bold;
            price.Add(cost);

            if (wedge.Type.AttackType != AttackType.None)
            {
                Label attack = ChromeTheme.Badge(
                    ChromeTheme.Caps(DamageMatrix.WordFor(wedge.Type.AttackType)),
                    ChromeTheme.Palette.Control,
                    ChromeTheme.Palette.Text,
                    "Attack");
                attack.style.alignSelf = Align.FlexStart;
                attack.style.marginTop = ChromeTheme.Space.S;
                attack.style.letterSpacing = ChromeTheme.Type.CaptionTracking;
                ChromeTheme.Outline(attack, ChromeTheme.Palette.TrimQuiet);
                words.Add(attack);
            }

            return heading;
        }

        public static VisualElement Tile(UnitType type, float size, Color trim)
        {
            var tile = new VisualElement { name = "Tile", pickingMode = PickingMode.Ignore };
            tile.style.width = size;
            tile.style.height = size;
            tile.style.flexShrink = 0f;
            tile.style.backgroundColor = ChromeTheme.Palette.Control;
            tile.style.overflow = Overflow.Hidden;
            ChromeTheme.Rounded(tile, ChromeTheme.Radius.M);
            ChromeTheme.Outline(tile, trim);

            VisualElement picture = RosterThumbnails.Of(type);

            if (picture != null)
            {
                tile.Add(picture);
            }

            return tile;
        }

        private VisualElement Figures(HexWheelWedge wedge)
        {
            UnitType type = wedge.Type;
            var figures = new VisualElement { name = "Figures", pickingMode = PickingMode.Ignore };

            if (type.DamageMax > 0)
            {
                figures.Add(Figure(IconKind.Damage, DamageLabel, DamageOf(type), string.Empty, PickedRows.Was(type, DamageOf)));
            }

            if (wedge.Hit.Length > 0 && !(wedge.Against is null))
            {
                figures.Add(Figure(IconKind.Damage, BuildFigures.HitPrefix + RosterNames.Of(wedge.Against), wedge.Hit, string.Empty, HitWas(wedge)));
            }

            if (type.DamageMax > 0)
            {
                figures.Add(Figure(IconKind.Damage, BuildFigures.PerSecondLabel, BuildFigures.PerSecondOf(type), string.Empty, PickedRows.Was(type, BuildFigures.PerSecondOf)));
            }

            if (type.DamageMax > 0 && wedge.Gold > 0)
            {
                figures.Add(Figure(IconKind.Gold, BuildFigures.PerGoldLabel, BuildFigures.PerGoldOf(type, wedge.Gold), string.Empty, PickedRows.Was(type, row => BuildFigures.PerGoldOf(row, wedge.Gold))));
            }

            if (type.CooldownTicks > 0)
            {
                figures.Add(Figure(IconKind.Cooldown, CooldownLabel, CooldownOf(type), SecondsUnit, PickedRows.Was(type, CooldownOf)));
            }

            if (type.RangeMilliHex > 0)
            {
                figures.Add(Figure(IconKind.Range, RangeLabel, RangeOf(type), HexUnit, PickedRows.Was(type, RangeOf)));
            }

            return figures;
        }

        public Ruleset Rules { get; set; }

        private string HitWas(HexWheelWedge wedge)
        {
            if (Rules is null)
            {
                return string.Empty;
            }

            string before = BuildFigures.HitOf(Rules, PickedRows.BaseOf(wedge.Type), PickedRows.BaseOf(wedge.Against));

            return before == wedge.Hit ? string.Empty : before;
        }

        public const string WasPrefix = "was ";

        public const string BeforeYourPick = " before your pick";

        public const string NowName = "Now";

        public static VisualElement Figure(IconKind kind, string caption, string number, string unit) =>
            Figure(kind, caption, number, unit, string.Empty);

        public static VisualElement Figure(IconKind kind, string caption, string number, string unit, string was)
        {
            var row = new VisualElement { name = caption, pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = ChromeTheme.Size.ButtonHeightSmall;

            ChromeIcon icon = ChromeIcons.Of(kind, ChromeTheme.Size.Icon, ChromeTheme.Palette.Gold);
            icon.style.marginRight = ChromeTheme.Space.M;
            row.Add(icon);

            Label label = ChromeTheme.Label(ChromeTheme.Caps(caption), TextRole.Caption, "Caption");
            label.style.flexGrow = 1f;
            row.Add(label);

            Label figure = ChromeTheme.Label(number, TextRole.Figure, "Figure");

            if (!string.IsNullOrEmpty(was))
            {
                figure.style.color = ChromeTheme.Palette.Pick;
            }

            row.Add(figure);

            if (!string.IsNullOrEmpty(unit))
            {
                Label suffix = ChromeTheme.Label(unit, TextRole.Small, "Unit");
                suffix.style.marginLeft = ChromeTheme.Space.XS;
                suffix.style.alignSelf = Align.FlexEnd;
                suffix.style.marginBottom = ChromeTheme.Space.XS;
                row.Add(suffix);
            }

            if (string.IsNullOrEmpty(was))
            {
                return row;
            }

            row.name = NowName;

            var changed = new VisualElement { name = caption, pickingMode = PickingMode.Ignore };
            changed.Add(row);

            Label before = ChromeTheme.Label(WasPrefix + was + BeforeYourPick, TextRole.Small, "Was");
            before.style.color = ChromeTheme.Palette.TextMuted;
            before.style.alignSelf = Align.FlexEnd;
            before.style.marginTop = -ChromeTheme.Space.XS;
            changed.Add(before);

            return changed;
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
