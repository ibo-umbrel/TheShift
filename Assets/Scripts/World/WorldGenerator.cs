using System.Collections.Generic;
using Dawnreach.Core;
using UnityEngine;

namespace Dawnreach.World
{
    /// <summary>Everything the rest of the game needs to know about the generated world.</summary>
    public class WorldLayout
    {
        public List<Island> Route;
        public List<Island> Scenery;
        public Vector3 SpawnPosition;
        public float SpawnYaw;
        public Vector3 BeaconPosition;
        public readonly List<Vector3> LanternPositions = new List<Vector3>();
        public readonly List<Vector3> WaterfallTops = new List<Vector3>();
        public readonly List<Vector3> CritterSpawns = new List<Vector3>();
        public Island Summit => Route[Route.Count - 1];
    }

    public class WorldGenerator
    {
        public const int CloudLevel = 4;

        private readonly VoxelWorld world;
        private WorldLayout layout;

        public WorldGenerator(VoxelWorld world)
        {
            this.world = world;
        }

        public WorldLayout Generate()
        {
            layout = new WorldLayout();
            layout.Route = IslandLayout.BuildRoute();
            layout.Scenery = IslandLayout.BuildScenery(layout.Route, layout.Route[layout.Route.Count - 1].Centre);

            foreach (Island island in layout.Route) BuildIsland(island);
            foreach (Island island in layout.Scenery) BuildIsland(island);

            for (int i = 0; i < layout.Route.Count; i++) DecorateRouteIsland(layout.Route[i], i);
            foreach (Island island in layout.Scenery) DecorateScenery(island);

            PlaceBridgeLanterns();
            ComputeSpawn();

            // Scenery first so the route islands (and the cave) are lit last and win any overlap.
            foreach (Island island in layout.Scenery) AddLightRegion(island);
            foreach (Island island in layout.Route)
            {
                if (island.Biome != IslandBiome.CrystalCave) AddLightRegion(island);
            }
            foreach (Island island in layout.Route)
            {
                if (island.Biome == IslandBiome.CrystalCave) AddLightRegion(island);
            }
            return layout;
        }

        private void AddLightRegion(Island island)
        {
            int margin = 7;
            int r = Mathf.CeilToInt(island.Radius * 1.25f) + margin;
            int x0 = Mathf.FloorToInt(island.Centre.x) - r;
            int z0 = Mathf.FloorToInt(island.Centre.y) - r;
            int top = island.Biome == IslandBiome.Summit ? IslandLayout.SummitPlatformY + 6 : island.MaxY + 10;
            world.AddLightRegion(new BoundsInt(x0, island.MinY - margin, z0, r * 2, top - island.MinY + margin + margin, r * 2));
        }

        // ---------- terrain ----------

        private float EdgeRadius(Island island, float x, float z)
        {
            float n = Noise.Fbm2D(x * 0.09f, z * 0.09f, island.Seed, 3);
            return island.Radius * (0.84f + 0.34f * n);
        }

        /// <summary>Top surface height: a ramp from the entry side to the exit side, with gentle bumps.</summary>
        private float TopHeight(Island island, float x, float z)
        {
            Vector2 p = new Vector2(x, z) - island.Centre;
            Vector2 axis = island.ExitDirection - island.EntryDirection;
            axis = axis.sqrMagnitude < 0.01f ? island.ExitDirection : axis.normalized;
            float s = Mathf.Clamp01(0.5f + 0.5f * Vector2.Dot(p, axis) / (island.Radius * 0.85f));
            s = s * s * (3f - 2f * s);
            // The cave island's entry is a cave mouth low in its cliff; its top starts much higher.
            int terrainEntry = island.Biome == IslandBiome.CrystalCave ? island.EntryHeight + 14 : island.EntryHeight;
            float h = Mathf.Lerp(terrainEntry, island.ExitHeight, s);
            float bumps = (Noise.Fbm2D(x * 0.07f, z * 0.07f, island.Seed + 5, 2) - 0.5f) * 2.4f;
            // Keep the landing spots flat and predictable.
            float landing = Mathf.Min(DistanceToLanding(island, p, island.EntryDirection), DistanceToLanding(island, p, island.ExitDirection));
            bumps *= Mathf.Clamp01((landing - 2f) / 5f);
            return h + bumps;
        }

        private static float DistanceToLanding(Island island, Vector2 local, Vector2 direction)
        {
            return Vector2.Distance(local, direction * island.Radius * 0.9f);
        }

        private BlockType StrataAt(Island island, int x, int y, int z)
        {
            float warp = Noise.Value3D(x * 0.08f, y * 0.05f, z * 0.08f, island.Seed + 9) * 3f;
            int band = Mathf.FloorToInt((y + warp) / (island.Biome == IslandBiome.Strata ? 2.5f : 3.5f));
            int pattern = ((band % 7) + 7) % 7;
            switch (island.Biome)
            {
                case IslandBiome.Strata:
                    return pattern switch { 0 => BlockType.Sandstone, 1 => BlockType.Clay, 2 => BlockType.Sandstone, 3 => BlockType.Stone, 4 => BlockType.Sandstone, 5 => BlockType.Slate, _ => BlockType.Clay };
                case IslandBiome.CrystalCave:
                case IslandBiome.Perch:
                case IslandBiome.DecorRock:
                    return pattern switch { 0 => BlockType.Slate, 1 => BlockType.Stone, 2 => BlockType.Slate, 3 => BlockType.Stone, 4 => BlockType.Slate, 5 => BlockType.Sandstone, _ => BlockType.Stone };
                case IslandBiome.Summit:
                    return pattern switch { 0 => BlockType.Stone, 1 => BlockType.Sandstone, 2 => BlockType.Stone, 3 => BlockType.Slate, 4 => BlockType.Stone, 5 => BlockType.Sandstone, _ => BlockType.Stone };
                default:
                    return pattern switch { 0 => BlockType.Stone, 1 => BlockType.Sandstone, 2 => BlockType.Stone, 3 => BlockType.Clay, 4 => BlockType.Stone, 5 => BlockType.Sandstone, _ => BlockType.Slate };
            }
        }

        private void BuildIsland(Island island)
        {
            int reach = Mathf.CeilToInt(island.Radius * 1.25f) + 2;
            int cx = Mathf.RoundToInt(island.Centre.x);
            int cz = Mathf.RoundToInt(island.Centre.y);
            island.MinY = int.MaxValue;
            island.MaxY = int.MinValue;
            bool grassy = island.Biome != IslandBiome.DecorRock && island.Biome != IslandBiome.Perch;

            for (int z = cz - reach; z <= cz + reach; z++)
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                float edge = EdgeRadius(island, x, z);
                float d = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), island.Centre);
                if (d >= edge) continue;
                float t = d / edge;
                int top = Mathf.RoundToInt(TopHeight(island, x, z) - Mathf.Max(0f, t - 0.88f) * 8f);
                // Inverted cone underneath, with dangling spurs.
                float depthNoise = 0.7f + 0.6f * Noise.Fbm2D(x * 0.13f, z * 0.13f, island.Seed + 3, 3);
                float profile = island.Biome == IslandBiome.CrystalCave ? 0.45f : 1.4f;
                float depth = 3f + island.Thickness * Mathf.Pow(1f - t, profile) * depthNoise;
                if (Noise.Hash01(x, 0, z, island.Seed) > 0.93f) depth += 3f + Noise.Hash01(x, 1, z, island.Seed) * 7f * (1f - t);
                int bottom = Mathf.RoundToInt(top - depth);

                for (int y = bottom; y <= top; y++)
                {
                    int fromTop = top - y;
                    BlockType block;
                    if (fromTop == 0)
                    {
                        block = grassy ? BlockType.Grass : (island.Biome == IslandBiome.Perch ? BlockType.MossStone : BlockType.Stone);
                        if (island.Biome == IslandBiome.Strata && Noise.Value2D(x * 0.2f, z * 0.2f, island.Seed + 1) > 0.62f) block = BlockType.Sandstone;
                    }
                    else if (fromTop <= 2 + (int)(Noise.Hash01(x, y, z, 4) * 2f) && grassy)
                    {
                        block = BlockType.Dirt;
                    }
                    else
                    {
                        block = StrataAt(island, x, y, z);
                        if (y < top - 4 && Noise.Value3D(x * 0.2f, y * 0.2f, z * 0.2f, island.Seed + 11) > 0.74f) block = BlockType.MossStone;
                    }
                    world.SetBlockRaw(x, y, z, block);
                }
                island.MinY = Mathf.Min(island.MinY, bottom);
                island.MaxY = Mathf.Max(island.MaxY, top);

                // Vines hang from the rim's underside.
                if (t > 0.7f && Noise.Hash01(x, 7, z, island.Seed) > 0.8f)
                {
                    int length = 2 + (int)(Noise.Hash01(x, 8, z, island.Seed) * 6f);
                    for (int k = 1; k <= length; k++) world.SetBlockRawIfAir(x, bottom - k, z, BlockType.Vines);
                }
            }

            island.EntryRim = FindRim(island, island.EntryDirection);
            island.ExitRim = FindRim(island, island.ExitDirection);
        }

        /// <summary>Last top cell (standing position) on a line from the centre outwards.</summary>
        private Vector3Int FindRim(Island island, Vector2 direction)
        {
            Vector3Int best = new Vector3Int(Mathf.RoundToInt(island.Centre.x), island.EntryHeight + 1, Mathf.RoundToInt(island.Centre.y));
            for (float r = 0; r < island.Radius * 1.4f; r += 0.5f)
            {
                Vector2 p = island.Centre + direction * r;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                int ground = world.FindGround(x, z, VoxelWorld.SizeY - 1);
                if (ground < 0 || ground < island.EntryHeight - 12) break;
                best = new Vector3Int(x, ground + 1, z);
            }
            return best;
        }

        private int SurfaceY(int x, int z) => world.FindGround(x, z, VoxelWorld.SizeY - 1);

        // ---------- decoration ----------

        private void DecorateRouteIsland(Island island, int index)
        {
            switch (island.Biome)
            {
                case IslandBiome.Meadow:
                    ScatterTrees(island, 6, 5);
                    ScatterPlants(island, 0.32f, 0.08f);
                    AddPond(island, island.Centre + Rotate(island.ExitDirection, 100f) * island.Radius * 0.45f, 3, true);
                    AddCritterSpawns(island, 3);
                    break;
                case IslandBiome.Strata:
                    ScatterTrees(island, 1, 4);
                    ScatterPlants(island, 0.15f, 0.03f);
                    break;
                case IslandBiome.Waterfall:
                    AddPond(island, island.Centre + Rotate(island.ExitDirection, 70f) * island.Radius * 0.2f, 5, true);
                    ScatterTrees(island, 3, 5);
                    ScatterPlants(island, 0.28f, 0.06f);
                    AddCritterSpawns(island, 2);
                    break;
                case IslandBiome.CrystalCave:
                    CarveCrystalCave(island);
                    ScatterTrees(island, 2, 4);
                    ScatterPlants(island, 0.2f, 0.02f);
                    break;
                case IslandBiome.Ruins:
                    BuildRuins(island);
                    ScatterTrees(island, 2, 4);
                    ScatterPlants(island, 0.25f, 0.1f);
                    AddCritterSpawns(island, 2);
                    break;
                case IslandBiome.Perch:
                    BuildTree(Mathf.RoundToInt(island.Centre.x - island.ExitDirection.x * 2f), Mathf.RoundToInt(island.Centre.y - island.ExitDirection.y * 2f), 7, 3, island.Seed);
                    ScatterPlants(island, 0.1f, 0.0f);
                    break;
                case IslandBiome.Summit:
                    BuildSummit(island);
                    break;
            }
            BuildRouteWaypoints(island);
        }

        private void DecorateScenery(Island island)
        {
            if (island.Biome == IslandBiome.DecorGreen)
            {
                ScatterTrees(island, Mathf.Max(1, (int)(island.Radius / 3f)), 3);
                ScatterPlants(island, 0.25f, 0.06f);
                if (island.Radius >= 9) AddPond(island, island.Centre, 3, true);
            }
            else
            {
                ScatterPlants(island, 0.06f, 0f);
                if (Noise.Hash01(island.Seed, 1, 2, 3) > 0.5f) AddCrystalOutcrop(island);
            }
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        private bool NearLanding(Island island, int x, int z, float clearance)
        {
            Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
            Vector2 entry = new Vector2(island.EntryRim.x + 0.5f, island.EntryRim.z + 0.5f);
            Vector2 exit = new Vector2(island.ExitRim.x + 0.5f, island.ExitRim.z + 0.5f);
            if (Vector2.Distance(p, entry) < clearance || Vector2.Distance(p, exit) < clearance) return true;
            // Keep the straight walk across the island clear as well.
            Vector2 along = exit - entry;
            float t = Mathf.Clamp01(Vector2.Dot(p - entry, along) / Mathf.Max(0.01f, along.sqrMagnitude));
            return Vector2.Distance(p, entry + along * t) < clearance * 0.55f;
        }

        private void ScatterTrees(Island island, int count, int maxHeight)
        {
            int placed = 0;
            for (int attempt = 0; attempt < count * 12 && placed < count; attempt++)
            {
                float angle = Noise.Hash01(attempt, 1, 0, island.Seed + 50) * 360f;
                float dist = Mathf.Sqrt(Noise.Hash01(attempt, 2, 0, island.Seed + 50)) * island.Radius * 0.72f;
                Vector2 p = island.Centre + IslandLayout.Polar(angle, dist);
                int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.y);
                if (island.OnRoute && NearLanding(island, x, z, 4.5f)) continue;
                int ground = SurfaceY(x, z);
                if (ground < 0 || world.GetBlock(x, ground, z) != (byte)BlockType.Grass) continue;
                int height = 4 + (int)(Noise.Hash01(attempt, 3, 0, island.Seed) * (maxHeight - 3));
                BuildTree(x, z, height, height >= 6 ? 3 : 2, island.Seed + attempt);
                placed++;
            }
        }

        private void BuildTree(int x, int z, int height, int canopy, int seed)
        {
            int ground = SurfaceY(x, z);
            if (ground < 0) return;
            world.SetBlockRaw(x, ground, z, BlockType.Dirt);
            for (int y = 1; y <= height; y++) world.SetBlockRaw(x, ground + y, z, BlockType.Log);
            int top = ground + height;
            for (int dy = -canopy + 1; dy <= canopy; dy++)
            for (int dz = -canopy - 1; dz <= canopy + 1; dz++)
            for (int dx = -canopy - 1; dx <= canopy + 1; dx++)
            {
                float d = new Vector3(dx, dy * 1.3f, dz).magnitude;
                float limit = canopy + 0.6f + (Noise.Hash01(x + dx, top + dy, z + dz, seed) - 0.5f) * 1.1f;
                if (d > limit) continue;
                world.SetBlockRawIfAir(x + dx, top + dy, z + dz, BlockType.Leaves);
            }
        }

        private void ScatterPlants(Island island, float grassChance, float flowerChance)
        {
            int reach = Mathf.CeilToInt(island.Radius * 1.25f);
            int cx = Mathf.RoundToInt(island.Centre.x), cz = Mathf.RoundToInt(island.Centre.y);
            for (int z = cz - reach; z <= cz + reach; z++)
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                int ground = SurfaceY(x, z);
                if (ground < island.EntryHeight - 15 || ground > island.MaxY + 2) continue;
                byte surface = world.GetBlock(x, ground, z);
                if (surface != (byte)BlockType.Grass && surface != (byte)BlockType.MossStone) continue;
                if (world.GetBlock(x, ground + 1, z) != 0) continue;
                float meadow = Noise.Value2D(x * 0.15f, z * 0.15f, island.Seed + 21);
                float roll = Noise.Hash01(x, ground, z, island.Seed + 22);
                if (roll < flowerChance * (0.4f + meadow * 1.4f))
                {
                    world.SetBlockRaw(x, ground + 1, z, Noise.Value2D(x * 0.3f, z * 0.3f, island.Seed + 23) > 0.5f ? BlockType.FlowerRed : BlockType.FlowerYellow);
                }
                else if (roll < flowerChance + grassChance * meadow * 1.5f)
                {
                    world.SetBlockRaw(x, ground + 1, z, BlockType.TallGrass);
                }
            }
        }

        private void AddCritterSpawns(Island island, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 p = island.Centre + IslandLayout.Polar(i * 137f + island.Seed, island.Radius * 0.45f);
                int ground = SurfaceY(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
                if (ground > 0) layout.CritterSpawns.Add(new Vector3(p.x, ground + 1.05f, p.y));
            }
        }

        /// <summary>A pond on top whose overflow runs to the rim and pours off as a waterfall.</summary>
        private void AddPond(Island island, Vector2 centre, int radius, bool waterfall)
        {
            int surface = Mathf.RoundToInt(TopHeight(island, centre.x, centre.y));
            int cx = Mathf.FloorToInt(centre.x), cz = Mathf.FloorToInt(centre.y);
            for (int dz = -radius - 1; dz <= radius + 1; dz++)
            for (int dx = -radius - 1; dx <= radius + 1; dx++)
            {
                float d = Mathf.Sqrt(dx * dx + dz * dz) + (Noise.Hash01(cx + dx, 0, cz + dz, island.Seed) - 0.5f) * 0.8f;
                if (d > radius) continue;
                int x = cx + dx, z = cz + dz;
                if (island.OnRoute && NearLanding(island, x, z, 3f)) continue;
                // Water sits one below the surrounding grass; the middle is two deep.
                int waterLevel = surface - 1;
                int depth = d < radius * 0.5f ? 2 : 1;
                for (int y = surface + 6; y > waterLevel; y--) world.SetBlockRaw(x, y, z, BlockType.Air);
                for (int y = waterLevel; y > waterLevel - depth; y--) world.SetBlockRaw(x, y, z, BlockType.Water);
                world.SetBlockRaw(x, waterLevel - depth, z, BlockType.Sandstone);
            }
            if (!waterfall) return;

            // Overflow channel away from the route, then the falls.
            Vector2 outward = (centre - island.Centre).sqrMagnitude > 1f ? (centre - island.Centre).normalized : Rotate(island.ExitDirection, 120f);
            if (island.OnRoute && Vector2.Dot(outward, island.ExitDirection) > 0.6f) outward = Rotate(outward, 90f);
            if (island.OnRoute && Vector2.Dot(outward, island.EntryDirection) > 0.6f) outward = Rotate(outward, -90f);
            Vector2 p = centre;
            int level = surface - 1;
            for (int step = 0; step < 60; step++)
            {
                p += outward * 0.5f;
                int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.y);
                int ground = SurfaceY(x, z);
                bool overEdge = ground < level - 6;
                if (overEdge)
                {
                    AddWaterfall(x, level, z);
                    AddWaterfall(x + (Mathf.Abs(outward.y) > 0.5f ? 1 : 0), level, z + (Mathf.Abs(outward.y) > 0.5f ? 0 : 1));
                    layout.WaterfallTops.Add(new Vector3(x + 0.5f, level, z + 0.5f));
                    return;
                }
                for (int w = 0; w <= 1; w++)
                {
                    int wx = x + (Mathf.Abs(outward.y) > 0.5f ? w : 0);
                    int wz = z + (Mathf.Abs(outward.y) > 0.5f ? 0 : w);
                    for (int y = level; y <= level + 3; y++)
                    {
                        if (Blocks.Get(world.GetBlock(wx, y, wz)).Shape != BlockShape.Empty || y == level) world.SetBlockRaw(wx, y, wz, y == level ? BlockType.Water : BlockType.Air);
                    }
                    if (!world.IsSolid(wx, level - 1, wz)) world.SetBlockRaw(wx, level - 1, wz, BlockType.Stone);
                }
            }
        }

        private void AddWaterfall(int x, int top, int z)
        {
            for (int y = top; y >= CloudLevel - 2; y--)
            {
                if (world.IsSolid(x, y, z)) break;
                world.SetBlockRaw(x, y, z, BlockType.Water);
            }
        }

        private void AddCrystalOutcrop(Island island)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 p = island.Centre + IslandLayout.Polar(i * 60f + island.Seed, island.Radius * 0.5f);
                int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.y);
                int ground = SurfaceY(x, z);
                if (ground < 0) continue;
                int height = 1 + (int)(Noise.Hash01(i, 0, 0, island.Seed) * 3f);
                for (int y = 1; y <= height; y++) world.SetBlockRaw(x, ground + y, z, i % 3 == 0 ? BlockType.CrystalAmber : BlockType.CrystalTeal);
            }
        }

        // ---------- the crystal cave ----------

        private readonly List<Vector3> cavePath = new List<Vector3>();
        private readonly HashSet<Vector3Int> caveAir = new HashSet<Vector3Int>();

        private void CarveCrystalCave(Island island)
        {
            cavePath.Clear();
            caveAir.Clear();
            Vector2 c = island.Centre;
            Vector2 entryDir = island.EntryDirection;
            float startAngle = Mathf.Atan2(entryDir.y, entryDir.x) * Mathf.Rad2Deg;
            Vector2 exitDir = island.ExitDirection;
            float exitAngle = Mathf.Atan2(exitDir.y, exitDir.x) * Mathf.Rad2Deg;

            // Mouth: straight in from the cliff face at the entry height.
            int floorY = island.EntryHeight;
            for (float r = island.Radius * 0.95f; r > island.Radius * 0.55f; r -= 0.5f)
            {
                Vector2 p = c + entryDir * r;
                cavePath.Add(new Vector3(p.x, floorY, p.y));
            }

            // Spiral climb: just over one turn, ending under the exit side.
            float sweep = Mathf.DeltaAngle(startAngle, exitAngle);
            if (sweep < 0) sweep += 360f;
            sweep += 360f;
            int exitSurface = island.ExitHeight;
            float spiralRadius = island.Radius * 0.55f;
            int samples = Mathf.CeilToInt(sweep / 360f * 2f * Mathf.PI * spiralRadius * 2f);
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                float angle = startAngle + sweep * t;
                float radius = Mathf.Lerp(spiralRadius, spiralRadius * 0.75f, t);
                Vector2 p = c + IslandLayout.Polar(angle, radius);
                float y = Mathf.Lerp(floorY, exitSurface - 4, t);
                cavePath.Add(new Vector3(p.x, y, p.y));
            }
            // Final ramp out onto the top, toward the exit.
            Vector3 last = cavePath[cavePath.Count - 1];
            Vector2 exitTarget = c + exitDir * island.Radius * 0.7f;
            Vector3 end = new Vector3(exitTarget.x, exitSurface + 1, exitTarget.y);
            int rampSamples = Mathf.CeilToInt(Vector3.Distance(last, end) * 2f);
            for (int i = 1; i <= rampSamples; i++) cavePath.Add(Vector3.Lerp(last, end, i / (float)rampSamples));

            // Carve with a tall ellipsoid so the floor follows the path and the ceiling has room.
            for (int i = 0; i < cavePath.Count; i++)
            {
                Vector3 p = cavePath[i];
                float t = i / (float)cavePath.Count;
                float width = 2.2f + Noise.Value2D(i * 0.1f, 0, island.Seed) * 1.3f;
                // A big chamber half way up.
                if (t > 0.4f && t < 0.55f) width += 2.4f * Mathf.Sin((t - 0.4f) / 0.15f * Mathf.PI);
                CarveEllipsoid(p + Vector3.up * 1.6f, width, 2.4f + width * 0.25f);
            }

            // Make sure the floor under the path is solid and walkable.
            foreach (Vector3 p in cavePath)
            {
                int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
                int y = Mathf.FloorToInt(p.y);
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!world.IsSolid(x + dx, y - 1, z + dz) && y - 1 >= island.MinY + 1 && InsideFootprint(island, x + dx, z + dz))
                    {
                        world.SetBlockRaw(x + dx, y - 1, z + dz, BlockType.Slate);
                    }
                }
            }

            // Crystals grow out of the cave walls; a still pool in the chamber.
            int reach = Mathf.CeilToInt(island.Radius * 1.3f);
            int cx = Mathf.RoundToInt(c.x), cz = Mathf.RoundToInt(c.y);
            for (int y = island.MinY; y <= island.MaxY; y++)
            for (int z = cz - reach; z <= cz + reach; z++)
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                if (!world.IsSolid(x, y, z)) continue;
                if (SurfaceY(x, z) - y < 3) continue;
                // Only the walls of the carved cave grow crystals, never the island's outside.
                bool facesCave = caveAir.Contains(new Vector3Int(x + 1, y, z)) || caveAir.Contains(new Vector3Int(x - 1, y, z))
                    || caveAir.Contains(new Vector3Int(x, y, z + 1)) || caveAir.Contains(new Vector3Int(x, y, z - 1))
                    || caveAir.Contains(new Vector3Int(x, y + 1, z)) || caveAir.Contains(new Vector3Int(x, y - 1, z));
                if (!facesCave) continue;
                bool isFloor = world.GetBlock(x, y + 1, z) == 0;
                float cluster = Noise.Value3D(x * 0.35f, y * 0.35f, z * 0.35f, island.Seed + 70);
                float roll = Noise.Hash01(x, y, z, island.Seed + 71);
                if (isFloor && OnCavePath(x, y + 1, z, 1.6f)) continue;
                if (cluster > 0.62f && roll > 0.45f) world.SetBlockRaw(x, y, z, BlockType.CrystalTeal);
                else if (cluster < 0.22f && roll > 0.7f) world.SetBlockRaw(x, y, z, BlockType.CrystalAmber);
            }

            int chamber = Mathf.RoundToInt(cavePath.Count * 0.33f);
            Vector3 pool = cavePath[Mathf.Clamp(chamber, 0, cavePath.Count - 1)];
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 4; dx++)
            {
                int x = Mathf.FloorToInt(pool.x) + dx, z = Mathf.FloorToInt(pool.z) + dz;
                int y = Mathf.FloorToInt(pool.y) - 1;
                if (OnCavePath(x, y + 1, z, 1.8f)) continue;
                if (world.IsSolid(x, y, z) && world.GetBlock(x, y + 1, z) == 0 && world.IsSolid(x, y - 1, z))
                {
                    world.SetBlockRaw(x, y, z, BlockType.Water);
                }
            }

            foreach (Vector3 p in cavePath) island.RouteWaypoints.Add(p);
        }

        private bool InsideFootprint(Island island, int x, int z)
        {
            return Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), island.Centre) < EdgeRadius(island, x, z);
        }

        private bool OnCavePath(int x, int y, int z, float radius)
        {
            Vector3 p = new Vector3(x + 0.5f, y, z + 0.5f);
            foreach (Vector3 q in cavePath)
            {
                if (Mathf.Abs(q.y - p.y) < 1.5f && new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude < radius * radius) return true;
            }
            return false;
        }

        private void CarveEllipsoid(Vector3 centre, float radius, float height)
        {
            int r = Mathf.CeilToInt(radius);
            int h = Mathf.CeilToInt(height);
            for (int dy = -h; dy <= h; dy++)
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                int x = Mathf.FloorToInt(centre.x) + dx;
                int y = Mathf.FloorToInt(centre.y) + dy;
                int z = Mathf.FloorToInt(centre.z) + dz;
                Vector3 local = new Vector3(x + 0.5f - centre.x, (y + 0.5f - centre.y) * radius / height, z + 0.5f - centre.z);
                if (local.magnitude <= radius && y >= Mathf.FloorToInt(centre.y - 1.6f))
                {
                    world.SetBlockRaw(x, y, z, BlockType.Air);
                    caveAir.Add(new Vector3Int(x, y, z));
                }
            }
        }

        // ---------- ruins and summit ----------

        private void BuildRuins(Island island)
        {
            // Broken walls and arches across the garden, kept off the walking line.
            for (int i = 0; i < 9; i++)
            {
                Vector2 p = island.Centre + IslandLayout.Polar(i * 40f + 15f, island.Radius * (0.35f + 0.35f * Noise.Hash01(i, 0, 0, island.Seed)));
                int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.y);
                if (NearLanding(island, x, z, 3.5f)) continue;
                int ground = SurfaceY(x, z);
                if (ground < 0) continue;
                bool alongX = i % 2 == 0;
                int length = 3 + i % 3;
                for (int k = 0; k < length; k++)
                {
                    int wx = x + (alongX ? k : 0);
                    int wz = z + (alongX ? 0 : k);
                    if (NearLanding(island, wx, wz, 3f)) continue;
                    int g = SurfaceY(wx, wz);
                    int height = 2 + (int)(Noise.Hash01(wx, 0, wz, island.Seed) * 4f);
                    if (i % 3 == 0 && (k == 0 || k == length - 1)) height = 5;
                    for (int y = 1; y <= height; y++)
                    {
                        bool archGap = i % 3 == 0 && k > 0 && k < length - 1 && y < 4;
                        if (archGap) continue;
                        world.SetBlockRaw(wx, g + y, wz, Noise.Hash01(wx, g + y, wz, 5) > 0.55f ? BlockType.MossStone : BlockType.Brick);
                    }
                }
            }
            // A lantern-lit seat of old brick near the centre.
            int cx = Mathf.RoundToInt(island.Centre.x), cz = Mathf.RoundToInt(island.Centre.y);
            if (!NearLanding(island, cx, cz, 2f))
            {
                int g = SurfaceY(cx, cz);
                world.SetBlockRaw(cx, g + 1, cz, BlockType.Brick);
                world.SetBlockRaw(cx, g + 2, cz, BlockType.Lantern);
            }
        }

        private void BuildSummit(Island island)
        {
            int cx = Mathf.RoundToInt(island.Centre.x);
            int cz = Mathf.RoundToInt(island.Centre.y);
            int baseY = SurfaceY(cx, cz);
            int topY = IslandLayout.SummitPlatformY - 1;

            // The tower core.
            for (int y = baseY - 2; y <= topY; y++)
            for (int dz = -3; dz <= 3; dz++)
            for (int dx = -3; dx <= 3; dx++)
            {
                bool corner = Mathf.Abs(dx) == 3 && Mathf.Abs(dz) == 3;
                BlockType b = corner ? BlockType.MossStone : BlockType.Brick;
                if ((y - baseY) % 6 == 0) b = BlockType.Sandstone;
                if (Noise.Hash01(cx + dx, y, cz + dz, 44) > 0.88f) b = BlockType.MossStone;
                world.SetBlockRaw(cx + dx, y, cz + dz, b);
            }

            // Spiral stair hugging the tower, two blocks wide, one step up per block.
            var ring = new List<Vector2Int>();
            for (int i = -4; i < 4; i++) ring.Add(new Vector2Int(i, -4));
            for (int i = -4; i < 4; i++) ring.Add(new Vector2Int(4, i));
            for (int i = 4; i > -4; i--) ring.Add(new Vector2Int(i, 4));
            for (int i = 4; i > -4; i--) ring.Add(new Vector2Int(-4, i));
            // Start the stair on the side facing the arriving player.
            Vector2 entry = island.EntryDirection;
            int start = 0;
            float bestDot = -2f;
            for (int i = 0; i < ring.Count; i++)
            {
                float dot = Vector2.Dot(((Vector2)ring[i]).normalized, entry);
                if (dot > bestDot) { bestDot = dot; start = i; }
            }
            int y0 = baseY + 1;
            int steps = topY - y0 + 1;
            var stairPoints = new List<Vector3>();
            for (int s = 0; s <= steps + 1; s++)
            {
                Vector2Int r = ring[(start + s) % ring.Count];
                int y = Mathf.Min(y0 + s, topY);
                Vector2Int outward = new Vector2Int(Mathf.Abs(r.x) == 4 ? (int)Mathf.Sign(r.x) : 0, Mathf.Abs(r.y) == 4 ? (int)Mathf.Sign(r.y) : 0);
                for (int w = 0; w <= 1; w++)
                {
                    int x = cx + r.x + outward.x * w;
                    int z = cz + r.y + outward.y * w;
                    world.SetBlockRaw(x, y, z, w == 0 ? BlockType.Brick : BlockType.Sandstone);
                    world.SetBlockRaw(x, y - 1, z, BlockType.Brick);
                    for (int clear = 1; clear <= 3; clear++)
                    {
                        if (Blocks.Get(world.GetBlock(x, y + clear, z)).Shape != BlockShape.Empty && y + clear > topY) world.SetBlockRaw(x, y + clear, z, BlockType.Air);
                    }
                }
                stairPoints.Add(new Vector3(cx + r.x + 0.5f, y + 1, cz + r.y + 0.5f));
            }

            // The platform and the Dawn Lantern.
            for (int dz = -5; dz <= 5; dz++)
            for (int dx = -5; dx <= 5; dx++)
            {
                bool rim = Mathf.Abs(dx) == 5 || Mathf.Abs(dz) == 5;
                world.SetBlockRaw(cx + dx, topY, cz + dz, rim ? BlockType.Gold : BlockType.Brick);
                if (rim && (dx + dz) % 2 == 0 && !(Mathf.Abs(dx) == 5 && Mathf.Abs(dz) == 5))
                {
                    // Low crenellations, open where the stair arrives.
                }
            }
            foreach (var corner in new[] { new Vector2Int(-5, -5), new Vector2Int(5, -5), new Vector2Int(-5, 5), new Vector2Int(5, 5) })
            {
                for (int y = 1; y <= 3; y++) world.SetBlockRaw(cx + corner.x, topY + y, cz + corner.y, BlockType.Brick);
                world.SetBlockRaw(cx + corner.x, topY + 4, cz + corner.y, BlockType.Lantern);
            }
            world.SetBlockRaw(cx, topY + 1, cz, BlockType.Gold);
            world.SetBlockRaw(cx, topY + 2, cz, BlockType.Beacon);
            layout.BeaconPosition = new Vector3(cx + 0.5f, topY + 2.5f, cz + 0.5f);

            // Broken pillars around the summit island.
            for (int i = 0; i < 6; i++)
            {
                Vector2 p = island.Centre + IslandLayout.Polar(i * 60f + 20f, island.Radius * 0.75f);
                int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.y);
                if (NearLanding(island, x, z, 3f)) continue;
                int g = SurfaceY(x, z);
                if (g < 0) continue;
                int h = 3 + (int)(Noise.Hash01(i, 9, 0, 3) * 6f);
                for (int y = 1; y <= h; y++) world.SetBlockRaw(x, g + y, z, y == h ? BlockType.MossStone : BlockType.Brick);
            }
            ScatterPlants(island, 0.18f, 0.05f);

            island.RouteWaypoints.Clear();
            Vector2 firstStep = new Vector2(stairPoints[0].x, stairPoints[0].z);
            island.RouteWaypoints.Add(new Vector3(island.EntryRim.x + 0.5f, island.EntryRim.y, island.EntryRim.z + 0.5f));
            island.RouteWaypoints.Add(new Vector3(firstStep.x + entry.x * 3f, baseY + 1, firstStep.y + entry.y * 3f));
            island.RouteWaypoints.AddRange(stairPoints);
            island.RouteWaypoints.Add(new Vector3(cx + 2.5f, topY + 1, cz + 0.5f));
        }

        // ---------- route ----------

        private void BuildRouteWaypoints(Island island)
        {
            if (island.Biome == IslandBiome.Summit) return;
            var entry = new Vector3(island.EntryRim.x + 0.5f, island.EntryRim.y, island.EntryRim.z + 0.5f);
            var exit = new Vector3(island.ExitRim.x + 0.5f, island.ExitRim.y, island.ExitRim.z + 0.5f);
            if (island.Biome == IslandBiome.CrystalCave)
            {
                // The cave mouth replaces the cliff top as the entry.
                Vector3 mouth = island.RouteWaypoints.Count > 0 ? island.RouteWaypoints[0] : entry;
                island.EntryRim = new Vector3Int(Mathf.FloorToInt(mouth.x), Mathf.FloorToInt(mouth.y), Mathf.FloorToInt(mouth.z));
                island.RouteWaypoints.Add(exit);
                return;
            }
            island.RouteWaypoints.Clear();
            island.RouteWaypoints.Add(entry);
            island.RouteWaypoints.Add(new Vector3(island.Centre.x, 0, island.Centre.y));
            island.RouteWaypoints.Add(exit);
            for (int i = 0; i < island.RouteWaypoints.Count; i++)
            {
                Vector3 w = island.RouteWaypoints[i];
                int ground = SurfaceY(Mathf.FloorToInt(w.x), Mathf.FloorToInt(w.z));
                island.RouteWaypoints[i] = new Vector3(w.x, ground + 1, w.z);
            }
        }

        private void PlaceBridgeLanterns()
        {
            for (int i = 0; i < layout.Route.Count - 1; i++)
            {
                PlaceLanternPost(layout.Route[i], layout.Route[i].ExitRim, layout.Route[i].ExitDirection);
                PlaceLanternPost(layout.Route[i + 1], layout.Route[i + 1].EntryRim, layout.Route[i + 1].EntryDirection);
            }
        }

        private void PlaceLanternPost(Island island, Vector3Int rim, Vector2 outward)
        {
            // Off to one side of the landing so it marks the spot without blocking it.
            Vector2 side = new Vector2(-outward.y, outward.x);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float offset = attempt < 2 ? 2f : 3f;
                Vector2 p = new Vector2(rim.x + 0.5f, rim.z + 0.5f) + side * (attempt % 2 == 0 ? offset : -offset) - outward * 0.6f;
                int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.y);
                int ground = world.FindGround(x, z, rim.y + 3);
                if (ground < rim.y - 4) continue;
                if (world.GetBlock(x, ground + 1, z) != 0 && Blocks.Get(world.GetBlock(x, ground + 1, z)).Shape != BlockShape.Cross) continue;
                world.SetBlockRaw(x, ground + 1, z, BlockType.Log);
                world.SetBlockRaw(x, ground + 2, z, BlockType.Lantern);
                layout.LanternPositions.Add(new Vector3(x + 0.5f, ground + 2.5f, z + 0.5f));
                return;
            }
        }

        private void ComputeSpawn()
        {
            Island start = layout.Route[0];
            Vector2 p = start.Centre - start.ExitDirection * start.Radius * 0.35f;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.y);
            // Find an open grass cell near the intended spot.
            for (int ring = 0; ring < 6; ring++)
            for (int dz = -ring; dz <= ring; dz++)
            for (int dx = -ring; dx <= ring; dx++)
            {
                int ground = SurfaceY(x + dx, z + dz);
                if (ground < 0) continue;
                if (world.GetBlock(x + dx, ground, z + dz) == (byte)BlockType.Grass && world.GetBlock(x + dx, ground + 2, z + dz) == 0)
                {
                    layout.SpawnPosition = new Vector3(x + dx + 0.5f, ground + 1, z + dz + 0.5f);
                    Vector3 toward = new Vector3(start.ExitDirection.x, 0, start.ExitDirection.y);
                    layout.SpawnYaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
                    return;
                }
            }
            layout.SpawnPosition = new Vector3(start.Centre.x, start.EntryHeight + 3, start.Centre.y);
        }
    }
}
