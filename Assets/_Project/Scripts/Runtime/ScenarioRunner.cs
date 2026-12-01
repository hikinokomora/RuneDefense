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
            Mixed,
            Smart,
            ArchersOnly,
            /// <summary>Smart choices among the long/short-range newcomers only; captures meteors, impacts, crystal hits.</summary>
            Showcase,
            /// <summary>Smart bot limited to the original four defenders (regression check of the old balance).</summary>
            Classic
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

        /// <summary>Plays the levels one after another; each run writes its log, the suite appends a summary line.</summary>
        public static void LaunchSuite(string suiteName, Bot bot, float timeScale, params int[] levels)
        {
            if (levels == null || levels.Length == 0) return;
            File.WriteAllText($"{OutputFolder}/{suiteName}_summary.log", "");
            var first = Launch($"{suiteName}_L{levels[0]}", levels[0], bot, timeScale);
            first._suite = suiteName;
            first._queue = new System.Collections.Generic.Queue<int>(levels);
            first._queue.Dequeue();
        }

        private string _suite;
        private System.Collections.Generic.Queue<int> _queue;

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
                var reloadFrames = 0;
                while ((runtime == null || runtime == old) && reloadFrames++ < 300)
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
            EyeCapture.Capture(runtime.BoardTransform, $"{OutputFolder}/{RunName}_eye_start.png");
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

            var combatFx = runtime.GetComponent<CombatFx>();
            int meteorShots = 0, meteorHitShots = 0, impactShots = 0, crystalShots = 0;
            var lastEventShot = -10f;
            var crystalHit = false;
            if (BotKind == Bot.Showcase && runtime.Context.Crystal != null)
                runtime.Context.Crystal.HealthChanged += (hp, max) => crystalHit = true;

            var gcRecorder = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            var mainRecorder = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "Main Thread", 1);
            // Breakdown of the frame: scripts, late scripts, rendering, waiting for the GPU (editor numbers).
            string[] markerNames = { "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate",
                "PostLateUpdate.FinishFrameRendering", "Gfx.WaitForPresentOnGfxThread", "PostLateUpdate.UpdateAllRenderers" };
            var markers = new Unity.Profiling.ProfilerRecorder[markerNames.Length];
            var markerTotals = new double[markerNames.Length];
            for (var m = 0; m < markers.Length; m++)
                markers[m] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, markerNames[m], 1);
            long gcTotal = 0, gcMax = 0;
            int gcFrames = 0, frames = 0;
            double mainTotal = 0, mainMax = 0;

            while (!runtime.IsGameOver && gameTime < MaxGameSeconds)
            {
                yield return null;
                if (runtime.IsPaused) continue;
                gameTime += Time.deltaTime;

                if (runtime.Context.Waves.State == Gameplay.Waves.WaveController.WaveState.Combat && frames < 100000)
                {
                    frames++;
                    var gc = gcRecorder.Valid ? gcRecorder.LastValue : 0;
                    gcTotal += gc;
                    if (gc > 0) gcFrames++;
                    if (gc > gcMax) gcMax = gc;
                    var ms = mainRecorder.Valid ? mainRecorder.LastValue * 1e-6 : 0;
                    for (var m = 0; m < markers.Length; m++) if (markers[m].Valid) markerTotals[m] += markers[m].LastValue * 1e-6;
                    mainTotal += ms;
                    if (ms > mainMax) mainMax = ms;
                }

                // Waves after the first start on their own timer; the bot also starts them early.
                if (runtime.Context.Waves.State == Gameplay.Waves.WaveController.WaveState.Preparation &&
                    runtime.Context.Waves.PrepTimeLeft < 5f)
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

                if (BotKind == Bot.Showcase && combatFx != null && gameTime - lastEventShot > 6f)
                {
                    string tag = null;
                    if (meteorShots < 2 && combatFx.MeteorsInFlight > 0) tag = "meteor" + meteorShots++;
                    else if (meteorHitShots < 2 && Time.time - combatFx.LastMeteorImpactTime < 0.04f) tag = "meteorhit" + meteorHitShots++;
                    else if (impactShots < 2 && Time.time - combatFx.LastImpactTime < 0.04f) tag = "impact" + impactShots++;
                    else if (crystalShots < 2 && crystalHit) tag = "crystal" + crystalShots++;
                    if (tag != null)
                    {
                        lastEventShot = gameTime;
                        EyeCapture.Capture(runtime.BoardTransform, $"{OutputFolder}/{RunName}_eye_{tag}.png");
                    }
                }

                crystalHit = false;

                if (shot < CaptureTimes.Length && gameTime >= CaptureTimes[shot])
                {
                    Capture(camera, $"t{CaptureTimes[shot]:0}");
                    EyeCapture.Capture(runtime.BoardTransform, $"{OutputFolder}/{RunName}_eye_t{CaptureTimes[shot]:0}.png");
                    shot++;
                }
            }

            Log($"PERF combatFrames={frames} gcAvg={(frames > 0 ? gcTotal / frames : 0)}B gcMax={gcMax}B " +
                $"framesWithGc={(frames > 0 ? gcFrames * 100 / frames : 0)}% mainAvg={(frames > 0 ? mainTotal / frames : 0):0.00}ms mainMax={mainMax:0.00}ms (editor)");
            var breakdown = new StringBuilder("PERF breakdown:");
            for (var m = 0; m < markers.Length; m++)
            {
                breakdown.Append(' ').Append(markerNames[m]).Append('=')
                    .Append(markers[m].Valid && frames > 0 ? (markerTotals[m] / frames).ToString("0.00") + "ms" : "n/a");
                markers[m].Dispose();
            }

            Log(breakdown.ToString());
            gcRecorder.Dispose();
            mainRecorder.Dispose();

            Time.timeScale = 1f;
            yield return null;
            EyeCapture.Capture(runtime.BoardTransform, $"{OutputFolder}/{RunName}_eye_end.png");
            // Finale (fireworks or torches dying) a moment later.
            yield return new WaitForSecondsRealtime(1.3f);
            EyeCapture.Capture(runtime.BoardTransform, $"{OutputFolder}/{RunName}_eye_finale.png");
            var outcome = runtime.Won ? "VICTORY" : runtime.IsGameOver ? "DEFEAT" : "TIMEOUT";
            var ctx = runtime.Context;
            Finish(outcome, $"level={runtime.LevelIndex} duration={gameTime:0}s wave={ctx.Waves.CurrentWaveIndex + 1}/{ctx.Waves.WaveCount} " +
                            $"hp={ctx.Crystal.Hp} enemiesLeft={ctx.Registry.ActiveCount} mana={ctx.Economy.Mana} actions={placed} " +
                            $"onBoard={runtime.UnitCount} merges={_merges} mix={MixText()}", camera);
        }

        // Smart bot state: road samples and cached coverage per (cell, range).
        private readonly System.Collections.Generic.List<Vector3> _roadSamples = new System.Collections.Generic.List<Vector3>(256);
        private readonly System.Collections.Generic.Dictionary<long, int> _coverage = new System.Collections.Generic.Dictionary<long, int>(512);
        private float _waitingSince = -1f;
        public string BotSummary { get; private set; } = "";
        private readonly System.Collections.Generic.Dictionary<string, int> _placedByType = new System.Collections.Generic.Dictionary<string, int>();
        private int _merges;
        private bool _loggedNoChoice;
        private int _failedPlacements;

        /// <summary>
        /// Road samples within range, with diminishing returns (^0.8): a single-target unit cannot use all of a
        /// long road at once, so pure coverage overrated the 2.6-cell crossbow (smart8 lost L3 at wave 3).
        /// </summary>
        private float Coverage(GameRuntime runtime, Vector2Int cell, float rangeCells)
        {
            return Mathf.Pow(RoadSamples(runtime, cell, rangeCells), 0.8f);
        }

        private int RoadSamples(GameRuntime runtime, Vector2Int cell, float rangeCells)
        {
            var key = ((long)(cell.x * 16 + cell.y) << 20) | (long)(rangeCells * 1000f);
            if (_coverage.TryGetValue(key, out var value)) return value;
            if (_roadSamples.Count == 0)
            {
                var routes = runtime.Context.Routes;
                var step = runtime.Grid.CellSize * 0.2f;
                for (var r = 0; r < routes.Count; r++)
                {
                    var route = routes.Get(r);
                    if (route == null) continue;
                    for (var d = 0f; d < route.Length; d += step) _roadSamples.Add(route.EvaluatePosition(d));
                }
            }

            var center = runtime.Grid.CellToWorld(cell);
            var radius = rangeCells * runtime.Grid.CellSize;
            var sqr = radius * radius;
            value = 0;
            for (var i = 0; i < _roadSamples.Count; i++)
                if ((_roadSamples[i] - center).sqrMagnitude <= sqr) value++;
            _coverage[key] = value;
            return value;
        }

        private readonly System.Collections.Generic.Dictionary<EnemyDefinition, float> _hpShare =
            new System.Collections.Generic.Dictionary<EnemyDefinition, float>();

        /// <summary>Share of total enemy health per type over the level (what a player sees coming).</summary>
        private void ComputeEnemyMix(LevelConfig level)
        {
            _hpShare.Clear();
            if (level.IsEndless)
            {
                _hpShare[level.endless.goblin] = 0.4f;
                _hpShare[level.endless.orc] = 0.3f;
                _hpShare[level.endless.wraith] = 0.2f;
                _hpShare[level.endless.boss] = 0.1f;
                return;
            }

            var total = 0f;
            if (level.waves != null)
                foreach (var wave in level.waves)
                foreach (var group in wave.groups)
                {
                    var hp = group.count * group.enemy.maxHealth;
                    _hpShare[group.enemy] = (_hpShare.TryGetValue(group.enemy, out var v) ? v : 0f) + hp;
                    total += hp;
                }

            if (total <= 0f) return;
            var keys = new System.Collections.Generic.List<EnemyDefinition>(_hpShare.Keys);
            foreach (var key in keys) _hpShare[key] /= total;
        }

        /// <summary>Damage-per-second worth of a unit type per covered road sample, after armor and crowds.</summary>
        private float RoleWeight(UnitDefinition definition, int level)
        {
            var hit = UnitStats.Damage(definition, level);
            var interval = definition.attackIntervalSeconds;
            if (definition.attackKind == UnitAttackKind.SlowAura)
            {
                var slowable = 0f;
                foreach (var pair in _hpShare) if (!pair.Key.immuneToSlow) slowable += pair.Value;
                return 9f * slowable;
            }

            var value = 0f;
            foreach (var pair in _hpShare)
            {
                if (pair.Key.flying && !definition.hitsFlying) continue;
                var dps = pair.Key.DamageAfterArmor(definition.projectile ? hit * (1f - pair.Key.projectileBlock) : hit) / interval;
                if (definition.attackKind == UnitAttackKind.AreaOfEffect)
                    dps *= pair.Key.maxHealth < 60f ? 2.5f : pair.Key.maxHealth < 100f ? 1.5f : 1f;
                else if (definition.attackKind == UnitAttackKind.SplashAtTarget || definition.attackKind == UnitAttackKind.Meteor)
                    dps *= pair.Key.maxHealth < 60f ? 2f : pair.Key.maxHealth < 100f ? 1.4f : 1f;
                else if (hit > pair.Key.maxHealth) dps *= pair.Key.maxHealth / hit; // overkill
                value += pair.Value * dps;
            }

            // The showcase must actually field the siege units it is there to film.
            if (BotKind == Bot.Showcase && definition.fx == UnitFx.Boulder) value *= 2.5f;
            if (BotKind == Bot.Showcase && definition.fx == UnitFx.Meteor) value *= 6f;
            return value;
        }

        private bool SmartStep(GameRuntime runtime)
        {
            var defs = runtime.ShelfDefinitions;
            var mana = runtime.Context.Economy.Mana;
            var grid = runtime.Grid;
            var cells = grid.PlaceableCells;
            float bestValue = 0f, bestAffordable = 0f;
            UnitDefinition bestDef = null, affordableDef = null;
            Vector2Int bestCell = default, affordableCell = default;

            if (_hpShare.Count == 0) ComputeEnemyMix(runtime.Context.Level);
            for (var d = 0; d < defs.Length; d++)
            {
                var def = defs[d];
                if (def == null) continue;
                if (BotKind == Bot.ArchersOnly && def.fx != UnitFx.Arrow) continue;
                if (BotKind == Bot.Classic && def.fx != UnitFx.Arrow && def.fx != UnitFx.Frost && def.fx != UnitFx.Fire &&
                    def.fx != UnitFx.Slam) continue;
                if (BotKind == Bot.Showcase && def.fx != UnitFx.Thrust && def.fx != UnitFx.Bolt && def.fx != UnitFx.Boulder &&
                    def.fx != UnitFx.Meteor) continue;
                var weight = RoleWeight(def, 1);
                for (var i = 0; i < cells.Count; i++)
                {
                    var cell = cells[i];
                    if (!grid.TryGetCell(cell, out var data)) continue;
                    float value;
                    if (data.occupant is Unit unit)
                    {
                        if (unit.Definition != def || unit.Level >= UnitStats.MaxLevel) continue;
                        value = Coverage(runtime, cell, UnitStats.Radius(def, unit.Level + 1)) * RoleWeight(def, unit.Level + 1) -
                                Coverage(runtime, cell, UnitStats.Radius(def, unit.Level)) * RoleWeight(def, unit.Level);
                        if (def.attackKind == UnitAttackKind.SlowAura) value = Coverage(runtime, cell, def.rangeCells) * 2f;
                    }
                    else if (grid.CanPlace(cell))
                    {
                        value = Coverage(runtime, cell, def.rangeCells) * weight;
                        // Slow stacks poorly: one aura per area is enough.
                        if (def.attackKind == UnitAttackKind.SlowAura && CountNearby(runtime, def, cell) > 0) value *= 0.2f;
                    }
                    else continue;

                    var perMana = value / def.manaCost;
                    if (perMana > bestValue) { bestValue = perMana; bestDef = def; bestCell = cell; }
                    if (def.manaCost <= mana && perMana > bestAffordable) { bestAffordable = perMana; affordableDef = def; affordableCell = cell; }
                }
            }

            if (bestDef == null)
            {
                if (!_loggedNoChoice)
                {
                    _loggedNoChoice = true;
                    Log($"bot: no candidate (defs={defs.Length} cells={cells.Count} roadSamples={_roadSamples.Count} mix={_hpShare.Count})");
                }

                return false;
            }

            var chosen = bestDef;
            var target = bestCell;
            if (bestDef.manaCost > mana)
            {
                // Save up for the best move for a while, then settle for the best affordable one.
                if (_waitingSince < 0f) _waitingSince = Time.time;
                if (Time.time - _waitingSince < 6f / Mathf.Max(1f, TimeScale) || affordableDef == null || bestAffordable < bestValue * 0.6f)
                    return false;
                chosen = affordableDef;
                target = affordableCell;
            }

            _waitingSince = -1f;
            var merging = grid.TryGetCell(target, out var targetData) && targetData.occupant != null;
            if (!runtime.TryPlace(chosen, target))
            {
                if (_failedPlacements++ < 3)
                {
                    runtime.EvaluateDrop(chosen, 1, null, target, out var reason);
                    Log($"bot: TryPlace {chosen.name} at {target} failed: {reason ?? "?"} state={runtime.State} mana={mana}");
                }

                return false;
            }

            if (merging) _merges++;
            _placedByType[chosen.name] = (_placedByType.TryGetValue(chosen.name, out var n) ? n : 0) + 1;
            return true;
        }

        private string MixText()
        {
            var text = "";
            foreach (var pair in _placedByType) text += pair.Key + ":" + pair.Value + " ";
            return text.Trim();
        }

        private static int CountNearby(GameRuntime runtime, UnitDefinition def, Vector2Int cell)
        {
            var count = 0;
            for (var dx = -2; dx <= 2; dx++)
            for (var dy = -2; dy <= 2; dy++)
                if (runtime.Grid.TryGetCell(new Vector2Int(cell.x + dx, cell.y + dy), out var data) &&
                    data.occupant is Unit unit && unit.Definition == def) count++;
            return count;
        }

        private bool BuildStep(GameRuntime runtime, ref int cursor)
        {
            if (BotKind == Bot.Smart || BotKind == Bot.ArchersOnly || BotKind == Bot.Showcase || BotKind == Bot.Classic)
                return SmartStep(runtime);
            var defs = runtime.ShelfDefinitions;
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

            if (_suite == null) return;
            File.AppendAllText($"{OutputFolder}/{_suite}_summary.log", $"{RunName}: {outcome} {details}\n");
            if (_queue == null || _queue.Count == 0) return;
            var level = _queue.Dequeue();
            var next = Launch($"{_suite}_L{level}", level, BotKind, TimeScale);
            next._suite = _suite;
            next._queue = _queue;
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
