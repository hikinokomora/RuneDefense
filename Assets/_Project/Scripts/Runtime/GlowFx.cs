using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Fake light pools: flat additive discs with the RuneDefense/Glow shader instead of realtime lights
    /// (no extra light passes on Quest). The material lives in Resources so the shader ships in the build.
    /// </summary>
    public static class GlowFx
    {
        private const string ResourcePath = "Fx/Glow";
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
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

        /// <summary>Glow disc lying on the local XZ plane of the parent; diameter in parent units.</summary>
        public static Renderer Create(Transform parent, string name, Vector3 local, float diameter, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = new Vector3(diameter, 1f, diameter);
            go.AddComponent<MeshFilter>().sharedMesh = UiMesh.Disc();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            SetColor(renderer, color);
            if (Material == null) go.SetActive(false);
            return renderer;
        }

        public static void SetColor(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            if (s_block == null) s_block = new MaterialPropertyBlock();
            s_block.Clear();
            s_block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(s_block);
        }
    }
}
