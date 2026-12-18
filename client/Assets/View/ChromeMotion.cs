using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public static class ChromeMotion
    {
        private static readonly ConditionalWeakTable<VisualElement, Fader> Faders = new ConditionalWeakTable<VisualElement, Fader>();

        public static float Seconds(float seconds) => Mathf.Max(0f, seconds * ChromeTheme.Motion.Scale);

        public static void Transitions(VisualElement element, float seconds, params string[] properties)
        {
            var names = new List<StylePropertyName>();
            var durations = new List<TimeValue>();
            var easings = new List<EasingFunction>();

            foreach (string property in properties)
            {
                names.Add(new StylePropertyName(property));
                durations.Add(new TimeValue(Seconds(seconds), TimeUnit.Second));
                easings.Add(new EasingFunction(EasingMode.EaseOutCubic));
            }

            element.style.transitionProperty = names;
            element.style.transitionDuration = durations;
            element.style.transitionTimingFunction = easings;
        }

        public static void Show(VisualElement element, bool shown, float rise = ChromeTheme.Motion.Rise)
        {
            if (element == null)
            {
                return;
            }

            bool showing = element.resolvedStyle.display == DisplayStyle.Flex && element.style.display != DisplayStyle.None;
            Fader record = Faders.GetOrCreateValue(element);

            if (shown)
            {
                record.Pending?.Pause();
                record.Pending = null;

                if (record.Picking.HasValue)
                {
                    element.pickingMode = record.Picking.Value;
                    record.Picking = null;
                }

                if (showing && record.Shown)
                {
                    return;
                }

                record.Shown = true;
                Transitions(element, ChromeTheme.Motion.Base, "opacity", "translate");
                element.style.display = DisplayStyle.Flex;

                if (Seconds(ChromeTheme.Motion.Base) <= 0f || element.panel == null)
                {
                    element.style.opacity = 1f;
                    element.style.translate = new Translate(0f, 0f);
                    return;
                }

                element.style.opacity = 0f;
                element.style.translate = new Translate(0f, rise);
                element.schedule.Execute(() =>
                {
                    element.style.opacity = 1f;
                    element.style.translate = new Translate(0f, 0f);
                });
                return;
            }

            record.Shown = false;

            if (!showing || Seconds(ChromeTheme.Motion.Base) <= 0f || element.panel == null)
            {
                record.Pending?.Pause();
                record.Pending = null;
                element.style.display = DisplayStyle.None;
                return;
            }

            if (record.Pending != null)
            {
                return;
            }

            record.Picking = element.pickingMode;
            element.pickingMode = PickingMode.Ignore;
            Transitions(element, ChromeTheme.Motion.Fast, "opacity", "translate");
            element.style.opacity = 0f;
            element.style.translate = new Translate(0f, rise * 0.5f);
            record.Pending = element.schedule.Execute(() =>
            {
                record.Pending = null;

                if (!record.Shown)
                {
                    element.style.display = DisplayStyle.None;
                }
            });
            record.Pending.ExecuteLater((long)(Seconds(ChromeTheme.Motion.Fast) * 1000f));
        }

        private sealed class Fader
        {
            public bool Shown = true;
            public IVisualElementScheduledItem Pending;
            public PickingMode? Picking;
        }

        public static IDisposable Stop() => new Stopped();

        private sealed class Stopped : IDisposable
        {
            private readonly float _previous = ChromeTheme.Motion.Scale;

            public Stopped() => ChromeTheme.Motion.Scale = 0f;

            public void Dispose() => ChromeTheme.Motion.Scale = _previous;
        }

        public static void Pulse(VisualElement element, float peak = 1.12f)
        {
            if (element == null || Seconds(ChromeTheme.Motion.Fast) <= 0f || element.panel == null)
            {
                return;
            }

            Transitions(element, ChromeTheme.Motion.Fast, "scale");
            element.style.scale = new Scale(new Vector3(peak, peak, 1f));
            element.schedule.Execute(() => element.style.scale = new Scale(Vector3.one))
                .ExecuteLater((long)(Seconds(ChromeTheme.Motion.Fast) * 1000f));
        }
    }

    public sealed class CountUp
    {
        private readonly Label _label;
        private readonly Label _ticker;
        private readonly Func<int, string> _format;
        private IVisualElementScheduledItem _item;
        private IVisualElementScheduledItem _flash;
        private Color _flashColor;
        private float _flashStarted;
        private int _shown;
        private int _target;
        private int _from;
        private float _started;
        private bool _known;

        public Sound Ticks { get; set; }

        public CountUp(Label label, Func<int, string> format)
        {
            _label = label;
            _format = format;
            _ticker = new Label { name = label.name + "Ticker", pickingMode = PickingMode.Ignore };
            ChromeTheme.NoChrome(_ticker);
            _ticker.style.position = Position.Absolute;
            _ticker.style.display = DisplayStyle.None;
        }

        public Label Ticker => _ticker;

        public bool Running => _item != null && _item.isActive;

        public void Flash(Color color, Color rest)
        {
            _flash?.Pause();
            _flash = null;

            if (ChromeMotion.Seconds(ChromeTheme.Motion.Flash) <= 0f || _label.panel == null)
            {
                Paint(rest);
                return;
            }

            _flashColor = color;
            _flashStarted = Time.unscaledTime;
            Paint(color);
            _flash = _label.schedule.Execute(() =>
            {
                Color tint = Tint(rest);

                if (FlashProgress() >= 1f)
                {
                    _flash?.Pause();
                    _flash = null;
                }

                Paint(tint);
            }).Every(16);
        }

        private float FlashProgress()
        {
            float seconds = ChromeMotion.Seconds(ChromeTheme.Motion.Flash);

            return seconds <= 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - _flashStarted) / seconds);
        }

        private Color Tint(Color rest)
        {
            if (_flash == null)
            {
                return rest;
            }

            float t = FlashProgress();

            return Color.Lerp(_flashColor, rest, t * t);
        }

        private void Paint(Color color)
        {
            if (Running)
            {
                _ticker.style.color = color;
            }
            else
            {
                _label.style.color = color;
            }
        }

        public void Set(int value, Color rest)
        {
            _label.text = _format(value);

            if (!_known)
            {
                _known = true;
                _shown = value;
                _target = value;
                return;
            }

            if (value == _target)
            {
                return;
            }

            _from = _shown;
            _target = value;
            _started = Time.unscaledTime;

            if (_label.parent != null && _ticker.parent != _label.parent)
            {
                _label.parent.Add(_ticker);
            }

            if (ChromeMotion.Seconds(ChromeTheme.Motion.Count) <= 0f || _label.panel == null || _ticker.parent == null)
            {
                Finish(rest);
                return;
            }

            CopyStyle(rest);
            _ticker.style.display = DisplayStyle.Flex;
            _label.style.color = ChromeTheme.Palette.Clear;
            _item?.Pause();
            _item = _label.schedule.Execute(() => Tick(rest)).Every(16);
            Tick(rest);
        }

        private void CopyStyle(Color rest)
        {
            _ticker.style.fontSize = _label.resolvedStyle.fontSize;
            _ticker.style.unityFontStyleAndWeight = _label.resolvedStyle.unityFontStyleAndWeight;
            _ticker.style.letterSpacing = _label.resolvedStyle.letterSpacing;
            _ticker.style.color = Tint(rest);
            _ticker.style.textShadow = _label.style.textShadow;
            _ticker.style.unityTextAlign = _label.resolvedStyle.unityTextAlign;
            Place();
        }

        private void Place()
        {
            Rect layout = _label.layout;
            _ticker.style.left = layout.x;
            _ticker.style.top = layout.y;
            _ticker.style.width = layout.width;
            _ticker.style.height = layout.height;
        }

        private void Tick(Color rest)
        {
            float seconds = ChromeMotion.Seconds(ChromeTheme.Motion.Count);

            if (seconds <= 0f)
            {
                Finish(rest);
                return;
            }

            float t = Mathf.Clamp01((Time.unscaledTime - _started) / seconds);
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            int was = _shown;
            _shown = Mathf.RoundToInt(Mathf.Lerp(_from, _target, eased));

            if (_shown != was && Ticks != Sound.None)
            {
                SoundDirector.Play(Ticks);
            }
            _ticker.text = _format(_shown);
            _ticker.style.color = Tint(rest);
            Place();

            if (t >= 1f)
            {
                Finish(rest);
            }
        }

        private void Finish(Color rest)
        {
            _item?.Pause();
            _item = null;
            _shown = _target;
            _ticker.style.display = DisplayStyle.None;
            _ticker.text = string.Empty;
            _label.style.color = Tint(rest);
        }
    }
}
