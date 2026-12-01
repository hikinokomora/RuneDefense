using System.Collections.Generic;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.Presentation
{
    /// <summary>
    /// Visual representation of the game board. Built from primitives at runtime so no
    /// art assets are required: one slab, four border rails and one tile per grid cell.
    /// Cell highlights use material property blocks (no per-frame allocations).
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] private Color woodColor = new Color(0.48f, 0.32f, 0.20f);
        [SerializeField] private Color borderColor = new Color(0.30f, 0.20f, 0.12f);
        [SerializeField] private Color cellColor = new Color(0.62f, 0.48f, 0.34f);
        [SerializeField] private Color pathColor = new Color(0.34f, 0.26f, 0.18f);
        [SerializeField] private Color validColor = new Color(0.30f, 1f, 0.62f, 1f);
        [SerializeField] private Color invalidColor = new Color(1f, 0.30f, 0.30f, 1f);
        [SerializeField] private Color portalColor = new Color(0.62f, 0.36f, 0.95f);
        [SerializeField] private float borderWidth = 0.035f;

        [SerializeField] private GameObject portalPrefab;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private readonly List<Renderer> _cellRenderers = new List<Renderer>(64);
        private readonly List<Vector2Int> _highlighted = new List<Vector2Int>(64);
        private readonly List<Vector2Int> _guide = new List<Vector2Int>(64);
        [SerializeField] private Color guideColor = new Color(0.85f, 0.78f, 0.45f, 1f);
        private readonly Dictionary<Vector2Int, int> _cellIndex = new Dictionary<Vector2Int, int>(64);

        private Material _cellMaterial;
        private Material _pathMaterial;
        private BoardGrid _grid;
        private Transform _cellsRoot;
        private Transform _visualRoot;
        private MaterialPropertyBlock _previewBlock;
        private float _cellSize;

        public float BoardSizeMeters { get; private set; }
        public float ThicknessMeters { get; private set; } = 0.03f;

        /// <summary>Builds the board geometry for the given level. Safe to call once.</summary>
        public void Build(LevelConfig level, BoardGrid grid)
        {
            _grid = grid;
            _cellSize = level.cellSizeMeters;
            BoardSizeMeters = level.gridSize * _cellSize;
            ThicknessMeters = 0.03f;

            ClearOldVisuals();
            _visualRoot = new GameObject("Geometry").transform;
            _visualRoot.SetParent(transform, false);

            var woodMaterial = CreateLitMaterial(woodColor, 0f, 0.15f);
            var borderMaterial = CreateLitMaterial(borderColor, 0f, 0.1f);
            _cellMaterial = CreateLitMaterial(cellColor, 0f, 0.05f);
            _pathMaterial = CreateLitMaterial(pathColor, 0f, 0.05f);

            var half = BoardSizeMeters * 0.5f;
            var slabSize = new Vector3(BoardSizeMeters + borderWidth * 2f, ThicknessMeters, BoardSizeMeters + borderWidth * 2f);
            var slab = CreateCube("Slab", _visualRoot, Vector3.down * (ThicknessMeters * 0.5f), slabSize, woodMaterial);
            slab.transform.localRotation = Quaternion.identity;

            var railHeight = ThicknessMeters + 0.008f;
            var railOffset = half + borderWidth * 0.5f;
            CreateCube("RailN", _visualRoot, new Vector3(0f, railHeight * 0.5f, railOffset),
                new Vector3(slabSize.x, railHeight, borderWidth), borderMaterial);
            CreateCube("RailS", _visualRoot, new Vector3(0f, railHeight * 0.5f, -railOffset),
                new Vector3(slabSize.x, railHeight, borderWidth), borderMaterial);
            CreateCube("RailE", _visualRoot, new Vector3(railOffset, railHeight * 0.5f, 0f),
                new Vector3(borderWidth, railHeight, slabSize.z), borderMaterial);
            CreateCube("RailW", _visualRoot, new Vector3(-railOffset, railHeight * 0.5f, 0f),
                new Vector3(borderWidth, railHeight, slabSize.z), borderMaterial);

            _cellsRoot = new GameObject("Cells").transform;
            _cellsRoot.SetParent(_visualRoot, false);

            var tileSize = _cellSize * 0.94f;
            for (var x = 0; x < level.gridSize; x++)
            {
                for (var z = 0; z < level.gridSize; z++)
                {
                    var cellPos = new Vector2Int(x, z);
                    var world = _grid.CellToWorld(cellPos);
                    var local = transform.InverseTransformPoint(world);
                    local.y = 0.002f;

                    var isPath = _grid.TryGetCell(cellPos, out var cell) && cell.state == CellState.Path;
                    var tile = CreateCube($"Cell_{x}_{z}", _cellsRoot, local,
                        new Vector3(tileSize, 0.004f, tileSize),
                        isPath ? _pathMaterial : _cellMaterial);

                    _cellIndex[cellPos] = _cellRenderers.Count;
                    _cellRenderers.Add(tile.GetComponent<Renderer>());
                }
            }

            BuildPortals(level);
        }

        private void BuildPortals(LevelConfig level)
        {
            if (level.portalCells == null) return;

            var portalMaterial = CreateLitMaterial(portalColor, 0f, 0.2f, 1.2f);
            var stoneMaterial = CreateLitMaterial(new Color(0.38f, 0.36f, 0.42f), 0f, 0.1f);
            var root = new GameObject("Portals").transform;
            root.SetParent(_visualRoot, false);

            for (var i = 0; i < level.portalCells.Length; i++)
            {
                var cell = level.portalCells[i];
                var world = _grid.CellToWorld(cell);
                var local = transform.InverseTransformPoint(world);
                local.y = 0f;

                if (portalPrefab != null)
                {
                    var instance = Instantiate(portalPrefab, root);
                    instance.transform.localPosition = local;
                    var direction = -local; direction.y = 0;
                    if (direction.sqrMagnitude > .001f) instance.transform.localRotation = Quaternion.LookRotation(direction);
                    continue;
                }
                var arch = new GameObject($"Portal_{i}");
                arch.transform.SetParent(root, false);
                arch.transform.localPosition = local;

                CreateCube("PillarL", arch.transform, new Vector3(-0.028f, 0.026f, 0f),
                    new Vector3(0.012f, 0.052f, 0.014f), stoneMaterial);
                CreateCube("PillarR", arch.transform, new Vector3(0.028f, 0.026f, 0f),
                    new Vector3(0.012f, 0.052f, 0.014f), stoneMaterial);
                CreateCube("Lintel", arch.transform, new Vector3(0f, 0.056f, 0f),
                    new Vector3(0.068f, 0.012f, 0.014f), stoneMaterial);
                CreateCube("Glow", arch.transform, new Vector3(0f, 0.03f, 0f),
                    new Vector3(0.046f, 0.042f, 0.003f), portalMaterial);
            }
        }

        /// <summary>Highlights a set of cells (valid or invalid placement), clearing previous ones.</summary>
        public void SetPreview(IReadOnlyList<Vector2Int> cells, bool valid)
        {
            ClearPreview();
            if (cells == null) return;

            var color = valid ? validColor : invalidColor;
            if (_previewBlock == null) _previewBlock = new MaterialPropertyBlock();
            var block = _previewBlock;

            for (var i = 0; i < cells.Count; i++)
            {
                if (!_cellIndex.TryGetValue(cells[i], out var index)) continue;
                var renderer = _cellRenderers[index];
                renderer.GetPropertyBlock(block);
                block.SetColor(BaseColorId, color);
                block.SetColor(EmissionColorId, color * 0.35f);
                renderer.SetPropertyBlock(block);
                _highlighted.Add(cells[i]);
            }
        }

        /// <summary>Restores the original cell colors (or the guide tint).</summary>
        public void ClearPreview()
        {
            for (var i = 0; i < _highlighted.Count; i++)
            {
                if (!_cellIndex.TryGetValue(_highlighted[i], out var index)) continue;
                ApplyRest(_highlighted[i], _cellRenderers[index]);
            }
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
            if (!_guide.Contains(cell))
            {
                renderer.SetPropertyBlock(null);
                return;
            }

            if (_previewBlock == null) _previewBlock = new MaterialPropertyBlock();
            _previewBlock.Clear();
            _previewBlock.SetColor(BaseColorId, guideColor);
            _previewBlock.SetColor(EmissionColorId, guideColor * 0.25f);
            renderer.SetPropertyBlock(_previewBlock);
        }

        private void ClearOldVisuals()
        {
            if (_visualRoot != null) ObjectUtility.Destroy(_visualRoot.gameObject);

            _cellRenderers.Clear();
            _cellIndex.Clear();
            _highlighted.Clear();
            _guide.Clear();
        }

        private static GameObject CreateCube(string name, Transform parent, Vector3 localPosition,
            Vector3 size, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = size;

            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = GetCubeMesh();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private static Mesh _cubeMesh;

        private static Mesh GetCubeMesh()
        {
            if (_cubeMesh != null) return _cubeMesh;

            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cubeMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Destroy(temp);
            else DestroyImmediate(temp);
            return _cubeMesh;
        }

        private static Material CreateLitMaterial(Color color, float metallic, float smoothness, float emission = 0f)
        {
            return MaterialLibrary.Create($"Board_{color}", color, emission, smoothness);
        }
    }
}
