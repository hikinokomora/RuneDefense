using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Runtime material factory. Clones a URP/Lit material that lives in Assets/Resources, so the
    /// shader is guaranteed to be included in the player build (Shader.Find is not reliable there).
    /// </summary>
    public static class MaterialLibrary
    {
        private const string ResourcePath = "Runtime_Lit";
        private static Material _baseMaterial;

        public static Material Create(string name, Color color, float emission = 0f, float smoothness = 0.2f)
        {
            var baseMaterial = LoadBase();
            var material = baseMaterial != null
                ? new Material(baseMaterial)
                : new Material(Shader.Find("Universal Render Pipeline/Lit"));

            material.name = name;
            material.enableInstancing = true;
            RuntimeResources.Track(material);
            material.SetColor(Shader.PropertyToID("_BaseColor"), color);
            material.SetFloat("_Smoothness", smoothness);

            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }

            return material;
        }

        private static Material LoadBase()
        {
            if (_baseMaterial != null) return _baseMaterial;
            _baseMaterial = Resources.Load<Material>(ResourcePath);
            return _baseMaterial;
        }
    }
}
