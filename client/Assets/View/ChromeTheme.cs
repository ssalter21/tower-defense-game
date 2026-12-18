using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public enum TextRole
    {
        Caption,
        Small,
        Body,
        Label,
        Heading,
        Title,
        Figure,
        Display,
    }

    public enum ButtonRole
    {
        Primary,
        Secondary,
        Quiet,
    }

    public static class ChromeTheme
    {
        public static class Palette
        {
            public static readonly Color Ink = Hex(0x0B141B, 0.94f);
            public static readonly Color InkSolid = Hex(0x0B141B);
            public static readonly Color Raised = Hex(0x14212B);
            public static readonly Color Control = Hex(0x1C2D39);
            public static readonly Color ControlHover = Hex(0x26404F);
            public static readonly Color ControlPress = Hex(0x112029);
            public static readonly Color Well = Hex(0x070D12, 0.85f);
            public static readonly Color Scrim = Hex(0x050B10, 0.88f);
            public static readonly Color ScrimLight = Hex(0x050B10, 0.7f);
            public static readonly Color Trim = Hex(0xC9A35E, 0.75f);
            public static readonly Color TrimQuiet = Hex(0xC9A35E, 0.28f);
            public static readonly Color Highlight = Hex(0xFFFFFF, 0.07f);
            public static readonly Color Text = Hex(0xF5ECD9);
            public static readonly Color TextMuted = Hex(0xBDB29A);
            public static readonly Color TextDim = Hex(0x7F7867);
            public static readonly Color Gold = Hex(0xF6C453);
            public static readonly Color GoldDeep = Hex(0xC08A2E);
            public static readonly Color GoldInk = Hex(0x2B1C05);
            public static readonly Color Mine = Hex(0x5FD8C9);
            public static readonly Color MineDeep = Hex(0x1F6F68);
            public static readonly Color Danger = Hex(0xEC5B4F);
            public static readonly Color DangerDeep = Hex(0x5A1E1A);
            public static readonly Color Health = Hex(0xE4564B);
            public static readonly Color HealthTrack = Hex(0x2A1513, 0.9f);
            public static readonly Color Capstone = Hex(0xB98BFF);
            public static readonly Color CapstoneDeep = Hex(0x3B2463);
            public static readonly Color Bar = Hex(0x8FA7B5);
            public static readonly Color Pick = Hex(0x8EE07A);
            public static readonly Color PickDeep = Hex(0x24502A);
            public static readonly Color Shadow = Hex(0x000000, 0.55f);
            public static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
        }

        public static class Type
        {
            public const int Caption = 13;
            public const int Small = 15;
            public const int Body = 18;
            public const int Label = 20;
            public const int Heading = 24;
            public const int Title = 34;
            public const int Figure = 28;
            public const int Display = 76;
            public const float CaptionTracking = 1.6f;
            public const float HeadingTracking = 0.6f;
            public const float DisplayTracking = 6f;
        }

        public static class Space
        {
            public const float XS = 4f;
            public const float S = 8f;
            public const float M = 12f;
            public const float L = 16f;
            public const float XL = 24f;
            public const float XXL = 32f;
            public const float XXXL = 48f;
        }

        public static class Radius
        {
            public const float S = 4f;
            public const float M = 8f;
            public const float L = 14f;
            public const float Pill = 999f;
        }

        public static class Border
        {
            public const float Hairline = 1f;
            public const float Strong = 2f;
            public const float Bevel = 3f;
        }

        public static class Shadow
        {
            public const float Spread = 10f;
            public const int Steps = 5;
            public const int FadeSteps = 12;
            public const float FadeStepAlpha = 0.21f;
            public static readonly Vector2 TextOffset = new Vector2(0f, 2f);
            public const float TextBlur = 4f;
            public static readonly Color TextColor = new Color(0f, 0f, 0f, 0.85f);
        }

        public static class Motion
        {
            public static float Scale = 1f;
            public const float Fast = 0.12f;
            public const float Base = 0.2f;
            public const float Slow = 0.35f;
            public const float Count = 0.45f;
            public const float Flash = 0.5f;
            public const float Rise = 10f;
            public const float HoverScale = 1.04f;
            public const float PressScale = 0.97f;
        }

        public static class Size
        {
            public const float ButtonHeight = 48f;
            public const float ButtonHeightSmall = 36f;
            public const float ButtonHeightLarge = 60f;
            public const float Icon = 22f;
            public const float IconLarge = 30f;
            public const float Portrait = 56f;
            public const float Hud = 64f;
            public const float Inset = Space.L;
            public const float Card = 144f;
            public const float Tile = 64f;
            public const float Badge = 22f;
            public const float Track = 12f;
            public const float Handle = 20f;
            public const float Underline = 3f;
            public const float Divider = 36f;
            public const float TileSmall = 40f;
            public const float PortraitLarge = 80f;
            public const float Readout = 320f;
            public const float Menu = 380f;
            public const float MenuSheet = 520f;
            public const float Sheet = 760f;
            public const float Form = 1080f;
            public const float FormLabel = 230f;
            public const float Field = 40f;
            public const float Rule = 2f;
            public const float RuleWidth = 280f;
            public const float Row = 36f;
            public const float Bar = 10f;
            public const float EdgeFade = 72f;
        }

        public static Color Hex(int rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);

        public static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        public static T Text<T>(T element, TextRole role) where T : VisualElement
        {
            IStyle style = element.style;
            style.color = Palette.Text;
            style.letterSpacing = 0f;
            style.unityFontStyleAndWeight = FontStyle.Normal;

            switch (role)
            {
                case TextRole.Caption:
                    style.fontSize = Type.Caption;
                    style.unityFontStyleAndWeight = FontStyle.Bold;
                    style.letterSpacing = Type.CaptionTracking;
                    style.color = Palette.TextMuted;
                    break;
                case TextRole.Small:
                    style.fontSize = Type.Small;
                    style.color = Palette.TextMuted;
                    break;
                case TextRole.Body:
                    style.fontSize = Type.Body;
                    break;
                case TextRole.Label:
                    style.fontSize = Type.Label;
                    style.unityFontStyleAndWeight = FontStyle.Bold;
                    break;
                case TextRole.Heading:
                    style.fontSize = Type.Heading;
                    style.unityFontStyleAndWeight = FontStyle.Bold;
                    style.letterSpacing = Type.HeadingTracking;
                    break;
                case TextRole.Title:
                    style.fontSize = Type.Title;
                    style.unityFontStyleAndWeight = FontStyle.Bold;
                    style.letterSpacing = Type.HeadingTracking;
                    break;
                case TextRole.Figure:
                    style.fontSize = Type.Figure;
                    style.unityFontStyleAndWeight = FontStyle.Bold;
                    break;
                case TextRole.Display:
                    style.fontSize = Type.Display;
                    style.unityFontStyleAndWeight = FontStyle.Bold;
                    style.letterSpacing = Type.DisplayTracking;
                    break;
            }

            return element;
        }

        public static Label Label(string text, TextRole role, string name = null)
        {
            var label = new Label(text) { name = name, pickingMode = PickingMode.Ignore };
            NoChrome(label);
            return Text(label, role);
        }

        public static string Caps(string words) => words.ToUpperInvariant();

        public static VisualElement Divider(string name = "Divider")
        {
            var divider = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            divider.style.width = Border.Hairline;
            divider.style.height = Size.Divider;
            divider.style.flexShrink = 0f;
            divider.style.marginLeft = Space.L;
            divider.style.marginRight = Space.L;
            divider.style.backgroundColor = Palette.TrimQuiet;
            return divider;
        }

        public static Label Badge(string text, Color fill, Color ink, string name)
        {
            Label badge = Label(text, TextRole.Caption, name);
            badge.style.letterSpacing = 0f;
            badge.style.color = ink;
            badge.style.backgroundColor = fill;
            badge.style.minWidth = Size.Badge;
            badge.style.height = Size.Badge;
            badge.style.paddingLeft = Space.XS + Border.Strong;
            badge.style.paddingRight = Space.XS + Border.Strong;
            badge.style.unityTextAlign = TextAnchor.MiddleCenter;
            badge.style.flexShrink = 0f;
            Rounded(badge, Radius.Pill);
            return badge;
        }

        public static T OverScene<T>(T element) where T : VisualElement
        {
            element.style.textShadow = new TextShadow
            {
                offset = Shadow.TextOffset,
                blurRadius = Shadow.TextBlur,
                color = Shadow.TextColor,
            };
            return element;
        }

        public static void NoChrome(VisualElement element)
        {
            element.style.marginLeft = 0f;
            element.style.marginRight = 0f;
            element.style.marginTop = 0f;
            element.style.marginBottom = 0f;
            element.style.paddingLeft = 0f;
            element.style.paddingRight = 0f;
            element.style.paddingTop = 0f;
            element.style.paddingBottom = 0f;
            BorderWidth(element, 0f);
        }

        public static void Pad(VisualElement element, float vertical, float horizontal)
        {
            element.style.paddingTop = vertical;
            element.style.paddingBottom = vertical;
            element.style.paddingLeft = horizontal;
            element.style.paddingRight = horizontal;
        }

        public static void Rounded(VisualElement element, float radius)
        {
            element.style.borderTopLeftRadius = radius;
            element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = radius;
            element.style.borderBottomRightRadius = radius;
        }

        public static void BorderWidth(VisualElement element, float width)
        {
            element.style.borderTopWidth = width;
            element.style.borderBottomWidth = width;
            element.style.borderLeftWidth = width;
            element.style.borderRightWidth = width;
        }

        public static void BorderColor(VisualElement element, Color color)
        {
            element.style.borderTopColor = color;
            element.style.borderBottomColor = color;
            element.style.borderLeftColor = color;
            element.style.borderRightColor = color;
        }

        public static void Outline(VisualElement element, Color color, float width = Border.Hairline)
        {
            BorderWidth(element, width);
            BorderColor(element, color);
        }

        public static T Surface<T>(T element, float radius = Radius.L, bool trimmed = true) where T : VisualElement
        {
            element.style.backgroundColor = Palette.Ink;
            Rounded(element, radius);
            Outline(element, trimmed ? Palette.TrimQuiet : Palette.Highlight);
            element.style.borderTopColor = trimmed ? Palette.Trim : Palette.Highlight;
            return element;
        }

        public static VisualElement Panel(string name, float radius = Radius.L, bool trimmed = true)
        {
            var panel = new VisualElement { name = name };
            Surface(panel, radius, trimmed);
            Pad(panel, Space.XL, Space.XXL);
            DropShadow(panel, radius);
            return panel;
        }

        public static void DropShadow(VisualElement element, float radius)
        {
            element.generateVisualContent += context => PaintShadow(context, element, radius);
        }

        private static void PaintShadow(MeshGenerationContext context, VisualElement element, float radius)
        {
            float width = element.resolvedStyle.width;
            float height = element.resolvedStyle.height;

            if (width <= 0f || height <= 0f || float.IsNaN(width) || float.IsNaN(height))
            {
                return;
            }

            Painter2D painter = context.painter2D;
            var inner = new Rect(0f, 0f, width, height);

            for (int step = Shadow.Steps; step >= 1; step--)
            {
                float grow = Shadow.Spread * step / Shadow.Steps;
                painter.fillColor = Fade(Palette.Shadow, Palette.Shadow.a / (Shadow.Steps * 1.4f));
                painter.BeginPath();
                RoundedRectSubpath(painter, new Rect(-grow, -grow + 4f, width + grow * 2f, height + grow * 2f), radius + grow);
                RoundedRectSubpath(painter, inner, radius);
                painter.Fill(FillRule.OddEven);
            }
        }

        public static VisualElement EdgeFade(string name, bool start, Color tint)
        {
            var fade = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            fade.style.position = Position.Absolute;
            fade.style.top = 0f;
            fade.style.bottom = 0f;
            fade.style.width = Size.EdgeFade;

            if (start)
            {
                fade.style.left = 0f;
            }
            else
            {
                fade.style.right = 0f;
            }

            fade.generateVisualContent += context => PaintEdgeFade(context, fade, start, tint);
            return fade;
        }

        private static void PaintEdgeFade(MeshGenerationContext context, VisualElement element, bool start, Color tint)
        {
            float width = element.resolvedStyle.width;
            float height = element.resolvedStyle.height;

            if (width <= 0f || height <= 0f || float.IsNaN(width) || float.IsNaN(height))
            {
                return;
            }

            Painter2D painter = context.painter2D;
            painter.fillColor = Fade(tint, Shadow.FadeStepAlpha);

            for (int step = 1; step <= Shadow.FadeSteps; step++)
            {
                float reach = width * step / Shadow.FadeSteps;
                float x = start ? 0f : width - reach;
                painter.BeginPath();
                painter.MoveTo(new Vector2(x, 0f));
                painter.LineTo(new Vector2(x + reach, 0f));
                painter.LineTo(new Vector2(x + reach, height));
                painter.LineTo(new Vector2(x, height));
                painter.ClosePath();
                painter.Fill();
            }
        }

        public static void RoundedRectPath(Painter2D painter, Rect rect, float radius)
        {
            painter.BeginPath();
            RoundedRectSubpath(painter, rect, radius);
        }

        private static void RoundedRectSubpath(Painter2D painter, Rect rect, float radius)
        {
            float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
            painter.MoveTo(new Vector2(rect.xMin + r, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax - r, rect.yMin));
            painter.ArcTo(new Vector2(rect.xMax, rect.yMin), new Vector2(rect.xMax, rect.yMin + r), r);
            painter.LineTo(new Vector2(rect.xMax, rect.yMax - r));
            painter.ArcTo(new Vector2(rect.xMax, rect.yMax), new Vector2(rect.xMax - r, rect.yMax), r);
            painter.LineTo(new Vector2(rect.xMin + r, rect.yMax));
            painter.ArcTo(new Vector2(rect.xMin, rect.yMax), new Vector2(rect.xMin, rect.yMax - r), r);
            painter.LineTo(new Vector2(rect.xMin, rect.yMin + r));
            painter.ArcTo(new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMin + r, rect.yMin), r);
            painter.ClosePath();
        }

        public static Button Button(string name, string text, Action pressed, ButtonRole role = ButtonRole.Secondary, float width = -1f, float height = Size.ButtonHeight)
        {
            var button = new Button(pressed) { name = name, text = text };
            StyleButton(button, role, width, height);
            return button;
        }

        public static void StyleButton(Button button, ButtonRole role, float width = -1f, float height = Size.ButtonHeight)
        {
            NoChrome(button);

            if (width > 0f)
            {
                button.style.width = width;
            }

            button.style.height = height;
            button.style.flexShrink = 0f;
            button.style.paddingLeft = Space.XL;
            button.style.paddingRight = Space.XL;
            button.style.unityTextAlign = TextAnchor.MiddleCenter;
            Rounded(button, Radius.M);
            Text(button, height >= Size.ButtonHeight ? TextRole.Label : TextRole.Body);
            button.style.unityFontStyleAndWeight = FontStyle.Bold;

            Colors colors = ColorsFor(role);
            button.style.color = colors.Text;
            Outline(button, colors.Border);
            button.style.borderBottomWidth = role == ButtonRole.Primary ? Border.Bevel : Border.Hairline;
            button.style.borderBottomColor = colors.Bevel;

            Interactive(button, colors.Fill, colors.Hover, colors.Press, colors.Disabled);
        }

        private struct Colors
        {
            public Color Fill;
            public Color Hover;
            public Color Press;
            public Color Disabled;
            public Color Text;
            public Color Border;
            public Color Bevel;
        }

        private static Colors ColorsFor(ButtonRole role)
        {
            switch (role)
            {
                case ButtonRole.Primary:
                    return new Colors
                    {
                        Fill = Palette.Gold,
                        Hover = Hex(0xFFD978),
                        Press = Palette.GoldDeep,
                        Disabled = Hex(0x4A4232),
                        Text = Palette.GoldInk,
                        Border = Hex(0xFFE7A8),
                        Bevel = Hex(0x8A5E17),
                    };
                case ButtonRole.Quiet:
                    return new Colors
                    {
                        Fill = Palette.Clear,
                        Hover = Palette.Highlight,
                        Press = Palette.ControlPress,
                        Disabled = Palette.Clear,
                        Text = Palette.TextMuted,
                        Border = Palette.Clear,
                        Bevel = Palette.Clear,
                    };
                default:
                    return new Colors
                    {
                        Fill = Palette.Control,
                        Hover = Palette.ControlHover,
                        Press = Palette.ControlPress,
                        Disabled = Hex(0x141C22),
                        Text = Palette.Text,
                        Border = Palette.TrimQuiet,
                        Bevel = Hex(0x05090C),
                    };
            }
        }

        public const string DropdownMenuClass = "unity-base-dropdown";

        public static void DropdownMenus(VisualElement field)
        {
            void Theme()
            {
                if (field.panel == null)
                {
                    return;
                }

                foreach (VisualElement menu in field.panel.visualTree.Query(className: DropdownMenuClass).ToList())
                {
                    ThemeDropdownMenu(menu);
                }
            }

            field.RegisterCallback<PointerDownEvent>(_ => field.schedule.Execute(Theme), TrickleDown.TrickleDown);
            field.RegisterCallback<PointerUpEvent>(_ => field.schedule.Execute(Theme), TrickleDown.TrickleDown);
            field.RegisterCallback<NavigationSubmitEvent>(_ => field.schedule.Execute(Theme), TrickleDown.TrickleDown);
        }

        public static void ThemeDropdownMenu(VisualElement menu)
        {
            if (menu.ClassListContains("td-themed"))
            {
                return;
            }

            menu.AddToClassList("td-themed");
            VisualElement outer = menu.Q(className: DropdownMenuClass + "__container-outer");

            if (outer != null)
            {
                outer.style.backgroundColor = Palette.InkSolid;
                Outline(outer, Palette.Trim);
                Rounded(outer, Radius.M);
            }

            foreach (VisualElement item in menu.Query(className: DropdownMenuClass + "__item").ToList())
            {
                Interactive(item, Palette.Clear, Palette.ControlHover, Palette.ControlPress, Palette.Clear, scales: false);
            }

            foreach (VisualElement label in menu.Query(className: DropdownMenuClass + "__label").ToList())
            {
                Text(label, TextRole.Body);
                label.style.color = Palette.Text;
            }

            foreach (VisualElement mark in menu.Query(className: DropdownMenuClass + "__checkmark").ToList())
            {
                mark.style.unityBackgroundImageTintColor = Palette.Gold;
            }
        }

        public static void Interactive(VisualElement element, Color fill, Color hover, Color press, Color disabled, bool scales = true)
        {
            var state = new InteractiveState(element, fill, hover, press, disabled, scales);
            ChromeMotion.Transitions(element, Motion.Fast, "background-color", "scale", "border-color", "color", "opacity");
            element.RegisterCallback<PointerEnterEvent>(_ =>
            {
                state.Set(hovered: true);

                if (element.enabledInHierarchy)
                {
                    SoundDirector.Play(Sound.Hover);
                }
            });
            element.RegisterCallback<PointerLeaveEvent>(_ => state.Set(hovered: false, pressed: false));
            element.RegisterCallback<PointerDownEvent>(
                _ =>
                {
                    state.Set(pressed: true);
                    SoundDirector.Play(element.enabledInHierarchy ? Sound.Click : Sound.Refusal);
                },
                TrickleDown.TrickleDown);
            element.RegisterCallback<PointerUpEvent>(_ => state.Set(pressed: false), TrickleDown.TrickleDown);
            element.RegisterCallback<AttachToPanelEvent>(_ => state.Paint());
            element.schedule.Execute(state.Watch).Every(100);
            state.Paint();
        }

        private sealed class InteractiveState
        {
            private readonly VisualElement _element;
            private readonly Color _fill;
            private readonly Color _hover;
            private readonly Color _press;
            private readonly Color _disabled;
            private readonly bool _scales;
            private bool _hovered;
            private bool _pressed;
            private bool _enabled = true;

            public InteractiveState(VisualElement element, Color fill, Color hover, Color press, Color disabled, bool scales)
            {
                _scales = scales;
                _element = element;
                _fill = fill;
                _hover = hover;
                _press = press;
                _disabled = disabled;
            }

            public void Set(bool? hovered = null, bool? pressed = null)
            {
                if (hovered.HasValue) _hovered = hovered.Value;
                if (pressed.HasValue) _pressed = pressed.Value;
                Paint();
            }

            public void Watch()
            {
                if (_element.enabledInHierarchy != _enabled)
                {
                    Paint();
                }
            }

            public void Paint()
            {
                _enabled = _element.enabledInHierarchy;

                if (!_enabled)
                {
                    _element.style.backgroundColor = _disabled;
                    _element.style.opacity = 0.55f;
                    _element.style.scale = new Scale(Vector3.one);
                    return;
                }

                _element.style.opacity = 1f;
                _element.style.backgroundColor = _pressed ? _press : _hovered ? _hover : _fill;
                float scale = !_scales ? 1f : _pressed ? Motion.PressScale : _hovered ? Motion.HoverScale : 1f;
                _element.style.scale = new Scale(new Vector3(scale, scale, 1f));
            }
        }
    }
}
