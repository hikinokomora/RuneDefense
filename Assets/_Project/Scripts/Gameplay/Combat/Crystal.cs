using System;
using UnityEngine;

namespace RuneDefense.Gameplay.Combat
{
    /// <summary>Crystal on the board centre: health pool, damage sink and the defeat signal.</summary>
    public sealed class Crystal : MonoBehaviour
    {
        private int hp;
        private int maxHp;
        private bool destroyed;

        /// <summary>Current health; zero after the level is lost.</summary>
        public int Hp => hp;

        /// <summary>Health set by <see cref="Initialize"/>.</summary>
        public int MaxHp => maxHp;

        /// <summary>True once health reached zero; later damage is ignored.</summary>
        public bool IsDestroyed => destroyed;

        /// <summary>Raised with current and maximum health after every damage event.</summary>
        public event Action<int, int> HealthChanged;

        /// <summary>Raised once when health reaches zero.</summary>
        public event Action Destroyed;

        /// <summary>Sets the health pool and clears the destroyed state.</summary>
        public void Initialize(int maxHp)
        {
            this.maxHp = Mathf.Max(1, maxHp);
            hp = this.maxHp;
            destroyed = false;
        }

        /// <summary>Removes health and raises the defeat event when it reaches zero.</summary>
        public void ApplyDamage(int amount)
        {
            if (destroyed || amount <= 0) return;

            hp -= amount;
            if (hp < 0) hp = 0;

            Action<int, int> healthChanged = HealthChanged;
            if (healthChanged != null) healthChanged(hp, maxHp);

            if (hp > 0) return;

            destroyed = true;
            Action destroyedHandler = Destroyed;
            if (destroyedHandler != null) destroyedHandler();
        }

        /// <summary>Restores full health without touching listeners (level restart).</summary>
        public void ResetHealth()
        {
            hp = maxHp;
            destroyed = false;

            Action<int, int> healthChanged = HealthChanged;
            if (healthChanged != null) healthChanged(hp, maxHp);
        }
    }
}
