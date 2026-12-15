using System.Collections.Generic;
using Sim;
using UnityEngine;

namespace View
{
    public sealed class BonusMarks : MonoBehaviour
    {
        public const float Lift = 0.04f;

        public const float OuterScale = 0.9f;

        public const float InnerScale = 0.72f;

        public static Color RangeColour => ChromeTheme.Palette.Mine;

        public static Color DamageColour => ChromeTheme.Palette.Danger;

        private readonly List<Object> _made = new List<Object>();

        public MeshRenderer Range { get; private set; }

        public MeshRenderer Damage { get; private set; }

        public int RangeCount { get; private set; }

        public int DamageCount { get; private set; }

        public static BonusMarks Build(Transform parent, HexMap map)
        {
            if (!HasBonus(map))
            {
                return null;
            }

            var host = new GameObject("Bonus marks");
            host.transform.SetParent(parent, worldPositionStays: false);

            var marks = host.AddComponent<BonusMarks>();
            marks.Range = marks.Draw(map, MapCell.RangeBonus, "Range hexes", RangeColour, out int ranges);
            marks.Damage = marks.Draw(map, MapCell.DamageBonus, "Damage hexes", DamageColour, out int damages);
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

        private MeshRenderer Draw(HexMap map, MapCell kind, string name, Color colour, out int count)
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
                    Outline(HexGeometry.ToWorld(column, row, map.LevelAt(column, row)) + (Vector3.up * Lift), vertices, triangles);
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

        private static void Outline(Vector3 centre, List<Vector3> vertices, List<int> triangles)
        {
            int first = vertices.Count;

            for (int corner = 0; corner < 6; corner++)
            {
                Vector3 offset = HexGeometry.Corner(corner);
                vertices.Add(centre + (offset * OuterScale));
                vertices.Add(centre + (offset * InnerScale));
            }

            for (int corner = 0; corner < 6; corner++)
            {
                int outer = first + (corner * 2);
                int inner = outer + 1;
                int nextOuter = first + (((corner + 1) % 6) * 2);
                int nextInner = nextOuter + 1;

                triangles.Add(outer);
                triangles.Add(nextOuter);
                triangles.Add(inner);
                triangles.Add(inner);
                triangles.Add(nextOuter);
                triangles.Add(nextInner);
            }
        }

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
