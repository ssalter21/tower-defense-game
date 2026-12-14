using UnityEngine;

namespace View
{
    public static class GlowPaint
    {
        public const string ShaderName = "View/Glow";

        private static readonly int ColourId = Shader.PropertyToID("_Color");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        private static readonly int AgeId = Shader.PropertyToID("_Age");
        private static readonly int GravityId = Shader.PropertyToID("_Gravity");
        private static readonly int ShrinkId = Shader.PropertyToID("_Shrink");
        private static readonly int BaseColourId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private static MaterialPropertyBlock _block;

        private static MaterialPropertyBlock Block => _block ??= new MaterialPropertyBlock();

        public static Material Fallback()
        {
            Shader shader = Shader.Find(ShaderName);

            return shader == null ? null : new Material(shader) { name = "Glow (made)" };
        }

        public static void Paint(
            Renderer renderer,
            Color colour,
            float fade,
            float dissolve = 0f,
            float age = 0f,
            float gravity = 0f,
            float shrink = 1f)
        {
            MaterialPropertyBlock block = Block;
            block.Clear();
            block.SetColor(ColourId, colour);
            block.SetFloat(FadeId, Mathf.Clamp01(fade));
            block.SetFloat(DissolveId, Mathf.Clamp01(dissolve));
            block.SetFloat(AgeId, age);
            block.SetFloat(GravityId, gravity);
            block.SetFloat(ShrinkId, shrink);
            renderer.SetPropertyBlock(block);
        }

        public static void Tint(Renderer renderer, Color baseColour, Color emission)
        {
            MaterialPropertyBlock block = Block;
            block.Clear();
            block.SetColor(BaseColourId, baseColour);
            block.SetColor(EmissionId, emission);
            renderer.SetPropertyBlock(block);
        }

        public static void Untint(Renderer renderer)
        {
            Block.Clear();
            renderer.SetPropertyBlock(Block);
        }

        public static Color Hdr(Color colour, float intensity) =>
            new Color(colour.r * intensity, colour.g * intensity, colour.b * intensity, colour.a);

        public static MeshRenderer Piece(Transform parent, string name, Mesh mesh, Material material)
        {
            var piece = new GameObject(name);
            piece.transform.SetParent(parent, worldPositionStays: false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        public static GameObject Model(Transform parent, GameObject model, float scale)
        {
            var holder = new GameObject(model.name);
            holder.transform.SetParent(parent, worldPositionStays: false);
            GameObject instance = Object.Instantiate(model, holder.transform, false);
            instance.transform.localScale *= scale;

            foreach (Collider collider in instance.GetComponentsInChildren<Collider>())
            {
                Object.Destroy(collider);
            }

            var bounds = new Bounds();
            bool first = true;

            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null)
                {
                    continue;
                }

                Bounds local = filter.sharedMesh.bounds;
                Matrix4x4 toHolder = holder.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;

                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = toHolder.MultiplyPoint3x4(local.center + Vector3.Scale(
                        local.extents,
                        new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1)));

                    if (first)
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(point);
                    }
                }

                filter.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Vector3 size = bounds.size;
            Quaternion along = size.y >= size.x && size.y >= size.z
                ? Quaternion.FromToRotation(Vector3.up, Vector3.forward)
                : size.x >= size.z
                    ? Quaternion.FromToRotation(Vector3.right, Vector3.forward)
                    : Quaternion.identity;

            instance.transform.localRotation = along * instance.transform.localRotation;
            instance.transform.localPosition = along * -bounds.center;

            return holder;
        }
    }
}
