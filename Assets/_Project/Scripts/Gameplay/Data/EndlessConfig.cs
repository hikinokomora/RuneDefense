using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>Wave curve of the endless siege: counts grow linearly, health grows geometrically.</summary>
    [CreateAssetMenu(menuName = "RuneDefense/Endless Config", fileName = "EndlessConfig")]
    public sealed class EndlessConfig : ScriptableObject
    {
        public EnemyDefinition goblin;
        public EnemyDefinition orc;
        public EnemyDefinition wraith;
        public EnemyDefinition boss;

        [Tooltip("Health multiplier per wave (1.12 = +12 % each wave, compounded).")]
        [Min(1f)]
        public float healthGrowth = 1.12f;

        [Tooltip("A boss joins every N-th wave.")]
        [Min(1)]
        public int bossEvery = 5;

        [Min(0)] public int goblinsBase = 6;
        [Min(0f)] public float goblinsPerWave = 2f;
        [Min(1)] public int orcsFromWave = 3;
        [Min(0f)] public float orcsPerWave = 1f;
        [Min(1)] public int wraithsFromWave = 4;
        [Min(0f)] public float wraithsPerWave = 1f;

        [Tooltip("Seconds between spawns inside one group.")]
        [Min(0.2f)]
        public float spawnInterval = 1.1f;

        [Tooltip("Preparation time before every generated wave.")]
        [Min(0f)]
        public float prepSeconds = 10f;
    }
}
