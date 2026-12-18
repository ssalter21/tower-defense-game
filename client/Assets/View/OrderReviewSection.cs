using System.Collections.Generic;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public sealed class OrderReviewSection
    {
        public const string RootName = "OrderReview";

        public const string RowName = "OrderRow";

        public const string NameName = "OrderName";

        public const string FiredName = "OrderFired";

        public const string CaughtName = "OrderCaught";

        public const string DamageName = "OrderDamage";

        public const string KillsName = "OrderKills";

        private const float NameWidth = 200f;

        private const float FigureWidth = 120f;

        private readonly List<VisualElement> _rows = new List<VisualElement>();

        private readonly VisualElement _list;

        public OrderReviewSection()
        {
            Root = new VisualElement { name = RootName, pickingMode = PickingMode.Ignore };
            Root.style.width = TowerReviewSection.Width;
            Root.style.maxWidth = Length.Percent(100f);
            Root.style.alignSelf = Align.Center;
            Root.style.flexShrink = 0f;
            Root.style.marginBottom = ChromeTheme.Space.L;

            Root.Add(HeadingRow());

            _list = new VisualElement { name = "OrderList", pickingMode = PickingMode.Ignore };
            _list.style.flexShrink = 0f;
            Root.Add(_list);
        }

        public VisualElement Root { get; }

        public IReadOnlyList<VisualElement> Rows => _rows;

        public RoundReview Review { get; private set; }

        public void Show(RoundReview review)
        {
            Review = review;
            _rows.Clear();
            _list.Clear();

            if (review == null)
            {
                return;
            }

            if (review.Orders.Count == 0)
            {
                Label none = ChromeTheme.Label(OrderWords.NothingGiven, TextRole.Body, "NoOrders");
                none.style.color = ChromeTheme.Palette.TextMuted;
                none.style.unityTextAlign = TextAnchor.MiddleCenter;
                none.style.marginTop = ChromeTheme.Space.M;
                _list.Add(none);

                return;
            }

            foreach (OrderTally order in review.Orders)
            {
                VisualElement row = Row(order);
                _list.Add(row);
                _rows.Add(row);
            }
        }

        private static VisualElement HeadingRow()
        {
            var row = new VisualElement { name = "OrderHeadings", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = ChromeTheme.Space.M;
            row.style.paddingRight = ChromeTheme.Space.M;
            row.style.marginBottom = ChromeTheme.Space.XS;

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.flexGrow = 1f;

            row.Add(Heading(OrderWords.OrderHeading, NameWidth, TextAnchor.MiddleLeft));
            row.Add(track);
            row.Add(Heading(OrderWords.FiredHeading, FigureWidth, TextAnchor.MiddleRight));
            row.Add(Heading(OrderWords.CaughtHeading, FigureWidth, TextAnchor.MiddleRight));
            row.Add(Heading(OrderWords.DamageHeading, FigureWidth, TextAnchor.MiddleRight));
            row.Add(Heading(OrderWords.KillsHeading, FigureWidth, TextAnchor.MiddleRight));

            return row;
        }

        private static Label Heading(string words, float width, TextAnchor align)
        {
            Label heading = ChromeTheme.Label(ChromeTheme.Caps(words), TextRole.Caption, "Heading");
            heading.style.width = width;
            heading.style.flexShrink = 0f;
            heading.style.color = ChromeTheme.Palette.TextDim;
            heading.style.unityTextAlign = align;
            heading.style.whiteSpace = WhiteSpace.NoWrap;

            return heading;
        }

        private static VisualElement Row(OrderTally order)
        {
            var row = new VisualElement { name = RowName, pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = ChromeTheme.Size.Row;
            row.style.flexShrink = 0f;
            row.style.marginBottom = ChromeTheme.Space.XS;
            ChromeTheme.Pad(row, ChromeTheme.Space.XS, ChromeTheme.Space.M);
            row.style.backgroundColor = ChromeTheme.Palette.Raised;
            ChromeTheme.Rounded(row, ChromeTheme.Radius.S);

            var swatch = new VisualElement { name = "Swatch", pickingMode = PickingMode.Ignore };
            swatch.style.width = ChromeTheme.Space.M;
            swatch.style.height = ChromeTheme.Space.M;
            swatch.style.marginRight = ChromeTheme.Space.S;
            swatch.style.backgroundColor = OrderWords.TintOf(order.Type);
            ChromeTheme.Rounded(swatch, ChromeTheme.Radius.Pill);

            Label name = ChromeTheme.Label(OrderWords.Name(order.Type), TextRole.Label, NameName);
            name.style.width = NameWidth - ChromeTheme.Space.M - ChromeTheme.Space.S;
            name.style.flexShrink = 0f;

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.flexGrow = 1f;

            row.Add(swatch);
            row.Add(name);
            row.Add(track);
            row.Add(Figure(OrderWords.Clock(order.Tick), FiredName, ChromeTheme.Palette.TextMuted));
            row.Add(Figure(order.Type.Strikes ? OrderWords.NotCounted : ScoreSheet.Value(order.Effects), CaughtName, ChromeTheme.Palette.Text));
            row.Add(Figure(ScoreSheet.Value(order.Damage), DamageName, ChromeTheme.Palette.Text));
            row.Add(Figure(ScoreSheet.Value(order.Kills), KillsName, ChromeTheme.Palette.Mine));

            return row;
        }

        private static Label Figure(string text, string name, Color ink)
        {
            Label figure = ChromeTheme.Label(text, TextRole.Label, name);
            figure.style.width = FigureWidth;
            figure.style.flexShrink = 0f;
            figure.style.color = ink;
            figure.style.unityTextAlign = TextAnchor.MiddleRight;
            figure.style.whiteSpace = WhiteSpace.NoWrap;

            return figure;
        }
    }
}
