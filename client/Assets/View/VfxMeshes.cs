using System.Collections.Generic;
using UnityEngine;

namespace View
{
    public static class VfxMeshes
    {
        private static readonly Bounds Wide = new Bounds(Vector3.zero, Vector3.one * 40f);

        public static Mesh Shards(string name, int count, int seed, float size, float speed, float lift, float spread)
        {
            var random = new System.Random(seed);
            var mesh = new Builder();

            for (int shard = 0; shard < count; shard++)
            {
                Vector3 direction = Direction(random, lift);
                Vector3 centre = direction * (spread * Next(random, 0.2f, 1f));
                Vector3 velocity = direction * (speed * Next(random, 0.55f, 1.25f));
                float scale = size * Next(random, 0.55f, 1.3f);
                mesh.Tetrahedron(centre, scale, Rotation(random), velocity);
            }

            return mesh.Build(name);
        }

        public static Mesh Motes(string name, int count, int seed, float size, float radius, float rise)
        {
            var random = new System.Random(seed);
            var mesh = new Builder();

            for (int mote = 0; mote < count; mote++)
            {
                float angle = Next(random, 0f, Mathf.PI * 2f);
                float distance = radius * Mathf.Sqrt(Next(random, 0.05f, 1f));
                var centre = new Vector3(Mathf.Cos(angle) * distance, Next(random, 0f, 0.3f), Mathf.Sin(angle) * distance);
                var velocity = new Vector3(0f, rise * Next(random, 0.6f, 1.4f), 0f);
                mesh.Octahedron(centre, size * Next(random, 0.6f, 1.3f), velocity);
            }

            return mesh.Build(name);
        }

        public static Mesh Spikes(string name, int count, int seed, float radius, float height, float width)
        {
            var random = new System.Random(seed);
            var mesh = new Builder();

            for (int spike = 0; spike < count; spike++)
            {
                float angle = (spike + Next(random, -0.3f, 0.3f)) / count * Mathf.PI * 2f;
                float distance = radius * Next(random, 0.75f, 1f);
                var foot = new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                Vector3 lean = (foot.normalized * Next(random, 0.1f, 0.45f)) + Vector3.up;
                mesh.Cone(foot, foot + (lean.normalized * height * Next(random, 0.6f, 1.2f)), width * Next(random, 0.7f, 1.2f), 5, foot);
            }

            return mesh.Build(name);
        }

        public static Mesh Ring(string name, int sides, float height, float band)
        {
            var mesh = new Builder();
            float outer = 0.5f;
            float inner = 0.5f - band;

            for (int side = 0; side < sides; side++)
            {
                float a0 = side / (float)sides * Mathf.PI * 2f;
                float a1 = (side + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 o0 = Around(a0, outer);
                Vector3 o1 = Around(a1, outer);
                Vector3 i0 = Around(a0, inner);
                Vector3 i1 = Around(a1, inner);
                Vector3 up = Vector3.up * height;
                mesh.Quad(o0, o1, o1 + up, o0 + up);
                mesh.Quad(i1, i0, i0 + (up * 0.4f), i1 + (up * 0.4f));
                mesh.Quad(o0 + up, o1 + up, i1 + (up * 0.4f), i0 + (up * 0.4f));
            }

            return mesh.Build(name);
        }

        public static Mesh Dome(string name, int sides, int rings)
        {
            var mesh = new Builder();

            for (int ring = 0; ring < rings; ring++)
            {
                float p0 = ring / (float)rings * Mathf.PI * 0.5f;
                float p1 = (ring + 1) / (float)rings * Mathf.PI * 0.5f;

                for (int side = 0; side < sides; side++)
                {
                    float a0 = side / (float)sides * Mathf.PI * 2f;
                    float a1 = (side + 1) / (float)sides * Mathf.PI * 2f;
                    mesh.Quad(Sphere(a0, p0), Sphere(a1, p0), Sphere(a1, p1), Sphere(a0, p1));
                }
            }

            return mesh.Build(name);
        }

        public static Mesh Orb(string name, int sides)
        {
            var mesh = new Builder();
            int rings = Mathf.Max(3, sides / 2);

            for (int ring = 0; ring < rings; ring++)
            {
                float p0 = (ring / (float)rings * Mathf.PI) - (Mathf.PI * 0.5f);
                float p1 = ((ring + 1) / (float)rings * Mathf.PI) - (Mathf.PI * 0.5f);

                for (int side = 0; side < sides; side++)
                {
                    float a0 = side / (float)sides * Mathf.PI * 2f;
                    float a1 = (side + 1) / (float)sides * Mathf.PI * 2f;
                    mesh.Quad(Sphere(a0, p0), Sphere(a1, p0), Sphere(a1, p1), Sphere(a0, p1));
                }
            }

            return mesh.Build(name);
        }

        public static Mesh Flare(string name, int spikes, int seed)
        {
            var random = new System.Random(seed);
            var mesh = new Builder();

            for (int spike = 0; spike < spikes; spike++)
            {
                Vector3 direction = Direction(random, 0f);
                mesh.Cone(Vector3.zero, direction * (0.5f * Next(random, 0.55f, 1f)), 0.09f, 4, Vector3.zero);
            }

            mesh.Octahedron(Vector3.zero, 0.16f, Vector3.zero);

            return mesh.Build(name);
        }

        public static Mesh Streak(string name, int sides)
        {
            var mesh = new Builder();
            mesh.Cone(Vector3.zero, Vector3.back, 0.5f, sides, Vector3.zero);

            return mesh.Build(name);
        }

        public static Mesh Slash(string name, float degrees, int segments, float width, float thickness)
        {
            var mesh = new Builder();
            float half = degrees * 0.5f * Mathf.Deg2Rad;

            for (int segment = 0; segment < segments; segment++)
            {
                float t0 = segment / (float)segments;
                float t1 = (segment + 1) / (float)segments;
                float a0 = Mathf.Lerp(-half, half, t0);
                float a1 = Mathf.Lerp(-half, half, t1);
                float w0 = width * Mathf.Sin(t0 * Mathf.PI);
                float w1 = width * Mathf.Sin(t1 * Mathf.PI);
                Vector3 o0 = Arc(a0, 0.5f);
                Vector3 o1 = Arc(a1, 0.5f);
                Vector3 i0 = Arc(a0, 0.5f - w0);
                Vector3 i1 = Arc(a1, 0.5f - w1);
                Vector3 lift0 = Vector3.forward * (thickness * Mathf.Sin(t0 * Mathf.PI));
                Vector3 lift1 = Vector3.forward * (thickness * Mathf.Sin(t1 * Mathf.PI));
                mesh.Quad(o0, o1, i1 + lift1, i0 + lift0);
                mesh.Quad(i0 - lift0, i1 - lift1, o1, o0);
            }

            return mesh.Build(name);
        }

        private static Vector3 Arc(float angle, float radius) =>
            new Vector3(Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius, 0f);

        private static Vector3 Around(float angle, float radius) =>
            new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

        private static Vector3 Sphere(float azimuth, float elevation) =>
            new Vector3(
                Mathf.Cos(azimuth) * Mathf.Cos(elevation) * 0.5f,
                Mathf.Sin(elevation) * 0.5f,
                Mathf.Sin(azimuth) * Mathf.Cos(elevation) * 0.5f);

        private static float Next(System.Random random, float min, float max) =>
            min + ((float)random.NextDouble() * (max - min));

        private static Vector3 Direction(System.Random random, float lift)
        {
            float azimuth = Next(random, 0f, Mathf.PI * 2f);
            float y = Mathf.Clamp(Next(random, -1f, 1f) + lift, -1f, 1f);
            float flat = Mathf.Sqrt(1f - (y * y));
            return new Vector3(Mathf.Cos(azimuth) * flat, y, Mathf.Sin(azimuth) * flat);
        }

        private static Quaternion Rotation(System.Random random) =>
            Quaternion.Euler(Next(random, 0f, 360f), Next(random, 0f, 360f), Next(random, 0f, 360f));

        private sealed class Builder
        {
            private readonly List<Vector3> _positions = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Vector3> _centres = new List<Vector3>();
            private readonly List<Vector3> _velocities = new List<Vector3>();
            private readonly List<int> _triangles = new List<int>();

            private Vector3 _centre;
            private Vector3 _velocity;

            public void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a);
                normal = normal.sqrMagnitude > 1e-12f ? normal.normalized : Vector3.up;
                int start = _positions.Count;

                foreach (Vector3 corner in new[] { a, b, c })
                {
                    _positions.Add(corner);
                    _normals.Add(normal);
                    _centres.Add(_centre);
                    _velocities.Add(_velocity);
                }

                _triangles.Add(start);
                _triangles.Add(start + 1);
                _triangles.Add(start + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Triangle(a, b, c);
                Triangle(a, c, d);
            }

            public void Tetrahedron(Vector3 centre, float size, Quaternion rotation, Vector3 velocity)
            {
                _centre = centre;
                _velocity = velocity;
                Vector3 a = centre + (rotation * new Vector3(0f, size, 0f));
                Vector3 b = centre + (rotation * new Vector3(size * 0.94f, -size * 0.33f, 0f));
                Vector3 c = centre + (rotation * new Vector3(-size * 0.47f, -size * 0.33f, size * 0.82f));
                Vector3 d = centre + (rotation * new Vector3(-size * 0.47f, -size * 0.33f, -size * 0.82f));
                Triangle(a, b, c);
                Triangle(a, c, d);
                Triangle(a, d, b);
                Triangle(b, d, c);
                Reset();
            }

            public void Octahedron(Vector3 centre, float size, Vector3 velocity)
            {
                _centre = centre;
                _velocity = velocity;
                Vector3 up = centre + (Vector3.up * size);
                Vector3 down = centre + (Vector3.down * size);
                Vector3[] around =
                {
                    centre + (Vector3.right * size), centre + (Vector3.forward * size),
                    centre + (Vector3.left * size), centre + (Vector3.back * size),
                };

                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = around[i];
                    Vector3 b = around[(i + 1) % 4];
                    Triangle(up, b, a);
                    Triangle(down, a, b);
                }

                Reset();
            }

            public void Cone(Vector3 foot, Vector3 tip, float radius, int sides, Vector3 centre)
            {
                _centre = centre;
                Vector3 axis = (tip - foot).normalized;
                Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 other = Vector3.Cross(axis, side);

                for (int i = 0; i < sides; i++)
                {
                    float a0 = i / (float)sides * Mathf.PI * 2f;
                    float a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                    Vector3 p0 = foot + (((side * Mathf.Cos(a0)) + (other * Mathf.Sin(a0))) * radius);
                    Vector3 p1 = foot + (((side * Mathf.Cos(a1)) + (other * Mathf.Sin(a1))) * radius);
                    Triangle(p0, p1, tip);
                    Triangle(p1, p0, foot);
                }

                Reset();
            }

            private void Reset()
            {
                _centre = Vector3.zero;
                _velocity = Vector3.zero;
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.indexFormat = _positions.Count > 65000
                    ? UnityEngine.Rendering.IndexFormat.UInt32
                    : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(_positions);
                mesh.SetNormals(_normals);
                mesh.SetUVs(1, _centres);
                mesh.SetUVs(2, _velocities);
                mesh.SetTriangles(_triangles, 0);
                mesh.bounds = Wide;
                return mesh;
            }
        }
    }
}
