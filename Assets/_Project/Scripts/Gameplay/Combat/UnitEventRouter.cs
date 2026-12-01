using System;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using UnityEngine;

namespace RuneDefense.Gameplay.Combat
{
    /// <summary>
    /// Callback hub for units: attacks, kills and returns to the pool. Fields instead of per-unit events.
    /// </summary>
    public sealed class UnitEventRouter
    {
        /// <summary>Called after a unit attacked or applied an aura tick.</summary>
        public Action<Unit> OnAttack;

        /// <summary>Called with the unit and the enemy it killed.</summary>
        public Action<Unit, Enemy> OnKill;

        /// <summary>Called when a unit must go back to the pool (merge). Handler despawns it.</summary>
        public Action<Unit> OnReleased;

        /// <summary>Called when a delayed area attack (meteor) lands, with the impact point.</summary>
        public Action<Unit, Vector3> OnImpact;
    }
}
