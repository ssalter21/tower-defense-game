using UnityEngine;

namespace View
{
    public static class WaterLook
    {
        public const string ShaderName = "View/Water";

        public const float BelowRim = 0.9f;

        public const float CliffBelowWater = 1.8f;

        public const float ShelfReach = 3.2f;

        public const float DepthRange = 1.9f;

        public const float ShallowAlpha = 0.55f;

        public const float FoamWidth = 0.55f;

        public const float WaveHeight = 0.1f;

        public const float WaveLength = 7f;

        public const float WaveSpeed = 0.7f;

        public const float Sparkle = 1.4f;

        public const float FresnelPower = 4f;

        public const float FresnelShare = 0.7f;

        public const float ShadowShare = 0.55f;

        public static Color Shallow => new Color(0.36f, 0.82f, 0.76f, 1f);

        public static Color Deep => new Color(0.09f, 0.36f, 0.54f, 1f);

        public static Color Foam => new Color(0.95f, 0.98f, 1f, 1f);

        public static float SurfaceHeight(int lowestLevel, float rimDrop) =>
            (lowestLevel * HexGeometry.LevelStep) - rimDrop - BelowRim;

        public static float CliffFoot(int lowestLevel, float rimDrop) =>
            SurfaceHeight(lowestLevel, rimDrop) - CliffBelowWater;

        public static Material Fallback()
        {
            Shader shader = Shader.Find(ShaderName);

            return shader == null ? null : new Material(shader) { name = "Water (made)" };
        }

        public static void Paint(Material material, SkySettings look)
        {
            material.SetColor("_Shallow", Shallow);
            material.SetColor("_Deep", Deep);
            material.SetColor("_Horizon", look.OrDefault().Haze);
            material.SetColor("_Foam", Foam);
            material.SetFloat("_DepthRange", DepthRange);
            material.SetFloat("_ShallowAlpha", ShallowAlpha);
            material.SetFloat("_FoamWidth", FoamWidth);
            material.SetFloat("_WaveHeight", WaveHeight);
            material.SetFloat("_WaveLength", WaveLength);
            material.SetFloat("_WaveSpeed", WaveSpeed);
            material.SetFloat("_Sparkle", Sparkle);
            material.SetFloat("_FresnelPower", FresnelPower);
            material.SetFloat("_FresnelShare", FresnelShare);
            material.SetFloat("_ShadowShare", ShadowShare);
        }
    }
}
