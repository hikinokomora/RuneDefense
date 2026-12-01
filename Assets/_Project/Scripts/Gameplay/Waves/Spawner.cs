using System.Collections.Generic;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using UnityEngine;
using UnityEngine.Pool;

namespace RuneDefense.Gameplay.Waves
{
    /// <summary>
    /// Enemy pool per definition. Combat never instantiates: an unregistered prefab is created once,
    /// then every spawn is a pool Get.
    /// </summary>
    public sealed class Spawner
    {
        private const int DefaultPoolCapacity = 8;
        private const int DefaultPoolMaxSize = 64;

        private readonly Dictionary<EnemyDefinition, ObjectPool<Enemy>> pools =
            new Dictionary<EnemyDefinition, ObjectPool<Enemy>>(8);

        /// <summary>Registry every spawned enemy is added to; set once by GameContext.</summary>
        public EnemyRegistry Registry { get; set; }

        /// <summary>Event hub handed to every spawned enemy; set once by GameContext.</summary>
        public EnemyEventRouter Router { get; set; }

        /// <summary>Parent transform for newly created enemies (keeps the hierarchy tidy).</summary>
        public Transform DefaultParent { get; set; }

        /// <summary>True when the active enemy cap is reached; spawns must wait.</summary>
        public bool AtCapacity => Registry != null && Registry.ActiveCount >= PerformanceBudget.MaxEnemies;

        /// <summary>Takes an enemy from its pool, initializes it on the route and returns it.</summary>
        public Enemy Spawn(EnemyDefinition definition, PathRoute route, int portalIndex, float healthMultiplier = 1f)
        {
            if (definition == null || route == null || AtCapacity) return null;

            ObjectPool<Enemy> pool = GetPool(definition);
            Enemy enemy = pool.Get();
            if (enemy == null) return null;

            enemy.Initialize(definition, route, portalIndex, Registry, Router, healthMultiplier);
            return enemy;
        }

        /// <summary>Resets the enemy and returns it to the pool of its definition.</summary>
        public void Despawn(Enemy enemy)
        {
            if (enemy == null) return;

            EnemyDefinition definition = enemy.Definition;
            enemy.ResetForPool();

            if (definition != null && pools.TryGetValue(definition, out ObjectPool<Enemy> pool))
            {
                pool.Release(enemy);
                return;
            }

            enemy.gameObject.SetActive(false);
        }

        /// <summary>Creates and immediately parks the given number of enemies so combat spawns never allocate.</summary>
        public void Prewarm(EnemyDefinition definition, int count, Transform parent)
        {
            if (definition == null || count <= 0) return;
            if (parent != null) DefaultParent = parent;

            ObjectPool<Enemy> pool = GetPool(definition);
            int target = Mathf.Min(count, DefaultPoolMaxSize);
            if (pool.CountInactive >= target) return;
            var parked = new List<Enemy>(target);
            for (int i = 0; i < target; i++)
            {
                Enemy enemy = pool.Get();
                if (enemy == null) break;
                parked.Add(enemy);
            }
            for (int i = 0; i < parked.Count; i++) pool.Release(parked[i]);
        }

        /// <summary>Destroys every pooled enemy object; call on scene teardown.</summary>
        public void Dispose()
        {
            foreach (KeyValuePair<EnemyDefinition, ObjectPool<Enemy>> pair in pools)
            {
                pair.Value.Dispose();
            }

            pools.Clear();
        }

        private ObjectPool<Enemy> GetPool(EnemyDefinition definition)
        {
            if (pools.TryGetValue(definition, out ObjectPool<Enemy> existing)) return existing;

            ObjectPool<Enemy> pool = new ObjectPool<Enemy>(
                () => CreateEnemy(definition),
                OnTakeFromPool,
                OnReturnToPool,
                OnDestroyPooled,
                false,
                DefaultPoolCapacity,
                DefaultPoolMaxSize);

            pools.Add(definition, pool);
            return pool;
        }

        private Enemy CreateEnemy(EnemyDefinition definition)
        {
            GameObject prefab = definition.prefab;
            if (prefab == null)
            {
                Debug.LogError($"[Spawner] EnemyDefinition '{definition.name}' has no prefab.");
                return null;
            }

            GameObject instance = Object.Instantiate(prefab, DefaultParent);
            instance.name = prefab.name;

            Enemy enemy = instance.GetComponent<Enemy>();
            if (enemy == null) enemy = instance.AddComponent<Enemy>();

            instance.SetActive(false);
            return enemy;
        }

        private static void OnTakeFromPool(Enemy enemy)
        {
            if (enemy != null) enemy.gameObject.SetActive(true);
        }

        private static void OnReturnToPool(Enemy enemy)
        {
            if (enemy != null) enemy.gameObject.SetActive(false);
        }

        private static void OnDestroyPooled(Enemy enemy)
        {
            if (enemy != null) Object.Destroy(enemy.gameObject);
        }
    }
}
