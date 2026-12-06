using UnityEngine;

namespace TheShift
{
    /// <summary>
    /// Which level the scene builds. Switching levels reloads the scene, so the choice lives here, outside it:
    /// the title screen and the ending set it, and the next load builds that level's world.
    /// </summary>
    public static class Levels
    {
        public const int First = 1;
        public const int Last = 2;

        public static int Current { get; private set; } = First;

        /// <summary>Set when a level was chosen from a menu: the climb begins as soon as its world is built.</summary>
        public static bool BeginWhenReady { get; set; }

        public static bool HasNext => Current < Last;

        public static void Select(int level)
        {
            Current = Mathf.Clamp(level, First, Last);
        }

        /// <summary>How long the sunset takes to turn to night: the longer climb gets a longer evening.</summary>
        public static float DayLengthSeconds => Current == 2 ? GameConfig.Level2DayLengthSeconds : GameConfig.DayLengthSeconds;
    }
}
