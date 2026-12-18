using System;
using System.Collections.Generic;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class OrderPins : MonoBehaviour
    {
        private const float PanelSortingOrder = -1f;

        public const float PinLift = 0.6f;

        private readonly List<ReachMarks> _placed = new List<ReachMarks>();

        private readonly List<Label> _pins = new List<Label>();

        private Camera _camera;

        private HexMap _map;

        private ComposedRound _round;

        private PanelSettings _panel;

        private VisualElement _face;

        private ReachMarks _aim;

        private int _shownVersion = -1;

        private int _shownSelected = -2;

        public UIDocument Document { get; private set; }

        public IReadOnlyList<Label> Pins => _pins;

        public ReachMarks AimMarks => _aim;

        public IReadOnlyList<ReachMarks> PlacedMarks => _placed;

        public bool AimShown { get; private set; }

        public int AimColumn { get; private set; } = -1;

        public int AimRow { get; private set; } = -1;

        public static OrderPins Build(Transform parent, Camera camera, ComposedRound round)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (round == null) throw new ArgumentNullException(nameof(round));

            var host = new GameObject("OrderPins");
            host.transform.SetParent(parent, worldPositionStays: false);

            var pins = host.AddComponent<OrderPins>();
            pins._camera = camera;
            pins._map = round.Map;
            pins._round = round;
            pins._aim = new ReachMarks(round.Map);
            pins.Assemble(host.AddComponent<UIDocument>());

            return pins;
        }

        public void ShowAim(int column, int row)
        {
            OrderType type = _round.Aiming;

            if (type == null)
            {
                HideAim();

                return;
            }

            if (AimShown && column == AimColumn && row == AimRow && _aim.Tint == OrderWords.TintOf(type))
            {
                return;
            }

            AimShown = true;
            AimColumn = column;
            AimRow = row;
            _aim.Tint = OrderWords.TintOf(type);
            _aim.FindArea(column, row, type.RadiusMilliHex);
            Follow();
        }

        public void HideAim()
        {
            if (!AimShown)
            {
                return;
            }

            AimShown = false;
            AimColumn = -1;
            AimRow = -1;
            _aim.Clear();
            Follow();
        }

        private void LateUpdate() => Follow();

        public void Follow()
        {
            if (_round.Aiming == null && AimShown)
            {
                AimShown = false;
                _aim.Clear();
            }

            if (_round.Version != _shownVersion || _round.Selected != _shownSelected)
            {
                _shownVersion = _round.Version;
                _shownSelected = _round.Selected;
                Rebuild();
            }

            IPanel panel = Document == null ? null : Document.rootVisualElement?.panel;

            if (panel == null || _camera == null)
            {
                return;
            }

            Func<Vector3, Vector2> toPanel = world => RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, _camera);

            _aim.Project(toPanel);

            foreach (ReachMarks marks in _placed)
            {
                marks.Project(toPanel);
            }

            IReadOnlyList<TimedOrder> orders = _round.PinnedOrders;

            for (int index = 0; index < _pins.Count && index < orders.Count; index++)
            {
                Vector3 at = HexGeometry.ToWorld(orders[index].Column, orders[index].Row, _map.LevelAt(orders[index].Column, orders[index].Row))
                    + (Vector3.up * PinLift);
                Vector2 point = toPanel(at);
                Label pin = _pins[index];
                float width = float.IsNaN(pin.layout.width) ? 0f : pin.layout.width;
                float height = float.IsNaN(pin.layout.height) ? 0f : pin.layout.height;

                pin.style.left = point.x - (width * 0.5f);
                pin.style.top = point.y - height;
            }

            _face.MarkDirtyRepaint();
        }

        private void Rebuild()
        {
            _placed.Clear();

            foreach (Label pin in _pins)
            {
                pin.RemoveFromHierarchy();
            }

            _pins.Clear();

            IReadOnlyList<TimedOrder> orders = _round.PinnedOrders;

            for (int index = 0; index < orders.Count; index++)
            {
                TimedOrder order = orders[index];
                OrderType type = _round.OrderTypes.ById(order.OrderId);
                bool moving = index == _round.Moving;
                var marks = new ReachMarks(_map) { Tint = OrderWords.TintOf(type) };

                if (!moving)
                {
                    marks.FindArea(order.Column, order.Row, type.RadiusMilliHex);
                }

                _placed.Add(marks);

                Label pin = ChromeTheme.Badge(
                    OrderWords.Name(type) + " " + OrderWords.Clock(order.Tick),
                    OrderWords.TintOf(type),
                    ChromeTheme.Palette.InkSolid,
                    "OrderPin");
                pin.style.position = Position.Absolute;
                pin.style.unityFontStyleAndWeight = FontStyle.Bold;
                pin.style.display = moving ? DisplayStyle.None : DisplayStyle.Flex;
                ChromeTheme.Outline(pin, index == _round.Selected ? ChromeTheme.Palette.Text : ChromeTheme.Palette.InkSolid, ChromeTheme.Border.Strong);
                Document.rootVisualElement.Add(pin);
                _pins.Add(pin);
            }
        }

        private void Assemble(UIDocument document)
        {
            _panel = RuntimePanel.Settings("Order pins panel");
            _panel.sortingOrder = PanelSortingOrder;

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _face = new VisualElement { name = "OrderAreas", pickingMode = PickingMode.Ignore };
            _face.style.position = Position.Absolute;
            _face.style.left = 0f;
            _face.style.top = 0f;
            _face.style.right = 0f;
            _face.style.bottom = 0f;
            _face.generateVisualContent += Draw;
            document.rootVisualElement.Add(_face);
        }

        private void Draw(MeshGenerationContext context)
        {
            for (int index = 0; index < _placed.Count; index++)
            {
                ReachMarks marks = _placed[index];
                marks.DrawFill(context.painter2D);
                marks.DrawEdge(context.painter2D, index == _round.Selected ? 1f : 0.45f);
            }

            if (AimShown)
            {
                _aim.DrawFill(context.painter2D);
                _aim.DrawEdge(context.painter2D, 1f);
            }
        }

        private void OnDestroy()
        {
            if (_panel == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(_panel);
            }
            else
            {
                DestroyImmediate(_panel);
            }
        }
    }
}
