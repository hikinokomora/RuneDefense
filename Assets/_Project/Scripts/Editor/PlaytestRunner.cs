using System.IO;
using RuneDefense.Gameplay.Data;
using RuneDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RuneDefense.Editor
{
    /// <summary>
    /// Headless session test: builds the session in edit mode (no play mode needed), simulates
    /// a scripted player at a fixed step, renders PNG frames and logs the outcome.
    /// Run via -executeMethod RuneDefense.Editor.PlaytestRunner.Run.
    /// </summary>
    public static class PlaytestRunner
    {
        private const string ScenePath = "Assets/_Project/Scenes/Bootstrap.unity";
        private const string OutputFolder = "C:/Users/aam85/AppData/Local/Temp/opencode/shots";
        private const float StepSeconds = 1f / 30f;
        private const float SessionSeconds = 300f;
        private const float PlaceInterval = 1.2f;

        [MenuItem("Rune Defense/Playtest/Headless simulation")]
        public static void Run()
        {
            try
            {
                Simulate();
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[Playtest] failed: {e}");
                EditorApplication.Exit(1);
            }
        }

        private static void Simulate()
        {
            Directory.CreateDirectory(OutputFolder);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var requestedLevel = ParseLevelArgument();
            SaveService.SelectedLevel = requestedLevel >= 0 ? requestedLevel : 0;

            var runtime = Object.FindAnyObjectByType<GameRuntime>();
            if (runtime == null)
            {
                Debug.LogError("[Playtest] GameRuntime missing in scene");
                EditorApplication.Exit(2);
                return;
            }

            runtime.InitializeSession();

            var hud = Object.FindAnyObjectByType<RuneDefense.UI.DiegeticHud>();
            if (hud != null) hud.Build();            var units = LoadUnits();
            var camera = ResolveCamera();
            Debug.Log($"[Playtest] session built, units={units.Length}, camera={(camera != null ? camera.name : "none")}");
            if (camera != null)
                Debug.Log($"[Playtest] camera pos={camera.transform.position} clear={camera.clearFlags}");
            if (runtime.Context == null)
            {
                Debug.LogError("[Playtest] context is null");
                EditorApplication.Exit(2);
                return;
            }

            var steps = Mathf.CeilToInt(SessionSeconds / StepSeconds);
            var nextPlace = 0f;
            var nextReport = 10f;
            var unitCursor = 0;
            var shotIndex = 0;
            var shotTimes = new[] { 3f, 25f, 55f };
            var totalDamage = 0f;
            var placed = 0;

            runtime.Context.EnemyEvents.OnDamaged = (enemy, damage) => totalDamage += damage;

            for (var step = 0; step < steps; step++)
            {
                var time = step * StepSeconds;
                runtime.TickSession(StepSeconds);

                if (time >= nextPlace)
                {
                    nextPlace = time + PlaceInterval;
                    var before = CountUnits(runtime);
                    unitCursor = PlaceNext(runtime, units, unitCursor);
                    placed += CountUnits(runtime) - before;
                }

                if (time >= nextReport)
                {
                    nextReport = time + 10f;
                    hud?.Refresh();
                    var context = runtime.Context;
                    Debug.Log($"[Playtest t={Mathf.RoundToInt(time)}s] hp={context.Crystal?.Hp} " +
                              $"mana={context.Economy.Mana} enemies={context.Registry.ActiveCount} " +
                              $"units={CountUnits(runtime)} dmg={Mathf.RoundToInt(totalDamage)} wave={context.Waves.CurrentWaveIndex + 1}");
                }

                if (shotIndex < shotTimes.Length && time >= shotTimes[shotIndex])
                {
                    hud?.Refresh();
                    Capture(camera, $"0{shotIndex + 1}_{Mathf.RoundToInt(time)}s");
                    shotIndex++;
                }

                if (runtime.IsGameOver) break;
            }

            Capture(camera, "04_end");

            if (!runtime.IsGameOver)
            {
                runtime.DebugForceResult(true);
                hud?.Refresh();
                var panel = Object.FindAnyObjectByType<RuneDefense.UI.ResultPanel>();
                if (panel != null) panel.ShowResult(true);
                Capture(camera, "05_result");
            }

            var final = runtime.Context;
            Debug.Log($"[Playtest RESULT] crystalHp={final.Crystal?.Hp} " +
                      $"wave={final.Waves.CurrentWaveIndex + 1}/{final.Waves.WaveCount} " +
                      $"activeEnemies={final.Registry.ActiveCount} mana={final.Economy.Mana} " +
                      $"units={CountUnits(runtime)} placed={placed} damage={Mathf.RoundToInt(totalDamage)} " +
                      $"gameOver={runtime.IsGameOver}");

            EditorApplication.Exit(0);
        }

        private static int ParseLevelArgument()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (!string.Equals(args[i], "-rdLevel", System.StringComparison.OrdinalIgnoreCase)) continue;
                if (int.TryParse(args[i + 1], out var level)) return level;
            }

            return -1;
        }

        private static int CountUnits(GameRuntime runtime)
        {
            if (runtime == null || runtime.transform == null) return 0;
            var root = runtime.transform.Find("Units");
            return root != null ? root.childCount : 0;
        }

        private static Camera ResolveCamera()
        {
            var go = GameObject.Find("PreviewCamera");
            if (go != null)
            {
                var cam = go.GetComponent<Camera>();
                if (cam != null) return cam;
            }

            return Camera.main;
        }

        private static int PlaceNext(GameRuntime runtime, UnitDefinition[] units, int cursor)
        {
            if (units.Length == 0 || runtime.Grid == null) return cursor;

            var cells = runtime.Grid.PlaceableCells;
            var mana = runtime.Context.Economy.Mana;

            // Prefer the cheapest unit: a human builds cheap archers first.
            UnitDefinition chosen = null;
            for (var i = 0; i < units.Length; i++)
            {
                var candidate = units[(cursor + i) % units.Length];
                if (candidate == null || candidate.manaCost > mana) continue;
                if (chosen == null || candidate.manaCost < chosen.manaCost) chosen = candidate;
            }

            if (chosen == null) return cursor + 1;

            // Spread along the route: prefer free cells farthest from the crystal (early path coverage).
            var centre = runtime.Grid.CellToWorld(new Vector2Int(runtime.Context.Level.gridSize / 2,
                runtime.Context.Level.gridSize / 2));
            var best = new Vector2Int(-1, -1);
            var bestDistance = -1f;

            for (var i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                if (!runtime.Grid.CanPlace(cell)) continue;
                var distance = (runtime.Grid.CellToWorld(cell) - centre).sqrMagnitude;
                if (distance <= bestDistance) continue;
                bestDistance = distance;
                best = cell;
            }

            if (best.x >= 0 && runtime.TryPlace(chosen, best)) return cursor + 1;
            return cursor + 1;
        }

        private static UnitDefinition[] LoadUnits()
        {
            var guids = AssetDatabase.FindAssets("t:UnitDefinition", new[] { "Assets/_Project/Data/Units" });
            var result = new UnitDefinition[guids.Length];
            for (var i = 0; i < guids.Length; i++)
                result[i] = AssetDatabase.LoadAssetAtPath<UnitDefinition>(AssetDatabase.GUIDToAssetPath(guids[i]));
            return result;
        }

        private static void Capture(Camera camera, string name)
        {
            if (camera == null) return;

            const int width = 960;
            const int height = 540;
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var previous = camera.targetTexture;

            camera.targetTexture = rt;
            camera.Render();

            RenderTexture.active = rt;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();

            var path = $"{OutputFolder}/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());

            RenderTexture.active = null;
            camera.targetTexture = previous;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(texture);

            Debug.Log($"[Playtest] captured {path}");
        }
    }
}
