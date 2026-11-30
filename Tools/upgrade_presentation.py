from pathlib import Path
S=Path(__file__).resolve().parents[1]/'Assets/_Project/Scripts'
def edit(f,a,b):
    p=S/f; t=p.read_text(encoding='utf-8-sig')
    if a not in t: raise RuntimeError(f'{f}: {a[:50]}')
    p.write_text(t.replace(a,b),encoding='utf-8')

edit('MR/Gestures/RuneSummonGesture.cs','[Header("Tracking")]','[SerializeField] private HandPlacer placer;\n        [SerializeField] private RuneDefense.Runtime.GameRuntime runtime;\n        private LineRenderer _line;\n        private bool _waitRelease;\n        [Header("Tracking")]')
edit('MR/Gestures/RuneSummonGesture.cs','RuneTemplates.RegisterAll(_recognizer);','''RuneTemplates.RegisterAll(_recognizer);
            _line = gameObject.AddComponent<LineRenderer>();
            _line.sharedMaterial = RuneDefense.Runtime.MaterialLibrary.Create("RuneTrail", new Color(.35f,.8f,1f), 1f);
            _line.startWidth = .003f; _line.endWidth = .001f;
            _line.positionCount = 0; _line.useWorldSpace = true;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;''')
edit('MR/Gestures/RuneSummonGesture.cs','if (hand == null) return;', '''if (hand == null || runtime == null) return;
            if (!runtime.CanInteract || !hand.IsTracked || (placer != null && placer.IsHolding))
            {
                IsDrawing = false; _points.Clear(); _line.positionCount = 0; return;
            }''')
edit('MR/Gestures/RuneSummonGesture.cs','if (pinching && !IsDrawing) BeginStroke();','if (!pinching) _waitRelease = false;\n            if (pinching && !IsDrawing && !_waitRelease) BeginStroke();')
edit('MR/Gestures/RuneSummonGesture.cs','if (_indexTip == null) return;\n\n            var cameraTransform', 'if (_indexTip == null || _indexTip.position.y < runtime.BoardTransform.position.y + .16f) return;\n\n            var cameraTransform')
edit('MR/Gestures/RuneSummonGesture.cs','IsDrawing = true;', 'IsDrawing = true;\n            _line.positionCount = 1; _line.SetPosition(0, _indexTip.position);')
edit('MR/Gestures/RuneSummonGesture.cs','_points.Add(projected);','_points.Add(projected);\n            _line.positionCount = _points.Count;\n            _line.SetPosition(_points.Count - 1, _indexTip.position);')
edit('MR/Gestures/RuneSummonGesture.cs','IsDrawing = false;\n\n            if (_points.Count', 'IsDrawing = false;\n            _waitRelease = true;\n            _line.positionCount = 0;\n\n            if (_points.Count')
edit('MR/Gestures/RuneSummonGesture.cs','RuneRejected?.Invoke(_lastScore);','RuneRejected?.Invoke(score);')
edit('Runtime/GameRuntime.cs','public LevelLibrary Library => library;', 'public LevelLibrary Library => library;\n        public Transform BoardTransform => boardView.transform;')
edit('Editor/SceneBuilder.cs','app.AddComponent<RuntimeResources>();', '''app.AddComponent<RuntimeResources>();
            var controller = summonController(app, rig, placer, runtime);''')
# A helper keeps the scene construction order explicit; the hand component is resolved in Start.
edit('Editor/SceneBuilder.cs','        private static UnitDefinition[] LoadUnits()', '''        private static ControllerDriver summonController(GameObject app, OVRCameraRig rig, SurfacePlacer surface, GameRuntime runtime)
        {
            var driver = app.AddComponent<ControllerDriver>();
            SetRef(driver, "rig", rig); SetRef(driver, "surface", surface); SetRef(driver, "runtime", runtime);
            return driver;
        }

        private static UnitDefinition[] LoadUnits()''')
edit('Editor/SceneBuilder.cs','SetRef(runtime, "boardView", boardView);','SetRef(runtime, "boardView", boardView);\n            SetRef(boardView, "portalPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Board/Portal.prefab"));')
edit('Presentation/BoardView.cs','private static readonly int BaseColorId', '[SerializeField] private GameObject portalPrefab;\n        private static readonly int BaseColorId')
edit('Presentation/BoardView.cs','var arch = new GameObject($"Portal_{i}");', '''if (portalPrefab != null)
                {
                    var instance = Instantiate(portalPrefab, root);
                    instance.transform.localPosition = local;
                    var direction = -local; direction.y = 0;
                    if (direction.sqrMagnitude > .001f) instance.transform.localRotation = Quaternion.LookRotation(direction);
                    continue;
                }
                var arch = new GameObject($"Portal_{i}");''')
edit('Editor/ContentGenerator.cs','CreateCrystal(crystalMat);', '''CreateCrystal(crystalMat);
            var portal = MiniatureAssets.Create("Portal");
            PrefabUtility.SaveAsPrefabAsset(portal, BoardPrefabFolder + "/Portal.prefab");
            UnityEngine.Object.DestroyImmediate(portal);''')
edit('Editor/ContentGenerator.cs','var go = ModelFactory.CreateEnemy(kind, body, accent);', 'var go = MiniatureAssets.Create(name);')
edit('Editor/ContentGenerator.cs','var go = ModelFactory.CreateUnit(kind, body, accent);', 'var go = MiniatureAssets.Create(name);')
edit('Editor/ContentGenerator.cs','var go = ModelFactory.CreateCrystal(material, stone);', 'var go = MiniatureAssets.Create("Crystal");')
edit('Editor/ContentGenerator.cs','CloneWaves(waves, "Medium", 1.15f)', 'CloneWaves(waves, "Medium", 1.15f, 3)')
edit('Editor/ContentGenerator.cs','CloneWaves(waves, "Hard", 1.3f)', 'CloneWaves(waves, "Hard", 1.3f, 4)')
edit('Editor/ContentGenerator.cs','string suffix, float multiplier)', 'string suffix, float multiplier, int portalCount)')
edit('Editor/ContentGenerator.cs','group.count = Mathf.Max(1, Mathf.RoundToInt(group.count * multiplier));','group.portalIndex = (g + i) % portalCount;\n                    group.count = Mathf.Max(1, Mathf.RoundToInt(group.count * multiplier));')
edit('Editor/ContentGenerator.cs','material.name = name;', 'material.name = name;') if False else None
edit('Editor/ContentGenerator.cs','material.shader = shader;', 'material.shader = shader;\n            material.enableInstancing = true;')
print('Presentation patches applied')
