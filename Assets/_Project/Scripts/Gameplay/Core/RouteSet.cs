using System;
using UnityEngine;

namespace RuneDefense.Gameplay.Core
{
    /// <summary>
    /// Routes indexed by portal index, so a spawn group can look up its path in O(1). A portal may have a
    /// fork route the player switches to with a lever; flying enemies use a straight flight line per portal.
    /// </summary>
    public sealed class RouteSet
    {
        private readonly PathRoute[] routes;
        private readonly PathRoute[] forks;
        private readonly PathRoute[] flights;
        private readonly bool[] useFork;

        /// <summary>Number of routes, equal to the portal count of the level.</summary>
        public int Count => routes.Length;

        /// <summary>Wraps an already built route array; the array is not copied.</summary>
        public RouteSet(PathRoute[] routes, PathRoute[] forks = null, PathRoute[] flights = null)
        {
            this.routes = routes ?? Array.Empty<PathRoute>();
            this.forks = forks ?? new PathRoute[this.routes.Length];
            this.flights = flights ?? new PathRoute[this.routes.Length];
            useFork = new bool[this.routes.Length];
        }

        /// <summary>Walking route of the portal (the fork when switched); null for an unknown index.</summary>
        public PathRoute Get(int portalIndex)
        {
            if (portalIndex < 0 || portalIndex >= routes.Length) return null;
            return useFork[portalIndex] && forks[portalIndex] != null ? forks[portalIndex] : routes[portalIndex];
        }

        /// <summary>Straight flight line of the portal (falls back to the walking route).</summary>
        public PathRoute GetFlight(int portalIndex)
        {
            if (portalIndex < 0 || portalIndex >= routes.Length) return null;
            return flights[portalIndex] ?? routes[portalIndex];
        }

        internal void Reposition(Matrix4x4 delta, float ratio)
        {
            // Preserve route references used by enemies already past a fork.
            foreach (var route in routes) route?.Reposition(delta, ratio);
            foreach (var route in forks) route?.Reposition(delta, ratio);
            foreach (var route in flights) route?.Reposition(delta, ratio);
        }

        public bool HasFork(int portalIndex) => portalIndex >= 0 && portalIndex < forks.Length && forks[portalIndex] != null;

        public bool IsForked(int portalIndex) => HasFork(portalIndex) && useFork[portalIndex];

        /// <summary>Switches new spawns of the portal to the fork route (enemies already walking keep theirs).</summary>
        public void SetFork(int portalIndex, bool fork)
        {
            if (HasFork(portalIndex)) useFork[portalIndex] = fork;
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
