namespace RuneDefense.Gameplay.Core
{
    /// <summary>Hard object caps that keep a session inside the 72 FPS budget on Quest 3.</summary>
    public static class PerformanceBudget
    {
        public const int MaxEnemies = 40;
        public const int MaxUnits = 28;
        public const int MaxProjectiles = 64;
        public const int MaxParticleSystems = 8;
    }
}
