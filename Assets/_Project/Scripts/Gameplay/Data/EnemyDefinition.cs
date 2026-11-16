using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>Static balance data of one enemy type; authored as an asset.</summary>
    [CreateAssetMenu(menuName = "RuneDefense/Enemy Definition", fileName = "EnemyDefinition")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        [Tooltip("Name shown in the UI (Russian).")]
        public string displayNameRu = "Гоблин";

        [Tooltip("Prefab pooled by the spawner.")]
        public GameObject prefab;

        [Tooltip("Health at spawn, before unit damage.")]
        [Min(1f)]
        public float maxHealth = 60f;

        [Tooltip("Movement speed in grid cells per second (1.0 = one cell per second). "
               + "Cell size comes from LevelConfig, so board scale never changes balance.")]
        [Min(0.01f)]
        public float speedCellsPerSecond = 1f;

        [Tooltip("Crystal health removed when this enemy reaches the crystal.")]
        [Min(0)]
        public int crystalDamage = 5;

        [Tooltip("Mana granted to the player when this enemy is killed.")]
        [Min(0)]
        public int manaReward = 6;

        [Tooltip("When set, slow effects are ignored (wraiths, bosses).")]
        public bool immuneToSlow;

        /// <summary>Clamps inspector values so bad assets cannot break movement math.</summary>
        private void OnValidate()
        {
            if (maxHealth < 1f) maxHealth = 1f;
            if (speedCellsPerSecond < 0.01f) speedCellsPerSecond = 0.01f;
            if (crystalDamage < 0) crystalDamage = 0;
            if (manaReward < 0) manaReward = 0;
        }
    }
}
