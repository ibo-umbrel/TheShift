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

        // Day: golden sunset to starry night over this many seconds of play.
        public const float DayLengthSeconds = 420f;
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

        // Falling: below this height the long fall into the clouds begins.
        public const float FallSequenceHeight = 2f;
        public const float FallRespawnHeight = -70f;

        // Rendering.
        public const float ShadowDistance = 150f;
        public const float FogDensity = 0.0042f;
        public const int SkyVisibilityRayLength = 18;
        public const float BlockLightRadius = 7.5f;

        public const float SummitReachRadius = 3.2f;
    }
}
