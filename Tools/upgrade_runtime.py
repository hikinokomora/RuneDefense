from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
S = ROOT / 'Assets/_Project/Scripts'

def edit(path, old, new):
    p = S / path
    text = p.read_text(encoding='utf-8-sig')
    if old not in text:
        raise RuntimeError(f'Missing patch in {path}: {old[:80]}')
    p.write_text(text.replace(old, new), encoding='utf-8')

# Only generated geometry belongs to BoardView.
edit('Presentation/BoardView.cs', 'private Transform _cellsRoot;', 'private Transform _cellsRoot;\n        private Transform _visualRoot;\n        private readonly MaterialPropertyBlock _previewBlock = new MaterialPropertyBlock();')
edit('Presentation/BoardView.cs', 'ClearOldVisuals();', 'ClearOldVisuals();\n            _visualRoot = new GameObject("Geometry").transform;\n            _visualRoot.SetParent(transform, false);')
for name in ['Slab', 'RailN', 'RailS', 'RailE', 'RailW']:
    edit('Presentation/BoardView.cs', f'CreateCube("{name}", transform,', f'CreateCube("{name}", _visualRoot,')
edit('Presentation/BoardView.cs', '_cellsRoot.SetParent(transform, false);', '_cellsRoot.SetParent(_visualRoot, false);')
edit('Presentation/BoardView.cs', 'root.SetParent(transform, false);', 'root.SetParent(_visualRoot, false);')
edit('Presentation/BoardView.cs', 'var block = new MaterialPropertyBlock();', 'var block = _previewBlock;')
edit('Presentation/BoardView.cs', 'for (var i = transform.childCount - 1; i >= 0; i--)\n                Destroy(transform.GetChild(i).gameObject);', 'if (_visualRoot != null) ObjectUtility.Destroy(_visualRoot.gameObject);')

edit('Gameplay/Waves/Spawner.cs', 'for (int i = 0; i < count; i++)\n            {\n                if (pool.CountInactive >= DefaultPoolMaxSize) break;\n\n                Enemy enemy = pool.Get();\n                if (enemy == null) break;\n\n                pool.Release(enemy);\n            }', '''int target = Mathf.Min(count, DefaultPoolMaxSize);
            if (pool.CountInactive >= target) return;
            var parked = new List<Enemy>(target);
            for (int i = 0; i < target; i++)
            {
                Enemy enemy = pool.Get();
                if (enemy == null) break;
                parked.Add(enemy);
            }
            for (int i = 0; i < parked.Count; i++) pool.Release(parked[i]);''')
# Enough for any concurrent group of this type in a wave, not only a single portal.
edit('Gameplay/Core/GameContext.cs', 'Spawner.Prewarm(wave.groups[g].enemy, wave.groups[g].count, EnemyRoot);', '''var definition = wave.groups[g].enemy;
                    int simultaneous = 0;
                    for (int j = 0; j < wave.groups.Count; j++)
                        if (wave.groups[j].enemy == definition) simultaneous += wave.groups[j].count;
                    Spawner.Prewarm(definition, simultaneous, EnemyRoot);''')
edit('Gameplay/Combat/EnemyRegistry.cs', 'float bestProgress = -1f;', 'float bestRemaining = float.MaxValue;')
edit('Gameplay/Combat/EnemyRegistry.cs', 'if (enemy.RouteDistance <= bestProgress) continue;\n\n                bestProgress = enemy.RouteDistance;', 'float remaining = enemy.RouteLength - enemy.RouteDistance;\n                if (remaining >= bestRemaining) continue;\n\n                bestRemaining = remaining;')
edit('Gameplay/Combat/Unit.cs', 'Mathf.Max(0f, definition.aoeRadiusCells) * cellSize', 'UnitStats.Radius(definition, level) * cellSize')
edit('Gameplay/Data/LevelValidator.cs', 'if (step != 1)', 'if (step == 0 || (a.x != b.x && a.y != b.y))')
edit('Gameplay/Data/LevelValidator.cs', 'is not a single orthogonal cell move.', 'is not a nonzero orthogonal segment.')

edit('Runtime/MaterialLibrary.cs', 'material.name = name;', 'material.name = name;\n            material.enableInstancing = true;\n            RuntimeResources.Track(material);')
edit('Runtime/AudioDirector.cs', 'clip.SetData(data, 0);', 'clip.SetData(data, 0);\n            RuntimeResources.Track(clip);')
edit('MR/HandWireVisual.cs', 'private int[] _indices;', 'private int[] _indices;\n        private readonly Matrix4x4[] _matrices = new Matrix4x4[32];')
edit('MR/HandWireVisual.cs', 'if (_skeleton == null || !_skeleton.IsInitialized) return;', '''bool tracked = hand != null && hand.IsTracked && _skeleton != null && _skeleton.IsDataValid;
            if (_lineRenderer != null) _lineRenderer.enabled = tracked;
            if (!tracked || !_skeleton.IsInitialized) return;''')
edit('MR/HandWireVisual.cs', 'var matrices = new Matrix4x4[count];', 'var matrices = _matrices;')
edit('MR/HandWireVisual.cs', '_vertices[vertex++] = parent.position;', '_vertices[vertex++] = transform.InverseTransformPoint(parent.position);')
edit('MR/HandWireVisual.cs', '_vertices[vertex++] = boneTransform.position;', '_vertices[vertex++] = transform.InverseTransformPoint(boneTransform.position);')
edit('MR/HandWireVisual.cs', '_lineMesh.SetVertices(_vertices);\n            var material', '_lineMesh.SetVertices(_vertices);\n            _lineMesh.RecalculateBounds();\n            var material')
edit('MR/HandWireVisual.cs', 'Graphics.DrawMeshInstanced(_jointMesh, 0, material, matrices, count);', 'Graphics.DrawMeshInstanced(_jointMesh, 0, material, matrices, count, null,\n                UnityEngine.Rendering.ShadowCastingMode.Off, false);')

edit('Runtime/GameRuntime.cs', 'public bool IsGameOver { get; private set; }', '''public bool IsGameOver { get; private set; }
        public bool IsPaused { get; private set; }
        public bool HasStarted { get; private set; }
        public bool Won { get; private set; }
        public int LevelIndex => _levelIndex;
        public LevelLibrary Library => library;
        public UnitDefinition[] Definitions => units;
        public bool CanInteract => Context != null && !IsGameOver && !IsPaused;
        public static bool VerificationMode { get; set; }
        public void BeginWaves() { if (CanInteract) { HasStarted = true; Context.Waves.StartWaveEarly(); } }
        public void TogglePause() { if (!IsGameOver) IsPaused = !IsPaused; }
        private void OnApplicationPause(bool paused) { if (paused && HasStarted) IsPaused = true; }
        private void OnDestroy() { Context?.Dispose(); }
        public void RestartLevel(int index)
        {
            if (library == null || index < 0 || index >= library.Count) return;
            if (!VerificationMode && index >= SaveService.UnlockedLevels) return;
            SaveService.SelectedLevel = index;
            if (!VerificationMode) PlayerPrefs.Save();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }''')
edit('Runtime/GameRuntime.cs', 'if (debugInputEnabled) HandleDebugInput();', '')
edit('Runtime/GameRuntime.cs', 'if (Context == null || IsGameOver) return;\n            Context.Tick(deltaTime);', 'if (Context == null || IsGameOver || IsPaused || !HasStarted) return;\n            Context.Tick(deltaTime);')
edit('Runtime/GameRuntime.cs', 'if (definition == null || Context == null) return false;', 'if (definition == null || !CanInteract) return false;')
edit('Runtime/GameRuntime.cs', 'if (!Grid.CanPlace(cell)) return false;', 'if (!Grid.CanPlace(cell) || _units.Count >= 28 || definition.prefab == null ||\n                definition.prefab.GetComponent<Unit>() == null) return false;')
edit('Runtime/GameRuntime.cs', 'if (existing.Level >= UnitStats.MaxLevel) return false;', 'if (existing.Level >= UnitStats.MaxLevel || !existing.IsActive) return false;')
edit('Runtime/GameRuntime.cs', 'crystal.Destroyed += () => _audio.Play(AudioDirector.Sfx.Defeat);', '')
edit('Runtime/GameRuntime.cs', 'Context.UnitEvents.OnAttack = unit => _audio.Play(AudioDirector.Sfx.Hit);', 'Context.UnitEvents.OnAttack = unit => _audio.Play(unit.Definition.attackKind == UnitAttackKind.SingleTarget\n                ? AudioDirector.Sfx.Shot : AudioDirector.Sfx.Hit);')
edit('Runtime/GameRuntime.cs', 'IsGameOver = true;\n            _audio?.Play(AudioDirector.Sfx.Victory);', 'if (IsGameOver) return;\n            IsGameOver = true;\n            Won = true;\n            _audio?.Play(AudioDirector.Sfx.Victory);')
edit('Runtime/GameRuntime.cs', 'SaveService.RecordVictory(_levelIndex, hp, library != null ? library.Count : 1);', 'if (!VerificationMode) SaveService.RecordVictory(_levelIndex, hp, library != null ? library.Count : 1);')
edit('Runtime/GameRuntime.cs', 'IsGameOver = true;\n            _audio?.Play(AudioDirector.Sfx.Defeat);', 'if (IsGameOver) return;\n            IsGameOver = true;\n            _audio?.Play(AudioDirector.Sfx.Defeat);')
# Remove the duplicate legacy input implementation entirely.
p = S / 'Runtime/GameRuntime.cs'
t = p.read_text(encoding='utf-8')
t = t[:t.index('        private void HandleDebugInput()')] + '    }\n}\n'
p.write_text(t, encoding='utf-8')

edit('MR/SurfacePlacer.cs', 'board.SetParent(anchorGo.transform, true);', 'board.SetParent(anchorGo.transform, false);\n                board.localPosition = Vector3.zero;\n                board.localRotation = Quaternion.identity;')
edit('MR/SurfacePlacer.cs', 'if (_state == State.Placed || ghost == null) return;', 'if (_state == State.Placed || ghost == null || !ghost.gameObject.activeSelf) return;')
edit('MR/SurfacePlacer.cs', 'var save = await anchor.SaveAnchorAsync();\n                Debug.Log($"[SurfacePlacer] anchor saved: {save.Success}");', 'if (anchorGo == null) return;\n                Debug.Log("[SurfacePlacer] session anchor localized");')
edit('MR/SurfacePlacer.cs', 'private void Update()\n        {', 'private void Update()\n        {\n            if (Application.platform != RuntimePlatform.Android) return;')

edit('Editor/SceneBuilder.cs', 'board.transform.localPosition = new Vector3(0f, 0.75f, 0.45f);\n            board.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);', 'app.transform.position = new Vector3(0f, 0.75f, 0.45f);\n            app.transform.rotation = Quaternion.Euler(0f, 180f, 0f);\n            board.transform.localPosition = Vector3.zero;')
edit('Editor/SceneBuilder.cs', 'crystalSpawn.transform.localPosition = board.transform.localPosition + Vector3.up * 0.045f;', 'crystalSpawn.transform.localPosition = Vector3.up * 0.004f;')
edit('Editor/SceneBuilder.cs', 'var rightHand = SetupHand(rig, "RightHandAnchor", OVRSkeleton.SkeletonType.HandRight);', '''var rightHand = SetupHand(rig, "RightHandAnchor", OVRSkeleton.SkeletonType.HandRight);
            SetRef(placer, "leftHand", leftHand.hand);
            SetRef(placer, "rightHand", rightHand.hand);
            SetRef(placer, "aimSource", rig.centerEyeAnchor);
            var placementGhost = GameObject.CreatePrimitive(PrimitiveType.Cube);
            placementGhost.name = "PlacementGhost";
            Object.DestroyImmediate(placementGhost.GetComponent<Collider>());
            placementGhost.transform.SetParent(xrRoot.transform, false);
            placementGhost.transform.localScale = new Vector3(0.63f, 0.006f, 0.63f);
            placementGhost.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/_Project/Art/Materials/Crystal.mat");
            SetRef(placer, "ghost", placementGhost.transform);
            app.AddComponent<RuntimeResources>();''')
edit('Editor/SceneBuilder.cs', 'SetRef(runeGesture, "skeleton", rightHand.skeleton);', 'SetRef(runeGesture, "skeleton", rightHand.skeleton);\n            SetRef(runeGesture, "placer", handPlacer);\n            SetRef(runeGesture, "runtime", runtime);')
edit('Editor/SceneBuilder.cs', 'SetRef(desktop, "targetCamera", camera);', 'SetRef(desktop, "targetCamera", camera);\n            SetRef(desktop, "runtime", runtime);')

edit('Editor/PlaytestRunner.cs', 'private const float SessionSeconds = 300f;', 'private const float SessionSeconds = 900f;')
edit('Editor/PlaytestRunner.cs', 'runtime.InitializeSession();', 'GameRuntime.VerificationMode = true;\n            runtime.InitializeSession();\n            runtime.BeginWaves();')
start='''            if (!runtime.IsGameOver)
            {
                runtime.DebugForceResult(true);
                hud?.Refresh();
                var panel = Object.FindAnyObjectByType<RuneDefense.UI.ResultPanel>();
                if (panel != null) panel.ShowResult(true);
                Capture(camera, "05_result");
            }'''
edit('Editor/PlaytestRunner.cs', start, '            Debug.Log($"[Playtest OUTCOME] {(runtime.Won ? "VICTORY" : runtime.IsGameOver ? "DEFEAT" : "TIMEOUT")}");')
edit('Editor/PlaytestRunner.cs', 'EditorApplication.Exit(0);', 'EditorApplication.Exit(runtime.Won ? 0 : runtime.IsGameOver ? 5 : 6);')
print('Applied runtime foundation patches')
