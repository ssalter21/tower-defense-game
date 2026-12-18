using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public sealed class WaveReviewSection
    {
        public const string SectionLabel = "Your wave";

        public const string FacedLabel = "Defenses your wave faced";

        public const string CostLabel = "Health it cost them";

        public const string CreepHeading = "Creep";

        public const string SentHeading = "Sent";

        public const string FurthestHeading = "Furthest";

        public const string AverageHeading = "Average";

        public const string LeakedHeading = "Got through";

        public const string CostHeading = "Health cost";

        public const string NothingSent = "No creeps were sent this wave";

        public const string RootName = "WaveReview";

        public const string RowName = "CreepRow";

        public const string NameName = "CreepName";

        public const string FillName = "CreepFill";

        public const string SentName = "CreepSent";

        public const string FurthestName = "CreepFurthest";

        public const string AverageName = "CreepAverage";

        public const string LeakedName = "CreepLeaked";

        public const string CostName = "CreepCost";

        public const string FacedName = "WaveFaced";

        public const string TotalCostName = "WaveCost";

        private const float PortraitSize = ChromeTheme.Size.Row;

        private const float NameWidth = 220f;

        private const float FigureWidth = 104f;

        private readonly List<VisualElement> _rows = new List<VisualElement>();

        private readonly VisualElement _list;

        public WaveReviewSection()
        {
            Root = new VisualElement { name = RootName, pickingMode = PickingMode.Ignore };
            Root.style.width = TowerReviewSection.Width;
            Root.style.maxWidth = Length.Percent(100f);
            Root.style.alignSelf = Align.Center;
            Root.style.flexShrink = 0f;
            Root.style.marginBottom = ChromeTheme.Space.L;

            var totals = new VisualElement { name = "Totals", pickingMode = PickingMode.Ignore };
            totals.style.flexDirection = FlexDirection.Row;
            totals.style.justifyContent = Justify.Center;
            totals.style.marginBottom = ChromeTheme.Space.M;

            Faced = Total(totals, FacedLabel, FacedName);
            Cost = Total(totals, CostLabel, TotalCostName);
            Root.Add(totals);

            Root.Add(HeadingRow());

            _list = new VisualElement { name = "CreepList", pickingMode = PickingMode.Ignore };
            _list.style.flexShrink = 0f;
            Root.Add(_list);
        }

        public VisualElement Root { get; }

        public Label Faced { get; }

        public Label Cost { get; }

        public IReadOnlyList<VisualElement> Rows => _rows;

        public RoundReview Review { get; private set; }

        public static string Share(int thousandths) =>
            ((thousandths + 5) / 10).ToString(CultureInfo.InvariantCulture) + "%";

        public static IReadOnlyList<CreepTally> Ranked(RoundReview review) =>
            review.Creeps
                .Select((creep, index) => (creep, index))
                .OrderByDescending(pair => pair.creep.LeakCost)
                .ThenByDescending(pair => pair.creep.AverageThousandths)
                .ThenBy(pair => pair.index)
                .Select(pair => pair.creep)
                .ToList();

        public static string Words() =>
            string.Join(", ", SectionLabel, FacedLabel, CostLabel, CreepHeading, SentHeading, FurthestHeading,
                AverageHeading, LeakedHeading, CostHeading, NothingSent);

        public void Show(RoundReview review)
        {
            Review = review;
            _rows.Clear();
            _list.Clear();

            if (review == null)
            {
                Faced.text = string.Empty;
                Cost.text = string.Empty;

                return;
            }

            Faced.text = ScoreSheet.Value(review.Waves);
            Cost.text = ScoreSheet.Value(review.LeakCost);

            IReadOnlyList<CreepTally> ranked = Ranked(review);

            if (ranked.Count == 0)
            {
                Label none = ChromeTheme.Label(NothingSent, TextRole.Body, "NoCreeps");
                none.style.color = ChromeTheme.Palette.TextMuted;
                none.style.unityTextAlign = TextAnchor.MiddleCenter;
                none.style.marginTop = ChromeTheme.Space.M;
                _list.Add(none);

                return;
            }

            foreach (CreepTally creep in ranked)
            {
                VisualElement row = Row(creep);
                _list.Add(row);
                _rows.Add(row);
            }
        }

        private static Label Total(VisualElement parent, string label, string name)
        {
            var group = new VisualElement { name = name + "Group", pickingMode = PickingMode.Ignore };
            group.style.flexDirection = FlexDirection.Row;
            group.style.alignItems = Align.Center;
            group.style.marginLeft = ChromeTheme.Space.L;
            group.style.marginRight = ChromeTheme.Space.L;

            Label words = ChromeTheme.Label(ChromeTheme.Caps(label), TextRole.Caption, name + "Label");
            words.style.color = ChromeTheme.Palette.TextDim;
            words.style.marginRight = ChromeTheme.Space.S;

            Label value = ChromeTheme.Label(string.Empty, TextRole.Label, name);

            group.Add(words);
            group.Add(value);
            parent.Add(group);

            return value;
        }

        private static VisualElement HeadingRow()
        {
            var row = new VisualElement { name = "CreepHeadings", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = ChromeTheme.Space.M;
            row.style.paddingRight = ChromeTheme.Space.M;
            row.style.marginBottom = ChromeTheme.Space.XS;

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.flexGrow = 1f;

            row.Add(Heading(CreepHeading, PortraitSize + ChromeTheme.Space.S + NameWidth, TextAnchor.MiddleLeft));
            row.Add(track);
            row.Add(Heading(SentHeading, FigureWidth, TextAnchor.MiddleRight));
            row.Add(Heading(FurthestHeading, FigureWidth, TextAnchor.MiddleRight));
            row.Add(Heading(AverageHeading, FigureWidth, TextAnchor.MiddleRight));
            row.Add(Heading(LeakedHeading, FigureWidth + ChromeTheme.Space.L, TextAnchor.MiddleRight));
            row.Add(Heading(CostHeading, FigureWidth + ChromeTheme.Space.L, TextAnchor.MiddleRight));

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

        private static VisualElement Row(CreepTally creep)
        {
            var row = new VisualElement { name = RowName, pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = PortraitSize + ChromeTheme.Space.S;
            row.style.flexShrink = 0f;
            row.style.marginBottom = ChromeTheme.Space.XS;
            ChromeTheme.Pad(row, ChromeTheme.Space.XS, ChromeTheme.Space.M);
            row.style.backgroundColor = ChromeTheme.Palette.Raised;
            ChromeTheme.Rounded(row, ChromeTheme.Radius.S);

            var frame = new VisualElement { name = "PortraitFrame", pickingMode = PickingMode.Ignore };
            frame.style.width = PortraitSize;
            frame.style.height = PortraitSize;
            frame.style.flexShrink = 0f;
            frame.style.marginRight = ChromeTheme.Space.S;
            frame.style.backgroundColor = ChromeTheme.Palette.Well;
            ChromeTheme.Rounded(frame, ChromeTheme.Radius.S);

            VisualElement portrait = RosterThumbnails.Of(creep.Type);

            if (portrait != null)
            {
                frame.Add(portrait);
            }

            Label name = ChromeTheme.Label(RosterNames.Of(creep.Type), TextRole.Label, NameName);
            name.style.width = NameWidth;
            name.style.flexShrink = 0f;
            name.style.overflow = Overflow.Hidden;
            name.style.textOverflow = TextOverflow.Ellipsis;
            name.style.whiteSpace = WhiteSpace.NoWrap;

            var track = new VisualElement { name = "Track", pickingMode = PickingMode.Ignore };
            track.style.flexGrow = 1f;
            track.style.flexShrink = 1f;
            track.style.height = ChromeTheme.Size.Bar;
            track.style.marginLeft = ChromeTheme.Space.M;
            track.style.backgroundColor = ChromeTheme.Palette.Well;
            track.style.overflow = Overflow.Hidden;
            ChromeTheme.Rounded(track, ChromeTheme.Size.Bar * 0.5f);

            var fill = new VisualElement { name = FillName, pickingMode = PickingMode.Ignore };
            fill.style.height = Length.Percent(100f);
            fill.style.width = Length.Percent(Math.Max(0, Math.Min(1000, creep.AverageThousandths)) / 10f);
            fill.style.backgroundColor = creep.Leaked > 0 ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.Bar;
            ChromeTheme.Rounded(fill, ChromeTheme.Size.Bar * 0.5f);
            track.Add(fill);

            row.Add(frame);
            row.Add(name);
            row.Add(track);
            row.Add(Figure(ScoreSheet.Value(creep.Sent), FigureWidth, SentName, ChromeTheme.Palette.Text));
            row.Add(Figure(Share(creep.FurthestThousandths), FigureWidth, FurthestName, ChromeTheme.Palette.Text));
            row.Add(Figure(Share(creep.AverageThousandths), FigureWidth, AverageName, ChromeTheme.Palette.Text));
            row.Add(Figure(ScoreSheet.Value(creep.Leaked), FigureWidth + ChromeTheme.Space.L, LeakedName, ChromeTheme.Palette.Text));
            row.Add(Figure(ScoreSheet.Value(creep.LeakCost), FigureWidth + ChromeTheme.Space.L, CostName, ChromeTheme.Palette.Mine));

            return row;
        }

        private static Label Figure(string text, float width, string name, Color ink)
        {
            Label figure = ChromeTheme.Label(text, TextRole.Label, name);
            figure.style.width = width;
            figure.style.flexShrink = 0f;
            figure.style.color = ink;
            figure.style.unityTextAlign = TextAnchor.MiddleRight;
            figure.style.whiteSpace = WhiteSpace.NoWrap;

            return figure;
        }
    }
}
