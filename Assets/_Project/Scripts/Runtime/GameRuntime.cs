using System;
using System.Collections.Generic;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using RuneDefense.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Scene glue and game flow: Placement -> Menu -> Playing <-> Paused -> Result. Builds the board for
    /// the selected level, ticks the session while playing, and owns unit placement, carrying and
    /// merging so hands, controllers and the mouse share one set of rules.
    /// </summary>
    public sealed class GameRuntime : MonoBehaviour
    {
        public enum Flow
        {
            Placement,
            Menu,
            Playing,
            Paused,
            Result
        }

        public enum DropKind
        {
            None,
            Place,
            Merge,
            Move,
            Fuse
        }

        [Header("Content")]
        [SerializeField] private LevelConfig level;
        [SerializeField] private BoardView boardView;
        [SerializeField] private Crystal crystalPrefab;
        [SerializeField] private Transform crystalSpawn;
        [SerializeField] private UnitDefinition[] units = new UnitDefinition[4];
        [Tooltip("Hybrid recipes: a defender dropped on a different one of a listed pair fuses with it.")]
        [SerializeField] private FusionBook fusion;
        [Tooltip("Rune talents bought with stars between maps.")]
        [SerializeField] private TalentBook talents;

        [Header("MR placement gate")]
        [SerializeField] private RuneDefense.MR.SurfacePlacer placer;
        [SerializeField] private bool waitForPlacement = true;

        [Header("Levels")]
        [SerializeField] private LevelLibrary library;

        [Header("Finger slap")]
        [SerializeField] private SlapSettings slap;

        [Header("Dragon raid")]
        [SerializeField] private DragonSettings dragonSettings;
        [SerializeField] private GameObject dragonPrefab;

        /// <summary>Raised once with true on victory, false on defeat.</summary>
        public event Action<bool> Finished;
        public event Action<Flow> FlowChanged;
        /// <summary>Short Russian message for the player (why an action was refused).</summary>
        public event Action<string> Notice;
        public event Action<Unit> UnitPlaced;
        public event Action<Unit> UnitMerged;
        /// <summary>Raised with the hybrid that replaced two different defenders.</summary>
        public event Action<Unit> UnitFused;
        /// <summary>Raised after a slap landed: position and whether the enemy died.</summary>
        public event Action<Vector3, bool> Slapped;

        public GameContext Context { get; private set; }
        public BoardGrid Grid { get; private set; }
        public Flow State { get; private set; } = Flow.Placement;
        public bool IsGameOver => State == Flow.Result;
        public bool IsPaused => State == Flow.Paused;
        public bool HasStarted { get; private set; }
        public bool Won { get; private set; }
        public string ResultReason { get; private set; } = "";
        /// <summary>The last result set a new endless record.</summary>
        public bool NewRecord { get; private set; }
        public float SlapCooldownLeft => Mathf.Max(0f, _nextSlap - Time.time);
        public SlapSettings Slap => slap;
        public int LevelIndex => _levelIndex;
        public LevelLibrary Library => library;
        public Transform BoardTransform => boardView.transform;
        public UnitDefinition[] Definitions => units;
        /// <summary>Types that can be summoned from the shelf (hybrids only come from fusion).</summary>
        public UnitDefinition[] ShelfDefinitions
        {
            get
            {
                if (_shelf == null)
                {
                    var list = new List<UnitDefinition>(units.Length);
                    for (var i = 0; i < units.Length; i++)
                        if (units[i] != null && units[i].onShelf && IsUnitUnlocked(units[i])) list.Add(units[i]);
                    _shelf = list.ToArray();
                }

                return _shelf;
            }
        }

        public FusionBook Fusion => fusion;
        /// <summary>Dragon raid of this session (null before the session starts).</summary>
        public DragonEvent Dragon { get; private set; }
        public int UnitCount => _units.Count;
        /// <summary>Placed defenders (read-only view for presentation).</summary>
        public IReadOnlyList<Unit> Units => _units;
        public bool CanInteract => Context != null && State == Flow.Playing;

        /// <summary>Scripted verification: allows locked levels and never writes progress.</summary>
        public static bool VerificationMode { get; set; }

        private static bool s_skipMenu;

        private Transform _enemyRoot;
        private Transform _unitRoot;
        private AudioDirector _audio;
        private FxPool _fx;
        private CombatFx _combatFx;
        private DeathFx _death;
        private FinaleFx _finale;
        private UnitDefinition[] _shelf;
        private int _levelIndex;
        private readonly List<Unit> _units = new List<Unit>(32);
        private readonly Dictionary<UnitDefinition, Stack<Unit>> _unitPool = new Dictionary<UnitDefinition, Stack<Unit>>(4);
        private float _nextSlap;

        private void Start()
        {
            if (waitForPlacement && placer != null && placer.RequiresPlacement && !placer.IsPlaced)
            {
                if (boardView != null) boardView.gameObject.SetActive(false);
                placer.BoardPlaced += _ => InitializeSession();
                Debug.Log("[GameRuntime] waiting for board placement");
                return;
            }

            InitializeSession();
        }

        private void OnDestroy() => Context?.Dispose();

        private void OnApplicationPause(bool paused)
        {
            if (paused && State == Flow.Playing) SetFlow(Flow.Paused);
        }

        /// <summary>Builds the board for the selected level and opens the menu (or play after a restart).</summary>
        public void InitializeSession()
        {
            if (Context != null) return;

            if (library != null && library.Count > 0)
            {
                _levelIndex = library.ClampIndex(SaveService.SelectedLevel);
                if (!VerificationMode && !library.IsOpen(_levelIndex)) _levelIndex = 0;
                level = library.Get(_levelIndex);
            }

            if (level == null)
            {
                Debug.LogError("[GameRuntime] level config is not assigned");
                enabled = false;
                return;
            }

            if (boardView == null) boardView = GetComponentInChildren<BoardView>();

            Grid = new BoardGrid(level, boardView != null ? boardView.transform : transform);
            if (boardView != null)
            {
                boardView.gameObject.SetActive(true);
                boardView.Build(level, Grid);
            }

            _enemyRoot = new GameObject("Enemies").transform;
            _enemyRoot.SetParent(transform, false);
            _unitRoot = new GameObject("Units").transform;
            _unitRoot.SetParent(transform, false);

            Context = new GameContext();
            Context.Initialize(level, Grid, _enemyRoot, _unitRoot);
            _shelf = null;
            PrewarmUnits();

            var crystal = crystalPrefab != null
                ? Instantiate(crystalPrefab, ResolveCrystalPosition(), boardView != null ? boardView.transform.rotation : Quaternion.identity, transform)
                : null;
            Context.SetCrystal(crystal);
            ApplyProgression(crystal);
            if (crystal != null) crystal.Destroyed += HandleDefeat;

            Context.UnitEvents.OnReleased = RemoveUnit;
            Context.Waves.AllWavesCompleted += HandleVictory;
            Context.Waves.WaveStarted += HandleWaveStarted;
            Context.Waves.WaveCompleted += HandleWaveCompleted;

            WireAudio(crystal);

            Debug.Log($"[GameRuntime] level '{level.displayNameRu}' ready, waves: {level.waves.Count}");
            var skip = s_skipMenu;
            s_skipMenu = false;
            SetFlow(skip ? Flow.Playing : Flow.Menu);
        }

        // Difficulty and bought talents shape every session (ADR-024).
        private void ApplyProgression(Crystal crystal)
        {
            UnitStats.ClearBonuses();
            SpellDiscount = 0;
            DragonBonus = 0f;
            var difficulty = VerificationMode ? 1 : SaveService.Difficulty;
            var manaDelta = difficulty == 0 ? 20 : difficulty == 2 ? -10 : 0;
            var crystalHealth = level.crystalHealth;
            Context.Waves.HealthMultiplier = difficulty == 0 ? 0.8f : difficulty == 2 ? 1.3f : 1f;

            if (talents != null && !VerificationMode)
            {
                for (var i = 0; i < talents.talents.Count; i++)
                {
                    if (!SaveService.HasTalent(i)) continue;
                    var talent = talents.talents[i];
                    switch (talent.kind)
                    {
                        case TalentKind.RangedRange: UnitStats.RoleRangeBonus[(int)UnitRole.Ranged] += talent.value; break;
                        case TalentKind.MeleeDamage: UnitStats.RoleDamageBonus[(int)UnitRole.Melee] += talent.value; break;
                        case TalentKind.StartMana: manaDelta += Mathf.RoundToInt(talent.value); break;
                        case TalentKind.CrystalHealth: crystalHealth += Mathf.RoundToInt(talent.value); break;
                        case TalentKind.SpellDiscount: SpellDiscount += Mathf.RoundToInt(talent.value); break;
                        case TalentKind.DragonSlayer: DragonBonus += talent.value; break;
                    }
                }
            }

            if (manaDelta > 0) Context.Economy.Add(manaDelta);
            else if (manaDelta < 0) Context.Economy.TrySpend(-manaDelta);
            if (crystal != null && crystalHealth != level.crystalHealth) crystal.Initialize(crystalHealth);
        }

        /// <summary>Talent: mana taken off every spell cost.</summary>
        public int SpellDiscount { get; private set; }

        /// <summary>Talent: dragon slap damage and reward multiplier bonus (0.5 = +50 %).</summary>
        public float DragonBonus { get; private set; }

        public TalentBook Talents => talents;

        /// <summary>Defender may be summoned on this map (gradual unlock by campaign map).</summary>
        public bool IsUnitUnlocked(UnitDefinition definition)
        {
            if (definition == null) return false;
            if (!definition.onShelf) return true;
            var list = level != null ? level.units : null;
            if (list == null || list.Length == 0) return true;
            for (var i = 0; i < list.Length; i++) if (list[i] == definition) return true;
            return false;
        }

        /// <summary>Spells of the stand open on this map (in stand order).</summary>
        public int OpenSpells => level != null ? level.spells : 3;

        public bool FusionOpen => level == null || level.fusion;

        /// <summary>The map has a fork lever (one portal can be sent along a second road).</summary>
        public bool HasFork => level != null && level.HasFork && Context != null && Context.Routes.HasFork(level.forkPortal);

        public bool ForkActive => HasFork && Context.Routes.IsForked(level.forkPortal);

        /// <summary>Lever: new enemies of the fork portal take the other road.</summary>
        public void ToggleFork()
        {
            if (!HasFork || State != Flow.Playing) return;
            Context.Routes.SetFork(level.forkPortal, !ForkActive);
            _audio?.Play(AudioDirector.Sfx.Place, Grid.CellToWorld(level.portalCells[level.forkPortal]));
            _combatFx?.PlayRing(Grid.CellToWorld(level.portalCells[level.forkPortal]), Grid.CellSize * 0.8f, new Color(0.75f, 0.45f, 1f));
            Debug.Log($"[GameRuntime] fork {(ForkActive ? "on" : "off")}");
        }

        private void SetFlow(Flow flow)
        {
            if (State == flow) return;
            State = flow;
            FlowChanged?.Invoke(flow);
        }

        /// <summary>Menu "Играть": hands the board to the player; the first wave waits for ВОЛНА.</summary>
        public void Play()
        {
            if (State == Flow.Menu) SetFlow(Flow.Playing);
        }

        internal bool RequireOpeningUnit { get; set; }

        public void BeginWaves()
        {
            if (!CanInteract) return;
            if (RequireOpeningUnit && !HasStarted && _units.Count == 0)
            {
                Notify("Сначала поставьте защитника или пропустите обучение");
                return;
            }
            HasStarted = true;
            Context.Waves.StartWaveEarly();
        }

        internal void RepositionBoard(Matrix4x4 delta, float ratio)
        {
            if (Context == null) return;
            Grid.Reposition(delta, ratio);
            Context.Routes.Reposition(delta, ratio);
            Context.Registry.CellSize = Grid.CellSize;
            foreach (var enemy in Context.Registry.Active) enemy.RescaleProgress(ratio);
            foreach (var unit in _units)
                if (unit != null && unit.IsActive) unit.Reposition(delta);
            var scale = BoardTransform.lossyScale.x;
            _death?.Initialize(scale, BoardTransform.position.y);
            _combatFx?.Reposition(delta, ratio);
            GetComponent<SpellCaster>()?.Reposition(delta, ratio);
            Dragon?.Reposition(delta);
        }

        public void TogglePause()
        {
            if (State == Flow.Playing) SetFlow(Flow.Paused);
            else if (State == Flow.Paused) SetFlow(Flow.Playing);
        }

        /// <summary>Restarts a level straight into play.</summary>
        public void RestartLevel(int index)
        {
            if (library == null || index < 0 || index >= library.Count) return;
            if (!VerificationMode && !library.IsOpen(index)) return;
            SaveService.SelectedLevel = index;
            if (!VerificationMode) PlayerPrefs.Save();
            s_skipMenu = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Back to the main menu on the same board.</summary>
        public void GoToMenu()
        {
            s_skipMenu = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void Notify(string message) => Notice?.Invoke(message);

        private void Update()
        {
            if (State == Flow.Playing) TickSession(Time.deltaTime);
            if (State != Flow.Paused) MiniatureMotion.TickAll(Time.time, Time.deltaTime);
        }

        /// <summary>Advances the session by one step while playing.</summary>
        public void TickSession(float deltaTime)
        {
            if (Context == null || State != Flow.Playing || !HasStarted) return;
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
            return Grid != null ? Grid.CellToWorld(level.CenterCell) : transform.position;
        }

        public bool CanAfford(UnitDefinition definition)
        {
            return definition != null && Context != null && Context.Economy.Mana >= definition.manaCost;
        }

        public bool CanAfford(int cost) => Context != null && Context.Economy.Mana >= cost;

        /// <summary>Spends mana for a non-unit action (spells); false when there is not enough.</summary>
        public bool SpendMana(int cost) => Context != null && Context.Economy.TrySpend(cost);

        /// <summary>
        /// What dropping a figurine (carried == null, level 1) or a carried unit on the cell would do.
        /// Merging adds levels: the result level is the sum, capped at UnitStats.MaxLevel.
        /// </summary>
        public DropKind EvaluateDrop(UnitDefinition definition, int dropLevel, Unit carried, Vector2Int cell, out string reason)
        {
            reason = null;
            if (!CanInteract || definition == null || Grid == null) return DropKind.None;
            if (!Grid.TryGetCell(cell, out var data)) return DropKind.None;
            if (carried == null && !IsUnitUnlocked(definition)) { reason = "Этот защитник откроется на следующих заставах"; return DropKind.None; }

            if (data.occupant is Unit target)
            {
                if (target == carried || target.IsCarried) return DropKind.None;
                if (target.Definition != definition)
                {
                    if (!FusionOpen && fusion != null && fusion.Find(target.Definition, definition) != null)
                    {
                        reason = "Скрещивание откроется на третьей заставе";
                        return DropKind.None;
                    }

                    if (fusion == null || fusion.Find(target.Definition, definition) == null)
                    {
                        reason = "Эти защитники не скрещиваются";
                        return DropKind.None;
                    }

                    if (carried == null && !CanAfford(definition)) { reason = "Не хватает маны"; return DropKind.None; }
                    return DropKind.Fuse;
                }

                if (target.Level >= UnitStats.MaxLevel) { reason = "Защитник уже 3 уровня"; return DropKind.None; }
                if (target.Level + dropLevel > UnitStats.MaxLevel) { reason = "Сумма уровней больше 3"; return DropKind.None; }
                if (carried == null && !CanAfford(definition)) { reason = "Не хватает маны"; return DropKind.None; }
                return DropKind.Merge;
            }

            if (data.state == CellState.Path) { reason = "Здесь проходит дорога"; return DropKind.None; }
            if (data.state != CellState.Free) { reason = "Клетка занята"; return DropKind.None; }
            if (carried != null) return DropKind.Move;
            if (_units.Count >= PerformanceBudget.MaxUnits) { reason = "Больше защитников не поместится"; return DropKind.None; }
            if (!CanAfford(definition)) { reason = "Не хватает маны"; return DropKind.None; }
            return DropKind.Place;
        }

        /// <summary>Type and level the cell would hold after the drop (for the range preview).</summary>
        public UnitDefinition DropResult(DropKind kind, UnitDefinition definition, int dropLevel, Vector2Int cell, out int resultLevel)
        {
            resultLevel = dropLevel;
            if (kind != DropKind.Merge && kind != DropKind.Fuse) return definition;
            if (Grid == null || !Grid.TryGetCell(cell, out var data) || !(data.occupant is Unit target)) return definition;
            if (kind == DropKind.Merge)
            {
                resultLevel = Mathf.Min(UnitStats.MaxLevel, target.Level + dropLevel);
                return definition;
            }

            resultLevel = Mathf.Max(target.Level, dropLevel);
            return fusion.Find(target.Definition, definition);
        }

        /// <summary>Replaces the unit on the cell (and the carried one, if any) with their hybrid.</summary>
        private void Fuse(Vector2Int cell, UnitDefinition definition, int dropLevel, Unit carried)
        {
            Grid.TryGetCell(cell, out var data);
            var target = (Unit)data.occupant;
            var hybrid = fusion.Find(target.Definition, definition);
            var level = Mathf.Max(target.Level, dropLevel);
            var rotation = target.transform.rotation;

            RemoveUnit(target);
            if (carried != null) RemoveUnit(carried);

            var unit = TakeUnit(hybrid);
            Grid.TryOccupy(cell, unit);
            unit.Initialize(hybrid, Grid, cell, Context.Registry, Context.UnitEvents);
            unit.transform.rotation = rotation;
            unit.AddLevels(level - 1);
            _units.Add(unit);
            Debug.Log($"[GameRuntime] fusion: {hybrid.name} L{level} at {cell}");
            UnitFused?.Invoke(unit);
        }

        /// <summary>Places a figurine from the shelf (or merges it into a unit of the same type).</summary>
        public bool TryPlace(UnitDefinition definition, Vector2Int cell)
        {
            var kind = EvaluateDrop(definition, 1, null, cell, out var reason);
            if (kind == DropKind.None)
            {
                if (reason != null) Notify(reason);
                return false;
            }

            if (kind == DropKind.Merge)
            {
                Grid.TryGetCell(cell, out var data);
                var target = (Unit)data.occupant;
                if (!Context.Economy.TrySpend(definition.manaCost)) return false;
                target.AddLevels(1);
                UnitMerged?.Invoke(target);
                return true;
            }

            if (kind == DropKind.Fuse)
            {
                if (!Context.Economy.TrySpend(definition.manaCost)) return false;
                Fuse(cell, definition, 1, null);
                return true;
            }

            if (definition.prefab == null || definition.prefab.GetComponent<Unit>() == null)
            {
                Debug.LogError($"[GameRuntime] unit '{definition.name}' has no usable prefab");
                return false;
            }

            var unit = TakeUnit(definition);
            if (!Grid.TryOccupy(cell, unit))
            {
                ReturnUnit(unit);
                return false;
            }

            Context.Economy.TrySpend(definition.manaCost);
            unit.Initialize(definition, Grid, cell, Context.Registry, Context.UnitEvents);
            _units.Add(unit);
            UnitPlaced?.Invoke(unit);
            return true;
        }

        /// <summary>Picks a placed unit up; it keeps its cell reserved until dropped.</summary>
        public bool TryLift(Unit unit)
        {
            if (!CanInteract || unit == null || !unit.IsActive || unit.IsCarried) return false;
            unit.SetCarried(true);
            return true;
        }

        /// <summary>Drops a carried unit: move to a free cell, merge into the same type, or go back home.</summary>
        public bool TryDropCarried(Unit unit, Vector2Int cell)
        {
            if (unit == null || !unit.IsCarried) return false;
            var kind = EvaluateDrop(unit.Definition, unit.Level, unit, cell, out var reason);

            if (kind == DropKind.Merge)
            {
                Grid.TryGetCell(cell, out var data);
                var target = (Unit)data.occupant;
                target.AddLevels(unit.Level);
                RemoveUnit(unit);
                UnitMerged?.Invoke(target);
                return true;
            }

            if (kind == DropKind.Fuse)
            {
                Fuse(cell, unit.Definition, unit.Level, unit);
                return true;
            }

            if (kind == DropKind.Move)
            {
                Grid.Release(unit.Cell);
                Grid.TryOccupy(cell, unit);
                unit.Relocate(cell);
                unit.SetCarried(false);
                return true;
            }

            if (reason != null) Notify(reason);
            ReturnCarried(unit);
            return false;
        }

        /// <summary>Puts a carried unit back on its own cell (cancel, tracking loss, invalid drop).</summary>
        public void ReturnCarried(Unit unit)
        {
            if (unit == null || !unit.IsCarried) return;
            unit.Relocate(unit.Cell);
            unit.SetCarried(false);
        }

        /// <summary>Placed unit whose body is closest to the point within the radius.</summary>
        public Unit FindUnitNear(Vector3 world, float radius)
        {
            Unit best = null;
            var bestSqr = radius * radius;
            var up = BoardTransform.up * (0.03f * BoardTransform.lossyScale.x);
            for (var i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit == null || !unit.IsActive || unit.IsCarried) continue;
                var d = (unit.transform.position + up - world).sqrMagnitude;
                if (d >= bestSqr) continue;
                bestSqr = d;
                best = unit;
            }

            return best;
        }

        /// <summary>Placed unit closest to a pointer ray within the radius.</summary>
        public Unit FindUnitByRay(Ray ray, float radius)
        {
            Unit best = null;
            var closest = radius;
            var up = BoardTransform.up * (0.03f * BoardTransform.lossyScale.x);
            for (var i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit == null || !unit.IsActive || unit.IsCarried) continue;
                var center = unit.transform.position + up;
                var along = Vector3.Dot(center - ray.origin, ray.direction);
                if (along <= 0f) continue;
                var d = Vector3.Distance(center, ray.GetPoint(along));
                if (d >= closest) continue;
                closest = d;
                best = unit;
            }

            return best;
        }

        /// <summary>Living enemy whose body centre is within the slap radius of the point.</summary>
        public Enemy FindEnemyNear(Vector3 world)
        {
            if (Context == null || slap == null) return null;
            var scale = BoardTransform.lossyScale.x;
            var radius = slap.hitRadiusMeters * scale;
            var up = BoardTransform.up * (0.025f * scale);
            var bestSqr = radius * radius;
            Enemy best = null;
            var active = Context.Registry.Active;
            for (var i = 0; i < active.Count; i++)
            {
                var enemy = active[i];
                if (enemy == null || !enemy.IsAlive) continue;
                var d = (enemy.transform.position + up - world).sqrMagnitude;
                if (d >= bestSqr) continue;
                bestSqr = d;
                best = enemy;
            }

            return best;
        }

        /// <summary>
        /// Finger slap: kills small enemies, finishes wounded ones, chips bosses. Costs mana and has a
        /// cooldown, so it is an emergency tool and cannot replace defenders.
        /// </summary>
        public bool TrySlap(Enemy enemy)
        {
            if (!CanInteract || !HasStarted || slap == null || enemy == null || !enemy.IsAlive) return false;
            if (Time.time < _nextSlap) return false;
            if (!Context.Economy.TrySpend(slap.manaCost))
            {
                _nextSlap = Time.time + 0.5f;
                Notify("Шлепок стоит " + slap.manaCost + " маны");
                return false;
            }

            _nextSlap = Time.time + slap.cooldownSeconds;
            var position = enemy.transform.position;
            float damage;
            switch (enemy.Definition.slapResponse)
            {
                case SlapResponse.Kill:
                    damage = enemy.Hp;
                    break;
                case SlapResponse.Chip:
                    damage = enemy.MaxHp * slap.bossFraction;
                    break;
                default:
                    damage = enemy.Hp <= enemy.MaxHp * slap.woundedThreshold ? enemy.Hp : enemy.MaxHp * slap.chipFraction;
                    break;
            }

            enemy.ApplyDamage(damage);
            var killed = !enemy.IsAlive;
            _audio?.Play(killed ? AudioDirector.Sfx.EnemyDeath : AudioDirector.Sfx.Hit, position);
            Slapped?.Invoke(position, killed);
            return true;
        }

        private void RemoveUnit(Unit unit)
        {
            if (unit == null) return;
            _units.Remove(unit);
            if (Grid != null) Grid.Release(unit.Cell);
            ReturnUnit(unit);
        }

        /// <summary>Creates the unit pool once per session so placing never instantiates during play.</summary>
        private void PrewarmUnits()
        {
            var perType = Mathf.Min(5, Mathf.CeilToInt(PerformanceBudget.MaxUnits / (float)Mathf.Max(1, ShelfDefinitions.Length)));
            for (var d = 0; d < units.Length; d++)
            {
                var definition = units[d];
                if (definition == null || definition.prefab == null) continue;
                var count = definition.onShelf ? perType : 2;
                for (var i = 0; i < count; i++) ReturnUnit(CreateUnit(definition));
            }
        }

        private Unit CreateUnit(UnitDefinition definition)
        {
            var instance = Instantiate(definition.prefab, _unitRoot);
            instance.name = definition.name;
            instance.SetActive(false);
            var unit = instance.GetComponent<Unit>();
            unit.PoolDefinition = definition;
            return unit;
        }

        private Unit TakeUnit(UnitDefinition definition)
        {
            if (_unitPool.TryGetValue(definition, out var stack) && stack.Count > 0) return stack.Pop();
            return CreateUnit(definition);
        }

        private void ReturnUnit(Unit unit)
        {
            var definition = unit.PoolDefinition;
            unit.ResetForPool();
            unit.transform.localScale = Vector3.one;
            unit.gameObject.SetActive(false);
            if (definition == null) return;
            if (!_unitPool.TryGetValue(definition, out var stack))
            {
                stack = new Stack<Unit>(8);
                _unitPool[definition] = stack;
            }

            stack.Push(unit);
        }

        private void WireAudio(Crystal crystal)
        {
            _audio = GetComponent<AudioDirector>();
            if (_audio == null) _audio = gameObject.AddComponent<AudioDirector>();

            _fx = GetComponent<FxPool>();
            if (_fx == null) _fx = gameObject.AddComponent<FxPool>();

            _death = GetComponent<DeathFx>();
            if (_death == null) _death = gameObject.AddComponent<DeathFx>();
            _death.Initialize(BoardTransform.lossyScale.x, BoardTransform.position.y);
            _finale = GetComponent<FinaleFx>();
            if (_finale == null) _finale = gameObject.AddComponent<FinaleFx>();

            var previousDied = Context.EnemyEvents.OnDied;
            Context.EnemyEvents.OnDied = enemy =>
            {
                if (enemy != null)
                {
                    var definition = enemy.Definition;
                    if (definition != null)
                        _death.Play(enemy.transform.position, definition.chunkColor, definition.manaReward,
                            Mathf.Clamp(Mathf.Sqrt(definition.maxHealth / 60f), 1f, 2.2f));
                    else if (_fx != null) _fx.Play(enemy.transform.position, true);
                }

                previousDied?.Invoke(enemy);
                if (enemy != null) _audio.Play(AudioDirector.Sfx.EnemyDeath, enemy.transform.position);
            };

            _combatFx = GetComponent<CombatFx>();
            if (_combatFx == null) _combatFx = gameObject.AddComponent<CombatFx>();
            _combatFx.SetScale(BoardTransform.lossyScale.x);

            var paths = GetComponent<PathPreview>();
            if (paths == null) paths = gameObject.AddComponent<PathPreview>();
            paths.Initialize(this);
            var preview = GetComponent<WavePreview>();
            if (preview == null) preview = gameObject.AddComponent<WavePreview>();
            preview.Initialize(this);

            Dragon = GetComponent<DragonEvent>();
            if (Dragon == null) Dragon = gameObject.AddComponent<DragonEvent>();
            Dragon.Initialize(this, level.dragonRaids ? dragonSettings : null, dragonPrefab);
            Dragon.SetBonus(DragonBonus);
            var caster = GetComponent<SpellCaster>();
            if (caster != null) caster.ExtraTarget = Dragon.TryHit;

            Context.EnemyEvents.OnDamaged = (enemy, amount) =>
            {
                if (enemy == null) return;
                var flash = enemy.GetComponent<HitFlash>();
                if (flash != null) flash.Flash();
                if (enemy.TryGetComponent<MiniatureMotion>(out var motion)) motion.Kick(0.6f);
                var bar = enemy.GetComponent<EnemyHealthBar>();
                if (bar != null) bar.Refresh(enemy.Hp / Mathf.Max(1f, enemy.MaxHp));
            };

            Context.UnitEvents.OnAttack = unit =>
            {
                _audio.Play(AttackSound(unit.Definition.fx), unit.transform.position);
                _combatFx.OnAttack(unit, Grid.CellSize);
                if (unit.TryGetComponent<MiniatureMotion>(out var motion))
                    motion.Kick(unit.Definition.fx == UnitFx.Frost ? 0.25f : unit.Definition.fx == UnitFx.Slam || unit.Definition.fx == UnitFx.Boulder ? 1f : 0.7f);
            };
            Context.UnitEvents.OnImpact = (unit, point) =>
            {
                _audio.Play(unit.Definition.fx == UnitFx.Meteor ? AudioDirector.Sfx.MeteorImpact : AudioDirector.Sfx.Golem, point);
                _combatFx.OnImpact(unit, point, Grid.CellSize);
            };

            if (crystal != null)
                crystal.HealthChanged += (hp, max) =>
                {
                    _audio.Play(AudioDirector.Sfx.CrystalHit, crystal.transform.position);
                    var at = crystal.transform.position;
                    _combatFx.PlayRing(at, Grid.CellSize * 0.9f, new Color(1f, 0.25f, 0.2f));
                    _combatFx.Flash(at, Grid.CellSize * 2.4f, new Color(1f, 0.2f, 0.15f), 0.45f, false);
                };
            UnitPlaced += unit =>
            {
                _audio.Play(AudioDirector.Sfx.Place, unit.transform.position);
                _combatFx.PlayRing(unit.transform.position, Grid.CellSize * 0.45f, new Color(1f, 0.8f, 0.4f));
                ShowRange(unit);
                var badge = unit.GetComponent<UnitBadge>();
                if (badge != null)
                {
                    badge.SetLevel(1);
                    badge.SetRole(unit.Definition.role);
                }
            };
            UnitMerged += unit =>
            {
                _audio.Play(AudioDirector.Sfx.Summon, unit.transform.position);
                _combatFx.PlayRing(unit.transform.position, Grid.CellSize * 0.8f, new Color(0.35f, 0.85f, 1f));
                ShowRange(unit);
                var badge = unit.GetComponent<UnitBadge>();
                if (badge != null) badge.SetLevel(unit.Level);
            };
            UnitFused += unit =>
            {
                _audio.Play(AudioDirector.Sfx.Fusion, unit.transform.position);
                var tint = unit.Definition.tint;
                _combatFx.PlayRing(unit.transform.position, Grid.CellSize * 0.7f, tint);
                _combatFx.PlayRing(unit.transform.position, Grid.CellSize * 1.1f, Color.white);
                _combatFx.Flash(unit.transform.position, Grid.CellSize * 2.2f, tint * 0.9f, 0.7f, false);
                ShowRange(unit);
                var badge = unit.GetComponent<UnitBadge>();
                if (badge != null)
                {
                    badge.SetLevel(unit.Level);
                    badge.SetRole(unit.Definition.role);
                }
            };
            Slapped += (position, killed) => _combatFx.PlayRing(position, Grid.CellSize * 0.35f, Color.white);
            Notice += _ => _audio.Play(AudioDirector.Sfx.Denied);
        }

        private void ShowRange(Unit unit)
        {
            var radius = UnitStats.Radius(unit.Definition, unit.Level) * Grid.CellSize;
            _combatFx.ShowRange(unit.transform.position, radius, RangeColor);
        }

        /// <summary>Colour of attack-radius circles (placement preview and after placing).</summary>
        public static readonly Color RangeColor = new Color(1f, 0.85f, 0.45f);

        private static AudioDirector.Sfx AttackSound(UnitFx fx)
        {
            switch (fx)
            {
                case UnitFx.Bolt: return AudioDirector.Sfx.Crossbow;
                case UnitFx.Thrust: return AudioDirector.Sfx.Thrust;
                case UnitFx.Slam: return AudioDirector.Sfx.Golem;
                case UnitFx.Boulder: return AudioDirector.Sfx.Catapult;
                case UnitFx.Meteor: return AudioDirector.Sfx.MeteorCast;
                case UnitFx.Fire: return AudioDirector.Sfx.Fire;
                case UnitFx.Frost: return AudioDirector.Sfx.Frost;
                default: return AudioDirector.Sfx.Shot;
            }
        }

        private void HandleWaveStarted(int waveIndex)
        {
            Debug.Log($"[GameRuntime] wave {waveIndex + 1} started");
            // The horn sounds from each portal in turn would overlap; one horn from the first portal reads as "they come from there".
            if (Grid != null && level.portalCells != null && level.portalCells.Length > 0)
                _audio?.Play(AudioDirector.Sfx.WaveStart, Grid.CellToWorld(level.portalCells[waveIndex % level.portalCells.Length]));
            else _audio?.Play(AudioDirector.Sfx.WaveStart);
        }

        private void HandleWaveCompleted(int waveIndex)
        {
            Debug.Log($"[GameRuntime] wave {waveIndex + 1} completed, mana {Context.Economy.Mana}");
            if (_combatFx != null && Context.Crystal != null && !IsGameOver)
            {
                var at = Context.Crystal.transform.position;
                _combatFx.Sweep(at, Grid.CellSize * 4.2f, new Color(1f, 0.82f, 0.45f));
                _combatFx.Flash(at, Grid.CellSize * 3f, new Color(1f, 0.8f, 0.4f), 0.9f, false);
                _audio?.Play(AudioDirector.Sfx.Summon, at);
            }
        }

        private void HandleVictory()
        {
            if (IsGameOver) return;
            Won = true;
            ResultReason = "Все волны отбиты";
            var hp = Context.Crystal != null ? Context.Crystal.Hp : 0;
            if (!VerificationMode) SaveService.RecordVictory(_levelIndex, hp, library != null ? library.CampaignCount : 1);
            _audio?.Play(AudioDirector.Sfx.Victory);
            if (_finale != null && Context.Crystal != null) _finale.Play(Context.Crystal.transform.position, BoardTransform.lossyScale.x);
            MiniatureMotion.CheerAll(4f, false);
            Debug.Log($"[GameRuntime] victory: crystal {hp} HP, level {_levelIndex + 1}");
            SetFlow(Flow.Result);
            Finished?.Invoke(true);
        }

        private void HandleDefeat()
        {
            if (IsGameOver) return;
            Won = false;
            ResultReason = "Кристалл разрушен";
            if (Context.Waves.IsEndless)
            {
                var cleared = Context.Waves.CompletedWaves;
                NewRecord = !VerificationMode && SaveService.RecordEndlessWave(cleared);
                ResultReason = "Осада прорвана. Отбито волн: " + cleared;
            }

            _audio?.Play(AudioDirector.Sfx.Defeat);
            if (boardView != null) boardView.SetTorchesLit(false);
            MiniatureMotion.CheerAll(4f, true);
            Debug.Log("[GameRuntime] defeat: crystal destroyed");
            SetFlow(Flow.Result);
            Finished?.Invoke(false);
        }
    }
}
