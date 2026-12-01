using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>What a player spell does when it is released over the board.</summary>
    public enum SpellKind
    {
        /// <summary>A meteor falls on the point after a delay and hits everything in the radius.</summary>
        Meteor = 0,

        /// <summary>Ice spikes rise on the point: enemies inside are almost frozen while the zone lasts.</summary>
        IceWall = 1,

        /// <summary>Lightning strikes the enemy nearest the point and jumps to the next ones, ignoring armor.</summary>
        ChainLightning = 2
    }

    /// <summary>Balance and look of one player spell (cast from the spell stand or by key).</summary>
    [CreateAssetMenu(menuName = "RuneDefense/Spell Definition", fileName = "Spell")]
    public sealed class SpellDefinition : ScriptableObject
    {
        public SpellKind kind;
        public string displayNameRu = "Метеор";
        [Min(0)] public int manaCost = 60;
        [Min(0f)] public float cooldownSeconds = 18f;

        [Tooltip("Meteor/ice: area radius; lightning: how far from the point the first target may be (cells).")]
        [Min(0f)] public float radiusCells = 1f;

        [Tooltip("Meteor: damage in the area; lightning: damage to the first target.")]
        [Min(0f)] public float damage = 100f;

        [Tooltip("Meteor: seconds from the cast to the impact.")]
        [Min(0f)] public float delaySeconds = 0.7f;

        [Tooltip("Ice: how long the zone stays.")]
        [Min(0f)] public float durationSeconds = 4f;

        [Tooltip("Ice: slow applied inside the zone (0.85 = -85 % speed).")]
        [Range(0f, 0.95f)] public float slowFactor = 0.85f;

        [Tooltip("Lightning: extra targets after the first.")]
        [Min(0)] public int chainCount = 4;

        [Tooltip("Lightning: max jump distance between targets (cells).")]
        [Min(0f)] public float chainRangeCells = 1.6f;

        [Tooltip("Lightning: damage multiplier per jump.")]
        [Range(0f, 1f)] public float chainFalloff = 0.8f;

        [Tooltip("Orb, reticle and effect colour.")]
        public Color color = new Color(1f, 0.5f, 0.15f);
    }
}
