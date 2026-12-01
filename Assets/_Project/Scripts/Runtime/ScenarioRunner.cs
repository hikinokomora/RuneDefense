#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Data;
using RuneDefense.MR;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Play Mode scenario for verification without a headset: places the board through the real
    /// SurfacePlacer, plays a level with a scripted builder bot through the public GameRuntime API,
    /// captures screenshots and writes the honest outcome (victory, defeat, timeout) to a log file.
    /// Runs the normal Awake/Start/Update lifecycle; never writes player progress.
    /// </summary>
    public sealed class ScenarioRunner : MonoBehaviour
    {
        public const string OutputFolder = "C:/Users/aam85/AppData/Local/Temp/opencode/rune_runs";

        public enum Bot
        {
            None,
            Cheapest,
            Mixed
        }

        public static ScenarioRunner Active { get; private set; }

        public string RunName = "run";
        public int LevelIndex;
        public float TimeScale = 4f;
        public float MaxGameSeconds = 900f;
        public Bot BotKind = Bot.Mixed;
        public float BuildIntervalSeconds = 1.5f;
        public float[] CaptureTimes = { 30f, 120f };

        public bool Done { get; private set; }
        public string Outcome { get; private set; } = "RUNNING";

        private readonly StringBuilder _log = new StringBuilder(4096);
        private int _previousSelected;

        public static ScenarioRunner Launch(string runName, int levelIndex, Bot bot = Bot.Mixed, float timeScale = 4f)
        {
            if (Active != null) Destroy(Active.gameObject);
            var go = new GameObject("ScenarioRunner");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<ScenarioRunner>();
            runner.RunName = runName;
            runner.LevelIndex = levelIndex;
            runner.BotKind = bot;
            runner.TimeScale = timeScale;
            Active = runner;
            return runner;
        }

        private void Start()
        {
            _previousSelected = SaveService.SelectedLevel;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            GameRuntime.VerificationMode = true;
            var runtime = FindAnyObjectByType<GameRuntime>();
            if (runtime == null) { Finish("ERROR", "GameRuntime missing", null); yield break; }

            SaveService.SelectedLevel = LevelIndex;
            if (runtime.Context != null)
            {
                var old = runtime;
                runtime.RestartLevel(LevelIndex);
                var frames = 0;
                while ((runtime == null || runtime == old) && frames++ < 300)
                {
                    yield return null;
                    runtime = FindAnyObjectByType<GameRuntime>();
                }
            }

            // The real mouse would fight the scripted pointer.
            var desktop = FindAnyObjectByType<DesktopHandDriver>();
            if (desktop != null) desktop.enabled = false;

            var surface = FindAnyObjectByType<SurfacePlacer>();
            var camera = FindPreviewCamera();
            if (surface != null && surface.RequiresPlacement && !surface.IsPlaced && camera != null)
            {
                for (var i = 0; i < 6; i++)
                {
                    surface.AimWithRay(camera.ViewportPointToRay(new Vector3(0.5f, 0.42f, 0f)));
                    yield return null;
                }

                Capture(camera, "placement");
                Log($"placement mode={surface.CurrentMode}");
                surface.Confirm();
            }

            var wait = 0;
            while (runtime.Context == null && wait++ < 120) yield return null;
            if (runtime.Context == null) { Finish("ERROR", "session did not start", camera); yield break; }

            yield return null;
            yield return null;
            Capture(camera, "menu");
            runtime.Play();
            yield return null;
            Capture(camera, "start");
            Log($"level={runtime.LevelIndex} '{runtime.Context.Level.name}' mana={runtime.Context.Economy.Mana} " +
                $"board={runtime.BoardTransform.position} scale={runtime.BoardTransform.lossyScale.x:0.00}");

            Time.timeScale = TimeScale;
            var gameTime = 0f;
            var nextBuild = 0f;
            var nextReport = 10f;
            var shot = 0;
            var placed = 0;
            var cursor = 0;
            runtime.BeginWaves();

            while (!runtime.IsGameOver && gameTime < MaxGameSeconds)
            {
                yield return null;
                if (runtime.IsPaused) continue;
                gameTime += Time.deltaTime;

                // Waves after the first start on their own timer; the bot also starts them early.
                if (runtime.Context.Waves.State == Gameplay.Waves.WaveController.WaveState.Preparation &&
                    runtime.Context.Waves.PrepTimeLeft < 10f)
                    runtime.BeginWaves();

                if (BotKind != Bot.None && gameTime >= nextBuild)
                {
                    nextBuild = gameTime + BuildIntervalSeconds;
                    if (BuildStep(runtime, ref cursor)) placed++;
                }

                if (gameTime >= nextReport)
                {
                    nextReport += 10f;
                    var c = runtime.Context;
                    Log($"t={gameTime:0}s wave={c.Waves.CurrentWaveIndex + 1}/{c.Waves.WaveCount} state={c.Waves.State} " +
                        $"hp={c.Crystal.Hp} mana={c.Economy.Mana} enemies={c.Registry.ActiveCount} units={placed}");
                }

                if (shot < CaptureTimes.Length && gameTime >= CaptureTimes[shot])
                {
                    Capture(camera, $"t{CaptureTimes[shot]:0}");
                    shot++;
                }
            }

            Time.timeScale = 1f;
            yield return null;
            EyeCapture.Capture(runtime.BoardTransform, $"{OutputFolder}/{RunName}_eye_end.png");
            var outcome = runtime.Won ? "VICTORY" : runtime.IsGameOver ? "DEFEAT" : "TIMEOUT";
            var ctx = runtime.Context;
            Finish(outcome, $"level={runtime.LevelIndex} duration={gameTime:0}s wave={ctx.Waves.CurrentWaveIndex + 1}/{ctx.Waves.WaveCount} " +
                            $"hp={ctx.Crystal.Hp} enemiesLeft={ctx.Registry.ActiveCount} mana={ctx.Economy.Mana} units={placed}", camera);
        }

        private bool BuildStep(GameRuntime runtime, ref int cursor)
        {
            var defs = runtime.Definitions;
            var mana = runtime.Context.Economy.Mana;
            UnitDefinition chosen = null;

            if (BotKind == Bot.Cheapest)
            {
                for (var i = 0; i < defs.Length; i++)
                    if (defs[i] != null && defs[i].manaCost <= mana && (chosen == null || defs[i].manaCost < chosen.manaCost))
                        chosen = defs[i];
            }
            else
            {
                // Rotate through all four roles; wait for mana instead of falling back to the cheapest.
                chosen = defs[cursor % defs.Length];
                if (chosen == null || chosen.manaCost > mana) return false;
            }

            if (chosen == null) return false;

            // Upgrade an existing unit of this type first when one is near the route start; otherwise
            // take the free route-adjacent cell farthest from the crystal.
            var grid = runtime.Grid;
            var center = grid.CellToWorld(runtime.Context.Level.CenterCell);
            var best = new Vector2Int(-1, -1);
            var bestScore = float.MinValue;
            var cells = grid.PlaceableCells;
            for (var i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                if (!grid.TryGetCell(cell, out var data)) continue;
                var upgrade = data.occupant is Unit unit && unit.Definition == chosen && unit.Level < UnitStats.MaxLevel;
                if (!grid.CanPlace(cell) && !upgrade) continue;
                var score = (grid.CellToWorld(cell) - center).sqrMagnitude + (upgrade ? -0.02f : 0f);
                if (score <= bestScore) continue;
                bestScore = score;
                best = cell;
            }

            if (best.x < 0 || !runtime.TryPlace(chosen, best)) return false;
            cursor++;
            return true;
        }

        private void Finish(string outcome, string details, Camera camera)
        {
            Time.timeScale = 1f;
            Outcome = outcome;
            Capture(camera, "end");
            Log($"OUTCOME {outcome} {details}");
            Directory.CreateDirectory(OutputFolder);
            File.WriteAllText($"{OutputFolder}/{RunName}.log", _log.ToString());
            SaveService.SelectedLevel = _previousSelected;
            GameRuntime.VerificationMode = false;
            Done = true;
        }

        private void Log(string line)
        {
            var text = $"[Scenario {RunName}] {line}";
            _log.AppendLine(text);
            Debug.Log(text);
        }

        private static Camera FindPreviewCamera()
        {
            var go = GameObject.Find("PreviewCamera");
            return go != null ? go.GetComponent<Camera>() : Camera.main;
        }

        public void Capture(Camera camera, string name)
        {
            if (camera == null) return;
            Directory.CreateDirectory(OutputFolder);
            var rt = RenderTexture.GetTemporary(1280, 720, 24);
            var previous = camera.targetTexture;
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            texture.Apply();
            File.WriteAllBytes($"{OutputFolder}/{RunName}_{name}.png", texture.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = previous;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(texture);
        }
    }
}
#endif
