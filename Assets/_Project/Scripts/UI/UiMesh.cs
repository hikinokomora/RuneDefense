using System.Collections.Generic;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>
    /// Low-poly, flat-shaded meshes for the world UI: chamfered slabs (tablets, key caps) and thin
    /// octagonal frame rings (glowing inlays). Built once per size and shared.
    /// </summary>
    public static class UiMesh
    {
        private static readonly Dictionary<string, Mesh> s_cache = new Dictionary<string, Mesh>(32);

        /// <summary>
        /// Slab from y = 0 to y = height with corners cut by <paramref name="corner"/> and the top edge
        /// bevelled by <paramref name="bevel"/>, centred on X/Z.
        /// </summary>
        public static Mesh Slab(float width, float depth, float height, float corner, float bevel, bool bottom = true)
        {
            var key = $"slab_{width:0.####}_{depth:0.####}_{height:0.####}_{corner:0.####}_{bevel:0.####}_{bottom}";
            if (s_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            var lower = Outline(width, depth, corner, 0f);
            var middle = Outline(width, depth, corner, height - bevel);
            var top = Outline(width - bevel * 2f, depth - bevel * 2f, Mathf.Max(0.0005f, corner - bevel * 0.6f), height);

            var vertices = new List<Vector3>(96);
            var triangles = new List<int>(96);
            Band(lower, middle, vertices, triangles);
            Band(middle, top, vertices, triangles);
            Cap(top, false, vertices, triangles);
            if (bottom) Cap(lower, true, vertices, triangles);
            return Store(key, vertices, triangles);
        }

        /// <summary>Flat octagonal ring lying at height <paramref name="y"/>, inset from the slab edge.</summary>
        public static Mesh Frame(float width, float depth, float corner, float thickness, float y)
        {
            var key = $"frame_{width:0.####}_{depth:0.####}_{corner:0.####}_{thickness:0.####}_{y:0.####}";
            if (s_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            var outer = Outline(width, depth, corner, y);
            var inner = Outline(width - thickness * 2f, depth - thickness * 2f, Mathf.Max(0.0005f, corner - thickness * 0.4f), y);
            var vertices = new List<Vector3>(32);
            var triangles = new List<int>(48);
            for (var i = 0; i < outer.Length; i++)
            {
                var j = (i + 1) % outer.Length;
                // Clockwise seen from above, so the ring faces up.
                Quad(outer[i], inner[i], inner[j], outer[j], vertices, triangles);
            }

            return Store(key, vertices, triangles);
        }

        /// <summary>Four-sided bipyramid (small gem / stud), unit size.</summary>
        public static Mesh Gem()
        {
            const string key = "gem";
            if (s_cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var top = new Vector3(0f, 0.5f, 0f);
            var bottom = new Vector3(0f, -0.25f, 0f);
            var ring = new[] { new Vector3(0.5f, 0f, 0f), new Vector3(0f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0f), new Vector3(0f, 0f, -0.5f) };
            var vertices = new List<Vector3>(24);
            var triangles = new List<int>(24);
            for (var i = 0; i < 4; i++)
            {
                var a = ring[i];
                var b = ring[(i + 1) % 4];
                Triangle(top, b, a, vertices, triangles);
                Triangle(bottom, a, b, vertices, triangles);
            }

            return Store(key, vertices, triangles);
        }

        /// <summary>Flat unit square at y = 0, facing up (contact shadows).</summary>
        public static Mesh Quad()
        {
            const string key = "quad";
            if (s_cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var vertices = new List<Vector3>(6);
            var triangles = new List<int>(6);
            Quad(new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f),
                vertices, triangles);
            return Store(key, vertices, triangles);
        }

        /// <summary>Flat disc of radius 0.5 at y = 0, facing up (light pools, range fill).</summary>
        public static Mesh Disc(int segments = 24)
        {
            var key = "disc_" + segments;
            if (s_cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var vertices = new List<Vector3>(segments * 3);
            var triangles = new List<int>(segments * 3);
            for (var i = 0; i < segments; i++)
            {
                Triangle(Vector3.zero, Polar(i + 1, segments, 0.5f), Polar(i, segments, 0.5f), vertices, triangles);
            }

            return Store(key, vertices, triangles);
        }

        /// <summary>Flat round ring of outer radius 0.5 at y = 0; <paramref name="width"/> is relative to the radius.</summary>
        public static Mesh Circle(float width, int segments = 48)
        {
            var key = $"circle_{width:0.####}_{segments}";
            if (s_cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var inner = 0.5f * (1f - width);
            var vertices = new List<Vector3>(segments * 6);
            var triangles = new List<int>(segments * 6);
            for (var i = 0; i < segments; i++)
            {
                Quad(Polar(i, segments, 0.5f), Polar(i, segments, inner), Polar(i + 1, segments, inner), Polar(i + 1, segments, 0.5f),
                    vertices, triangles);
            }

            return Store(key, vertices, triangles);
        }

        /// <summary>Flat chevron pointing to +Z, unit size, lying at y = 0 (route arrows).</summary>
        public static Mesh Chevron()
        {
            const string key = "chevron";
            if (s_cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var vertices = new List<Vector3>(12);
            var triangles = new List<int>(12);
            var tip = new Vector3(0f, 0f, 0.5f);
            var notch = new Vector3(0f, 0f, 0.05f);
            var leftOuter = new Vector3(-0.5f, 0f, -0.2f);
            var leftInner = new Vector3(-0.5f, 0f, -0.5f);
            var rightOuter = new Vector3(0.5f, 0f, -0.2f);
            var rightInner = new Vector3(0.5f, 0f, -0.5f);
            Quad(leftInner, leftOuter, tip, notch, vertices, triangles);
            Quad(notch, tip, rightOuter, rightInner, vertices, triangles);
            return Store(key, vertices, triangles);
        }

        private static Vector3 Polar(int index, int segments, float radius)
        {
            var angle = index / (float)segments * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }

        // Rectangle with the four corners cut at 45 degrees, counter-clockwise seen from above.
        private static Vector3[] Outline(float width, float depth, float corner, float y)
        {
            var hx = width * 0.5f;
            var hz = depth * 0.5f;
            var c = Mathf.Min(corner, Mathf.Min(hx, hz) * 0.9f);
            return new[]
            {
                new Vector3(hx - c, y, -hz), new Vector3(hx, y, -hz + c),
                new Vector3(hx, y, hz - c), new Vector3(hx - c, y, hz),
                new Vector3(-hx + c, y, hz), new Vector3(-hx, y, hz - c),
                new Vector3(-hx, y, -hz + c), new Vector3(-hx + c, y, -hz)
            };
        }

        private static void Band(Vector3[] lower, Vector3[] upper, List<Vector3> vertices, List<int> triangles)
        {
            for (var i = 0; i < lower.Length; i++)
            {
                var j = (i + 1) % lower.Length;
                Quad(lower[i], upper[i], upper[j], lower[j], vertices, triangles);
            }
        }

        private static void Cap(Vector3[] ring, bool facingDown, List<Vector3> vertices, List<int> triangles)
        {
            for (var i = 1; i < ring.Length - 1; i++)
            {
                if (facingDown) Triangle(ring[0], ring[i], ring[i + 1], vertices, triangles);
                else Triangle(ring[0], ring[i + 1], ring[i], vertices, triangles);
            }
        }

        private static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, List<Vector3> vertices, List<int> triangles)
        {
            Triangle(a, b, c, vertices, triangles);
            Triangle(a, c, d, vertices, triangles);
        }

        // Separate vertices per triangle: flat shading like the Blender miniatures.
        private static void Triangle(Vector3 a, Vector3 b, Vector3 c, List<Vector3> vertices, List<int> triangles)
        {
            var start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
        }

        private static Mesh Store(string key, List<Vector3> vertices, List<int> triangles)
        {
            var mesh = new Mesh { name = "Ui_" + key };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            // Cached for the app lifetime: a bounded set of sizes reused by every scene load.
            s_cache[key] = mesh;
            return mesh;
        }
    }
}
