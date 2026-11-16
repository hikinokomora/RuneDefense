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
