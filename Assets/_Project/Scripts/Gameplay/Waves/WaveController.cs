using System;
using System.Collections.Generic;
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
    /// Endless levels generate the next wave from their EndlessConfig and never finish.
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
        private readonly List<WaveDefinition> waves = new List<WaveDefinition>(16);

        private WaveGroup[] groups;
        private int[] remaining;
        private float[] timers;
        private int groupCount;

        private int waveIndex;
        private int waveCount;
        private bool endless;
        private float prepTimeLeft;
        private bool prepEventPending;
        private bool allCompletedFired;
        private WaveState state;

        /// <summary>Index of the current (or upcoming) wave.</summary>
        public int CurrentWaveIndex => waveIndex;

        /// <summary>Difficulty scale applied to every spawned enemy's health.</summary>
        public float HealthMultiplier { get; set; } = 1f;

        /// <summary>Number of waves in the level; for endless levels the number generated so far.</summary>
        public int WaveCount => endless ? waves.Count : waveCount;

        /// <summary>True for the endless siege.</summary>
        public bool IsEndless => endless;

        /// <summary>Waves fully defeated so far.</summary>
        public int CompletedWaves { get; private set; }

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

            waves.Clear();
            if (level != null && level.waves != null) waves.AddRange(level.waves);
            endless = level != null && level.IsEndless;
            waveCount = waves.Count;
            waveIndex = 0;
            CompletedWaves = 0;
            state = WaveState.Finished;
            prepTimeLeft = 0f;
            prepEventPending = false;
            allCompletedFired = false;
            groupCount = 0;

            var portals = routes != null ? Mathf.Max(1, routes.Count) : 1;
            var maxGroups = endless ? EndlessWaveGenerator.MaxGroups(portals) : 1;
            for (int w = 0; w < waves.Count; w++)
            {
                WaveDefinition wave = waves[w];
                if (wave != null && wave.groups != null && wave.groups.Count > maxGroups) maxGroups = wave.groups.Count;
            }

            groups = new WaveGroup[maxGroups];
            remaining = new int[maxGroups];
            timers = new float[maxGroups];

            if (endless && waves.Count == 0) waves.Add(EndlessWaveGenerator.Generate(level.endless, 1, portals));
            if (waves.Count == 0) return;

            state = WaveState.Preparation;
            prepTimeLeft = waves[0] != null ? waves[0].prepTimeSeconds : 0f;
            prepEventPending = true;
        }

        /// <summary>Wave definition by index (generated on demand for endless levels).</summary>
        public WaveDefinition GetWave(int index)
        {
            if (index < 0) return null;
            while (endless && index >= waves.Count)
                waves.Add(EndlessWaveGenerator.Generate(level.endless, waves.Count + 1, routes != null ? routes.Count : 1));
            return index < waves.Count ? waves[index] : null;
        }

        /// <summary>Advances preparation countdown or the spawn schedule of the current wave.</summary>
        public void Tick(float deltaTime)
        {
            if (level == null || waves.Count == 0) return;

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

            if (endless)
                for (int i = 0; i < waves.Count; i++)
                    if (waves[i] != null && EndlessWaveGenerator.IsGenerated(waves[i])) UnityEngine.Object.Destroy(waves[i]);

            level = null;
            routes = null;
            spawner = null;
            registry = null;
            enemyRouter = null;
            economy = null;
            groups = null;
            remaining = null;
            timers = null;
            waves.Clear();
            groupCount = 0;
            waveCount = 0;
            state = WaveState.Finished;
        }

        private void StartCurrentWave()
        {
            WaveDefinition wave = GetWave(waveIndex);
            state = WaveState.Combat;
            groupCount = 0;

            if (wave != null && wave.groups != null)
            {
                int count = Mathf.Min(wave.groups.Count, groups.Length);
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

                // The enemy cap holds the group back instead of dropping spawns.
                if (spawner != null && spawner.AtCapacity)
                {
                    timers[i] = 0f;
                    continue;
                }

                WaveGroup group = groups[i];
                PathRoute route = group.enemy.flying ? routes.GetFlight(group.portalIndex) : routes.Get(group.portalIndex);
                if (spawner != null) spawner.Spawn(group.enemy, route, group.portalIndex, group.HealthScale * HealthMultiplier);

                remaining[i]--;

                float interval = group.intervalSeconds > MinSpawnInterval ? group.intervalSeconds : MinSpawnInterval;
                timers[i] += interval;
                if (timers[i] < 0f) timers[i] = 0f;
            }

            if (!allSpawned) return;
            if (registry != null && registry.ActiveCount > 0) return;

            CompleteCurrentWave();
        }

        private void CompleteCurrentWave()
        {
            CompletedWaves = waveIndex + 1;
            Action<int> handler = WaveCompleted;
            if (handler != null) handler(waveIndex);

            waveIndex++;
            if (!endless && waveIndex >= waveCount)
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
            WaveDefinition next = GetWave(waveIndex);
            prepTimeLeft = next != null && next.prepTimeSeconds > 0f ? next.prepTimeSeconds : 0f;
            prepEventPending = true;
        }
    }
}
