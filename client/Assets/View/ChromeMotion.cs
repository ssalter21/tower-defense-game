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
        }

        public static void Flash(VisualElement element, Color color, Color rest)
        {
            if (element == null)
            {
                return;
            }

            float seconds = Seconds(ChromeTheme.Motion.Flash);

            if (seconds <= 0f || element.panel == null)
            {
                element.style.color = rest;
                return;
            }

            float started = Time.unscaledTime;
            element.style.color = color;
            IVisualElementScheduledItem item = null;
            item = element.schedule.Execute(() =>
            {
                float t = Mathf.Clamp01((Time.unscaledTime - started) / seconds);
                element.style.color = Color.Lerp(color, rest, t * t);

                if (t >= 1f)
                {
                    item.Pause();
                }
            }).Every(16);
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
        private int _shown;
        private int _target;
        private int _from;
        private float _started;
        private bool _known;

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
            _ticker.style.color = rest;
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
            float t = Mathf.Clamp01((Time.unscaledTime - _started) / ChromeMotion.Seconds(ChromeTheme.Motion.Count));
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            _shown = Mathf.RoundToInt(Mathf.Lerp(_from, _target, eased));
            _ticker.text = _format(_shown);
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
            _label.style.color = rest;
        }
    }
}
