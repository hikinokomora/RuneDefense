using UnityEditor;
using UnityEngine;

namespace RuneDefense.Editor
{
    public sealed class MiniatureImportRules : AssetPostprocessor
    {
        private bool IsMiniature => assetPath.StartsWith("Assets/_Project/Art/Models/Miniatures/");
        private void OnPreprocessModel()
        {
            if (!IsMiniature) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
        }
        private void OnPreprocessTexture()
        {
            if (!IsMiniature) return;
            var importer = (TextureImporter)assetImporter;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.sRGBTexture = true;
        }
    }
}
