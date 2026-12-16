using System;
using Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class RangeHover : MonoBehaviour
    {
        public const float BodyHeight = 1.1f;

        public const float BodyRadius = 0.35f;

        private const float PanelSortingOrder = -1f;

        private Camera _camera;

        private HexMap _map;

        private Ruleset _rules;

        private Func<int, int, UnitType> _standingOn;

        private UIDocument _chrome;

        private bool _followsPointer;

        private PanelSettings _panel;

        private VisualElement _face;

        private ReachMarks _marks;

        private UnitType _type;

        public UIDocument Document { get; private set; }

        public ReachMarks Marks => _marks;

        public bool IsShown { get; private set; }

        public int Column { get; private set; }

        public int Row { get; private set; }

        public static RangeHover Build(
            Transform parent,
            Camera camera,
            HexMap map,
            Ruleset rules,
            Func<int, int, UnitType> standingOn)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (map is null) throw new ArgumentNullException(nameof(map));
            if (standingOn is null) throw new ArgumentNullException(nameof(standingOn));

            var host = new GameObject("RangeHover");
            host.transform.SetParent(parent, worldPositionStays: false);

            var hover = host.AddComponent<RangeHover>();
            hover._camera = camera;
            hover._map = map;
            hover._rules = rules;
            hover._standingOn = standingOn;
            hover._marks = new ReachMarks(map);
            hover.Assemble(host.AddComponent<UIDocument>());

            return hover;
        }

        public void FollowPointer(UIDocument chrome)
        {
            _chrome = chrome;
            _followsPointer = true;
        }

        public void Point(Vector2 screenPoint)
        {
            if (!RuntimePanel.Covers(_chrome, screenPoint)
                && (TryPickTower(screenPoint, out int column, out int row)
                    || HexPicking.TryPick(_camera, screenPoint, _map, out column, out row)))
            {
                Show(column, row);
            }
            else
            {
                Hide();
            }
        }

        public bool Show(int column, int row)
        {
            UnitType type = _standingOn(column, row);

            if (type is null || type.RangeMilliHex <= 0)
            {
                Hide();

                return false;
            }

            if (!IsShown || column != Column || row != Row || !ReferenceEquals(type, _type))
            {
                Column = column;
                Row = row;
                _type = type;
                IsShown = true;
                _marks.Find(type, _rules, column, row);
                _face.style.display = DisplayStyle.Flex;
                Follow();
            }

            return true;
        }

        public void Hide()
        {
            if (!IsShown)
            {
                return;
            }

            IsShown = false;
            _type = null;
            _marks.Clear();
            _face.style.display = DisplayStyle.None;
        }

        public bool TryPickTower(Vector2 screenPoint, out int column, out int row)
        {
            column = -1;
            row = -1;

            if (_camera == null)
            {
                return false;
            }

            float nearest = float.PositiveInfinity;

            for (int towerRow = 0; towerRow < _map.Height; towerRow++)
            {
                for (int towerColumn = 0; towerColumn < _map.Width; towerColumn++)
                {
                    if (!_map.IsBuildable(towerColumn, towerRow) || _standingOn(towerColumn, towerRow) is null)
                    {
                        continue;
                    }

                    Vector3 foot = HexGeometry.ToWorld(towerColumn, towerRow, _map.LevelAt(towerColumn, towerRow));
                    Vector3 low = _camera.WorldToScreenPoint(foot);
                    Vector3 high = _camera.WorldToScreenPoint(foot + (Vector3.up * BodyHeight));

                    if (low.z <= 0f || high.z <= 0f || low.z >= nearest)
                    {
                        continue;
                    }

                    Vector3 side = _camera.WorldToScreenPoint(foot + (_camera.transform.right * BodyRadius));

                    if (Distance(screenPoint, low, high) <= Vector2.Distance(low, side))
                    {
                        nearest = low.z;
                        column = towerColumn;
                        row = towerRow;
                    }
                }
            }

            return column >= 0;
        }

        private static float Distance(Vector2 point, Vector2 from, Vector2 to)
        {
            Vector2 along = to - from;
            float length = along.sqrMagnitude;
            float at = length <= 0f ? 0f : Mathf.Clamp01(Vector2.Dot(point - from, along) / length);

            return Vector2.Distance(point, from + (along * at));
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;

            if (_followsPointer && mouse != null)
            {
                Point(mouse.position.ReadValue());
            }
        }

        private void LateUpdate() => Follow();

        private void Follow()
        {
            IPanel panel = Document == null ? null : Document.rootVisualElement?.panel;

            if (!IsShown || panel == null || _camera == null)
            {
                return;
            }

            _marks.Project(world => RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, _camera));
            _face.MarkDirtyRepaint();
        }

        private void Assemble(UIDocument document)
        {
            _panel = RuntimePanel.Settings("Range hover panel");
            _panel.sortingOrder = PanelSortingOrder;

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _face = new VisualElement { name = "Range", pickingMode = PickingMode.Ignore };
            _face.style.position = Position.Absolute;
            _face.style.left = 0f;
            _face.style.top = 0f;
            _face.style.right = 0f;
            _face.style.bottom = 0f;
            _face.style.display = DisplayStyle.None;
            _face.generateVisualContent += Draw;

            document.rootVisualElement.Add(_face);
        }

        private void Draw(MeshGenerationContext context)
        {
            _marks.DrawFill(context.painter2D);
            _marks.DrawEdge(context.painter2D, 1f);
            _marks.DrawPips(context.painter2D);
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
