using System;
using UnityEditor;
using UnityEngine;

namespace RuneDefense.Editor
{
    public static class MiniatureAssets
    {
        private const string Root = "Assets/_Project/Art/Models/Miniatures/";
        private const string MaterialRoot = "Assets/_Project/Art/Materials/";

        /// <summary>Instance of the miniature model with the shared palette material.</summary>
        public static GameObject Create(string name) => Create(name, name, null);

        /// <summary>
        /// Instance of a miniature model under a new root name; a tint gives it its own palette material
        /// (multiplied colour plus a faint glow in the same colour), used by fusion hybrids.
        /// </summary>
        public static GameObject Create(string rootName, string model, Color? tint)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + model + ".fbx");
            if (source == null) throw new InvalidOperationException("Missing miniature: " + model);
            var root = new GameObject(rootName);
            var visual = UnityEngine.Object.Instantiate(source, root.transform);
            visual.name = "Visual";
            var material = tint.HasValue ? TintedMaterial(rootName, tint.Value) : PaletteMaterial();
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return root;
        }

        /// <summary>The painted-miniature shader every lit object uses (ADR-024).</summary>
        public static Shader PaintedShader => Shader.Find("RuneDefense/Miniature") ?? Shader.Find("Universal Render Pipeline/Lit");

        private static Material PaletteMaterial()
        {
            const string path = MaterialRoot + "MiniaturePalette.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(PaintedShader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = PaintedShader;
            material.SetFloat("_GroundShade", 1f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "RunePalette.png"));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", .15f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material TintedMaterial(string key, Color tint)
        {
            var path = MaterialRoot + "MiniaturePalette_" + key + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(PaintedShader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = PaintedShader;
            material.SetFloat("_EmissionMapStrength", 1f);
            material.SetFloat("_GroundShade", 1f);
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "RunePalette.png");
            material.SetTexture("_BaseMap", palette);
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Smoothness", .3f);
            material.SetTexture("_EmissionMap", palette);
            material.SetColor("_EmissionColor", tint * .3f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
