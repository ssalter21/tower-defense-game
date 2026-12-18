using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public enum IconKind
    {
        Wave,
        Health,
        Gold,
        Capstone,
        Play,
        Pause,
        Faster,
        Plus,
        Offence,
        Defence,
        Opponent,
        Range,
        Damage,
        Cooldown,
        Close,
        Arrow,
        Kill,
        Leak,
        Minus,
    }

    public sealed class ChromeIcon : VisualElement
    {
        private IconKind _kind;
        private Color _tint;

        public ChromeIcon(IconKind kind, float size, Color tint)
        {
            name = kind + "Icon";
            pickingMode = PickingMode.Ignore;
            _kind = kind;
            _tint = tint;
            style.width = size;
            style.height = size;
            style.flexShrink = 0f;
            generateVisualContent += context => ChromeIcons.Paint(context.painter2D, _kind, contentRect.size, _tint);
        }

        public IconKind Kind
        {
            get => _kind;
            set
            {
                if (_kind == value) return;
                _kind = value;
                name = value + "Icon";
                MarkDirtyRepaint();
            }
        }

        public Color Tint
        {
            get => _tint;
            set
            {
                if (_tint == value) return;
                _tint = value;
                MarkDirtyRepaint();
            }
        }
    }

    public static class ChromeIcons
    {
        public static ChromeIcon Of(IconKind kind, float size, Color tint) => new ChromeIcon(kind, size, tint);

        public static void Paint(Painter2D painter, IconKind kind, Vector2 size, Color tint)
        {
            float s = Mathf.Min(size.x, size.y);

            if (s <= 0f || float.IsNaN(s))
            {
                return;
            }

            var o = new Vector2((size.x - s) * 0.5f, (size.y - s) * 0.5f);
            painter.fillColor = tint;
            painter.strokeColor = tint;
            painter.lineWidth = Mathf.Max(1.5f, s * 0.11f);
            painter.lineJoin = LineJoin.Round;
            painter.lineCap = LineCap.Round;

            Vector2 P(float x, float y) => o + new Vector2(x * s, y * s);

            switch (kind)
            {
                case IconKind.Wave:
                    painter.BeginPath();
                    painter.MoveTo(P(0.22f, 0.92f));
                    painter.LineTo(P(0.22f, 0.1f));
                    painter.Stroke();
                    painter.BeginPath();
                    painter.MoveTo(P(0.26f, 0.12f));
                    painter.LineTo(P(0.86f, 0.12f));
                    painter.LineTo(P(0.7f, 0.31f));
                    painter.LineTo(P(0.86f, 0.5f));
                    painter.LineTo(P(0.26f, 0.5f));
                    painter.ClosePath();
                    painter.Fill();
                    break;

                case IconKind.Health:
                    painter.BeginPath();
                    painter.MoveTo(P(0.5f, 0.9f));
                    painter.BezierCurveTo(P(0.18f, 0.66f), P(0.04f, 0.46f), P(0.08f, 0.3f));
                    painter.BezierCurveTo(P(0.13f, 0.1f), P(0.4f, 0.06f), P(0.5f, 0.27f));
                    painter.BezierCurveTo(P(0.6f, 0.06f), P(0.87f, 0.1f), P(0.92f, 0.3f));
                    painter.BezierCurveTo(P(0.96f, 0.46f), P(0.82f, 0.66f), P(0.5f, 0.9f));
                    painter.ClosePath();
                    painter.Fill();
                    break;

                case IconKind.Gold:
                    painter.BeginPath();
                    painter.Arc(P(0.5f, 0.5f), s * 0.42f, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.Fill();
                    painter.strokeColor = new Color(0f, 0f, 0f, 0.35f);
                    painter.lineWidth = Mathf.Max(1f, s * 0.07f);
                    painter.BeginPath();
                    painter.Arc(P(0.5f, 0.5f), s * 0.29f, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.Stroke();
                    painter.BeginPath();
                    painter.MoveTo(P(0.5f, 0.33f));
                    painter.LineTo(P(0.5f, 0.67f));
                    painter.Stroke();
                    break;

                case IconKind.Capstone:
                    Star(painter, P(0.5f, 0.53f), s * 0.46f, s * 0.2f, 5);
                    painter.Fill();
                    break;

                case IconKind.Play:
                    painter.BeginPath();
                    painter.MoveTo(P(0.28f, 0.16f));
                    painter.LineTo(P(0.84f, 0.5f));
                    painter.LineTo(P(0.28f, 0.84f));
                    painter.ClosePath();
                    painter.Fill();
                    break;

                case IconKind.Pause:
                    Box(painter, P(0.24f, 0.16f), P(0.42f, 0.84f));
                    Box(painter, P(0.58f, 0.16f), P(0.76f, 0.84f));
                    break;

                case IconKind.Faster:
                    painter.BeginPath();
                    painter.MoveTo(P(0.12f, 0.2f));
                    painter.LineTo(P(0.5f, 0.5f));
                    painter.LineTo(P(0.12f, 0.8f));
                    painter.ClosePath();
                    painter.Fill();
                    painter.BeginPath();
                    painter.MoveTo(P(0.5f, 0.2f));
                    painter.LineTo(P(0.88f, 0.5f));
                    painter.LineTo(P(0.5f, 0.8f));
                    painter.ClosePath();
                    painter.Fill();
                    break;

                case IconKind.Plus:
                    painter.lineWidth = Mathf.Max(2f, s * 0.14f);
                    painter.BeginPath();
                    painter.MoveTo(P(0.5f, 0.18f));
                    painter.LineTo(P(0.5f, 0.82f));
                    painter.MoveTo(P(0.18f, 0.5f));
                    painter.LineTo(P(0.82f, 0.5f));
                    painter.Stroke();
                    break;

                case IconKind.Minus:
                    painter.lineWidth = Mathf.Max(2f, s * 0.14f);
                    painter.BeginPath();
                    painter.MoveTo(P(0.18f, 0.5f));
                    painter.LineTo(P(0.82f, 0.5f));
                    painter.Stroke();
                    break;

                case IconKind.Offence:
                case IconKind.Damage:
                    painter.lineWidth = Mathf.Max(1.5f, s * 0.12f);
                    painter.BeginPath();
                    painter.MoveTo(P(0.18f, 0.18f));
                    painter.LineTo(P(0.82f, 0.82f));
                    painter.MoveTo(P(0.82f, 0.18f));
                    painter.LineTo(P(0.18f, 0.82f));
                    painter.MoveTo(P(0.62f, 0.86f));
                    painter.LineTo(P(0.86f, 0.62f));
                    painter.MoveTo(P(0.14f, 0.62f));
                    painter.LineTo(P(0.38f, 0.86f));
                    painter.Stroke();
                    break;

                case IconKind.Defence:
                    painter.BeginPath();
                    painter.MoveTo(P(0.5f, 0.08f));
                    painter.LineTo(P(0.86f, 0.2f));
                    painter.BezierCurveTo(P(0.86f, 0.56f), P(0.74f, 0.78f), P(0.5f, 0.94f));
                    painter.BezierCurveTo(P(0.26f, 0.78f), P(0.14f, 0.56f), P(0.14f, 0.2f));
                    painter.ClosePath();
                    painter.Fill();
                    break;

                case IconKind.Opponent:
                    painter.BeginPath();
                    painter.Arc(P(0.5f, 0.32f), s * 0.18f, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.Fill();
                    painter.BeginPath();
                    painter.MoveTo(P(0.14f, 0.9f));
                    painter.BezierCurveTo(P(0.16f, 0.6f), P(0.84f, 0.6f), P(0.86f, 0.9f));
                    painter.ClosePath();
                    painter.Fill();
                    break;

                case IconKind.Range:
                    painter.lineWidth = Mathf.Max(1.2f, s * 0.08f);
                    painter.BeginPath();
                    painter.Arc(P(0.5f, 0.5f), s * 0.4f, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.Stroke();
                    painter.BeginPath();
                    painter.Arc(P(0.5f, 0.5f), s * 0.22f, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.Stroke();
                    painter.BeginPath();
                    painter.Arc(P(0.5f, 0.5f), s * 0.07f, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.Fill();
                    break;

                case IconKind.Cooldown:
                    painter.lineWidth = Mathf.Max(1.2f, s * 0.09f);
                    painter.BeginPath();
                    painter.Arc(P(0.5f, 0.54f), s * 0.36f, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.Stroke();
                    painter.BeginPath();
                    painter.MoveTo(P(0.5f, 0.54f));
                    painter.LineTo(P(0.5f, 0.32f));
                    painter.MoveTo(P(0.5f, 0.54f));
                    painter.LineTo(P(0.66f, 0.62f));
                    painter.MoveTo(P(0.42f, 0.08f));
                    painter.LineTo(P(0.58f, 0.08f));
                    painter.Stroke();
                    break;

                case IconKind.Close:
                    painter.lineWidth = Mathf.Max(2f, s * 0.13f);
                    painter.BeginPath();
                    painter.MoveTo(P(0.24f, 0.24f));
                    painter.LineTo(P(0.76f, 0.76f));
                    painter.MoveTo(P(0.76f, 0.24f));
                    painter.LineTo(P(0.24f, 0.76f));
                    painter.Stroke();
                    break;

                case IconKind.Arrow:
                    painter.BeginPath();
                    painter.MoveTo(P(0.3f, 0.14f));
                    painter.LineTo(P(0.76f, 0.5f));
                    painter.LineTo(P(0.3f, 0.86f));
                    painter.LineTo(P(0.3f, 0.66f));
                    painter.LineTo(P(0.52f, 0.5f));
                    painter.LineTo(P(0.3f, 0.34f));
                    painter.ClosePath();
                    painter.Fill();
                    break;

                case IconKind.Kill:
                    painter.BeginPath();
                    painter.MoveTo(P(0.5f, 0.1f));
                    painter.LineTo(P(0.9f, 0.5f));
                    painter.LineTo(P(0.5f, 0.9f));
                    painter.LineTo(P(0.1f, 0.5f));
                    painter.ClosePath();
                    painter.Fill();
                    break;

                case IconKind.Leak:
                    painter.BeginPath();
                    painter.MoveTo(P(0.5f, 0.08f));
                    painter.BezierCurveTo(P(0.66f, 0.36f), P(0.84f, 0.52f), P(0.84f, 0.64f));
                    painter.BezierCurveTo(P(0.84f, 0.84f), P(0.68f, 0.94f), P(0.5f, 0.94f));
                    painter.BezierCurveTo(P(0.32f, 0.94f), P(0.16f, 0.84f), P(0.16f, 0.64f));
                    painter.BezierCurveTo(P(0.16f, 0.52f), P(0.34f, 0.36f), P(0.5f, 0.08f));
                    painter.ClosePath();
                    painter.Fill();
                    break;
            }
        }

        private static void Box(Painter2D painter, Vector2 min, Vector2 max)
        {
            painter.BeginPath();
            painter.MoveTo(min);
            painter.LineTo(new Vector2(max.x, min.y));
            painter.LineTo(max);
            painter.LineTo(new Vector2(min.x, max.y));
            painter.ClosePath();
            painter.Fill();
        }

        private static void Star(Painter2D painter, Vector2 centre, float outer, float inner, int points)
        {
            painter.BeginPath();

            for (int i = 0; i < points * 2; i++)
            {
                float radius = i % 2 == 0 ? outer : inner;
                float angle = Mathf.PI * i / points - Mathf.PI * 0.5f;
                var point = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

                if (i == 0) painter.MoveTo(point);
                else painter.LineTo(point);
            }

            painter.ClosePath();
        }
    }

    public static class ChromeTooltip
    {
        private const string TipName = "ChromeTooltip";

        public static void Attach(VisualElement element, string words)
        {
            var record = new TipRecord { Words = words };
            element.RegisterCallback<PointerEnterEvent>(_ => Show(element, record));
            element.RegisterCallback<PointerLeaveEvent>(_ => Hide(element));
            element.RegisterCallback<DetachFromPanelEvent>(_ => Hide(element));
            Records.Remove(element);
            Records.Add(element, record);
        }

        public static void SetWords(VisualElement element, string words)
        {
            if (Records.TryGetValue(element, out TipRecord record))
            {
                record.Words = words;
            }
        }

        public static string WordsOf(VisualElement element) =>
            Records.TryGetValue(element, out TipRecord record) ? record.Words : null;

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, TipRecord> Records =
            new System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, TipRecord>();

        private sealed class TipRecord
        {
            public string Words;
        }

        private static void Show(VisualElement element, TipRecord record)
        {
            VisualElement root = element.panel?.visualTree;

            if (root == null || string.IsNullOrEmpty(record.Words))
            {
                return;
            }

            Label tip = root.Q<Label>(TipName);

            if (tip == null)
            {
                tip = ChromeTheme.Label(string.Empty, TextRole.Small, TipName);
                tip.style.position = Position.Absolute;
                tip.style.color = ChromeTheme.Palette.Text;
                tip.style.backgroundColor = ChromeTheme.Palette.InkSolid;
                ChromeTheme.Rounded(tip, ChromeTheme.Radius.S);
                ChromeTheme.Outline(tip, ChromeTheme.Palette.Trim);
                ChromeTheme.Pad(tip, ChromeTheme.Space.XS, ChromeTheme.Space.S);
                root.Add(tip);
            }

            tip.text = record.Words;
            tip.BringToFront();
            Rect bound = element.worldBound;
            Rect space = root.worldBound;
            tip.style.left = Mathf.Clamp(bound.center.x - 60f, 4f, Mathf.Max(4f, space.width - 200f));
            bool below = bound.yMax + 36f < space.height;
            tip.style.top = below ? bound.yMax + ChromeTheme.Space.S : bound.yMin - 32f;
            tip.style.display = DisplayStyle.Flex;
        }

        private static void Hide(VisualElement element)
        {
            Label tip = element.panel?.visualTree?.Q<Label>(TipName);

            if (tip != null)
            {
                tip.style.display = DisplayStyle.None;
            }
        }
    }
}
