using System.Collections.Generic;
using Sim;
using UnityEngine;

namespace View
{
    public sealed class BonusMarks : MonoBehaviour
    {
        public const float Lift = 0.05f;

        public const float OuterScale = 0.9f;

        public const float InnerScale = 0.72f;

        public const int StepsPerSide = 8;

        public static Color RangeColour => ChromeTheme.Palette.Mine;

        public static Color DamageColour => ChromeTheme.Palette.Danger;

        private readonly List<Object> _made = new List<Object>();

        public MeshRenderer Range { get; private set; }

        public MeshRenderer Damage { get; private set; }

        public int RangeCount { get; private set; }

        public int DamageCount { get; private set; }

        public static BonusMarks Build(Transform parent, HexMap map) => Build(parent, map, null);

        public static BonusMarks Build(Transform parent, HexMap map, Mesh ground)
        {
            if (!HasBonus(map))
            {
                return null;
            }

            var host = new GameObject("Bonus marks");
            host.transform.SetParent(parent, worldPositionStays: false);

            var marks = host.AddComponent<BonusMarks>();
            var heights = new GroundHeights(ground);
            marks.Range = marks.Draw(map, MapCell.RangeBonus, "Range hexes", RangeColour, heights, out int ranges);
            marks.Damage = marks.Draw(map, MapCell.DamageBonus, "Damage hexes", DamageColour, heights, out int damages);
            marks.RangeCount = ranges;
            marks.DamageCount = damages;

            return marks;
        }

        public static bool HasBonus(HexMap map)
        {
            for (int row = 0; row < map.Height; row++)
            {
                for (int column = 0; column < map.Width; column++)
                {
                    MapCell cell = map.CellAt(column, row);

                    if (cell == MapCell.RangeBonus || cell == MapCell.DamageBonus)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static Color ColourOf(MapCell cell) =>
            cell == MapCell.RangeBonus ? RangeColour : cell == MapCell.DamageBonus ? DamageColour : Color.clear;

        private MeshRenderer Draw(HexMap map, MapCell kind, string name, Color colour, GroundHeights heights, out int count)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            count = 0;

            for (int row = 0; row < map.Height; row++)
            {
                for (int column = 0; column < map.Width; column++)
                {
                    if (map.CellAt(column, row) != kind)
                    {
                        continue;
                    }

                    count++;
                    Outline(HexGeometry.ToWorld(column, row, map.LevelAt(column, row)), heights, vertices, triangles);
                }
            }

            if (count == 0)
            {
                return null;
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            Material material = ViewMaterials.Matte(name, colour);

            _made.Add(mesh);
            _made.Add(material);

            var drawn = new GameObject(name);
            drawn.transform.SetParent(transform, worldPositionStays: false);
            drawn.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = drawn.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            return renderer;
        }

        private static void Outline(Vector3 centre, GroundHeights heights, List<Vector3> vertices, List<int> triangles)
        {
            int first = vertices.Count;
            int around = 6 * StepsPerSide;
            var offsets = new Vector3[around];
            var under = new float[around];

            for (int step = 0; step < around; step++)
            {
                int corner = step / StepsPerSide;
                float along = (step % StepsPerSide) / (float)StepsPerSide;
                offsets[step] = Vector3.Lerp(HexGeometry.Corner(corner), HexGeometry.Corner((corner + 1) % 6), along);
                under[step] = Mathf.Max(
                    centre.y,
                    Mathf.Max(
                        heights.Highest(centre + (offsets[step] * OuterScale), centre.y),
                        Mathf.Max(
                            heights.Highest(centre + (offsets[step] * InnerScale), centre.y),
                            heights.Highest(centre + (offsets[step] * ((OuterScale + InnerScale) * 0.5f)), centre.y))));
            }

            for (int step = 0; step < around; step++)
            {
                float height = Mathf.Max(under[step], Mathf.Max(under[(step + 1) % around], under[(step + around - 1) % around])) + Lift;
                vertices.Add(Level(centre + (offsets[step] * OuterScale), height));
                vertices.Add(Level(centre + (offsets[step] * InnerScale), height));
            }

            for (int step = 0; step < around; step++)
            {
                int outer = first + (step * 2);
                int inner = outer + 1;
                int nextOuter = first + (((step + 1) % around) * 2);
                int nextInner = nextOuter + 1;

                triangles.Add(outer);
                triangles.Add(nextOuter);
                triangles.Add(inner);
                triangles.Add(inner);
                triangles.Add(nextOuter);
                triangles.Add(nextInner);
            }
        }

        private static Vector3 Level(Vector3 point, float height) => new Vector3(point.x, height, point.z);

        private void OnDestroy()
        {
            foreach (Object made in _made)
            {
                if (made == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(made);
                }
                else
                {
                    DestroyImmediate(made);
                }
            }
        }
    }
}
