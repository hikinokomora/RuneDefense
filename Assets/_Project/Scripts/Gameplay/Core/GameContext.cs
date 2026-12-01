using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Data;
using RuneDefense.Gameplay.Economy;
using RuneDefense.Gameplay.Waves;
using UnityEngine;

namespace RuneDefense.Gameplay.Core
{
    /// <summary>
    /// Composition root of one level session: builds routes, registry, spawner, economy and the wave
    /// machine, routes enemy events, and ticks everything in one place. Scenes talk only to this facade.
    /// </summary>
    public sealed class GameContext
    {
        private bool initialized;

        /// <summary>Level asset the session was built from.</summary>
        public LevelConfig Level { get; private set; }

        /// <summary>Board model of the level.</summary>
        public BoardGrid Grid { get; private set; }

        /// <summary>World-space routes indexed by portal.</summary>
        public RouteSet Routes { get; private set; }

        /// <summary>Mana wallet.</summary>
        public EconomyService Economy { get; private set; }

        /// <summary>Wave machine.</summary>
        public WaveController Waves { get; private set; }

        /// <summary>Active enemy list used for targeting and area queries.</summary>
        public EnemyRegistry Registry { get; private set; }

        /// <summary>Enemy pool.</summary>
        public Spawner Spawner { get; private set; }

        /// <summary>Crystal of the level; assigned by the scene through <see cref="SetCrystal"/>.</summary>
        public Crystal Crystal { get; private set; }

        /// <summary>Enemy callbacks; the context subscribes to them itself.</summary>
        public EnemyEventRouter EnemyEvents { get; private set; }

        /// <summary>Unit callbacks for scene-side unit pools and damage feedback.</summary>
        public UnitEventRouter UnitEvents { get; private set; }

        /// <summary>Hierarchy parent for spawned enemies.</summary>
        public Transform EnemyRoot { get; private set; }

        /// <summary>Hierarchy parent for units (scene-side pool uses it).</summary>
        public Transform UnitRoot { get; private set; }

        /// <summary>Builds every service for the level; enemy rewards and crystal damage are wired here.</summary>
        public void Initialize(LevelConfig level, BoardGrid grid, Transform enemyRoot, Transform unitRoot)
        {
            if (initialized) Dispose();

            Level = level;
            Grid = grid;
            EnemyRoot = enemyRoot;
            UnitRoot = unitRoot;

            EnemyEvents = new EnemyEventRouter
            {
                OnDied = HandleEnemyDied,
                OnReachedCrystal = HandleEnemyReachedCrystal
            };

            UnitEvents = new UnitEventRouter();

            Registry = new EnemyRegistry();
            if (grid != null) Registry.CellSize = grid.CellSize;

            Spawner = new Spawner
            {
                Registry = Registry,
                Router = EnemyEvents,
                DefaultParent = enemyRoot
            };

            Routes = level != null && grid != null ? BoardLayout.BuildRouteSet(level, grid) : new RouteSet(null);

            Economy = new EconomyService();
            Economy.Initialize(level != null ? level.startingMana : 0,
                level != null ? level.passiveManaPerSecond : 0f);

            Waves = new WaveController();
            Waves.Initialize(level, Routes, Spawner, Registry, EnemyEvents, enemyRoot, Economy);

            if (level != null) PrewarmEnemies(level);

            initialized = true;
        }

        /// <summary>Assigns the crystal and applies the level health; call before the first tick.</summary>
        public void SetCrystal(Crystal crystal)
        {
            Crystal = crystal;
            if (crystal != null && Level != null) crystal.Initialize(Level.crystalHealth);
        }

        /// <summary>Single tick of the session: economy, waves (spawn), enemy movement.</summary>
        public void Tick(float deltaTime)
        {
            if (!initialized) return;

            float dt = deltaTime > 0f ? deltaTime : 0f;

            if (Economy != null) Economy.Tick(dt);
            if (Waves != null) Waves.Tick(dt);
            if (Registry != null) Registry.TickAll(dt);
        }

        /// <summary>Drops listeners, clears the registry and destroys pooled enemies.</summary>
        public void Dispose()
        {
            if (!initialized) return;

            if (Waves != null) Waves.Dispose();
            if (Economy != null) Economy.Dispose();
            if (Registry != null) Registry.Clear();

            if (EnemyEvents != null)
            {
                EnemyEvents.OnDied = null;
                EnemyEvents.OnReachedCrystal = null;
                EnemyEvents.OnDamaged = null;
            }

            if (UnitEvents != null)
            {
                UnitEvents.OnAttack = null;
                UnitEvents.OnKill = null;
                UnitEvents.OnReleased = null;
            }

            if (Spawner != null) Spawner.Dispose();

            Waves = null;
            Economy = null;
            Registry = null;
            Spawner = null;
            Routes = null;
            EnemyEvents = null;
            UnitEvents = null;
            initialized = false;
        }

        private void PrewarmEnemies(LevelConfig level)
        {
            if (Spawner == null) return;
            if (level.IsEndless)
            {
                // Generated waves reuse these pools; the active cap bounds how many are alive at once.
                Spawner.Prewarm(level.endless.goblin, 24, EnemyRoot);
                Spawner.Prewarm(level.endless.orc, 12, EnemyRoot);
                Spawner.Prewarm(level.endless.wraith, 12, EnemyRoot);
                Spawner.Prewarm(level.endless.boss, 3, EnemyRoot);
            }

            if (level.waves == null) return;

            for (int w = 0; w < level.waves.Count; w++)
            {
                WaveDefinition wave = level.waves[w];
                if (wave == null || wave.groups == null) continue;

                for (int g = 0; g < wave.groups.Count; g++)
                {
                    var definition = wave.groups[g].enemy;
                    int simultaneous = 0;
                    for (int j = 0; j < wave.groups.Count; j++)
                        if (wave.groups[j].enemy == definition) simultaneous += wave.groups[j].count;
                    Spawner.Prewarm(definition, simultaneous, EnemyRoot);
                }
            }
        }

        private void HandleEnemyDied(Enemy enemy)
        {
            if (enemy == null) return;

            EnemyDefinition definition = enemy.Definition;
            if (Economy != null && definition != null) Economy.Add(definition.manaReward);
            if (Spawner != null) Spawner.Despawn(enemy);
        }

        private void HandleEnemyReachedCrystal(Enemy enemy)
        {
            if (enemy == null) return;

            EnemyDefinition definition = enemy.Definition;
            if (Crystal != null && definition != null) Crystal.ApplyDamage(definition.crystalDamage);
            if (Spawner != null) Spawner.Despawn(enemy);
        }
    }
}
