using System;
using System.Collections.Generic;
using Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace View
{
    public sealed class OrderMarks
    {
        public const int CountdownTicks = 3 * Match.TicksPerSecond;

        public const int StrikeTicks = 24;

        public const int SlowTicks = 36;

        public const int StripTicks = 36;

        public const float Lift = 0.08f;

        public const float RimBand = 0.1f;

        public const float ClosingBand = 0.16f;

        public const float CountdownLift = 0.12f;

        public const float CountdownAlpha = 0.95f;

        private static readonly int OverlayColour = Shader.PropertyToID("_Color");

        private static readonly int OverlayRim = Shader.PropertyToID("_Rim");

        private static readonly int OverlayDepthTest = Shader.PropertyToID("_ZTest");

        private readonly HexMap _map;

        private readonly PlacedOrder[] _orders;

        private readonly Vector3[] _at;

        private readonly float[] _diameter;

        private readonly Part[][] _parts;

        private readonly List<Mesh> _meshes = new List<Mesh>();

        private readonly List<Material> _materials = new List<Material>();

        private readonly GameObject _root;

        public OrderMarks(Transform parent, HexMap map, IReadOnlyList<PlacedOrder> orders, int finalTick)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));

            var kept = new List<PlacedOrder>();

            foreach (PlacedOrder order in orders ?? Array.Empty<PlacedOrder>())
            {
                if (order.Tick < finalTick)
                {
                    kept.Add(order);
                }
            }

            _orders = kept.ToArray();
            _at = new Vector3[_orders.Length];
            _diameter = new float[_orders.Length];
            _parts = new Part[_orders.Length][];
            _root = new GameObject("OrderMarks");
            _root.transform.SetParent(parent, worldPositionStays: false);

            Mesh rim = Keep(VfxMeshes.Ring("OrderRim", 48, 0.05f, RimBand));
            Mesh closing = Keep(VfxMeshes.Ring("OrderClosing", 48, 0.06f, ClosingBand));
            Mesh wave = Keep(VfxMeshes.Ring("OrderWave", 48, 0.06f, 0.12f));
            Mesh disc = Keep(VfxMeshes.Ring("OrderDisc", 48, 0.01f, 0.5f));
            Mesh spikes = Keep(VfxMeshes.Spikes("OrderFrost", 14, 7, 0.45f, 0.12f, 0.04f));
            Mesh broken = Keep(EffectMeshes.BrokenRing(24, 0.035f, 0.025f));
            Mesh shards = Keep(VfxMeshes.Shards("OrderShards", 18, 11, 0.06f, 0.45f, 0.25f, 0.5f));
            Mesh burst = Keep(EffectMeshes.Burst(26, 0.05f));

            for (int index = 0; index < _orders.Length; index++)
            {
                PlacedOrder order = _orders[index];
                Color tint = OrderWords.TintOf(order.Type);

                _at[index] = HexGeometry.ToWorld(order.Column, order.Row, map.LevelAt(order.Column, order.Row)) + (Vector3.up * Lift);
                _diameter[index] = 2f * SimUnits.MetresFromMilliHex(order.Type.RadiusMilliHex + 500);

                var parts = new List<Part>
                {
                    Make("Rim", rim, tint, Role.Rim, overTerrain: true),
                    Make("Closing", closing, tint, Role.Closing, overTerrain: true),
                };

                if (order.Type.Strikes)
                {
                    parts.Add(Make("Flash", disc, Color.Lerp(tint, Color.white, 0.5f), Role.Flash));
                    parts.Add(Make("Burst", burst, tint, Role.Burst));
                }
                else if (order.Type.Payload == BubblePayload.Speed)
                {
                    parts.Add(Make("Wave", wave, tint, Role.Wave));
                    parts.Add(Make("Frost", spikes, Color.Lerp(tint, Color.white, 0.4f), Role.Frost));
                }
                else
                {
                    parts.Add(Make("Broken", broken, tint, Role.Broken));
                    parts.Add(Make("Shards", shards, tint, Role.Shards));
                }

                _parts[index] = parts.ToArray();
            }
        }

        private enum Role
        {
            Rim,
            Closing,
            Flash,
            Burst,
            Wave,
            Frost,
            Broken,
            Shards,
        }

        private sealed class Part
        {
            public Role Role;

            public GameObject Body;

            public Material Material;

            public Color Tint;
        }

        public int Count => _orders.Length;

        public IReadOnlyList<PlacedOrder> Orders => _orders;

        public int CountdownsShown { get; private set; }

        public int EffectsShown { get; private set; }

        public bool CountingDown(int index) => Shown(index, Role.Closing);

        public bool Firing(int index)
        {
            foreach (Part part in _parts[index])
            {
                if (part.Role != Role.Rim && part.Role != Role.Closing && part.Body.activeSelf)
                {
                    return true;
                }
            }

            return false;
        }

        public static int LifeOf(OrderType type) =>
            type.Strikes ? StrikeTicks : type.Payload == BubblePayload.Speed ? SlowTicks : StripTicks;

        public static Sound SoundOf(OrderType type) =>
            type.Strikes ? Sound.Explosion : type.Payload == BubblePayload.Speed ? Sound.Shimmer : Sound.ArcaneHit;

        public bool Heard(int column, int row, out Vector3 at)
        {
            at = HexGeometry.ToWorld(column, row, _map.LevelAt(column, row));

            return _map.IsOnTheGrid(column, row);
        }

        public void Pose(float now)
        {
            CountdownsShown = 0;
            EffectsShown = 0;

            for (int index = 0; index < _orders.Length; index++)
            {
                PlacedOrder order = _orders[index];
                float before = order.Tick - now;
                float age = now - order.Tick;
                int life = LifeOf(order.Type);
                bool counting = before > 0f && before <= CountdownTicks;
                bool firing = age >= 0f && age < life;
                float diameter = _diameter[index];

                if (counting)
                {
                    CountdownsShown++;
                }

                if (firing)
                {
                    EffectsShown++;
                }

                foreach (Part part in _parts[index])
                {
                    switch (part.Role)
                    {
                        case Role.Rim:
                            Show(part, counting, _at[index] + (Vector3.up * CountdownLift), diameter, 1f, CountdownAlpha * (0.6f + (0.4f * Beat(before))));
                            break;

                        case Role.Closing:
                            Show(part, counting, _at[index] + (Vector3.up * CountdownLift), diameter * Mathf.Lerp(0.12f, 1f, before / CountdownTicks), 1f, CountdownAlpha);
                            break;

                        default:
                            Effect(part, firing, _at[index], diameter, age / life);
                            break;
                    }
                }
            }
        }

        private static float Beat(float before)
        {
            float second = before / Match.TicksPerSecond;
            float within = second - Mathf.Floor(second);

            return within > 0.8f ? (within - 0.8f) / 0.2f : 0f;
        }

        private static void Effect(Part part, bool firing, Vector3 at, float diameter, float age)
        {
            float fade = 1f - age;

            switch (part.Role)
            {
                case Role.Flash:
                    Show(part, firing && age < 0.5f, at, diameter, 1f, 0.8f * (1f - (age * 2f)));
                    break;

                case Role.Burst:
                    Show(part, firing, at, diameter * Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(age)), 1.2f, fade);
                    break;

                case Role.Wave:
                    Show(part, firing, at, diameter * Mathf.Lerp(0.15f, 1f, Mathf.Sqrt(age)), 1f, fade);
                    break;

                case Role.Frost:
                    Show(part, firing, at, diameter * 0.9f, Mathf.Lerp(0.2f, 1f, Mathf.Min(1f, age * 4f)), fade);
                    break;

                case Role.Broken:
                    Show(part, firing, at, diameter * Mathf.Lerp(0.9f, 1.15f, age), 1f, fade);
                    part.Body.transform.localRotation = Quaternion.Euler(0f, 40f * age, 0f);
                    break;

                case Role.Shards:
                    Show(part, firing, at, diameter * Mathf.Lerp(0.3f, 1.1f, age), 1f, fade);
                    break;
            }
        }

        private static void Show(Part part, bool shown, Vector3 at, float diameter, float height, float alpha)
        {
            if (part.Body.activeSelf != shown)
            {
                part.Body.SetActive(shown);
            }

            if (!shown)
            {
                return;
            }

            part.Body.transform.position = at;
            part.Body.transform.localScale = new Vector3(diameter, diameter * height, diameter);
            ViewMaterials.Paint(part.Material, ChromeTheme.Fade(part.Tint, Mathf.Clamp01(alpha) * part.Tint.a));
        }

        private bool Shown(int index, Role role)
        {
            foreach (Part part in _parts[index])
            {
                if (part.Role == role)
                {
                    return part.Body.activeSelf;
                }
            }

            return false;
        }

        private Mesh Keep(Mesh mesh)
        {
            _meshes.Add(mesh);

            return mesh;
        }

        public bool DrawnOverTerrain(int index) => Overlaid(index, Role.Rim) && Overlaid(index, Role.Closing);

        private static Material OverTerrain(string name, Color tint)
        {
            Material material = GlowPaint.Fallback();

            if (material == null)
            {
                return ViewMaterials.Translucent(name, tint);
            }

            material.name = name;
            material.SetColor(OverlayColour, tint);
            material.SetFloat(OverlayRim, 0f);
            material.SetFloat(OverlayDepthTest, (float)CompareFunction.Always);
            material.renderQueue = (int)RenderQueue.Overlay;

            return material;
        }

        private bool Overlaid(int index, Role role)
        {
            foreach (Part part in _parts[index])
            {
                if (part.Role == role)
                {
                    return part.Material.HasProperty(OverlayDepthTest)
                        && Mathf.Approximately(part.Material.GetFloat(OverlayDepthTest), (float)CompareFunction.Always);
                }
            }

            return false;
        }

        private Part Make(string name, Mesh mesh, Color tint, Role role, bool overTerrain = false)
        {
            var body = new GameObject("Order" + name);
            body.transform.SetParent(_root.transform, worldPositionStays: false);
            body.AddComponent<MeshFilter>().sharedMesh = mesh;

            Material material = overTerrain ? OverTerrain("Order" + name, tint) : ViewMaterials.Translucent("Order" + name, tint);
            _materials.Add(material);

            var renderer = body.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            body.SetActive(false);

            return new Part { Role = role, Body = body, Material = material, Tint = tint };
        }

        public void Destroy()
        {
            foreach (Material material in _materials)
            {
                Release(material);
            }

            foreach (Mesh mesh in _meshes)
            {
                Release(mesh);
            }

            Release(_root);
        }

        private static void Release(UnityEngine.Object thing)
        {
            if (thing == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(thing);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(thing);
            }
        }
    }
}
