using System;
using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>Landscape around the board: decides the props outside the walls and the weather over it.</summary>
    public enum BoardBiome
    {
        Forest,
        Ash,
        Ice,
        Dusk
    }

    /// <summary>
    /// Look of a level's diorama: ground tiles, cobbled road, wall stone, torch flames, plus the biome props
    /// (trees, rocks, ice spikes, crystals) and their weather (fireflies, ash and embers, snow, motes).
    /// </summary>
    [Serializable]
    public sealed class BoardTheme
    {
        public Color ground = new Color(0.27f, 0.4f, 0.2f);
        public Color groundAlt = new Color(0.32f, 0.45f, 0.22f);
        public Color road = new Color(0.47f, 0.44f, 0.4f);
        public Color roadAlt = new Color(0.4f, 0.37f, 0.33f);
        public Color earth = new Color(0.3f, 0.22f, 0.15f);
        public Color wall = new Color(0.48f, 0.47f, 0.45f);
        public Color wallTop = new Color(0.38f, 0.37f, 0.36f);
        public Color flame = new Color(1f, 0.55f, 0.15f);

        [Header("Biome")]
        public BoardBiome biome = BoardBiome.Forest;
        [Tooltip("Main prop colour (tree crowns, rocks, ice, standing stones).")]
        public Color decor = new Color(0.2f, 0.38f, 0.2f);
        [Tooltip("Second prop colour (trunks, snow, dead wood).")]
        public Color decorAlt = new Color(0.33f, 0.22f, 0.13f);
        [Tooltip("Glowing accent (lava cracks, magic crystals) and the weather sparks.")]
        public Color accent = new Color(0.85f, 1f, 0.45f);
        [Tooltip("Colour of slowly falling weather (ash, snow); unused in forest and dusk.")]
        public Color weather = new Color(0.9f, 0.9f, 0.9f);
    }
}
