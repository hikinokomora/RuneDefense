using System;
using System.Collections.Generic;
using RuneDefense.Gameplay.Data;
using UnityEngine;

namespace RuneDefense.Gameplay.Core
{
    /// <summary>Turns a LevelConfig into world-space routes, so scenes never rebuild them by hand.</summary>
    public static class BoardLayout
    {
        /// <summary>Builds one route per portal entry of the level.</summary>
        public static RouteSet BuildRouteSet(LevelConfig level, BoardGrid grid)
        {
            return BuildRouteSet(level, grid, out _);
        }

        /// <summary>Builds one route per portal entry and reports each route length in metres.</summary>
        public static RouteSet BuildRouteSet(LevelConfig level, BoardGrid grid, out float[] routeLengths)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            if (grid == null) throw new ArgumentNullException(nameof(grid));

            int count = level.routes != null ? level.routes.Count : 0;
            PathRoute[] routes = new PathRoute[count];
            routeLengths = new float[count];

            for (int i = 0; i < count; i++)
            {
                LevelConfig.RouteDefinition definition = level.routes[i];
                if (definition == null || definition.waypoints == null || definition.waypoints.Length == 0)
                {
                    routes[i] = new PathRoute(Array.Empty<Vector3>());
                    routeLengths[i] = 0f;
                    continue;
                }

                Vector2Int[] waypoints = definition.waypoints;
                Vector3[] worldPoints = new Vector3[waypoints.Length];
                for (int w = 0; w < waypoints.Length; w++)
                {
                    worldPoints[w] = grid.CellToWorld(waypoints[w]);
                }

                PathRoute route = new PathRoute(worldPoints);
                routes[i] = route;
                routeLengths[i] = route.Length;
            }

            // Fork route of one portal (lever) and straight flight lines for flying enemies.
            PathRoute[] forks = new PathRoute[count];
            if (level.HasFork && level.forkPortal < count)
            {
                Vector2Int[] waypoints = level.forkRoute.waypoints;
                Vector3[] worldPoints = new Vector3[waypoints.Length];
                for (int w = 0; w < waypoints.Length; w++) worldPoints[w] = grid.CellToWorld(waypoints[w]);
                forks[level.forkPortal] = new PathRoute(worldPoints);
            }

            PathRoute[] flights = new PathRoute[count];
            Vector3 lift = Vector3.up * (grid.CellSize * 0.6f);
            for (int i = 0; i < count; i++)
            {
                if (level.portalCells == null || i >= level.portalCells.Length) continue;
                Vector3 start = grid.CellToWorld(level.portalCells[i]);
                Vector3 end = grid.CellToWorld(level.CenterCell);
                flights[i] = new PathRoute(new[] { start, start + lift, Vector3.Lerp(start, end, 0.5f) + lift * 1.3f, end + lift * 0.5f });
            }

            return new RouteSet(routes, forks, flights);
        }

        /// <summary>Copies the grid waypoint indices of a route; build-time only helper for debug lines.</summary>
        public static Vector3[] GetWorldWaypoints(LevelConfig level, BoardGrid grid, int routeIndex)
        {
            if (level == null || grid == null) return Array.Empty<Vector3>();
            if (level.routes == null || routeIndex < 0 || routeIndex >= level.routes.Count) return Array.Empty<Vector3>();

            LevelConfig.RouteDefinition definition = level.routes[routeIndex];
            if (definition == null || definition.waypoints == null || definition.waypoints.Length == 0)
            {
                return Array.Empty<Vector3>();
            }

            int count = definition.waypoints.Length;
            Vector3[] worldPoints = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                worldPoints[i] = grid.CellToWorld(definition.waypoints[i]);
            }

            return worldPoints;
        }

        /// <summary>Average route length of a set; 0 when the set is empty.</summary>
        public static float AverageLength(RouteSet set)
        {
            if (set == null || set.Count == 0) return 0f;

            float total = 0f;
            for (int i = 0; i < set.Count; i++)
            {
                PathRoute route = set.Get(i);
                if (route != null) total += route.Length;
            }

            return total / set.Count;
        }
    }
}
