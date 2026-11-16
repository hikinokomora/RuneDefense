using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using RuneDefense.Presentation;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Scene glue: builds the board, starts a <see cref="GameContext"/> session, ticks it,
    /// and provides mouse/keyboard placement so the game can be played in the editor without a headset.
    /// Hands and MR placement feed the same TryPlace API later.
    /// </summary>
    public sealed class GameRuntime : MonoBehaviour
    {
        [Header("Content")]
        [SerializeField] private LevelConfig level;
        [SerializeField] private BoardView boardView;
        [SerializeField] private Crystal crystalPrefab;
        [SerializeField] private Transform crystalSpawn;
        [SerializeField] private UnitDefinition[] units = new UnitDefinition[4];

        [Header("Debug input (editor / PC)")]
        [SerializeField] private bool debugInputEnabled = true;

        [Header("MR placement gate")]
        [SerializeField] private RuneDefense.MR.SurfacePlacer placer;
        [SerializeField] private bool waitForPlacement = true;

        public GameContext Context { get; private set; }
        public BoardGrid Grid { get; private set; }
        public bool IsGameOver { get; private set; }

        private Transform _enemyRoot;
        private Transform _unitRoot;
        private int _selectedUnit;
        private AudioDirector _audio;
        private readonly System.Collections.Generic.List<Unit> _units = new System.Collections.Generic.List<Unit>(32);

        private void Start()
        {
            if (waitForPlacement && placer != null && Application.platform == RuntimePlatform.Android)
            {
                placer.BoardPlaced += _ => InitializeSession();
                Debug.Log("[GameRuntime] waiting for board placement");
                return;
            }

            InitializeSession();
        }

        /// <summary>
        /// Builds the board and starts a session. Public so headless tooling can run a session
        /// without entering play mode.
        /// </summary>
        public void InitializeSession()
        {
            if (level == null)
            {
                Debug.LogError("[GameRuntime] level config is not assigned");
                enabled = false;
                return;
            }

            if (Context != null) return;

            if (boardView == null) boardView = GetComponentInChildren<BoardView>();

            Grid = new BoardGrid(level, boardView != null ? boardView.transform : transform);
            if (boardView != null) boardView.Build(level, Grid);

            _enemyRoot = new GameObject("Enemies").transform;
            _enemyRoot.SetParent(transform, false);
            _unitRoot = new GameObject("Units").transform;
            _unitRoot.SetParent(transform, false);

            Context = new GameContext();
            Context.Initialize(level, Grid, _enemyRoot, _unitRoot);

            var crystal = crystalPrefab != null
                ? Instantiate(crystalPrefab, ResolveCrystalPosition(), Quaternion.identity, transform)
                : null;
            Context.SetCrystal(crystal);
            if (crystal != null) crystal.Destroyed += HandleDefeat;

            Context.UnitEvents.OnReleased = HandleUnitReleased;
            Context.Waves.AllWavesCompleted += HandleVictory;
            Context.Waves.WaveStarted += HandleWaveStarted;
            Context.Waves.WaveCompleted += HandleWaveCompleted;

            WireAudio(crystal);

            Debug.Log($"[GameRuntime] level '{level.displayNameRu}' started, waves: {level.waves.Count}");
        }

        private void Update()
        {
            if (Context == null || IsGameOver) return;

            TickSession(Time.deltaTime);
            if (debugInputEnabled) HandleDebugInput();
        }

        /// <summary>Advances the session by one step; used by Update and by headless simulation.</summary>
        public void TickSession(float deltaTime)
        {
            if (Context == null || IsGameOver) return;
            Context.Tick(deltaTime);
            TickUnits(deltaTime);
        }

        private void TickUnits(float deltaTime)
        {
            for (var i = _units.Count - 1; i >= 0; i--)
            {
                var unit = _units[i];
                if (unit == null)
                {
                    _units.RemoveAt(i);
                    continue;
                }

                if (unit.IsActive) unit.Tick(deltaTime);
            }
        }

        private Vector3 ResolveCrystalPosition()
        {
            if (crystalSpawn != null) return crystalSpawn.position;
            if (Grid == null) return transform.position;

            var center = new Vector2Int(level.gridSize / 2, level.gridSize / 2);
            return Grid.CellToWorld(center) + Vector3.up * 0.045f;
        }

        /// <summary>True when the player can pay for the definition.</summary>
        public bool CanAfford(UnitDefinition definition)
        {
            return definition != null && Context != null && Context.Economy.Mana >= definition.manaCost;
        }

        /// <summary>Places a unit on the free cell closest to a world position (hand release).</summary>
        public bool TryPlaceAtWorld(UnitDefinition definition, Vector3 worldPosition, float maxDistanceCells = 1.5f)
        {
            if (Grid == null) return false;
            var cell = Grid.NearestPlaceableCell(worldPosition, maxDistanceCells);
            if (cell == null) return false;
            return TryPlace(definition, cell.gridPosition);
        }

        /// <summary>Places a unit on a cell if it is free and the player can pay for it.</summary>
        public bool TryPlace(UnitDefinition definition, Vector2Int cell)
        {
            if (definition == null || Context == null) return false;
            if (!Grid.CanPlace(cell)) return false;
            if (!Context.Economy.TrySpend(definition.manaCost))
            {
                Debug.Log($"[GameRuntime] not enough mana for {definition.displayNameRu}");
                return false;
            }

            if (definition.prefab == null)
            {
                Debug.LogError($"[GameRuntime] unit '{definition.name}' has no prefab");
                return false;
            }

            var instance = Instantiate(definition.prefab, _unitRoot);
            var unit = instance.GetComponent<Unit>();
            if (unit == null)
            {
                Debug.LogError($"[GameRuntime] prefab '{definition.prefab.name}' has no Unit component");
                Destroy(instance);
                return false;
            }

            if (!Grid.TryOccupy(cell, unit))
            {
                Destroy(instance);
                return false;
            }

            unit.Initialize(definition, Grid, cell, Context.Registry, Context.UnitEvents);
            _units.Add(unit);
            return true;
        }

        private void HandleUnitReleased(Unit unit)
        {
            if (unit == null) return;
            _units.Remove(unit);
            if (Grid != null) Grid.Release(unit.Cell);
            Destroy(unit.gameObject);
        }

        private void WireAudio(Crystal crystal)
        {
            _audio = GetComponent<AudioDirector>();
            if (_audio == null) _audio = gameObject.AddComponent<AudioDirector>();

            var previousDied = Context.EnemyEvents.OnDied;
            Context.EnemyEvents.OnDied = enemy =>
            {
                previousDied?.Invoke(enemy);
                _audio.Play(AudioDirector.Sfx.EnemyDeath);
            };

            Context.UnitEvents.OnAttack = unit => _audio.Play(AudioDirector.Sfx.Hit);

            if (crystal != null)
            {
                crystal.HealthChanged += (hp, max) => _audio.Play(AudioDirector.Sfx.CrystalHit);
                crystal.Destroyed += () => _audio.Play(AudioDirector.Sfx.Defeat);
            }
        }

        private void HandleWaveStarted(int waveIndex)
        {
            Debug.Log($"[GameRuntime] wave {waveIndex + 1} started");
            _audio?.Play(AudioDirector.Sfx.WaveStart);
        }

        private void HandleWaveCompleted(int waveIndex)
        {
            Debug.Log($"[GameRuntime] wave {waveIndex + 1} completed, mana {Context.Economy.Mana}");
        }

        private void HandleVictory()
        {
            IsGameOver = true;
            _audio?.Play(AudioDirector.Sfx.Victory);
            Debug.Log($"[GameRuntime] victory: crystal {Context.Crystal?.Hp} HP");
        }

        private void HandleDefeat()
        {
            IsGameOver = true;
            Debug.Log("[GameRuntime] defeat: crystal destroyed");
        }

        private void HandleDebugInput()
        {
            if (units != null && units.Length > 0)
            {
                for (var i = 0; i < units.Length && i < 9; i++)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i)) _selectedUnit = i;
                }
            }

            if (Input.GetKeyDown(KeyCode.Space)) Context.Waves.StartWaveEarly();

            if (!Input.GetMouseButtonDown(0)) return;

            var camera = Camera.main;
            if (camera == null || units == null || units.Length == 0) return;

            var ray = camera.ScreenPointToRay(Input.mousePosition);
            var plane = new Plane(Vector3.up, transform.position);
            if (!plane.Raycast(ray, out var distance)) return;

            var world = ray.GetPoint(distance);
            var cell = Grid.WorldToCell(world);
            var definition = units[Mathf.Clamp(_selectedUnit, 0, units.Length - 1)];
            TryPlace(definition, cell);
        }
    }
}
