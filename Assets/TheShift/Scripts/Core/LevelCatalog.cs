using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheShift
{
    /// <summary>A whole-number size in blocks, as written in the level catalog.</summary>
    [Serializable]
    public sealed class GridSize
    {
        public int x;
        public int y;
        public int z;

        public Vector3Int ToVector()
        {
            return new Vector3Int(x, y, z);
        }
    }

    /// <summary>
    /// One level of the climb, as described in Resources/Levels/LevelCatalog.json. Positions in the file are local
    /// to the level's own block region; the region is placed in the world so that the level starts exactly where the
    /// previous level finishes (see LevelCatalog.ComputePlacement).
    /// </summary>
    [Serializable]
    public sealed class LevelDefinition
    {
        public int number;
        public string name;
        public string subtitle;
        /// <summary>Which island generator builds it (see WorldGenerator.Generate).</summary>
        public string generator;
        /// <summary>Folder of the concept images the level was designed from, relative to the project.</summary>
        public string conceptFolder;
        public GridSize regionSize;
        public int chunkSize;
        /// <summary>Where the climb starts: the previous level's finish, or the first island for level 1.</summary>
        public Vector3 start;
        /// <summary>Centre of the summit plaza at floor height. The beacon stands on a dais above it.</summary>
        public Vector3 summit;
        /// <summary>The standing point on the summit plaza that becomes the checkpoint and the next level's start.</summary>
        public Vector3 finish;
        /// <summary>Sky palette (DayNightCycle presets) and how the evening runs for this level.</summary>
        public string sky;
        public float dayLengthSeconds;
        public float startTimeOfDay;
        /// <summary>The level's maneuver challenge in one line, shown nowhere in game: kept for the playbook and checks.</summary>
        public string challenge;

        /// <summary>World position of the region's block (0, 0, 0). Set by LevelCatalog.ComputePlacement.</summary>
        [NonSerialized] public Vector3Int Origin;

        public Vector3 StartWorld => start + Origin;
        public Vector3 SummitWorld => summit + Origin;
        public Vector3 FinishWorld => finish + Origin;
        public Vector3Int RegionSize => regionSize.ToVector();
        public int ChunkSize => chunkSize > 0 ? chunkSize : GameConfig.ChunkSize;
    }

    /// <summary>
    /// Every level of the climb, loaded from the catalog file. The levels form one continuous world: level N+1's
    /// region is offset so its start lands on level N's finish.
    /// </summary>
    public static class LevelCatalog
    {
        public const string ResourcePath = "Levels/LevelCatalog";

        [Serializable]
        private sealed class CatalogFile
        {
            public List<LevelDefinition> levels = new List<LevelDefinition>();
        }

        private static List<LevelDefinition> _levels;

        public static IReadOnlyList<LevelDefinition> All
        {
            get
            {
                EnsureLoaded();
                return _levels;
            }
        }

        public static int Count => All.Count;

        /// <summary>The level with this number, or null.</summary>
        public static LevelDefinition Get(int number)
        {
            foreach (var level in All)
            {
                if (level.number == number)
                {
                    return level;
                }
            }
            return null;
        }

        /// <summary>Reads the catalog file again (the editor checks use it after the file changes).</summary>
        public static void Reload()
        {
            _levels = null;
            EnsureLoaded();
        }

        /// <summary>
        /// Adds a small test level after the last real one, so automated tests can watch level N-1 unload when a
        /// third level streams in. Never used in normal play.
        /// </summary>
        public static void AppendTestLevel()
        {
            EnsureLoaded();
            if (_levels.Exists(l => l.generator == "ProvingGround"))
            {
                return;
            }
            LevelDefinition last = _levels[_levels.Count - 1];
            _levels.Add(new LevelDefinition
            {
                number = last.number + 1,
                name = "Proving ground",
                subtitle = "A test level for the automated checks",
                generator = "ProvingGround",
                conceptFolder = "",
                regionSize = new GridSize { x = 64, y = 48, z = 64 },
                chunkSize = 32,
                start = new Vector3(8.5f, 16.02f, 8.5f),
                summit = new Vector3(40f, 18f, 40f),
                finish = new Vector3(43.5f, 19.02f, 43.5f),
                sky = last.sky,
                dayLengthSeconds = last.dayLengthSeconds,
                startTimeOfDay = last.startTimeOfDay,
                challenge = "A few short hops to a beacon."
            });
            ComputePlacement(_levels);
        }

        private static void EnsureLoaded()
        {
            if (_levels != null)
            {
                return;
            }
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
            {
                Debug.LogError($"[TheShift] Level catalog missing: Resources/{ResourcePath}.json");
                _levels = new List<LevelDefinition>();
                return;
            }
            var file = JsonUtility.FromJson<CatalogFile>(asset.text);
            _levels = file?.levels ?? new List<LevelDefinition>();
            _levels.Sort((a, b) => a.number.CompareTo(b.number));
            Validate(_levels);
            ComputePlacement(_levels);
        }

        private static void Validate(List<LevelDefinition> levels)
        {
            for (int i = 0; i < levels.Count; i++)
            {
                LevelDefinition level = levels[i];
                if (level.number != i + 1)
                {
                    Debug.LogError($"[TheShift] Level catalog: levels must be numbered 1, 2, 3 and so on; found {level.number} at position {i + 1}");
                }
                if (level.regionSize == null || level.regionSize.x <= 0 || level.regionSize.y <= 0 || level.regionSize.z <= 0)
                {
                    Debug.LogError($"[TheShift] Level catalog: level {level.number} has no region size");
                    level.regionSize = new GridSize { x = 32, y = 32, z = 32 };
                }
                if (string.IsNullOrEmpty(level.generator))
                {
                    Debug.LogError($"[TheShift] Level catalog: level {level.number} names no generator");
                }
                if (level.dayLengthSeconds <= 0f)
                {
                    Debug.LogError($"[TheShift] Level catalog: level {level.number} needs a positive dayLengthSeconds");
                    level.dayLengthSeconds = 420f;
                }
            }
        }

        /// <summary>
        /// Places every region: level 1 at the world origin, each later level so that its start is the previous
        /// level's finish. Regions are whole blocks apart, so a start must share the previous finish's fractions.
        /// </summary>
        private static void ComputePlacement(List<LevelDefinition> levels)
        {
            for (int i = 0; i < levels.Count; i++)
            {
                LevelDefinition level = levels[i];
                if (i == 0)
                {
                    level.Origin = Vector3Int.zero;
                    continue;
                }
                LevelDefinition previous = levels[i - 1];
                Vector3 exact = previous.FinishWorld - level.start;
                var origin = Vector3Int.RoundToInt(exact);
                if ((exact - origin).sqrMagnitude > 1e-4f)
                {
                    Debug.LogError($"[TheShift] Level catalog: level {level.number}'s start {level.start} cannot sit on level {previous.number}'s finish {previous.finish}: their fractional parts differ");
                }
                level.Origin = origin;
            }
        }
    }
}
