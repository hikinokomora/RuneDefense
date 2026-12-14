using System;
using UnityEngine;

namespace RuneDefense.Gameplay.Core
{
    /// <summary>
    /// Precomputed polyline from a portal to the crystal. Evaluation is allocation-free arithmetic only,
    /// so it can be called every frame for every enemy.
    /// </summary>
    public sealed class PathRoute
    {
        private static readonly Vector3[] EmptyPoints = Array.Empty<Vector3>();

        private readonly Vector3[] points;
        private readonly float[] cumulativeLengths;
        private readonly float[] segmentLengths;
        private readonly Vector3[] segmentDirections;
        private float length;

        /// <summary>Total polyline length in metres.</summary>
        public float Length => length;

        /// <summary>Number of waypoints the route was built from.</summary>
        public int WaypointCount => points.Length;

        /// <summary>Copies the world waypoints and precomputes segment lengths and directions.</summary>
        public PathRoute(Vector3[] waypoints)
        {
            if (waypoints == null || waypoints.Length == 0)
            {
                points = EmptyPoints;
                cumulativeLengths = Array.Empty<float>();
                segmentLengths = Array.Empty<float>();
                segmentDirections = Array.Empty<Vector3>();
                length = 0f;
                return;
            }

            points = new Vector3[waypoints.Length];
            Array.Copy(waypoints, points, waypoints.Length);

            if (points.Length == 1)
            {
                cumulativeLengths = Array.Empty<float>();
                segmentLengths = Array.Empty<float>();
                segmentDirections = Array.Empty<Vector3>();
                length = 0f;
                return;
            }

            int segmentCount = points.Length - 1;
            cumulativeLengths = new float[points.Length];
            segmentLengths = new float[segmentCount];
            segmentDirections = new Vector3[segmentCount];

            float total = 0f;
            for (int i = 0; i < segmentCount; i++)
            {
                Vector3 delta = points[i + 1] - points[i];
                float segmentLength = delta.magnitude;
                segmentLengths[i] = segmentLength;
                segmentDirections[i] = segmentLength > 1e-6f ? delta / segmentLength : Vector3.zero;
                total += segmentLength;
                cumulativeLengths[i + 1] = total;
            }

            length = total;
        }

        /// <summary>World position at the distance walked from the portal; clamped to the route ends.</summary>
        public Vector3 EvaluatePosition(float distance)
        {
            if (points.Length == 0) return Vector3.zero;
            if (points.Length == 1 || length <= 0f) return points[0];
            if (distance <= 0f) return points[0];
            if (distance >= length) return points[points.Length - 1];

            int index = FindSegment(distance);
            float segmentLength = segmentLengths[index];
            if (segmentLength <= 1e-6f) return points[index + 1];

            float t = (distance - cumulativeLengths[index]) / segmentLength;
            Vector3 a = points[index];
            Vector3 b = points[index + 1];
            return new Vector3(
                a.x + (b.x - a.x) * t,
                a.y + (b.y - a.y) * t,
                a.z + (b.z - a.z) * t);
        }

        /// <summary>Normalised travel direction at the distance; falls back to world forward on a degenerate route.</summary>
        public Vector3 EvaluateForward(float distance)
        {
            if (points.Length < 2 || length <= 0f) return Vector3.forward;

            int index = FindSegment(distance);
            Vector3 direction = segmentDirections[index];
            return direction.sqrMagnitude > 1e-6f ? direction : Vector3.forward;
        }

        /// <summary>Waypoint world position by index; indices outside the route return the nearest end.</summary>
        public Vector3 WaypointAt(int index)
        {
            if (points.Length == 0) return Vector3.zero;
            if (index <= 0) return points[0];
            if (index >= points.Length) return points[points.Length - 1];
            return points[index];
        }

        internal void Reposition(Matrix4x4 delta, float ratio)
        {
            length *= ratio;
            for (var i = 0; i < points.Length; i++) points[i] = delta.MultiplyPoint3x4(points[i]);
            for (var i = 0; i < segmentLengths.Length; i++)
            {
                segmentDirections[i] = delta.MultiplyVector(segmentDirections[i]).normalized;
                segmentLengths[i] *= ratio;
                cumulativeLengths[i + 1] *= ratio;
            }
        }

        private int FindSegment(float distance)
        {
            int last = segmentLengths.Length - 1;
            if (last <= 0) return 0;

            int index = 0;
            while (index < last && distance > cumulativeLengths[index + 1]) index++;
            return index;
        }
    }
}
