using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public static class Unsigned
    {
        public const string MarkName = "Unsigned";

        private const int MarkSize = 20;

        private static readonly Color MarkColor = new Color(1f, 0.72f, 0.3f, 1f);

        public static string Words(string words) => words + ": placeholder words, not signed";

        public static Label Mark(string words)
        {
            var mark = new Label(Words(words))
            {
                name = MarkName,
                pickingMode = PickingMode.Ignore,
            };

            mark.style.color = MarkColor;
            mark.style.fontSize = MarkSize;
            mark.style.unityFontStyleAndWeight = FontStyle.Italic;
            mark.style.unityTextAlign = TextAnchor.MiddleCenter;
            mark.style.marginTop = RuntimePanel.ControlGap;
            mark.style.paddingLeft = RuntimePanel.ControlGap;
            mark.style.paddingRight = RuntimePanel.ControlGap;
            mark.style.backgroundColor = RuntimePanel.BarColor;

            return mark;
        }

        public static Label Quiet(string words)
        {
            Label mark = Mark(words);
            mark.style.fontSize = ChromeTheme.Type.Caption;
            mark.style.whiteSpace = WhiteSpace.Normal;
            mark.style.marginTop = ChromeTheme.Space.L;
            mark.style.paddingLeft = 0f;
            mark.style.paddingRight = 0f;
            mark.style.backgroundColor = ChromeTheme.Palette.Clear;
            mark.style.opacity = 0.8f;
            return mark;
        }
    }
}
