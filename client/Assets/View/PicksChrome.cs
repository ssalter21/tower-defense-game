using System;
using System.Collections.Generic;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class PicksChrome : MonoBehaviour
    {
        public const float ColumnWidth = 300f;

        public const float ForecastWidth = 400f;

        public const string HideOffer = "Hide";

        public const string ShowOffer = "Show";

        private readonly List<VisualElement> _cards = new List<VisualElement>();

        private readonly List<Label> _badges = new List<Label>();

        private RunLoop _loop;

        private VisualElement _column;

        private VisualElement _badgeRow;

        private VisualElement _cardList;

        private VisualElement _forecastColumn;

        private VisualElement _lines;

        private Label _offerHint;

        private ComposedRound _shown;

        private int _shownVersion = -1;

        private string _shownHeld;

        private RoundForecast _shownForecast;

        private bool _collapsed;

        public VisualElement Strip { get; private set; }

        public Label HeldCaption { get; private set; }

        public Label HoverLine { get; private set; }

        public Label NextHint { get; private set; }

        public Button ForecastButton { get; private set; }

        public VisualElement Offer { get; private set; }

        public Label OfferTitle { get; private set; }

        public Button TakeNoneButton { get; private set; }

        public Button Collapse { get; private set; }

        public VisualElement Confirm { get; private set; }

        public VisualElement ForecastPanel { get; private set; }

        public Label ForecastTitle { get; private set; }

        public Label ForecastBasis { get; private set; }

        public Label ForecastChanged { get; private set; }

        public IReadOnlyList<VisualElement> Cards => _cards;

        public IReadOnlyList<Label> Badges => _badges;

        public IReadOnlyList<string> ForecastRows { get; private set; } = Array.Empty<string>();

        public Label ForecastHealth { get; private set; }

        public Label ForecastDealt { get; private set; }

        private static VisualElement TableRow(string name, string theirs, string yours, TextRole role, Color ink)
        {
            var row = new VisualElement { name = "ForecastRow", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = ChromeTheme.Space.XS / 2f;

            Label first = ChromeTheme.Label(name, role, "Who");
            first.style.width = Length.Percent(34f);
            first.style.color = ink;
            row.Add(first);

            Label second = ChromeTheme.Label(role == TextRole.Caption ? ChromeTheme.Caps(theirs) : theirs, role, "Theirs");
            second.style.width = Length.Percent(33f);
            second.style.color = ink;
            second.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(second);

            Label third = ChromeTheme.Label(role == TextRole.Caption ? ChromeTheme.Caps(yours) : yours, role, "Yours");
            third.style.width = Length.Percent(33f);
            third.style.color = ink;
            third.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(third);

            return row;
        }

        public static PicksChrome Build(RunHeader header, RunLoop loop)
        {
            if (header == null) throw new ArgumentNullException(nameof(header));
            if (loop == null) throw new ArgumentNullException(nameof(loop));

            var host = new GameObject("PicksChrome");
            host.transform.SetParent(header.transform, worldPositionStays: false);

            var chrome = host.AddComponent<PicksChrome>();
            chrome.Assemble(header.Document.rootVisualElement, loop);

            return chrome;
        }

        public void Choose(int modifierId)
        {
            ComposedRound round = Composing;

            if (round == null || round.PickLocked)
            {
                return;
            }

            round.Pick(modifierId);
            SoundDirector.Play(Sound.Click);
            Follow();
        }

        public void TakeNone()
        {
            ComposedRound round = Composing;

            if (round == null || round.PickLocked)
            {
                return;
            }

            round.TakeNone();
            _collapsed = true;
            Follow();
        }

        public void ToggleOffer()
        {
            _collapsed = !_collapsed;
            Follow();
        }

        public void AskForecast()
        {
            if (!_loop.CanForecast)
            {
                ReopenForecast();

                return;
            }

            Confirm.style.display = DisplayStyle.Flex;
            ForecastPanel.style.display = DisplayStyle.None;
        }

        public void ConfirmForecast()
        {
            Confirm.style.display = DisplayStyle.None;

            if (!_loop.CanForecast)
            {
                return;
            }

            _loop.Forecast();
            Follow();
        }

        public void CancelForecast() => Confirm.style.display = DisplayStyle.None;

        public void CloseForecast() => ForecastPanel.style.display = DisplayStyle.None;

        private void ReopenForecast()
        {
            if (_shownForecast != null)
            {
                ForecastPanel.style.display = DisplayStyle.Flex;
            }
        }

        private ComposedRound Composing => _loop.Mode == RunMode.Building ? _loop.Composing : null;

        private void Update() => Follow();

        public void Follow()
        {
            ComposedRound round = Composing;
            bool building = round != null;

            _column.style.display = building ? DisplayStyle.Flex : DisplayStyle.None;
            _forecastColumn.style.display = building ? DisplayStyle.Flex : DisplayStyle.None;

            if (!building)
            {
                _shown = null;
                _collapsed = false;
                Confirm.style.display = DisplayStyle.None;

                return;
            }

            if (round != _shown)
            {
                _shown = round;
                _shownVersion = -1;
                _collapsed = false;
                _shownForecast = null;
                ForecastPanel.style.display = DisplayStyle.None;
                Confirm.style.display = DisplayStyle.None;
            }

            FollowHeld(round);
            FollowForecast(round);

            if (round.Version != _shownVersion)
            {
                _shownVersion = round.Version;
                FollowOffer(round);
            }

            Offer.style.display = round.HasOffer ? DisplayStyle.Flex : DisplayStyle.None;
            _cardList.style.display = _collapsed ? DisplayStyle.None : DisplayStyle.Flex;
            _offerHint.style.display = _collapsed ? DisplayStyle.None : DisplayStyle.Flex;
            TakeNoneButton.style.display = _collapsed || round.PickLocked ? DisplayStyle.None : DisplayStyle.Flex;
            Collapse.text = _collapsed ? ShowOffer : HideOffer;
        }

        private void FollowHeld(ComposedRound round)
        {
            IReadOnlyList<int> picks = round.PicksInForce;
            string key = string.Join(",", picks) + "/" + round.Picked;

            if (key != _shownHeld)
            {
                _shownHeld = key;
                _badgeRow.Clear();
                _badges.Clear();

                foreach (int id in picks)
                {
                    Modifier modifier = round.Modifiers.ById(id);
                    Label badge = ChromeTheme.Badge(
                        ModifierWords.Name(modifier),
                        id == round.Picked ? ChromeTheme.Palette.Pick : ChromeTheme.Palette.PickDeep,
                        id == round.Picked ? ChromeTheme.Palette.GoldInk : ChromeTheme.Palette.Text,
                        "Pick");
                    badge.pickingMode = PickingMode.Position;
                    badge.style.marginRight = ChromeTheme.Space.XS;
                    badge.style.marginBottom = ChromeTheme.Space.XS;
                    string line = ModifierWords.Line(modifier, round.Modifiers, round.Rules);
                    badge.RegisterCallback<PointerEnterEvent>(_ => HoverLine.text = line);
                    badge.RegisterCallback<PointerLeaveEvent>(_ => HoverLine.text = string.Empty);
                    _badgeRow.Add(badge);
                    _badges.Add(badge);
                }

                HoverLine.text = string.Empty;
            }

            HeldCaption.text = ChromeTheme.Caps(picks.Count == 0 ? "No picks yet" : ModifierWords.HeldTitle);
            NextHint.text = round.HasOffer ? string.Empty : ModifierWords.NextOffer(round.Wave);
            NextHint.style.display = NextHint.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            HoverLine.style.display = HoverLine.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void FollowForecast(ComposedRound round)
        {
            bool ever = _loop.ForecastsHeld > 0;

            ForecastButton.style.display = ever ? DisplayStyle.Flex : DisplayStyle.None;
            bool closedThisWave = _shownForecast != null && ForecastPanel.style.display == DisplayStyle.None;
            ForecastButton.text = _loop.CanForecast ? ForecastWords.Button : closedThisWave ? ForecastWords.ShowAgain : ForecastWords.Used;
            ForecastButton.SetEnabled(_loop.CanForecast || closedThisWave);

            RoundForecast forecast = _loop.LastForecast;

            if (forecast != null && forecast != _shownForecast)
            {
                _shownForecast = forecast;
                ShowForecast(forecast);
            }

            if (forecast == null && _shownForecast != null)
            {
                _shownForecast = null;
                CloseForecast();
            }

            ForecastChanged.style.display = _shownForecast != null && _loop.ForecastIsStale
                ? DisplayStyle.Flex
                : DisplayStyle.None;
        }

        private void ShowForecast(RoundForecast forecast)
        {
            ForecastTitle.text = ForecastWords.Title(forecast.Round);
            ForecastBasis.text = _loop.ForecastAgainstLastRound ? ForecastWords.AgainstLastWave : ForecastWords.AgainstTheField;
            _lines.Clear();
            _lines.Add(TableRow(string.Empty, ForecastWords.TheirWave, ForecastWords.YourWave, TextRole.Caption, ChromeTheme.Palette.TextMuted));
            _lines.Add(TableRow(string.Empty, ForecastWords.Columns, ForecastWords.Columns, TextRole.Small, ChromeTheme.Palette.TextDim));

            var rows = new List<string>();

            for (int index = 0; index < forecast.Pairings.Count; index++)
            {
                PairingForecast pairing = forecast.Pairings[index];
                string name = ForecastWords.NameAt(_loop.ForecastNames, index);
                string theirs = ForecastWords.Cell(pairing.TheirLeaked, pairing.LeakCostTaken);
                string yours = ForecastWords.Cell(pairing.YourLeaked, pairing.LeakCostDealt);
                _lines.Add(TableRow(name, theirs, yours, TextRole.Small, ChromeTheme.Palette.Text));
                rows.Add(name + " " + theirs + " " + yours);
            }

            ForecastRows = rows;
            ForecastHealth.text = ForecastWords.HealthTotal(forecast.Outcome, forecast.Pairings.Count);
            ForecastDealt.text = ForecastWords.DealtTotal(forecast.Outcome, forecast.Pairings.Count);

            ForecastPanel.style.display = DisplayStyle.Flex;
        }

        private void FollowOffer(ComposedRound round)
        {
            _cardList.Clear();
            _cards.Clear();

            foreach (Modifier modifier in round.Offer)
            {
                VisualElement card = Card(round, modifier);
                _cardList.Add(card);
                _cards.Add(card);
            }

            OfferTitle.text = round.PickLocked
                ? ModifierWords.OfferTitle + " (fixed by your forecast)"
                : round.Picked == 0 && round.Declined ? ModifierWords.TookNone : ModifierWords.OfferTitle;
        }

        private VisualElement Card(ComposedRound round, Modifier modifier)
        {
            bool chosen = round.Picked == modifier.Id;
            var card = new VisualElement { name = "Card" };
            card.style.marginTop = ChromeTheme.Space.S;
            card.style.backgroundColor = chosen ? ChromeTheme.Palette.PickDeep : ChromeTheme.Palette.Control;
            ChromeTheme.Rounded(card, ChromeTheme.Radius.M);
            ChromeTheme.Pad(card, ChromeTheme.Space.M, ChromeTheme.Space.L);
            ChromeTheme.Outline(card, chosen ? ChromeTheme.Palette.Pick : ChromeTheme.Palette.TrimQuiet, chosen ? ChromeTheme.Border.Strong : ChromeTheme.Border.Hairline);

            var head = new VisualElement { name = "Head", pickingMode = PickingMode.Ignore };
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            card.Add(head);

            Label name = ChromeTheme.Label(ModifierWords.Name(modifier), TextRole.Label, "Name");
            name.pickingMode = PickingMode.Ignore;
            name.style.flexGrow = 1f;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            head.Add(name);

            Label helps = ChromeTheme.Badge(
                ChromeTheme.Caps(chosen ? ModifierWords.Chosen : ModifierWords.Helps(modifier)),
                chosen ? ChromeTheme.Palette.Pick : ChromeTheme.Palette.Raised,
                chosen ? ChromeTheme.Palette.GoldInk : ChromeTheme.Palette.TextMuted,
                "Helps");
            helps.pickingMode = PickingMode.Ignore;
            head.Add(helps);

            Label line = ChromeTheme.Label(ModifierWords.Line(modifier, round.Modifiers, round.Rules), TextRole.Body, "Line");
            line.pickingMode = PickingMode.Ignore;
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.marginTop = ChromeTheme.Space.XS;
            card.Add(line);

            if (!round.PickLocked)
            {
                int id = modifier.Id;
                card.RegisterCallback<ClickEvent>(_ => Choose(id));
                card.RegisterCallback<PointerEnterEvent>(_ => card.style.backgroundColor = chosen ? ChromeTheme.Palette.PickDeep : ChromeTheme.Palette.ControlHover);
                card.RegisterCallback<PointerLeaveEvent>(_ => card.style.backgroundColor = chosen ? ChromeTheme.Palette.PickDeep : ChromeTheme.Palette.Control);
            }

            return card;
        }

        private Label Total(string name)
        {
            Label total = ChromeTheme.Label(string.Empty, TextRole.Body, name);
            total.style.color = ChromeTheme.Palette.Gold;
            total.style.unityFontStyleAndWeight = FontStyle.Bold;
            total.style.whiteSpace = WhiteSpace.Normal;
            total.style.marginTop = ChromeTheme.Space.S;
            ForecastPanel.Add(total);

            return total;
        }

        private void Assemble(VisualElement root, RunLoop loop)
        {
            _loop = loop;

            _column = new VisualElement { name = "PicksColumn", pickingMode = PickingMode.Ignore };
            _column.style.position = Position.Absolute;
            _column.style.left = ChromeTheme.Size.Inset;
            _column.style.top = RunHeader.BarHeight;
            _column.style.width = ColumnWidth;
            root.Add(_column);

            Strip = ChromeTheme.Panel("PicksStrip", ChromeTheme.Radius.M);
            Strip.pickingMode = PickingMode.Position;
            ChromeTheme.Pad(Strip, ChromeTheme.Space.S, ChromeTheme.Space.M);
            _column.Add(Strip);

            var top = new VisualElement { name = "Top", pickingMode = PickingMode.Ignore };
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            Strip.Add(top);

            HeldCaption = ChromeTheme.Label(string.Empty, TextRole.Caption, "Held");
            HeldCaption.style.flexGrow = 1f;
            HeldCaption.style.letterSpacing = ChromeTheme.Type.CaptionTracking;
            top.Add(HeldCaption);

            ForecastButton = ChromeTheme.Button("Forecast", ForecastWords.Button, AskForecast, ButtonRole.Secondary, -1f, ChromeTheme.Size.ButtonHeightSmall);
            ForecastButton.style.paddingLeft = ChromeTheme.Space.M;
            ForecastButton.style.paddingRight = ChromeTheme.Space.M;
            top.Add(ForecastButton);

            _badgeRow = new VisualElement { name = "Badges", pickingMode = PickingMode.Ignore };
            _badgeRow.style.flexDirection = FlexDirection.Row;
            _badgeRow.style.flexWrap = Wrap.Wrap;
            _badgeRow.style.marginTop = ChromeTheme.Space.XS;
            Strip.Add(_badgeRow);

            HoverLine = ChromeTheme.Label(string.Empty, TextRole.Small, "HoverLine");
            HoverLine.style.whiteSpace = WhiteSpace.Normal;
            HoverLine.style.color = ChromeTheme.Palette.Pick;
            Strip.Add(HoverLine);

            NextHint = ChromeTheme.Label(string.Empty, TextRole.Small, "NextChoice");
            NextHint.style.color = ChromeTheme.Palette.TextMuted;
            Strip.Add(NextHint);

            Offer = ChromeTheme.Panel("Offer", ChromeTheme.Radius.M);
            Offer.pickingMode = PickingMode.Position;
            Offer.style.marginTop = ChromeTheme.Space.S;
            ChromeTheme.Pad(Offer, ChromeTheme.Space.M, ChromeTheme.Space.L);
            ChromeTheme.Outline(Offer, ChromeTheme.Palette.Pick, ChromeTheme.Border.Strong);
            _column.Add(Offer);

            var offerHead = new VisualElement { name = "OfferHead", pickingMode = PickingMode.Ignore };
            offerHead.style.flexDirection = FlexDirection.Row;
            offerHead.style.alignItems = Align.Center;
            Offer.Add(offerHead);

            OfferTitle = ChromeTheme.Label(ModifierWords.OfferTitle, TextRole.Label, "OfferTitle");
            OfferTitle.style.color = ChromeTheme.Palette.Pick;
            OfferTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            OfferTitle.style.whiteSpace = WhiteSpace.Normal;
            OfferTitle.style.flexGrow = 1f;
            OfferTitle.style.flexShrink = 1f;
            offerHead.Add(OfferTitle);

            Collapse = ChromeTheme.Button("Collapse", HideOffer, ToggleOffer, ButtonRole.Quiet, -1f, ChromeTheme.Size.ButtonHeightSmall);
            Collapse.style.paddingLeft = ChromeTheme.Space.M;
            Collapse.style.paddingRight = ChromeTheme.Space.M;
            offerHead.Add(Collapse);

            _cardList = new VisualElement { name = "Cards", pickingMode = PickingMode.Ignore };
            Offer.Add(_cardList);

            _offerHint = ChromeTheme.Label(ModifierWords.OfferLine, TextRole.Small, "OfferLine");
            _offerHint.style.whiteSpace = WhiteSpace.Normal;
            _offerHint.style.color = ChromeTheme.Palette.TextMuted;
            _offerHint.style.marginTop = ChromeTheme.Space.S;
            Offer.Add(_offerHint);

            TakeNoneButton = ChromeTheme.Button("TakeNone", ModifierWords.TakeNone, TakeNone, ButtonRole.Quiet, -1f, ChromeTheme.Size.ButtonHeightSmall);
            TakeNoneButton.style.alignSelf = Align.FlexEnd;
            TakeNoneButton.style.marginTop = ChromeTheme.Space.XS;
            Offer.Add(TakeNoneButton);

            Offer.Add(Unsigned.Quiet(ModifierWords.OfferTitle + ", the names and lines"));

            _forecastColumn = new VisualElement { name = "ForecastColumn", pickingMode = PickingMode.Ignore };
            _forecastColumn.style.position = Position.Absolute;
            _forecastColumn.style.right = ChromeTheme.Size.Inset;
            _forecastColumn.style.top = RunHeader.BarHeight;
            _forecastColumn.style.width = ForecastWidth;
            root.Add(_forecastColumn);

            Confirm = ChromeTheme.Panel("ForecastConfirm", ChromeTheme.Radius.M);
            Confirm.pickingMode = PickingMode.Position;
            ChromeTheme.Pad(Confirm, ChromeTheme.Space.L, ChromeTheme.Space.XL);
            ChromeTheme.Outline(Confirm, ChromeTheme.Palette.Gold, ChromeTheme.Border.Strong);
            Confirm.style.display = DisplayStyle.None;
            _forecastColumn.Add(Confirm);

            Confirm.Add(ChromeTheme.Label(ForecastWords.ConfirmTitle, TextRole.Heading, "ConfirmTitle"));

            Label confirmLine = ChromeTheme.Label(ForecastWords.ConfirmLine, TextRole.Body, "ConfirmLine");
            confirmLine.style.whiteSpace = WhiteSpace.Normal;
            confirmLine.style.marginTop = ChromeTheme.Space.S;
            Confirm.Add(confirmLine);

            var answers = new VisualElement { name = "Answers", pickingMode = PickingMode.Ignore };
            answers.style.flexDirection = FlexDirection.Row;
            answers.style.justifyContent = Justify.FlexEnd;
            answers.style.marginTop = ChromeTheme.Space.L;
            Confirm.Add(answers);

            Button no = ChromeTheme.Button("NotNow", ForecastWords.NotNow, CancelForecast, ButtonRole.Quiet, -1f, ChromeTheme.Size.ButtonHeightSmall);
            no.style.marginRight = ChromeTheme.Space.S;
            answers.Add(no);
            answers.Add(ChromeTheme.Button("UseIt", ForecastWords.UseIt, ConfirmForecast, ButtonRole.Primary, -1f, ChromeTheme.Size.ButtonHeightSmall));

            ForecastPanel = ChromeTheme.Panel("ForecastPanel", ChromeTheme.Radius.M);
            ForecastPanel.pickingMode = PickingMode.Position;
            ChromeTheme.Pad(ForecastPanel, ChromeTheme.Space.L, ChromeTheme.Space.XL);
            ChromeTheme.Outline(ForecastPanel, ChromeTheme.Palette.Gold, ChromeTheme.Border.Strong);
            ForecastPanel.style.display = DisplayStyle.None;
            _forecastColumn.Add(ForecastPanel);

            var forecastHead = new VisualElement { name = "ForecastHead", pickingMode = PickingMode.Ignore };
            forecastHead.style.flexDirection = FlexDirection.Row;
            forecastHead.style.alignItems = Align.Center;
            ForecastPanel.Add(forecastHead);

            ForecastTitle = ChromeTheme.Label(string.Empty, TextRole.Heading, "ForecastTitle");
            ForecastTitle.style.flexGrow = 1f;
            forecastHead.Add(ForecastTitle);

            Button close = ChromeTheme.Button("CloseForecast", ForecastWords.Close, CloseForecast, ButtonRole.Quiet, -1f, ChromeTheme.Size.ButtonHeightSmall);
            close.style.paddingLeft = ChromeTheme.Space.M;
            close.style.paddingRight = ChromeTheme.Space.M;
            forecastHead.Add(close);

            ForecastBasis = ChromeTheme.Label(string.Empty, TextRole.Small, "Basis");
            ForecastBasis.style.whiteSpace = WhiteSpace.Normal;
            ForecastBasis.style.color = ChromeTheme.Palette.TextMuted;
            ForecastBasis.style.marginTop = ChromeTheme.Space.XS;
            ForecastPanel.Add(ForecastBasis);

            ForecastChanged = ChromeTheme.Label(ForecastWords.Changed, TextRole.Small, "Changed");
            ForecastChanged.style.whiteSpace = WhiteSpace.Normal;
            ForecastChanged.style.color = ChromeTheme.Palette.Danger;
            ForecastChanged.style.marginTop = ChromeTheme.Space.XS;
            ForecastChanged.style.display = DisplayStyle.None;
            ForecastPanel.Add(ForecastChanged);

            _lines = new VisualElement { name = "Lines", pickingMode = PickingMode.Ignore };
            _lines.style.marginTop = ChromeTheme.Space.S;
            ForecastPanel.Add(_lines);

            ForecastHealth = Total("Health");
            ForecastDealt = Total("Dealt");

            ForecastPanel.Add(Unsigned.Quiet(ForecastWords.Button + ", its panel and its lines"));

            Follow();
        }
    }
}
