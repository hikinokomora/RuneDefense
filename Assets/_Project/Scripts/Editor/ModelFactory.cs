using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.Editor
{
    /// <summary>
    /// Builds readable low-poly stand-ins out of Unity primitives (no imported art needed).
    /// Each model is a small hierarchy of parts with distinct silhouettes and colours so the
    /// player can tell unit and enemy types apart at 50-70 cm distance.
    /// Editor-only: used by <see cref="ContentGenerator"/> when saving prefabs.
    /// </summary>
    public static class ModelFactory
    {
        private static Material _wood;
        private static Material _metal;
        private static Material _cloth;

        public static void SetCommonMaterials(Material wood, Material metal, Material cloth)
        {
            _wood = wood;
            _metal = metal;
            _cloth = cloth;
        }

        public enum EnemyKind
        {
            Goblin,
            Orc,
            Wraith,
            Troll
        }

        public enum UnitKind
        {
            Archer,
            FrostSpirit,
            FireTotem,
            StoneGolem
        }

        // ---------------------------------------------------------------- enemies

        public static GameObject CreateEnemy(EnemyKind kind, Material body, Material accent)
        {
            var root = new GameObject(kind.ToString());
            switch (kind)
            {
                case EnemyKind.Goblin:
                    BuildGoblin(root, body, accent);
                    break;
                case EnemyKind.Orc:
                    BuildOrc(root, body, accent);
                    break;
                case EnemyKind.Wraith:
                    BuildWraith(root, body, accent);
                    break;
                case EnemyKind.Troll:
                    BuildTroll(root, body, accent);
                    break;
            }

            return root;
        }

        private static void BuildGoblin(GameObject root, Material body, Material accent)
        {
            Part(root, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.018f, 0f),
                new Vector3(0.022f, 0.026f, 0.022f), body);
            Part(root, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.043f, 0.002f),
                new Vector3(0.024f, 0.024f, 0.024f), body);
            Part(root, PrimitiveType.Capsule, "EarL", new Vector3(-0.013f, 0.046f, 0f),
                new Vector3(0.005f, 0.012f, 0.005f), Quaternion.Euler(0f, 0f, 35f), body);
            Part(root, PrimitiveType.Capsule, "EarR", new Vector3(0.013f, 0.046f, 0f),
                new Vector3(0.005f, 0.012f, 0.005f), Quaternion.Euler(0f, 0f, -35f), body);
            Part(root, PrimitiveType.Cube, "Blade", new Vector3(0.016f, 0.026f, 0.006f),
                new Vector3(0.003f, 0.018f, 0.0015f), Quaternion.Euler(20f, 0f, -15f), _metal);
            Part(root, PrimitiveType.Cube, "Eyes", new Vector3(0f, 0.045f, 0.011f),
                new Vector3(0.014f, 0.003f, 0.002f), accent);
        }

        private static void BuildOrc(GameObject root, Material body, Material accent)
        {
            Part(root, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.026f, 0f),
                new Vector3(0.032f, 0.036f, 0.032f), body);
            Part(root, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.06f, 0.003f),
                new Vector3(0.03f, 0.03f, 0.03f), body);
            Part(root, PrimitiveType.Cube, "Jaw", new Vector3(0f, 0.055f, 0.014f),
                new Vector3(0.02f, 0.012f, 0.012f), accent);
            Part(root, PrimitiveType.Cube, "Shield", new Vector3(-0.022f, 0.03f, 0.004f),
                new Vector3(0.004f, 0.03f, 0.022f), _wood);
            Part(root, PrimitiveType.Cube, "Axe", new Vector3(0.024f, 0.036f, 0f),
                new Vector3(0.004f, 0.03f, 0.004f), _metal);
            Part(root, PrimitiveType.Cube, "AxeHead", new Vector3(0.03f, 0.046f, 0f),
                new Vector3(0.006f, 0.012f, 0.012f), _metal);
        }

        private static void BuildWraith(GameObject root, Material body, Material accent)
        {
            Part(root, PrimitiveType.Cube, "Robe", new Vector3(0f, 0.028f, 0f),
                new Vector3(0.03f, 0.032f, 0.026f), Quaternion.Euler(45f, 0f, 0f), body);
            Part(root, PrimitiveType.Sphere, "Hood", new Vector3(0f, 0.05f, 0.002f),
                new Vector3(0.024f, 0.026f, 0.024f), body);
            Part(root, PrimitiveType.Sphere, "Glow", new Vector3(0f, 0.062f, 0.008f),
                new Vector3(0.012f, 0.01f, 0.008f), accent);
            Part(root, PrimitiveType.Cube, "Tail", new Vector3(0f, 0.008f, 0f),
                new Vector3(0.018f, 0.014f, 0.014f), Quaternion.Euler(45f, 0f, 0f), body);
        }

        private static void BuildTroll(GameObject root, Material body, Material accent)
        {
            Part(root, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.04f, 0f),
                new Vector3(0.046f, 0.05f, 0.046f), body);
            Part(root, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.085f, 0.004f),
                new Vector3(0.038f, 0.036f, 0.038f), body);
            Part(root, PrimitiveType.Cube, "Hump", new Vector3(0f, 0.062f, -0.02f),
                new Vector3(0.04f, 0.03f, 0.03f), accent);
            Part(root, PrimitiveType.Cube, "Club", new Vector3(0.034f, 0.05f, 0.008f),
                new Vector3(0.008f, 0.055f, 0.008f), _wood);
            Part(root, PrimitiveType.Cube, "ClubTop", new Vector3(0.034f, 0.075f, 0.008f),
                new Vector3(0.018f, 0.018f, 0.018f), _wood);
        }

        // ------------------------------------------------------------------ units

        public static GameObject CreateUnit(UnitKind kind, Material body, Material accent)
        {
            var root = new GameObject(kind.ToString());
            switch (kind)
            {
                case UnitKind.Archer:
                    BuildArcher(root, body, accent);
                    break;
                case UnitKind.FrostSpirit:
                    BuildFrost(root, body, accent);
                    break;
                case UnitKind.FireTotem:
                    BuildFire(root, body, accent);
                    break;
                case UnitKind.StoneGolem:
                    BuildGolem(root, body, accent);
                    break;
            }

            return root;
        }

        private static void BuildArcher(GameObject root, Material body, Material accent)
        {
            Part(root, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.018f, 0f),
                new Vector3(0.018f, 0.022f, 0.018f), body);
            Part(root, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.038f, 0f),
                new Vector3(0.017f, 0.017f, 0.017f), accent);
            Cone(root, "Hood", new Vector3(0f, 0.043f, -0.003f),
                new Vector3(0.02f, 0.012f, 0.02f), body);
            Part(root, PrimitiveType.Cube, "Bow", new Vector3(0.016f, 0.026f, 0.006f),
                new Vector3(0.002f, 0.042f, 0.002f), Quaternion.Euler(0f, 0f, 10f), _wood);
            Part(root, PrimitiveType.Cube, "BowTipA", new Vector3(0.021f, 0.042f, 0.008f),
                new Vector3(0.002f, 0.012f, 0.002f), Quaternion.Euler(0f, 0f, 45f), _wood);
            Part(root, PrimitiveType.Cube, "BowTipB", new Vector3(0.021f, 0.011f, 0.008f),
                new Vector3(0.002f, 0.012f, 0.002f), Quaternion.Euler(0f, 0f, -45f), _wood);
        }

        private static void BuildFrost(GameObject root, Material body, Material accent)
        {
            Cone(root, "Base", new Vector3(0f, 0.022f, 0f),
                new Vector3(0.032f, 0.03f, 0.032f), body);
            Part(root, PrimitiveType.Sphere, "Core", new Vector3(0f, 0.042f, 0f),
                new Vector3(0.016f, 0.016f, 0.016f), accent);
            for (var i = 0; i < 3; i++)
            {
                var angle = i * 120f;
                Part(root, PrimitiveType.Capsule, $"Spike{i}", new Vector3(0f, 0.05f, 0f),
                    new Vector3(0.004f, 0.016f, 0.004f), Quaternion.Euler(angle, 0f, 20f), accent);
            }
        }

        private static void BuildFire(GameObject root, Material body, Material accent)
        {
            Part(root, PrimitiveType.Cylinder, "Column", new Vector3(0f, 0.022f, 0f),
                new Vector3(0.026f, 0.022f, 0.026f), _wood);
            Part(root, PrimitiveType.Cylinder, "Bowl", new Vector3(0f, 0.046f, 0f),
                new Vector3(0.034f, 0.008f, 0.034f), body);
            Cone(root, "Flame", new Vector3(0f, 0.062f, 0f),
                new Vector3(0.024f, 0.026f, 0.024f), accent);
        }

        private static void BuildGolem(GameObject root, Material body, Material accent)
        {
            Part(root, PrimitiveType.Cube, "Torso", new Vector3(0f, 0.026f, 0f),
                new Vector3(0.038f, 0.038f, 0.028f), body);
            Part(root, PrimitiveType.Cube, "Head", new Vector3(0f, 0.052f, 0.002f),
                new Vector3(0.022f, 0.018f, 0.02f), body);
            Part(root, PrimitiveType.Cube, "ArmL", new Vector3(-0.026f, 0.024f, 0f),
                new Vector3(0.014f, 0.032f, 0.016f), body);
            Part(root, PrimitiveType.Cube, "ArmR", new Vector3(0.026f, 0.024f, 0f),
                new Vector3(0.014f, 0.032f, 0.016f), body);
            Part(root, PrimitiveType.Cube, "FistL", new Vector3(-0.028f, 0.006f, 0.004f),
                new Vector3(0.02f, 0.016f, 0.02f), accent);
            Part(root, PrimitiveType.Cube, "FistR", new Vector3(0.028f, 0.006f, 0.004f),
                new Vector3(0.02f, 0.016f, 0.02f), accent);
            Part(root, PrimitiveType.Cube, "Rune", new Vector3(0f, 0.03f, 0.015f),
                new Vector3(0.012f, 0.012f, 0.002f), accent);
        }

        // --------------------------------------------------------------- crystal

        /// <summary>Faceted crystal: octahedron body on a small stone base.</summary>
        public static GameObject CreateCrystal(Material crystal, Material stone)
        {
            var root = new GameObject("Crystal");
            Gem(root, "Gem", new Vector3(0f, 0.062f, 0f), new Vector3(0.042f, 0.11f, 0.042f), crystal);
            Gem(root, "GemSmall", new Vector3(0.018f, 0.03f, -0.012f), new Vector3(0.014f, 0.036f, 0.014f), crystal);
            Gem(root, "GemSmall2", new Vector3(-0.015f, 0.026f, 0.014f), new Vector3(0.012f, 0.03f, 0.012f), crystal);
            var basePlate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            basePlate.name = "Base";
            Object.DestroyImmediate(basePlate.GetComponent<Collider>());
            basePlate.transform.SetParent(root.transform, false);
            basePlate.transform.localPosition = new Vector3(0f, 0.004f, 0f);
            basePlate.transform.localScale = new Vector3(0.05f, 0.004f, 0.05f);
            basePlate.GetComponent<MeshRenderer>().sharedMaterial = stone;
            return root;
        }

        private static Mesh _gemMesh;

        private static GameObject Gem(GameObject parent, string name, Vector3 localPosition,
            Vector3 localScale, Material material)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = GetGemMesh();

            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var transform = go.transform;
            transform.SetParent(parent.transform, false);
            transform.localPosition = localPosition;
            transform.localScale = localScale;
            return go;
        }

        /// <summary>Octahedron: apex at +0.5, bottom at -0.5, waist radius 0.25.</summary>
        private static Mesh GetGemMesh()
        {
            if (_gemMesh != null) return _gemMesh;

            var vertices = new[]
            {
                new Vector3(0f, 0.5f, 0f),
                new Vector3(0.25f, 0f, 0f),
                new Vector3(0f, 0f, 0.25f),
                new Vector3(-0.25f, 0f, 0f),
                new Vector3(0f, 0f, -0.25f),
                new Vector3(0f, -0.5f, 0f)
            };

            var triangles = new[]
            {
                0, 2, 1,
                0, 3, 2,
                0, 4, 3,
                0, 1, 4,
                5, 1, 2,
                5, 2, 3,
                5, 3, 4,
                5, 4, 1
            };

            var mesh = new Mesh { name = "Gem" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _gemMesh = mesh;
            return mesh;
        }

        // ----------------------------------------------------------------- helpers

        private static Mesh _coneMesh;

        /// <summary>Cone primitive (Unity has none): apex on +Y, base radius 0.5, height 1.</summary>
        private static GameObject Cone(GameObject parent, string name, Vector3 localPosition,
            Vector3 localScale, Material material)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = GetConeMesh();

            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var transform = go.transform;
            transform.SetParent(parent.transform, false);
            transform.localPosition = localPosition;
            transform.localScale = localScale;
            return go;
        }

        private static Mesh GetConeMesh()
        {
            if (_coneMesh != null) return _coneMesh;

            const int segments = 12;
            var vertices = new Vector3[segments + 2];
            vertices[0] = new Vector3(0f, 1f, 0f);

            for (var i = 0; i < segments; i++)
            {
                var angle = i / (float)segments * Mathf.PI * 2f;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * 0.5f, 0f, Mathf.Sin(angle) * 0.5f);
            }
            vertices[segments + 1] = Vector3.zero;

            var triangles = new int[segments * 6];
            var index = 0;
            for (var i = 0; i < segments; i++)
            {
                var current = i + 1;
                var next = (i + 1) % segments + 1;

                // Side face.
                triangles[index++] = 0;
                triangles[index++] = next;
                triangles[index++] = current;

                // Bottom cap.
                triangles[index++] = segments + 1;
                triangles[index++] = current;
                triangles[index++] = next;
            }

            var mesh = new Mesh { name = "Cone" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _coneMesh = mesh;
            return mesh;
        }

        private static GameObject Part(GameObject parent, PrimitiveType type, string name,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            return Part(parent, type, name, localPosition, localScale, Quaternion.identity, material);
        }

        private static GameObject Part(GameObject parent, PrimitiveType type, string name,
            Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var collider = go.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);

            var transform = go.transform;
            transform.SetParent(parent.transform, false);
            transform.localPosition = localPosition;
            transform.localRotation = localRotation;
            transform.localScale = localScale;

            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }
    }
}
