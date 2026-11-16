using System;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;

namespace RuneDefense.Gameplay.Combat
{
    /// <summary>
    /// Callback hub for enemies. Plain fields instead of per-object events, so a pooled enemy
    /// allocates nothing when it is reused. Handlers must not be assigned per enemy.
    /// </summary>
    public sealed class EnemyEventRouter
    {
        /// <summary>Called with the enemy that was killed by damage.</summary>
        public Action<Enemy> OnDied;

        /// <summary>Called with the enemy that finished its route; crystal damage is applied by the handler.</summary>
        public Action<Enemy> OnReachedCrystal;

        /// <summary>Called with the enemy and the damage actually applied.</summary>
        public Action<Enemy, float> OnDamaged;
    }
}
