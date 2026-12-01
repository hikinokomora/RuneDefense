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

            BuildCells(level, random, grassA, grassB, roadA, roadB);
            BuildWalls(random, half, wall, wallTop);
            BuildDais(level, wall, wallTop);

            Bake(earth, "Earth");
            Bake(grassA, "Grass");
            Bake(grassB, "GrassAlt");
            Bake(roadA, "Road");
            Bake(roadB, "RoadAlt");
            Bake(wall, "Wall");
            Bake(wallTop, "WallTop");

            BuildTorches(half, theme.flame);
            BuildPortals(level);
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
            if (_flames.Count == 0) return;
            var t = Time.time;
            for (var i = 0; i < _flames.Count; i++)
            {
                var flicker = 1.6f + 0.6f * Mathf.PerlinNoise(t * 6f + i * 3.1f, i);
                _flameBlock.SetColor(BaseColorId, _flameColor);
                _flameBlock.SetColor(EmissionColorId, _flameColor * flicker);
                _flames[i].SetPropertyBlock(_flameBlock);
                var scale = 0.022f + 0.006f * Mathf.PerlinNoise(i, t * 5f);
                _flames[i].transform.localScale = new Vector3(0.016f, scale, 0.016f);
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
        public void SetPreview(IReadOnlyList<Vector2Int> cells, bool valid)
        {
            ClearPreview();
            if (cells == null) return;
            var color = valid ? validColor : invalidColor;
            for (var i = 0; i < cells.Count; i++)
            {
                if (!_cellIndex.TryGetValue(cells[i], out var index)) continue;
                Paint(_cellRenderers[index], color, 0.8f);
                _highlighted.Add(cells[i]);
            }
        }

        /// <summary>Restores the cells (or the guide tint).</summary>
        public void ClearPreview()
        {
            for (var i = 0; i < _highlighted.Count; i++)
                if (_cellIndex.TryGetValue(_highlighted[i], out var index)) ApplyRest(_highlighted[i], _cellRenderers[index]);
            _highlighted.Clear();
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
        }

        private static Batch NewBatch(string key, Color color, float emission, float smoothness)
        {
            return new Batch { Material = WorldUi.Shared(key, color, emission, smoothness) };
        }

        private static float Jitter(System.Random random, float amount) => ((float)random.NextDouble() * 2f - 1f) * amount;

        private static void Add(Batch batch, Mesh mesh, Vector3 local, float yaw)
        {
            batch.Parts.Add(new CombineInstance
            {
                mesh = mesh,
                transform = Matrix4x4.TRS(local, Quaternion.Euler(0f, yaw, 0f), Vector3.one)
            });
        }

        private void Bake(Batch batch, string name)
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
        }
    }
}
