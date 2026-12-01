using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>Editor-time and test-time checks for <see cref="LevelConfig"/>; never called from gameplay.</summary>
    public static class LevelValidator
    {
        private const int MinGridSize = 3;
        private const int MaxGridSize = 15;

        /// <summary>Returns every problem found in the level, or an empty list when it is valid.</summary>
        public static List<string> Validate(LevelConfig level)
        {
            List<string> errors = new List<string>(16);
            if (level == null)
            {
                errors.Add("LevelConfig is null.");
                return errors;
            }

            ValidateBoard(level, errors);
            ValidateRoutes(level, errors);
            ValidateEconomy(level, errors);
            ValidateWaves(level, errors);
            return errors;
        }

        /// <summary>Logs every problem found in the level; logs a single OK line when it is valid.</summary>
        public static void LogErrors(LevelConfig level)
        {
            List<string> errors = Validate(level);
            string levelName = level != null ? level.name : "<null>";
            if (errors.Count == 0)
            {
                Debug.Log($"[LevelValidator] {levelName}: OK");
                return;
            }

            for (int i = 0; i < errors.Count; i++)
            {
                Debug.LogError($"[LevelValidator] {levelName}: {errors[i]}");
            }
        }

        private static void ValidateBoard(LevelConfig level, List<string> errors)
        {
            if (level.gridSize < MinGridSize || level.gridSize > MaxGridSize)
            {
                errors.Add($"gridSize {level.gridSize} is outside {MinGridSize}..{MaxGridSize}.");
            }

            if (level.cellSizeMeters < 0.01f || level.cellSizeMeters > 0.5f)
            {
                errors.Add($"cellSizeMeters {level.cellSizeMeters:0.###} is outside 0.01..0.5 m.");
            }

            Vector2Int[] portals = level.portalCells;
            if (portals == null || portals.Length == 0)
            {
                errors.Add("portalCells is empty; at least one portal is required.");
                return;
            }

            for (int i = 0; i < portals.Length; i++)
            {
                Vector2Int portal = portals[i];
                if (!level.IsInside(portal))
                {
                    errors.Add($"portalCells[{i}] {portal} is outside the {level.gridSize}x{level.gridSize} grid.");
                    continue;
                }

                if (!level.IsBorder(portal))
                {
                    errors.Add($"portalCells[{i}] {portal} is not on the board border.");
                }

                for (int j = 0; j < i; j++)
                {
                    if (portals[j] == portal)
                    {
                        errors.Add($"portalCells[{i}] {portal} duplicates portalCells[{j}].");
                        break;
                    }
                }
            }
        }

        private static void ValidateRoutes(LevelConfig level, List<string> errors)
        {
            int portalCount = level.portalCells != null ? level.portalCells.Length : 0;
            int routeCount = level.routes != null ? level.routes.Count : 0;

            if (routeCount == 0)
            {
                errors.Add("routes is empty; every portal needs a route.");
                return;
            }

            if (portalCount > 0 && routeCount != portalCount)
            {
                errors.Add($"routes count {routeCount} does not match portalCells count {portalCount}.");
            }

            Vector2Int center = level.CenterCell;
            for (int r = 0; r < routeCount; r++)
            {
                LevelConfig.RouteDefinition route = level.routes[r];
                if (route == null)
                {
                    errors.Add($"routes[{r}] is null.");
                    continue;
                }

                Vector2Int[] points = route.waypoints;
                if (points == null || points.Length < 2)
                {
                    errors.Add($"routes[{r}] needs at least two waypoints.");
                    continue;
                }

                if (portalCount > r && points[0] != level.portalCells[r])
                {
                    errors.Add($"routes[{r}] starts at {points[0]} but portalCells[{r}] is {level.portalCells[r]}.");
                }

                Vector2Int last = points[points.Length - 1];
                if (Mathf.Abs(last.x - center.x) > 1 || Mathf.Abs(last.y - center.y) > 1)
                {
                    errors.Add($"routes[{r}] ends at {last}, which is not next to the crystal cell {center}.");
                }

                for (int w = 0; w < points.Length; w++)
                {
                    if (!level.IsInside(points[w]))
                    {
                        errors.Add($"routes[{r}].waypoints[{w}] {points[w]} is outside the grid.");
                    }
                }

                for (int w = 1; w < points.Length; w++)
                {
                    Vector2Int a = points[w - 1];
                    Vector2Int b = points[w];
                    int step = Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
                    if (step == 0 || (a.x != b.x && a.y != b.y))
                    {
                        errors.Add($"routes[{r}] step {a} -> {b} is not a nonzero orthogonal segment.");
                    }
                }
            }
        }

        private static void ValidateEconomy(LevelConfig level, List<string> errors)
        {
            if (level.startingMana < 0)
            {
                errors.Add($"startingMana {level.startingMana} is negative.");
            }

            if (level.passiveManaPerSecond < 0f)
            {
                errors.Add($"passiveManaPerSecond {level.passiveManaPerSecond:0.##} is negative.");
            }

            if (level.crystalHealth <= 0)
            {
                errors.Add($"crystalHealth {level.crystalHealth} must be positive.");
            }
        }

        private static void ValidateWaves(LevelConfig level, List<string> errors)
        {
            int portalCount = level.portalCells != null ? level.portalCells.Length : 0;

            if (level.IsEndless)
            {
                var e = level.endless;
                if (e.goblin == null || e.orc == null || e.wraith == null || e.boss == null)
                    errors.Add("endless config misses an enemy definition.");
                if (level.waves == null || level.waves.Count == 0) return;
            }
            else if (level.waves == null || level.waves.Count == 0)
            {
                errors.Add("waves is empty; at least one wave is required.");
                return;
            }

            var usedPortals = new HashSet<int>();
            for (int w = 0; w < level.waves.Count; w++)
            {
                WaveDefinition wave = level.waves[w];
                if (wave != null && wave.groups != null)
                    for (int g = 0; g < wave.groups.Count; g++) usedPortals.Add(wave.groups[g].portalIndex);
                if (wave == null)
                {
                    errors.Add($"waves[{w}] is null.");
                    continue;
                }

                if (wave.groups == null || wave.groups.Count == 0)
                {
                    errors.Add($"waves[{w}] \"{wave.displayNameRu}\" has no spawn groups.");
                    continue;
                }

                if (wave.prepTimeSeconds < 0f)
                {
                    errors.Add($"waves[{w}] prepTimeSeconds is negative.");
                }

                for (int g = 0; g < wave.groups.Count; g++)
                {
                    WaveGroup group = wave.groups[g];
                    if (!group.IsValid())
                    {
                        errors.Add($"waves[{w}].groups[{g}] is invalid (missing enemy, count <= 0 or negative timing).");
                        continue;
                    }

                    if (portalCount > 0 && group.portalIndex >= portalCount)
                    {
                        errors.Add($"waves[{w}].groups[{g}] portalIndex {group.portalIndex} has no portal.");
                    }
                }
            }

            for (int p = 0; p < portalCount; p++)
                if (!usedPortals.Contains(p)) errors.Add($"portal {p} never spawns an enemy.");
        }
    }
}
