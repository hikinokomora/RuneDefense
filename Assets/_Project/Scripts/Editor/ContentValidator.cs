using System.Collections.Generic;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RuneDefense.Editor
{
    /// <summary>
    /// Pre-build content gate: level data, prefab meshes, materials, triangle budgets and every
    /// serialized reference of project components in the build scenes. BuildScript refuses to build
    /// when this reports anything.
    /// </summary>
    public static class ContentValidator
    {
        private const string DataRoot = "Assets/_Project/Data";
        private const string PrefabRoot = "Assets/_Project/Prefabs";
        private const string ProjectNamespace = "RuneDefense";

        // Triangle budgets from GAMEPLAY.md §11.
        private const int UnitTriangles = 1500;
        private const int EnemyTriangles = 1200;
        private const int CrystalTriangles = 800;

        [MenuItem("Rune Defense/Validate content")]
        public static void ValidateFromMenu()
        {
            var errors = ValidateAll();
            Report(errors);
        }

        public static List<string> ValidateAll()
        {
            var errors = new List<string>(32);
            ValidateLevels(errors);
            ValidatePrefabs(errors);
            foreach (var scene in EditorBuildSettings.scenes)
                if (scene.enabled) ValidateScene(scene.path, errors);
            return errors;
        }

        public static void Report(List<string> errors)
        {
            if (errors.Count == 0)
            {
                Debug.Log("[ContentValidator] OK");
                return;
            }

            for (var i = 0; i < errors.Count; i++) Debug.LogError("[ContentValidator] " + errors[i]);
            Debug.LogError($"[ContentValidator] {errors.Count} problem(s)");
        }

        private static void ValidateLevels(List<string> errors)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:LevelConfig", new[] { DataRoot }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var level = AssetDatabase.LoadAssetAtPath<LevelConfig>(path);
                foreach (var error in LevelValidator.Validate(level)) errors.Add($"{path}: {error}");
                if (level == null || level.waves == null) continue;

                foreach (var wave in level.waves)
                {
                    if (wave == null || wave.groups == null) continue;
                    foreach (var group in wave.groups)
                    {
                        if (group.enemy == null) continue;
                        if (group.enemy.prefab == null || group.enemy.prefab.GetComponent<Enemy>() == null)
                            errors.Add($"{AssetDatabase.GetAssetPath(group.enemy)}: prefab missing or has no Enemy");
                    }
                }
            }

            foreach (var guid in AssetDatabase.FindAssets("t:UnitDefinition", new[] { DataRoot }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var unit = AssetDatabase.LoadAssetAtPath<UnitDefinition>(path);
                if (unit.prefab == null || unit.prefab.GetComponent<Unit>() == null)
                    errors.Add($"{path}: prefab missing or has no Unit");
                if (unit.manaCost <= 0) errors.Add($"{path}: manaCost must be positive");
            }
        }

        private static void ValidatePrefabs(List<string> errors)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabRoot }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var triangles = 0;
                var materials = new HashSet<Material>();

                foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null)
                    {
                        errors.Add($"{path}: MeshFilter '{filter.name}' has no mesh");
                        continue;
                    }

                    triangles += (int)(filter.sharedMesh.GetIndexCount(0) / 3);
                }

                foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (var material in renderer.sharedMaterials)
                    {
                        if (material == null) errors.Add($"{path}: renderer '{renderer.name}' has an empty material slot");
                        else materials.Add(material);
                    }
                }

                var budget = path.Contains("/Units/") ? UnitTriangles
                    : path.Contains("/Enemies/") ? EnemyTriangles
                    : path.EndsWith("Crystal.prefab") ? CrystalTriangles : int.MaxValue;
                if (triangles > budget) errors.Add($"{path}: {triangles} triangles, budget {budget}");
                if (materials.Count > 1) errors.Add($"{path}: {materials.Count} materials, expected one per type");
            }
        }

        public static void ValidateScene(string scenePath, List<string> errors)
        {
            var scene = SceneManager.GetSceneByPath(scenePath);
            var openedHere = false;
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component == null)
                    {
                        errors.Add($"{scenePath}: missing script under '{root.name}'");
                        continue;
                    }

                    var type = component.GetType();
                    if (type.Namespace == null || !type.Namespace.StartsWith(ProjectNamespace)) continue;
                    CheckReferences(scenePath, component, errors);
                }
            }

            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }

        private static void CheckReferences(string scenePath, Component component, List<string> errors)
        {
            var so = new SerializedObject(component);
            var property = so.GetIterator();
            while (property.NextVisible(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                if (property.objectReferenceValue != null) continue;
                if (property.name == "m_Script") continue;
                errors.Add($"{scenePath}: {component.GetType().Name} on '{PathOf(component.transform)}' has empty '{property.propertyPath}'");
            }
        }

        private static string PathOf(Transform transform)
        {
            var path = transform.name;
            while (transform.parent != null)
            {
                transform = transform.parent;
                path = transform.name + "/" + path;
            }

            return path;
        }
    }
}
