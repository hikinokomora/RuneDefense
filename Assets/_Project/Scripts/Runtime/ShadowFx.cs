using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Contact shadows that darken the real table through passthrough (RuneDefense/ContactShadow): under the
    /// board, under a figurine hanging from the hand, under the dragon. The material lives in Resources so the
    /// shader ships in the build.
    /// </summary>
    public static class ShadowFx
    {
        private const string ResourcePath = "Fx/ContactShadow";
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private static readonly int InnerId = Shader.PropertyToID("_Inner");
        private static Material s_material;
        private static MaterialPropertyBlock s_block;

        public static Material Material
        {
            get
            {
                if (s_material == null) s_material = Resources.Load<Material>(ResourcePath);
                return s_material;
            }
        }

        /// <summary>Shadow quad on the parent's XZ plane; size in parent units, inner = solid core share (0-1).</summary>
        public static Renderer Create(Transform parent, string name, Vector3 local, Vector2 size, Vector2 inner, float strength)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = new Vector3(size.x, 1f, size.y);
            go.AddComponent<MeshFilter>().sharedMesh = UiMesh.Quad();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Set(renderer, inner, strength);
            if (Material == null) go.SetActive(false);
            return renderer;
        }

        public static void Set(Renderer renderer, Vector2 inner, float strength)
        {
            if (renderer == null) return;
            if (s_block == null) s_block = new MaterialPropertyBlock();
            s_block.Clear();
            s_block.SetFloat(StrengthId, strength);
            s_block.SetVector(InnerId, new Vector4(inner.x * 0.5f, inner.y * 0.5f, 0f, 0f));
            renderer.SetPropertyBlock(s_block);
        }
    }
}
