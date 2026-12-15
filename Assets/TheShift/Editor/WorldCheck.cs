using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using TheShift.Environment;
using TheShift.World;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TheShift.EditorTools
{
    /// <summary>
    /// Checks on every level of the catalog, generated as the game streams them: one after another, each placed so
    /// that it starts on the previous level's finish and never writing into the previous level's blocks.
    /// Batch: -executeMethod TheShift.EditorTools.WorldCheck.Run (add -streamtest to include the test level).
    /// It reports, per level: placement (start on the previous finish), whether the start, finish and beacon can be
    /// stood on, the route's gaps and rises, blocks on the region's outer faces, overlap with the previous level,
    /// generation and meshing times, how close the sky whale's paths come to any block, and a similarity check
    /// against every earlier level. Lines starting with FAIL need fixing before a level is accepted.
    /// </summary>
    public static class WorldCheck
    {
        // Longest gap the bot (and a player) can clear, edge to edge, by jump kind. From the jump physics:
        // jump 8.4 m/s, gravity 26 m/s², sprint 6.6 m/s, walk 4.6 m/s; with half a block of margin.
        private const float MaxFlatGap = 3.4f;
        private const float MaxRiseGap = 2.6f;
        private const float MaxDropGap = 3.0f;
        // From an ice run-up (GameConfig.IceSpeedFactor times the sprint speed) a jump carries that much further, so
        // slide jumps get the limits above scaled by the same factor and keep the same margin.
        private const float MaxSlideFlatGap = MaxFlatGap * GameConfig.IceSpeedFactor;
        private const float MaxSlideRiseGap = MaxRiseGap * GameConfig.IceSpeedFactor;
        private const float MaxSlideDropGap = MaxDropGap * GameConfig.IceSpeedFactor;
        // A drop leg steps off an edge onto something lower: at least a couple of blocks down, at most this far (no
        // further than a careful player would step off), and no wider than a dropping jump.
        private const float MinDropHeight = 2f;
        private const float MaxDropHeight = 16f;

        private sealed class Generated
        {
            public LevelDefinition Definition;
            public VoxelVolume Volume;
            public WorldLayout Layout;
            public double GenerateMs;
            public double LongestStepMs;
            public double LongestChunkMs;
        }

        private static int _failures;

        [MenuItem("The Shift/Check world")]
        public static void Run()
        {
            _failures = 0;
            LevelCatalog.Reload();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-streamtest") >= 0)
            {
                LevelCatalog.AppendTestLevel();
            }
            var report = new StringBuilder();
            var generated = new List<Generated>();
            foreach (LevelDefinition definition in LevelCatalog.All)
            {
                Generated level = Generate(definition, generated);
                generated.Add(level);
                Check(level, generated, report);
            }
            report.AppendLine(_failures == 0 ? "WORLD CHECK PASSED" : $"WORLD CHECK FAILED: {_failures} problem(s)");
            Debug.Log("[TheShift] World check\n" + report);
        }

        private static void Fail(StringBuilder report, string text)
        {
            _failures++;
            report.AppendLine("   FAIL " + text);
        }

        private static Generated Generate(LevelDefinition definition, List<Generated> earlier)
        {
            Vector3Int size = definition.RegionSize;
            var volume = new VoxelVolume(size.x, size.y, size.z);
            // Only the level before is loaded when a level streams in, so only its blocks are kept clear of.
            Generated previous = earlier.Count > 0 ? earlier[earlier.Count - 1] : null;
            var generator = new WorldGenerator(volume, GameConfig.WorldSeed, definition)
            {
                OccupiedByEarlierLevels = previous == null ? null : (x, y, z) => SolidIn(previous, x, y, z)
            };
            var total = Stopwatch.StartNew();
            var step = Stopwatch.StartNew();
            double longest = 0;
            foreach (object _ in generator.GenerateSteps())
            {
                longest = System.Math.Max(longest, step.Elapsed.TotalMilliseconds);
                step.Restart();
            }
            longest = System.Math.Max(longest, step.Elapsed.TotalMilliseconds);
            total.Stop();
            WorldLayout layout = generator.Result;
            layout.Translate(definition.Origin);

            // Meshing is spread over frames one chunk at a time: the slowest chunk bounds the frame cost.
            var mesher = new ChunkMesher();
            int cs = definition.ChunkSize;
            double longestChunk = 0;
            for (int cy = 0; cy * cs < size.y; cy++)
            {
                if (cy * cs > volume.MaxSolidY + 1)
                {
                    break;
                }
                for (int cz = 0; cz * cs < size.z; cz++)
                {
                    for (int cx = 0; cx * cs < size.x; cx++)
                    {
                        var origin = new Vector3Int(cx * cs, cy * cs, cz * cs);
                        var chunkSize = new Vector3Int(Mathf.Min(cs, size.x - origin.x), Mathf.Min(cs, size.y - origin.y), Mathf.Min(cs, size.z - origin.z));
                        var watch = Stopwatch.StartNew();
                        mesher.Build(volume, origin, chunkSize);
                        longestChunk = System.Math.Max(longestChunk, watch.Elapsed.TotalMilliseconds);
                    }
                }
            }
            return new Generated { Definition = definition, Volume = volume, Layout = layout, GenerateMs = total.Elapsed.TotalMilliseconds, LongestStepMs = longest, LongestChunkMs = longestChunk };
        }

        private static bool SolidIn(Generated level, int x, int y, int z)
        {
            Vector3Int o = level.Definition.Origin;
            return level.Volume.IsSolid(x - o.x, y - o.y, z - o.z);
        }

        private static BlockType BlockIn(List<Generated> levels, int x, int y, int z)
        {
            for (int i = levels.Count - 1; i >= 0; i--)
            {
                Vector3Int o = levels[i].Definition.Origin;
                BlockType b = levels[i].Volume.Get(x - o.x, y - o.y, z - o.z);
                if (b != BlockType.Air)
                {
                    return b;
                }
            }
            return BlockType.Air;
        }

        private static bool Solid(List<Generated> levels, int x, int y, int z)
        {
            return Blocks.IsSolid(BlockIn(levels, x, y, z));
        }

        /// <summary>Feet at this point stand on a solid block with room for the body above it.</summary>
        private static bool Standable(List<Generated> levels, Vector3 feet)
        {
            int x = Mathf.FloorToInt(feet.x);
            int y = Mathf.FloorToInt(feet.y + 0.01f);
            int z = Mathf.FloorToInt(feet.z);
            return Solid(levels, x, y - 1, z) && !Solid(levels, x, y, z) && !Solid(levels, x, y + 1, z);
        }

        private static bool StandableNear(List<Generated> levels, Vector3 feet)
        {
            if (Standable(levels, feet))
            {
                return true;
            }
            for (float dy = -1.5f; dy <= 1.5f; dy += 0.5f)
            {
                for (float dx = -0.6f; dx <= 0.6f; dx += 0.3f)
                {
                    for (float dz = -0.6f; dz <= 0.6f; dz += 0.3f)
                    {
                        if (Standable(levels, feet + new Vector3(dx, dy, dz)))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private static void Check(Generated level, List<Generated> all, StringBuilder report)
        {
            LevelDefinition def = level.Definition;
            WorldLayout layout = level.Layout;
            VoxelVolume volume = level.Volume;
            // What is loaded while this level is climbed: this level and the one before.
            var loaded = new List<Generated>();
            if (all.Count >= 2)
            {
                loaded.Add(all[all.Count - 2]);
            }
            loaded.Add(level);

            int reachable = layout.Islands.FindAll(i => i.Reachable).Count;
            report.AppendLine($"level {def.number} '{def.name}' ({def.generator}): region {def.RegionSize} at {def.Origin}, {reachable} islands on the climb, {layout.Route.Count} route waypoints, {volume.Emitters.Count} glowing blocks, highest block y={volume.MaxSolidY + def.Origin.y}");
            report.AppendLine($"   generation {level.GenerateMs:F0} ms in steps of at most {level.LongestStepMs:F1} ms; slowest {def.ChunkSize}³ chunk meshes in {level.LongestChunkMs:F1} ms");

            // Placement: the level begins exactly where the previous one finished.
            if (all.Count >= 2)
            {
                LevelDefinition previous = all[all.Count - 2].Definition;
                float gap = Vector3.Distance(def.StartWorld, previous.FinishWorld);
                report.AppendLine($"   start {def.StartWorld} vs level {previous.number}'s finish {previous.FinishWorld}: {gap:F3} m apart");
                if (gap > 0.01f)
                {
                    Fail(report, "the start is not the previous level's finish");
                }
            }
            float spawnOff = Vector3.Distance(layout.Spawn, def.StartWorld);
            report.AppendLine($"   spawn {layout.Spawn} ({spawnOff:F3} m from the catalog start), finish {layout.Finish}, beacon {layout.Beacon}");
            if (spawnOff > 0.05f)
            {
                Fail(report, $"the generated spawn is {spawnOff:F2} m from the catalog start: update the catalog");
            }
            if (Vector3.Distance(layout.Finish, def.FinishWorld) > 0.01f)
            {
                Fail(report, "the generated finish is not the catalog finish");
            }
            Vector2 summitXZ = new Vector2(def.SummitWorld.x, def.SummitWorld.z);
            float summitToBeacon = Vector2.Distance(summitXZ, new Vector2(layout.Beacon.x, layout.Beacon.z));
            if (summitToBeacon > 1.5f)
            {
                Fail(report, $"the beacon stands {summitToBeacon:F1} m from the catalog summit");
            }
            if (!Standable(loaded, layout.Spawn))
            {
                Fail(report, "the start cannot be stood on");
            }
            if (!Standable(loaded, layout.Finish))
            {
                Fail(report, "the finish cannot be stood on");
            }
            float finishToBeacon = Vector2.Distance(new Vector2(layout.Finish.x, layout.Finish.z), new Vector2(layout.Beacon.x, layout.Beacon.z));
            report.AppendLine($"   finish is {finishToBeacon:F1} m from the beacon (the summit triggers within {GameConfig.SummitReachRadius} m)");
            if (finishToBeacon < GameConfig.SummitReachRadius + 0.5f)
            {
                Fail(report, "the finish lies inside the summit trigger: the next level would end at once");
            }
            Vector3 trigger = layout.Beacon + new Vector3(1.5f, 0f, 0f);
            int triggerTop = TopSolid(loaded, Mathf.FloorToInt(trigger.x), Mathf.FloorToInt(trigger.z), Mathf.FloorToInt(layout.Beacon.y) + 2);
            if (triggerTop == int.MinValue || triggerTop + 1 < layout.Beacon.y - 2.6f)
            {
                Fail(report, "there is no floor beside the beacon high enough to trigger the summit");
            }

            CheckRoute(level, loaded, report);
            CheckBounds(level, report);
            if (all.Count >= 2)
            {
                int overlap = CountOverlap(all[all.Count - 2], level);
                report.AppendLine($"   cells where this level and the previous both hold a block: {overlap}");
                if (overlap > 0)
                {
                    Fail(report, "this level writes into the previous level's blocks");
                }
            }
            CheckWhale(level, loaded, report);
            for (int i = 0; i < all.Count - 1; i++)
            {
                CompareLevels(all[i], level, report);
            }
        }

        private static int TopSolid(List<Generated> levels, int x, int z, int fromY)
        {
            for (int y = fromY; y > fromY - 200; y--)
            {
                if (Solid(levels, x, y, z))
                {
                    return y;
                }
            }
            return int.MinValue;
        }

        /// <summary>Each stop can be stood on, and each marked jump is short enough, edge to edge, for its rise.</summary>
        private static void CheckRoute(Generated level, List<Generated> loaded, StringBuilder report)
        {
            var route = level.Layout.Route;
            int jumps = 0;
            int builds = 0;
            int slides = 0;
            int climbs = 0;
            int drops = 0;
            int rides = 0;
            float hardest = 0f;
            var lines = new StringBuilder();
            for (int i = 1; i < route.Count; i++)
            {
                RouteWaypoint a = route[i - 1];
                RouteWaypoint b = route[i];
                bool last = i == route.Count - 1;
                // Stops on stretches the player builds across may be in the air until then. Others need ground to
                // stand on within the distance at which a stop counts as reached (0.7 m across, 1.7 m up or down).
                if (!last && !b.AllowBuild && !StandableNear(loaded, b.Position))
                {
                    int x = Mathf.FloorToInt(b.Position.x);
                    int y = Mathf.FloorToInt(b.Position.y + 0.01f);
                    int z = Mathf.FloorToInt(b.Position.z);
                    Fail(report, $"route stop {i} '{b.Label}' at {b.Position} cannot be stood on (below {BlockIn(loaded, x, y - 1, z)}, feet {BlockIn(loaded, x, y, z)}, head {BlockIn(loaded, x, y + 1, z)})");
                }
                if (b.AllowBuild)
                {
                    builds++;
                }
                if (b.Slide)
                {
                    slides++;
                }
                if (b.Climb)
                {
                    climbs++;
                    CheckClimb(loaded, a, b, i, report, lines);
                }
                if (b.Ride)
                {
                    rides++;
                    CheckRide(level, loaded, a, b, i, report, lines);
                }
                if (b.Drop)
                {
                    drops++;
                    float height = a.Position.y - b.Position.y;
                    float dropGap = AirGap(loaded, a.Position, b.Position);
                    lines.AppendLine($"      drop to {i} '{b.Label}': {height:F0} blocks down, gap {dropGap:F1} m (limits {MinDropHeight:F0} to {MaxDropHeight:F0} down, {MaxDropGap:F1} m)");
                    if (height < MinDropHeight || height > MaxDropHeight)
                    {
                        Fail(report, $"drop to stop {i} '{b.Label}' is {height:F1} blocks down, outside {MinDropHeight}..{MaxDropHeight}");
                    }
                    if (dropGap > MaxDropGap)
                    {
                        Fail(report, $"drop to stop {i} '{b.Label}' has a {dropGap:F1} m gap, over the {MaxDropGap:F1} m limit");
                    }
                }
                if (!b.Jump)
                {
                    continue;
                }
                jumps++;
                float rise = Mathf.Round(b.Position.y - a.Position.y);
                float gap = AirGap(loaded, a.Position, b.Position);
                float limit = b.Slide
                    ? (rise >= 0.5f ? MaxSlideRiseGap : (rise <= -0.5f ? MaxSlideDropGap : MaxSlideFlatGap))
                    : (rise >= 0.5f ? MaxRiseGap : (rise <= -0.5f ? MaxDropGap : MaxFlatGap));
                hardest = Mathf.Max(hardest, gap / limit);
                lines.AppendLine($"      {(b.Slide ? "slide jump" : "jump")} to {i} '{b.Label}': gap {gap:F1} m, rise {rise:+0;-0;0} (limit {limit:F1} m)");
                if (rise > 1f)
                {
                    Fail(report, $"jump to stop {i} '{b.Label}' rises {rise} blocks: more than a jump can climb");
                }
                if (gap > limit)
                {
                    Fail(report, $"jump to stop {i} '{b.Label}' has a {gap:F1} m gap, over the {limit:F1} m limit");
                }
            }
            report.AppendLine($"   route: {route.Count - 1} legs, {jumps} jumps, {builds} legs that allow building, {slides} legs on ice, {climbs} climbs, {drops} drops, {rides} lift rides; hardest jump at {hardest * 100f:F0}% of its limit");
            report.Append(lines);
        }

        /// <summary>
        /// A climb leg needs a chain or rope within reach of the line between its stops that runs from about the lower
        /// stop's feet to about the upper stop's floor.
        /// </summary>
        private static void CheckClimb(List<Generated> loaded, RouteWaypoint a, RouteWaypoint b, int index, StringBuilder report, StringBuilder lines)
        {
            const float reach = 1.6f;
            Vector3 from = a.Position;
            Vector3 to = b.Position;
            int minX = Mathf.FloorToInt(Mathf.Min(from.x, to.x) - reach);
            int maxX = Mathf.FloorToInt(Mathf.Max(from.x, to.x) + reach);
            int minZ = Mathf.FloorToInt(Mathf.Min(from.z, to.z) - reach);
            int maxZ = Mathf.FloorToInt(Mathf.Max(from.z, to.z) + reach);
            int lowY = Mathf.FloorToInt(Mathf.Min(from.y, to.y)) - 2;
            int highY = Mathf.FloorToInt(Mathf.Max(from.y, to.y)) + 1;
            int bottom = int.MaxValue;
            int top = int.MinValue;
            Vector2 flatFrom = new Vector2(from.x, from.z);
            Vector2 flatTo = new Vector2(to.x, to.z);
            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (SegmentDistance(new Vector2(x + 0.5f, z + 0.5f), flatFrom, flatTo) > reach)
                    {
                        continue;
                    }
                    for (int y = lowY; y <= highY; y++)
                    {
                        if (Blocks.IsClimbable(BlockIn(loaded, x, y, z)))
                        {
                            bottom = Mathf.Min(bottom, y);
                            top = Mathf.Max(top, y);
                        }
                    }
                }
            }
            float rise = to.y - from.y;
            if (bottom == int.MaxValue)
            {
                Fail(report, $"climb to stop {index} '{b.Label}' has no chain or rope within {reach} m of the way");
                return;
            }
            lines.AppendLine($"      climb to {index} '{b.Label}': {rise:F0} blocks up a chain or rope from y={bottom} to y={top}");
            if (bottom > Mathf.FloorToInt(from.y) + 1 || top < Mathf.FloorToInt(to.y) - 2)
            {
                Fail(report, $"climb to stop {index} '{b.Label}' needs a chain from y={Mathf.FloorToInt(from.y) + 1} to y={Mathf.FloorToInt(to.y) - 2}, but it runs {bottom}..{top}");
            }
        }

        /// <summary>
        /// A ride leg needs a lift beside its lower stop whose deck stops level with that floor and, at the top, level
        /// with the upper stop's floor, close enough to step off; and its shaft must be clear the whole way up.
        /// </summary>
        private static void CheckRide(Generated level, List<Generated> loaded, RouteWaypoint a, RouteWaypoint b, int index, StringBuilder report, StringBuilder lines)
        {
            LiftSpec lift = null;
            float nearest = float.MaxValue;
            foreach (LiftSpec spec in level.Layout.Lifts)
            {
                float d = FootprintDistance(spec, a.Position);
                if (d < nearest)
                {
                    nearest = d;
                    lift = spec;
                }
            }
            if (lift == null || nearest > 2.5f)
            {
                Fail(report, $"ride to stop {index} '{b.Label}' has no lift within 2.5 m of stop {index - 1}");
                return;
            }
            float boardFloor = a.Position.y - 0.02f;
            float leaveFloor = b.Position.y - 0.02f;
            float leaveDistance = FootprintDistance(lift, b.Position);
            lines.AppendLine($"      ride to {index} '{b.Label}' on lift '{lift.Name}': deck {lift.BottomTop:F0} to {lift.TopTop:F0}, floors {boardFloor:F0} and {leaveFloor:F0}, {Lift.PeriodSeconds(lift):F0} s round trip");
            if (Mathf.Abs(lift.BottomTop - boardFloor) > 0.6f || Mathf.Abs(lift.TopTop - leaveFloor) > 0.6f)
            {
                Fail(report, $"ride to stop {index} '{b.Label}': lift '{lift.Name}' stops at {lift.BottomTop}..{lift.TopTop}, not level with the floors {boardFloor:F1} and {leaveFloor:F1}");
            }
            if (leaveDistance > 2.5f)
            {
                Fail(report, $"ride to stop {index} '{b.Label}' is {leaveDistance:F1} m from lift '{lift.Name}' (most 2.5 m)");
            }
            int lowY = Mathf.FloorToInt(Mathf.Min(lift.BottomTop, lift.TopTop)) - 1;
            int highY = Mathf.CeilToInt(Mathf.Max(lift.BottomTop, lift.TopTop)) + 2;
            for (int x = lift.Corner.x; x < lift.Corner.x + lift.SizeX; x++)
            {
                for (int z = lift.Corner.z; z < lift.Corner.z + lift.SizeZ; z++)
                {
                    for (int y = lowY; y <= highY; y++)
                    {
                        if (Blocks.IsSolid(BlockIn(loaded, x, y, z)))
                        {
                            Fail(report, $"lift '{lift.Name}' shaft is blocked by {BlockIn(loaded, x, y, z)} at ({x}, {y}, {z})");
                            return;
                        }
                    }
                }
            }
        }

        /// <summary>How far a point is from a lift's footprint across the ground (0 when above it).</summary>
        private static float FootprintDistance(LiftSpec lift, Vector3 p)
        {
            float dx = Mathf.Max(0f, Mathf.Max(lift.Corner.x - p.x, p.x - (lift.Corner.x + lift.SizeX)));
            float dz = Mathf.Max(0f, Mathf.Max(lift.Corner.z - p.z, p.z - (lift.Corner.z + lift.SizeZ)));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>The longest stretch along the straight line between two stops with nothing to stand on.</summary>
        private static float AirGap(List<Generated> loaded, Vector3 from, Vector3 to)
        {
            Vector3 flat = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float length = flat.magnitude;
            int lowFeet = Mathf.FloorToInt(Mathf.Min(from.y, to.y) + 0.01f);
            int highFeet = Mathf.FloorToInt(Mathf.Max(from.y, to.y) + 0.01f);
            float run = 0f;
            float longest = 0f;
            const float step = 0.1f;
            for (float t = 0f; t <= length; t += step)
            {
                Vector3 p = from + flat.normalized * t;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.z);
                bool support = false;
                for (int y = lowFeet - 1; y <= highFeet - 1 && !support; y++)
                {
                    support = Solid(loaded, x, y, z);
                }
                run = support ? 0f : run + step;
                longest = Mathf.Max(longest, run);
            }
            return longest;
        }

        /// <summary>Blocks on the outer faces of the region mean an island was cut off by the box.</summary>
        private static void CheckBounds(Generated level, StringBuilder report)
        {
            VoxelVolume v = level.Volume;
            int faces = 0;
            for (int x = 0; x < v.SizeX; x++)
            {
                for (int y = 0; y < v.SizeY; y++)
                {
                    for (int z = 0; z < v.SizeZ; z++)
                    {
                        bool onFace = x == 0 || z == 0 || x == v.SizeX - 1 || z == v.SizeZ - 1 || y == v.SizeY - 1;
                        if (onFace && v.IsSolid(x, y, z))
                        {
                            faces++;
                        }
                        if (!onFace && z == 1)
                        {
                            z = v.SizeZ - 2;
                        }
                    }
                }
            }
            report.AppendLine($"   blocks on the region's outer faces: {faces}");
            if (faces > 0)
            {
                Fail(report, "islands are cut off by the region's box: enlarge regionSize or move them in");
            }
        }

        private static int CountOverlap(Generated previous, Generated level)
        {
            VoxelVolume v = level.Volume;
            Vector3Int o = level.Definition.Origin;
            int overlap = 0;
            for (int x = 0; x < v.SizeX; x++)
            {
                for (int y = 0; y < v.SizeY; y++)
                {
                    for (int z = 0; z < v.SizeZ; z++)
                    {
                        if (v.Get(x, y, z) != BlockType.Air && SolidIn(previous, x + o.x, y + o.y, z + o.z))
                        {
                            overlap++;
                        }
                    }
                }
            }
            return overlap;
        }

        private static void CheckWhale(Generated level, List<Generated> loaded, StringBuilder report)
        {
            WorldLayout layout = level.Layout;
            foreach (bool title in new[] { false, true })
            {
                var samples = WhaleController.SamplePath(title ? layout.WhaleTitlePath : layout.WhaleLoop, 24);
                float closest = float.MaxValue;
                Vector3 at = Vector3.zero;
                foreach (var p in samples)
                {
                    float d = Clearance(loaded, p, 24);
                    if (d < closest)
                    {
                        closest = d;
                        at = p;
                    }
                }
                report.AppendLine($"   whale {(title ? "title" : "loop")} path: closest block {closest:F1} m at {at}");
                if (closest < 6f)
                {
                    Fail(report, $"the whale's {(title ? "title" : "loop")} path passes within {closest:F1} m of a block");
                }
            }
        }

        private static float Clearance(List<Generated> loaded, Vector3 p, int radius)
        {
            int cx = Mathf.FloorToInt(p.x);
            int cy = Mathf.FloorToInt(p.y);
            int cz = Mathf.FloorToInt(p.z);
            float best = radius;
            for (int y = cy - radius; y <= cy + radius; y++)
            {
                for (int z = cz - radius; z <= cz + radius; z++)
                {
                    for (int x = cx - radius; x <= cx + radius; x++)
                    {
                        if (!Solid(loaded, x, y, z))
                        {
                            continue;
                        }
                        float d = Vector3.Distance(p, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
                        if (d < best)
                        {
                            best = d;
                        }
                    }
                }
            }
            return best;
        }

        // ---------------------------------------------------------------- similarity

        /// <summary>Numbers that describe how a level looks and plays, for comparing it with earlier levels.</summary>
        private sealed class Signature
        {
            public float[] Surface = new float[(int)BlockType.Count];
            public float[] Material = new float[(int)BlockType.Count];
            public float Verticality;
            public float MeanIslandRadius;
            public Color Palette;
            /// <summary>Legs that are jumps, built across, slid on ice, climbed up chains and dropped: what the climb asks for.</summary>
            public float[] Maneuvers = new float[6];
        }

        private static Signature Describe(Generated level)
        {
            var sig = new Signature();
            VoxelVolume v = level.Volume;
            int columns = 0;
            int minY = int.MaxValue;
            int maxY = int.MinValue;
            for (int x = 0; x < v.SizeX; x++)
            {
                for (int z = 0; z < v.SizeZ; z++)
                {
                    bool top = true;
                    for (int y = v.SizeY - 1; y >= 0; y--)
                    {
                        BlockType b = v.Get(x, y, z);
                        if (b == BlockType.Air)
                        {
                            continue;
                        }
                        sig.Material[(int)b]++;
                        if (top && Blocks.IsSolid(b))
                        {
                            sig.Surface[(int)b]++;
                            columns++;
                            top = false;
                        }
                        if (Blocks.IsSolid(b))
                        {
                            minY = Mathf.Min(minY, y);
                            maxY = Mathf.Max(maxY, y);
                        }
                    }
                }
            }
            // Height of the solid mass against the width of its footprint: tall, thin worlds score high.
            sig.Verticality = columns > 0 ? (maxY - minY + 1) / Mathf.Sqrt(columns) : 0f;
            float radius = 0f;
            int islands = 0;
            foreach (var island in level.Layout.Islands)
            {
                if (island.Reachable)
                {
                    radius += island.Radius;
                    islands++;
                }
            }
            sig.MeanIslandRadius = islands > 0 ? radius / islands : 0f;
            // The palette: the average colour of the surfaces seen from above, weighted by how much of each there is.
            Color sum = Color.clear;
            float weight = 0f;
            for (int t = 0; t < sig.Surface.Length; t++)
            {
                if (sig.Surface[t] > 0f)
                {
                    sum += Blocks.Get((BlockType)t).ParticleColor * sig.Surface[t];
                    weight += sig.Surface[t];
                }
            }
            sig.Palette = weight > 0f ? sum / weight : Color.black;
            foreach (var wp in level.Layout.Route)
            {
                if (wp.Ride)
                {
                    sig.Maneuvers[5]++;
                }
                else if (wp.Climb)
                {
                    sig.Maneuvers[3]++;
                }
                else if (wp.Drop)
                {
                    sig.Maneuvers[4]++;
                }
                else if (wp.Slide)
                {
                    sig.Maneuvers[2]++;
                }
                else if (wp.Jump)
                {
                    sig.Maneuvers[0]++;
                }
                else if (wp.AllowBuild)
                {
                    sig.Maneuvers[1]++;
                }
            }
            return sig;
        }

        private static float Cosine(float[] a, float[] b)
        {
            double dot = 0;
            double na = 0;
            double nb = 0;
            for (int i = 0; i < a.Length; i++)
            {
                dot += a[i] * b[i];
                na += a[i] * a[i];
                nb += b[i] * b[i];
            }
            return na > 0 && nb > 0 ? (float)(dot / System.Math.Sqrt(na * nb)) : 0f;
        }

        private static float Sq(float v)
        {
            return v * v;
        }

        private static float Ratio(float a, float b)
        {
            return a > 0f && b > 0f ? Mathf.Max(a, b) / Mathf.Min(a, b) : float.PositiveInfinity;
        }

        /// <summary>
        /// The similarity check of the level playbook: a new level must differ from every earlier one in its maneuver
        /// mix and in at least four of the six measures: surface materials, all materials, palette, verticality,
        /// island size and the maneuver mix.
        /// </summary>
        private static void CompareLevels(Generated earlier, Generated level, StringBuilder report)
        {
            Signature a = Describe(earlier);
            Signature b = Describe(level);
            float surface = Cosine(a.Surface, b.Surface);
            float material = Cosine(a.Material, b.Material);
            float vertical = Ratio(a.Verticality, b.Verticality);
            float radius = Ratio(a.MeanIslandRadius, b.MeanIslandRadius);
            float maneuver = Cosine(a.Maneuvers, b.Maneuvers);
            float palette = Mathf.Sqrt(Sq(a.Palette.r - b.Palette.r) + Sq(a.Palette.g - b.Palette.g) + Sq(a.Palette.b - b.Palette.b));
            int different = 0;
            different += palette > 0.15f ? 1 : 0;
            different += surface < 0.5f ? 1 : 0;
            different += material < 0.5f ? 1 : 0;
            different += vertical > 1.4f ? 1 : 0;
            different += radius > 1.5f ? 1 : 0;
            different += maneuver < 0.7f ? 1 : 0;
            bool pass = different >= 4 && maneuver < 0.7f;
            report.AppendLine($"   similarity to level {earlier.Definition.number}: surface materials cosine {surface:F2} (differs below 0.50), all materials cosine {material:F2} (below 0.50), palette #{ColorUtility.ToHtmlStringRGB(a.Palette)} vs #{ColorUtility.ToHtmlStringRGB(b.Palette)} (distance {palette:F2}, differs above 0.15), verticality {a.Verticality:F2} vs {b.Verticality:F2} (ratio {vertical:F2}, differs above 1.40), island radius {a.MeanIslandRadius:F1} vs {b.MeanIslandRadius:F1} (ratio {radius:F2}, above 1.50), maneuver mix cosine {maneuver:F2} (below 0.70, required): differs in {different} of 6, {(pass ? "PASS" : "FAIL")}");
            if (!pass && level.Definition.generator != "ProvingGround")
            {
                Fail(report, $"level {level.Definition.number} is too similar to level {earlier.Definition.number}");
            }
        }
    }
}
