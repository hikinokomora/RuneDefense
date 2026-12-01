using System.Collections.Generic;
using RuneDefense.Gameplay.Data;
using UnityEngine;

namespace RuneDefense.Gameplay.Waves
{
    /// <summary>
    /// Builds endless-siege waves from an EndlessConfig: more goblins every wave, orcs and wraiths join
    /// later, a boss every N waves, all spread over every portal; health scales by growth^(wave-1).
    /// Runs between waves only, so its allocations never happen during combat frames.
    /// </summary>
    public static class EndlessWaveGenerator
    {
        private const string Prefix = "Endless_";

        /// <summary>Largest number of groups one generated wave can have.</summary>
        public static int MaxGroups(int portals) => 3 * Mathf.Max(1, portals) + 1;

        public static bool IsGenerated(WaveDefinition wave) => wave != null && wave.name.StartsWith(Prefix);

        public static WaveDefinition Generate(EndlessConfig config, int waveNumber, int portals)
        {
            portals = Mathf.Max(1, portals);
            var wave = ScriptableObject.CreateInstance<WaveDefinition>();
            wave.name = Prefix + waveNumber;
            wave.hideFlags = HideFlags.DontSave;
            wave.displayNameRu = "Волна " + waveNumber;
            wave.prepTimeSeconds = config.prepSeconds;
            wave.groups = new List<WaveGroup>(MaxGroups(portals));

            var health = Mathf.Pow(config.healthGrowth, waveNumber - 1);
            var goblins = config.goblinsBase + Mathf.FloorToInt(config.goblinsPerWave * (waveNumber - 1));
            var orcs = waveNumber >= config.orcsFromWave
                ? 1 + Mathf.FloorToInt(config.orcsPerWave * (waveNumber - config.orcsFromWave)) : 0;
            var wraiths = waveNumber >= config.wraithsFromWave
                ? 1 + Mathf.FloorToInt(config.wraithsPerWave * (waveNumber - config.wraithsFromWave)) : 0;

            Spread(wave, config.goblin, goblins, portals, 0f, config.spawnInterval, health);
            Spread(wave, config.orc, orcs, portals, 2f, config.spawnInterval * 1.3f, health);
            Spread(wave, config.wraith, wraiths, portals, 4f, config.spawnInterval, health);

            if (waveNumber % config.bossEvery == 0)
            {
                wave.groups.Add(new WaveGroup
                {
                    enemy = config.boss,
                    count = waveNumber / config.bossEvery,
                    portalIndex = (waveNumber / config.bossEvery - 1) % portals,
                    intervalSeconds = 4f,
                    startDelaySeconds = 6f,
                    healthMultiplier = health
                });
            }

            return wave;
        }

        private static void Spread(WaveDefinition wave, EnemyDefinition enemy, int total, int portals, float delay,
            float interval, float health)
        {
            if (enemy == null || total <= 0) return;
            for (var p = 0; p < portals; p++)
            {
                var count = total / portals + (p < total % portals ? 1 : 0);
                if (count <= 0) continue;
                wave.groups.Add(new WaveGroup
                {
                    enemy = enemy,
                    count = count,
                    portalIndex = p,
                    intervalSeconds = interval,
                    startDelaySeconds = delay + p * 0.4f,
                    healthMultiplier = health
                });
            }
        }
    }
}
