namespace RuneDefense.Gameplay.Data
{
    /// <summary>Effect of a finger slap on an enemy type.</summary>
    public enum SlapResponse
    {
        /// <summary>Always dies (small fry).</summary>
        Kill,

        /// <summary>Dies when already wounded below the threshold, otherwise takes a chip of health.</summary>
        FinishWounded,

        /// <summary>Only loses a small share of health (bosses).</summary>
        Chip
    }
}
