using System.Collections.Generic;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using RuneDefense.Runtime;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Presentation
{
    /// <summary>
    /// Medieval diorama of the board, built at runtime from low-poly chamfered pieces: an earthen plate on
    /// the real table, grass tiles, a cobbled road, a low crenellated wall with corner towers and torches,
    /// a stone dais under the crystal. Pieces of one material are merged into one mesh, so the whole board
    /// is a handful of draw calls. Per-cell highlight plates sit on top for placement preview and hints.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] private Color validColor = new Color(0.30f, 1f, 0.62f, 1f);
        [SerializeField] private Color invalidColor = new Color(1f, 0.30f, 0.30f, 1f);
        [SerializeField] private Color guideColor = new Color(0.95f, 0.8f, 0.4f, 1f);
        [SerializeField] private float borderWidth = 0.035f;
        [SerializeField] private GameObject portalPrefab;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        // Tiles end at y = 0, the surface units and enemies stand on.
        private const float TileTop = 0f;
        private const float TileHeight = 0.004f;

        private readonly List<Renderer> _cellRenderers = new List<Renderer>(64);
        private readonly List<Vector2Int> _highlighted = new List<Vector2Int>(64);
        private readonly List<Vector2Int> _guide = new List<Vector2Int>(64);
        private readonly Dictionary<Vector2Int, int> _cellIndex = new Dictionary<Vector2Int, int>(64);
        private readonly List<Renderer> _flames = new List<Renderer>(4);
        private readonly List<Renderer> _torchLights = new List<Renderer>(4);
        private readonly List<Renderer> _portalLights = new List<Renderer>(4);
        private static readonly Color PortalGlow = new Color(0.6f, 0.3f, 1f);
        private float _torchLevel = 1f;
        private float _torchTarget = 1f;

        private BoardGrid _grid;
        private Transform _visualRoot;
        private MaterialPropertyBlock _previewBlock;
        private MaterialPropertyBlock _flameBlock;
        private Color _flameColor;
        private float _cellSize;

        public float BoardSizeMeters { get; private set; }
        public float ThicknessMeters { get; private set; } = 0.03f;

        private sealed class Batch
        {
            public readonly List<CombineInstance> Parts = new List<CombineInstance>(64);
            public Material Material;
        }

        /// <summary>Builds the diorama for the level. Safe to call once.</summary>
        public void Build(LevelConfig level, BoardGrid grid)
        {
            _grid = grid;
            _cellSize = level.cellSizeMeters;
            BoardSizeMeters = level.gridSize * _cellSize;
            ThicknessMeters = 0.03f;

            ClearOldVisuals();
            _visualRoot = new GameObject("Geometry").transform;
            _visualRoot.SetParent(transform, false);

            var theme = level.theme ?? new BoardTheme();
            var random = new System.Random(level.name.GetHashCode());
            var earth = NewBatch("Board_Earth", theme.earth, 0f, 0.1f);
            var grassA = NewBatch("Board_Grass_" + level.name, theme.ground, 0f, 0.1f);
            var grassB = NewBatch("Board_GrassAlt_" + level.name, theme.groundAlt, 0f, 0.1f);
            var roadA = NewBatch("Board_Road_" + level.name, theme.road, 0f, 0.15f);
            var roadB = NewBatch("Board_RoadAlt_" + level.name, theme.roadAlt, 0f, 0.15f);
            var wall = NewBatch("Board_Wall_" + level.name, theme.wall, 0f, 0.1f);
            var wallTop = NewBatch("Board_WallTop_" + level.name, theme.wallTop, 0f, 0.1f);

            var half = BoardSizeMeters * 0.5f;
            var outer = BoardSizeMeters + borderWidth * 2f;

            // Earthen plate: its bottom lies on the real table.
            Add(earth, UiMesh.Slab(outer, outer, ThicknessMeters - TileHeight, 0.03f, 0.004f, false),
                new Vector3(0f, -ThicknessMeters, 0f), 0f);

            var decor = NewBatch("Decor_" + level.name, theme.decor, 0f, 0.15f);
            var decorAlt = NewBatch("DecorAlt_" + level.name, theme.decorAlt, 0f, 0.15f);
            var accent = NewBatch("DecorAccent_" + level.name, theme.accent, 1.8f, 0.5f);

            BuildTableShadow(outer);
            BuildCells(level, random, grassA, grassB, roadA, roadB);
            BuildTileDetails(level, theme.biome, random, decor, decorAlt, accent);
            BuildWalls(random, half, wall, wallTop);
            BuildDais(level, wall, wallTop);

            Bake(earth, "Earth", 0);
            Bake(grassA, "Grass", 1);
            Bake(grassB, "GrassAlt", 1);
            Bake(roadA, "Road", 2);
            Bake(roadB, "RoadAlt", 2);
            Bake(wall, "Wall", 3);
            Bake(wallTop, "WallTop", 4);

            BuildTorches(half, theme.flame);
            BuildPortals(level);
            BuildBiome(theme, random, decor, decorAlt, accent);
            BuildWeather(level, theme);
            _introAge = 0f;
        }

        // Soft shadow of the diorama on the real table (darkens passthrough), so the board sits on the table
        // instead of floating over it. No mat or frame: the real table stays visible around the board.
        private void BuildTableShadow(float outer)
        {
            var size = outer + 0.09f;
            var shadow = ShadowFx.Create(_visualRoot, "TableShadow", new Vector3(0f, -ThicknessMeters + 0.0004f, 0f),
                new Vector2(size, size), new Vector2(outer / size, outer / size), 0.6f);
            shadow.name = "TableShadow";
        }

        // Small things on the build tiles so the ground reads as a place: tufts and flowers, embers in
        // cracks, frost crystals, rune shards.
        private void BuildTileDetails(LevelConfig level, BoardBiome biome, System.Random random, Batch main, Batch alt, Batch accent)
        {
            var gem = UiMesh.Gem();
            for (var x = 0; x < level.gridSize; x++)
            for (var z = 0; z < level.gridSize; z++)
            {
                var cellPos = new Vector2Int(x, z);
                if (!_grid.TryGetCell(cellPos, out var cell) || cell.state != CellState.Free) continue;
                if (random.NextDouble() > 0.45) continue;
                var local = transform.InverseTransformPoint(_grid.CellToWorld(cellPos));
                local.y = 0.0005f;
                var corner = local + new Vector3((random.NextDouble() < 0.5 ? -1f : 1f) * _cellSize * 0.33f, 0f,
                    (random.NextDouble() < 0.5 ? -1f : 1f) * _cellSize * 0.33f);
                var yaw = (float)random.NextDouble() * 360f;
                switch (biome)
                {
                    case BoardBiome.Forest:
                        Add(main, gem, corner, Quaternion.Euler(0f, yaw, 0f), new Vector3(0.008f, 0.006f, 0.008f));
                        if (random.NextDouble() < 0.5)
                            Add(accent, gem, corner + new Vector3(0.004f, 0.003f, 0.002f), Quaternion.identity, Vector3.one * 0.0025f);
                        break;
                    case BoardBiome.Ash:
                        Add(accent, UiMesh.Slab(_cellSize * 0.35f, 0.0015f, 0.0006f, 0.0005f, 0.0002f, false), corner, yaw);
                        break;
                    case BoardBiome.Ice:
                        Add(alt, gem, corner, Quaternion.Euler(0f, yaw, 0f), new Vector3(0.01f, 0.004f, 0.009f));
                        Add(main, gem, corner + new Vector3(0.002f, 0.002f, 0f), Quaternion.Euler(10f, yaw, 0f), new Vector3(0.003f, 0.009f, 0.003f));
                        break;
                    default:
                        Add(accent, gem, corner + Vector3.up * 0.002f, Quaternion.Euler(15f, yaw, 0f), new Vector3(0.0028f, 0.008f, 0.0028f));
                        break;
                }
            }
        }

        // Board assembly when a session starts: layers rise from the table one after another.
        private readonly List<Transform> _intro = new List<Transform>(32);
        private readonly List<int> _introOrder = new List<int>(32);
        private float _introAge = 10f;
        private const float IntroStep = 0.14f;
        private const float IntroPiece = 0.35f;

        private void UpdateIntro()
        {
            if (_introAge > 2f) return;
            _introAge += Time.deltaTime;
            for (var i = 0; i < _intro.Count; i++)
            {
                if (_intro[i] == null) continue;
                var t = Mathf.Clamp01((_introAge - _introOrder[i] * IntroStep) / IntroPiece);
                // Overshoot a little, like a piece set down firmly.
                var k = 1f - Mathf.Pow(1f - t, 3f) + Mathf.Sin(t * Mathf.PI) * 0.08f;
                _intro[i].localPosition = new Vector3(0f, (k - 1f) * 0.05f, 0f);
                _intro[i].localScale = new Vector3(1f, Mathf.Max(0.001f, Mathf.Min(1f, k)), 1f);
            }
        }

        /// <summary>Torches fade out (defeat) or back in; light pools follow.</summary>
        public void SetTorchesLit(bool lit) => _torchTarget = lit ? 1f : 0f;

        // Props stand on the real table outside the walls, away from the player's side (+Z) and the side
        // tablets: along the left and right edges of the far half and around the two far corners.
        private void BuildBiome(BoardTheme theme, System.Random random, Batch main, Batch alt, Batch accent)
        {
            var table = -ThicknessMeters;

            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i < 4; i++)
                {
                    var spot = new Vector3(side * (0.37f + Jitter(random, 0.03f)), table, -0.03f - i * 0.085f + Jitter(random, 0.02f));
                    Prop(theme.biome, spot, random, main, alt, accent, i % 2 == 0);
                }

                for (var i = 0; i < 3; i++)
                {
                    var spot = new Vector3(side * (0.31f + i * 0.045f + Jitter(random, 0.01f)), table, -0.37f - (i % 2) * 0.05f + Jitter(random, 0.015f));
                    Prop(theme.biome, spot, random, main, alt, accent, i != 1);
                }
            }

            Bake(main, "Decor", 5);
            Bake(alt, "DecorAlt", 5);
            Bake(accent, "DecorAccent", 5);
        }

        private static void Prop(BoardBiome biome, Vector3 at, System.Random random, Batch main, Batch alt, Batch accent, bool big)
        {
            var yaw = (float)random.NextDouble() * 360f;
            var size = big ? 1f : 0.7f;
            var gem = UiMesh.Gem();
            switch (biome)
            {
                case BoardBiome.Forest:
                    if (big)
                    {
                        // Pine: trunk and three stacked crowns.
                        Add(alt, UiMesh.Slab(0.008f, 0.008f, 0.016f, 0.002f, 0.001f, false), at, yaw);
                        Add(main, gem, at + Vector3.up * 0.026f, Quaternion.Euler(0f, yaw, 0f), new Vector3(0.036f, 0.042f, 0.036f));
                        Add(main, gem, at + Vector3.up * 0.042f, Quaternion.Euler(0f, yaw + 30f, 0f), new Vector3(0.027f, 0.034f, 0.027f));
                        Add(main, gem, at + Vector3.up * 0.056f, Quaternion.Euler(0f, yaw + 60f, 0f), new Vector3(0.017f, 0.024f, 0.017f));
                    }
                    else
                    {
                        Add(main, gem, at + Vector3.up * 0.004f, Quaternion.Euler(0f, yaw, 0f), new Vector3(0.026f, 0.016f, 0.024f));
                        Add(accent, gem, at + new Vector3(0.008f, 0.012f, 0.004f), Quaternion.identity, Vector3.one * 0.004f);
                    }
                    break;
                case BoardBiome.Ash:
                    Add(main, gem, at + Vector3.up * 0.006f * size, Quaternion.Euler(Jitter(random, 18f), yaw, Jitter(random, 18f)),
                        new Vector3(0.032f, 0.028f, 0.024f) * size);
                    // Glowing lava crack beside the rock.
                    Add(accent, UiMesh.Slab(0.045f * size, 0.0025f, 0.0012f, 0.0008f, 0.0004f, false), at + new Vector3(0.012f, 0.0002f, 0.01f), yaw + 40f);
                    if (big)
                    {
                        // Dead tree: bare trunk with one crooked branch.
                        var tree = at + new Vector3(-0.016f, 0f, -0.01f);
                        Add(alt, UiMesh.Slab(0.004f, 0.004f, 0.04f, 0.001f, 0.0005f, false), tree, yaw);
                        Add(alt, UiMesh.Slab(0.003f, 0.003f, 0.018f, 0.001f, 0.0005f, false), tree + Vector3.up * 0.026f,
                            Quaternion.Euler(0f, yaw, 50f), Vector3.one);
                    }
                    break;
                case BoardBiome.Ice:
                    for (var k = 0; k < (big ? 3 : 2); k++)
                    {
                        var offset = new Vector3(Jitter(random, 0.012f), 0f, Jitter(random, 0.012f));
                        var height = (0.035f + (float)random.NextDouble() * 0.025f) * size;
                        Add(main, gem, at + offset + Vector3.up * height * 0.25f, Quaternion.Euler(Jitter(random, 14f), yaw, Jitter(random, 14f)),
                            new Vector3(0.012f, height, 0.012f));
                    }

                    Add(alt, gem, at + Vector3.up * 0.002f, Quaternion.Euler(0f, yaw, 0f), new Vector3(0.034f, 0.01f, 0.03f) * size);
                    Add(accent, gem, at + new Vector3(0.006f, 0.01f, -0.006f), Quaternion.identity, Vector3.one * 0.003f);
                    break;
                default:
                    if (big)
                    {
                        // Standing stone with a rune crystal growing at its foot.
                        Add(main, UiMesh.Slab(0.016f, 0.01f, 0.048f, 0.003f, 0.0015f, false), at, yaw);
                    }

                    for (var k = 0; k < 3; k++)
                    {
                        var offset = new Vector3(0.012f + Jitter(random, 0.008f), 0f, Jitter(random, 0.01f));
                        var height = (0.022f + (float)random.NextDouble() * 0.016f) * size;
                        Add(accent, gem, at + offset + Vector3.up * height * 0.25f, Quaternion.Euler(Jitter(random, 20f), yaw, Jitter(random, 20f)),
                            new Vector3(0.008f, height, 0.008f));
                    }
                    break;
            }
        }

        // Light weather inside the walls: one or two mesh particle systems of low-poly gems.
        private void BuildWeather(LevelConfig level, BoardTheme theme)
        {
            var span = BoardSizeMeters + borderWidth * 2f;
            switch (theme.biome)
            {
                case BoardBiome.Forest:
                    Weather("Fireflies", WorldUi.Shared("Weather_Fireflies_" + level.name, theme.accent, 2.5f, 0.3f),
                        new Vector3(span, 0.06f, span), 0.05f, 6f, 3f, 0.0032f, 0f, 0.02f, true);
                    break;
                case BoardBiome.Ash:
                    Weather("Ash", WorldUi.Shared("Weather_Ash_" + level.name, theme.weather, 0f, 0.1f),
                        new Vector3(span, 0.01f, span), 0.3f, 10f, 4f, 0.0034f, -0.028f, 0.01f, false);
                    Weather("Embers", WorldUi.Shared("Weather_Embers_" + level.name, theme.accent, 3f, 0.3f),
                        new Vector3(span, 0.01f, span), 0.005f, 5f, 2.5f, 0.0024f, 0.03f, 0.015f, true);
                    break;
                case BoardBiome.Ice:
                    Weather("Snow", WorldUi.Shared("Weather_Snow_" + level.name, theme.weather, 0.4f, 0.4f),
                        new Vector3(span, 0.01f, span), 0.32f, 10f, 6f, 0.0038f, -0.032f, 0.012f, false);
                    break;
                default:
                    Weather("Motes", WorldUi.Shared("Weather_Motes_" + level.name, theme.accent, 2.5f, 0.3f),
                        new Vector3(span, 0.01f, span), 0.005f, 7f, 3f, 0.003f, 0.02f, 0.012f, true);
                    break;
            }
        }

        private void Weather(string name, Material material, Vector3 box, float height, float lifetime, float rate, float size,
            float verticalSpeed, float noise, bool blink)
        {
            var go = new GameObject("Weather_" + name);
            go.transform.SetParent(_visualRoot, false);
            go.transform.localPosition = Vector3.up * height;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.2f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = Mathf.CeilToInt(lifetime * rate * 1.3f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = system.emission;
            emission.rateOverTime = rate;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;

            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(0f);
            velocity.y = new ParticleSystem.MinMaxCurve(verticalSpeed);
            velocity.z = new ParticleSystem.MinMaxCurve(0f);

            var turbulence = system.noise;
            turbulence.enabled = true;
            turbulence.strength = noise;
            turbulence.frequency = 0.6f;
            turbulence.scrollSpeed = 0.2f;

            var rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);

            // Fade in and out by size (the lit material has no alpha); fireflies pulse.
            var sizeOverLife = system.sizeOverLifetime;
            sizeOverLife.enabled = true;
            var curve = blink
                ? new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(0.35f, 0.3f), new Keyframe(0.55f, 1f),
                    new Keyframe(0.75f, 0.4f), new Keyframe(1f, 0f))
                : new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.1f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = UiMesh.Gem();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.alignment = ParticleSystemRenderSpace.Local;
            system.Play();
        }

        private void BuildCells(LevelConfig level, System.Random random, Batch grassA, Batch grassB, Batch roadA, Batch roadB)
        {
            var overlayRoot = new GameObject("Highlights").transform;
            overlayRoot.SetParent(_visualRoot, false);
            var overlayMesh = UiMesh.Slab(_cellSize * 0.9f, _cellSize * 0.9f, 0.0012f, _cellSize * 0.12f, 0.0005f, false);
            var overlayMaterial = WorldUi.Shared("Board_Highlight", Color.white, 0.6f, 0.3f);

            for (var x = 0; x < level.gridSize; x++)
            for (var z = 0; z < level.gridSize; z++)
            {
                var cellPos = new Vector2Int(x, z);
                var local = transform.InverseTransformPoint(_grid.CellToWorld(cellPos));
                local.y = 0f;
                var isPath = _grid.TryGetCell(cellPos, out var cell) && cell.state == CellState.Path;

                if (isPath)
                {
                    // Two cobbles per cell, slightly turned and varied in height.
                    for (var i = 0; i < 2; i++)
                    {
                        var offset = new Vector3((i == 0 ? -1f : 1f) * _cellSize * 0.22f, 0f, Jitter(random, _cellSize * 0.08f));
                        var size = _cellSize * (0.42f + (float)random.NextDouble() * 0.06f);
                        var height = TileHeight - 0.001f + Jitter(random, 0.0007f);
                        Add((x + z + i) % 2 == 0 ? roadA : roadB, UiMesh.Slab(size, _cellSize * 0.86f, height, size * 0.22f, 0.0015f, false),
                            local + offset + Vector3.up * (TileTop - TileHeight), Jitter(random, 6f));
                    }
                }
                else
                {
                    var height = TileHeight + Jitter(random, 0.0008f);
                    Add((x + z) % 2 == 0 ? grassA : grassB, UiMesh.Slab(_cellSize * 0.92f, _cellSize * 0.92f, height, _cellSize * 0.14f, 0.0025f, false),
                        local + Vector3.up * (TileTop - TileHeight), Jitter(random, 2f));
                }

                var overlay = new GameObject($"Cell_{x}_{z}");
                overlay.transform.SetParent(overlayRoot, false);
                overlay.transform.localPosition = local + Vector3.up * 0.0006f;
                overlay.AddComponent<MeshFilter>().sharedMesh = overlayMesh;
                var renderer = overlay.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = overlayMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                overlay.SetActive(false);

                _cellIndex[cellPos] = _cellRenderers.Count;
                _cellRenderers.Add(renderer);
            }
        }

        // Low crenellated wall on the border, blocks of slightly different length and height.
        private void BuildWalls(System.Random random, float half, Batch wall, Batch wallTop)
        {
            var offset = half + borderWidth * 0.5f;
            var length = BoardSizeMeters + borderWidth * 2f - 0.07f;
            for (var side = 0; side < 4; side++)
            {
                var along = side < 2 ? Vector3.right : Vector3.forward;
                var normal = side == 0 ? Vector3.forward : side == 1 ? Vector3.back : side == 2 ? Vector3.right : Vector3.left;
                var yaw = side < 2 ? 0f : 90f;
                var start = -length * 0.5f;
                var index = 0;
                while (start < length * 0.5f - 0.01f)
                {
                    var block = Mathf.Min(0.05f + (float)random.NextDouble() * 0.025f, length * 0.5f - start);
                    var center = normal * offset + along * (start + block * 0.5f);
                    var height = 0.009f + (float)random.NextDouble() * 0.004f;
                    Add(wall, UiMesh.Slab(block - 0.003f, borderWidth * 0.8f, height, 0.004f, 0.0015f, false), center, yaw);
                    if (index % 2 == 0)
                        Add(wallTop, UiMesh.Slab(block * 0.45f, borderWidth * 0.7f, 0.006f, 0.003f, 0.0012f, false),
                            center + Vector3.up * height, yaw);
                    start += block;
                    index++;
                }
            }

            // Corner towers.
            for (var i = 0; i < 4; i++)
            {
                var corner = new Vector3(i % 2 == 0 ? offset : -offset, 0f, i < 2 ? offset : -offset);
                Add(wall, UiMesh.Slab(0.055f, 0.055f, 0.034f, 0.016f, 0.003f, false), corner, 0f);
                Add(wallTop, UiMesh.Slab(0.064f, 0.064f, 0.008f, 0.019f, 0.002f, false), corner + Vector3.up * 0.034f, 0f);
            }
        }

        private void BuildDais(LevelConfig level, Batch wall, Batch wallTop)
        {
            var center = transform.InverseTransformPoint(_grid.CellToWorld(level.CenterCell));
            center.y = 0f;
            Add(wall, UiMesh.Slab(_cellSize * 0.95f, _cellSize * 0.95f, 0.004f, _cellSize * 0.3f, 0.0015f, false), center, 22.5f);
            Add(wallTop, UiMesh.Slab(_cellSize * 0.7f, _cellSize * 0.7f, 0.0025f, _cellSize * 0.22f, 0.001f, false),
                center + Vector3.up * 0.004f, 0f);

            var ring = new GameObject("DaisRunes");
            ring.transform.SetParent(_visualRoot, false);
            ring.transform.localPosition = center + Vector3.up * 0.0068f;
            ring.AddComponent<MeshFilter>().sharedMesh = UiMesh.Frame(_cellSize * 0.62f, _cellSize * 0.62f, _cellSize * 0.18f, 0.0018f, 0f);
            var renderer = ring.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = WorldUi.Shared("UiGlow_" + ColorUtility.ToHtmlStringRGB(WorldUi.ManaGlow), WorldUi.ManaGlow, 0.9f, 0.6f);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void BuildTorches(float half, Color flame)
        {
            _flameColor = flame;
            _flameBlock = new MaterialPropertyBlock();
            var offset = half + borderWidth * 0.5f;
            var material = WorldUi.Shared("Board_Flame", flame, 2f, 0.3f);
            var wood = WorldUi.Shared("Shelf_Torch", new Color(0.3f, 0.2f, 0.12f), 0f, 0.1f);
            for (var i = 0; i < 4; i++)
            {
                var corner = new Vector3(i % 2 == 0 ? offset : -offset, 0.042f, i < 2 ? offset : -offset);
                var post = new GameObject("TorchPost");
                post.transform.SetParent(_visualRoot, false);
                post.transform.localPosition = corner;
                post.AddComponent<MeshFilter>().sharedMesh = UiMesh.Slab(0.008f, 0.008f, 0.014f, 0.002f, 0.001f, false);
                post.AddComponent<MeshRenderer>().sharedMaterial = wood;

                var fire = new GameObject("Flame");
                fire.transform.SetParent(_visualRoot, false);
                fire.transform.localPosition = corner + Vector3.up * 0.021f;
                fire.transform.localScale = new Vector3(0.016f, 0.026f, 0.016f);
                fire.AddComponent<MeshFilter>().sharedMesh = UiMesh.Gem();
                var renderer = fire.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _flames.Add(renderer);

                // Warm light pool on the ground around the tower (fake light, no realtime light).
                var pool = GlowFx.Create(_visualRoot, "TorchLight", new Vector3(corner.x, 0.0015f, corner.z), 0.2f, flame * 0.3f);
                _torchLights.Add(pool);
            }
        }

        private void Update()
        {
            UpdateIntro();
            if (_flames.Count == 0) return;
            var t = Time.time;
            _torchLevel = Mathf.MoveTowards(_torchLevel, _torchTarget, Time.deltaTime / 1.5f);
            for (var i = 0; i < _flames.Count; i++)
            {
                // Torches die one after another rather than all at once.
                var level = Mathf.Clamp01(_torchLevel * 1.6f - i * 0.2f);
                var flicker = (1.6f + 0.6f * Mathf.PerlinNoise(t * 6f + i * 3.1f, i)) * level;
                _flameBlock.SetColor(BaseColorId, _flameColor * Mathf.Max(0.15f, level));
                _flameBlock.SetColor(EmissionColorId, _flameColor * flicker);
                _flames[i].SetPropertyBlock(_flameBlock);
                var scale = (0.022f + 0.006f * Mathf.PerlinNoise(i, t * 5f)) * Mathf.Max(0.05f, level);
                _flames[i].transform.localScale = new Vector3(0.016f * Mathf.Max(0.3f, level), scale, 0.016f * Mathf.Max(0.3f, level));
                if (i < _torchLights.Count) GlowFx.SetColor(_torchLights[i], _flameColor * (0.17f * flicker));
            }

            for (var i = 0; i < _portalLights.Count; i++)
                GlowFx.SetColor(_portalLights[i], PortalGlow * (0.45f + 0.15f * Mathf.Sin(t * 2.2f + i * 1.7f)));
        }

        private void BuildPortals(LevelConfig level)
        {
            if (level.portalCells == null || portalPrefab == null) return;
            var root = new GameObject("Portals").transform;
            root.SetParent(_visualRoot, false);

            for (var i = 0; i < level.portalCells.Length; i++)
            {
                var local = transform.InverseTransformPoint(_grid.CellToWorld(level.portalCells[i]));
                local.y = 0f;
                var instance = Instantiate(portalPrefab, root);
                instance.transform.localPosition = local;

                // The arch faces along the first road segment, so enemies walk out of it.
                var direction = -local;
                var route = i < level.routes.Count ? level.routes[i] : null;
                if (route != null && route.waypoints != null && route.waypoints.Length > 1)
                {
                    var next = transform.InverseTransformPoint(_grid.CellToWorld(route.waypoints[1]));
                    direction = next - local;
                }

                direction.y = 0f;
                if (direction.sqrMagnitude > 0.0001f) instance.transform.localRotation = Quaternion.LookRotation(direction);
                _portalLights.Add(GlowFx.Create(root, "PortalLight", local + Vector3.up * 0.0015f, _cellSize * 1.6f, PortalGlow * 0.5f));
            }
        }

        /// <summary>Highlights a set of cells (valid or invalid placement), clearing previous ones.</summary>
        private readonly List<Vector2Int>[] _slots = { new List<Vector2Int>(1), new List<Vector2Int>(1) };
        private readonly bool[] _valid = new bool[2];

        public void SetPreview(IReadOnlyList<Vector2Int> cells, bool valid, int slot = 0)
        {
            var list = _slots[slot];
            if (cells != null && list.Count == 1 && cells.Count == 1 && list[0] == cells[0] && _valid[slot] == valid) return;
            list.Clear();
            _valid[slot] = valid;
            if (cells != null)
                for (var i = 0; i < cells.Count; i++) list.Add(cells[i]);
            RefreshHighlights();
        }

        public void ClearPreview(int slot = 0)
        {
            if (_slots[slot].Count == 0) return;
            _slots[slot].Clear();
            RefreshHighlights();
        }

        private void RefreshHighlights()
        {
            for (var i = 0; i < _highlighted.Count; i++)
                if (_cellIndex.TryGetValue(_highlighted[i], out var index)) ApplyRest(_highlighted[i], _cellRenderers[index]);
            _highlighted.Clear();
            for (var slot = 0; slot < _slots.Length; slot++)
                foreach (var cell in _slots[slot])
                {
                    if (!_cellIndex.TryGetValue(cell, out var id)) continue;
                    Paint(_cellRenderers[id], _valid[slot] ? validColor : invalidColor, .8f);
                    _highlighted.Add(cell);
                }
        }

        /// <summary>Soft tint on cells the tutorial points at; null clears it.</summary>
        public void SetGuide(IReadOnlyList<Vector2Int> cells)
        {
            var previous = new List<Vector2Int>(_guide);
            _guide.Clear();
            if (cells != null) for (var i = 0; i < cells.Count; i++) _guide.Add(cells[i]);
            for (var i = 0; i < previous.Count; i++)
                if (_cellIndex.TryGetValue(previous[i], out var index)) ApplyRest(previous[i], _cellRenderers[index]);
            for (var i = 0; i < _guide.Count; i++)
                if (_cellIndex.TryGetValue(_guide[i], out var index) && !_highlighted.Contains(_guide[i]))
                    ApplyRest(_guide[i], _cellRenderers[index]);
        }

        private void ApplyRest(Vector2Int cell, Renderer renderer)
        {
            if (_guide.Contains(cell)) Paint(renderer, guideColor, 0.45f);
            else renderer.gameObject.SetActive(false);
        }

        private void Paint(Renderer renderer, Color color, float emission)
        {
            if (_previewBlock == null) _previewBlock = new MaterialPropertyBlock();
            renderer.gameObject.SetActive(true);
            _previewBlock.Clear();
            _previewBlock.SetColor(BaseColorId, color);
            _previewBlock.SetColor(EmissionColorId, color * emission);
            renderer.SetPropertyBlock(_previewBlock);
        }

        private void ClearOldVisuals()
        {
            if (_visualRoot != null) ObjectUtility.Destroy(_visualRoot.gameObject);
            _cellRenderers.Clear();
            _cellIndex.Clear();
            _highlighted.Clear();
            _guide.Clear();
            _flames.Clear();
            _torchLights.Clear();
            _portalLights.Clear();
            _intro.Clear();
            _introOrder.Clear();
        }

        private static Batch NewBatch(string key, Color color, float emission, float smoothness)
        {
            return new Batch { Material = WorldUi.Shared(key, color, emission, smoothness) };
        }

        private static float Jitter(System.Random random, float amount) => ((float)random.NextDouble() * 2f - 1f) * amount;

        private static void Add(Batch batch, Mesh mesh, Vector3 local, float yaw) =>
            Add(batch, mesh, local, Quaternion.Euler(0f, yaw, 0f), Vector3.one);

        private static void Add(Batch batch, Mesh mesh, Vector3 local, Quaternion rotation, Vector3 scale)
        {
            batch.Parts.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(local, rotation, scale) });
        }

        private void Bake(Batch batch, string name, int introOrder)
        {
            if (batch.Parts.Count == 0) return;
            var mesh = new Mesh { name = "Board_" + name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(batch.Parts.ToArray(), true, true);
            mesh.RecalculateBounds();
            RuntimeResources.Track(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(_visualRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = batch.Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _intro.Add(go.transform);
            _introOrder.Add(introOrder);
        }
    }
}
