using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    /// <summary>
    /// The one bar that is up in every mode: which wave this is, how much
    /// health is left, how much gold there is, how many capstone tokens, and
    /// the one button that moves the run on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Four fields, and it is the same four in both modes.</b> The header
    /// is anchored to the top of the screen and the playback controls are along
    /// the bottom, so entering and leaving watch mode adds and removes chrome
    /// <i>beneath</i> this bar and never moves it.
    /// </para>
    /// <para>
    /// <b>No forecast, in any mode.</b> Every number here is something the run
    /// has already settled or something the composed phase already costs.
    /// See ADR-0051.
    /// </para>
    /// <para>
    /// <b>It draws and it does not decide.</b> The wording of the button, what
    /// pressing it does and whether the run is over are all
    /// <see cref="RunLoop"/>'s; this asks it on every frame and lays out what
    /// comes back.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class RunHeader : MonoBehaviour
    {
        private const int PanelSortingOrder = 3;

        public const float BarHeight = ChromeTheme.Size.Inset * 2f + ChromeTheme.Size.Hud;

        private const float ActionWidth = 220f;

        private const float HealthWidth = 200f;

        private const string Paragraph = "\n\n";

        private RunLoop _loop;

        private PanelSettings _panel;

        private VisualElement _ending;

        private VisualElement _endingSheet;

        private VisualElement _healthFill;

        private VisualElement _healthGroup;

        public const float LeakPulseScale = 0.15f;

        public float HealthPulse { get; private set; }

        private VisualElement _goldGroup;

        private ChromeIcon _goldIcon;

        private CountUp _goldCount;

        private CountUp _healthCount;

        private ComposedRound _watched;

        private int _refusals;

        private int _lastGold = int.MinValue;

        private int _lastGranted = int.MinValue;

        private IVisualElementScheduledItem _held;

        private ChromeIcon _star;

        public const string CelebrationTitle = "A new capstone!";

        public const string CelebrationLine = "Set it on a tower to raise it to the top of its line.";

        public const float CelebrationSeconds = 3f;

        private const float CelebrationStar = 72f;

        public VisualElement Celebration { get; private set; }

        public bool IsCelebrating { get; private set; }

        public Label Wave { get; private set; }

        public Label Health { get; private set; }

        public Label Gold { get; private set; }

        public Label Tokens { get; private set; }

        public Button Action { get; private set; }

        public Label Goal { get; private set; }

        public const float GoalWidth = 1000f;

        public Label Ending { get; private set; }

        public Label EndingDetail { get; private set; }

        public Button EndingAction { get; private set; }

        public UIDocument Document { get; private set; }

        public static RunHeader Build(Transform parent, RunLoop loop)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (loop == null) throw new ArgumentNullException(nameof(loop));

            var host = new GameObject("RunHeader");
            host.transform.SetParent(parent, worldPositionStays: false);

            var header = host.AddComponent<RunHeader>();
            header.Assemble(host.AddComponent<UIDocument>(), loop);

            return header;
        }

        /// <summary>
        /// Puts the bar back in step with the run. Called every frame, and by
        /// the loop the moment a mode changes so that the bar never shows the
        /// mode it was in for one frame after leaving it.
        /// </summary>
        public void Follow()
        {
            Wave.text = _loop.Puzzle != null
                ? PuzzleWords.Title(_loop.Puzzle.Puzzle)
                : "Wave "
                    + Number(_loop.Wave)
                    + " of "
                    + Number(_loop.Run.Waves);

            if (Goal != null)
            {
                Goal.style.display = _loop.Mode == RunMode.Building ? DisplayStyle.Flex : DisplayStyle.None;
            }

            int health = _loop.HealthOnScreen;
            int pool = _loop.Run.Outcome.HealthPoolGold;

            _healthCount.Set(health, ChromeTheme.Palette.Text);
            _healthFill.style.width = Length.Percent(pool > 0 ? 100f * Mathf.Clamp01((float)health / pool) : 0f);
            FollowPulse(_loop.LeakPulse);

            FollowGold();
            FollowGrants();

            Tokens.text = RosterNames.CapstoneTokens(
                _loop.CapstoneTokensHeld, _loop.CapstoneTokensSpent, _loop.CapstoneTokensToCome);

            string label = _loop.ActionLabel;

            string ending = _loop.EndingText;
            bool ended = ending.Length > 0;
            int split = ending.IndexOf(Paragraph, StringComparison.Ordinal);

            Action.text = label;
            Action.style.display = label.Length == 0 || ended ? DisplayStyle.None : DisplayStyle.Flex;

            Ending.text = split < 0 ? ending : ending.Substring(0, split);
            EndingDetail.text = split < 0 ? string.Empty : ending.Substring(split + Paragraph.Length);
            EndingDetail.style.display = EndingDetail.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            EndingAction.text = label;
            EndingAction.style.display = label.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;

            if (ended != (_ending.style.display == DisplayStyle.Flex))
            {
                ChromeMotion.Show(_ending, ended, 0f);

                if (ended)
                {
                    _endingSheet.style.display = DisplayStyle.None;
                    ChromeMotion.Show(_endingSheet, true);
                }
            }
        }

        private void FollowPulse(float pulse)
        {
            HealthPulse = pulse;
            _healthFill.style.backgroundColor = Color.Lerp(ChromeTheme.Palette.Health, ChromeTheme.Palette.Text, pulse * 0.7f);

            float scale = 1f + (LeakPulseScale * pulse);
            _healthGroup.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private void FollowGold()
        {
            int gold = _loop.Gold;
            bool spent = _lastGold != int.MinValue && gold < _lastGold && _loop.Mode == RunMode.Building;

            _goldCount.Set(gold, ChromeTheme.Palette.Gold);

            if (spent)
            {
                ChromeMotion.Pulse(_goldGroup, ChromeTheme.Motion.HoverScale);
            }

            _lastGold = gold;

            ComposedRound composing = _loop.Mode == RunMode.Building ? _loop.Composing : null;
            int refusals = composing?.Refusals ?? 0;

            if (composing != null && composing == _watched && refusals > _refusals)
            {
                Refused();
            }

            _watched = composing;
            _refusals = refusals;
        }

        private void FollowGrants()
        {
            int granted = _loop.CapstoneTokensGranted;

            if (_lastGranted != int.MinValue && granted > _lastGranted)
            {
                Celebrate();
            }

            _lastGranted = granted;
        }

        public void Celebrate()
        {
            _held?.Pause();
            IsCelebrating = true;
            ChromeMotion.Show(Celebration, true, ChromeTheme.Motion.Rise * 2f);
            ChromeMotion.Pulse(_star, 1.3f);
            SoundDirector.Play(Sound.Capstone);

            _held = Celebration.schedule.Execute(DismissCelebration);
            _held.ExecuteLater((long)(CelebrationSeconds * 1000f));
        }

        public void DismissCelebration()
        {
            _held?.Pause();
            _held = null;

            if (!IsCelebrating)
            {
                return;
            }

            IsCelebrating = false;
            ChromeMotion.Show(Celebration, false, ChromeTheme.Motion.Rise * 2f);
        }

        private VisualElement CelebrationPanel()
        {
            var overlay = new VisualElement { name = "CelebrationOverlay", pickingMode = PickingMode.Ignore };
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0f;
            overlay.style.right = 0f;
            overlay.style.top = BarHeight + ChromeTheme.Space.XXL;
            overlay.style.alignItems = Align.Center;

            VisualElement panel = ChromeTheme.Panel("Celebration");
            panel.pickingMode = PickingMode.Position;
            panel.style.alignItems = Align.Center;
            panel.style.width = ChromeTheme.Size.MenuSheet;
            ChromeTheme.Pad(panel, ChromeTheme.Space.XL, ChromeTheme.Space.XXL);
            ChromeTheme.Outline(panel, ChromeTheme.Palette.Capstone, ChromeTheme.Border.Strong);
            ChromeTheme.DropShadow(panel, ChromeTheme.Radius.L);
            panel.style.display = DisplayStyle.None;
            overlay.Add(panel);

            _star = ChromeIcons.Of(IconKind.Capstone, CelebrationStar, ChromeTheme.Palette.Capstone);
            _star.style.marginBottom = ChromeTheme.Space.M;
            panel.Add(_star);

            Label title = ChromeTheme.Label(CelebrationTitle, TextRole.Title, "CelebrationTitle");
            title.style.color = ChromeTheme.Palette.Capstone;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            panel.Add(title);

            Label line = ChromeTheme.Label(CelebrationLine, TextRole.Body, "CelebrationLine");
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.marginTop = ChromeTheme.Space.S;
            panel.Add(line);

            panel.Add(Unsigned.Quiet(CelebrationTitle + ", " + CelebrationLine));

            panel.RegisterCallback<PointerDownEvent>(pointer =>
            {
                DismissCelebration();
                pointer.StopPropagation();
            });

            Celebration = panel;

            return overlay;
        }

        private void Refused()
        {
            SoundDirector.Play(Sound.Refusal);
            ChromeMotion.Pulse(_goldGroup);

            _goldCount.Flash(ChromeTheme.Palette.Danger, ChromeTheme.Palette.Gold);

            _goldIcon.Tint = ChromeTheme.Palette.Danger;
            _goldIcon.schedule.Execute(() => _goldIcon.Tint = ChromeTheme.Palette.Gold)
                .ExecuteLater((long)(ChromeMotion.Seconds(ChromeTheme.Motion.Flash) * 1000f));
        }

        public bool Covers(Vector2 screenPoint) => RuntimePanel.Covers(Document, screenPoint);

        private void Update() => Follow();

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private void Assemble(UIDocument document, RunLoop loop)
        {
            _loop = loop;
            _panel = RuntimePanel.Settings("Header panel", PanelSortingOrder);

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            VisualElement bar = Bar();
            document.rootVisualElement.Add(bar);

            VisualElement start = Side("Start");
            bar.Add(start);
            start.Add(WaveChip());

            bar.Add(Stats());

            VisualElement end = Side("End");
            end.style.justifyContent = Justify.FlexEnd;
            bar.Add(end);

            var spacer = new VisualElement { name = "Spacer", pickingMode = PickingMode.Ignore };
            spacer.style.flexGrow = 1f;
            spacer.style.minWidth = ChromeTheme.Space.M;
            end.Add(spacer);

            Action = ChromeTheme.Button("Action", string.Empty, loop.Press, ButtonRole.Primary, ActionWidth, ChromeTheme.Size.Hud);
            ChromeTheme.Text(Action, TextRole.Heading);
            Action.style.color = ChromeTheme.Palette.GoldInk;
            ChromeTheme.DropShadow(Action, ChromeTheme.Radius.M);
            end.Add(Action);

            _ending = EndingPanel();
            document.rootVisualElement.Insert(0, _ending);
            _endingSheet = EndingSheet(loop);
            _ending.Add(_endingSheet);

            document.rootVisualElement.Add(CelebrationPanel());

            if (loop.Puzzle != null)
            {
                document.rootVisualElement.Add(GoalBanner(loop.Puzzle.Puzzle));
            }

            Follow();
        }

        private VisualElement GoalBanner(Sim.Puzzle puzzle)
        {
            var row = new VisualElement { name = "GoalRow", pickingMode = PickingMode.Ignore };
            row.style.position = Position.Absolute;
            row.style.left = 0f;
            row.style.right = 0f;
            row.style.top = BarHeight + ChromeTheme.Space.S;
            row.style.alignItems = Align.Center;

            Goal = ChromeTheme.Label(PuzzleWords.Banner(puzzle), TextRole.Body, "Goal");
            Goal.style.maxWidth = GoalWidth;
            Goal.style.whiteSpace = WhiteSpace.Normal;
            Goal.style.unityTextAlign = TextAnchor.MiddleCenter;
            Goal.style.backgroundColor = ChromeTheme.Palette.Ink;
            Goal.style.color = ChromeTheme.Palette.Text;
            ChromeTheme.Pad(Goal, ChromeTheme.Space.S, ChromeTheme.Space.XL);
            ChromeTheme.Rounded(Goal, ChromeTheme.Radius.M);
            ChromeTheme.Outline(Goal, ChromeTheme.Palette.Trim);
            row.Add(Goal);

            return row;
        }

        private static VisualElement Bar()
        {
            var bar = new VisualElement { name = "Header", pickingMode = PickingMode.Ignore };

            bar.style.position = Position.Absolute;
            bar.style.left = 0f;
            bar.style.right = 0f;
            bar.style.top = 0f;
            bar.style.height = BarHeight;
            bar.style.paddingLeft = RuntimePanel.Margin;
            bar.style.paddingRight = RuntimePanel.Margin;
            bar.style.paddingTop = ChromeTheme.Size.Inset;
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.FlexStart;

            return bar;
        }

        private static VisualElement Side(string name)
        {
            var side = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            side.style.flexGrow = 1f;
            side.style.flexBasis = StyleKeyword.Auto;
            side.style.flexDirection = FlexDirection.Row;
            side.style.alignItems = Align.Center;
            side.style.height = ChromeTheme.Size.Hud;
            return side;
        }

        private static VisualElement Chip(string name)
        {
            VisualElement chip = ChromeTheme.Panel(name);
            ChromeTheme.Pad(chip, 0f, ChromeTheme.Space.XL);
            chip.style.height = ChromeTheme.Size.Hud;
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.flexShrink = 0f;
            return chip;
        }

        private VisualElement WaveChip()
        {
            VisualElement chip = Chip("WaveChip");
            chip.Add(Spaced(ChromeIcons.Of(IconKind.Wave, ChromeTheme.Size.IconLarge, ChromeTheme.Palette.Gold)));

            Wave = ChromeTheme.Label(string.Empty, TextRole.Heading, "Wave");
            chip.Add(Wave);

            return chip;
        }

        private VisualElement Stats()
        {
            VisualElement stats = Chip("Stats");
            stats.style.marginLeft = ChromeTheme.Space.M;
            stats.style.marginRight = ChromeTheme.Space.M;

            stats.Add(HealthGroup());
            stats.Add(ChromeTheme.Divider());
            stats.Add(GoldGroup());
            stats.Add(ChromeTheme.Divider());
            stats.Add(TokensGroup());

            return stats;
        }

        private VisualElement HealthGroup()
        {
            VisualElement group = Group("HealthGroup");
            _healthGroup = group;
            group.Add(Spaced(ChromeIcons.Of(IconKind.Health, ChromeTheme.Size.IconLarge, ChromeTheme.Palette.Health)));

            var column = new VisualElement { name = "HealthColumn", pickingMode = PickingMode.Ignore };
            column.style.width = HealthWidth;
            column.style.justifyContent = Justify.Center;
            group.Add(column);

            Health = ChromeTheme.Label(string.Empty, TextRole.Body, "Health");
            Health.style.unityFontStyleAndWeight = FontStyle.Bold;
            Health.style.marginBottom = ChromeTheme.Space.XS;
            _healthCount = new CountUp(Health, value => "Health " + Number(value) + " of " + Number(_loop.Run.Outcome.HealthPoolGold));
            column.Add(Health);

            var track = new VisualElement { name = "HealthTrack", pickingMode = PickingMode.Ignore };
            track.style.height = ChromeTheme.Size.Track;
            track.style.flexShrink = 0f;
            track.style.backgroundColor = ChromeTheme.Palette.HealthTrack;
            ChromeTheme.Rounded(track, ChromeTheme.Size.Track * 0.5f);
            ChromeTheme.Outline(track, ChromeTheme.Palette.Highlight);
            track.style.overflow = Overflow.Hidden;
            column.Add(track);

            _healthFill = new VisualElement { name = "HealthFill", pickingMode = PickingMode.Ignore };
            _healthFill.style.height = Length.Percent(100f);
            _healthFill.style.backgroundColor = ChromeTheme.Palette.Health;
            ChromeTheme.Rounded(_healthFill, ChromeTheme.Size.Track * 0.5f);
            ChromeMotion.Transitions(_healthFill, ChromeTheme.Motion.Slow, "width");
            track.Add(_healthFill);

            return group;
        }

        private VisualElement GoldGroup()
        {
            _goldGroup = Group("GoldGroup");
            _goldIcon = ChromeIcons.Of(IconKind.Gold, ChromeTheme.Size.IconLarge, ChromeTheme.Palette.Gold);
            _goldGroup.Add(Spaced(_goldIcon));

            Gold = ChromeTheme.Label(string.Empty, TextRole.Figure, "Gold");
            Gold.style.color = ChromeTheme.Palette.Gold;
            _goldCount = new CountUp(Gold, RosterNames.Gold) { Ticks = Sound.GoldTick };
            _goldGroup.Add(Gold);

            return _goldGroup;
        }

        private VisualElement TokensGroup()
        {
            VisualElement group = Group("TokensGroup");
            group.Add(Spaced(ChromeIcons.Of(IconKind.Capstone, ChromeTheme.Size.IconLarge, ChromeTheme.Palette.Capstone)));

            Tokens = ChromeTheme.Label(string.Empty, TextRole.Body, "Tokens");
            Tokens.style.color = ChromeTheme.Palette.TextMuted;
            group.Add(Tokens);

            return group;
        }

        private static VisualElement Group(string name)
        {
            var group = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            group.style.flexDirection = FlexDirection.Row;
            group.style.alignItems = Align.Center;
            group.style.flexShrink = 0f;
            return group;
        }

        private static T Spaced<T>(T icon) where T : VisualElement
        {
            icon.style.marginRight = ChromeTheme.Space.M;
            return icon;
        }

        private static VisualElement EndingPanel()
        {
            var panel = new VisualElement { name = "Ending", pickingMode = PickingMode.Ignore };

            panel.style.position = Position.Absolute;
            panel.style.left = 0f;
            panel.style.right = 0f;
            panel.style.top = 0f;
            panel.style.bottom = 0f;
            panel.style.paddingTop = BarHeight;
            panel.style.alignItems = Align.Center;
            panel.style.justifyContent = Justify.Center;
            panel.style.backgroundColor = ChromeTheme.Palette.Scrim;
            panel.style.display = DisplayStyle.None;

            return panel;
        }

        private VisualElement EndingSheet(RunLoop loop)
        {
            VisualElement sheet = ChromeTheme.Panel("EndingSheet");
            sheet.style.width = ChromeTheme.Size.Sheet;
            sheet.style.alignItems = Align.Center;
            ChromeTheme.Pad(sheet, ChromeTheme.Space.XXL, ChromeTheme.Space.XXXL);

            Ending = ChromeTheme.Label(string.Empty, TextRole.Title, "EndingText");
            Ending.style.unityTextAlign = TextAnchor.MiddleCenter;
            Ending.style.whiteSpace = WhiteSpace.Normal;
            sheet.Add(Ending);

            var rule = new VisualElement { name = "Rule", pickingMode = PickingMode.Ignore };
            rule.style.width = ChromeTheme.Size.RuleWidth;
            rule.style.height = ChromeTheme.Size.Rule;
            rule.style.marginTop = ChromeTheme.Space.L;
            rule.style.marginBottom = ChromeTheme.Space.L;
            rule.style.backgroundColor = ChromeTheme.Palette.Trim;
            ChromeTheme.Rounded(rule, ChromeTheme.Radius.Pill);
            sheet.Add(rule);

            EndingDetail = ChromeTheme.Label(string.Empty, TextRole.Small, "EndingDetail");
            EndingDetail.style.unityTextAlign = TextAnchor.MiddleCenter;
            EndingDetail.style.whiteSpace = WhiteSpace.Normal;
            sheet.Add(EndingDetail);

            EndingAction = ChromeTheme.Button("EndingAction", string.Empty, loop.Press, ButtonRole.Primary, ChromeTheme.Size.Menu * 0.7f);
            EndingAction.style.marginTop = ChromeTheme.Space.XL;
            sheet.Add(EndingAction);

            sheet.Add(Unsigned.Quiet(RunLoop.BackToMenuLabel));

            return sheet;
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
