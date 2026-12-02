namespace TheShift.Boss
{
    /// <summary>Tunable values for the boss encounter and the freed whale's flight, kept together for balancing.</summary>
    public static class BossConfig
    {
        // Health: 100 in all, split into the three phases at these marks.
        public const float MaxHealth = 100f;
        public const float BroodPhaseAt = 70f;
        public const float WhalePhaseAt = 40f;
        public const float WristEyeDamage = 2.5f;     // three hits burst a wrist eye (four eyes: 30)
        public const float SacDamage = 2.5f;          // four hits burst a sac (three sacs: 30)
        public const float CentreEyeDamage = 2f;
        public const float CentreEyeWindowCap = 14f;  // damage before the spent Tenant rallies (three windows: 40)
        public const float FallHeal = 4f;             // never past the start of the current phase

        // The player's blows.
        public const float Reach = 4.6f;
        public const float SwingInterval = 0.36f;
        public const float HitCooldown = 0.3f;

        // Attacks.
        public const float SlamWarning = 1.3f;
        public const float SlamRadius = 2.7f;
        public const float SlamPinned = 2.6f;
        public const float SpitWarning = 1.1f;
        public const float SpitRadius = 2.3f;
        public const float GlareCharge = 1.7f;
        public const float GlareFire = 1.3f;
        public const float GlareWidth = 1.5f;
        public const float RollAngle = 38f;
        public const float RollHold = 2.8f;
        public const float DivePitch = 24f;
        public const float DiveHold = 3.2f;
        public const float DiveWind = 22f;
        public const float ExhaustedTime = 7.5f;
        public const int MaxLodgers = 5;
        public const float HatchInterval = 7f;

        // Knockbacks (metres per second).
        public const float SlamKnock = 10f;
        public const float SpitKnock = 6f;
        public const float GlareKnock = 13f;
        public const float LodgerKnock = 7f;

        // The whale's flight during the fight.
        public const float FightSpeed = 9f;
        public const float FightOrbitRadius = 115f;
        public const float FightAltitude = 14f;   // above the beacon

        // The freed whale's flight.
        public const float RideMinSpeed = 14f;
        public const float RideMaxSpeed = 34f;
        public const float RideTurnRate = 34f;
        public const float RideClimbRate = 11f;
        public const float RideHintAfter = 45f;
        public const float RideGuideAfter = 150f;
        public const float RideBeaconRadius = 26f;
    }
}
