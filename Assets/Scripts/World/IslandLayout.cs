using System.Collections.Generic;
using UnityEngine;

namespace Dawnreach.World
{
    public enum IslandBiome
    {
        Meadow,
        Strata,
        Waterfall,
        CrystalCave,
        Ruins,
        Perch,
        Summit,
        DecorGreen,
        DecorRock
    }

    /// <summary>One floating island: footprint, height ramp and what lives on it.</summary>
    public class Island
    {
        public string Name;
        public IslandBiome Biome;
        public Vector2 Centre;
        public float Radius;
        public int EntryHeight;
        public int ExitHeight;
        public Vector2 EntryDirection;
        public Vector2 ExitDirection;
        public float Thickness;
        public int Seed;
        public bool OnRoute;

        // Filled in by the generator.
        public Vector3Int EntryRim;
        public Vector3Int ExitRim;
        public int MinY;
        public int MaxY;
        public readonly List<Vector3> RouteWaypoints = new List<Vector3>();

        public Vector3 CentreWorld(float y) => new Vector3(Centre.x, y, Centre.y);
    }

    /// <summary>
    /// The designed route from the start meadow to the summit, plus scenery islands around it.
    /// Gaps and rises between route islands are tuned so each one asks a little more of the player.
    /// </summary>
    public static class IslandLayout
    {
        public static readonly Vector2 WorldCentre = new Vector2(128f, 128f);
        public const int SummitPlatformY = 171;

        private struct RouteStep
        {
            public string Name;
            public IslandBiome Biome;
            public float TargetAngle;
            public float TargetDistance;
            public float Radius;
            public float Gap;
            public int Entry;
            public int Exit;
            public float Thickness;
        }

        public static List<Island> BuildRoute()
        {
            var steps = new[]
            {
                new RouteStep { Name = "Hearth meadow", Biome = IslandBiome.Meadow, TargetAngle = 205, TargetDistance = 72, Radius = 15, Gap = 0, Entry = 70, Exit = 71, Thickness = 26 },
                new RouteStep { Name = "Ochre steps", Biome = IslandBiome.Strata, TargetAngle = 248, TargetDistance = 64, Radius = 12, Gap = 4, Entry = 71, Exit = 80, Thickness = 30 },
                new RouteStep { Name = "Falling springs", Biome = IslandBiome.Waterfall, TargetAngle = 292, TargetDistance = 58, Radius = 16, Gap = 6, Entry = 84, Exit = 94, Thickness = 30 },
                new RouteStep { Name = "Glass hollow", Biome = IslandBiome.CrystalCave, TargetAngle = 340, TargetDistance = 52, Radius = 17, Gap = 6, Entry = 94, Exit = 113, Thickness = 40 },
                new RouteStep { Name = "Old gardens", Biome = IslandBiome.Ruins, TargetAngle = 28, TargetDistance = 48, Radius = 12, Gap = 6, Entry = 119, Exit = 129, Thickness = 28 },
                new RouteStep { Name = "Whale's perch", Biome = IslandBiome.Perch, TargetAngle = 78, TargetDistance = 44, Radius = 8, Gap = 7, Entry = 133, Exit = 138, Thickness = 24 },
                new RouteStep { Name = "The summit", Biome = IslandBiome.Summit, TargetAngle = 0, TargetDistance = 0, Radius = 15, Gap = 7, Entry = 144, Exit = 145, Thickness = 44 },
            };

            var islands = new List<Island>();
            Vector2 previousCentre = Vector2.zero;
            float previousRadius = 0f;
            for (int i = 0; i < steps.Length; i++)
            {
                RouteStep s = steps[i];
                Vector2 target = WorldCentre + Polar(s.TargetAngle, s.TargetDistance);
                Vector2 centre;
                if (i == 0)
                {
                    centre = target;
                }
                else
                {
                    Vector2 dir = (target - previousCentre).normalized;
                    centre = previousCentre + dir * (previousRadius + s.Gap + s.Radius);
                }
                islands.Add(new Island
                {
                    Name = s.Name,
                    Biome = s.Biome,
                    Centre = centre,
                    Radius = s.Radius,
                    EntryHeight = s.Entry,
                    ExitHeight = s.Exit,
                    Thickness = s.Thickness,
                    Seed = 101 + i * 37,
                    OnRoute = true
                });
                previousCentre = centre;
                previousRadius = s.Radius;
            }

            for (int i = 0; i < islands.Count; i++)
            {
                Island island = islands[i];
                island.EntryDirection = i > 0 ? (islands[i - 1].Centre - island.Centre).normalized : -((islands[1].Centre - island.Centre).normalized);
                island.ExitDirection = i < islands.Count - 1 ? (islands[i + 1].Centre - island.Centre).normalized : -island.EntryDirection;
            }
            return islands;
        }

        public static List<Island> BuildScenery(List<Island> route, Vector2 summitCentre)
        {
            var scenery = new List<Island>();
            // (angle, distance from summit, radius, top height, rocky?)
            float[,] specs =
            {
                { 15, 96, 9, 62, 0 }, { 50, 104, 7, 92, 1 }, { 100, 92, 11, 66, 0 }, { 140, 106, 8, 150, 1 },
                { 170, 98, 10, 98, 0 }, { 230, 108, 6, 132, 1 }, { 265, 100, 9, 58, 0 }, { 310, 104, 12, 76, 0 },
                { 345, 110, 7, 140, 1 }, { 120, 60, 5, 170, 1 }, { 200, 40, 6, 160, 1 }, { 300, 30, 5, 176, 1 },
                { 60, 70, 6, 52, 0 }, { 250, 52, 5, 48, 1 }, { 160, 74, 7, 112, 0 }, { 20, 72, 5, 104, 1 }
            };
            for (int i = 0; i < specs.GetLength(0); i++)
            {
                Vector2 centre = summitCentre + Polar(specs[i, 0], specs[i, 1]);
                float radius = specs[i, 2];
                bool clear = centre.x - radius > 6 && centre.y - radius > 6 && centre.x + radius < VoxelWorld.SizeX - 6 && centre.y + radius < VoxelWorld.SizeZ - 6;
                foreach (Island other in route)
                {
                    if (Vector2.Distance(other.Centre, centre) < other.Radius + radius + 12f) clear = false;
                }
                foreach (Island other in scenery)
                {
                    if (Vector2.Distance(other.Centre, centre) < other.Radius + radius + 8f) clear = false;
                }
                if (!clear) continue;
                int top = (int)specs[i, 3];
                scenery.Add(new Island
                {
                    Name = "Scenery " + i,
                    Biome = specs[i, 4] > 0.5f ? IslandBiome.DecorRock : IslandBiome.DecorGreen,
                    Centre = centre,
                    Radius = radius,
                    EntryHeight = top,
                    ExitHeight = top + (int)(radius * 0.3f),
                    EntryDirection = Vector2.left,
                    ExitDirection = Vector2.right,
                    Thickness = radius * 2.2f + 6f,
                    Seed = 900 + i * 53,
                    OnRoute = false
                });
            }
            return scenery;
        }

        public static Vector2 Polar(float degrees, float distance)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * distance;
        }
    }
}
