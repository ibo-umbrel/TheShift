using UnityEngine;

namespace TheShift
{
    /// <summary>
    /// Which level the climb is on. The levels are one continuous world: reaching a summit streams the next level in
    /// during the summit cutscene and moves this on. A scene load (the title, or switching to a LAN host's level)
    /// builds the current level and the one before it, so the start of the current level stands on solid ground.
    /// </summary>
    public static class Levels
    {
        public const int First = 1;

        public static int Last => Mathf.Max(First, LevelCatalog.Count);

        public static int Current { get; private set; } = First;

        /// <summary>Set when the scene was reloaded to begin a climb: it begins as soon as the world is built.</summary>
        public static bool BeginWhenReady { get; set; }

        public static bool HasNext => Current < Last;

        public static LevelDefinition CurrentDefinition => LevelCatalog.Get(Current);

        public static void Select(int level)
        {
            Current = Mathf.Clamp(level, First, Last);
        }

        /// <summary>How long this level's evening takes to turn to night.</summary>
        public static float DayLengthSeconds => CurrentDefinition != null ? CurrentDefinition.dayLengthSeconds : 420f;
    }
}
