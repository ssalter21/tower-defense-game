using System;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class BonusHover : MonoBehaviour
    {
        public const float Gap = ChromeTheme.Space.M;

        public const float RoomAbove = 190f;

        private Camera _camera;

        private HexMap _map;

        private Ruleset _rules;

        private PanelSettings _panel;

        private VisualElement _card;

        private ChromeIcon _rangeIcon;

        private ChromeIcon _damageIcon;

        public UIDocument Document { get; private set; }

        public Label Title { get; private set; }

        public Label Amount { get; private set; }

        public Label Line { get; private set; }

        public bool IsShown { get; private set; }

        public int Column { get; private set; }

        public int Row { get; private set; }

        public static BonusHover Build(Transform parent, Camera camera, HexMap map, Ruleset rules)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (map is null) throw new ArgumentNullException(nameof(map));

            var host = new GameObject("BonusHover");
            host.transform.SetParent(parent, worldPositionStays: false);

            var hover = host.AddComponent<BonusHover>();
            hover._camera = camera;
            hover._map = map;
            hover._rules = rules;
            hover.Assemble(host.AddComponent<UIDocument>());

            return hover;
        }

        public bool Show(int column, int row)
        {
            MapCell cell = _map.CellAt(column, row);
            string line = GroundWords.Hover(cell);

            if (line.Length == 0 || _rules is null)
            {
                Hide();

                return false;
            }

            Column = column;
            Row = row;
            IsShown = true;

            Color colour = BonusMarks.ColourOf(cell);

            Title.text = ChromeTheme.Caps(GroundWords.NameOf(cell));
            Title.style.color = colour;
            Amount.text = GroundWords.AmountOf(cell, _rules);
            Line.text = line;
            _rangeIcon.style.display = cell == MapCell.RangeBonus ? DisplayStyle.Flex : DisplayStyle.None;
            _damageIcon.style.display = cell == MapCell.DamageBonus ? DisplayStyle.Flex : DisplayStyle.None;
            ChromeTheme.Outline(_card, colour, ChromeTheme.Border.Bevel);
            _card.style.display = DisplayStyle.Flex;

            Follow();

            return true;
        }

        public void Hide()
        {
            IsShown = false;

            if (_card != null)
            {
                _card.style.display = DisplayStyle.None;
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

            Vector3 centre = HexGeometry.ToWorld(Column, Row, _map.LevelAt(Column, Row));
            Vector2 middle = RuntimePanelUtils.CameraTransformWorldToPanel(panel, centre, _camera);
            float top = middle.y;
            float bottom = middle.y;

            for (int corner = 0; corner < 6; corner++)
            {
                float y = RuntimePanelUtils.CameraTransformWorldToPanel(
                    panel, centre + HexGeometry.Corner(corner), _camera).y;
                top = Mathf.Min(top, y);
                bottom = Mathf.Max(bottom, y);
            }

            float half = (ChromeTheme.Size.Readout * 0.5f) + RuntimePanel.Margin;
            float width = Document.rootVisualElement.layout.width;
            bool above = top - Gap - RoomAbove >= RunHeader.BarHeight;

            _card.style.left = width > half * 2f ? Mathf.Clamp(middle.x, half, width - half) : middle.x;
            _card.style.top = above ? top - Gap : bottom + Gap;
            _card.style.translate = new Translate(Length.Percent(-50f), Length.Percent(above ? -100f : 0f));
        }

        private void Assemble(UIDocument document)
        {
            _panel = RuntimePanel.Settings("Bonus hover panel");

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _card = ChromeTheme.Panel("BonusHover");
            _card.pickingMode = PickingMode.Ignore;
            _card.style.position = Position.Absolute;
            _card.style.width = ChromeTheme.Size.Readout;
            _card.style.backgroundColor = ChromeTheme.Palette.InkSolid;
            ChromeTheme.Pad(_card, ChromeTheme.Space.L, ChromeTheme.Space.L);

            Title = ChromeTheme.Label(string.Empty, TextRole.Heading, "Title");
            _card.Add(Title);

            var figure = new VisualElement { name = "Bonus", pickingMode = PickingMode.Ignore };
            figure.style.flexDirection = FlexDirection.Row;
            figure.style.alignItems = Align.Center;
            figure.style.marginTop = ChromeTheme.Space.S;
            figure.style.marginBottom = ChromeTheme.Space.S;
            _card.Add(figure);

            _rangeIcon = Icon(IconKind.Range, BonusMarks.RangeColour);
            _damageIcon = Icon(IconKind.Damage, BonusMarks.DamageColour);
            figure.Add(_rangeIcon);
            figure.Add(_damageIcon);

            Amount = ChromeTheme.Label(string.Empty, TextRole.Title, "Amount");
            figure.Add(Amount);

            Line = ChromeTheme.Label(string.Empty, TextRole.Body, "Line");
            Line.style.whiteSpace = WhiteSpace.Normal;
            _card.Add(Line);

            foreach (Label label in new[] { Title, Amount, Line })
            {
                label.pickingMode = PickingMode.Ignore;
            }

            _card.style.display = DisplayStyle.None;
            document.rootVisualElement.Add(_card);
        }

        private static ChromeIcon Icon(IconKind kind, Color colour)
        {
            ChromeIcon icon = ChromeIcons.Of(kind, ChromeTheme.Size.IconLarge, colour);
            icon.pickingMode = PickingMode.Ignore;
            icon.style.marginRight = ChromeTheme.Space.M;

            return icon;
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
