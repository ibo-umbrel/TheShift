using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    public enum IslandStyle
    {
        Meadow,
        Terraced,
        Waterfall,
        Spire,
        Garden,
        Summit,
        Wild,
        Stone
    }

    public sealed class IslandSpec
    {
        public string Name;
        public Vector2 Center;
        public int Top;
        public float Radius;
        public float Depth;
        public float Profile = 1.4f;
        public float Hills = 2f;
        public IslandStyle Style;
        public int Seed;
        public Vector2 SlopeDir;
        public float Slope;
        public int Terrace;
        public int Trees;
        public bool Reachable;
        public Vector3 Checkpoint;
    }

    public sealed class WaterfallSpec
    {
        public Vector3 Lip;
        public Vector3 Outward;
        public float Width;
        public float BottomY;
        public bool IntoClouds;
    }

    public sealed class RouteWaypoint
    {
        public Vector3 Position;
        public bool AllowBuild;
        public string Label;

        public RouteWaypoint(Vector3 position, bool allowBuild, string label)
        {
            Position = position;
            AllowBuild = allowBuild;
            Label = label;
        }
    }

    /// <summary>Everything other systems need to know about the generated world.</summary>
    public sealed class WorldLayout
    {
        public readonly List<IslandSpec> Islands = new List<IslandSpec>();
        public readonly List<WaterfallSpec> Waterfalls = new List<WaterfallSpec>();
        public readonly List<RouteWaypoint> Route = new List<RouteWaypoint>();
        public readonly List<Vector3> CreatureSpawns = new List<Vector3>();
        public Vector3 Spawn;
        public float SpawnYaw;
        public Vector3 Beacon;

        public IslandSpec Find(string name)
        {
            foreach (var island in Islands)
            {
                if (island.Name == name)
                {
                    return island;
                }
            }
            return null;
        }

        /// <summary>The reachable island whose footprint contains this point, or null.</summary>
        public IslandSpec IslandAt(Vector3 position)
        {
            IslandSpec best = null;
            float bestScore = float.MaxValue;
            foreach (var island in Islands)
            {
                if (!island.Reachable)
                {
                    continue;
                }
                float d = Vector2.Distance(new Vector2(position.x, position.z), island.Center) / (island.Radius + 3f);
                if (d < 1f && d < bestScore)
                {
                    bestScore = d;
                    best = island;
                }
            }
            return best;
        }
    }
}
