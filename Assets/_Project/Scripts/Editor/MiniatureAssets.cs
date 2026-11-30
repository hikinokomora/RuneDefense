using System;
using UnityEditor;
using UnityEngine;

namespace RuneDefense.Editor
{
    public static class MiniatureAssets
    {
        private const string Root = "Assets/_Project/Art/Models/Miniatures/";
        public static GameObject Create(string name)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + name + ".fbx");
            if (source == null) throw new InvalidOperationException("Missing miniature: " + name);
            var root = new GameObject(name);
            var visual = UnityEngine.Object.Instantiate(source, root.transform);
            visual.name = "Visual";
            var material = PaletteMaterial();
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return root;
        }

        private static Material PaletteMaterial()
        {
            const string path = "Assets/_Project/Art/Materials/MiniaturePalette.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "RunePalette.png"));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", .15f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
