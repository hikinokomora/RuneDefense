using System;
using UnityEngine;

namespace RuneDefense.Gameplay.Core
{
    /// <summary>Routes indexed by portal index, so a spawn group can look up its path in O(1).</summary>
    public sealed class RouteSet
    {
        private readonly PathRoute[] routes;

        /// <summary>Number of routes, equal to the portal count of the level.</summary>
        public int Count => routes.Length;

        /// <summary>Wraps an already built route array; the array is not copied.</summary>
        public RouteSet(PathRoute[] routes)
        {
            this.routes = routes ?? Array.Empty<PathRoute>();
        }

        /// <summary>Route of the portal; returns null for an unknown index.</summary>
        public PathRoute Get(int portalIndex)
        {
            if (portalIndex < 0 || portalIndex >= routes.Length) return null;
            return routes[portalIndex];
        }

        /// <summary>Longest route in the set; useful for wave pacing heuristics.</summary>
        public float MaxLength()
        {
            float max = 0f;
            for (int i = 0; i < routes.Length; i++)
            {
                PathRoute route = routes[i];
                if (route != null && route.Length > max) max = route.Length;
            }

            return max;
        }
    }
}
