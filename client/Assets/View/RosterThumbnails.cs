using System;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public static class RosterThumbnails
    {
        public const string Folder = "Assets/Art/Portraits";

        public const int Size = 256;

        private static MatchArt _art;

        public static string AssetPath(int unitId) => Folder + "/" + unitId + ".png";

        public static Texture2D Texture(UnitType type)
        {
            if (type == null)
            {
                return null;
            }

            _art ??= Loaded();

            if (_art?.Units == null)
            {
                return null;
            }

            foreach (UnitArt unit in _art.Units)
            {
                if (unit != null && unit.UnitId == type.Id)
                {
                    return unit.Portrait;
                }
            }

            return null;
        }

        private static MatchArt Loaded()
        {
            try
            {
                return MatchArtSource.Load();
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        public static VisualElement Of(UnitType type)
        {
            Texture2D portrait = Texture(type);

            if (portrait == null)
            {
                return null;
            }

            var picture = new VisualElement { name = "Portrait", pickingMode = PickingMode.Ignore };

            picture.style.backgroundImage = new StyleBackground(portrait);
            picture.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            picture.style.flexGrow = 1f;
            picture.style.flexShrink = 1f;
            picture.style.minHeight = 0f;

            return picture;
        }
    }
}
