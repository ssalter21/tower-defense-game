using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class PuzzleList : MonoBehaviour
    {
        public const string RowName = "PuzzleRow";

        public const string DailyRowName = "DailyRow";

        private const int PanelSortingOrder = 5;

        private const float SheetWidth = 980f;

        private const float NumberWidth = 72f;

        private const float KindWidth = 96f;

        private const float StandingWidth = 300f;

        private readonly List<Button> _rows = new List<Button>();

        private PanelSettings _panel;

        private VisualElement _screen;

        private ScrollView _list;

        private Task<IReadOnlyList<PuzzleEntry>> _reading;

        private Task<PuzzleEntry> _making;

        private Action<PuzzleEntry> _chosen;

        private Func<PuzzleContent> _content;

        private string _puzzles;

        private string _folder;

        private string _player;

        private string _cache;

        private bool _shown;

        private bool _started;

        public string ReadProblem { get; private set; }

        public static Func<DateTime> Today { get; set; } = () => DateTime.Now.Date;

        public event Action Closed;

        public UIDocument Document { get; private set; }

        public Label TitleText { get; private set; }

        public Label Status { get; private set; }

        public Button DailyRow { get; private set; }

        public Button BackButton { get; private set; }

        public IReadOnlyList<Button> Rows => _rows;

        public IReadOnlyList<PuzzleEntry> Entries { get; private set; } = Array.Empty<PuzzleEntry>();

        public PuzzleEntry Daily { get; private set; }

        public string DailyProblem { get; private set; }

        public bool IsShown => _shown;

        public bool IsReading => _reading != null;

        public bool IsMakingDaily => _making != null;

        public static PuzzleList Build(Transform parent, string folder, string player, Action<PuzzleEntry> chosen) =>
            Build(parent, PuzzleShelf.Directory, folder, player, PuzzleShelf.DailyCacheIn(folder), PuzzleShelf.Content, chosen);

        public static PuzzleList Build(
            Transform parent,
            string puzzles,
            string folder,
            string player,
            string cache,
            Func<PuzzleContent> content,
            Action<PuzzleEntry> chosen)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));

            var host = new GameObject("PuzzleList");
            host.transform.SetParent(parent, worldPositionStays: false);

            var list = host.AddComponent<PuzzleList>();
            list._puzzles = puzzles ?? throw new ArgumentNullException(nameof(puzzles));
            list._folder = folder ?? throw new ArgumentNullException(nameof(folder));
            list._player = player ?? throw new ArgumentNullException(nameof(player));
            list._cache = cache ?? throw new ArgumentNullException(nameof(cache));
            list._content = content ?? throw new ArgumentNullException(nameof(content));
            list._chosen = chosen ?? throw new ArgumentNullException(nameof(chosen));
            list.Assemble(host.AddComponent<UIDocument>());

            return list;
        }

        public void Open()
        {
            _shown = true;
            ChromeMotion.Show(_screen, true, 0f);

            if (!_started)
            {
                _started = true;
                StartReading();
            }

            Redraw();
        }

        public void Close()
        {
            _shown = false;
            ChromeMotion.Show(_screen, false, 0f);
            Closed?.Invoke();
        }

        public void Choose(int index)
        {
            if (index < 0 || index >= Entries.Count || !Entries[index].IsPlayable)
            {
                return;
            }

            Pick(Entries[index]);
        }

        public void ChooseDaily()
        {
            if (Daily != null && Daily.IsPlayable)
            {
                Pick(Daily);
            }
        }

        public void WaitUntilRead()
        {
            if (_reading != null)
            {
                _reading.Wait();
            }

            if (_making != null)
            {
                _making.Wait();
            }

            Take();
        }

        private void Pick(PuzzleEntry entry)
        {
            _shown = false;
            ChromeMotion.Show(_screen, false, 0f);
            _chosen(entry);
        }

        private void StartReading()
        {
            PuzzleContent content;
            PuzzleContent dailyContent;
            IReadOnlyList<(string, string, string)> texts;

            try
            {
                content = _content();
                dailyContent = _content();
                texts = PuzzleShelf.Texts(_puzzles);
            }
            catch (Exception fault) when (fault is System.IO.IOException || fault is UnauthorizedAccessException || fault is ContentException)
            {
                ReadProblem = PuzzleWords.CouldNotRead + fault.Message;
                DailyProblem = ReadProblem;

                return;
            }

            string folder = _folder;
            string player = _player;
            string cache = _cache;
            DateTime today = Today();

            _reading = Task.Run(() => PuzzleShelf.Read(texts, content, folder, player));
            _making = Task.Run(() => PuzzleShelf.Daily(dailyContent, today, cache, folder, player));
        }

        private void Update()
        {
            if (_shown && (_reading != null || _making != null))
            {
                Take();
            }
        }

        private void Take()
        {
            bool changed = false;

            if (_reading != null && _reading.IsCompleted)
            {
                Entries = _reading.Status == TaskStatus.RanToCompletion ? _reading.Result : Array.Empty<PuzzleEntry>();
                ReadProblem = _reading.Status == TaskStatus.RanToCompletion
                    ? null
                    : PuzzleWords.CouldNotRead + (_reading.Exception?.GetBaseException().Message ?? string.Empty);
                _reading = null;
                changed = true;
            }

            if (_making != null && _making.IsCompleted)
            {
                if (_making.Status == TaskStatus.RanToCompletion)
                {
                    Daily = _making.Result;
                }
                else
                {
                    DailyProblem = PuzzleWords.CouldNotMake + (_making.Exception?.GetBaseException().Message ?? string.Empty);
                }

                _making = null;
                changed = true;
            }

            if (changed)
            {
                Redraw();
            }
        }

        private void OnDestroy()
        {
            _reading = null;
            _making = null;

            if (_panel != null) Destroy(_panel);
        }

        private void Redraw()
        {
            _list.Clear();
            _rows.Clear();

            Status.text = _reading != null ? PuzzleWords.Reading : ReadProblem ?? PuzzleWords.ListHint;

            DailyRow = DailyButton();
            _list.Add(DailyRow);

            for (int index = 0; index < Entries.Count; index++)
            {
                int chosen = index;
                Button row = Row(Entries[index], () => Choose(chosen), RowName);
                _rows.Add(row);
                _list.Add(row);
            }
        }

        private Button DailyButton()
        {
            if (Daily != null)
            {
                return Row(Daily, ChooseDaily, DailyRowName);
            }

            Button row = Shell(DailyRowName, null);
            row.Add(Cell(PuzzleWords.Daily, NumberWidth + KindWidth, TextRole.Label, ChromeTheme.Palette.Gold));
            row.Add(Line(_making != null || DailyProblem == null ? PuzzleWords.Making : DailyProblem, ChromeTheme.Palette.TextMuted));
            row.SetEnabled(false);

            return row;
        }

        private Button Row(PuzzleEntry entry, Action pressed, string name)
        {
            Button row = Shell(name, pressed);
            Puzzle puzzle = entry.Puzzle;

            string number = puzzle == null ? "?"
                : entry.IsDaily ? PuzzleWords.Daily
                : puzzle.Id.ToString("00", CultureInfo.InvariantCulture);

            row.Add(Cell(number, entry.IsDaily ? NumberWidth + KindWidth : NumberWidth, entry.IsDaily ? TextRole.Label : TextRole.Heading, ChromeTheme.Palette.Gold));

            if (!entry.IsDaily)
            {
                row.Add(Cell(puzzle == null ? string.Empty : PuzzleWords.KindName(puzzle.Kind), KindWidth, TextRole.Label, ChromeTheme.Palette.Text));
            }

            var middle = new VisualElement { name = "Middle", pickingMode = PickingMode.Ignore };
            middle.style.flexGrow = 1f;
            middle.style.flexShrink = 1f;
            middle.style.minWidth = 0f;
            row.Add(middle);

            if (puzzle != null)
            {
                string title = entry.IsDaily ? PuzzleWords.KindName(puzzle.Kind) + "  ·  " + PuzzleWords.DayOf(puzzle) : PuzzleWords.Label(puzzle);
                Label label = ChromeTheme.Label(title, TextRole.Label, "Label");
                label.style.unityTextAlign = TextAnchor.MiddleLeft;
                middle.Add(label);
            }

            middle.Add(Line(entry.Problem ?? PuzzleWords.Goal(puzzle.Kind), entry.Problem == null ? ChromeTheme.Palette.TextMuted : ChromeTheme.Palette.Danger));

            Label standing = Cell(StandingOf(entry), StandingWidth, TextRole.Small, StandingInk(entry));
            standing.name = "Standing";
            standing.style.unityTextAlign = TextAnchor.MiddleRight;
            standing.style.whiteSpace = WhiteSpace.Normal;
            row.Add(standing);

            row.SetEnabled(entry.IsPlayable);

            return row;
        }

        public static string StandingOf(PuzzleEntry entry)
        {
            if (!entry.IsPlayable)
            {
                return string.Empty;
            }

            if (entry.BestProblem != null)
            {
                return entry.BestProblem;
            }

            return entry.Best == null
                ? PuzzleWords.NotTried
                : PuzzleWords.Best(entry.Puzzle, entry.Best.Standing, entry.Best.Score);
        }

        private static Color StandingInk(PuzzleEntry entry) =>
            entry.Best == null ? ChromeTheme.Palette.TextDim
            : entry.Best.Standing >= PuzzleStanding.Par ? ChromeTheme.Palette.Gold
            : entry.Best.Standing == PuzzleStanding.Bronze ? ChromeTheme.Palette.Capstone
            : ChromeTheme.Palette.Mine;

        private static Button Shell(string name, Action pressed)
        {
            Button row = ChromeTheme.Button(name, string.Empty, pressed ?? (() => { }), ButtonRole.Secondary, -1f, ChromeTheme.Size.ButtonHeightLarge + ChromeTheme.Space.L);
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.FlexStart;
            row.style.marginBottom = ChromeTheme.Space.S;
            row.style.flexShrink = 0f;
            ChromeTheme.Pad(row, ChromeTheme.Space.S, ChromeTheme.Space.L);

            return row;
        }

        private static Label Cell(string text, float width, TextRole role, Color ink)
        {
            Label cell = ChromeTheme.Label(text, role, "Cell");
            cell.style.width = width;
            cell.style.flexShrink = 0f;
            cell.style.color = ink;
            cell.style.unityTextAlign = TextAnchor.MiddleLeft;

            return cell;
        }

        private static Label Line(string text, Color ink)
        {
            Label line = ChromeTheme.Label(text, TextRole.Small, "Goal");
            line.style.color = ink;
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.unityTextAlign = TextAnchor.MiddleLeft;

            return line;
        }

        private void Assemble(UIDocument document)
        {
            _panel = RuntimePanel.Settings("Puzzle list panel", PanelSortingOrder);

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            _screen = RuntimePanel.Backdrop("PuzzleScreen");
            _screen.style.display = DisplayStyle.None;
            document.rootVisualElement.Add(_screen);

            VisualElement sheet = ChromeTheme.Panel("PuzzleSheet");
            sheet.style.width = SheetWidth;
            sheet.style.maxHeight = Length.Percent(92f);
            sheet.style.alignItems = Align.Stretch;
            ChromeTheme.Pad(sheet, ChromeTheme.Space.XL, ChromeTheme.Space.XXL);
            _screen.Add(sheet);

            TitleText = ChromeTheme.Label(ChromeTheme.Caps(PuzzleWords.ListTitle), TextRole.Title, "Title");
            TitleText.style.unityTextAlign = TextAnchor.MiddleCenter;
            TitleText.style.flexShrink = 0f;
            sheet.Add(TitleText);

            Status = ChromeTheme.Label(string.Empty, TextRole.Small, "Status");
            Status.style.color = ChromeTheme.Palette.TextMuted;
            Status.style.unityTextAlign = TextAnchor.MiddleCenter;
            Status.style.whiteSpace = WhiteSpace.Normal;
            Status.style.marginTop = ChromeTheme.Space.XS;
            Status.style.marginBottom = ChromeTheme.Space.L;
            Status.style.flexShrink = 0f;
            sheet.Add(Status);

            _list = new ScrollView(ScrollViewMode.Vertical) { name = "PuzzleRows" };
            _list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _list.style.flexShrink = 1f;
            sheet.Add(_list);

            BackButton = ChromeTheme.Button("Back", PuzzleWords.Back, Close, ButtonRole.Secondary, ChromeTheme.Size.Menu * 0.5f);
            BackButton.style.alignSelf = Align.Center;
            BackButton.style.marginTop = ChromeTheme.Space.L;
            BackButton.style.flexShrink = 0f;
            sheet.Add(BackButton);

            sheet.Add(Unsigned.Quiet(PuzzleWords.Words()));

            Redraw();
        }
    }
}
