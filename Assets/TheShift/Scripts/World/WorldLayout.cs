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
        // Waterfall islands: a raised mesa on one side, with one ledge part way up.
        public Vector2 MesaDir = new Vector2(0.68f, 0.73f);
        public int MesaTop = 80;
        public int LedgeTop = 73;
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
        /// <summary>Fill up on blocks before setting out for this waypoint: the stretch to it needs many.</summary>
        public bool StockUp;

        public RouteWaypoint(Vector3 position, bool allowBuild, string label, bool stockUp = false)
        {
            Position = position;
            AllowBuild = allowBuild;
            Label = label;
            StockUp = stockUp;
        }
    }

    /// <summary>A hint shown once, the first time the player stands on an island above a height.</summary>
    public sealed class PlaceHint
    {
        public string Id;
        public string Island;
        public float MinHeight;
        public string Text;
    }

    /// <summary>Everything other systems need to know about the generated world.</summary>
    public sealed class WorldLayout
    {
        public readonly List<IslandSpec> Islands = new List<IslandSpec>();
        public readonly List<WaterfallSpec> Waterfalls = new List<WaterfallSpec>();
        public readonly List<RouteWaypoint> Route = new List<RouteWaypoint>();
        public readonly List<Vector3> CreatureSpawns = new List<Vector3>();
        /// <summary>Name and subtitle shown the first time the player lands on each island, keyed by island name.</summary>
        public readonly Dictionary<string, (string name, string sub)> Banners = new Dictionary<string, (string, string)>();
        public readonly List<PlaceHint> PlaceHints = new List<PlaceHint>();
        public int Level;
        public Vector3 Spawn;
        public float SpawnYaw;
        public Vector3 Beacon;
        /// <summary>The sky whale's loop during the climb, kept well clear of every island (WorldCheck measures it).</summary>
        public Vector3[] WhaleLoop;
        /// <summary>The sky whale's path across the title view.</summary>
        public Vector3[] WhaleTitlePath;
        /// <summary>Loop point the whale is moved to for the screenshot of it, and where to look at it from.</summary>
        public int WhaleShotPoint;
        public Vector3 WhaleShotLook;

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
