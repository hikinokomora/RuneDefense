using System;
using System.Collections.Generic;
using RuneDefense.Gameplay.Data;
using UnityEngine;

namespace RuneDefense.Gameplay.Core
{
    /// <summary>
    /// Plain-C# 7x7 board model: cells, path marking, placement validation and nearest-cell lookup.
    /// Built once from a LevelConfig; never touches physics or GameObjects.
    /// </summary>
    public sealed class BoardGrid
    {
        private const float MinCellSize = 0.001f;

        private readonly int size;
        private float cellSize;
        private Vector3 origin;
        private Vector3 axisX;
        private Vector3 axisY;
        private readonly Cell[,] cells;
        private readonly List<Vector2Int> placeableCells;

        /// <summary>Raised whenever a cell changes state or occupant.</summary>
        public event Action<Cell> CellChanged;

        /// <summary>Grid edge length in cells.</summary>
        public int Size => size;

        /// <summary>Cell edge length in metres.</summary>
        public float CellSize => cellSize;

        /// <summary>Free cells adjacent to a route, ordered for highlighting. Do not mutate.</summary>
        public List<Vector2Int> PlaceableCells => placeableCells;

        internal void Reposition(Matrix4x4 delta, float ratio)
        {
            origin = delta.MultiplyPoint3x4(origin);
            axisX = delta.MultiplyVector(axisX).normalized;
            axisY = delta.MultiplyVector(axisY).normalized;
            cellSize *= ratio;
            for (var x = 0; x < size; x++)
                for (var y = 0; y < size; y++)
                    cells[x, y].worldPosition = CellToWorld(new Vector2Int(x, y));
        }

        /// <summary>Builds the grid, marks route cells as Path and collects placeable cells.</summary>
        public BoardGrid(LevelConfig level, Transform root, float yOffset = 0f)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));

            size = Mathf.Max(1, level.gridSize);
            // The board root may be scaled (small table), cell size is in world metres.
            float rootScale = root != null ? root.lossyScale.x : 1f;
            cellSize = (level.cellSizeMeters > MinCellSize ? level.cellSizeMeters : 0.08f) * rootScale;

            Vector3 rootPosition = root != null ? root.position : Vector3.zero;
            Vector3 rootRight = root != null ? root.right : Vector3.right;
            Vector3 rootForward = root != null ? root.forward : Vector3.forward;

            axisX = rootRight.sqrMagnitude > 1e-6f ? rootRight.normalized : Vector3.right;
            axisY = rootForward.sqrMagnitude > 1e-6f ? rootForward.normalized : Vector3.forward;
            origin = rootPosition + Vector3.up * yOffset;

            cells = new Cell[size, size];
            float half = size * cellSize * 0.5f;
            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    Vector3 world = origin
                                    + axisX * ((x + 0.5f) * cellSize - half)
                                    + axisY * ((y + 0.5f) * cellSize - half);
                    cells[x, y] = new Cell
                    {
                        gridPosition = new Vector2Int(x, y),
                        worldPosition = world,
                        state = CellState.Free,
                        occupant = null
                    };
                }
            }

            placeableCells = new List<Vector2Int>(size * size);
            MarkPathCells(level);
            RebuildPlaceableCells();
        }

        /// <summary>Returns the cell at the index, or false when the index is outside the grid.</summary>
        public bool TryGetCell(Vector2Int gridPosition, out Cell cell)
        {
            if (gridPosition.x < 0 || gridPosition.y < 0 || gridPosition.x >= size || gridPosition.y >= size)
            {
                cell = null;
                return false;
            }

            cell = cells[gridPosition.x, gridPosition.y];
            return true;
        }

        /// <summary>Returns true when a unit may be placed on the cell right now.</summary>
        public bool CanPlace(Vector2Int gridPosition)
        {
            return TryGetCell(gridPosition, out Cell cell) && cell.state == CellState.Free;
        }

        /// <summary>Marks the cell as occupied by the unit and raises CellChanged.</summary>
        public bool TryOccupy(Vector2Int gridPosition, MonoBehaviour unit)
        {
            if (unit == null) return false;
            if (!TryGetCell(gridPosition, out Cell cell)) return false;
            if (cell.state != CellState.Free) return false;

            cell.occupant = unit;
            cell.state = CellState.Occupied;
            CellChanged?.Invoke(cell);
            return true;
        }

        /// <summary>Clears an occupied cell; does nothing for free, path or blocked cells.</summary>
        public void Release(Vector2Int gridPosition)
        {
            if (!TryGetCell(gridPosition, out Cell cell)) return;
            if (cell.state != CellState.Occupied) return;

            cell.occupant = null;
            cell.state = CellState.Free;
            CellChanged?.Invoke(cell);
        }

        /// <summary>Marks or clears a board-reserved cell (crystal, decor). Free/Blocked cells only.</summary>
        public bool TrySetBlocked(Vector2Int gridPosition, bool blocked)
        {
            if (!TryGetCell(gridPosition, out Cell cell)) return false;

            if (blocked)
            {
                if (cell.state != CellState.Free) return false;
                cell.state = CellState.Blocked;
            }
            else
            {
                if (cell.state != CellState.Blocked) return false;
                cell.state = CellState.Free;
            }

            RebuildPlaceableCells();
            CellChanged?.Invoke(cell);
            return true;
        }

        /// <summary>
        /// Nearest free cell to a world position, limited by maxDistanceCells.
        /// Searches route-adjacent cells first, then any free cell; returns null when nothing is close enough.
        /// </summary>
        public Cell NearestPlaceableCell(Vector3 worldPosition, float maxDistanceCells)
        {
            float maxDistance = cellSize * Mathf.Max(0f, maxDistanceCells);
            float bestSqr = maxDistance * maxDistance;
            Cell best = null;

            for (int i = 0; i < placeableCells.Count; i++)
            {
                Vector2Int p = placeableCells[i];
                Cell cell = cells[p.x, p.y];
                if (cell.state != CellState.Free) continue;

                float d = (cell.worldPosition - worldPosition).sqrMagnitude;
                if (d <= bestSqr)
                {
                    bestSqr = d;
                    best = cell;
                }
            }

            if (best != null) return best;

            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    Cell cell = cells[x, y];
                    if (cell.state != CellState.Free) continue;

                    float d = (cell.worldPosition - worldPosition).sqrMagnitude;
                    if (d <= bestSqr)
                    {
                        bestSqr = d;
                        best = cell;
                    }
                }
            }

            return best;
        }

        /// <summary>World centre of a grid cell; the index is not range checked.</summary>
        public Vector3 CellToWorld(Vector2Int gridPosition)
        {
            float half = size * cellSize * 0.5f;
            return origin
                   + axisX * ((gridPosition.x + 0.5f) * cellSize - half)
                   + axisY * ((gridPosition.y + 0.5f) * cellSize - half);
        }

        /// <summary>Grid index under a world position; the result may fall outside the grid.</summary>
        public Vector2Int WorldToCell(Vector3 worldPosition)
        {
            Vector3 delta = worldPosition - origin;
            float localX = Vector3.Dot(delta, axisX);
            float localY = Vector3.Dot(delta, axisY);
            int x = Mathf.RoundToInt(localX / cellSize + size * 0.5f - 0.5f);
            int y = Mathf.RoundToInt(localY / cellSize + size * 0.5f - 0.5f);
            return new Vector2Int(x, y);
        }

        private void MarkPathCells(LevelConfig level)
        {
            List<LevelConfig.RouteDefinition> routes = level.routes;
            if (routes == null) return;

            for (int r = 0; r < routes.Count; r++)
            {
                LevelConfig.RouteDefinition route = routes[r];
                if (route == null || route.waypoints == null) continue;

                Vector2Int[] points = route.waypoints;
                for (int i = 1; i < points.Length; i++)
                {
                    MarkSegment(points[i - 1], points[i]);
                }

                if (points.Length == 1) MarkPathCell(points[0]);
            }

            if (level.HasFork)
            {
                Vector2Int[] fork = level.forkRoute.waypoints;
                for (int i = 1; i < fork.Length; i++) MarkSegment(fork[i - 1], fork[i]);
            }
        }

        private void MarkSegment(Vector2Int from, Vector2Int to)
        {
            MarkPathCell(from);

            int x = from.x;
            int y = from.y;
            int guard = size * size * 2;
            while ((x != to.x || y != to.y) && guard-- > 0)
            {
                if (x != to.x) x += to.x > x ? 1 : -1;
                else y += to.y > y ? 1 : -1;

                MarkPathCell(new Vector2Int(x, y));
            }
        }

        private void MarkPathCell(Vector2Int gridPosition)
        {
            if (!TryGetCell(gridPosition, out Cell cell)) return;
            if (cell.state != CellState.Free) return;

            cell.state = CellState.Path;
        }

        private void RebuildPlaceableCells()
        {
            placeableCells.Clear();
            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    Cell cell = cells[x, y];
                    if (cell.state != CellState.Free) continue;
                    if (!HasPathNeighbour(x, y)) continue;

                    placeableCells.Add(cell.gridPosition);
                }
            }
        }

        private bool HasPathNeighbour(int x, int y)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;

                    int nx = x + dx;
                    int ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= size || ny >= size) continue;
                    if (cells[nx, ny].state == CellState.Path) return true;
                }
            }

            return false;
        }
    }
}
