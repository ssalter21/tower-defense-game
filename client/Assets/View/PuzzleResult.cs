using System;
using System.Collections.Generic;
using System.Linq;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public sealed class PuzzleResult
    {
        public const string MarkName = "Mark";

        public const string BinName = "Bin";

        public const int MostBins = 12;

        private const float TrackWidth = 900f;

        private const float TrackHeight = 14f;

        private const float ChartHeight = 96f;

        private readonly List<VisualElement> _bins = new List<VisualElement>();

        private readonly List<string> _leaks = new List<string>();

        private readonly List<string> _marks = new List<string>();

        private readonly VisualElement _scale;

        private readonly VisualElement _chart;

        private readonly VisualElement _leakRows;

        public PuzzleResult(RunLoop loop)
        {
            if (loop == null) throw new ArgumentNullException(nameof(loop));

            Root = new VisualElement { name = "PuzzleResult", pickingMode = PickingMode.Ignore };
            Root.style.alignItems = Align.Center;
            Root.style.flexShrink = 0f;

            Score = Line(TextRole.Heading, ChromeTheme.Palette.Text);
            Root.Add(Score);

            Seconds = Line(TextRole.Small, ChromeTheme.Palette.TextMuted);
            Root.Add(Seconds);

            _scale = Track("Scale");
            Root.Add(_scale);

            Saved = Line(TextRole.Small, ChromeTheme.Palette.TextMuted);
            Root.Add(Saved);

            _leakRows = new VisualElement { name = "Leaks", pickingMode = PickingMode.Ignore };
            _leakRows.style.alignItems = Align.Center;
            _leakRows.style.marginTop = ChromeTheme.Space.M;
            Root.Add(_leakRows);

            Answers = Line(TextRole.Small, ChromeTheme.Palette.TextMuted);
            Answers.style.marginTop = ChromeTheme.Space.L;
            Root.Add(Answers);

            _chart = new VisualElement { name = "Histogram", pickingMode = PickingMode.Ignore };
            _chart.style.flexDirection = FlexDirection.Row;
            _chart.style.alignItems = Align.FlexEnd;
            _chart.style.height = ChartHeight;
            _chart.style.width = TrackWidth;
            _chart.style.marginTop = ChromeTheme.Space.XXL;
            Root.Add(_chart);

            var buttons = new VisualElement { name = "PuzzleButtons", pickingMode = PickingMode.Ignore };
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.justifyContent = Justify.Center;
            buttons.style.marginTop = ChromeTheme.Space.L;
            buttons.style.flexShrink = 0f;
            Root.Add(buttons);

            RetryButton = Add(buttons, "Retry", PuzzleWords.Retry, loop.Retry, ButtonRole.Primary);
            ResetButton = Add(buttons, "Reset", PuzzleWords.Reset, loop.Reset, ButtonRole.Secondary);
            ParButton = Add(buttons, "ShowPar", PuzzleWords.ShowPar, loop.ShowPar, ButtonRole.Secondary);
            ListButton = Add(buttons, "BackToList", PuzzleWords.BackToList, loop.BackToList, ButtonRole.Quiet);
        }

        public VisualElement Root { get; }

        public Label Score { get; }

        public Label Seconds { get; }

        public Label Saved { get; }

        public Label Answers { get; }

        public Button RetryButton { get; }

        public Button ResetButton { get; }

        public Button ParButton { get; }

        public Button ListButton { get; }

        public IReadOnlyList<VisualElement> Bins => _bins;

        public int LitBin { get; private set; } = -1;

        public IReadOnlyList<string> Leaks => _leaks;

        public IReadOnlyList<string> Marks => _marks;

        public bool ChartShown => _chart.style.display != DisplayStyle.None;

        public static string Heading(PuzzleVerdict verdict) =>
            verdict.Solved
                ? PuzzleWords.Solved + ": " + PuzzleWords.Standing(verdict.Standing).ToLowerInvariant()
                : PuzzleWords.NotSolved;

        public void Follow(RunLoop loop)
        {
            PuzzleVerdict verdict = loop.Verdict;
            Puzzle puzzle = verdict.Puzzle;

            Score.text = verdict.Solved
                ? PuzzleWords.Score(puzzle, verdict.Score)
                : PuzzleWords.Missed(puzzle, verdict.Report.Outcome.LeakCostTaken);
            Seconds.text = verdict.Solved ? PuzzleWords.Seconds(puzzle, verdict.Second, verdict.Third) : string.Empty;
            Seconds.style.display = Seconds.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            Saved.text = loop.SaveProblem ?? (!verdict.Solved ? string.Empty : loop.SavedBest ? PuzzleWords.Saved : PuzzleWords.NotBetter);
            Saved.style.display = Saved.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;

            DrawScale(puzzle, verdict.Solved ? verdict.Score : (int?)null);
            DrawLeaks(verdict);
            DrawChart(puzzle, loop.Scores, verdict.Solved ? verdict.Score : loop.Puzzle.Best?.Score);

            ParButton.style.display = loop.Puzzle.ShowsPar ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void DrawScale(Puzzle puzzle, int? score)
        {
            _scale.Clear();
            _marks.Clear();

            (int worst, int best) = Ends(puzzle, score.HasValue ? new[] { score.Value } : Array.Empty<int>());

            if (score.HasValue)
            {
                var fill = new VisualElement { name = "Fill", pickingMode = PickingMode.Ignore };
                fill.style.position = Position.Absolute;
                fill.style.left = 0f;
                fill.style.top = 0f;
                fill.style.bottom = 0f;
                fill.style.width = Length.Percent(100f * Share(score.Value, worst, best));
                fill.style.backgroundColor = ChromeTheme.Palette.Mine;
                ChromeTheme.Rounded(fill, TrackHeight * 0.5f);
                _scale.Add(fill);
            }

            AddMark(_scale, PuzzleWords.BronzeMark + " " + PuzzleWords.Number(puzzle.Bronze), Share(puzzle.Bronze, worst, best), ChromeTheme.Palette.Capstone, above: true);
            AddMark(_scale, PuzzleWords.ParMark + " " + PuzzleWords.Number(puzzle.Par), Share(puzzle.Par, worst, best), ChromeTheme.Palette.Gold, above: true);

            if (score.HasValue)
            {
                AddMark(_scale, PuzzleWords.YouMark + " " + PuzzleWords.Number(score.Value), Share(score.Value, worst, best), ChromeTheme.Palette.Mine, above: false);
            }
        }

        private void DrawLeaks(PuzzleVerdict verdict)
        {
            _leakRows.Clear();
            _leaks.Clear();

            if (verdict.Solved || verdict.Puzzle.Kind != PuzzleKind.Hold)
            {
                return;
            }

            foreach ((string creep, int count, int health) in LeaksOf(verdict.Run))
            {
                _leaks.Add(PuzzleWords.Leak(creep, count, health));
            }

            Label head = ChromeTheme.Label(ChromeTheme.Caps(PuzzleWords.GotThrough), TextRole.Caption, "LeakHead");
            head.style.color = ChromeTheme.Palette.Danger;
            _leakRows.Add(head);

            foreach (string leak in _leaks)
            {
                Label row = ChromeTheme.Label(leak, TextRole.Body, "Leak");
                row.style.color = ChromeTheme.Palette.Text;
                _leakRows.Add(row);
            }
        }

        public static IReadOnlyList<(string Creep, int Count, int Health)> LeaksOf(Run run)
        {
            Match match = run.MatchAt(run.Round - 1, RunLoop.WatchedOpponent, attacking: false);
            match.Resolve();

            var counts = new List<(UnitType Type, int Count, int Health)>();

            foreach (LeakedBody body in match.LeakedBodies)
            {
                UnitType type = match.Wave.Orders[body.OrderIndex].Type;
                UnitType priced = body.Raised ? type.Raises : type;
                int health = priced == null ? 0 : body.CostAt(run.Costs.PriceOf(Purchase.Unit(priced.Id)));
                int at = counts.FindIndex(row => row.Type.Id == type.Id);

                if (at < 0)
                {
                    counts.Add((type, 1, health));
                }
                else
                {
                    counts[at] = (type, counts[at].Count + 1, counts[at].Health + health);
                }
            }

            return counts.Select(row => (RosterNames.Of(row.Type), row.Count, row.Health)).ToList();
        }

        private void DrawChart(Puzzle puzzle, PuzzleScores scores, int? mine)
        {
            _chart.Clear();
            _bins.Clear();
            LitBin = -1;

            int solved = scores == null ? 0 : scores.Solved;

            if (scores == null || solved == 0)
            {
                Answers.text = PuzzleWords.NoneYet;
                _chart.style.display = DisplayStyle.None;

                return;
            }

            if (solved == 1)
            {
                Answers.text = PuzzleWords.OnlyYours;
                _chart.style.display = DisplayStyle.None;

                return;
            }

            Answers.text = PuzzleWords.Held(solved) + ". " + (mine.HasValue ? PuzzleWords.Ahead(scores.BetterThan(puzzle, mine.Value)) : string.Empty);
            _chart.style.display = DisplayStyle.Flex;

            (int worst, int best) = Ends(puzzle, scores.Scores);
            int bins = Math.Min(MostBins, Math.Max(2, solved));
            var counts = new int[bins];

            foreach (int score in scores.Scores)
            {
                counts[BinOf(score, worst, best, bins)]++;
            }

            int most = Math.Max(1, counts.Max());
            LitBin = mine.HasValue ? BinOf(mine.Value, worst, best, bins) : -1;

            for (int bin = 0; bin < bins; bin++)
            {
                var column = new VisualElement { name = BinName, pickingMode = PickingMode.Ignore };
                column.style.flexGrow = 1f;
                column.style.marginLeft = ChromeTheme.Space.XS;
                column.style.marginRight = ChromeTheme.Space.XS;
                column.style.height = Length.Percent(counts[bin] == 0 ? 2f : 100f * counts[bin] / most);
                column.style.backgroundColor = bin == LitBin ? ChromeTheme.Palette.Mine : ChromeTheme.Palette.Bar;
                ChromeTheme.Rounded(column, ChromeTheme.Radius.S);
                _chart.Add(column);
                _bins.Add(column);
            }

            AddMark(_chart, PuzzleWords.ParMark, Share(puzzle.Par, worst, best), ChromeTheme.Palette.Gold, above: true);
            AddMark(_chart, PuzzleWords.BronzeMark, Share(puzzle.Bronze, worst, best), ChromeTheme.Palette.Capstone, above: true);
        }

        private static (int Worst, int Best) Ends(Puzzle puzzle, IReadOnlyList<int> scores)
        {
            var values = new List<int>(scores) { puzzle.Par, puzzle.Bronze };
            int low = values.Min();
            int high = values.Max();
            int pad = Math.Max(10, (high - low) / 4);

            return puzzle.LowerIsBetter ? (high + pad, Math.Max(0, low - pad)) : (Math.Max(0, low - pad), high + pad);
        }

        public static float Share(int value, int worst, int best) =>
            worst == best ? 0.5f : Mathf.Clamp01((float)(value - worst) / (best - worst));

        private static int BinOf(int value, int worst, int best, int bins) =>
            Math.Min(bins - 1, (int)(Share(value, worst, best) * bins));

        private void AddMark(VisualElement track, string words, float share, Color ink, bool above)
        {
            _marks.Add(words);

            var mark = new VisualElement { name = MarkName, pickingMode = PickingMode.Ignore };
            mark.style.position = Position.Absolute;
            mark.style.left = Length.Percent(100f * share);
            mark.style.top = above ? -ChromeTheme.Space.S : 0f;
            mark.style.bottom = above ? 0f : -ChromeTheme.Space.S;
            mark.style.width = ChromeTheme.Border.Strong * 2f;
            mark.style.backgroundColor = ink;
            track.Add(mark);

            Label label = ChromeTheme.Label(words, TextRole.Caption, "MarkLabel");
            label.style.position = Position.Absolute;
            label.style.left = Length.Percent(100f * share);
            label.style.translate = new Translate(Length.Percent(-50f), 0f);
            label.style.color = ink;
            label.style.whiteSpace = WhiteSpace.NoWrap;

            if (above)
            {
                label.style.bottom = Length.Percent(100f);
                label.style.marginBottom = ChromeTheme.Space.S;
            }
            else
            {
                label.style.top = Length.Percent(100f);
                label.style.marginTop = ChromeTheme.Space.S;
            }

            track.Add(label);
        }

        private static VisualElement Track(string name)
        {
            var track = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            track.style.width = TrackWidth;
            track.style.height = TrackHeight;
            track.style.marginTop = ChromeTheme.Space.XXL + ChromeTheme.Space.S;
            track.style.marginBottom = ChromeTheme.Space.XXL + ChromeTheme.Space.S;
            track.style.backgroundColor = ChromeTheme.Palette.Well;
            track.style.flexShrink = 0f;
            ChromeTheme.Rounded(track, TrackHeight * 0.5f);

            return track;
        }

        private static Label Line(TextRole role, Color ink)
        {
            Label line = ChromeTheme.Label(string.Empty, role, "Line");
            line.style.color = ink;
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            line.style.flexShrink = 0f;

            return line;
        }

        private static Button Add(VisualElement row, string name, string words, Action pressed, ButtonRole role)
        {
            Button button = ChromeTheme.Button(name, words, pressed, role, -1f, ChromeTheme.Size.ButtonHeight);
            button.style.marginLeft = ChromeTheme.Space.S;
            button.style.marginRight = ChromeTheme.Space.S;
            ChromeTheme.Pad(button, 0f, ChromeTheme.Space.XL);
            row.Add(button);

            return button;
        }
    }
}
