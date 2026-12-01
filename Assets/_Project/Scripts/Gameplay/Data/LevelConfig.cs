using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>Board layout and campaign data of one level; authored as an asset.</summary>
    [CreateAssetMenu(menuName = "RuneDefense/Level Config", fileName = "LevelConfig")]
    public sealed class LevelConfig : ScriptableObject
    {
        [Tooltip("Level name shown in the UI (Russian).")]
        public string displayNameRu = "Лесная застава";

        [Tooltip("Square grid edge length in cells (7 = the standard 7x7 board).")]
        [Min(3)]
        public int gridSize = 7;

        [Tooltip("Cell edge in metres; 0.08 gives the 56x56 cm tabletop board.")]
        [Min(0.01f)]
        public float cellSizeMeters = 0.08f;

        [Tooltip("Border cells from which enemies enter; index defines the route of the same index.")]
        public Vector2Int[] portalCells = new Vector2Int[0];

        [Tooltip("Routes from portal to crystal; list index equals the portal index.")]
        public List<RouteDefinition> routes = new List<RouteDefinition>(4);

        [Tooltip("Mana available at level start.")]
        [Min(0)]
        public int startingMana = 60;

        [Tooltip("Passive mana income per second.")]
        [Min(0f)]
        public float passiveManaPerSecond = 0.6f;

        [Tooltip("Crystal health; reaching zero loses the level.")]
        [Min(1)]
        public int crystalHealth = 100;

        [Tooltip("Mana granted when the player starts a wave during preparation.")]
        [Min(0)]
        public int earlyStartManaBonus = 10;

        [Tooltip("Waves in play order. Endless levels may leave this empty; waves are generated after it.")]
        public List<WaveDefinition> waves = new List<WaveDefinition>(8);

        [Tooltip("Diorama colours of this level (ground, road, walls, torches).")]
        public BoardTheme theme = new BoardTheme();

        [Tooltip("Set for the endless siege: waves continue forever by this curve.")]
        public EndlessConfig endless;

        [Header("Unlocks (ADR-024)")]
        [Tooltip("Shelf defenders available on this map; empty = all.")]
        public UnitDefinition[] units = new UnitDefinition[0];
        [Tooltip("How many spells of the stand are open (0-3, in stand order).")]
        [Range(0, 3)] public int spells = 3;
        public bool fusion = true;
        public bool dragonRaids = true;

        [Header("Fork")]
        [Tooltip("Portal whose enemies can be switched to the fork route by the lever; -1 = no fork.")]
        public int forkPortal = -1;
        public RouteDefinition forkRoute = new RouteDefinition();

        public bool IsEndless => endless != null;
        public bool HasFork => forkPortal >= 0 && forkRoute != null && forkRoute.waypoints != null && forkRoute.waypoints.Length > 1;

        /// <summary>Grid cell nearest to the crystal, used as the end of every route.</summary>
        public Vector2Int CenterCell => new Vector2Int(gridSize / 2, gridSize / 2);

        /// <summary>Returns true when the cell index lies inside the grid.</summary>
        public bool IsInside(Vector2Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < gridSize && cell.y < gridSize;
        }

        /// <summary>Returns true when the cell touches the grid edge (allowed portal cells).</summary>
        public bool IsBorder(Vector2Int cell)
        {
            return IsInside(cell)
                   && (cell.x == 0 || cell.y == 0 || cell.x == gridSize - 1 || cell.y == gridSize - 1);
        }

        /// <summary>One route as grid waypoints, from portal cell to crystal cell.</summary>
        [Serializable]
        public sealed class RouteDefinition
        {
            [Tooltip("Grid cells of the route, connected by straight segments; first is the portal, last is the crystal.")]
            public Vector2Int[] waypoints = new Vector2Int[0];
        }

        /// <summary>Clamps inspector values so bad assets cannot break board construction.</summary>
        private void OnValidate()
        {
            if (gridSize < 3) gridSize = 3;
            if (cellSizeMeters < 0.01f) cellSizeMeters = 0.01f;
            if (startingMana < 0) startingMana = 0;
            if (passiveManaPerSecond < 0f) passiveManaPerSecond = 0f;
            if (crystalHealth < 1) crystalHealth = 1;
        }
    }
}
