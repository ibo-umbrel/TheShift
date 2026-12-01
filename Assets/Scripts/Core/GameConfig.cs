namespace Dawnreach.Core
{
    /// <summary>Tuning values that shape the pace of a run.</summary>
    public static class GameConfig
    {
        public const string GameName = "Dawnreach";

        /// <summary>Seconds of play for the sky to go from golden afternoon to full night.</summary>
        public const float DayLengthSeconds = 540f;

        /// <summary>How much climbing pushes the evening forward (0..1 of the day per full climb).</summary>
        public const float ClimbDrivesDusk = 0.95f;

        /// <summary>Distance from the Dawn Lantern that counts as reaching the summit.</summary>
        public const float BeaconReachDistance = 3.2f;

        public const float EndingSunriseSeconds = 14f;
    }
}
