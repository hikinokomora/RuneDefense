using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>Static balance data of one enemy type; authored as an asset.</summary>
    [CreateAssetMenu(menuName = "RuneDefense/Enemy Definition", fileName = "EnemyDefinition")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        [Tooltip("Name shown in the UI (Russian).")]
        public string displayNameRu = "Гоблин";

        [Tooltip("Colour of the chunks the figurine breaks into when it dies.")]
        public Color chunkColor = new Color(0.45f, 0.6f, 0.25f);

        [Tooltip("Flies straight from the portal to the crystal, above the road; only defenders that hit flying reach it.")]
        public bool flying;

        [Tooltip("Share of arrow and bolt damage blocked by a shield (0 = none).")]
        [Range(0f, 1f)] public float projectileBlock;

        [Tooltip("Prefab pooled by the spawner.")]
        public GameObject prefab;

        [Tooltip("Health at spawn, before unit damage.")]
        [Min(1f)]
        public float maxHealth = 60f;

        [Tooltip("Movement speed in grid cells per second (1.0 = one cell per second). "
               + "Cell size comes from LevelConfig, so board scale never changes balance.")]
        [Min(0.01f)]
        public float speedCellsPerSecond = 1f;

        [Tooltip("Flat damage removed from every unit hit; a hit always deals at least MinDamageShare of its damage.")]
        [Min(0f)]
        public float armor;

        /// <summary>Share of a hit that always gets through armor.</summary>
        public const float MinDamageShare = 0.2f;

        /// <summary>Damage that a unit hit of the given size deals to this enemy.</summary>
        public float DamageAfterArmor(float hit)
        {
            return Mathf.Max(hit - armor, hit * MinDamageShare);
        }

        [Tooltip("Crystal health removed when this enemy reaches the crystal.")]
        [Min(0)]
        public int crystalDamage = 5;

        [Tooltip("Mana granted to the player when this enemy is killed.")]
        [Min(0)]
        public int manaReward = 6;

        [Tooltip("When set, slow effects are ignored (wraiths, bosses).")]
        public bool immuneToSlow;

        [Tooltip("What a finger slap does to this enemy (see SlapSettings).")]
        public SlapResponse slapResponse = SlapResponse.FinishWounded;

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
