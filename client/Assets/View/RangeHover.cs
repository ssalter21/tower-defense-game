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

        private Func<int, int, TowerTally> _lastRound;

        private Func<int, int, string> _fusesAt;

        private VisualElement _card;

        public const string CardName = "LastWave";

        public const float CardGap = 24f;

        public VisualElement Card => _card;

        public TowerTally Tally { get; private set; }

        public string Fusion { get; private set; } = string.Empty;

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
            Func<int, int, UnitType> standingOn) =>
            Build(parent, camera, map, rules, standingOn, null);

        public static RangeHover Build(
            Transform parent,
            Camera camera,
            HexMap map,
            Ruleset rules,
            Func<int, int, UnitType> standingOn,
            Func<int, int, TowerTally> lastRound,
            Func<int, int, string> fusesAt = null)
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
            hover._lastRound = lastRound;
            hover._fusesAt = fusesAt;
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
                Tell(_lastRound?.Invoke(column, row), _fusesAt?.Invoke(column, row));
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
            Tell(null, null);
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

            if (Tally != null || Fusion.Length > 0)
            {
                Vector3 top = HexGeometry.ToWorld(Column, Row, _map.LevelAt(Column, Row)) + (Vector3.up * BodyHeight);
                Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(panel, top, _camera);
                Rect area = Document.rootVisualElement.layout;
                float width = ChromeTheme.Size.Readout;
                float height = float.IsNaN(_card.layout.height) ? 0f : _card.layout.height;
                float left = at.x + CardGap + width <= area.width - RuntimePanel.Margin ? at.x + CardGap : at.x - CardGap - width;

                _card.style.left = Mathf.Max(RuntimePanel.Margin, left);
                _card.style.top = Mathf.Clamp(at.y - (height * 0.5f), RuntimePanel.Margin, Mathf.Max(RuntimePanel.Margin, area.height - RuntimePanel.Margin - height));
            }
        }

        private void Tell(TowerTally tally, string fusion)
        {
            Tally = tally;
            Fusion = fusion ?? string.Empty;
            _card.Clear();

            if (tally == null && Fusion.Length == 0)
            {
                _card.style.display = DisplayStyle.None;

                return;
            }

            if (tally == null)
            {
                _card.Add(HexWheelReadout.EffectLine(Fusion));
                _card.style.display = DisplayStyle.Flex;

                return;
            }

            Label title = ChromeTheme.Label(ChromeTheme.Caps(BuildFigures.LastWaveLabel), TextRole.Caption, "Title");
            title.style.color = ChromeTheme.Palette.Gold;
            title.style.marginBottom = ChromeTheme.Space.S;
            _card.Add(title);
            _card.Add(HexWheelReadout.Figure(IconKind.Damage, TowerReviewSection.DamageHeading, ScoreSheet.Value(tally.Damage), string.Empty));
            _card.Add(HexWheelReadout.Figure(IconKind.Damage, TowerReviewSection.KillsHeading, ScoreSheet.Value(tally.Kills), string.Empty));
            _card.Add(HexWheelReadout.Figure(IconKind.Gold, TowerReviewSection.SpentHeading, RosterNames.Gold(tally.GoldSpent), string.Empty));
            _card.Add(HexWheelReadout.Figure(IconKind.Gold, TowerReviewSection.PerGoldHeading, TowerReviewSection.PerGold(tally), string.Empty));

            if (Fusion.Length > 0)
            {
                _card.Add(HexWheelReadout.EffectLine(Fusion));
            }

            _card.style.display = DisplayStyle.Flex;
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

            _card = new VisualElement { name = CardName, pickingMode = PickingMode.Ignore };
            ChromeTheme.Surface(_card, ChromeTheme.Radius.L);
            ChromeTheme.DropShadow(_card, ChromeTheme.Radius.L);
            ChromeTheme.Pad(_card, ChromeTheme.Space.M, ChromeTheme.Space.L);
            _card.style.backgroundColor = ChromeTheme.Palette.InkSolid;
            _card.style.position = Position.Absolute;
            _card.style.width = ChromeTheme.Size.Readout;
            _card.style.display = DisplayStyle.None;
            document.rootVisualElement.Add(_card);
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
