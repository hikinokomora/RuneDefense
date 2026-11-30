using System;
using System.Collections.Generic;
using System.IO;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Data;
using UnityEditor;
using UnityEngine;

namespace RuneDefense.Editor
{
    /// <summary>
    /// Generates placeholder content (primitive prefabs, materials, data assets, one level)
    /// so the game is playable before real art exists. Idempotent: overwrites its own assets.
    /// Run via -executeMethod RuneDefense.Editor.ContentGenerator.GenerateAll.
    /// </summary>
    public static class ContentGenerator
    {
        private const string RootFolder = "Assets/_Project";
        private const string MaterialFolder = RootFolder + "/Art/Materials";
        private const string EnemyPrefabFolder = RootFolder + "/Prefabs/Enemies";
        private const string UnitPrefabFolder = RootFolder + "/Prefabs/Units";
        private const string BoardPrefabFolder = RootFolder + "/Prefabs/Board";
        private const string DataFolder = RootFolder + "/Data";

        [MenuItem("Rune Defense/Content/Generate placeholder content")]
        public static void GenerateAll()
        {
            try
            {
                Generate();
            }
            catch (Exception e)
            {
                Debug.LogError($"[Content] generation failed: {e}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        private static void Generate()
        {
            EnsureFolders();
            EnsureRuntimeMaterial();

            var goblinMat = CreateMaterial("Enemy_Goblin", new Color(0.44f, 0.66f, 0.29f));
            var orcMat = CreateMaterial("Enemy_Orc", new Color(0.48f, 0.35f, 0.24f));
            var wraithMat = CreateMaterial("Enemy_Wraith", new Color(0.71f, 0.66f, 0.88f), 0.35f);
            var trollMat = CreateMaterial("Enemy_Troll", new Color(0.54f, 0.42f, 0.31f));
            var archerMat = CreateMaterial("Unit_Archer", new Color(0.30f, 0.55f, 0.24f));
            var frostMat = CreateMaterial("Unit_Frost", new Color(0.50f, 0.89f, 0.88f), 0.45f);
            var fireMat = CreateMaterial("Unit_Fire", new Color(1.00f, 0.48f, 0.10f), 0.55f);
            var golemMat = CreateMaterial("Unit_Golem", new Color(0.55f, 0.55f, 0.55f));
            var woodMat = CreateMaterial("Prop_Wood", new Color(0.48f, 0.32f, 0.20f));
            var metalMat = CreateMaterial("Prop_Metal", new Color(0.72f, 0.73f, 0.78f));
            var leatherMat = CreateMaterial("Prop_Leather", new Color(0.42f, 0.28f, 0.18f));
            var crystalMat = CreateMaterial("Crystal", new Color(0.18f, 0.62f, 0.95f), 0.7f);

            ModelFactory.SetCommonMaterials(woodMat, metalMat, leatherMat);

            var goblin = CreateEnemy("Goblin", ModelFactory.EnemyKind.Goblin, goblinMat, leatherMat);
            var orc = CreateEnemy("Orc", ModelFactory.EnemyKind.Orc, orcMat, leatherMat);
            var wraith = CreateEnemy("Wraith", ModelFactory.EnemyKind.Wraith, wraithMat, frostMat);
            var troll = CreateEnemy("Troll", ModelFactory.EnemyKind.Troll, trollMat, leatherMat);

            var archer = CreateUnit("Archer", ModelFactory.UnitKind.Archer, leatherMat, archerMat);
            var frost = CreateUnit("FrostSpirit", ModelFactory.UnitKind.FrostSpirit, frostMat, frostMat);
            var fire = CreateUnit("FireTotem", ModelFactory.UnitKind.FireTotem, woodMat, fireMat);
            var golem = CreateUnit("StoneGolem", ModelFactory.UnitKind.StoneGolem, golemMat, metalMat);

            CreateCrystal(crystalMat);
            var portal = MiniatureAssets.Create("Portal");
            PrefabUtility.SaveAsPrefabAsset(portal, BoardPrefabFolder + "/Portal.prefab");
            UnityEngine.Object.DestroyImmediate(portal);

            // Enemies: hp, speed in cells per second, crystal damage, mana reward, slow immunity.
            var goblinDef = CreateEnemyDefinition("Goblin", "Гоблин", goblin, 55f, 0.6f, 5, 5, false);
            var orcDef = CreateEnemyDefinition("Orc", "Орк", orc, 160f, 0.4f, 10, 10, false);
            var wraithDef = CreateEnemyDefinition("Wraith", "Призрак", wraith, 70f, 0.85f, 8, 7, true);
            var trollDef = CreateEnemyDefinition("Troll", "Тролль", troll, 700f, 0.35f, 30, 50, false);

            // Units: cost, damage, range, interval, kind, aoe radius, slow factor.
            var archerDef = CreateUnitDefinition("Archer", "Лучник", archer, 30, 14f, 1.6f, 1f,
                UnitAttackKind.SingleTarget, 1f, 0f);
            var frostDef = CreateUnitDefinition("FrostSpirit", "Ледяной дух", frost, 45, 0f, 1.3f, 0.5f,
                UnitAttackKind.SlowAura, 1.3f, 0.45f);
            var fireDef = CreateUnitDefinition("FireTotem", "Огненный тотем", fire, 60, 8f, 1f, 0.25f,
                UnitAttackKind.AreaOfEffect, 1f, 0f);
            var golemDef = CreateUnitDefinition("StoneGolem", "Каменный голем", golem, 80, 35f, 1.4f, 1.6f,
                UnitAttackKind.SingleTarget, 1.4f, 0f);

            var waves = CreateWaves(goblinDef, orcDef, wraithDef, trollDef);
            var level = CreateLevel(waves, "Level1", "Лесная застава", 100, 1.0f,
                new[] { new Vector2Int(0, 0), new Vector2Int(6, 6) },
                new[]
                {
                    new[] { new Vector2Int(0, 0), new Vector2Int(3, 0), new Vector2Int(6, 0), new Vector2Int(6, 3), new Vector2Int(3, 3) },
                    new[] { new Vector2Int(6, 6), new Vector2Int(3, 6), new Vector2Int(0, 6), new Vector2Int(0, 3), new Vector2Int(3, 3) }
                });

            var wavesMedium = CloneWaves(waves, "Medium", 1.15f, 3);
            CreateLevel(wavesMedium, "Level2", "Пепельная пустошь", 120, 1.15f,
                new[] { new Vector2Int(0, 0), new Vector2Int(6, 0), new Vector2Int(6, 6) },
                new[]
                {
                    new[] { new Vector2Int(0, 0), new Vector2Int(4, 0), new Vector2Int(4, 2), new Vector2Int(1, 2), new Vector2Int(1, 3), new Vector2Int(3, 3) },
                    new[] { new Vector2Int(6, 0), new Vector2Int(6, 4), new Vector2Int(3, 4), new Vector2Int(3, 3) },
                    new[] { new Vector2Int(6, 6), new Vector2Int(2, 6), new Vector2Int(2, 4), new Vector2Int(4, 4), new Vector2Int(4, 3), new Vector2Int(3, 3) }
                });

            var wavesHard = CloneWaves(waves, "Hard", 1.3f, 4);
            CreateLevel(wavesHard, "Level3", "Ледяная цитадель", 140, 1.3f,
                new[] { new Vector2Int(0, 0), new Vector2Int(6, 0), new Vector2Int(0, 6), new Vector2Int(6, 6) },
                new[]
                {
                    new[] { new Vector2Int(0, 0), new Vector2Int(3, 0), new Vector2Int(3, 1), new Vector2Int(1, 1), new Vector2Int(1, 3), new Vector2Int(3, 3) },
                    new[] { new Vector2Int(6, 0), new Vector2Int(5, 0), new Vector2Int(5, 2), new Vector2Int(6, 2), new Vector2Int(6, 4), new Vector2Int(3, 4), new Vector2Int(3, 3) },
                    new[] { new Vector2Int(0, 6), new Vector2Int(1, 6), new Vector2Int(1, 4), new Vector2Int(0, 4), new Vector2Int(0, 2), new Vector2Int(3, 2), new Vector2Int(3, 3) },
                    new[] { new Vector2Int(6, 6), new Vector2Int(4, 6), new Vector2Int(4, 5), new Vector2Int(5, 5), new Vector2Int(5, 3), new Vector2Int(3, 3) }
                });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Content] generated: 4 enemies, 4 units, {waves.Count} waves, level '{level.name}'");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void EnsureRuntimeMaterial()
        {
            var path = "Assets/Resources/Runtime_Lit.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;

            Directory.CreateDirectory("Assets/Resources");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = new Material(shader) { name = "Runtime_Lit" };
            material.SetColor("_BaseColor", Color.white);
            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Content] created {path}");
        }

        private static void EnsureFolders()
        {
            foreach (var folder in new[]
                     {
                         MaterialFolder, EnemyPrefabFolder, UnitPrefabFolder, BoardPrefabFolder,
                         DataFolder + "/Enemies", DataFolder + "/Units", DataFolder + "/Waves", DataFolder + "/Levels"
                     })
            {
                if (AssetDatabase.IsValidFolder(folder)) continue;
                Directory.CreateDirectory(folder);
            }
        }

        private static Material CreateMaterial(string name, Color color, float emission = 0f)
        {
            var path = $"{MaterialFolder}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.enableInstancing = true;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.2f);

            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject CreateEnemy(string name, ModelFactory.EnemyKind kind, Material body, Material accent)
        {
            var go = MiniatureAssets.Create(name);
            go.name = name;
            go.AddComponent<Enemy>();

            var path = $"{EnemyPrefabFolder}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateUnit(string name, ModelFactory.UnitKind kind, Material body, Material accent)
        {
            var go = MiniatureAssets.Create(name);
            go.name = name;
            go.AddComponent<Unit>();

            var path = $"{UnitPrefabFolder}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void CreateCrystal(Material material)
        {
            var stone = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/Prop_Metal.mat");
            var go = MiniatureAssets.Create("Crystal");
            go.name = "Crystal";
            go.AddComponent<Crystal>();

            PrefabUtility.SaveAsPrefabAsset(go, $"{BoardPrefabFolder}/Crystal.prefab");
            UnityEngine.Object.DestroyImmediate(go);
        }

        private static EnemyDefinition CreateEnemyDefinition(string assetName, string displayNameRu, GameObject prefab,
            float maxHealth, float speedCellsPerSecond, int crystalDamage, int manaReward, bool immuneToSlow)
        {
            var path = $"{DataFolder}/Enemies/{assetName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<EnemyDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.displayNameRu = displayNameRu;
            asset.prefab = prefab;
            asset.maxHealth = maxHealth;
            asset.speedCellsPerSecond = speedCellsPerSecond;
            asset.crystalDamage = crystalDamage;
            asset.manaReward = manaReward;
            asset.immuneToSlow = immuneToSlow;

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static UnitDefinition CreateUnitDefinition(string assetName, string displayNameRu, GameObject prefab,
            int manaCost, float damage, float rangeCells, float interval, UnitAttackKind kind,
            float aoeRadiusCells, float slowFactor)
        {
            var path = $"{DataFolder}/Units/{assetName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UnitDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<UnitDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.displayNameRu = displayNameRu;
            asset.prefab = prefab;
            asset.manaCost = manaCost;
            asset.damage = damage;
            asset.rangeCells = rangeCells;
            asset.attackIntervalSeconds = interval;
            asset.attackKind = kind;
            asset.aoeRadiusCells = aoeRadiusCells;
            asset.slowFactor = slowFactor;

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static List<WaveDefinition> CreateWaves(EnemyDefinition goblin, EnemyDefinition orc,
            EnemyDefinition wraith, EnemyDefinition troll)
        {
            var waves = new List<WaveDefinition>(8);

            waves.Add(CreateWave(1, 15f, goblin, 3, 0, 1.2f, goblin, 3, 1, 1.2f));
            waves.Add(CreateWave(2, 15f, goblin, 5, 0, 1.0f, goblin, 5, 1, 1.0f));
            waves.Add(CreateWave(3, 15f, goblin, 4, 0, 1.0f, goblin, 4, 1, 1.0f, orc, 2, 0, 1.4f));
            waves.Add(CreateWave(4, 15f, goblin, 6, 0, 0.9f, goblin, 6, 1, 0.9f, orc, 3, 1, 1.3f));
            waves.Add(CreateWave(5, 15f, goblin, 5, 0, 0.9f, goblin, 5, 1, 0.9f,
                wraith, 1, 0, 2f, wraith, 1, 1, 2f, orc, 3, 0, 1.2f));
            waves.Add(CreateWave(6, 15f, goblin, 7, 0, 0.8f, goblin, 7, 1, 0.8f,
                wraith, 2, 0, 1.8f, wraith, 2, 1, 1.8f));
            waves.Add(CreateWave(7, 15f, orc, 4, 0, 1.1f, orc, 4, 1, 1.1f,
                wraith, 3, 0, 1.5f, wraith, 3, 1, 1.5f));
            waves.Add(CreateWave(8, 15f, goblin, 6, 0, 0.8f, goblin, 6, 1, 0.8f,
                orc, 2, 0, 1.2f, orc, 2, 1, 1.2f, wraith, 2, 0, 1.6f, wraith, 2, 1, 1.6f,
                troll, 1, 0, 1f));

            return waves;
        }

        private static WaveDefinition CreateWave(int index, float prepTime, params object[] groups)
        {
            var path = $"{DataFolder}/Waves/Wave{index}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<WaveDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<WaveDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.displayNameRu = $"Волна {index}";
            asset.prepTimeSeconds = prepTime;
            asset.groups = new List<WaveGroup>(groups.Length / 4);

            for (var i = 0; i + 3 < groups.Length; i += 4)
            {
                asset.groups.Add(new WaveGroup
                {
                    enemy = (EnemyDefinition)groups[i],
                    count = Convert.ToInt32(groups[i + 1]),
                    portalIndex = Convert.ToInt32(groups[i + 2]),
                    intervalSeconds = Convert.ToSingle(groups[i + 3]),
                    startDelaySeconds = 0f
                });
            }

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static List<WaveDefinition> CloneWaves(List<WaveDefinition> source, string suffix, float multiplier, int portalCount)
        {
            var result = new List<WaveDefinition>(source.Count);

            for (var i = 0; i < source.Count; i++)
            {
                var path = $"{DataFolder}/Waves/{source[i].name}_{suffix}.asset";
                var clone = AssetDatabase.LoadAssetAtPath<WaveDefinition>(path);
                if (clone == null)
                {
                    clone = ScriptableObject.CreateInstance<WaveDefinition>();
                    AssetDatabase.CreateAsset(clone, path);
                }

                clone.displayNameRu = source[i].displayNameRu;
                clone.prepTimeSeconds = Mathf.Max(8f, source[i].prepTimeSeconds - 2f);
                clone.groups = new List<WaveGroup>(source[i].groups.Count);

                for (var g = 0; g < source[i].groups.Count; g++)
                {
                    var group = source[i].groups[g];
                    group.portalIndex = (g + i) % portalCount;
                    group.count = Mathf.Max(1, Mathf.RoundToInt(group.count * multiplier));
                    group.intervalSeconds = Mathf.Max(0.4f, group.intervalSeconds / multiplier);
                    clone.groups.Add(group);
                }

                EditorUtility.SetDirty(clone);
                result.Add(clone);
            }

            return result;
        }

        private static LevelConfig CreateLevel(List<WaveDefinition> waves, string assetName, string displayName,
            int startingMana, float passiveMana, Vector2Int[] portals, Vector2Int[][] routes)
        {
            var path = $"{DataFolder}/Levels/{assetName}.asset";
            var level = AssetDatabase.LoadAssetAtPath<LevelConfig>(path);
            if (level == null)
            {
                level = ScriptableObject.CreateInstance<LevelConfig>();
                AssetDatabase.CreateAsset(level, path);
            }

            level.displayNameRu = displayName;
            level.gridSize = 7;
            level.cellSizeMeters = 0.08f;
            level.startingMana = startingMana;
            level.passiveManaPerSecond = passiveMana;
            level.crystalHealth = 100;
            level.earlyStartManaBonus = 10;
            level.portalCells = portals;

            level.routes = new List<LevelConfig.RouteDefinition>(routes.Length);
            for (var i = 0; i < routes.Length; i++)
                level.routes.Add(new LevelConfig.RouteDefinition { waypoints = routes[i] });

            level.waves = new List<WaveDefinition>(waves);
            EditorUtility.SetDirty(level);
            return level;
        }
    }
}
