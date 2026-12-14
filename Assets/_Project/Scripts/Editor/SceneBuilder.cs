using System.Collections.Generic;
using System.IO;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Data;
using RuneDefense.MR;
using RuneDefense.MR.Gestures;
using RuneDefense.Presentation;
using RuneDefense.Runtime;
using RuneDefense.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RuneDefense.Editor
{
    /// <summary>
    /// Builds the playable scene from code. This is the single source of truth for scene contents:
    /// never assemble the scene by hand in the editor, change this script instead.
    /// Run via -executeMethod RuneDefense.Editor.SceneBuilder.BuildBootstrap.
    /// </summary>
    public static class SceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Bootstrap.unity";
        private const string LevelPath = "Assets/_Project/Data/Levels/Level1.asset";
        private const string DataFolderRoot = "Assets/_Project/Data";
        private const string CrystalPath = "Assets/_Project/Prefabs/Board/Crystal.prefab";
        private const string ShelfMaterialPath = "Assets/_Project/Art/Materials/Shelf_Wood.mat";
        private const string PedestalMaterialPath = "Assets/_Project/Art/Materials/Pedestal_Stone.mat";

        [MenuItem("Rune Defense/Scenes/Build Bootstrap scene")]
        public static void BuildBootstrap()
        {
            // Assets must be loaded AFTER NewScene: creating a new scene can unload assets
            // that only a local variable referenced, and they serialize as null.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var level = AssetDatabase.LoadAssetAtPath<LevelConfig>(LevelPath);
            if (level == null)
            {
                Debug.LogError($"[SceneBuilder] missing level config at {LevelPath} - run ContentGenerator first");
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }

            // --- Board -------------------------------------------------------------
            var app = new GameObject("App");
            var board = new GameObject("Board");
            board.transform.SetParent(app.transform, false);
            app.transform.position = new Vector3(0f, 0.75f, 0.45f);
            app.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            board.transform.localPosition = Vector3.zero;

            var boardView = board.AddComponent<BoardView>();

            var crystalSpawn = new GameObject("CrystalSpawn");
            crystalSpawn.transform.SetParent(app.transform, false);
            // Top of the stone dais BoardView builds under the crystal.
            crystalSpawn.transform.localPosition = Vector3.up * 0.0065f;

            var runtime = app.AddComponent<GameRuntime>();
            SetRef(runtime, "level", level);
            SetRef(runtime, "boardView", boardView);
            SetRef(boardView, "portalPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Board/Portal.prefab"));
            SetRef(runtime, "crystalPrefab", AssetDatabase.LoadAssetAtPath<Crystal>(CrystalPath));
            SetRef(runtime, "crystalSpawn", crystalSpawn.transform);
            SetRefArray(runtime, "units", LoadUnits());
            SetRef(runtime, "fusion", AssetDatabase.LoadAssetAtPath<FusionBook>($"{DataFolderRoot}/FusionBook.asset"));
            SetRef(runtime, "talents", AssetDatabase.LoadAssetAtPath<TalentBook>($"{DataFolderRoot}/TalentBook.asset"));

            var library = app.AddComponent<LevelLibrary>();
            SetRefArray(library, "levels", new Object[]
            {
                AssetDatabase.LoadAssetAtPath<LevelConfig>($"{DataFolderRoot}/Levels/Level1.asset"),
                AssetDatabase.LoadAssetAtPath<LevelConfig>($"{DataFolderRoot}/Levels/Level2.asset"),
                AssetDatabase.LoadAssetAtPath<LevelConfig>($"{DataFolderRoot}/Levels/Level3.asset"),
                AssetDatabase.LoadAssetAtPath<LevelConfig>($"{DataFolderRoot}/Levels/LevelEndless.asset")
            });
            SetRef(runtime, "library", library);
            SetRef(runtime, "slap", AssetDatabase.LoadAssetAtPath<SlapSettings>($"{DataFolderRoot}/SlapSettings.asset"));
            SetRef(runtime, "dragonSettings", AssetDatabase.LoadAssetAtPath<DragonSettings>($"{DataFolderRoot}/DragonSettings.asset"));
            SetRef(runtime, "dragonPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Board/Dragon.prefab"));
            // --- Light -------------------------------------------------------------
            var lightGo = new GameObject("KeyLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            // Warm low sun from the player's left-back, cool sky fill from above, dark earth bounce:
            // the miniatures read as lit by late afternoon light, torches and crystal add light pools.
            light.color = new Color(1f, 0.87f, 0.7f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(42f, 215f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.5f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.35f, 0.3f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.13f, 0.11f);
            RenderSettings.fog = false;

            // --- Editor preview camera --------------------------------------------
            var cameraGo = new GameObject("PreviewCamera");
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
            camera.nearClipPlane = 0.02f;
            camera.farClipPlane = 20f;
            camera.fieldOfView = 55f;
            cameraGo.transform.position = new Vector3(0f, 1.45f, -0.55f);
            cameraGo.transform.LookAt(board.transform.position + Vector3.up * 0.02f);
            cameraGo.AddComponent<PreviewCameraGate>();
            cameraGo.AddComponent<AudioListener>();

            // --- XR rig ------------------------------------------------------------
            var xrRoot = new GameObject("XR");
            var rigGo = new GameObject("OVRCameraRig");
            rigGo.transform.SetParent(xrRoot.transform, false);
            var rig = rigGo.AddComponent<OVRCameraRig>();
            var manager = rigGo.AddComponent<OVRManager>();
            manager.trackingOriginType = OVRManager.TrackingOrigin.FloorLevel;
            // Same fixes the Meta Project Setup Tool applies, so a rebuild does not undo them.
            manager.isInsightPassthroughEnabled = true;
            foreach (var rigCamera in rigGo.GetComponentsInChildren<Camera>(true))
            {
                rigCamera.clearFlags = CameraClearFlags.SolidColor;
                rigCamera.backgroundColor = Color.clear;
            }

            // The rig does not add a listener; without one the headset build is silent.
            if (rig.centerEyeAnchor != null && rig.centerEyeAnchor.GetComponent<AudioListener>() == null)
                rig.centerEyeAnchor.gameObject.AddComponent<AudioListener>();
            var passthrough = rigGo.AddComponent<OVRPassthroughLayer>();
            var mrRig = rigGo.AddComponent<MrRig>();
            SetRef(mrRig, "cameraRig", rig);
            SetRef(mrRig, "passthroughLayer", passthrough);
            var mood = rigGo.AddComponent<PassthroughMood>();
            SetRef(mood, "layer", passthrough);
            SetRef(mood, "runtime", runtime);

            var tracker = new GameObject("EnvironmentRaycast");
            tracker.transform.SetParent(xrRoot.transform, false);
            var envRaycast = tracker.AddComponent<Meta.XR.EnvironmentRaycastManager>();

            // Outside the XR root (disabled on desktop) and outside App (moved onto the confirmed pose).
            var placerGo = new GameObject("SurfacePlacer");
            var placer = placerGo.AddComponent<SurfacePlacer>();
            SetRef(placer, "rig", mrRig);
            SetRef(placer, "environmentRaycast", envRaycast);
            SetRef(placer, "boardRoot", app.transform);
            SetRef(runtime, "placer", placer);
            xrRoot.AddComponent<XrRigGate>();

            // --- Hands ------------------------------------------------------------
            var leftHand = SetupHand(rig, "LeftHandAnchor", OVRHand.Hand.HandLeft);
            var rightHand = SetupHand(rig, "RightHandAnchor", OVRHand.Hand.HandRight);
            SetRef(placer, "leftHand", leftHand.hand);
            SetRef(placer, "rightHand", rightHand.hand);
            SetRef(placer, "aimSource", rig.centerEyeAnchor);
            // Frame and labels are built by SurfacePlacer at runtime.
            var placementGhost = new GameObject("PlacementGhost");
            placementGhost.transform.SetParent(placerGo.transform, false);
            SetRef(placer, "ghost", placementGhost.transform);
            app.AddComponent<RuntimeResources>();

            var summon = new GameObject("HandInteraction");
            summon.transform.SetParent(app.transform, false);

            var handPlacer = summon.AddComponent<HandPlacer>();
            SetRef(handPlacer, "runtime", runtime);
            SetRef(handPlacer, "boardView", boardView);
            SetRef(handPlacer, "boardRoot", board.transform);
            SetHandRefs(handPlacer, "hands", leftHand.hand, rightHand.hand);
            SetHandRefs(handPlacer, "skeletons", leftHand.skeleton, rightHand.skeleton);
            var shelfItems = BuildShelf(board.transform, LoadUnits());
            SetRefArray(handPlacer, "shelfItems", shelfItems);

            // Spells: caster on the app, a stand of three orbs by the right-hand keys.
            var spells = new Object[]
            {
                AssetDatabase.LoadAssetAtPath<SpellDefinition>($"{DataFolderRoot}/Spells/Meteor.asset"),
                AssetDatabase.LoadAssetAtPath<SpellDefinition>($"{DataFolderRoot}/Spells/IceWall.asset"),
                AssetDatabase.LoadAssetAtPath<SpellDefinition>($"{DataFolderRoot}/Spells/ChainLightning.asset")
            };
            var caster = app.AddComponent<SpellCaster>();
            SetRef(caster, "runtime", runtime);
            SetRefArray(caster, "spells", spells);
            SetRef(handPlacer, "caster", caster);
            SetRefArray(handPlacer, "spellOrbs", BuildSpellStand(board.transform, spells, caster, runtime));

            // Wrist menu: mana and spells above the left palm when it turns up (stand stays for controllers/PC).
            var wrist = summon.AddComponent<WristMenu>();
            SetRef(wrist, "hand", leftHand.hand);
            SetRef(wrist, "skeleton", leftHand.skeleton);
            SetRef(wrist, "head", rig.centerEyeAnchor);
            SetRef(wrist, "runtime", runtime);
            SetRef(wrist, "caster", caster);
            SetRef(wrist, "placer", handPlacer);

            var upgradeHints = summon.AddComponent<UpgradeHints>();
            SetRef(upgradeHints, "runtime", runtime);
            SetRef(upgradeHints, "placer", handPlacer);

            var runeGesture = summon.AddComponent<RuneSummonGesture>();
            SetRef(runeGesture, "hand", rightHand.hand);
            SetRef(runeGesture, "skeleton", rightHand.skeleton);
            SetRef(runeGesture, "placer", handPlacer);
            SetRef(runeGesture, "runtime", runtime);

            var bridge = summon.AddComponent<RuneSummonBridge>();
            SetRef(bridge, "gesture", runeGesture);
            SetRef(bridge, "placer", handPlacer);
            SetRef(bridge, "runtime", runtime);

            var poke = summon.AddComponent<PokeInput>();
            SetRef(poke, "placer", handPlacer);
            SetRef(poke, "runtime", runtime);
            SetHandRefs(poke, "hands", leftHand.hand, rightHand.hand);

            var controller = app.AddComponent<ControllerDriver>();
            SetRef(controller, "rig", rig);
            SetRef(controller, "surface", placer);
            SetRef(controller, "runtime", runtime);
            SetRef(controller, "placer", handPlacer);

            AddHandVisual(leftHand, handPlacer, runeGesture);
            AddHandVisual(rightHand, handPlacer, runeGesture);

            // --- Diegetic UI -------------------------------------------------------
            var hudGo = new GameObject("Hud");
            hudGo.transform.SetParent(board.transform, false);
            var hud = hudGo.AddComponent<DiegeticHud>();
            SetRef(hud, "runtime", runtime);
            SetRef(hud, "boardView", boardView);
            SetRef(hud, "placer", handPlacer);

            var menuGo = new GameObject("Menu");
            menuGo.transform.SetParent(board.transform, false);
            var menu = menuGo.AddComponent<MenuPanel>();
            SetRef(menu, "runtime", runtime);

            var hintsGo = new GameObject("OnboardingHints");
            hintsGo.transform.SetParent(board.transform, false);
            var hints = hintsGo.AddComponent<OnboardingHints>();
            SetRef(hints, "runtime", runtime);
            SetRef(hints, "placer", handPlacer);
            SetRef(hints, "boardView", boardView);
            SetRef(hints, "hud", hud);

            var desktopGo = new GameObject("DesktopHandDriver");
            desktopGo.transform.SetParent(app.transform, false);
            var desktop = desktopGo.AddComponent<DesktopHandDriver>();
            SetRef(desktop, "boardView", boardView);
            SetRef(desktop, "placer", handPlacer);
            SetRef(desktop, "gesture", runeGesture);
            SetRef(desktop, "targetCamera", camera);
            SetRef(desktop, "runtime", runtime);
            SetRef(desktop, "surface", placer);

            // --- Save --------------------------------------------------------------
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath) ?? "Assets/_Project/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();

            Debug.Log($"[SceneBuilder] saved {ScenePath}");
            var errors = new List<string>();
            ContentValidator.ValidateScene(ScenePath, errors);
            ContentValidator.Report(errors);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static UnitDefinition[] LoadUnits()
        {
            var guids = AssetDatabase.FindAssets("t:UnitDefinition", new[] { "Assets/_Project/Data/Units" });
            var result = new List<UnitDefinition>(guids.Length);
            foreach (var guid in guids)
            {
                var unit = AssetDatabase.LoadAssetAtPath<UnitDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (unit != null) result.Add(unit);
            }

            result.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return result.ToArray();
        }

        private static (OVRHand hand, OVRSkeleton skeleton) SetupHand(OVRCameraRig rig, string anchorName,
            OVRHand.Hand side)
        {
            var anchor = rig.transform.Find("TrackingSpace/" + anchorName);
            if (anchor == null)
            {
                foreach (var candidate in rig.GetComponentsInChildren<Transform>(true))
                {
                    if (candidate.name != anchorName) continue;
                    anchor = candidate;
                    break;
                }
            }

            if (anchor == null)
            {
                Debug.LogWarning($"[SceneBuilder] hand anchor '{anchorName}' not found");
                return (null, null);
            }

            var go = anchor.gameObject;
            var hand = go.GetComponent<OVRHand>();
            if (hand == null) hand = go.AddComponent<OVRHand>();
            var skeleton = go.GetComponent<OVRSkeleton>();
            if (skeleton == null) skeleton = go.AddComponent<OVRSkeleton>();

            var handObject = new SerializedObject(hand);
            handObject.FindProperty("HandType").intValue = (int)side;
            handObject.ApplyModifiedPropertiesWithoutUndo();

            var provider = (OVRSkeleton.IOVRSkeletonDataProvider)hand;
            var skeletonObject = new SerializedObject(skeleton);
            skeletonObject.FindProperty("_skeletonType").intValue = (int)provider.GetSkeletonType();
            skeletonObject.ApplyModifiedPropertiesWithoutUndo();

            return (hand, skeleton);
        }

        private static Object[] BuildShelf(Transform board, UnitDefinition[] units)
        {
            var shelf = new GameObject("Shelf");
            shelf.transform.SetParent(board, false);

            // Eight figurines in one row; their name tags alternate between two lines (DiegeticHud).
            var half = 0.32f;
            var z = 0.40f;
            var items = new List<Object>(units.Length);
            var ordered = new List<UnitDefinition>(units.Length);
            foreach (var unit in units)
                if (unit != null && unit.onShelf) ordered.Add(unit);
            ordered.Sort((a, b) => a.manaCost.CompareTo(b.manaCost));

            // Plank the pedestals stand on; its bottom lies on the table like the board slab.
            var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = "ShelfPlank";
            UnityEngine.Object.DestroyImmediate(plank.GetComponent<Collider>());
            plank.transform.SetParent(shelf.transform, false);
            plank.transform.localPosition = new Vector3(0f, -0.025f, 0.445f);
            plank.transform.localScale = new Vector3(0.78f, 0.01f, 0.2f);
            var plankRenderer = plank.GetComponent<Renderer>();
            plankRenderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ShelfMaterialPath);
            plankRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            for (var i = 0; i < ordered.Count; i++)
            {
                var unit = ordered[i];
                if (unit == null) continue;

                // Cheapest on the player's left (board-local +X).
                var x = Mathf.Lerp(half, -half, ordered.Count == 1 ? 0.5f : i / (float)(ordered.Count - 1));

                var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pedestal.name = $"Pedestal_{unit.name}";
                UnityEngine.Object.DestroyImmediate(pedestal.GetComponent<Collider>());
                pedestal.transform.SetParent(shelf.transform, false);
                pedestal.transform.localPosition = new Vector3(x, -0.016f, z);
                pedestal.transform.localScale = new Vector3(0.06f, 0.008f, 0.06f);
                var pedestalRenderer = pedestal.GetComponent<Renderer>();
                pedestalRenderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(PedestalMaterialPath);
                pedestalRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var itemGo = new GameObject($"Shelf_{unit.name}");
                itemGo.transform.SetParent(shelf.transform, false);
                itemGo.transform.localPosition = new Vector3(x, -0.012f, z);

                var item = itemGo.AddComponent<ShelfItem>();
                item.Configure(unit, RuneNameFor(unit));
                item.BuildVisual();
                items.Add(item);
            }

            return items.ToArray();
        }

        // Right of the board (player's right = board-local -X), behind the WAVE/PAUSE keys, in reach of the right hand.
        private static Object[] BuildSpellStand(Transform board, Object[] spells, SpellCaster caster, GameRuntime runtime)
        {
            var stand = new GameObject("SpellStand");
            stand.transform.SetParent(board, false);
            var orbs = new List<Object>(spells.Length);
            for (var i = 0; i < spells.Length; i++)
            {
                var go = new GameObject($"SpellOrb_{(spells[i] != null ? spells[i].name : i.ToString())}");
                go.transform.SetParent(stand.transform, false);
                go.transform.localPosition = new Vector3(-0.35f - i * 0.065f, 0f, 0.285f);
                var orb = go.AddComponent<SpellOrb>();
                orb.Configure((SpellDefinition)spells[i], caster, runtime);
                orbs.Add(orb);
            }

            return orbs.ToArray();
        }

        private static string RuneNameFor(UnitDefinition unit)
        {
            switch (unit.name)
            {
                case "Archer": return RuneTemplates.Archer;
                case "FrostSpirit": return RuneTemplates.Frost;
                case "FireTotem": return RuneTemplates.Fire;
                case "StoneGolem": return RuneTemplates.Golem;
                default: return "";
            }
        }

        private static void AddHandVisual((OVRHand hand, OVRSkeleton skeleton) hand, HandPlacer placer,
            RuneSummonGesture gesture)
        {
            if (hand.skeleton == null) return;

            var visual = hand.skeleton.gameObject.AddComponent<HandWireVisual>();
            SetRef(visual, "hand", hand.hand);
            SetRef(visual, "placer", placer);
            SetRef(visual, "gesture", gesture);
        }

        private static void SetHandRefs(Object target, string fieldName, OVRHand left, OVRHand right)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogError($"[SceneBuilder] field '{fieldName}' not found on {target.GetType().Name}");
                return;
            }

            property.arraySize = 2;
            property.GetArrayElementAtIndex(0).objectReferenceValue = left;
            property.GetArrayElementAtIndex(1).objectReferenceValue = right;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetHandRefs(Object target, string fieldName, OVRSkeleton left, OVRSkeleton right)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogError($"[SceneBuilder] field '{fieldName}' not found on {target.GetType().Name}");
                return;
            }

            property.arraySize = 2;
            property.GetArrayElementAtIndex(0).objectReferenceValue = left;
            property.GetArrayElementAtIndex(1).objectReferenceValue = right;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetRef(Object target, string fieldName, Object value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogError($"[SceneBuilder] field '{fieldName}' not found on {target.GetType().Name}");
                return;
            }

            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetRefArray(Object target, string fieldName, Object[] values)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogError($"[SceneBuilder] field '{fieldName}' not found on {target.GetType().Name}");
                return;
            }

            property.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
