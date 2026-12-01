using System;
using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>Colours of a level's diorama: ground tiles, cobbled road, wall stone and torch flames.</summary>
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
    }
}
