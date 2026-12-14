using System;
using System.Collections.Generic;
using System.Globalization;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class HexWheel : MonoBehaviour
    {
        public const int Outside = -1;

        public const int Hub = -2;

        public const int ShortcutCount = 9;

        private const float PanelSortingOrder = 3.5f;

        public const float HubRadius = 44f;

        public const float LabelWidth = 124f;

        public const float MinimumLabelRadius = 104f;

        public const float RootRingBeyondLabel = 52f;

        public const float LadderRingDepth = 96f;

        public const float EdgeMargin = 12f;

        public const float OpenSeconds = 0.14f;

        private const float ClosedScale = 0.86f;

        private const float GapDegrees = 1.2f;

        private const float GapRadius = 3f;

        private const float TopDegrees = -90f;

        private const float DigitBeyondHub = 16f;

        private const float AnchorDotRadius = 7f;

        private const int NameSize = 18;

        private const int PriceSize = 15;

        private const int DigitSize = 13;

        private const float OpaqueFill = 0.92f;

        private const float SeeThroughFill = 0.4f;

        private static readonly Color QuietColor = new Color(0.68f, 0.72f, 0.78f, 1f);

        private static readonly Color UnaffordableColor = new Color(0.93f, 0.42f, 0.38f, 1f);

        private static readonly Color SentColor = new Color(0.45f, 0.68f, 0.85f, 1f);

        private static readonly Color EdgeColor = new Color(0.06f, 0.07f, 0.09f, 1f);

        private static readonly Color CoveredColor = new Color(1f, 0.86f, 0.35f, 1f);

        private static readonly Color HoverColor = new Color(0.34f, 0.41f, 0.52f, 1f);

        private static readonly Color DisabledFillColor = new Color(0.12f, 0.13f, 0.16f, 1f);

        private static readonly Color DisabledWordColor = new Color(0.52f, 0.55f, 0.6f, 1f);

        private readonly List<HexWheelWedge> _wedges = new List<HexWheelWedge>();

        private readonly List<VisualElement> _labels = new List<VisualElement>();

        private readonly List<Vector2> _labelAt = new List<Vector2>();

        private readonly List<Vector2[]> _covered = new List<Vector2[]>();

        private Camera _camera;

        private HexMap _map;

        private PanelSettings _panel;

        private VisualElement _face;

        private bool _showsCovered;

        private float _top;

        private float _bottom;

        private float _openedAt;

        public UIDocument Document { get; private set; }

        public bool IsOpen { get; private set; }

        public int Column { get; private set; }

        public int Row { get; private set; }

        public Vector2 Centre { get; private set; }

        public Vector2 Anchor { get; private set; }

        public int Hovered { get; private set; } = Outside;

        public IReadOnlyList<HexWheelWedge> Wedges => _wedges;

        public IReadOnlyList<VisualElement> Labels => _labels;

        public int CoveredCount => _covered.Count;

        public float OuterRadius => OuterRadiusOf(_wedges);

        public float Opened => IsOpen ? Mathf.Clamp01((Time.unscaledTime - _openedAt) / OpenSeconds) : 0f;

        public static HexWheel Build(Transform parent, Camera camera, HexMap map)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (map is null) throw new ArgumentNullException(nameof(map));

            var host = new GameObject("HexWheel");
            host.transform.SetParent(parent, worldPositionStays: false);

            var wheel = host.AddComponent<HexWheel>();
            wheel.Assemble(host.AddComponent<UIDocument>(), camera, map);

            return wheel;
        }

        public static float RootLabelRadius(int wedgeCount) =>
            Mathf.Max(MinimumLabelRadius, wedgeCount * LabelWidth / (2f * Mathf.PI));

        public static float RootOuterRadius(int wedgeCount) => RootLabelRadius(wedgeCount) + RootRingBeyondLabel;

        public static int RingsOf(IReadOnlyList<HexWheelWedge> wedges)
        {
            int rings = 0;

            foreach (HexWheelWedge wedge in wedges)
            {
                rings = Mathf.Max(rings, wedge.Outward.Count);
            }

            return rings;
        }

        public static float OuterRadiusOf(IReadOnlyList<HexWheelWedge> wedges) =>
            wedges == null || wedges.Count == 0
                ? 0f
                : RootOuterRadius(wedges.Count) + (RingsOf(wedges) * LadderRingDepth);

        public void Keep(float top, float bottom)
        {
            _top = Mathf.Max(0f, top);
            _bottom = Mathf.Max(0f, bottom);

            Follow();
        }

        public void Open(int column, int row, IReadOnlyList<HexWheelWedge> wedges, bool showsCovered = false)
        {
            if (wedges is null) throw new ArgumentNullException(nameof(wedges));

            Column = column;
            Row = row;
            IsOpen = true;
            Hovered = Outside;
            _showsCovered = showsCovered;
            _openedAt = Time.unscaledTime;

            _wedges.Clear();
            _wedges.AddRange(wedges);

            DrawLabels();
            Follow();
            Animate();
        }

        public void Close()
        {
            IsOpen = false;
            Hovered = Outside;
            _wedges.Clear();
            _labels.Clear();
            _labelAt.Clear();
            _covered.Clear();
            _face.Clear();
            _face.style.display = DisplayStyle.None;
        }

        public void Settle()
        {
            _openedAt = float.NegativeInfinity;

            Animate();
        }

        public void Hover(int index)
        {
            int hovered = IsOpen && index >= 0 && index < _wedges.Count ? index : Outside;

            if (hovered == Hovered)
            {
                return;
            }

            Hovered = hovered;
            _face.MarkDirtyRepaint();
        }

        public bool Covers(Vector2 screenPoint) => WedgeAt(screenPoint) != Outside;

        public int WedgeAt(Vector2 screenPoint)
        {
            if (!IsOpen || _wedges.Count == 0 || _face.style.display == DisplayStyle.None)
            {
                return Outside;
            }

            IPanel panel = Document.rootVisualElement.panel;

            if (panel == null)
            {
                return Outside;
            }

            Vector2 offset = RuntimePanelUtils.ScreenToPanel(panel, RuntimePanel.Downwards(screenPoint)) - Centre;
            float distance = offset.magnitude;

            if (distance > OuterRadius)
            {
                return Outside;
            }

            if (distance < HubRadius)
            {
                return Hub;
            }

            float span = 360f / _wedges.Count;
            float degrees = (Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg) - TopDegrees + (span * 0.5f);

            return Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(degrees, 360f) / span), 0, _wedges.Count - 1);
        }

        public Vector2 ScreenPointOf(int index)
        {
            if (!IsOpen || index < 0 || index >= _wedges.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            float span = 360f / _wedges.Count;
            float radius = (HubRadius + RootOuterRadius(_wedges.Count)) * 0.5f;

            return ToScreen(Centre + Polar(TopDegrees + (index * span), radius));
        }

        public Vector2 ToScreen(Vector2 panelPoint)
        {
            IPanel panel = Document.rootVisualElement.panel;
            Vector2 unit = RuntimePanelUtils.ScreenToPanel(panel, Vector2.one)
                - RuntimePanelUtils.ScreenToPanel(panel, Vector2.zero);

            return new Vector2(panelPoint.x / unit.x, Screen.height - (panelPoint.y / unit.y));
        }

        public void Follow()
        {
            if (!IsOpen || _camera == null || Document.rootVisualElement.panel == null)
            {
                return;
            }

            Vector3 world = HexGeometry.ToWorld(Column, Row, _map.LevelAt(Column, Row));

            if (_camera.WorldToViewportPoint(world).z <= 0f)
            {
                Close();

                return;
            }

            _face.style.display = DisplayStyle.Flex;
            Anchor = ToPanel(world);
            Centre = Clamped(Anchor);

            for (int index = 0; index < _labels.Count; index++)
            {
                _labels[index].style.left = Centre.x + _labelAt[index].x;
                _labels[index].style.top = Centre.y + _labelAt[index].y;
            }

            FindCovered();
            _face.MarkDirtyRepaint();
        }

        private void Update()
        {
            Follow();
            Animate();
        }

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private void Animate()
        {
            if (!IsOpen)
            {
                return;
            }

            float eased = 1f - Mathf.Pow(1f - Opened, 3f);
            float scale = Mathf.Lerp(ClosedScale, 1f, eased);

            _face.style.opacity = eased;
            _face.style.transformOrigin = new TransformOrigin(Centre.x, Centre.y, 0f);
            _face.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private Vector2 Clamped(Vector2 point)
        {
            Rect area = Document.rootVisualElement.panel.visualTree.layout;

            if (float.IsNaN(area.width) || float.IsNaN(area.height) || area.width <= 0f || area.height <= 0f)
            {
                return point;
            }

            float reach = OuterRadius + EdgeMargin;

            return new Vector2(
                Fit(point.x, reach, area.width - reach),
                Fit(point.y, _top + reach, area.height - _bottom - reach));
        }

        private static float Fit(float value, float lowest, float highest) =>
            lowest > highest ? (lowest + highest) * 0.5f : Mathf.Clamp(value, lowest, highest);

        private void Assemble(UIDocument document, Camera camera, HexMap map)
        {
            _camera = camera;
            _map = map;
            _panel = RuntimePanel.Settings("Hex wheel panel");
            _panel.sortingOrder = PanelSortingOrder;

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _face = new VisualElement { name = "Wheel", pickingMode = PickingMode.Ignore };
            _face.style.position = Position.Absolute;
            _face.style.left = 0f;
            _face.style.top = 0f;
            _face.style.right = 0f;
            _face.style.bottom = 0f;
            _face.style.display = DisplayStyle.None;
            _face.generateVisualContent += Draw;

            document.rootVisualElement.Add(_face);
        }

        private Vector2 ToPanel(Vector3 world) =>
            RuntimePanelUtils.CameraTransformWorldToPanel(Document.rootVisualElement.panel, world, _camera);

        private void DrawLabels()
        {
            _face.Clear();
            _labels.Clear();
            _labelAt.Clear();

            int count = _wedges.Count;

            if (count == 0)
            {
                return;
            }

            float span = 360f / count;
            float rootLabel = RootLabelRadius(count);
            float rootOuter = RootOuterRadius(count);

            for (int index = 0; index < count; index++)
            {
                float degrees = TopDegrees + (index * span);
                HexWheelWedge wedge = _wedges[index];

                AddLabel(wedge, Polar(degrees, rootLabel));

                if (index < ShortcutCount && !wedge.Undesigned)
                {
                    AddDigit(index, wedge.Takeable, Polar(degrees, HubRadius + DigitBeyondHub));
                }

                for (int ring = 0; ring < wedge.Outward.Count; ring++)
                {
                    float radius = rootOuter + ((ring + 0.5f) * LadderRingDepth);
                    AddLabel(wedge.Outward[ring], Polar(degrees, radius));
                }
            }
        }

        private void AddLabel(HexWheelWedge wedge, Vector2 offset)
        {
            if (string.IsNullOrEmpty(wedge.Word))
            {
                return;
            }

            VisualElement label = Placed("Wedge " + wedge.Word, LabelWidth);

            Label name = Line("Name", wedge.Word, NameSize);
            name.style.color = wedge.Undesigned ? QuietColor : wedge.Takeable ? RuntimePanel.LabelColor : DisabledWordColor;
            label.Add(name);

            if (!string.IsNullOrEmpty(wedge.Price))
            {
                Label price = Line("Price", wedge.Price, PriceSize);
                price.style.color = wedge.Refused ? UnaffordableColor : QuietColor;
                label.Add(price);
            }

            _face.Add(label);
            _labels.Add(label);
            _labelAt.Add(offset);
        }

        private void AddDigit(int index, bool takeable, Vector2 offset)
        {
            VisualElement digit = Placed("Key " + (index + 1).ToString(CultureInfo.InvariantCulture), DigitSize * 2f);

            Label key = Line("Key", (index + 1).ToString(CultureInfo.InvariantCulture), DigitSize);
            key.style.color = takeable ? QuietColor : DisabledWordColor;
            digit.Add(key);

            _face.Add(digit);
            _labels.Add(digit);
            _labelAt.Add(offset);
        }

        private static VisualElement Placed(string name, float width)
        {
            var placed = new VisualElement { name = name, pickingMode = PickingMode.Ignore };

            placed.style.position = Position.Absolute;
            placed.style.width = width;
            placed.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
            placed.style.flexDirection = FlexDirection.Column;
            placed.style.alignItems = Align.Center;

            return placed;
        }

        private static Label Line(string name, string text, int size)
        {
            var line = new Label { name = name, text = text, pickingMode = PickingMode.Ignore };

            line.style.fontSize = size;
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.marginLeft = 0f;
            line.style.marginRight = 0f;
            line.style.marginTop = 0f;
            line.style.marginBottom = 0f;
            line.style.paddingTop = 0f;
            line.style.paddingBottom = 0f;

            return line;
        }

        private static Vector2 Polar(float degrees, float radius)
        {
            float radians = degrees * Mathf.Deg2Rad;

            return new Vector2(Mathf.Cos(radians) * radius, Mathf.Sin(radians) * radius);
        }

        private void FindCovered()
        {
            _covered.Clear();

            if (!_showsCovered)
            {
                return;
            }

            float reach = OuterRadius;

            for (int row = 0; row < _map.Height; row++)
            {
                for (int column = 0; column < _map.Width; column++)
                {
                    if (column == Column && row == Row)
                    {
                        continue;
                    }

                    Vector3 middle = HexGeometry.ToWorld(column, row, _map.LevelAt(column, row));

                    if (Vector2.Distance(ToPanel(middle), Centre) > reach)
                    {
                        continue;
                    }

                    var corners = new Vector2[6];

                    for (int corner = 0; corner < corners.Length; corner++)
                    {
                        corners[corner] = ToPanel(middle + HexGeometry.Corner(corner));
                    }

                    _covered.Add(corners);
                }
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            int count = _wedges.Count;

            if (!IsOpen || count == 0)
            {
                return;
            }

            Painter2D painter = context.painter2D;
            float fill = _showsCovered ? SeeThroughFill : OpaqueFill;
            float span = 360f / count;
            float rootOuter = RootOuterRadius(count);

            for (int index = 0; index < count; index++)
            {
                float from = TopDegrees + (index * span) - (span * 0.5f) + GapDegrees;
                float to = from + span - (2f * GapDegrees);
                HexWheelWedge wedge = _wedges[index];
                bool hovered = index == Hovered && wedge.Takeable;

                Wedge(painter, HubRadius, rootOuter, from, to, wedge, fill, hovered);

                for (int ring = 0; ring < wedge.Outward.Count; ring++)
                {
                    float inner = rootOuter + (ring * LadderRingDepth) + GapRadius;
                    Wedge(painter, inner, inner + LadderRingDepth - GapRadius, from, to, wedge.Outward[ring], fill, false);
                }
            }

            DrawAnchor(painter);

            painter.strokeColor = CoveredColor;
            painter.lineWidth = 2.5f;

            foreach (Vector2[] corners in _covered)
            {
                painter.BeginPath();
                painter.MoveTo(corners[0]);

                for (int corner = 1; corner < corners.Length; corner++)
                {
                    painter.LineTo(corners[corner]);
                }

                painter.ClosePath();
                painter.Stroke();
            }
        }

        private void DrawAnchor(Painter2D painter)
        {
            Vector2 away = Anchor - Centre;

            if (away.magnitude <= HubRadius)
            {
                return;
            }

            painter.strokeColor = CoveredColor;
            painter.lineWidth = 2f;
            painter.BeginPath();
            painter.MoveTo(Centre + (away.normalized * HubRadius));
            painter.LineTo(Anchor);
            painter.Stroke();

            painter.fillColor = CoveredColor;
            painter.strokeColor = EdgeColor;
            painter.lineWidth = 2f;
            painter.BeginPath();
            painter.Arc(Anchor, AnchorDotRadius, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
        }

        private void Wedge(
            Painter2D painter, float inner, float outer, float from, float to, HexWheelWedge wedge, float fill, bool hovered)
        {
            painter.BeginPath();
            painter.Arc(Centre, outer, Angle.Degrees(from), Angle.Degrees(to), ArcDirection.Clockwise);
            painter.Arc(Centre, inner, Angle.Degrees(to), Angle.Degrees(from), ArcDirection.CounterClockwise);
            painter.ClosePath();

            if (!wedge.Undesigned)
            {
                Color colour = !wedge.Takeable
                    ? DisabledFillColor
                    : hovered ? HoverColor : wedge.Sent ? SentColor : RuntimePanel.ControlColor;
                colour.a = fill;
                painter.fillColor = colour;
                painter.Fill();
            }

            painter.strokeColor = wedge.Undesigned || hovered ? RuntimePanel.LabelColor : EdgeColor;
            painter.lineWidth = wedge.Undesigned ? 3f : hovered ? 2f : 1.5f;
            painter.Stroke();
        }
    }
}
