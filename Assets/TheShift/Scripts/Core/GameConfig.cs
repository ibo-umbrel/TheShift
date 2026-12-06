using UnityEngine;

namespace TheShift
{
    /// <summary>
    /// Tunable values shared across the game. Kept in one place so balancing does not mean hunting through systems.
    /// </summary>
    public static class GameConfig
    {
        // World volume (in blocks). Islands live inside this box; distant scenery lives outside it.
        public const int WorldSizeX = 224;
        public const int WorldSizeY = 192;
        public const int WorldSizeZ = 224;
        public const int ChunkSize = 32;
        public const int WorldSeed = 7319;

        // The sea of clouds far below the islands.
        public const float CloudSeaHeight = -46f;

        // Day: golden sunset to starry night over this many seconds of play. Level 2 is a longer climb, so its
        // evening lasts about as long as a first climb of it does.
        public const float DayLengthSeconds = 420f;
        public const float Level2DayLengthSeconds = 1080f;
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
        // below it. Blocks exist only inside the world volume (y 0 and up): generation and placing both stay inside it
        // in every level, so no island or placed block can ever reach this line, and any high drop onto a block lands
        // normally.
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
