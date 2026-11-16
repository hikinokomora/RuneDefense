using System;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using RuneDefense.Gameplay.Economy;
using UnityEngine;

namespace RuneDefense.Gameplay.Waves
{
    /// <summary>
    /// Wave machine: Preparation (countdown, optional early start for a mana bonus) ->
    /// Combat (parallel spawn groups, wave ends when everything spawned and killed) -> next wave.
    /// </summary>
    public sealed class WaveController
    {
        /// <summary>Phase of the wave machine.</summary>
        public enum WaveState
        {
            /// <summary>Prep countdown is running; units can be placed.</summary>
            Preparation = 0,

            /// <summary>Enemies of the current wave are spawning and walking.</summary>
            Combat = 1,

            /// <summary>Every wave is done; nothing more to spawn.</summary>
            Finished = 2
        }

        private const float MinSpawnInterval = 0.02f;

        private LevelConfig level;
        private RouteSet routes;
        private Spawner spawner;
        private EnemyRegistry registry;
        private EnemyEventRouter enemyRouter;
        private EconomyService economy;

        private WaveGroup[] groups;
        private int[] remaining;
        private float[] timers;
        private int groupCount;

        private int waveIndex;
        private int waveCount;
        private float prepTimeLeft;
        private bool prepEventPending;
        private bool allCompletedFired;
        private WaveState state;

        /// <summary>Index of the current (or upcoming) wave.</summary>
        public int CurrentWaveIndex => waveIndex;

        /// <summary>Number of waves in the level.</summary>
        public int WaveCount => waveCount;

        /// <summary>Current phase of the machine.</summary>
        public WaveState State => state;

        /// <summary>Seconds left before the upcoming wave starts automatically.</summary>
        public float PrepTimeLeft => prepTimeLeft;

        /// <summary>True during preparation, while the early-start bonus can still be claimed.</summary>
        public bool CanStartEarly => state == WaveState.Preparation && prepTimeLeft > 0f;

        /// <summary>True when every wave is finished.</summary>
        public bool IsFinished => state == WaveState.Finished;

        /// <summary>Enemy event hub this controller was bound to.</summary>
        public EnemyEventRouter EnemyRouter => enemyRouter;

        /// <summary>Raised with the wave index when its preparation countdown starts.</summary>
        public event Action<int> PrepStarted;

        /// <summary>Raised with the wave index when spawning of the wave begins.</summary>
        public event Action<int> WaveStarted;

        /// <summary>Raised with the wave index when every enemy of the wave is gone.</summary>
        public event Action<int> WaveCompleted;

        /// <summary>Raised once after the last wave is completed.</summary>
        public event Action AllWavesCompleted;

        /// <summary>Binds the level, routes, spawner and economy; the first prep event fires on the next tick.</summary>
        public void Initialize(LevelConfig level, RouteSet routes, Spawner spawner, EnemyRegistry registry,
            EnemyEventRouter enemyRouter, Transform enemyRoot, EconomyService economy)
        {
            this.level = level;
            this.routes = routes;
            this.spawner = spawner;
            this.registry = registry;
            this.enemyRouter = enemyRouter;
            this.economy = economy;

            if (spawner != null && enemyRoot != null) spawner.DefaultParent = enemyRoot;

            waveCount = level != null && level.waves != null ? level.waves.Count : 0;
            waveIndex = 0;
            state = WaveState.Finished;
            prepTimeLeft = 0f;
            prepEventPending = false;
            allCompletedFired = false;
            groupCount = 0;

            int maxGroups = 1;
            for (int w = 0; w < waveCount; w++)
            {
                WaveDefinition wave = level.waves[w];
                if (wave != null && wave.groups != null && wave.groups.Count > maxGroups) maxGroups = wave.groups.Count;
            }

            groups = new WaveGroup[maxGroups];
            remaining = new int[maxGroups];
            timers = new float[maxGroups];

            if (waveCount == 0) return;

            state = WaveState.Preparation;
            prepTimeLeft = level.waves[0] != null ? level.waves[0].prepTimeSeconds : 0f;
            prepEventPending = true;
        }

        /// <summary>Advances preparation countdown or the spawn schedule of the current wave.</summary>
        public void Tick(float deltaTime)
        {
            if (level == null || waveCount == 0) return;

            float dt = deltaTime > 0f ? deltaTime : 0f;

            if (prepEventPending)
            {
                prepEventPending = false;
                Action<int> handler = PrepStarted;
                if (handler != null) handler(waveIndex);
            }

            switch (state)
            {
                case WaveState.Preparation:
                    prepTimeLeft -= dt;
                    if (prepTimeLeft <= 0f)
                    {
                        prepTimeLeft = 0f;
                        StartCurrentWave();
                    }
                    break;

                case WaveState.Combat:
                    TickCombat(dt);
                    break;
            }
        }

        /// <summary>Skips the rest of the preparation and grants the early-start mana bonus.</summary>
        public void StartWaveEarly()
        {
            if (state != WaveState.Preparation) return;
            if (prepTimeLeft <= 0f) return;

            if (economy != null && level != null && level.earlyStartManaBonus > 0)
            {
                economy.Add(level.earlyStartManaBonus);
            }

            prepTimeLeft = 0f;
            StartCurrentWave();
        }

        /// <summary>Drops listeners and references (session teardown).</summary>
        public void Dispose()
        {
            PrepStarted = null;
            WaveStarted = null;
            WaveCompleted = null;
            AllWavesCompleted = null;

            level = null;
            routes = null;
            spawner = null;
            registry = null;
            enemyRouter = null;
            economy = null;
            groups = null;
            remaining = null;
            timers = null;
            groupCount = 0;
            waveCount = 0;
            state = WaveState.Finished;
        }

        private void StartCurrentWave()
        {
            WaveDefinition wave = level.waves[waveIndex];
            state = WaveState.Combat;
            groupCount = 0;

            if (wave != null && wave.groups != null)
            {
                int count = wave.groups.Count;
                for (int i = 0; i < count; i++)
                {
                    WaveGroup group = wave.groups[i];
                    groups[i] = group;
                    timers[i] = group.startDelaySeconds > 0f ? group.startDelaySeconds : 0f;

                    bool canSpawn = group.IsValid()
                                    && routes != null
                                    && routes.Get(group.portalIndex) != null;
                    remaining[i] = canSpawn ? group.count : 0;
                }

                groupCount = count;
            }

            Action<int> handler = WaveStarted;
            if (handler != null) handler(waveIndex);
        }

        private void TickCombat(float dt)
        {
            bool allSpawned = true;

            for (int i = 0; i < groupCount; i++)
            {
                if (remaining[i] <= 0) continue;

                allSpawned = false;
                timers[i] -= dt;
                if (timers[i] > 0f) continue;

                WaveGroup group = groups[i];
                PathRoute route = routes.Get(group.portalIndex);
                Enemy enemy = spawner != null ? spawner.Spawn(group.enemy, route, group.portalIndex) : null;

                remaining[i]--;

                float interval = group.intervalSeconds > MinSpawnInterval ? group.intervalSeconds : MinSpawnInterval;
                timers[i] += interval;
                if (timers[i] < 0f) timers[i] = 0f;

                // A null enemy means broken data (missing prefab); skip it instead of stalling the wave.
                if (enemy == null) continue;
            }

            if (!allSpawned) return;
            if (registry != null && registry.ActiveCount > 0) return;

            CompleteCurrentWave();
        }

        private void CompleteCurrentWave()
        {
            Action<int> handler = WaveCompleted;
            if (handler != null) handler(waveIndex);

            waveIndex++;
            if (waveIndex >= waveCount)
            {
                waveIndex = waveCount - 1;
                state = WaveState.Finished;
                groupCount = 0;

                if (allCompletedFired) return;

                allCompletedFired = true;
                Action completed = AllWavesCompleted;
                if (completed != null) completed();
                return;
            }

            state = WaveState.Preparation;
            WaveDefinition next = level.waves[waveIndex];
            prepTimeLeft = next != null && next.prepTimeSeconds > 0f ? next.prepTimeSeconds : 0f;
            prepEventPending = true;
        }
    }
}
