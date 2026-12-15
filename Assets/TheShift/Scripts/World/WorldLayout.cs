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

    /// <summary>
    /// A lift: a flat platform that rides up and down a shaft on a fixed timetable, never stopping for the player.
    /// Its corner, size and heights are in blocks; BottomTop and TopTop are the heights of its top surface (where feet
    /// stand) at each end of its travel.
    /// </summary>
    public sealed class LiftSpec
    {
        public string Name;
        public Vector3Int Corner;
        public int SizeX = 3;
        public int SizeZ = 3;
        public float BottomTop;
        public float TopTop;
        /// <summary>Seconds into the timetable at time zero, so lifts in a row do not move in step.</summary>
        public float Phase;
    }

    public sealed class RouteWaypoint
    {
        public Vector3 Position;
        public bool AllowBuild;
        public string Label;
        /// <summary>Fill up on blocks before setting out for this waypoint: the stretch to it needs many.</summary>
        public bool StockUp;
        /// <summary>There is a gap on the way to this waypoint that is meant to be jumped, not bridged.</summary>
        public bool Jump;
        /// <summary>
        /// The way to this waypoint is on slippery ice: run it at full speed and keep the momentum. With Jump, the gap
        /// is meant to be cleared with an ice run-up, longer than a jump from normal ground could reach.
        /// </summary>
        public bool Slide;
        /// <summary>The way to this waypoint is up a chain or rope: climbed, not walked.</summary>
        public bool Climb;
        /// <summary>The way to this waypoint steps off an edge onto something lower: a drop, not a jump.</summary>
        public bool Drop;
        /// <summary>The way to this waypoint is on a lift: step on at the bottom, ride up, step off at the top.</summary>
        public bool Ride;

        public RouteWaypoint(Vector3 position, bool allowBuild, string label, bool stockUp = false)
        {
            Position = position;
            AllowBuild = allowBuild;
            Label = label;
            StockUp = stockUp;
        }
    }

    /// <summary>What a screenshot view needs set up besides the camera.</summary>
    public enum ViewKind
    {
        Plain,
        /// <summary>Moves the sky whale to WhaleShotPoint first.</summary>
        Whale,
        /// <summary>Stands in front of the level's first tuft creature, wherever it has wandered.</summary>
        Tuft
    }

    /// <summary>A named view of a level for the screenshot tours: where to stand, where to look and at what time.</summary>
    public sealed class ViewSpot
    {
        public string Name;
        public Vector3 Feet;
        public Vector3 LookAt;
        public float TimeOfDay = 0.04f;
        /// <summary>Degrees added to the pitch that looking at LookAt gives.</summary>
        public float PitchOffset;
        public ViewKind Kind;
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
        public readonly List<LiftSpec> Lifts = new List<LiftSpec>();
        public readonly List<RouteWaypoint> Route = new List<RouteWaypoint>();
        public readonly List<Vector3> CreatureSpawns = new List<Vector3>();
        /// <summary>Name and subtitle shown the first time the player lands on each island, keyed by island name.</summary>
        public readonly Dictionary<string, (string name, string sub)> Banners = new Dictionary<string, (string, string)>();
        public readonly List<PlaceHint> PlaceHints = new List<PlaceHint>();
        /// <summary>Named views for the screenshot tours, in the order they are taken.</summary>
        public readonly List<ViewSpot> Views = new List<ViewSpot>();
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
        /// <summary>Where the level's finish checkpoint faces: towards the next level's first stretch.</summary>
        public Vector3 Finish;
        public float FinishYaw;

        /// <summary>
        /// Moves everything from the level's own region coordinates into the world, once the region's place in the
        /// continuous world is known. Waterfalls into the clouds keep their absolute bottom.
        /// </summary>
        public void Translate(Vector3Int offset)
        {
            if (offset == Vector3Int.zero)
            {
                return;
            }
            Vector3 o = offset;
            var flat = new Vector2(offset.x, offset.z);
            foreach (var island in Islands)
            {
                island.Center += flat;
                island.Top += offset.y;
                island.MesaTop += offset.y;
                island.LedgeTop += offset.y;
                island.Checkpoint += o;
            }
            foreach (var fall in Waterfalls)
            {
                fall.Lip += o;
                if (!fall.IntoClouds)
                {
                    fall.BottomY += offset.y;
                }
            }
            foreach (var waypoint in Route)
            {
                waypoint.Position += o;
            }
            foreach (var lift in Lifts)
            {
                lift.Corner += offset;
                lift.BottomTop += offset.y;
                lift.TopTop += offset.y;
            }
            for (int i = 0; i < CreatureSpawns.Count; i++)
            {
                CreatureSpawns[i] += o;
            }
            foreach (var hint in PlaceHints)
            {
                hint.MinHeight += offset.y;
            }
            foreach (var view in Views)
            {
                view.Feet += o;
                view.LookAt += o;
            }
            Spawn += o;
            Beacon += o;
            Finish += o;
            WhaleShotLook += o;
            Shift(WhaleLoop, o);
            Shift(WhaleTitlePath, o);
        }

        private static void Shift(Vector3[] points, Vector3 offset)
        {
            if (points == null)
            {
                return;
            }
            for (int i = 0; i < points.Length; i++)
            {
                points[i] += offset;
            }
        }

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
