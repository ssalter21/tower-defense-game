using System;
using UnityEngine;

namespace View
{
    public sealed class GroundHeights
    {
        private const float SmallestArea = 1e-6f;

        private readonly Vector3[] _vertices;

        private readonly int[] _triangles;

        public GroundHeights(Mesh ground)
        {
            _vertices = ground != null ? ground.vertices : Array.Empty<Vector3>();
            _triangles = ground != null ? ground.triangles : Array.Empty<int>();
        }

        public float Highest(Vector3 point, float otherwise)
        {
            float best = float.NegativeInfinity;

            for (int index = 0; index + 2 < _triangles.Length; index += 3)
            {
                Vector3 a = _vertices[_triangles[index]];
                Vector3 b = _vertices[_triangles[index + 1]];
                Vector3 c = _vertices[_triangles[index + 2]];

                if (point.x < Mathf.Min(a.x, Mathf.Min(b.x, c.x)) || point.x > Mathf.Max(a.x, Mathf.Max(b.x, c.x))
                    || point.z < Mathf.Min(a.z, Mathf.Min(b.z, c.z)) || point.z > Mathf.Max(a.z, Mathf.Max(b.z, c.z)))
                {
                    continue;
                }

                float area = ((b.x - a.x) * (c.z - a.z)) - ((c.x - a.x) * (b.z - a.z));

                if (Mathf.Abs(area) < SmallestArea)
                {
                    continue;
                }

                float u = (((b.x - point.x) * (c.z - point.z)) - ((c.x - point.x) * (b.z - point.z))) / area;
                float v = (((c.x - point.x) * (a.z - point.z)) - ((a.x - point.x) * (c.z - point.z))) / area;
                float w = 1f - u - v;

                if (u < -1e-4f || v < -1e-4f || w < -1e-4f)
                {
                    continue;
                }

                best = Mathf.Max(best, (u * a.y) + (v * b.y) + (w * c.y));
            }

            return float.IsNegativeInfinity(best) ? otherwise : best;
        }
    }
}
