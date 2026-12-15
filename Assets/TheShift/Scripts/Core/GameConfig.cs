using UnityEngine;

namespace TheShift
{
    /// <summary>
    /// Tunable values shared across the game. Kept in one place so balancing does not mean hunting through systems.
    /// </summary>
    public static class GameConfig
    {
        // Each level's block region, its size and positions come from the level catalog
        // (Resources/Levels/LevelCatalog.json). This is the chunk size a level uses when the catalog gives none.
        public const int ChunkSize = 32;
        public const int WorldSeed = 7319;

        // The sea of clouds far below the islands.
        public const float CloudSeaHeight = -46f;

        // How many levels the climb is planned to have (docs/level-plan.md). The level select shows this many slots;
        // levels not yet in the catalog show as coming soon.
        public const int PlannedLevelCount = 5;

        // How long each level's evening lasts is set per level in the level catalog.
        public const float TitleTimeOfDay = 0.03f;

        // Player movement.
        public const float PlayerWidth = 0.6f;
        public const float PlayerHeight = 1.8f;
        public const float EyeHeight = 1.62f;
        public const float WalkSpeed = 4.6f;
        public const float SprintSpeed = 6.6f;
        public const float JumpVelocity = 8.4f;
        public const float Gravity = 26f;
        public const float TerminalVelocity = 56f;
        public const float GroundAcceleration = 60f;
        public const float AirAcceleration = 18f;
        /// <summary>On slippery ice the player speeds up and slows down this slowly (m/s²), so they slide.</summary>
        public const float IceAcceleration = 6f;
        /// <summary>Top speed on slippery ice, as a multiple of the normal speed: a run-up on ice jumps further.</summary>
        public const float IceSpeedFactor = 1.35f;
        /// <summary>Climbing a chain or rope: speed up it (holding forward or jump), and the slow slide down it otherwise.</summary>
        public const float ClimbSpeed = 3.2f;
        public const float ClimbSlideSpeed = 1.6f;
        /// <summary>Most a climber moves sideways, so pushing forward keeps them on a free-hanging rope.</summary>
        public const float ClimbHorizontalSpeed = 1.2f;
        /// <summary>How fast lifts travel, and how long they wait at each end before setting off again.</summary>
        public const float LiftSpeed = 2.4f;
        public const float LiftWait = 2.5f;
        public const float CoyoteTime = 0.12f;
        public const float JumpBufferTime = 0.14f;
        public const float MouseSensitivity = 0.11f;
        public const float FieldOfView = 74f;

        // Interaction.
        public const float ReachDistance = 5.5f;
        public const float SwingInterval = 0.26f;
        public const int MaxStack = 99;
        public const int HotbarSlots = 9;

        // Falling: the fall line, like the void in a block game. A fall is only detected once the player's feet drop
        // below it. Blocks exist only inside the levels' regions (level 1's starts at y 0, later ones higher), so no
        // island or placed block can ever reach this line, and any high drop onto a block lands normally. Over open
        // air, with nothing loaded below, the line rises to this far below the current level's region
        // (GameWorld.FallLineAt), so a fall from a high level does not take a long wait to be noticed.
        public const float FallLineY = -4f;
        public const float FallRespawnHeight = -70f;

        // Rendering.
        public const float ShadowDistance = 150f;
        public const float FogDensity = 0.0042f;
        public const int SkyVisibilityRayLength = 18;
        public const float BlockLightRadius = 7.5f;

        public const float SummitReachRadius = 3.2f;

        // Audio mix. Master scales everything; the others scale their group on top of it.
        public const float MasterVolume = 0.56f;
        public const float SfxVolume = 0.7f;
        public const float AmbienceVolume = 0.8f;
        public const float MusicVolume = 0.75f;
        // How far the whale's song carries, and how quiet it gets at that range (it never fades out completely).
        public const float WhaleHearingDistance = 650f;
        public const float WhaleFarVolume = 0.4f;

        // Torch, toggled with F.
        public const float TorchRange = 13f;
        public const float TorchIntensity = 1.35f;
        public static readonly Color TorchColor = new Color(1f, 0.62f, 0.3f);

        // LAN multiplayer (desktop builds). Discovery broadcasts on its own UDP port; games run over TCP.
        public const int LanGamePort = 47820;
        public const int LanDiscoveryPort = 47821;
        public const int LanMaxPlayers = 5;
        // If the game port is taken (a second world on one computer), the next ports up to this many are tried.
        public const int LanPortRange = 10;
        public const float LanStateRate = 20f;
    }
}
