using System;
using UnityEngine;

namespace RuneDefense.Gameplay.Economy
{
    /// <summary>
    /// Mana wallet: integer balance with a fractional passive accumulator. The change event fires only
    /// when the visible integer value actually changes, never once per frame.
    /// </summary>
    public sealed class EconomyService
    {
        private float amount;
        private float passivePerSecond;
        private int mana;
        private int lastReported;

        /// <summary>Whole mana available for spending.</summary>
        public int Mana => mana;

        /// <summary>Whole mana for the stone UI; fractional passive income is not shown.</summary>
        public int DisplayMana => mana;

        /// <summary>Passive income in mana per second.</summary>
        public float PassivePerSecond => passivePerSecond;

        /// <summary>Raised with the new balance whenever the integer mana value changes.</summary>
        public event Action<int> ManaChanged;

        /// <summary>Sets the starting balance and the passive income rate.</summary>
        public void Initialize(int startingMana, float passivePerSecond)
        {
            amount = startingMana > 0 ? startingMana : 0;
            this.passivePerSecond = passivePerSecond > 0f ? passivePerSecond : 0f;
            mana = Mathf.FloorToInt(amount);
            lastReported = mana;

            Action<int> handler = ManaChanged;
            if (handler != null) handler(mana);
        }

        /// <summary>Accrues passive income and reports the balance when the integer part moves.</summary>
        public void Tick(float deltaTime)
        {
            if (passivePerSecond <= 0f) return;

            float dt = deltaTime > 0f ? deltaTime : 0f;
            if (dt <= 0f) return;

            amount += passivePerSecond * dt;

            int whole = Mathf.FloorToInt(amount);
            if (whole == mana) return;

            mana = whole;
            ReportIfChanged();
        }

        /// <summary>Spends mana when the balance is sufficient; returns false otherwise.</summary>
        public bool TrySpend(int cost)
        {
            if (cost <= 0) return true;
            if (cost > mana) return false;

            amount -= cost;
            if (amount < 0f) amount = 0f;
            mana = Mathf.FloorToInt(amount);

            ReportIfChanged();
            return true;
        }

        /// <summary>Adds mana (kill reward, early-wave bonus) and reports the new balance.</summary>
        public void Add(int value)
        {
            if (value <= 0) return;

            amount += value;
            mana = Mathf.FloorToInt(amount);

            ReportIfChanged();
        }

        /// <summary>Clears the balance and drops listeners (session teardown).</summary>
        public void Dispose()
        {
            ManaChanged = null;
            amount = 0f;
            mana = 0;
            lastReported = 0;
            passivePerSecond = 0f;
        }

        private void ReportIfChanged()
        {
            if (mana == lastReported) return;

            lastReported = mana;
            Action<int> handler = ManaChanged;
            if (handler != null) handler(mana);
        }
    }
}
