using System;
using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>One spawn group of a wave: which enemy, how many, how fast, from which portal.</summary>
    [Serializable]
    public struct WaveGroup
    {
        [Tooltip("Enemy spawned by this group.")]
        public EnemyDefinition enemy;

        [Tooltip("How many enemies this group spawns.")]
        [Min(1)]
        public int count;

        [Tooltip("Seconds between two spawns inside the group.")]
        [Min(0f)]
        public float intervalSeconds;

        [Tooltip("Portal (route) index the group walks from.")]
        [Min(0)]
        public int portalIndex;

        [Tooltip("Delay before the first spawn of this group, counted from wave start.")]
        [Min(0f)]
        public float startDelaySeconds;

        [Tooltip("Health multiplier for this group (endless scaling); 0 or 1 means unchanged.")]
        [Min(0f)]
        public float healthMultiplier;

        /// <summary>Health multiplier with the unset value (0) treated as 1.</summary>
        public float HealthScale => healthMultiplier > 0f ? healthMultiplier : 1f;

        /// <summary>Returns true when the group can be spawned without errors.</summary>
        public bool IsValid()
        {
            return enemy != null
                   && count > 0
                   && intervalSeconds >= 0f
                   && startDelaySeconds >= 0f
                   && portalIndex >= 0;
        }

        /// <summary>Seconds from wave start until the last spawn of this group.</summary>
        public float GetLastSpawnTime()
        {
            int n = count > 0 ? count - 1 : 0;
            return startDelaySeconds + intervalSeconds * n;
        }
    }
}
