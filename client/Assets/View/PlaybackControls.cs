using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    /// <summary>
    /// The only user interface this project has: a scrub bar, a speed control
    /// and a jump to the end.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>This exists to be the acid test, not to be a game.</b> The claim the
    /// whole architecture rests on — that the view is a pure function of
    /// simulation state — is otherwise something you can only agree with. Drag
    /// the slider backwards and the legs walk backwards, or they do not, and
    /// the bet is settled by a human in a second.
    /// </para>
    /// <para>
    /// <b>Nothing here can reach the simulation.</b> Every control on this bar
    /// goes to <see cref="PlaybackController"/> and asks for a tick; none of
    /// them is an input to a match. That is the same rule the camera rig lives
    /// under and it is checkable the same way — there is no argument, field or
    /// method here through which a mouse could change what happens.
    /// </para>
    /// <para>
    /// <b>Built in code, from constants, like the camera and the light.</b> The
    /// scene holds one empty root object and this is not authored into it: a
    /// panel dragged in would work, would look right, and would put the one
    /// piece of chrome this project has into serialized YAML that no diff can
    /// be read. The numbers below are chrome rather than playfield, which is
    /// why they are here rather than in <see cref="SceneFraming"/> or
    /// <see cref="MatchTuning"/> — change every one of them and neither the
    /// match nor the playfield looks any different.
    /// </para>
    /// <para>
    /// <b>UI Toolkit, and the scene runs no other UI system.</b> A runtime
    /// panel takes its pointer input from the Input System package directly, so
    /// there is no event system, no raycaster and no canvas anywhere in the
    /// scene — which is what keeps this project's one HUD on one set of
    /// controls, layout rules and hit-testing rules as it grows a header, a
    /// tower palette and a wave bar.
    /// </para>
    /// <para>
    /// <b>The panel has no target texture</b>, so it draws over everything
    /// after the cameras have finished. That is what keeps the committed match
    /// frames free of chrome without the capture tool having to know this class
    /// exists.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class PlaybackControls : MonoBehaviour
    {
        public static readonly float[] Speeds = { 1f, 2f, 4f, 8f };

        private const float BarWidth = 1180f;

        private const float ReadoutWidth = 230f;

        private const float ScrubberHeight = ChromeTheme.Size.ButtonHeight;

        private readonly List<Button> _buttons = new List<Button>();

        private PlaybackController _playback;

        private PanelSettings _panel;

        private Button _pauseButton;

        private ChromeIcon _pauseIcon;

        private Button _speedButton;

        private Label _speedLabel;

        private VisualElement _played;

        private int _speedIndex;

        private WatchDirector _director;

        public const string AutoSpeedLabel = "Auto speed";

        public const string AutoCameraLabel = "Auto camera";

        public const string AutoSpeedTip = "Speed follows the fight";

        public const string AutoCameraTip = "Camera follows the fight";

        public Button AutoSpeed { get; private set; }

        public Button AutoCamera { get; private set; }

        public SliderInt Scrubber { get; private set; }

        public IReadOnlyList<VisualElement> OrderMarks => _orderMarks;

        private readonly List<VisualElement> _orderMarks = new List<VisualElement>();

        public Label Readout { get; private set; }

        public UIDocument Document { get; private set; }

        public IReadOnlyList<Button> Buttons => _buttons;

        public static PlaybackControls Build(Transform parent, PlaybackController playback)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (playback == null) throw new ArgumentNullException(nameof(playback));

            var host = new GameObject("PlaybackControls");
            host.transform.SetParent(parent, worldPositionStays: false);

            var controls = host.AddComponent<PlaybackControls>();
            controls.Assemble(host.AddComponent<UIDocument>(), playback);

            return controls;
        }

        /// <summary>
        /// Puts the bar back in step with the match. Called every frame after
        /// advancing, and by the buttons after a seek.
        /// </summary>
        /// <remarks>
        /// Written without notifying, so following the match is not mistaken
        /// for dragging the slider.
        /// </remarks>
        public void Follow()
        {
            Scrubber.SetValueWithoutNotify(_playback.Tick);

            _played.style.width = Length.Percent(
                _playback.FinalTick > 0 ? 100f * _playback.Tick / _playback.FinalTick : 0f);

            FollowAuto();

            Readout.text = string.Format(
                CultureInfo.InvariantCulture,
                "tick {0} / {1}{2}",
                _playback.Tick,
                _playback.FinalTick,
                _playback.IsFinished ? "  (resolved)" : string.Empty);
        }

        private void Update()
        {
            _playback.Advance(Time.deltaTime);
            Follow();
        }

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private void Assemble(UIDocument document, PlaybackController playback)
        {
            _playback = playback;
            _panel = RuntimePanel.Settings("Playback panel");

            Document = document;
            document.panelSettings = _panel;
            document.rootVisualElement.pickingMode = PickingMode.Ignore;

            VisualElement dock = Dock();
            document.rootVisualElement.Add(dock);

            VisualElement bar = Bar();
            dock.Add(bar);

            _pauseButton = AddIconButton(bar, "Pause", TogglePause, out _pauseIcon);
            _pauseIcon.Kind = IconKind.Pause;
            ChromeTooltip.Attach(_pauseButton, "Pause");

            _speedButton = AddIconButton(bar, "Speed", CycleSpeed, out ChromeIcon faster);
            faster.Kind = IconKind.Faster;
            faster.style.marginRight = ChromeTheme.Space.S;
            _speedButton.style.width = StyleKeyword.Auto;
            _speedButton.style.paddingLeft = ChromeTheme.Space.M;
            _speedButton.style.paddingRight = ChromeTheme.Space.L;
            _speedLabel = ChromeTheme.Label(SpeedFigure(Speeds[0]), TextRole.Label, "SpeedFigure");
            _speedButton.Add(_speedLabel);
            ChromeTooltip.Attach(_speedButton, SpeedLabel(Speeds[0]));

            AutoSpeed = AddToggle(bar, "AutoSpeed", AutoSpeedLabel, AutoSpeedTip, ToggleAutoSpeed);
            AutoSpeed.style.display = playback.Plan == null ? DisplayStyle.None : DisplayStyle.Flex;

            Button end = ChromeTheme.Button("ToTheEnd", "To the end", JumpToTheEnd, ButtonRole.Quiet, -1f, ChromeTheme.Size.ButtonHeight);
            end.style.paddingLeft = ChromeTheme.Space.M;
            end.style.paddingRight = ChromeTheme.Space.M;
            GapAfter(end);
            bar.Add(end);
            _buttons.Add(end);

            AutoCamera = AddToggle(bar, "AutoCamera", AutoCameraLabel, AutoCameraTip, ToggleAutoCamera);
            AutoCamera.style.display = DisplayStyle.None;

            Scrubber = AddScrubber(bar);
            Readout = AddReadout(bar);

            _speedIndex = Mathf.Max(0, Array.IndexOf(Speeds, playback.Speed));
            _speedLabel.text = SpeedFigure(Speeds[_speedIndex]);
            ChromeTooltip.SetWords(_speedButton, SpeedLabel(Speeds[_speedIndex]));
            Pause(playback.IsPaused);

            Follow();
        }

        private static VisualElement Dock()
        {
            var dock = new VisualElement { name = "Dock", pickingMode = PickingMode.Ignore };

            dock.style.position = Position.Absolute;
            dock.style.left = 0f;
            dock.style.right = 0f;
            dock.style.bottom = 0f;
            dock.style.paddingLeft = RuntimePanel.Margin;
            dock.style.paddingRight = RuntimePanel.Margin;
            dock.style.paddingBottom = ChromeTheme.Size.Inset;
            dock.style.flexDirection = FlexDirection.Row;
            dock.style.justifyContent = Justify.Center;

            return dock;
        }

        private static VisualElement Bar()
        {
            var bar = new VisualElement { name = "Bar" };

            ChromeTheme.Surface(bar);
            ChromeTheme.DropShadow(bar, ChromeTheme.Radius.L);
            ChromeTheme.Pad(bar, ChromeTheme.Space.S, ChromeTheme.Space.M);
            bar.style.width = BarWidth;
            bar.style.maxWidth = Length.Percent(100f);
            bar.style.height = ChromeTheme.Size.Hud;
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;

            return bar;
        }

        private Button AddIconButton(VisualElement bar, string name, Action pressed, out ChromeIcon icon)
        {
            Button button = ChromeTheme.Button(name, string.Empty, pressed, ButtonRole.Secondary, ChromeTheme.Size.ButtonHeight, ChromeTheme.Size.ButtonHeight);
            button.style.paddingLeft = 0f;
            button.style.paddingRight = 0f;
            button.style.flexDirection = FlexDirection.Row;
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;
            ChromeTheme.Rounded(button, ChromeTheme.Radius.Pill);

            icon = ChromeIcons.Of(IconKind.Play, ChromeTheme.Size.Icon, ChromeTheme.Palette.Text);
            button.Add(icon);

            GapAfter(button);
            bar.Add(button);
            _buttons.Add(button);

            return button;
        }

        /// <summary>
        /// The scrub bar, filling whatever is left between the buttons and the
        /// readout.
        /// </summary>
        /// <remarks>
        /// Whole numbers, because the thing being scrubbed through is ticks and
        /// there is nothing between two of them to land on.
        /// </remarks>
        private SliderInt AddScrubber(VisualElement bar)
        {
            var slider = new SliderInt(0, _playback.FinalTick) { name = "Scrubber" };

            slider.style.flexGrow = 1f;
            slider.style.flexShrink = 1f;
            slider.style.minWidth = 0f;
            slider.style.height = ScrubberHeight;
            slider.style.marginLeft = ChromeTheme.Space.S;
            GapAfter(slider);

            VisualElement track = PartOf(slider, BaseSlider<int>.trackerUssClassName);
            track.style.backgroundColor = ChromeTheme.Palette.Well;
            ChromeTheme.Outline(track, ChromeTheme.Palette.TrimQuiet);
            ChromeTheme.Rounded(track, ChromeTheme.Size.Track * 0.5f);
            track.style.height = ChromeTheme.Size.Track;
            track.style.top = Length.Percent(50f);
            track.style.marginTop = -ChromeTheme.Size.Track * 0.5f;
            track.style.overflow = Overflow.Hidden;

            VisualElement handle = PartOf(slider, BaseSlider<int>.draggerUssClassName);
            handle.style.backgroundColor = ChromeTheme.Palette.Text;
            ChromeTheme.Outline(handle, ChromeTheme.Palette.Gold, ChromeTheme.Border.Strong);
            ChromeTheme.Rounded(handle, ChromeTheme.Size.Handle * 0.5f);
            handle.style.width = ChromeTheme.Size.Handle;
            handle.style.height = ChromeTheme.Size.Handle;
            handle.style.top = Length.Percent(50f);
            handle.style.marginTop = -ChromeTheme.Size.Handle * 0.5f;

            var travel = new VisualElement { name = "Travel", pickingMode = PickingMode.Ignore };
            travel.style.position = Position.Absolute;
            travel.style.left = ChromeTheme.Size.Handle * 0.5f;
            travel.style.right = ChromeTheme.Size.Handle * 0.5f;
            travel.style.top = 0f;
            travel.style.bottom = 0f;
            track.Add(travel);

            _played = new VisualElement { name = "Played", pickingMode = PickingMode.Ignore };
            _played.style.position = Position.Absolute;
            _played.style.left = -ChromeTheme.Size.Handle * 0.5f;
            _played.style.top = 0f;
            _played.style.bottom = 0f;
            _played.style.backgroundColor = ChromeTheme.Palette.Gold;
            travel.Add(_played);

            if (_playback.Plan != null && _playback.FinalTick > 0)
            {
                foreach (int tick in _playback.Plan.OrderTicks)
                {
                    var mark = new VisualElement { name = "OrderMark", pickingMode = PickingMode.Ignore };
                    mark.style.position = Position.Absolute;
                    mark.style.left = Length.Percent(100f * tick / _playback.FinalTick);
                    mark.style.top = 0f;
                    mark.style.bottom = 0f;
                    mark.style.width = ChromeTheme.Space.XS;
                    mark.style.marginLeft = -ChromeTheme.Space.XS * 0.5f;
                    mark.style.backgroundColor = ChromeTheme.Palette.Mine;
                    travel.Add(mark);
                    _orderMarks.Add(mark);
                }
            }

            slider.SetValueWithoutNotify(_playback.Tick);
            slider.RegisterValueChangedCallback(changed => Scrub(changed.newValue));

            bar.Add(slider);

            return slider;
        }

        private static Label AddReadout(VisualElement bar)
        {
            Label readout = ChromeTheme.Label(string.Empty, TextRole.Small, "Readout");

            readout.style.width = ReadoutWidth;
            readout.style.flexShrink = 0f;
            readout.style.unityTextAlign = TextAnchor.MiddleRight;
            readout.style.paddingRight = ChromeTheme.Space.S;

            bar.Add(readout);

            return readout;
        }

        private static void GapAfter(VisualElement element)
        {
            element.style.marginLeft = 0f;
            element.style.marginTop = 0f;
            element.style.marginBottom = 0f;
            element.style.marginRight = RuntimePanel.ControlGap;
        }

        private static VisualElement PartOf(SliderInt slider, string ussClassName)
        {
            VisualElement part = slider.Q(className: ussClassName);

            if (part == null)
            {
                throw new InvalidOperationException(
                    "The scrub bar has no part classed " + ussClassName + ", so Resources/"
                    + RuntimePanel.ThemeResourcePath
                    + " is not the theme this bar is coloured against.");
            }

            return part;
        }

        /// <summary>
        /// The scrub bar moved. Every value change that is not
        /// <see cref="Follow"/> is a person dragging, and a person dragging is
        /// a seek.
        /// </summary>
        /// <remarks>
        /// <b>Dragging pauses.</b> Without it the drag and the clock fight over
        /// the same frame.
        /// </remarks>
        private void Scrub(int tick)
        {
            _playback.AutoPaced = false;
            Pause(true);
            _playback.SeekTo(tick);
        }

        private void TogglePause()
        {
            _playback.AutoPaced = false;
            Pause(!_playback.IsPaused);
        }

        public void Attach(WatchDirector director)
        {
            _director = director;
            AutoCamera.style.display = director == null ? DisplayStyle.None : DisplayStyle.Flex;
            FollowAuto();
        }

        public void ToggleAutoSpeed()
        {
            _playback.AutoPaced = !_playback.AutoPaced;
            FollowAuto();
        }

        public void ToggleAutoCamera()
        {
            if (_director != null)
            {
                _director.Direct(!_director.Directing);
            }

            FollowAuto();
        }

        private void FollowAuto()
        {
            if (_playback.IsAutoPacing)
            {
                float speed = _playback.CurrentSpeed;
                float step = speed < 1f ? 20f : 10f;
                _speedLabel.text = SpeedFigure(Mathf.Round(speed * step) / step);
            }
            else
            {
                _speedLabel.text = SpeedFigure(Speeds[_speedIndex]);
            }

            Lit(AutoSpeed, _playback.IsAutoPacing);
            Lit(AutoCamera, _director != null && _director.Directing);
        }

        private static void Lit(Button toggle, bool on)
        {
            if (toggle == null)
            {
                return;
            }

            toggle.style.color = on ? ChromeTheme.Palette.Gold : ChromeTheme.Palette.TextMuted;
            toggle.style.borderBottomColor = on ? ChromeTheme.Palette.Gold : ChromeTheme.Palette.Clear;
            toggle.style.borderBottomWidth = ChromeTheme.Border.Strong;
        }

        private Button AddToggle(VisualElement bar, string name, string words, string tip, Action pressed)
        {
            Button toggle = ChromeTheme.Button(name, words, pressed, ButtonRole.Quiet, -1f, ChromeTheme.Size.ButtonHeight);
            toggle.style.paddingLeft = ChromeTheme.Space.M;
            toggle.style.paddingRight = ChromeTheme.Space.M;
            ChromeTooltip.Attach(toggle, tip);
            GapAfter(toggle);
            bar.Add(toggle);
            _buttons.Add(toggle);

            return toggle;
        }

        private void Pause(bool paused)
        {
            _playback.IsPaused = paused;
            _pauseIcon.Kind = paused ? IconKind.Play : IconKind.Pause;
            ChromeTooltip.SetWords(_pauseButton, paused ? "Play" : "Pause");
        }

        private void CycleSpeed()
        {
            _playback.AutoPaced = false;
            _speedIndex = (_speedIndex + 1) % Speeds.Length;
            _playback.Speed = Speeds[_speedIndex];
            _speedLabel.text = SpeedFigure(Speeds[_speedIndex]);
            ChromeTooltip.SetWords(_speedButton, SpeedLabel(Speeds[_speedIndex]));
        }

        private void JumpToTheEnd()
        {
            _playback.AutoPaced = false;
            _playback.SeekToEnd();
            Follow();
        }

        private static string SpeedFigure(float speed) =>
            speed.ToString("0.##", CultureInfo.InvariantCulture) + "x";

        private static string SpeedLabel(float speed) => SpeedFigure(speed) + " speed";
    }
}
