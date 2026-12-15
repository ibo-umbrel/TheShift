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

        private const string HighestReachedKey = "progress.highestLevel";

        /// <summary>The highest level this player has reached on this machine, kept between sessions.</summary>
        public static int HighestReached => Mathf.Clamp(PlayerPrefs.GetInt(HighestReachedKey, First), First, Last);

        /// <summary>A level can be picked from the level select once the climb has reached it.</summary>
        public static bool IsUnlocked(int level)
        {
            return level >= First && level <= HighestReached;
        }

        /// <summary>Remembers that the climb reached this level, so the level select opens it from now on.</summary>
        public static void RecordReached(int level)
        {
            if (level <= PlayerPrefs.GetInt(HighestReachedKey, First))
            {
                return;
            }
            PlayerPrefs.SetInt(HighestReachedKey, level);
            PlayerPrefs.Save();
        }

        /// <summary>How long this level's evening takes to turn to night.</summary>
        public static float DayLengthSeconds => CurrentDefinition != null ? CurrentDefinition.dayLengthSeconds : 420f;
    }
}
