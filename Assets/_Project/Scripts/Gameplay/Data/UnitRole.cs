namespace RuneDefense.Gameplay.Data
{
    /// <summary>Battlefield role of a defender; shown as the colour of its base ring.</summary>
    public enum UnitRole
    {
        /// <summary>Arrows and bolts; can hit flying enemies.</summary>
        Ranged,
        /// <summary>Spears and fists: strong but short reach.</summary>
        Melee,
        /// <summary>Catapult: long-range splash on the ground.</summary>
        Siege,
        /// <summary>Fire, meteors.</summary>
        Magic,
        /// <summary>Frost: slows instead of killing.</summary>
        Control
    }
}
