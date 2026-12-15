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

        public const float HubRadius = 46f;

        public const float LabelWidth = 112f;

        public const float MinimumLabelRadius = 132f;

        public const float RootRingBeyondLabel = 70f;

        public const int CompactWedges = 2;

        public const float CompactLabelRadius = 94f;

        public const float CompactRingBeyondLabel = 54f;

        private const float CompactDigitTurn = 60f;

        public const float LadderRingDepth = 96f;

        public const float EdgeMargin = 12f;

        public const float HoverLift = 6f;

        public const float OpenSeconds = 0.14f;

        private const float ClosedScale = 0.86f;

        private const float TopDegrees = -90f;

        private const float DigitBeyondHub = 20f;

        private const float HubRing = 6f;

        private const float AnchorDotRadius = 7f;

        private const float SeeThroughFill = 0.4f;

        private const float ReachFill = 0.14f;

        private const float RouteReachFill = 0.42f;

        private const float ReachOverWheel = 0.4f;

        private const float GlowWidth = 7f;

        private const float StarSize = 30f;

        private const float MarkerFill = 0.22f;

        private const float HiddenFill = 0.5f;

        private const float PipRadius = 7f;

        private const float PipRing = 2.5f;

        private readonly List<HexWheelWedge> _wedges = new List<HexWheelWedge>();

        private readonly List<VisualElement> _labels = new List<VisualElement>();

        private readonly List<Vector2> _labelAt = new List<Vector2>();

        private readonly Dictionary<int, VisualElement> _rootLabels = new Dictionary<int, VisualElement>();

        private readonly List<Vector2[]> _covered = new List<Vector2[]>();

        private readonly List<Hex> _reach = new List<Hex>();

        private readonly HashSet<Hex> _reached = new HashSet<Hex>();

        private readonly HashSet<Hex> _route = new HashSet<Hex>();

        private readonly List<Vector2[]> _reachCorners = new List<Vector2[]>();

        private readonly List<Hex> _hidden = new List<Hex>();

        private readonly List<Vector2[]> _hiddenCorners = new List<Vector2[]>();

        private readonly List<Vector2> _coveredPips = new List<Vector2>();

        private readonly List<Vector2> _hiddenPips = new List<Vector2>();

        private static int[] _edgeOfDirection;

        private Camera _camera;

        private HexMap _map;

        private PanelSettings _panel;

        private VisualElement _face;

        private VisualElement _marker;

        private readonly Vector2[] _anchorCorners = new Vector2[6];

        private HexWheelReadout _readout;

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

        public IReadOnlyList<Hex> Reach => _reach;

        public IReadOnlyList<Hex> Hidden => _hidden;

        public int CoveredRoadPips => _coveredPips.Count;

        public int HiddenRoadPips => _hiddenPips.Count;

        public VisualElement Readout => _readout.Card;

        public float OuterRadius => OuterRadiusOf(_wedges);

        public float Opened => IsOpen ? Mathf.Clamp01((Time.unscaledTime - _openedAt) / OpenSeconds) : 0f;

        public Ruleset Rules { get; private set; }

        public HexWheelReadout Card => _readout;

        public static HexWheel Build(Transform parent, Camera camera, HexMap map, Ruleset rules = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (map is null) throw new ArgumentNullException(nameof(map));

            var host = new GameObject("HexWheel");
            host.transform.SetParent(parent, worldPositionStays: false);

            var wheel = host.AddComponent<HexWheel>();
            wheel.Rules = rules;
            wheel.Assemble(host.AddComponent<UIDocument>(), camera, map);

            return wheel;
        }

        public static bool IsCompact(int wedgeCount) => wedgeCount <= CompactWedges;

        public static float RootLabelRadius(int wedgeCount) =>
            IsCompact(wedgeCount)
                ? CompactLabelRadius
                : Mathf.Max(MinimumLabelRadius, wedgeCount * LabelWidth / (2f * Mathf.PI));

        public static float RootOuterRadius(int wedgeCount) =>
            RootLabelRadius(wedgeCount) + (IsCompact(wedgeCount) ? CompactRingBeyondLabel : RootRingBeyondLabel);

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

            if (!IsOpen)
            {
                SoundDirector.Play(Sound.WheelOpen);
            }

            IsOpen = true;
            Hovered = Outside;
            _showsCovered = showsCovered;
            _openedAt = Time.unscaledTime;

            _wedges.Clear();
            _wedges.AddRange(wedges);

            ClearReach();
            _readout.Hide();
            DrawLabels();
            Follow();
            Animate();
        }

        public void Close()
        {
            if (IsOpen)
            {
                SoundDirector.Play(Sound.WheelClose);
            }

            IsOpen = false;
            Hovered = Outside;
            _wedges.Clear();
            _labels.Clear();
            _labelAt.Clear();
            _rootLabels.Clear();
            _covered.Clear();
            ClearReach();
            _readout.Hide();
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

            Lift(Hovered, false);
            Hovered = hovered;
            Lift(Hovered, true);

            if (hovered != Outside)
            {
                SoundDirector.Play(Sound.Hover);
            }

            HexWheelWedge wedge = hovered == Outside ? null : _wedges[hovered];

            FindReach(wedge);

            if (wedge == null)
            {
                _readout.Hide();
            }
            else
            {
                _readout.Show(wedge, GroundWords.Of(_map.CellAt(Column, Row), Rules));
            }

            Follow();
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

            for (int corner = 0; corner < _anchorCorners.Length; corner++)
            {
                _anchorCorners[corner] = ToPanel(world + HexGeometry.Corner(corner));
            }

            FindCovered();
            CornersOfReach();
            PlaceReadout();
            _face.MarkDirtyRepaint();
            _marker.MarkDirtyRepaint();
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
            _readout.Card.style.opacity = eased;
        }

        private Rect Area()
        {
            Rect area = Document.rootVisualElement.panel.visualTree.layout;

            return float.IsNaN(area.width) || float.IsNaN(area.height) || area.width <= 0f || area.height <= 0f
                ? Rect.zero
                : area;
        }

        private Vector2 Clamped(Vector2 point)
        {
            Rect area = Area();

            if (area.width <= 0f)
            {
                return point;
            }

            float reach = OuterRadius + EdgeMargin;

            return new Vector2(
                Fit(point.x, reach, area.width - reach),
                Fit(point.y, _top + reach, area.height - _bottom - reach));
        }

        private void PlaceReadout()
        {
            Rect area = Area();

            if (area.width <= 0f)
            {
                return;
            }

            _readout.Place(Centre, OuterRadius + HoverLift, area, _top, _bottom, EdgeMargin);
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

            _marker = new VisualElement { name = "Marker", pickingMode = PickingMode.Ignore };
            _marker.style.position = Position.Absolute;
            _marker.style.left = 0f;
            _marker.style.top = 0f;
            _marker.style.right = 0f;
            _marker.style.bottom = 0f;
            _marker.generateVisualContent += DrawMarker;

            _readout = new HexWheelReadout();
            document.rootVisualElement.Add(_readout.Card);

            foreach (Hex step in map.Route)
            {
                _route.Add(step);
            }
        }

        private Vector2 ToPanel(Vector3 world) =>
            RuntimePanelUtils.CameraTransformWorldToPanel(Document.rootVisualElement.panel, world, _camera);

        private void DrawLabels()
        {
            _face.Clear();
            _labels.Clear();
            _labelAt.Clear();
            _rootLabels.Clear();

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

                if (wedge.Undesigned)
                {
                    AddStar(Polar(degrees, rootLabel));
                }
                else
                {
                    _rootLabels[index] = AddLabel(wedge, Polar(degrees, rootLabel));
                }

                if (index < ShortcutCount && !wedge.Undesigned)
                {
                    float turn = IsCompact(count) ? CompactDigitTurn : 0f;
                    AddDigit(index, wedge.Takeable, Polar(degrees - turn, HubRadius + DigitBeyondHub));
                }

                for (int ring = 0; ring < wedge.Outward.Count; ring++)
                {
                    float radius = rootOuter + ((ring + 0.5f) * LadderRingDepth);
                    AddLabel(wedge.Outward[ring], Polar(degrees, radius));
                }
            }

            _face.Add(_marker);
        }

        private VisualElement AddLabel(HexWheelWedge wedge, Vector2 offset)
        {
            if (string.IsNullOrEmpty(wedge.Word))
            {
                return null;
            }

            VisualElement label = Placed("Wedge " + wedge.Word, LabelWidth);
            label.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f), 0f);
            ChromeMotion.Transitions(label, ChromeTheme.Motion.Fast, "scale");

            Color trim = wedge.Capstone ? ChromeTheme.Palette.Capstone : ChromeTheme.Palette.TrimQuiet;
            VisualElement tile = HexWheelReadout.Tile(wedge.Type, ChromeTheme.Size.TileSmall, trim);

            if (!wedge.Takeable)
            {
                tile.style.backgroundColor = ChromeTheme.Palette.Well;
                VisualElement picture = tile.Q("Portrait");

                if (picture != null)
                {
                    picture.style.unityBackgroundImageTintColor = ChromeTheme.Fade(ChromeTheme.Palette.TextDim, 0.7f);
                }
            }

            label.Add(tile);

            Label name = ChromeTheme.Label(wedge.Word, TextRole.Small, "Name");
            name.style.color = wedge.Takeable ? ChromeTheme.Palette.Text : ChromeTheme.Palette.TextDim;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.marginTop = ChromeTheme.Space.XS;
            Centred(name);
            ChromeTheme.OverScene(name);
            label.Add(name);

            if (!string.IsNullOrEmpty(wedge.Price))
            {
                Label price = ChromeTheme.Label(wedge.Price, TextRole.Small, "Price");
                price.style.color = PriceColour(wedge);
                Centred(price);
                ChromeTheme.OverScene(price);
                label.Add(price);
            }

            _face.Add(label);
            _labels.Add(label);
            _labelAt.Add(offset);

            return label;
        }

        private static Color PriceColour(HexWheelWedge wedge) =>
            wedge.Refused ? ChromeTheme.Palette.Danger
            : !wedge.Takeable ? ChromeTheme.Palette.TextDim
            : wedge.Capstone ? ChromeTheme.Palette.Capstone
            : wedge.Sent ? ChromeTheme.Palette.Mine
            : ChromeTheme.Palette.Gold;

        private void AddStar(Vector2 offset)
        {
            VisualElement star = Placed("Capstone place", StarSize);
            star.Add(ChromeIcons.Of(IconKind.Capstone, StarSize, ChromeTheme.Fade(ChromeTheme.Palette.Capstone, 0.6f)));

            _face.Add(star);
            _labels.Add(star);
            _labelAt.Add(offset);
        }

        private void AddDigit(int index, bool takeable, Vector2 offset)
        {
            string digit = (index + 1).ToString(CultureInfo.InvariantCulture);
            VisualElement placed = Placed("Key " + digit, ChromeTheme.Size.Badge);

            Label key = ChromeTheme.Badge(digit, ChromeTheme.Palette.Well, takeable ? ChromeTheme.Palette.TextMuted : ChromeTheme.Palette.TextDim, "Key");
            ChromeTheme.Outline(key, ChromeTheme.Palette.TrimQuiet);
            placed.Add(key);

            _face.Add(placed);
            _labels.Add(placed);
            _labelAt.Add(offset);
        }

        private void Lift(int index, bool lifted)
        {
            if (index < 0 || !_rootLabels.TryGetValue(index, out VisualElement label) || label == null)
            {
                return;
            }

            float scale = lifted ? ChromeTheme.Motion.HoverScale : 1f;
            label.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private static void Centred(Label line)
        {
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            line.style.whiteSpace = WhiteSpace.Normal;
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

        private static Vector2 Polar(float degrees, float radius)
        {
            float radians = degrees * Mathf.Deg2Rad;

            return new Vector2(Mathf.Cos(radians) * radius, Mathf.Sin(radians) * radius);
        }

        private void ClearReach()
        {
            _reach.Clear();
            _reached.Clear();
            _reachCorners.Clear();
            _hidden.Clear();
            _hiddenCorners.Clear();
            _coveredPips.Clear();
            _hiddenPips.Clear();
        }

        private void FindReach(HexWheelWedge wedge)
        {
            ClearReach();

            if (wedge == null || wedge.Undesigned || wedge.Sells || wedge.Type.RangeMilliHex <= 0)
            {
                return;
            }

            Hex from = Hex.FromOddRowOffset(Column, Row);
            int range = SightedReach.RangeOf(_map, Rules, wedge.Type, Column, Row);

            for (int row = 0; row < _map.Height; row++)
            {
                for (int column = 0; column < _map.Width; column++)
                {
                    Hex cell = Hex.FromOddRowOffset(column, row);

                    if (!SightedReach.InRange(_map, from, range, cell))
                    {
                        continue;
                    }

                    if (Sight.Clear(_map, from, cell))
                    {
                        _reach.Add(cell);
                        _reached.Add(cell);
                    }
                    else if (_route.Contains(cell))
                    {
                        _hidden.Add(cell);
                    }
                }
            }
        }

        private void CornersOfReach()
        {
            _reachCorners.Clear();
            _hiddenCorners.Clear();
            _coveredPips.Clear();
            _hiddenPips.Clear();

            foreach (Hex cell in _reach)
            {
                _reachCorners.Add(CornersOf(cell));

                if (_route.Contains(cell))
                {
                    _coveredPips.Add(ToPanel(HexGeometry.ToWorld(cell, _map.LevelAt(cell))));
                }
            }

            foreach (Hex cell in _hidden)
            {
                _hiddenCorners.Add(CornersOf(cell));
                _hiddenPips.Add(ToPanel(HexGeometry.ToWorld(cell, _map.LevelAt(cell))));
            }
        }

        private Vector2[] CornersOf(Hex cell)
        {
            Vector3 middle = HexGeometry.ToWorld(cell, _map.LevelAt(cell));
            var corners = new Vector2[6];

            for (int corner = 0; corner < corners.Length; corner++)
            {
                corners[corner] = ToPanel(middle + HexGeometry.Corner(corner));
            }

            return corners;
        }

        private static int[] EdgeOfDirection()
        {
            if (_edgeOfDirection != null)
            {
                return _edgeOfDirection;
            }

            var edges = new int[Hex.DirectionCount];
            var origin = new Hex(0, 0);
            Vector3 middle = HexGeometry.ToWorld(origin);

            for (int direction = 0; direction < Hex.DirectionCount; direction++)
            {
                Vector3 toward = HexGeometry.ToWorld(origin.Neighbour(direction)) - middle;
                float best = float.MinValue;

                for (int corner = 0; corner < 6; corner++)
                {
                    Vector3 edge = HexGeometry.Corner(corner) + HexGeometry.Corner((corner + 1) % 6);
                    float along = (toward.x * edge.x) + (toward.z * edge.z);

                    if (along > best)
                    {
                        best = along;
                        edges[direction] = corner;
                    }
                }
            }

            _edgeOfDirection = edges;

            return edges;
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
            float span = 360f / count;
            float rootOuter = RootOuterRadius(count);
            float outer = OuterRadius;

            DrawReachFill(painter);
            DrawReachEdge(painter, 1f);
            DrawShadow(painter, outer);

            for (int index = 0; index < count; index++)
            {
                if (index != Hovered)
                {
                    DrawSpoke(painter, index, span, rootOuter, false);
                }
            }

            DrawRims(painter, span, rootOuter, outer);

            if (Hovered >= 0)
            {
                DrawSpoke(painter, Hovered, span, rootOuter, true);
            }

            DrawReachEdge(painter, ReachOverWheel);

            painter.strokeColor = ChromeTheme.Palette.Gold;
            painter.lineWidth = 2.5f;

            foreach (Vector2[] corners in _covered)
            {
                Outline(painter, corners);
                painter.Stroke();
            }

            DrawRoadPips(painter);
        }

        private void DrawSpoke(Painter2D painter, int index, float span, float rootOuter, bool hovered)
        {
            float from = TopDegrees + (index * span) - (span * 0.5f);
            float to = from + span;
            HexWheelWedge wedge = _wedges[index];
            float lift = hovered ? HoverLift : 0f;

            Wedge(painter, HubRadius, rootOuter + lift, from, to, wedge, hovered);

            for (int ring = 0; ring < wedge.Outward.Count; ring++)
            {
                float inner = rootOuter + (ring * LadderRingDepth);
                Wedge(painter, inner, inner + LadderRingDepth, from, to, wedge.Outward[ring], false);
            }
        }

        private void DrawShadow(Painter2D painter, float outer)
        {
            int steps = ChromeTheme.Shadow.Steps;
            Vector2 drop = Centre + new Vector2(0f, ChromeTheme.Space.XS);

            for (int step = steps; step >= 1; step--)
            {
                float grow = ChromeTheme.Shadow.Spread * step / steps;
                painter.fillColor = ChromeTheme.Fade(ChromeTheme.Palette.Shadow, ChromeTheme.Palette.Shadow.a / (steps * 1.4f));
                painter.BeginPath();
                painter.MoveTo(drop + new Vector2(outer + grow, 0f));
                painter.Arc(drop, outer + grow, Angle.Degrees(0f), Angle.Degrees(360f));
                painter.ClosePath();
                painter.MoveTo(drop + new Vector2(outer, 0f));
                painter.Arc(drop, outer, Angle.Degrees(360f), Angle.Degrees(0f), ArcDirection.CounterClockwise);
                painter.ClosePath();
                painter.Fill(FillRule.OddEven);
            }
        }

        private void DrawRims(Painter2D painter, float span, float rootOuter, float outer)
        {
            painter.strokeColor = ChromeTheme.Palette.Trim;
            painter.lineWidth = ChromeTheme.Border.Hairline * 1.5f;

            for (int index = 0; index < _wedges.Count && _wedges.Count > 1; index++)
            {
                float degrees = TopDegrees + (index * span) - (span * 0.5f);
                painter.BeginPath();
                painter.MoveTo(Centre + Polar(degrees, HubRadius));
                painter.LineTo(Centre + Polar(degrees, outer));
                painter.Stroke();
            }

            painter.lineWidth = ChromeTheme.Border.Strong;
            Circle(painter, Centre, outer);
            painter.Stroke();

            if (outer > rootOuter)
            {
                painter.strokeColor = ChromeTheme.Palette.TrimQuiet;
                painter.lineWidth = ChromeTheme.Border.Hairline;
                Circle(painter, Centre, rootOuter);
                painter.Stroke();
            }

            painter.strokeColor = ChromeTheme.Palette.InkSolid;
            painter.lineWidth = HubRing;
            Circle(painter, Centre, HubRadius - (HubRing * 0.5f));
            painter.Stroke();

            painter.strokeColor = ChromeTheme.Palette.Trim;
            painter.lineWidth = ChromeTheme.Border.Strong;
            Circle(painter, Centre, HubRadius - HubRing);
            painter.Stroke();
            Circle(painter, Centre, HubRadius);
            painter.Stroke();
        }

        private void DrawReachFill(Painter2D painter)
        {
            painter.fillColor = ChromeTheme.Fade(ChromeTheme.Palette.InkSolid, HiddenFill);

            foreach (Vector2[] corners in _hiddenCorners)
            {
                Outline(painter, corners);
                painter.Fill();
            }

            for (int index = 0; index < _reach.Count; index++)
            {
                painter.fillColor = ChromeTheme.Fade(ChromeTheme.Palette.Mine, _route.Contains(_reach[index]) ? RouteReachFill : ReachFill);
                Outline(painter, _reachCorners[index]);
                painter.Fill();
            }
        }

        private void DrawReachEdge(Painter2D painter, float strength)
        {
            if (_reach.Count == 0)
            {
                return;
            }

            int[] edges = EdgeOfDirection();

            for (int pass = 0; pass < 2; pass++)
            {
                Color line = pass == 0 ? ChromeTheme.Palette.InkSolid : ChromeTheme.Palette.Mine;
                painter.strokeColor = ChromeTheme.Fade(line, strength);
                painter.lineWidth = pass == 0 ? 5f : 2.5f;
                painter.lineCap = LineCap.Round;
                painter.BeginPath();

                for (int index = 0; index < _reach.Count; index++)
                {
                    Vector2[] corners = _reachCorners[index];

                    for (int direction = 0; direction < Hex.DirectionCount; direction++)
                    {
                        if (_reached.Contains(_reach[index].Neighbour(direction)))
                        {
                            continue;
                        }

                        int corner = edges[direction];
                        painter.MoveTo(corners[corner]);
                        painter.LineTo(corners[(corner + 1) % 6]);
                    }
                }

                painter.Stroke();
            }
        }

        private static void Outline(Painter2D painter, Vector2[] corners)
        {
            painter.BeginPath();
            painter.MoveTo(corners[0]);

            for (int corner = 1; corner < corners.Length; corner++)
            {
                painter.LineTo(corners[corner]);
            }

            painter.ClosePath();
        }

        private static void Circle(Painter2D painter, Vector2 centre, float radius)
        {
            painter.BeginPath();
            painter.Arc(centre, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.ClosePath();
        }

        private void DrawMarker(MeshGenerationContext context)
        {
            if (!IsOpen || _wedges.Count == 0 || (Anchor - Centre).magnitude <= 1f)
            {
                return;
            }

            Painter2D painter = context.painter2D;
            painter.lineJoin = LineJoin.Round;

            painter.fillColor = ChromeTheme.Fade(ChromeTheme.Palette.Gold, MarkerFill);
            Outline(painter, _anchorCorners);
            painter.Fill();

            painter.strokeColor = ChromeTheme.Palette.InkSolid;
            painter.lineWidth = 6f;
            Outline(painter, _anchorCorners);
            painter.Stroke();

            painter.strokeColor = ChromeTheme.Palette.Gold;
            painter.lineWidth = 3f;
            Outline(painter, _anchorCorners);
            painter.Stroke();

            DrawAnchor(painter);
        }

        private void DrawRoadPips(Painter2D painter)
        {
            foreach (Vector2 pip in _coveredPips)
            {
                painter.fillColor = ChromeTheme.Palette.Mine;
                Circle(painter, pip, PipRadius);
                painter.Fill();

                painter.strokeColor = ChromeTheme.Palette.InkSolid;
                painter.lineWidth = PipRing;
                Circle(painter, pip, PipRadius);
                painter.Stroke();
            }

            foreach (Vector2 pip in _hiddenPips)
            {
                painter.fillColor = ChromeTheme.Palette.InkSolid;
                Circle(painter, pip, PipRadius + PipRing);
                painter.Fill();

                painter.strokeColor = ChromeTheme.Palette.Danger;
                painter.lineWidth = PipRing;
                painter.lineCap = LineCap.Round;
                Circle(painter, pip, PipRadius);
                painter.Stroke();

                Vector2 slash = new Vector2(PipRadius, -PipRadius) * 0.7071f;
                painter.BeginPath();
                painter.MoveTo(pip - slash);
                painter.LineTo(pip + slash);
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

            painter.strokeColor = ChromeTheme.Palette.InkSolid;
            painter.lineWidth = 5f;
            painter.BeginPath();
            painter.MoveTo(Centre + (away.normalized * HubRadius));
            painter.LineTo(Anchor);
            painter.Stroke();

            painter.strokeColor = ChromeTheme.Palette.Gold;
            painter.lineWidth = 2f;
            painter.BeginPath();
            painter.MoveTo(Centre + (away.normalized * HubRadius));
            painter.LineTo(Anchor);
            painter.Stroke();

            painter.fillColor = ChromeTheme.Palette.Gold;
            painter.strokeColor = ChromeTheme.Palette.InkSolid;
            painter.lineWidth = 2f;
            Circle(painter, Anchor, AnchorDotRadius);
            painter.Fill();
            painter.Stroke();
        }

        private static Color FillOf(HexWheelWedge wedge, bool hovered)
        {
            if (wedge.Undesigned)
            {
                return ChromeTheme.Palette.InkSolid;
            }

            if (!wedge.Takeable)
            {
                return hovered ? ChromeTheme.Palette.Control : ChromeTheme.Palette.InkSolid;
            }

            if (hovered)
            {
                return ChromeTheme.Palette.ControlHover;
            }

            return wedge.Capstone ? ChromeTheme.Palette.CapstoneDeep
                : wedge.Sent ? ChromeTheme.Palette.MineDeep
                : ChromeTheme.Palette.Raised;
        }

        private void Wedge(Painter2D painter, float inner, float outer, float from, float to, HexWheelWedge wedge, bool hovered)
        {
            Color fill = FillOf(wedge, hovered);

            if (_showsCovered)
            {
                fill.a *= SeeThroughFill;
            }

            Sector(painter, inner, outer, from, to);
            painter.fillColor = fill;
            painter.Fill(FillRule.OddEven);

            if (wedge.Capstone)
            {
                Color violet = wedge.Takeable || wedge.Undesigned
                    ? ChromeTheme.Palette.Capstone
                    : ChromeTheme.Fade(ChromeTheme.Palette.Capstone, 0.55f);
                float inset = GlowWidth * 0.5f;

                painter.strokeColor = ChromeTheme.Fade(violet, 0.3f);
                painter.lineWidth = GlowWidth;
                float turn = Whole(from, to) ? 0f : Degrees(inset, outer);
                Sector(painter, inner + inset, outer - inset, from + turn, to - turn);
                painter.Stroke();

                painter.strokeColor = violet;
                painter.lineWidth = ChromeTheme.Border.Strong;
                painter.BeginPath();
                painter.Arc(Centre, outer - 1f, Angle.Degrees(from), Angle.Degrees(to), ArcDirection.Clockwise);
                painter.Stroke();
            }

            if (hovered)
            {
                painter.strokeColor = ChromeTheme.Palette.Gold;
                painter.lineWidth = ChromeTheme.Border.Strong;
                Sector(painter, inner, outer, from, to);
                painter.Stroke();
            }
        }

        private static float Degrees(float length, float radius) => radius <= 0f ? 0f : length / radius * Mathf.Rad2Deg;

        private static bool Whole(float from, float to) => to - from >= 359.9f;

        private void Sector(Painter2D painter, float inner, float outer, float from, float to)
        {
            if (Whole(from, to))
            {
                painter.BeginPath();
                painter.MoveTo(Centre + new Vector2(outer, 0f));
                painter.Arc(Centre, outer, Angle.Degrees(0f), Angle.Degrees(360f));
                painter.ClosePath();
                painter.MoveTo(Centre + new Vector2(inner, 0f));
                painter.Arc(Centre, inner, Angle.Degrees(360f), Angle.Degrees(0f), ArcDirection.CounterClockwise);
                painter.ClosePath();

                return;
            }

            painter.BeginPath();
            painter.Arc(Centre, outer, Angle.Degrees(from), Angle.Degrees(to), ArcDirection.Clockwise);
            painter.Arc(Centre, inner, Angle.Degrees(to), Angle.Degrees(from), ArcDirection.CounterClockwise);
            painter.ClosePath();
        }
    }
}
