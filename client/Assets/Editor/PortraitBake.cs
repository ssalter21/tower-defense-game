using System.Collections.Generic;
using System.IO;
using Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace View.Editor
{
    /// <summary>
    /// Bakes one portrait per live row of <c>content/units.txt</c> into
    /// <see cref="RosterThumbnails.Folder"/>. See ADR-0070.
    /// </summary>
    public static class PortraitBake
    {
        private const float ViewYawDegrees = 215f;

        private const float ViewPitchDegrees = 10f;

        private const float KneeShare = 0.22f;

        private const float HeadMarginShare = 0.08f;

        private const int Supersample = 4;

        private const int MeasureSize = 512;

        private const string LogPrefix = "[portrait] ";

        [MenuItem("Tools/Bake roster portraits")]
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.38f, 0.42f, 1f);

            MatchArt art = MatchSceneBuilder.Art();
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", RosterThumbnails.Folder));

            Directory.CreateDirectory(folder);

            var host = new GameObject("PortraitBakeRoot");
            var written = new List<string>();

            try
            {
                Camera camera = MakeCamera(host.transform);
                MakeLights(host.transform, camera.transform.rotation);

                foreach (UnitType type in types.Types)
                {
                    var stand = new GameObject(type.Label);
                    stand.transform.SetParent(host.transform, worldPositionStays: false);

                    try
                    {
                        GameObject model = Build(stand, type, art);
                        Frame(camera, model, stand, type);

                        string assetPath = RosterThumbnails.AssetPath(type.Id);
                        File.WriteAllBytes(
                            Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath)),
                            Bake(camera));
                        written.Add(assetPath);
                    }
                    finally
                    {
                        Object.DestroyImmediate(stand);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (string assetPath in written)
            {
                Configure(assetPath);
                Debug.Log(LogPrefix + "wrote " + assetPath);
            }

            Debug.Log(LogPrefix + written.Count + " portrait(s) baked into " + RosterThumbnails.Folder);
        }

        private static GameObject Build(GameObject stand, UnitType type, MatchArt art)
        {
            UnitArt unit = art.ArtFor(type.Id);

            if (type.Role == UnitRole.Placed)
            {
                ArmedRosterCapture.BuildTower(stand, type.Id, type, unit, 0f);
                return stand.GetComponent<TowerView>().Model;
            }

            ArmedRosterCapture.BuildCreep(
                stand, unit, art.WalkClipFor(type.Id), art.DeathClipFor(type.Id), 0.25f);

            return stand.GetComponent<CreepView>().Model;
        }

        private static List<Renderer> Body(GameObject model, GameObject stand)
        {
            var held = new List<Transform>();

            foreach (string bone in new[] { WeaponSocket.MeleeHand, WeaponSocket.OffHand })
            {
                Transform socket = WeaponSocket.FindBone(stand, bone);

                if (socket != null)
                {
                    held.Add(socket);
                }
            }

            var body = new List<Renderer>();

            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(false))
            {
                if (renderer.enabled && !held.Exists(socket => renderer.transform.IsChildOf(socket)))
                {
                    body.Add(renderer);
                }
            }

            if (body.Count == 0)
            {
                throw new IOException("Nothing drawn for the body of " + stand.name + "; there is no portrait to frame.");
            }

            return body;
        }

        private static void Frame(Camera camera, GameObject model, GameObject stand, UnitType type)
        {
            List<Renderer> body = Body(model, stand);
            var others = new List<Renderer>();

            foreach (Renderer renderer in stand.GetComponentsInChildren<Renderer>(false))
            {
                if (renderer.enabled && !body.Contains(renderer))
                {
                    others.Add(renderer);
                    renderer.enabled = false;
                }
            }

            Bounds loose = body[0].bounds;

            foreach (Renderer renderer in body)
            {
                loose.Encapsulate(renderer.bounds);
            }

            Transform eye = camera.transform;
            eye.rotation = Quaternion.Euler(ViewPitchDegrees, ViewYawDegrees, 0f);

            float reach = loose.extents.magnitude * 1.1f;
            Vector3 centre = loose.center;
            float centreAcross = Vector3.Dot(centre, eye.right);
            float centreUp = Vector3.Dot(centre, eye.up);

            camera.orthographicSize = reach;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = reach * 8f;
            eye.position = centre - eye.forward * (reach * 4f);

            Color[] overBlack = Render(camera, MeasureSize, Color.black);
            Color[] overWhite = Render(camera, MeasureSize, Color.white);

            foreach (Renderer renderer in others)
            {
                renderer.enabled = true;
            }

            int top = -1;
            int bottom = MeasureSize;

            for (int at = 0; at < overBlack.Length; at++)
            {
                if (Covered(overBlack[at], overWhite[at]) > 0.1f)
                {
                    int row = at / MeasureSize;
                    top = Mathf.Max(top, row);
                    bottom = Mathf.Min(bottom, row);
                }
            }

            if (top < 0)
            {
                throw new IOException("The body of " + stand.name + " rendered nothing; there is no portrait to frame.");
            }

            float perPixel = reach * 2f / MeasureSize;
            float Up(float row) => centreUp + (row - MeasureSize * 0.5f) * perPixel;
            float Across(float column) => centreAcross + (column - MeasureSize * 0.5f) * perPixel;

            float highest = Up(top + 1);
            float lowest = Up(bottom);
            float knees = lowest + (highest - lowest) * KneeShare;
            int kneeRow = Mathf.FloorToInt((knees - centreUp) / perPixel + MeasureSize * 0.5f);

            int left = MeasureSize;
            int right = -1;

            for (int at = 0; at < overBlack.Length; at++)
            {
                if (at / MeasureSize >= kneeRow && Covered(overBlack[at], overWhite[at]) > 0.1f)
                {
                    int column = at % MeasureSize;
                    left = Mathf.Min(left, column);
                    right = Mathf.Max(right, column);
                }
            }

            float window = (highest - knees) / (1f - HeadMarginShare);
            float middleAcross = (Across(left) + Across(right + 1)) * 0.5f;
            float middleUp = knees + window * 0.5f;
            float depth = Vector3.Dot(centre, eye.forward);

            camera.orthographicSize = window * 0.5f;
            eye.position = eye.right * middleAcross + eye.up * middleUp + eye.forward * (depth - reach * 4f);

            Debug.Log(
                LogPrefix + "unit " + type.Id + " " + type.Label + ": body " + (highest - lowest).ToString("F2")
                + " tall, window " + window.ToString("F2"));
        }

        private static float Covered(Color black, Color white) =>
            Mathf.Clamp01(1f - ((white.r - black.r) + (white.g - black.g) + (white.b - black.b)) / 3f);

        private static Camera MakeCamera(Transform parent)
        {
            var holder = new GameObject("PortraitCamera");
            holder.transform.SetParent(parent, worldPositionStays: false);
            holder.transform.rotation = Quaternion.Euler(ViewPitchDegrees, ViewYawDegrees, 0f);

            Camera camera = holder.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowHDR = true;
            camera.allowMSAA = false;
            camera.aspect = 1f;

            return camera;
        }

        private static void MakeLights(Transform parent, Quaternion view)
        {
            Vector3 viewEuler = view.eulerAngles;

            Light key = Directional(parent, "Key", new Color(1f, 0.96f, 0.9f, 1f), 1.35f,
                Quaternion.Euler(35f, viewEuler.y + 45f, 0f));
            Directional(parent, "Rim", new Color(0.8f, 0.92f, 1f, 1f), 1.6f,
                Quaternion.Euler(20f, viewEuler.y + 180f - 40f, 0f));
            Directional(parent, "Fill", new Color(0.75f, 0.85f, 0.95f, 1f), 0.35f,
                Quaternion.Euler(10f, viewEuler.y - 50f, 0f));

            RenderSettings.sun = key;
        }

        private static Light Directional(Transform parent, string name, Color color, float intensity, Quaternion aim)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, worldPositionStays: false);
            holder.transform.rotation = aim;

            Light light = holder.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;

            return light;
        }

        private static byte[] Bake(Camera camera)
        {
            int large = RosterThumbnails.Size * Supersample;

            Color[] overBlack = Render(camera, large, Color.black);
            Color[] overWhite = Render(camera, large, Color.white);

            int size = RosterThumbnails.Size;
            var pixels = new Color32[size * size];
            float share = 1f / (Supersample * Supersample);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float alpha = 0f;
                    var premultiplied = Vector3.zero;

                    for (int dy = 0; dy < Supersample; dy++)
                    {
                        for (int dx = 0; dx < Supersample; dx++)
                        {
                            int at = (y * Supersample + dy) * large + x * Supersample + dx;
                            Color black = overBlack[at];
                            Color white = overWhite[at];

                            alpha += Covered(black, white);
                            premultiplied += new Vector3(
                                Mathf.Max(0f, black.r), Mathf.Max(0f, black.g), Mathf.Max(0f, black.b));
                        }
                    }

                    alpha *= share;
                    premultiplied *= share;

                    if (alpha < 1f / 255f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    pixels[y * size + x] = new Color32(
                        Encode(premultiplied.x / alpha),
                        Encode(premultiplied.y / alpha),
                        Encode(premultiplied.z / alpha),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                }
            }

            var portrait = new Texture2D(size, size, TextureFormat.RGBA32, false);

            try
            {
                portrait.SetPixels32(pixels);
                portrait.Apply();

                return portrait.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(portrait);
            }
        }

        private static byte Encode(float linear) =>
            (byte)Mathf.RoundToInt(Mathf.Clamp01(Mathf.LinearToGammaSpace(Mathf.Clamp01(linear))) * 255f);

        private static Color[] Render(Camera camera, int size, Color background)
        {
            var target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            camera.backgroundColor = background;
            camera.targetTexture = target;

            camera.Render();
            camera.Render();

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;

            var frame = new Texture2D(size, size, TextureFormat.RGBAFloat, false, linear: true);

            try
            {
                frame.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                frame.Apply();

                return frame.GetPixels();
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(frame);
            }
        }

        private static void Configure(string assetPath)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = RosterThumbnails.Size;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = false;

            importer.SaveAndReimport();
        }
    }
}
