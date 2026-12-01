using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>Static balance data of one defender type; authored as an asset.</summary>
    [CreateAssetMenu(menuName = "RuneDefense/Unit Definition", fileName = "UnitDefinition")]
    public sealed class UnitDefinition : ScriptableObject
    {
        [Tooltip("Name shown in the UI (Russian).")]
        public string displayNameRu = "Лучник";

        [Tooltip("Prefab pooled and shown on the board when the unit is placed.")]
        public GameObject prefab;

        [Tooltip("Icon used by the shelf figures and the rune hint UI.")]
        public Sprite icon;

        [Tooltip("Mana spent when the unit is placed.")]
        [Min(0)]
        public int manaCost = 40;

        [Tooltip("Damage per hit or per tick. Zero for aura-only units.")]
        [Min(0f)]
        public float damage = 12f;

        [Tooltip("Attack radius in grid cells (cell size comes from LevelConfig).")]
        [Min(0f)]
        public float rangeCells = 1.6f;

        [Tooltip("Seconds between attacks or status ticks.")]
        [Min(0.01f)]
        public float attackIntervalSeconds = 1f;

        [Tooltip("How damage or status is applied.")]
        public UnitAttackKind attackKind = UnitAttackKind.SingleTarget;

        [Tooltip("Area radius in grid cells; only used by AreaOfEffect.")]
        [Min(0f)]
        public float aoeRadiusCells = 1f;

        [Tooltip("Speed reduction applied to enemies, 0.45 means -45% speed. SlowAura: aura strength; " +
                 "single-target kinds: slow applied on every hit (0 = none).")]
        [Range(0f, 1f)]
        public float slowFactor = 0.45f;

        [Tooltip("Meteor only: seconds between the cast and the impact.")]
        [Min(0f)]
        public float castDelaySeconds;

        [Tooltip("Attack visual and sound.")]
        public UnitFx fx = UnitFx.Arrow;

        [Tooltip("Colour multiplied over the model (hybrids glow in their element); white = none.")]
        public Color tint = Color.white;

        [Tooltip("Shown on the shelf; hybrids exist only through fusion.")]
        public bool onShelf = true;

        [Tooltip("Role (base ring colour).")]
        public UnitRole role = UnitRole.Ranged;

        [Tooltip("Can target flying enemies (bats).")]
        public bool hitsFlying;

        [Tooltip("Hits count as arrows/bolts: shield bearers block most of them.")]
        public bool projectile;

        /// <summary>Clamps inspector values so bad assets cannot break combat math.</summary>
        private void OnValidate()
        {
            if (manaCost < 0) manaCost = 0;
            if (damage < 0f) damage = 0f;
            if (rangeCells < 0f) rangeCells = 0f;
            if (attackIntervalSeconds < 0.01f) attackIntervalSeconds = 0.01f;
            if (aoeRadiusCells < 0f) aoeRadiusCells = 0f;
            if (slowFactor < 0f) slowFactor = 0f;
            if (slowFactor > 1f) slowFactor = 1f;
        }
    }
}
