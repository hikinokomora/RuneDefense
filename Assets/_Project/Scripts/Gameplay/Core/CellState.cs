namespace RuneDefense.Gameplay.Core
{
    /// <summary>Occupation state of one board cell.</summary>
    public enum CellState
    {
        /// <summary>Empty and available for a unit.</summary>
        Free = 0,

        /// <summary>Part of an enemy route; never placeable.</summary>
        Path = 1,

        /// <summary>Holds a unit.</summary>
        Occupied = 2,

        /// <summary>Reserved by the board (crystal, decoration, level rule).</summary>
        Blocked = 3
    }
}
