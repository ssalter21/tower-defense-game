using Sim;
using UnityEngine;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class Horizon : MonoBehaviour
    {
        /// <summary>The skybox this horizon put on the scene, or null.</summary>
        public Material Sky { get; private set; }

        public MeshRenderer Water { get; private set; }

        public float WaterHeight { get; private set; }

        public float Radius { get; private set; }

        public Vector3 Middle { get; private set; }

        private Material _paintedWater;

        /// <summary>
        /// Builds a horizon under <paramref name="parent"/> and hangs it around
        /// <paramref name="map"/>.
        /// </summary>
        /// <remarks>
        /// Both materials are optional and separately so. A checkout with
        /// neither draws exactly what this project drew before there was a
        /// horizon at all, which is what keeps a test that builds a root from
        /// nothing working.
        /// </remarks>
        public static Horizon Build(
            Transform parent,
            HexMap map,
            Bounds board,
            DressingSettings settings,
            Material sky = null,
            Material water = null,
            SkySettings look = default,
            SceneryModels scenery = null)
        {
            var host = new GameObject("Horizon");
            host.transform.SetParent(parent, worldPositionStays: false);

            AmbientClock.Write(0f);
            host.AddComponent<AmbientClock>();

            var horizon = host.AddComponent<Horizon>();
            horizon.Raise(map, board, settings, sky, water, look.OrDefault());
            horizon.SetPieces(scenery, board);

            return horizon;
        }

        /// <summary>
        /// Points a camera at the sky this horizon built, or leaves it clearing
        /// to the flat colour where there is no sky.
        /// </summary>
        /// <remarks>
        /// Separate from <see cref="Build"/> because the camera is framed on
        /// the floor and so cannot exist before it, and the horizon is sized off
        /// the floor too. Whoever builds both says which camera looks at which
        /// sky rather than either guessing.
        /// </remarks>
        public void Frame(Camera camera)
        {
            if (camera == null)
            {
                return;
            }

            camera.clearFlags = Sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        }

        /// <summary>
        /// Takes the tinted sky back off the scene and out of memory.
        /// </summary>
        /// <remarks>
        /// The copy made in <see cref="Dome"/> belongs to nothing else, and a
        /// tool that builds seven boards in one editor session would otherwise
        /// leave six skies behind it.
        /// </remarks>
        private void OnDestroy()
        {
            // The haze went on with this horizon and comes off with it. Fog is
            // scene-wide, so a tool that builds one board after another would
            // otherwise leave the last one's air over the next one's board.
            RenderSettings.fog = false;

            Discard(_paintedWater);
            _paintedWater = null;

            if (Sky == null)
            {
                return;
            }

            if (ReferenceEquals(RenderSettings.skybox, Sky))
            {
                RenderSettings.skybox = null;
            }

            Discard(Sky);
            Sky = null;
        }

        private static void Discard(Object made)
        {
            if (made == null)
            {
                return;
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

        private void Raise(
            HexMap map,
            Bounds board,
            DressingSettings settings,
            Material sky,
            Material water,
            SkySettings look)
        {
            DressingSettings dressing = settings ?? DressingSettings.Default;

            // Centred on the board and not on the origin. Cell 0,0 is at the
            // world origin and the grid runs east and south off it, so the
            // middle of a board is a good twenty metres from the object
            // everything hangs off. It barely shows on a disc this wide, and it
            // is still the board the plain is meant to be laid around.
            Middle = new Vector3(board.center.x, 0f, board.center.z);

            WaterHeight = WaterLook.SurfaceHeight(Floor(map), dressing.RimDrop);
            Radius = Mathf.Min(
                Reach(map) * SceneFraming.HorizonReachFactor,
                SceneFraming.CameraFarClip * SceneFraming.HorizonFarClipShare);

            Sky = Dome(sky, look);
            Water = Sea(water, look);

            Haze(map, look);
            Ambient(look);
        }

        private static void Ambient(SkySettings look)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.Zenith * SceneFraming.AmbientSkyShare;
            RenderSettings.ambientEquatorColor = look.Haze * SceneFraming.AmbientHazeShare;
            RenderSettings.ambientGroundColor = look.Land * SceneFraming.AmbientLandShare;
            RenderSettings.ambientIntensity = 1f;
        }

        /// <summary>
        /// Puts the skybox on the scene, tinted to the preset's own sky.
        /// </summary>
        /// <remarks>
        /// <b>The procedural skybox and not a painted one</b>, because a
        /// cubemap is six textures somebody has to author, licence and commit,
        /// and the thing being asked for is a graded blue with a sun in it.
        /// Unity's built-in one is that, it takes the sun's direction from the
        /// scene's own directional light so the bright part of the sky is never
        /// on the wrong side, and it is four numbers in a diff rather than a
        /// six-megabyte binary.
        /// </remarks>
        private Material Dome(Material supplied, SkySettings look)
        {
            // A copy where the material came from the scene, so tinting one
            // board's sky does not edit the committed asset and leave the
            // checkout dirty -- the same reason PrototypeCapture copies the tile
            // material before re-skinning it. Where there was no asset the one
            // built here is already nobody else's, and copying it again would
            // just be a second material to free.
            Material tinted = supplied != null
                ? new Material(supplied) { name = supplied.name + " (framed)" }
                : SkyMaterial.Create("Sky");

            if (tinted == null)
            {
                return null;
            }

            SkyMaterial.Tint(tinted, look);

            RenderSettings.skybox = tinted;

            return tinted;
        }

        private static readonly (SceneryGroup Group, int Variant, float Bearing, float Reach, float Scale, float Turn, float Sink)[] Islets =
        {
            (SceneryGroup.Peak, 6, 296f, 24f, 2.6f, 20f, 0.4f),
            (SceneryGroup.RimProp, 1, 292f, 6f, 9f, 140f, 0.05f),
            (SceneryGroup.Peak, 7, 28f, 28f, 2.8f, 200f, 0.4f),
            (SceneryGroup.Peak, 0, 66f, 16f, 1.6f, 75f, 0.45f),
            (SceneryGroup.RimProp, 0, 82f, 6f, 10f, 10f, 0.05f),
            (SceneryGroup.RimProp, 3, 104f, 11f, 7f, 260f, 0.05f),
            (SceneryGroup.Peak, 5, 128f, 20f, 2.4f, 95f, 0.4f),
            (SceneryGroup.RimProp, 2, 238f, 7f, 9f, 300f, 0.05f),
            (SceneryGroup.Peak, 1, 262f, 14f, 1.5f, 160f, 0.45f),
            (SceneryGroup.Peak, 3, 352f, 40f, 3.4f, 45f, 0.4f),
            (SceneryGroup.RimProp, 4, 166f, 5f, 6f, 30f, 0.05f),
        };

        public Transform Islands { get; private set; }

        private void SetPieces(SceneryModels scenery, Bounds board)
        {
            if (scenery == null || scenery.Surface == null)
            {
                return;
            }

            var host = new GameObject("Islands");
            host.transform.SetParent(transform, worldPositionStays: false);
            Islands = host.transform;

            foreach (var islet in Islets)
            {
                Mesh mesh = scenery.MeshFor(islet.Group, islet.Variant);

                if (mesh == null)
                {
                    continue;
                }

                Vector3 bearing = Quaternion.Euler(0f, islet.Bearing, 0f) * Vector3.forward;
                var at = new Vector3(
                    Middle.x + (bearing.x * (board.extents.x + islet.Reach)),
                    WaterHeight - (islet.Sink * islet.Scale),
                    Middle.z + (bearing.z * (board.extents.z + islet.Reach)));

                var piece = new GameObject(mesh.name);
                piece.transform.SetParent(host.transform, worldPositionStays: false);
                piece.transform.localPosition = at;
                piece.transform.localRotation = Quaternion.Euler(0f, islet.Turn, 0f);
                piece.transform.localScale = Vector3.one * islet.Scale;
                piece.AddComponent<MeshFilter>().sharedMesh = mesh;

                var renderer = piece.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = scenery.Surface;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
        }

        private MeshRenderer Sea(Material supplied, SkySettings look)
        {
            Material material = supplied != null
                ? new Material(supplied) { name = supplied.name + " (painted)" }
                : WaterLook.Fallback();

            if (material == null)
            {
                return null;
            }

            WaterLook.Paint(material, look);
            _paintedWater = material;

            var sea = new GameObject("Water");
            sea.transform.SetParent(transform, worldPositionStays: false);
            sea.transform.localPosition = Middle + (Vector3.up * WaterHeight);

            sea.AddComponent<MeshFilter>().sharedMesh = Disc(Radius);

            var renderer = sea.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            renderer.sharedMaterial = material;

            return renderer;
        }

        /// <summary>
        /// Turns on the distance haze, measured off the board rather than off
        /// the plain.
        /// </summary>
        /// <remarks>
        /// <b>Off the board, because the board is what the fog must not
        /// touch.</b> Tying the near plane to the plain's radius would put the
        /// far corner of a small map into the haze on one board and not on
        /// another, and a player reading the level a tile stands on should never
        /// be doing it through fog. Starting a board-and-a-half out means every
        /// hex is clear at every dolly stop and only the land beyond them
        /// fades.
        /// </remarks>
        private void Haze(HexMap map, SkySettings look)
        {
            float board = Reach(map);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = look.Haze;
            RenderSettings.fogStartDistance = board * SceneFraming.HazeNearBoards;
            RenderSettings.fogEndDistance = Mathf.Min(
                board * SceneFraming.HazeFarBoards, Radius * SceneFraming.HazeShareOfRadius);
        }

        /// <summary>
        /// The lowest level anything on the map stands at. What the plain is
        /// hung under.
        /// </summary>
        private static int Floor(HexMap map)
        {
            int lowest = int.MaxValue;

            for (int row = 0; row < map.Height; row++)
            {
                for (int column = 0; column < map.Width; column++)
                {
                    lowest = Mathf.Min(lowest, map.LevelAt(column, row));
                }
            }

            return lowest == int.MaxValue ? 0 : lowest;
        }

        /// <summary>How far it is across the board, corner to corner, in metres.</summary>
        private static float Reach(HexMap map) =>
            Mathf.Max(
                1f,
                new Vector2(
                    map.Width * HexGeometry.AcrossFlats,
                    map.Height * HexGeometry.PointToPoint * 0.75f).magnitude);

        private static Mesh Disc(float radius)
        {
            const int Segments = 160;
            const float FirstRing = 1.2f;
            const float Growth = 1.045f;

            var rings = new System.Collections.Generic.List<float> { 0f };
            float step = FirstRing;

            for (float reach = FirstRing; reach < radius; reach += step, step *= Growth)
            {
                rings.Add(reach);
            }

            rings.Add(radius);

            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();

            vertices.Add(Vector3.zero);

            for (int ring = 1; ring < rings.Count; ring++)
            {
                float twist = (ring % 2) * 0.5f;

                for (int segment = 0; segment < Segments; segment++)
                {
                    float angle = (segment + twist) * Mathf.PI * 2f / Segments;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * rings[ring], 0f, Mathf.Sin(angle) * rings[ring]));
                }
            }

            for (int segment = 0; segment < Segments; segment++)
            {
                triangles.Add(0);
                triangles.Add(1 + ((segment + 1) % Segments));
                triangles.Add(1 + segment);
            }

            for (int ring = 1; ring < rings.Count - 1; ring++)
            {
                int inner = 1 + ((ring - 1) * Segments);
                int outer = inner + Segments;
                bool twisted = ring % 2 == 1;

                for (int segment = 0; segment < Segments; segment++)
                {
                    int next = (segment + 1) % Segments;
                    int a = inner + segment;
                    int b = inner + next;
                    int c = outer + segment;
                    int d = outer + next;

                    if (twisted)
                    {
                        triangles.AddRange(new[] { a, b, d, a, d, c });
                    }
                    else
                    {
                        triangles.AddRange(new[] { a, b, c, b, d, c });
                    }
                }
            }

            var normals = new Vector3[vertices.Count];

            for (int index = 0; index < normals.Length; index++)
            {
                normals[index] = Vector3.up;
            }

            var mesh = new Mesh { name = "Water", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();

            return mesh;
        }
    }
}
