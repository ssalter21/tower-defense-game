using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public sealed class TowerReviewSection
    {
        public const string SectionLabel = "Your towers";

        public const string EarlierLabel = "Earlier wave";

        public const string LaterLabel = "Later wave";

        public const string OfWord = " of ";

        public const string LeakedLabel = "Creeps that got through";

        public const string FacedLabel = "Waves your towers faced";

        public const string TowerHeading = "Tower";

        public const string DamageHeading = "Damage";

        public const string KillsHeading = "Kills";

        public const string SpentHeading = "Spent";

        public const string PerGoldHeading = "Damage per gold";

        public const string NothingBuilt = "No towers stood this wave";

        public const string SlowedWord = "Slowed";

        public const string ArmourWord = "Armour lowered";

        public const string QuickenedWord = "Quickened";

        public const string RootName = "TowerReview";

        public const string RowName = "TowerRow";

        public const string NameName = "TowerName";

        public const string EffectName = "TowerEffect";

        public const string FillName = "TowerFill";

        public const string DamageName = "TowerDamage";

        public const string KillsName = "TowerKills";

        public const string SpentName = "TowerSpent";

        public const string PerGoldName = "TowerPerGold";

        public const string ShownName = "ReviewedWave";

        public const string EarlierName = "EarlierWave";

        public const string LaterName = "LaterWave";

        public const string LeakedName = "Leaked";

        public const string FacedName = "Faced";

        public const float Width = 1120f;

        private const float PortraitSize = ChromeTheme.Size.Row;

        private const float NameWidth = 250f;

        private const float FigureWidth = 112f;

        private const float KillsWidth = 72f;

        private const float PerGoldWidth = 150f;

        private const float StepperWidth = 170f;

        private const float ShownWidth = 160f;

        private readonly Dictionary<int, RoundReview> _reviews = new Dictionary<int, RoundReview>();

        private readonly List<VisualElement> _rows = new List<VisualElement>();

        private readonly VisualElement _list;

        private Run _run;

        private int _latest = -1;

        public TowerReviewSection()
        {
            Root = new VisualElement { name = RootName, pickingMode = PickingMode.Ignore };
            Root.style.width = Width;
            Root.style.maxWidth = Length.Percent(100f);
            Root.style.alignSelf = Align.Center;
            Root.style.flexShrink = 0f;
            Root.style.marginBottom = ChromeTheme.Space.L;

            var steps = new VisualElement { name = "Steps", pickingMode = PickingMode.Ignore };
            steps.style.flexDirection = FlexDirection.Row;
            steps.style.justifyContent = Justify.Center;
            steps.style.alignItems = Align.Center;
            steps.style.marginBottom = ChromeTheme.Space.M;

            Earlier = ChromeTheme.Button(
                EarlierName, EarlierLabel, ShowEarlier, ButtonRole.Secondary, StepperWidth, ChromeTheme.Size.ButtonHeightSmall);
            Later = ChromeTheme.Button(
                LaterName, LaterLabel, ShowLater, ButtonRole.Secondary, StepperWidth, ChromeTheme.Size.ButtonHeightSmall);

            Shown = ChromeTheme.Label(string.Empty, TextRole.Heading, ShownName);
            Shown.style.width = ShownWidth;
            Shown.style.unityTextAlign = TextAnchor.MiddleCenter;
            Shown.style.marginLeft = ChromeTheme.Space.L;
            Shown.style.marginRight = ChromeTheme.Space.L;

            steps.Add(Earlier);
            steps.Add(Shown);
            steps.Add(Later);
            Root.Add(steps);

            var totals = new VisualElement { name = "Totals", pickingMode = PickingMode.Ignore };
            totals.style.flexDirection = FlexDirection.Row;
            totals.style.justifyContent = Justify.Center;
            totals.style.marginBottom = ChromeTheme.Space.M;

            Leaked = Total(totals, LeakedLabel, LeakedName);
            Faced = Total(totals, FacedLabel, FacedName);
            Root.Add(totals);

            Root.Add(HeadingRow());

            _list = new VisualElement { name = "TowerList", pickingMode = PickingMode.Ignore };
            _list.style.flexShrink = 0f;
            Root.Add(_list);
        }

        public VisualElement Root { get; }

        public Button Earlier { get; }

        public Button Later { get; }

        public Label Shown { get; }

        public Label Leaked { get; }

        public Label Faced { get; }

        public IReadOnlyList<VisualElement> Rows => _rows;

        public int Round { get; private set; } = -1;

        public RoundReview Review { get; private set; }

        public static IReadOnlyList<TowerTally> Ranked(RoundReview review) =>
            review.Towers
                .Select((tower, index) => (tower, index))
                .OrderByDescending(pair => pair.tower.Damage)
                .ThenBy(pair => pair.index)
                .Select(pair => pair.tower)
                .ToList();

        public static string WaveShown(int round, int latest) =>
            ScoreSheet.WavePrefix
            + (round + 1).ToString(CultureInfo.InvariantCulture)
            + OfWord
            + (latest + 1).ToString(CultureInfo.InvariantCulture);

        public static string PerGold(TowerTally tower) =>
            tower.GoldSpent <= 0
                ? "-"
                : ((double)tower.Damage / tower.GoldSpent).ToString("0.0", CultureInfo.InvariantCulture);

        public static string EffectLine(TowerTally tower)
        {
            var parts = new List<string>();
            string word = EffectWord(tower.EffectPayload);

            if (word != null && tower.Effects > 0)
            {
                parts.Add(word + " " + ScoreSheet.Value(tower.Effects));
            }

            if (tower.CapstonesSpent > 0)
            {
                parts.Add(tower.CapstonesSpent == 1
                    ? RosterNames.CapstoneToken()
                    : tower.CapstonesSpent.ToString(CultureInfo.InvariantCulture) + " capstones");
            }

            return string.Join(", ", parts);
        }

        public static string EffectWord(BubblePayload payload)
        {
            switch (payload)
            {
                case BubblePayload.Speed:
                    return SlowedWord;
                case BubblePayload.Armour:
                    return ArmourWord;
                case BubblePayload.Cooldown:
                    return QuickenedWord;
                default:
                    return null;
            }
        }

        public static string Words() =>
            string.Join(", ", SectionLabel, EarlierLabel, LaterLabel, LeakedLabel, FacedLabel, TowerHeading,
                DamageHeading, KillsHeading, SpentHeading, PerGoldHeading, NothingBuilt, SlowedWord, ArmourWord,
                QuickenedWord);

        public void Follow(Run run)
        {
            if (run == null) throw new ArgumentNullException(nameof(run));

            if (!ReferenceEquals(run, _run))
            {
                _run = run;
                _reviews.Clear();
            }

            _latest = run.Round - 1;
            Round = _latest;
            Draw();
        }

        public void ShowEarlier()
        {
            if (_run == null || Round <= 0)
            {
                return;
            }

            Round--;
            Draw();
        }

        public void ShowLater()
        {
            if (_run == null || Round >= _latest)
            {
                return;
            }

            Round++;
            Draw();
        }

        public event Action<RoundReview> Drawn;

        private void Draw()
        {
            DrawRows();
            Drawn?.Invoke(Review);
        }

        private void DrawRows()
        {
            _rows.Clear();
            _list.Clear();

            Earlier.SetEnabled(Round > 0);
            Later.SetEnabled(Round < _latest);

            if (Round < 0)
            {
                Review = null;
                Shown.text = string.Empty;
                Leaked.text = string.Empty;
                Faced.text = string.Empty;

                return;
            }

            if (!_reviews.TryGetValue(Round, out RoundReview review))
            {
                review = RoundReview.Of(_run, Round);
                _reviews[Round] = review;
            }

            Review = review;
            Shown.text = WaveShown(Round, _latest);
            Leaked.text = ScoreSheet.Value(review.Leaked);
            Faced.text = ScoreSheet.Value(review.Waves);

            IReadOnlyList<TowerTally> ranked = Ranked(review);

            if (ranked.Count == 0)
            {
                Label none = ChromeTheme.Label(NothingBuilt, TextRole.Body, "NoTowers");
                none.style.color = ChromeTheme.Palette.TextMuted;
                none.style.unityTextAlign = TextAnchor.MiddleCenter;
                none.style.marginTop = ChromeTheme.Space.M;
                _list.Add(none);

                return;
            }

            long best = ranked[0].Damage;
            long worst = ranked[ranked.Count - 1].Damage;

            foreach (TowerTally tower in ranked)
            {
                VisualElement row = Row(tower, best, ranked.Count > 1 && worst < best && tower.Damage == worst);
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
            var row = new VisualElement { name = "TowerHeadings", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = ChromeTheme.Space.M;
            row.style.paddingRight = ChromeTheme.Space.M;
            row.style.marginBottom = ChromeTheme.Space.XS;

            Label tower = Heading(TowerHeading, PortraitSize + ChromeTheme.Space.S + NameWidth, TextAnchor.MiddleLeft);
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.flexGrow = 1f;

            row.Add(tower);
            row.Add(track);
            row.Add(Heading(DamageHeading, FigureWidth, TextAnchor.MiddleRight));
            row.Add(Heading(KillsHeading, KillsWidth, TextAnchor.MiddleRight));
            row.Add(Heading(SpentHeading, FigureWidth, TextAnchor.MiddleRight));
            row.Add(Heading(PerGoldHeading, PerGoldWidth, TextAnchor.MiddleRight));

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

        private static VisualElement Row(TowerTally tower, long best, bool weakest)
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

            VisualElement portrait = RosterThumbnails.Of(tower.Type);

            if (portrait != null)
            {
                frame.Add(portrait);
            }

            var names = new VisualElement { name = "Names", pickingMode = PickingMode.Ignore };
            names.style.width = NameWidth;
            names.style.flexShrink = 0f;

            Label name = ChromeTheme.Label(RosterNames.Of(tower.Type), TextRole.Label, NameName);
            name.style.overflow = Overflow.Hidden;
            name.style.textOverflow = TextOverflow.Ellipsis;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            names.Add(name);

            string line = EffectLine(tower);
            Label effect = ChromeTheme.Label(line, TextRole.Small, EffectName);
            effect.style.color = ChromeTheme.Palette.TextMuted;
            effect.style.overflow = Overflow.Hidden;
            effect.style.textOverflow = TextOverflow.Ellipsis;
            effect.style.whiteSpace = WhiteSpace.NoWrap;
            effect.style.display = line.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            names.Add(effect);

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
            fill.style.width = Length.Percent(best <= 0 ? 0f : (float)(100.0 * Math.Max(0L, tower.Damage) / best));
            fill.style.backgroundColor = weakest ? ChromeTheme.Palette.Danger : ChromeTheme.Palette.Mine;
            ChromeTheme.Rounded(fill, ChromeTheme.Size.Bar * 0.5f);
            track.Add(fill);

            row.Add(frame);
            row.Add(names);
            row.Add(track);
            row.Add(Figure(
                ScoreSheet.Value(tower.Damage),
                FigureWidth,
                DamageName,
                weakest ? ChromeTheme.Palette.Danger : ChromeTheme.Palette.Text));
            row.Add(Figure(ScoreSheet.Value(tower.Kills), KillsWidth, KillsName, ChromeTheme.Palette.Text));
            row.Add(Figure(RosterNames.Gold(tower.GoldSpent), FigureWidth, SpentName, ChromeTheme.Palette.Gold));
            row.Add(Figure(PerGold(tower), PerGoldWidth, PerGoldName, ChromeTheme.Palette.Text));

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
