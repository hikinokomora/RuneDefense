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

        [Header("Levels")]
        [SerializeField] private LevelLibrary library;

        public event System.Action<bool> Finished;

        public GameContext Context { get; private set; }
        public BoardGrid Grid { get; private set; }
        public bool IsGameOver { get; private set; }
        public bool IsPaused { get; private set; }
        public bool HasStarted { get; private set; }
        public bool Won { get; private set; }
        public int LevelIndex => _levelIndex;
        public LevelLibrary Library => library;
        public Transform BoardTransform => boardView.transform;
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
        }

        private Transform _enemyRoot;
        private Transform _unitRoot;
        private int _selectedUnit;
        private AudioDirector _audio;
        private FxPool _fx;
        private int _levelIndex;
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
            if (library != null && library.Count > 0)
            {
                _levelIndex = library.ClampIndex(SaveService.SelectedLevel);
                level = library.Get(_levelIndex);
            }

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
            
        }

        /// <summary>Advances the session by one step; used by Update and by headless simulation.</summary>
        public void TickSession(float deltaTime)
        {
            if (Context == null || IsGameOver || IsPaused || !HasStarted) return;
            Context.Tick(deltaTime);
            TickUnits(deltaTime);
        }

#if UNITY_EDITOR
        /// <summary>Editor-only: ends the session at once so the result panel can be checked headless.</summary>
        public void DebugForceResult(bool victory)
        {
            if (IsGameOver) return;
            if (victory) HandleVictory();
            else HandleDefeat();
        }
#endif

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
            if (definition == null || !CanInteract) return false;

            // Dropping the same unit onto an occupied cell upgrades it instead of failing.
            if (Grid.TryGetCell(cell, out var occupied) && occupied.state == CellState.Occupied &&
                occupied.occupant is Unit existing)
            {
                if (existing.Definition != definition) return false;
                if (existing.Level >= UnitStats.MaxLevel || !existing.IsActive) return false;
                if (!Context.Economy.TrySpend(definition.manaCost)) return false;

                if (existing.TryUpgrade())
                {
                    Debug.Log($"[GameRuntime] {definition.displayNameRu} upgraded to level {existing.Level}");
                    return true;
                }

                return false;
            }

            if (!Grid.CanPlace(cell) || _units.Count >= 28 || definition.prefab == null ||
                definition.prefab.GetComponent<Unit>() == null) return false;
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
                ObjectUtility.Destroy(instance);
                return false;
            }

            if (!Grid.TryOccupy(cell, unit))
            {
                ObjectUtility.Destroy(instance);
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
            ObjectUtility.Destroy(unit.gameObject);
        }

        private void WireAudio(Crystal crystal)
        {
            _audio = GetComponent<AudioDirector>();
            if (_audio == null) _audio = gameObject.AddComponent<AudioDirector>();

            _fx = GetComponent<FxPool>();
            if (_fx == null) _fx = gameObject.AddComponent<FxPool>();

            var previousDied = Context.EnemyEvents.OnDied;
            Context.EnemyEvents.OnDied = enemy =>
            {
                if (enemy != null && _fx != null) _fx.Play(enemy.transform.position, true);
                previousDied?.Invoke(enemy);
                _audio.Play(AudioDirector.Sfx.EnemyDeath);
            };

            Context.EnemyEvents.OnDamaged = (enemy, amount) =>
            {
                if (enemy != null && _fx != null) _fx.Play(enemy.transform.position, false);
            };

            Context.UnitEvents.OnAttack = unit => _audio.Play(unit.Definition.attackKind == UnitAttackKind.SingleTarget
                ? AudioDirector.Sfx.Shot : AudioDirector.Sfx.Hit);

            if (crystal != null)
            {
                crystal.HealthChanged += (hp, max) => _audio.Play(AudioDirector.Sfx.CrystalHit);
                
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
            if (IsGameOver) return;
            IsGameOver = true;
            Won = true;
            _audio?.Play(AudioDirector.Sfx.Victory);
            var hp = Context.Crystal != null ? Context.Crystal.Hp : 0;
            if (!VerificationMode) SaveService.RecordVictory(_levelIndex, hp, library != null ? library.Count : 1);
            Debug.Log($"[GameRuntime] victory: crystal {hp} HP, level {_levelIndex + 1}");
            Finished?.Invoke(true);
        }

        private void HandleDefeat()
        {
            if (IsGameOver) return;
            IsGameOver = true;
            _audio?.Play(AudioDirector.Sfx.Defeat);
            Debug.Log("[GameRuntime] defeat: crystal destroyed");
            Finished?.Invoke(false);
        }

    }
}
