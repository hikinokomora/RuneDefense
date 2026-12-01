using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.Gameplay.Combat
{
    /// <summary>
    /// Active enemy list of the session. Query and tick loops are allocation-free linear passes;
    /// the set never exceeds the level enemy cap (40).
    /// </summary>
    public sealed class EnemyRegistry
    {
        private readonly List<Enemy> active = new List<Enemy>(64);

        /// <summary>Board cell size in metres, used to convert cells/second into metres/second.</summary>
        public float CellSize { get; set; } = 0.08f;

        /// <summary>Number of living enemies currently registered.</summary>
        public int ActiveCount => active.Count;

        /// <summary>Live enemy list for area queries. Read only: do not add, remove or reorder.</summary>
        public List<Enemy> Active => active;

        /// <summary>Adds an enemy once; duplicates are ignored.</summary>
        public void Register(Enemy enemy)
        {
            if (enemy == null) return;
            if (active.Contains(enemy)) return;

            active.Add(enemy);
        }

        /// <summary>Removes an enemy; safe to call for enemies that are not registered.</summary>
        public void Unregister(Enemy enemy)
        {
            if (enemy == null) return;

            active.Remove(enemy);
        }

        /// <summary>Drops every enemy without touching their components (scene teardown).</summary>
        public void Clear()
        {
            active.Clear();
        }

        /// <summary>
        /// Progress-first targeting: the enemy with the largest route distance inside the radius.
        /// </summary>
        public Enemy FindBestTarget(Vector3 center, float radiusMeters, bool includeFlying = true)
        {
            float sqrRadius = radiusMeters * radiusMeters;
            Enemy best = null;
            float bestRemaining = float.MaxValue;

            for (int i = 0; i < active.Count; i++)
            {
                Enemy enemy = active[i];
                if (enemy == null || !enemy.IsAlive) continue;
                if (!includeFlying && enemy.IsFlying) continue;
                // Horizontal distance: flyers above the road are as far as their shadow.
                Vector3 d = enemy.transform.position - center;
                d.y = 0f;
                if (d.sqrMagnitude > sqrRadius) continue;
                float remaining = enemy.RouteLength - enemy.RouteDistance;
                if (remaining >= bestRemaining) continue;

                bestRemaining = remaining;
                best = enemy;
            }

            return best;
        }

        /// <summary>Ticks every registered enemy; dead enemies removed during the pass are handled safely.</summary>
        public void TickAll(float deltaTime)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Enemy enemy = active[i];
                if (enemy != null) enemy.Tick(deltaTime);
            }
        }
    }
}
