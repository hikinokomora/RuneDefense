using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>One wave: a set of spawn groups plus the preparation time before it.</summary>
    [CreateAssetMenu(menuName = "RuneDefense/Wave Definition", fileName = "WaveDefinition")]
    public sealed class WaveDefinition : ScriptableObject
    {
        [Tooltip("Name shown in the UI (Russian).")]
        public string displayNameRu = "Волна";

        [Tooltip("Preparation time before this wave starts; the player may start it early.")]
        [Min(0f)]
        public float prepTimeSeconds = 15f;

        [Tooltip("Spawn groups of this wave; they run in parallel.")]
        public List<WaveGroup> groups = new List<WaveGroup>(4);

        /// <summary>Total enemies in the wave, computed from the groups.</summary>
        public int TotalEnemyCount()
        {
            int total = 0;
            if (groups == null) return total;
            for (int i = 0; i < groups.Count; i++) total += Mathf.Max(0, groups[i].count);
            return total;
        }
    }
}
