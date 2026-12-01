namespace RuneDefense.Gameplay.Data
{
    /// <summary>How a unit delivers its damage or status effect.</summary>
    public enum UnitAttackKind
    {
        /// <summary>One hit on a single enemy per interval.</summary>
        SingleTarget = 0,

        /// <summary>Periodic damage to every enemy inside the area radius.</summary>
        AreaOfEffect = 1,

        /// <summary>Continuous slow aura; damage is usually zero.</summary>
        SlowAura = 2,

        /// <summary>Hits the chosen enemy and everyone within the splash radius around it (catapult).</summary>
        SplashAtTarget = 3,

        /// <summary>Calls a meteor on the densest group in range; it lands after a delay and hits the splash area.</summary>
        Meteor = 4
    }
}
