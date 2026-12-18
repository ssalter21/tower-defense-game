using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace View.Editor
{
    public static class TowerScores
    {
        public const string GlowShaderPath = "Assets/Art/Effects/Glow.shader";

        public const string GlowMaterialPath = "Assets/Art/Effects/Glow.mat";

        private const string Arrow = "Assets/Art/Kaykit/adventurers/arrow_bow.fbx";

        private const string Bolt = "Assets/Art/Kaykit/adventurers/arrow_crossbow.fbx";

        private const string Dagger = "Assets/Art/Kaykit/adventurers/dagger.fbx";

        private const string Cannonball = "Assets/Art/Kaykit/medieval-hexagon/units/neutral/projectile_cannonball.fbx";

        private const float Frame = 1f / 30f;

        public static readonly (int unitId, int windupFrame, int backswingFrame, float speed, string shot, float shotScale, float arc)[] Rows =
        {
            (3, 24, 2, 1.25f, Arrow, 1f, 0.06f),
            (14, 24, 2, 1.25f, Arrow, 1f, 0.06f),
            (4, 17, -1, 0.8f, null, 1f, 0.25f),
            (26, 17, -1, 0.8f, null, 1f, 0.25f),
            (27, 17, -1, 0.8f, null, 1f, 0.25f),
            (11, 18, -1, 1.25f, null, 1f, 0f),
            (15, 18, -1, 1.25f, null, 1f, 0f),
            (16, 18, -1, 1.25f, null, 1f, 0f),
            (17, 25, -1, 1.25f, null, 1f, 0f),
            (18, 25, -1, 1.25f, null, 1f, 0f),
            (19, 29, -1, 1.25f, null, 1f, 0f),
            (20, 18, -1, 1.25f, null, 1f, 0f),
            (21, 18, -1, 1.25f, null, 1f, 0f),
            (22, 20, -1, 1.25f, null, 1f, 0f),
            (23, 4, -1, 0.8f, null, 1f, 0.08f),
            (24, 4, -1, 0.8f, null, 1f, 0.08f),
            (25, 4, -1, 0.8f, null, 1f, 0.08f),
            (28, 7, -1, 0.8f, null, 1f, 0.08f),
            (29, 7, -1, 0.8f, null, 1f, 0.08f),
            (30, 7, -1, 0.8f, null, 1f, 0.08f),
            (31, 10, -1, 1f, Bolt, 1f, 0f),
            (32, 19, -1, 1f, Dagger, 1f, 0.05f),
            (33, 19, -1, 1f, Dagger, 1f, 0.05f),
            (34, 17, -1, 1f, Dagger, 1f, 0.05f),
            (35, 20, -1, 0.8f, Cannonball, 1.6f, 0.45f),
            (36, 20, -1, 0.8f, Cannonball, 1.6f, 0.45f),
            (37, 20, -1, 0.8f, Cannonball, 1.6f, 0.45f),
            (50, 7, -1, 0.8f, null, 1f, 0.08f),
            (51, 24, 2, 1.25f, Arrow, 1f, 0.06f),
            (52, 20, -1, 0.8f, Cannonball, 1.6f, 0.45f),
        };

        public static IEnumerable<TowerScore> Load()
        {
            foreach (var row in Rows)
            {
                yield return TowerScore.Of(
                    row.unitId,
                    row.windupFrame * Frame,
                    row.backswingFrame < 0 ? -1f : row.backswingFrame * Frame,
                    row.speed,
                    row.shot == null ? null : Model(row.shot),
                    row.shotScale,
                    row.arc);
            }
        }

        public static Material Glow()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(GlowMaterialPath);

            if (existing != null)
            {
                return existing;
            }

            var shader = AssetDatabase.LoadAssetAtPath<Shader>(GlowShaderPath);

            if (shader == null)
            {
                throw new System.InvalidOperationException("No glow shader at " + GlowShaderPath + ".");
            }

            var made = new Material(shader) { name = "Glow" };
            AssetDatabase.CreateAsset(made, GlowMaterialPath);
            AssetDatabase.SaveAssets();
            return made;
        }

        private static GameObject Model(string path) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(path)
            ?? throw new System.InvalidOperationException("No shot model at " + path + ".");
    }
}
