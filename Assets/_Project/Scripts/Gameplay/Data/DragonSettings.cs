using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>
    /// Dragon raid: when it comes, how it flies over the table, what its fire does to the road and what it
    /// takes to bring it down. Distances in metres at board scale 1.
    /// </summary>
    [CreateAssetMenu(menuName = "RuneDefense/Dragon Settings", fileName = "DragonSettings")]
    public sealed class DragonSettings : ScriptableObject
    {
        [Header("When")]
        [Tooltip("Campaign waves (1-based) at whose start the dragon arrives.")]
        public int[] campaignWaves = { 4, 7 };
        [Tooltip("Endless: arrives every N waves.")]
        [Min(1)] public int endlessEvery = 6;

        [Header("Toughness")]
        [Min(1f)] public float maxHealth = 320f;
        [Min(0)] public int manaReward = 45;
        [Tooltip("Damage of one fingertip slap (ignores the slap mana cost).")]
        [Min(0f)] public float slapDamage = 45f;
        [Min(0f)] public float slapCooldownSeconds = 0.6f;
        [Tooltip("Defenders in range shoot at the diving dragon: share of their hit, every interval.")]
        [Range(0f, 1f)] public float volleyDamageShare = 0.35f;
        [Min(0.1f)] public float volleyIntervalSeconds = 0.6f;
        [Tooltip("Defenders reach the dragon only below this height above the board.")]
        [Min(0f)] public float volleyMaxHeight = 0.15f;

        [Header("Flight")]
        [Min(0.1f)] public float sizeScale = 1.7f;
        public Vector2 orbitRadius = new Vector2(0.42f, 0.32f);
        [Tooltip("Orbit centre offset along board Z (negative = away from the player).")]
        public float orbitCentreZ = -0.08f;
        [Min(0f)] public float orbitHeight = 0.3f;
        [Min(1f)] public float lapSeconds = 8f;
        [Min(1)] public int laps = 2;
        [Min(0.5f)] public float diveSeconds = 2.6f;
        [Min(0f)] public float diveHeight = 0.07f;

        [Header("Fire")]
        [Min(1)] public int burnCells = 3;
        [Min(0f)] public float burnSeconds = 7f;
        [Tooltip("Speed bonus of enemies walking through fire (0.6 = +60 %).")]
        [Min(0f)] public float burnHasteBonus = 0.6f;
    }
}
