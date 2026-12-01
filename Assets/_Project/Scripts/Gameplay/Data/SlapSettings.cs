using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>Balance of the finger slap: an emergency tool that costs more mana than it earns.</summary>
    [CreateAssetMenu(menuName = "RuneDefense/Slap Settings", fileName = "SlapSettings")]
    public sealed class SlapSettings : ScriptableObject
    {
        [Tooltip("Mana spent per slap.")]
        [Min(0)]
        public int manaCost = 15;

        [Tooltip("Seconds before the next slap.")]
        [Min(0f)]
        public float cooldownSeconds = 2f;

        [Tooltip("FinishWounded enemies die at or below this share of max health.")]
        [Range(0f, 1f)]
        public float woundedThreshold = 0.5f;

        [Tooltip("Share of max health removed from FinishWounded enemies above the threshold.")]
        [Range(0f, 1f)]
        public float chipFraction = 0.15f;

        [Tooltip("Share of max health removed from bosses (Chip response).")]
        [Range(0f, 1f)]
        public float bossFraction = 0.05f;

        [Tooltip("Fingertip distance to an enemy body that counts as a hit, metres at board scale 1.")]
        [Min(0.005f)]
        public float hitRadiusMeters = 0.03f;
    }
}
