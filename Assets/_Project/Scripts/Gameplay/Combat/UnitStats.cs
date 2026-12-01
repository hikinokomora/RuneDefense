using RuneDefense.Gameplay.Data;
using UnityEngine;

namespace RuneDefense.Gameplay.Combat
{
    /// <summary>Merge-level scaling: x1.6 damage and +10% radius per level, capped at level 3.</summary>
    public static class UnitStats
    {
        /// <summary>Maximum merge level of a unit.</summary>
        public const int MaxLevel = 3;

        private static readonly float[] DamageMultipliers = { 1f, 1.6f, 2.56f };
        private static readonly float[] RadiusMultipliers = { 1f, 1.1f, 1.21f };

        /// <summary>Talent bonuses per role (index = UnitRole), set once per session: 0.1 = +10 %.</summary>
        public static readonly float[] RoleRangeBonus = new float[5];
        public static readonly float[] RoleDamageBonus = new float[5];

        public static void ClearBonuses()
        {
            for (int i = 0; i < RoleRangeBonus.Length; i++)
            {
                RoleRangeBonus[i] = 0f;
                RoleDamageBonus[i] = 0f;
            }
        }

        /// <summary>Damage of the unit at the given merge level.</summary>
        public static float Damage(UnitDefinition definition, int level)
        {
            if (definition == null) return 0f;

            return definition.damage * Multiplier(DamageMultipliers, level) * (1f + RoleDamageBonus[(int)definition.role]);
        }

        /// <summary>Attack radius in grid cells at the given merge level.</summary>
        public static float Radius(UnitDefinition definition, int level)
        {
            if (definition == null) return 0f;

            return definition.rangeCells * Multiplier(RadiusMultipliers, level) * (1f + RoleRangeBonus[(int)definition.role]);
        }

        /// <summary>Seconds between attacks; merging does not change the attack rate.</summary>
        public static float AttackInterval(UnitDefinition definition, int level)
        {
            if (definition == null) return 0.01f;

            float interval = definition.attackIntervalSeconds;
            return interval > 0.01f ? interval : 0.01f;
        }

        private static float Multiplier(float[] table, int level)
        {
            int index = level - 1;
            if (index < 0) index = 0;
            if (index >= table.Length) index = table.Length - 1;
            return table[index];
        }
    }
}
