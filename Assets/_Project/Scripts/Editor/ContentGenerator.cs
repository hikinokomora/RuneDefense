using System;
using System.Collections.Generic;
using System.IO;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Data;
using RuneDefense.Runtime;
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
            EnsureTextMaterial();
            EnsureMaterial("Shelf_Wood", new Color(0.42f, 0.28f, 0.17f));
            EnsureMaterial("Pedestal_Stone", new Color(0.17f, 0.22f, 0.25f));

            // Models are the Blender miniatures in Art/Models/Miniatures (Tools/art/create_miniatures.py),
            // one shared palette material; meshes are FBX sub-assets, so prefabs never hold scene-only meshes.
            var goblin = CreateEnemy("Goblin");
            var orc = CreateEnemy("Orc");
            var wraith = CreateEnemy("Wraith");
            var troll = CreateEnemy("Troll");
            var bat = CreateEnemy("Bat");
            var shieldBearer = CreateEnemy("ShieldBearer");

            var archer = CreateUnit("Archer");
            var frost = CreateUnit("FrostSpirit");
            var fire = CreateUnit("FireTotem");
            var golem = CreateUnit("StoneGolem");
            var spearman = CreateUnit("Spearman");
            var crossbowman = CreateUnit("Crossbowman");
            var catapult = CreateUnit("Catapult");
            var mage = CreateUnit("Mage");

            // Fusion hybrids reuse a parent model with their own tinted, faintly glowing material.
            var fireArcherTint = new Color(1.25f, 0.62f, 0.38f);
            var frostArcherTint = new Color(0.62f, 0.92f, 1.3f);
            var magmaTint = new Color(1.3f, 0.5f, 0.32f);
            var archmageTint = new Color(1.15f, 0.7f, 1.3f);
            var fireArcher = CreateUnit("FireArcher", "Archer", fireArcherTint);
            var frostArcher = CreateUnit("FrostArcher", "Archer", frostArcherTint);
            var magmaGolem = CreateUnit("MagmaGolem", "StoneGolem", magmaTint);
            var archmage = CreateUnit("Archmage", "Mage", archmageTint);
            EnsureGlowMaterial();
            EnsureFxMaterial("Assets/Resources/Fx/ContactShadow.mat", "RuneDefense/ContactShadow", "ContactShadow");

            CreateCrystal();
            CreateDragon();
            var portal = MiniatureAssets.Create("Portal");
            PrefabUtility.SaveAsPrefabAsset(portal, BoardPrefabFolder + "/Portal.prefab");
            UnityEngine.Object.DestroyImmediate(portal);

            // Single source of balance numbers (mirrored in docs/GAMEPLAY.md, ADR-019).
            // Enemies: hp, speed in cells per second, crystal damage, mana reward, slow immunity, slap response.
            // Armor is flat per hit (at least 20 % of a hit gets through), see ADR-019.
            var goblinDef = CreateEnemyDefinition("Goblin", "Гоблин", goblin, 50f, 0.7f, 5, 4, false, SlapResponse.Kill, 0f);
            var orcDef = CreateEnemyDefinition("Orc", "Орк", orc, 200f, 0.42f, 10, 12, false, SlapResponse.FinishWounded, 7f);
            var wraithDef = CreateEnemyDefinition("Wraith", "Призрак", wraith, 70f, 0.95f, 8, 7, true, SlapResponse.FinishWounded, 0f);
            var trollDef = CreateEnemyDefinition("Troll", "Тролль", troll, 1000f, 0.33f, 30, 60, false, SlapResponse.Chip, 10f);
            // ADR-024: bats fly straight to the crystal (only arrows, bolts, mages and frost reach them);
            // shield bearers block 75 % of arrows and bolts (spears, golems, fire, catapult, spells break them).
            var batDef = CreateEnemyDefinition("Bat", "Летучая мышь", bat, 35f, 1.05f, 4, 4, false, SlapResponse.Kill, 0f);
            batDef.flying = true;
            batDef.chunkColor = new Color(0.22f, 0.24f, 0.32f);
            var shieldDef = CreateEnemyDefinition("ShieldBearer", "Щитоносец", shieldBearer, 200f, 0.4f, 12, 14, false,
                SlapResponse.FinishWounded, 4f);
            shieldDef.projectileBlock = 0.75f;
            shieldDef.chunkColor = new Color(0.55f, 0.4f, 0.3f);
            goblinDef.chunkColor = new Color(0.45f, 0.62f, 0.25f);
            orcDef.chunkColor = new Color(0.4f, 0.47f, 0.33f);
            wraithDef.chunkColor = new Color(0.72f, 0.7f, 0.9f);
            trollDef.chunkColor = new Color(0.5f, 0.52f, 0.5f);

            // Units: cost, damage per hit/tick, range in cells, interval, kind, splash radius in cells, slow factor.
            // Ranges span 1.2 (spear: adjacent road only, diagonal is 1.41) to 3.2 cells (catapult), see ADR-022.
            var archerDef = CreateUnitDefinition("Archer", "Лучник", archer, 35, 10f, 1.5f, 0.8f,
                UnitAttackKind.SingleTarget, 0f, 0f, UnitFx.Arrow);
            var frostDef = CreateUnitDefinition("FrostSpirit", "Ледяной дух", frost, 40, 0f, 1.5f, 0.5f,
                UnitAttackKind.SlowAura, 0f, 0.4f, UnitFx.Frost);
            var fireDef = CreateUnitDefinition("FireTotem", "Огненный тотем", fire, 50, 6f, 1.3f, 0.5f,
                UnitAttackKind.AreaOfEffect, 0f, 0f, UnitFx.Fire);
            var golemDef = CreateUnitDefinition("StoneGolem", "Каменный голем", golem, 70, 55f, 1.4f, 1.5f,
                UnitAttackKind.SingleTarget, 0f, 0f, UnitFx.Slam);
            // smart9: 9 per 0.55 s (0.65 DPS per mana) made the bot spam spears; now 11.4 DPS for 25.
            var spearDef = CreateUnitDefinition("Spearman", "Копейщик", spearman, 25, 8f, 1.2f, 0.7f,
                UnitAttackKind.SingleTarget, 0f, 0f, UnitFx.Thrust);
            // smart7: 55 mana / 34 per 1.8 s won every map with crossbows alone; trimmed to 16 DPS for 60.
            var crossbowDef = CreateUnitDefinition("Crossbowman", "Арбалетчик", crossbowman, 60, 32f, 2.6f, 2.0f,
                UnitAttackKind.SingleTarget, 0f, 0f, UnitFx.Bolt);
            var catapultDef = CreateUnitDefinition("Catapult", "Катапульта", catapult, 90, 26f, 3.2f, 3f,
                UnitAttackKind.SplashAtTarget, 0.75f, 0f, UnitFx.Boulder, 0.6f);
            var mageDef = CreateUnitDefinition("Mage", "Маг", mage, 100, 48f, 2.4f, 4.5f,
                UnitAttackKind.Meteor, 0.95f, 0f, UnitFx.Meteor, 0.9f);

            // Hybrids: not on the shelf, cost is only used for display (sum of the parents).
            var fireArcherDef = CreateUnitDefinition("FireArcher", "Огненный лучник", fireArcher, 85, 14f, 1.6f, 0.8f,
                UnitAttackKind.SplashAtTarget, 0.45f, 0f, UnitFx.FireArrow, 0f, fireArcherTint);
            var frostArcherDef = CreateUnitDefinition("FrostArcher", "Ледяной стрелок", frostArcher, 75, 12f, 1.8f, 0.75f,
                UnitAttackKind.SingleTarget, 0f, 0.35f, UnitFx.FrostArrow, 0f, frostArcherTint);
            var magmaDef = CreateUnitDefinition("MagmaGolem", "Магмовый голем", magmaGolem, 120, 24f, 1.4f, 1.1f,
                UnitAttackKind.AreaOfEffect, 0f, 0f, UnitFx.Fire, 0f, magmaTint);
            var archmageDef = CreateUnitDefinition("Archmage", "Архимаг", archmage, 150, 85f, 2.8f, 4f,
                UnitAttackKind.Meteor, 1.15f, 0f, UnitFx.Meteor, 0.8f, archmageTint);
            // Roles (base ring colour), who reaches flying bats, whose hits are arrows/bolts (blocked by shields).
            Roles(archerDef, UnitRole.Ranged, true, true);
            Roles(crossbowDef, UnitRole.Ranged, true, true);
            Roles(fireArcherDef, UnitRole.Ranged, true, true);
            Roles(frostArcherDef, UnitRole.Ranged, true, true);
            Roles(spearDef, UnitRole.Melee, false, false);
            Roles(golemDef, UnitRole.Melee, false, false);
            Roles(catapultDef, UnitRole.Siege, false, false);
            Roles(fireDef, UnitRole.Magic, false, false);
            Roles(magmaDef, UnitRole.Magic, false, false);
            Roles(mageDef, UnitRole.Magic, true, false);
            Roles(archmageDef, UnitRole.Magic, true, false);
            Roles(frostDef, UnitRole.Control, true, false);

            CreateFusionBook(new[]
            {
                (archerDef, fireDef, fireArcherDef),
                (archerDef, frostDef, frostArcherDef),
                (golemDef, fireDef, magmaDef),
                (mageDef, fireDef, archmageDef)
            });

            var slap = CreateSlapSettings();

            // Player spells (ADR-023): cast from the stand by the right-hand keys or keys 7-9 on PC.
            CreateSpell("Meteor", SpellKind.Meteor, "Метеор", 60, 18f, new Color(1f, 0.45f, 0.12f), s =>
            {
                s.radiusCells = 1f;
                s.damage = 110f;
                s.delaySeconds = 0.7f;
            });
            CreateSpell("IceWall", SpellKind.IceWall, "Лёд", 40, 22f, new Color(0.55f, 0.9f, 1f), s =>
            {
                s.radiusCells = 0.9f;
                s.durationSeconds = 4f;
                s.slowFactor = 0.85f;
            });
            CreateSpell("ChainLightning", SpellKind.ChainLightning, "Молния", 45, 12f, new Color(0.75f, 0.8f, 1f), s =>
            {
                s.radiusCells = 1.2f;
                s.damage = 70f;
                s.chainCount = 4;
                s.chainRangeCells = 1.6f;
                s.chainFalloff = 0.8f;
            });

            var g = goblinDef;
            var o = orcDef;
            var w = wraithDef;
            var t = trollDef;
            var bt = batDef;
            var sh = shieldDef;

            // Waves: groups marked "spread" are split over every portal of the level.
            var wavesL1 = CreateWaveSet("L1", 2, 15f, new[]
            {
                new[] { Spread(g, 6, 1.6f) },
                new[] { Spread(g, 12, 1.1f) },
                new[] { Spread(g, 12, 1f), Spread(o, 2, 2.5f, 5f) },
                new[] { Spread(g, 18, 0.8f), Spread(o, 4, 2.5f, 4f) },
                new[] { Spread(g, 16, 0.8f), Spread(w, 6, 1.4f, 3f), Spread(o, 2, 2.5f, 8f) },
                new[] { Spread(g, 18, 0.7f), Spread(w, 6, 1.3f, 4f) },
                new[] { Spread(o, 6, 2f), Spread(w, 8, 1.2f, 3f), Spread(g, 14, 0.7f, 8f) },
                new[] { Spread(g, 20, 0.7f), Spread(o, 6, 2.2f, 4f), Spread(w, 6, 1.3f, 6f), At(t, 1, 0, 1f, 10f) }
            });
            // deep1: with only four defenders map 1 ended at 20 HP; a little more mana for the first map.
            var level = CreateLevel(wavesL1, "Level1", "Лесная застава", 125, 1.3f,
                new[] { new Vector2Int(0, 0), new Vector2Int(6, 6) },
                new[]
                {
                    new[] { new Vector2Int(0, 0), new Vector2Int(3, 0), new Vector2Int(6, 0), new Vector2Int(6, 3), new Vector2Int(3, 3) },
                    new[] { new Vector2Int(6, 6), new Vector2Int(3, 6), new Vector2Int(0, 6), new Vector2Int(0, 3), new Vector2Int(3, 3) }
                });

            var wavesL2 = CreateWaveSet("L2", 3, 14f, new[]
            {
                new[] { Spread(g, 9, 1.5f) },
                new[] { Spread(g, 15, 1f), Spread(w, 3, 1.6f, 4f) },
                new[] { Spread(g, 15, 1f), Spread(o, 3, 2.5f, 4f) },
                new[] { Spread(g, 21, 0.8f), Spread(o, 6, 2.2f, 4f), Spread(w, 3, 1.5f, 7f), Spread(bt, 6, 0.9f, 9f) },
                new[] { Spread(g, 18, 0.8f), Spread(w, 9, 1.3f, 3f), Spread(o, 3, 2.5f, 6f) },
                new[] { Spread(g, 27, 0.6f), Spread(w, 9, 1.2f, 3f), Spread(o, 3, 2.5f, 8f), Spread(bt, 9, 0.8f, 5f) },
                new[] { Spread(o, 9, 1.9f), Spread(w, 9, 1.2f, 3f), Spread(g, 15, 0.7f, 8f) },
                new[] { Spread(g, 24, 0.7f), Spread(o, 6, 2f, 4f), Spread(w, 9, 1.3f, 6f), Spread(bt, 9, 0.8f, 8f), At(t, 1, 1, 1f, 10f) }
            });
            var layoutL2Portals = new[] { new Vector2Int(0, 0), new Vector2Int(6, 0), new Vector2Int(6, 6) };
            var layoutL2Routes = new[]
            {
                new[] { new Vector2Int(0, 0), new Vector2Int(4, 0), new Vector2Int(4, 2), new Vector2Int(1, 2), new Vector2Int(1, 3), new Vector2Int(3, 3) },
                new[] { new Vector2Int(6, 0), new Vector2Int(6, 4), new Vector2Int(3, 4), new Vector2Int(3, 3) },
                new[] { new Vector2Int(6, 6), new Vector2Int(2, 6), new Vector2Int(2, 4), new Vector2Int(4, 4), new Vector2Int(4, 3), new Vector2Int(3, 3) }
            };
            CreateLevel(wavesL2, "Level2", "Пепельная пустошь", 110, 1.1f, layoutL2Portals, layoutL2Routes);

            // Ice citadel: a third or more of every wave are wraiths, which ignore frost.
            var wavesL3 = CreateWaveSet("L3", 4, 14f, new[]
            {
                new[] { Spread(g, 8, 1.5f), Spread(w, 4, 1.8f, 3f) },
                new[] { Spread(g, 12, 1.2f), Spread(w, 4, 1.6f, 4f) },
                new[] { Spread(g, 12, 1.1f), Spread(o, 4, 2.5f, 5f), Spread(w, 4, 1.5f, 8f), Spread(sh, 2, 3f, 6f) },
                new[] { Spread(g, 20, 0.8f), Spread(o, 4, 2.5f, 4f), Spread(w, 12, 1.2f, 5f) },
                new[] { Spread(w, 16, 1.1f), Spread(o, 4, 2f, 4f), Spread(sh, 2, 2.6f, 5f), Spread(g, 12, 0.8f, 6f) },
                new[] { Spread(g, 28, 0.6f), Spread(w, 16, 1.1f, 3f), Spread(bt, 8, 0.8f, 6f) },
                new[] { Spread(o, 4, 2f), Spread(sh, 3, 2.4f, 2f), Spread(w, 16, 1.1f, 3f), Spread(g, 12, 0.8f, 8f) },
                new[] { Spread(g, 24, 0.7f), Spread(o, 8, 2f, 4f), Spread(w, 16, 1.2f, 6f), At(t, 1, 0, 1f, 10f), At(t, 1, 3, 1f, 16f) }
            });
            // Cramped by design (merges decide it); income trimmed after smart5 left 465 mana unspent.
            CreateLevel(wavesL3, "Level3", "Ледяная цитадель", 140, 1.1f,
                new[] { new Vector2Int(0, 0), new Vector2Int(6, 0), new Vector2Int(0, 6), new Vector2Int(6, 6) },
                new[]
                {
                    new[] { new Vector2Int(0, 0), new Vector2Int(3, 0), new Vector2Int(3, 1), new Vector2Int(1, 1), new Vector2Int(1, 3), new Vector2Int(3, 3) },
                    new[] { new Vector2Int(6, 0), new Vector2Int(5, 0), new Vector2Int(5, 2), new Vector2Int(6, 2), new Vector2Int(6, 4), new Vector2Int(3, 4), new Vector2Int(3, 3) },
                    new[] { new Vector2Int(0, 6), new Vector2Int(1, 6), new Vector2Int(1, 4), new Vector2Int(0, 4), new Vector2Int(0, 2), new Vector2Int(3, 2), new Vector2Int(3, 3) },
                    new[] { new Vector2Int(6, 6), new Vector2Int(4, 6), new Vector2Int(4, 5), new Vector2Int(5, 5), new Vector2Int(5, 3), new Vector2Int(3, 3) }
                });

            // Endless siege on the three-portal board; no new art.
            var endless = CreateEndlessConfig(goblinDef, orcDef, wraithDef, trollDef);
            var endlessLevel = CreateLevel(new List<WaveDefinition>(), "LevelEndless", "Бесконечная осада", 150, 1.2f,
                layoutL2Portals, layoutL2Routes);
            endlessLevel.endless = endless;
            EditorUtility.SetDirty(endlessLevel);

            // Gradual unlock (ADR-024): map 1 teaches the basics, map 2 adds golem, crossbow, meteor and ice,
            // map 3 opens everything (catapult, mage, lightning, fusion). Dragon raids from map 2.
            var level2 = AssetDatabase.LoadAssetAtPath<LevelConfig>($"{DataFolder}/Levels/Level2.asset");
            var level3 = AssetDatabase.LoadAssetAtPath<LevelConfig>($"{DataFolder}/Levels/Level3.asset");
            Unlocks(level, new[] { spearDef, archerDef, frostDef, fireDef }, 0, false, false);
            Unlocks(level2, new[] { spearDef, archerDef, frostDef, fireDef, golemDef, crossbowDef }, 2, false, true);
            Unlocks(level3, new UnitDefinition[0], 3, true, true);
            Unlocks(endlessLevel, new UnitDefinition[0], 3, true, true);

            // Fork on the ash wasteland: the eastern portal can be sent the long way round, into the western road.
            level2.forkPortal = 1;
            level2.forkRoute = new LevelConfig.RouteDefinition
            {
                waypoints = new[]
                {
                    new Vector2Int(6, 0), new Vector2Int(5, 0), new Vector2Int(5, 2), new Vector2Int(4, 2), new Vector2Int(1, 2),
                    new Vector2Int(1, 3), new Vector2Int(3, 3)
                }
            };
            EditorUtility.SetDirty(level2);
            foreach (var other in new[] { level, level3, endlessLevel })
            {
                other.forkPortal = -1;
                EditorUtility.SetDirty(other);
            }

            CreateTalentBook();

            // Diorama themes: forest, ash wasteland, ice citadel, dusk siege.
            SetTheme(level, new BoardTheme());
            SetTheme(AssetDatabase.LoadAssetAtPath<LevelConfig>($"{DataFolder}/Levels/Level2.asset"), new BoardTheme
            {
                // Dark ash for build cells, warm brick road: placement must read at a glance.
                ground = new Color(0.13f, 0.12f, 0.12f), groundAlt = new Color(0.17f, 0.15f, 0.14f),
                road = new Color(0.55f, 0.36f, 0.25f), roadAlt = new Color(0.47f, 0.3f, 0.21f),
                earth = new Color(0.15f, 0.11f, 0.09f), wall = new Color(0.34f, 0.31f, 0.3f),
                wallTop = new Color(0.25f, 0.22f, 0.21f), flame = new Color(1f, 0.35f, 0.08f),
                biome = BoardBiome.Ash, decor = new Color(0.24f, 0.21f, 0.2f), decorAlt = new Color(0.16f, 0.12f, 0.1f),
                accent = new Color(1f, 0.4f, 0.08f), weather = new Color(0.36f, 0.34f, 0.33f)
            });
            SetTheme(AssetDatabase.LoadAssetAtPath<LevelConfig>($"{DataFolder}/Levels/Level3.asset"), new BoardTheme
            {
                ground = new Color(0.78f, 0.84f, 0.88f), groundAlt = new Color(0.69f, 0.77f, 0.83f),
                road = new Color(0.42f, 0.5f, 0.58f), roadAlt = new Color(0.36f, 0.44f, 0.52f),
                earth = new Color(0.3f, 0.34f, 0.4f), wall = new Color(0.58f, 0.66f, 0.74f),
                wallTop = new Color(0.47f, 0.55f, 0.64f), flame = new Color(0.45f, 0.85f, 1f),
                biome = BoardBiome.Ice, decor = new Color(0.66f, 0.82f, 0.95f), decorAlt = new Color(0.92f, 0.95f, 1f),
                accent = new Color(0.6f, 0.92f, 1f), weather = new Color(0.95f, 0.97f, 1f)
            });
            SetTheme(endlessLevel, new BoardTheme
            {
                ground = new Color(0.22f, 0.27f, 0.2f), groundAlt = new Color(0.26f, 0.3f, 0.22f),
                road = new Color(0.38f, 0.35f, 0.42f), roadAlt = new Color(0.32f, 0.29f, 0.36f),
                earth = new Color(0.17f, 0.14f, 0.16f), wall = new Color(0.4f, 0.38f, 0.43f),
                wallTop = new Color(0.31f, 0.29f, 0.34f), flame = new Color(0.75f, 0.45f, 1f),
                biome = BoardBiome.Dusk, decor = new Color(0.38f, 0.36f, 0.42f), decorAlt = new Color(0.25f, 0.22f, 0.27f),
                accent = new Color(0.75f, 0.45f, 1f), weather = new Color(0.8f, 0.7f, 1f)
            });

            DeleteLegacyWaves();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Content] generated: 4 enemies, 8 units + 4 hybrids, 3 campaign levels, endless, slap cost {slap.manaCost}, level '{level.name}'");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void SetTheme(LevelConfig level, BoardTheme theme)
        {
            if (level == null) return;
            level.theme = theme;
            EditorUtility.SetDirty(level);
        }

        private struct GroupSpec
        {
            public EnemyDefinition Enemy;
            public int Count;
            public float Interval;
            public float Delay;
            public int Portal;
        }

        /// <summary>Group split over every portal of the level (remainder to the first portals).</summary>
        private static GroupSpec Spread(EnemyDefinition enemy, int count, float interval, float delay = 0f)
        {
            return new GroupSpec { Enemy = enemy, Count = count, Interval = interval, Delay = delay, Portal = -1 };
        }

        private static GroupSpec At(EnemyDefinition enemy, int count, int portal, float interval, float delay)
        {
            return new GroupSpec { Enemy = enemy, Count = count, Interval = interval, Delay = delay, Portal = portal };
        }

        private static List<WaveDefinition> CreateWaveSet(string prefix, int portals, float prepTime, GroupSpec[][] waves)
        {
            var result = new List<WaveDefinition>(waves.Length);
            for (var i = 0; i < waves.Length; i++)
            {
                var path = $"{DataFolder}/Waves/{prefix}_W{i + 1}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<WaveDefinition>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<WaveDefinition>();
                    AssetDatabase.CreateAsset(asset, path);
                }

                asset.displayNameRu = $"Волна {i + 1}";
                asset.prepTimeSeconds = prepTime;
                asset.groups = new List<WaveGroup>(8);
                foreach (var spec in waves[i])
                {
                    if (spec.Portal >= 0)
                    {
                        asset.groups.Add(Group(spec, spec.Count, spec.Portal, spec.Delay));
                        continue;
                    }

                    for (var p = 0; p < portals; p++)
                    {
                        var count = spec.Count / portals + (p < spec.Count % portals ? 1 : 0);
                        if (count > 0) asset.groups.Add(Group(spec, count, p, spec.Delay + p * 0.5f));
                    }
                }

                EditorUtility.SetDirty(asset);
                result.Add(asset);
            }

            return result;
        }

        private static WaveGroup Group(GroupSpec spec, int count, int portal, float delay)
        {
            return new WaveGroup
            {
                enemy = spec.Enemy,
                count = count,
                portalIndex = portal,
                intervalSeconds = spec.Interval,
                startDelaySeconds = delay,
                healthMultiplier = 1f
            };
        }

        private static SlapSettings CreateSlapSettings()
        {
            var path = $"{DataFolder}/SlapSettings.asset";
            var asset = AssetDatabase.LoadAssetAtPath<SlapSettings>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<SlapSettings>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.manaCost = 15;
            asset.cooldownSeconds = 2f;
            asset.woundedThreshold = 0.5f;
            asset.chipFraction = 0.15f;
            asset.bossFraction = 0.05f;
            asset.hitRadiusMeters = 0.03f;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static EndlessConfig CreateEndlessConfig(EnemyDefinition goblin, EnemyDefinition orc, EnemyDefinition wraith,
            EnemyDefinition troll)
        {
            var path = $"{DataFolder}/Levels/EndlessConfig.asset";
            var asset = AssetDatabase.LoadAssetAtPath<EndlessConfig>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<EndlessConfig>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.goblin = goblin;
            asset.orc = orc;
            asset.wraith = wraith;
            asset.boss = troll;
            asset.healthGrowth = 1.12f;
            asset.bossEvery = 5;
            asset.goblinsBase = 6;
            asset.goblinsPerWave = 2f;
            asset.orcsFromWave = 3;
            asset.orcsPerWave = 1f;
            asset.wraithsFromWave = 4;
            asset.wraithsPerWave = 1f;
            asset.spawnInterval = 1.1f;
            asset.prepSeconds = 10f;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        /// <summary>Wave assets of the old naming (Wave1, Wave1_Medium, ...) are replaced by L1_W1 etc.</summary>
        private static void DeleteLegacyWaves()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:WaveDefinition", new[] { DataFolder + "/Waves" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var file = Path.GetFileNameWithoutExtension(path);
                if (file.StartsWith("Wave")) AssetDatabase.DeleteAsset(path);
            }
        }

        private static void EnsureRuntimeMaterial()
        {
            var path = "Assets/Resources/Runtime_Lit.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory("Assets/Resources");
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Runtime_Lit" };
                material.SetColor("_BaseColor", Color.white);
                AssetDatabase.CreateAsset(material, path);
                Debug.Log($"[Content] created {path}");
            }

            // Every runtime material (board, tablets, effects) is a clone of this one: painted style (ADR-024).
            material.shader = MiniatureAssets.PaintedShader;
            // Runtime clones are drawn with DrawMeshInstanced (hands); a material in the build must use
            // instancing, otherwise URP strips the instanced shader variant from the player.
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        /// <summary>Resources material for world labels, so the depth-tested text shader ships in the build.</summary>
        private static void EnsureTextMaterial()
        {
            const string path = "Assets/Resources/Fonts/WorldText.mat";
            var shader = Shader.Find("RuneDefense/WorldText");
            if (shader == null) throw new InvalidOperationException("Shader RuneDefense/WorldText is missing");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = "WorldText" };
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        private static Material EnsureMaterial(string name, Color color)
        {
            var path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(MiniatureAssets.PaintedShader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = MiniatureAssets.PaintedShader;
            material.enableInstancing = true;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(material);
            return material;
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

        private static GameObject CreateEnemy(string name)
        {
            var go = MiniatureAssets.Create(name);
            go.name = name;
            go.AddComponent<Enemy>();
            go.AddComponent<HitFlash>();
            go.AddComponent<EnemyHealthBar>();
            go.AddComponent<MiniatureMotion>().Configure(name == "Goblin" ? MiniatureMotion.Gait.Hop
                : name == "Orc" || name == "ShieldBearer" ? MiniatureMotion.Gait.Waddle
                : name == "Wraith" || name == "Bat" ? MiniatureMotion.Gait.Float
                : MiniatureMotion.Gait.Stomp);

            var path = $"{EnemyPrefabFolder}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateUnit(string name, string model = null, Color? tint = null)
        {
            var go = MiniatureAssets.Create(name, model ?? name, tint);
            go.name = name;
            go.AddComponent<Unit>();
            go.AddComponent<UnitBadge>();
            go.AddComponent<MiniatureMotion>();

            var path = $"{UnitPrefabFolder}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Dragon prefab: body plus two wing instances (left mirrored) that DragonEvent flaps; raid settings.</summary>
        private static void CreateDragon()
        {
            var root = new GameObject("Dragon");
            var body = MiniatureAssets.Create("Body", "Dragon", null);
            body.transform.SetParent(root.transform, false);
            var right = MiniatureAssets.Create("WingR", "DragonWing", null);
            right.transform.SetParent(root.transform, false);
            var left = MiniatureAssets.Create("WingL", "DragonWing", null);
            left.transform.SetParent(root.transform, false);
            left.transform.localScale = new Vector3(-1f, 1f, 1f);
            root.AddComponent<HitFlash>();
            root.AddComponent<EnemyHealthBar>();
            PrefabUtility.SaveAsPrefabAsset(root, $"{BoardPrefabFolder}/Dragon.prefab");
            UnityEngine.Object.DestroyImmediate(root);

            var path = $"{DataFolder}/DragonSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<DragonSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<DragonSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }

            // Defaults of the class are the tuned values (ADR-023); written explicitly so a stale asset updates.
            settings.campaignWaves = new[] { 4, 7 };
            settings.endlessEvery = 6;
            settings.maxHealth = 320f;
            settings.manaReward = 45;
            settings.slapDamage = 45f;
            settings.burnHasteBonus = 0.6f;
            settings.burnSeconds = 7f;
            EditorUtility.SetDirty(settings);
        }

        private static void CreateCrystal()
        {
            var go = MiniatureAssets.Create("Crystal");
            go.name = "Crystal";
            go.AddComponent<Crystal>();
            go.AddComponent<CrystalView>();

            PrefabUtility.SaveAsPrefabAsset(go, $"{BoardPrefabFolder}/Crystal.prefab");
            UnityEngine.Object.DestroyImmediate(go);
        }

        private static EnemyDefinition CreateEnemyDefinition(string assetName, string displayNameRu, GameObject prefab,
            float maxHealth, float speedCellsPerSecond, int crystalDamage, int manaReward, bool immuneToSlow,
            SlapResponse slapResponse, float armor)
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
            asset.slapResponse = slapResponse;
            asset.armor = armor;

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static UnitDefinition CreateUnitDefinition(string assetName, string displayNameRu, GameObject prefab,
            int manaCost, float damage, float rangeCells, float interval, UnitAttackKind kind,
            float aoeRadiusCells, float slowFactor, UnitFx fx, float castDelay = 0f, Color? hybridTint = null)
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
            asset.fx = fx;
            asset.castDelaySeconds = castDelay;
            asset.onShelf = !hybridTint.HasValue;
            asset.tint = hybridTint ?? Color.white;

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void Unlocks(LevelConfig level, UnitDefinition[] units, int spells, bool fusion, bool dragon)
        {
            if (level == null) return;
            level.units = units;
            level.spells = spells;
            level.fusion = fusion;
            level.dragonRaids = dragon;
            EditorUtility.SetDirty(level);
        }

        private static void CreateTalentBook()
        {
            var path = $"{DataFolder}/TalentBook.asset";
            var asset = AssetDatabase.LoadAssetAtPath<TalentBook>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<TalentBook>();
                AssetDatabase.CreateAsset(asset, path);
            }

            // 10 stars of talents against 9 earnable: the player has to choose.
            asset.talents = new List<TalentBook.Talent>
            {
                new TalentBook.Talent { nameRu = "Орлиный глаз", descriptionRu = "Стрелки бьют на 12 % дальше", cost = 2, kind = TalentKind.RangedRange, value = 0.12f },
                new TalentBook.Talent { nameRu = "Закалка", descriptionRu = "Копейщик и голем +20 % урона", cost = 2, kind = TalentKind.MeleeDamage, value = 0.2f },
                new TalentBook.Talent { nameRu = "Запас маны", descriptionRu = "+30 маны в начале", cost = 1, kind = TalentKind.StartMana, value = 30f },
                new TalentBook.Talent { nameRu = "Крепкий кристалл", descriptionRu = "+25 к здоровью кристалла", cost = 2, kind = TalentKind.CrystalHealth, value = 25f },
                new TalentBook.Talent { nameRu = "Рунная экономия", descriptionRu = "Заклинания на 10 маны дешевле", cost = 2, kind = TalentKind.SpellDiscount, value = 10f },
                new TalentBook.Talent { nameRu = "Драконоборец", descriptionRu = "Удар и награда за дракона +50 %", cost = 1, kind = TalentKind.DragonSlayer, value = 0.5f }
            };
            EditorUtility.SetDirty(asset);
        }

        private static void Roles(UnitDefinition definition, UnitRole role, bool hitsFlying, bool projectile)
        {
            definition.role = role;
            definition.hitsFlying = hitsFlying;
            definition.projectile = projectile;
            EditorUtility.SetDirty(definition);
        }

        private static void CreateSpell(string assetName, SpellKind kind, string displayNameRu, int cost, float cooldown, Color color,
            Action<SpellDefinition> setup)
        {
            var folder = DataFolder + "/Spells";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(DataFolder, "Spells");
            var path = $"{folder}/{assetName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<SpellDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<SpellDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.kind = kind;
            asset.displayNameRu = displayNameRu;
            asset.manaCost = cost;
            asset.cooldownSeconds = cooldown;
            asset.color = color;
            setup(asset);
            EditorUtility.SetDirty(asset);
        }

        private static void CreateFusionBook((UnitDefinition first, UnitDefinition second, UnitDefinition result)[] recipes)
        {
            var path = $"{DataFolder}/FusionBook.asset";
            var asset = AssetDatabase.LoadAssetAtPath<FusionBook>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<FusionBook>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.recipes = new List<FusionBook.Recipe>(recipes.Length);
            foreach (var (first, second, result) in recipes)
                asset.recipes.Add(new FusionBook.Recipe { first = first, second = second, result = result });
            EditorUtility.SetDirty(asset);
        }

        private static void EnsureFxMaterial(string path, string shaderName, string materialName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Shader " + shaderName + " is missing");
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Fx")) AssetDatabase.CreateFolder("Assets/Resources", "Fx");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = materialName };
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        /// <summary>Resources material for light pools, so the additive glow shader ships in the build.</summary>
        private static void EnsureGlowMaterial()
        {
            const string path = "Assets/Resources/Fx/Glow.mat";
            var shader = Shader.Find("RuneDefense/Glow");
            if (shader == null) throw new InvalidOperationException("Shader RuneDefense/Glow is missing");
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Fx")) AssetDatabase.CreateFolder("Assets/Resources", "Fx");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = "Glow" };
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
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
