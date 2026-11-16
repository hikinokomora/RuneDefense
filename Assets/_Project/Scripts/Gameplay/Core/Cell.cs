using UnityEngine;

namespace RuneDefense.Gameplay.Core
{
    /// <summary>One cell of the board: grid index, cached world centre, state and occupant.</summary>
    public sealed class Cell
    {
        /// <summary>Grid index of the cell, x along the board right axis, y along the board forward axis.</summary>
        public Vector2Int gridPosition;

        /// <summary>World centre of the cell, computed once when the grid is built.</summary>
        public Vector3 worldPosition;

        /// <summary>Current state of the cell.</summary>
        public CellState state;

        /// <summary>Placed unit (a Unit component); typed as MonoBehaviour so Core stays free of Combat.</summary>
        public MonoBehaviour occupant;

        /// <summary>Returns true when the cell is empty and placeable.</summary>
        public bool IsFree => state == CellState.Free;
    }
}
