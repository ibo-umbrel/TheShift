using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// Builds the sky islands of one level into the level's own region. Each layout is hand-designed from the level's
    /// concept images (the catalog names the generator: SunsetMeadows is level 1, here; each later level has its own
    /// WorldGenerator.<Name>.cs); the shapes, rock strata, caves and planting come from deterministic noise.
    /// Everything is built in the region's own coordinates; GameWorld moves the layout into the world afterwards.
    /// Generation runs as a sequence of short steps so a level can be built while the game keeps running.
    /// </summary>
    public sealed partial class WorldGenerator
    {
        private readonly VoxelVolume _v;
        private readonly WorldLayout _layout = new WorldLayout();
        private readonly int _seed;
        private readonly LevelDefinition _def;
        private readonly HashSet<int> _carved = new HashSet<int>();
        private readonly List<Vector3Int> _treeSpots = new List<Vector3Int>();
        private readonly HashSet<int> _noDecor = new HashSet<int>();
        private IslandSpec _startIsland;

        public WorldGenerator(VoxelVolume volume, int seed, LevelDefinition definition)
        {
            _v = volume;
            _seed = seed;
            _def = definition;
        }

        /// <summary>The finished layout, once GenerateSteps has run to the end.</summary>
        public WorldLayout Result { get; private set; }

        /// <summary>Builds the whole level at once.</summary>
        public WorldLayout Generate()
        {
            foreach (object _ in GenerateSteps())
            {
            }
            return Result;
        }

        /// <summary>Builds the level one short step at a time; each item is a point where the caller may wait a frame.</summary>
        public IEnumerable<object> GenerateSteps()
        {
            _layout.Level = _def.number;
            IEnumerable<object> steps;
            switch (_def.generator)
            {
                case "SunsetMeadows":
                    steps = GenerateSunsetMeadows();
                    break;
                case "BlossomClockTower":
                    steps = GenerateBlossomClockTower();
                    break;
                case "WinterlightVillage":
                    steps = GenerateWinterlightVillage();
                    break;
                case "GiantArchway":
                    steps = GenerateGiantArchway();
                    break;
                case "GlassGarden":
                    steps = GenerateGlassGarden();
                    break;
                case "ProvingGround":
                    steps = GenerateProvingGround();
                    break;
                default:
                    Debug.LogError($"[TheShift] Level {_def.number}: unknown generator '{_def.generator}'");
                    steps = new object[0];
                    break;
            }
            foreach (object step in steps)
            {
                yield return step;
            }
            Result = _layout;
        }

        /// <summary>
        /// Cells, in world coordinates, already holding blocks of earlier levels. A level whose start stands on the
        /// previous summit never writes into them.
        /// </summary>
        public Func<int, int, int, bool> OccupiedByEarlierLevels { get; set; }

        /// <summary>Writes a block unless an earlier level already has one in that cell of the world.</summary>
        private void Put(int x, int y, int z, BlockType type)
        {
            if (!_v.InBounds(x, y, z))
            {
                return;
            }
            if (OccupiedByEarlierLevels != null && OccupiedByEarlierLevels(x + _def.Origin.x, y + _def.Origin.y, z + _def.Origin.z))
            {
                return;
            }
            _v.SetRaw(x, y, z, type);
        }

        /// <summary>Level 1: the golden climb from the low meadow to the summit ruins.</summary>
        private IEnumerable<object> GenerateSunsetMeadows()
        {
            DefineIslands();
            DescribeLevel1();
            yield return null;
            foreach (var island in _layout.Islands)
            {
                FillIsland(_v, island, _seed);
                yield return null;
            }

            IslandSpec falls = _layout.Find("Falls");
            BuildWaterfallIsland(falls);
            yield return null;
            BuildCrystalSpire(_layout.Find("Hollow"), falls, 80, 1.3f);
            yield return null;
            BuildDriftStones(_layout.Find("Hollow"), _layout.Find("Garden"));
            BuildSummit(_layout.Find("Summit"));
            yield return null;
            BuildPlankBridge(_layout.Find("Steps"), falls, new[] { 6, 15 }, new[] { 3, 4 }, BlockType.Planks);
            BuildGrandStair(_layout.Find("Garden"), _layout.Find("Summit"), new HashSet<int> { 6, 7, 15, 16, 17, 24 });
            BuildBridgeRemnants(falls, _layout.Find("Hollow"));
            BuildMeadowDetails(_layout.Find("Meadow"));
            yield return null;

            foreach (var island in _layout.Islands)
            {
                PlantTrees(island);
            }
            yield return null;
            foreach (object step in Decorate())
            {
                yield return step;
            }
            foreach (object step in HangVines())
            {
                yield return step;
            }
            BuildRoute();
            DescribeLevel1Views();
            foreach (object step in _v.RebuildEmittersAndHeightSteps())
            {
                yield return step;
            }
        }

        // ------------------------------------------------------------------ layout

        private void DefineIslands()
        {
            // The meadow is centred on the level's start, and the summit on its summit plaza, from the level catalog.
            Vector2 start = new Vector2(Mathf.Floor(_def.start.x), Mathf.Floor(_def.start.z));
            Vector2 summitCentre = new Vector2(_def.summit.x, _def.summit.z);
            int summitFloor = Mathf.RoundToInt(_def.summit.y);
            var meadow = new IslandSpec { Name = "Meadow", Center = start, Top = 52, Radius = 12, Depth = 26, Profile = 1.3f, Hills = 2.2f, Style = IslandStyle.Meadow, Seed = 11, Trees = 2, Reachable = true };
            var steps = new IslandSpec { Name = "Steps", Center = new Vector2(73, 59), Top = 58, Radius = 8.5f, Depth = 24, Profile = 1.6f, Hills = 1f, Style = IslandStyle.Terraced, Seed = 23, Terrace = 2, Slope = 6f, SlopeDir = Dir(meadow.Center - new Vector2(73, 59)), Reachable = true };
            var falls = new IslandSpec { Name = "Falls", Center = new Vector2(96, 87), Top = 66, Radius = 15, Depth = 36, Profile = 1.7f, Hills = 1.5f, Style = IslandStyle.Waterfall, Seed = 37, Trees = 2, Reachable = true };
            var hollow = new IslandSpec { Name = "Hollow", Center = new Vector2(121, 113), Top = 104, Radius = 12, Depth = 46, Profile = 3.4f, Hills = 1.5f, Style = IslandStyle.Spire, Seed = 41, Trees = 1, Reachable = true };
            var garden = new IslandSpec { Name = "Garden", Center = new Vector2(100, 143), Top = 121, Radius = 10, Depth = 26, Profile = 1.5f, Hills = 1.5f, Style = IslandStyle.Garden, Seed = 53, Trees = 0, Slope = 5f, Reachable = true };
            garden.SlopeDir = Dir(hollow.Center - garden.Center);
            var summit = new IslandSpec { Name = "Summit", Center = summitCentre, Top = summitFloor, Radius = 14, Depth = 42, Profile = 2.2f, Hills = 1f, Style = IslandStyle.Summit, Seed = 67, Reachable = true };

            _layout.Islands.Add(meadow);
            _layout.Islands.Add(steps);
            _layout.Islands.Add(falls);
            _layout.Islands.Add(hollow);
            _layout.Islands.Add(garden);
            _layout.Islands.Add(summit);

            // Scenery islands inside the world: reachable with effort, never needed.
            AddWild("Westling", new Vector2(22, 98), 62, 6, 2, true);
            AddWild("Far falls", new Vector2(172, 58), 86, 9, 1, true);
            AddWild("Eastling", new Vector2(190, 128), 112, 7, 1, false);
            AddWild("Grove", new Vector2(50, 156), 98, 8, 3, false);
            AddWild("Crown", new Vector2(196, 198), 136, 5, 0, false);
            AddWild("Pebble", new Vector2(104, 26), 36, 4, 0, false);
            AddWild("Lookout", new Vector2(166, 116), 126, 5, 1, false);
            AddWild("Hermit", new Vector2(28, 192), 112, 6, 1, true);
            AddWild("Shard", new Vector2(92, 196), 150, 4, 0, false);
        }

        /// <summary>Level 1's island names, hints and the sky whale's paths.</summary>
        private void DescribeLevel1()
        {
            _layout.Banners["Meadow"] = ("The meadow", "Where the climb begins");
            _layout.Banners["Steps"] = ("Ochre steps", "Layer upon layer of old stone");
            _layout.Banners["Falls"] = ("The falls", "Water that never reaches the ground");
            _layout.Banners["Hollow"] = ("Skyglass hollow", "Light grows in the dark");
            _layout.Banners["Garden"] = ("The hanging garden", "Halfway to the sky");
            _layout.Banners["Summit"] = ("The summit", "The highest island");
            _layout.PlaceHints.Add(new PlaceHint { Id = "cave", Island = "Falls", MinHeight = 78f, Text = "Lanterns glow at the mouth of a cave across the gap" });

            // Rises from the clouds south-west of the meadow, swims high over the climb and dives again far to the west.
            _layout.WhaleLoop = new[]
            {
                new Vector3(10, -80, 15),
                new Vector3(12, 12, 22),
                new Vector3(24, 70, 72),
                new Vector3(60, 122, 105),
                new Vector3(130, 168, 88),
                new Vector3(192, 145, 78),
                new Vector3(226, 118, 150),
                new Vector3(204, 150, 232),
                new Vector3(120, 188, 240),
                new Vector3(52, 140, 232),
                new Vector3(-40, 62, 240),
                new Vector3(-36, -80, 60)
            };
            // Crosses the title view above the lettering, threading between the falls and the hollow.
            _layout.WhaleTitlePath = new[]
            {
                new Vector3(-40, 116, 205),
                new Vector3(18, 116, 158),
                new Vector3(86, 113, 96),
                new Vector3(160, 108, 50),
                new Vector3(230, 100, 0),
                new Vector3(320, 80, 200),
                new Vector3(0, 70, 330)
            };
            _layout.WhaleShotPoint = 4;
            _layout.WhaleShotLook = new Vector3(118f, 166f, 92f);
        }

        private void AddWild(string name, Vector2 center, int top, float radius, int trees, bool waterfall)
        {
            var spec = new IslandSpec
            {
                Name = name,
                Center = center,
                Top = top,
                Radius = radius,
                Depth = radius * 2.4f,
                Profile = 1.3f,
                Hills = 1.2f,
                Style = trees > 0 ? IslandStyle.Wild : IslandStyle.Stone,
                Seed = name.GetHashCode() & 0xFFFF,
                Trees = trees,
                Reachable = false
            };
            _layout.Islands.Add(spec);
            if (waterfall)
            {
                _pendingWildFalls.Add(spec);
            }
        }

        private readonly List<IslandSpec> _pendingWildFalls = new List<IslandSpec>();

        private static Vector2 Dir(Vector2 v)
        {
            return v.normalized;
        }

        // ------------------------------------------------------------------ island bodies

        /// <summary>Surface height for an island column, or int.MinValue when outside the footprint.</summary>
        public static int SurfaceHeight(IslandSpec s, float wx, float wz, int seed, out float normalizedDistance)
        {
            float dx = wx - s.Center.x;
            float dz = wz - s.Center.y;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            float ang = Mathf.Atan2(dz, dx);
            int sd = s.Seed + seed;
            float edgeFactor = 1f + 0.16f * Noise.Perlin2(Mathf.Cos(ang) * 1.7f + sd * 0.013f, Mathf.Sin(ang) * 1.7f, sd)
                                  + 0.07f * Noise.Perlin2(Mathf.Cos(ang) * 4.3f, Mathf.Sin(ang) * 4.3f + sd * 0.07f, sd + 5);
            float edge = s.Radius * edgeFactor;
            normalizedDistance = d / edge;
            if (d > edge)
            {
                return int.MinValue;
            }
            float dn = normalizedDistance;
            float hills = Noise.Fbm2(wx * 0.07f, wz * 0.07f, sd + 11, 3) * s.Hills * 2f * (1f - dn * dn * 0.5f);
            float slope = 0f;
            if (s.Slope > 0f && d > 0.01f)
            {
                float facing = (dx * s.SlopeDir.x + dz * s.SlopeDir.y) / d;
                slope = -s.Slope * Mathf.Max(0f, facing) * dn;
            }
            float rim = dn > 0.8f ? -(dn - 0.8f) / 0.2f * 1.6f : 0f;
            float h = s.Top + hills + slope + rim;

            if (s.Style == IslandStyle.Waterfall)
            {
                // A raised mesa on the side facing the crystal spire, with one ledge part way up.
                Vector2 mesaDir = s.MesaDir;
                float m = d > 0.01f ? (dx * mesaDir.x + dz * mesaDir.y) / s.Radius : 0f;
                m += Noise.Perlin2(wx * 0.18f, wz * 0.18f, sd + 3) * 0.12f;
                if (m > 0.22f)
                {
                    h = s.MesaTop + Noise.Perlin2(wx * 0.2f, wz * 0.2f, sd + 9) * 0.8f;
                }
                else if (m > 0.08f)
                {
                    h = s.LedgeTop;
                }
            }

            if (s.Terrace > 0)
            {
                h = Mathf.Floor((h - s.Top) / s.Terrace) * s.Terrace + s.Top;
            }
            return Mathf.RoundToInt(h);
        }

        public static void FillIsland(VoxelVolume v, IslandSpec s, int seed)
        {
            int reach = Mathf.CeilToInt(s.Radius * 1.3f) + 2;
            int cx = Mathf.FloorToInt(s.Center.x);
            int cz = Mathf.FloorToInt(s.Center.y);
            int sd = s.Seed + seed;
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                for (int z = cz - reach; z <= cz + reach; z++)
                {
                    int surface = SurfaceHeight(s, x + 0.5f, z + 0.5f, seed, out float dn);
                    if (surface == int.MinValue)
                    {
                        continue;
                    }
                    float body = Mathf.Pow(Mathf.Max(0f, 1f - dn), 1f / s.Profile);
                    float jag = 0.8f + 0.4f * (Noise.Fbm2(x * 0.11f, z * 0.11f, sd + 21, 2) * 0.5f + 0.5f);
                    float depth = s.Depth * body * jag;
                    float spike = Noise.Hash01(x, 0, z, sd + 31);
                    if (spike > 0.88f)
                    {
                        depth += (spike - 0.88f) / 0.12f * 7f * body;
                    }
                    int bottom = surface - 2 - Mathf.FloorToInt(depth);
                    int dirtDepth = 2 + (Noise.Perlin2(x * 0.2f, z * 0.2f, sd + 41) > 0f ? 1 : 0);
                    for (int y = bottom; y <= surface; y++)
                    {
                        v.SetRaw(x, y, z, Material(s, x, y, z, surface, bottom, dirtDepth, sd));
                    }
                }
            }
        }

        private static BlockType Material(IslandSpec s, int x, int y, int z, int surface, int bottom, int dirtDepth, int sd)
        {
            int fromTop = surface - y;
            bool grassy = s.Style != IslandStyle.Stone;
            if (s.Style == IslandStyle.Spire)
            {
                dirtDepth = 1;
            }
            if (grassy)
            {
                if (fromTop == 0)
                {
                    return BlockType.Grass;
                }
                if (fromTop <= dirtDepth)
                {
                    return BlockType.Dirt;
                }
            }
            float noiseBottom = Noise.Perlin2(x * 0.2f, z * 0.2f, sd + 51) * 2f;
            if (y < bottom + 3 + noiseBottom)
            {
                return BlockType.DeepRock;
            }
            float bandY = y + Noise.Perlin2(x * 0.05f, z * 0.05f, sd + 61) * 2.5f;
            BlockType[] palette;
            int thickness;
            switch (s.Style)
            {
                case IslandStyle.Terraced:
                    palette = TerracePalette;
                    thickness = 2;
                    break;
                case IslandStyle.Waterfall:
                    palette = FallsPalette;
                    thickness = 3;
                    break;
                case IslandStyle.Spire:
                    palette = SpirePalette;
                    thickness = 4;
                    break;
                case IslandStyle.Summit:
                    palette = SummitPalette;
                    thickness = 3;
                    break;
                case IslandStyle.Stone:
                    palette = FallsPalette;
                    thickness = 2;
                    break;
                default:
                    palette = MeadowPalette;
                    thickness = 3;
                    break;
            }
            int index = Mathf.FloorToInt(bandY / thickness);
            index = ((index % palette.Length) + palette.Length) % palette.Length;
            return palette[index];
        }

        private static readonly BlockType[] MeadowPalette = { BlockType.StrataOchre, BlockType.StrataOchre, BlockType.StrataRust, BlockType.StrataOchre, BlockType.StrataCream, BlockType.Stone, BlockType.StrataRust };
        private static readonly BlockType[] TerracePalette = { BlockType.StrataCream, BlockType.StrataOchre, BlockType.StrataRust, BlockType.StrataRust, BlockType.StrataOchre, BlockType.StrataCream, BlockType.Stone };
        private static readonly BlockType[] FallsPalette = { BlockType.Stone, BlockType.Stone, BlockType.StrataOchre, BlockType.Stone, BlockType.MossStone, BlockType.Stone };
        private static readonly BlockType[] SpirePalette = { BlockType.Stone, BlockType.DeepRock, BlockType.Stone, BlockType.Stone, BlockType.StrataRust };
        private static readonly BlockType[] SummitPalette = { BlockType.StrataCream, BlockType.Stone, BlockType.StrataCream, BlockType.StrataOchre };

        // ------------------------------------------------------------------ helpers

        private int TopSolid(int x, int z, int fromY)
        {
            for (int y = Mathf.Min(fromY, _v.SizeY - 1); y >= 0; y--)
            {
                if (_v.IsSolid(x, y, z))
                {
                    return y;
                }
            }
            return int.MinValue;
        }

        private int TopSolid(int x, int z)
        {
            return TopSolid(x, z, _v.SizeY - 1);
        }

        /// <summary>Top of the ground itself, looking through tree canopies and trunks.</summary>
        private int TopGround(int x, int z)
        {
            for (int y = _v.SizeY - 1; y >= 0; y--)
            {
                BlockType b = _v.Get(x, y, z);
                if (Blocks.IsSolid(b) && b != BlockType.Leaves && b != BlockType.Log)
                {
                    return y;
                }
            }
            return int.MinValue;
        }

        private int Key(int x, int y, int z)
        {
            return _v.Index(Mathf.Clamp(x, 0, _v.SizeX - 1), Mathf.Clamp(y, 0, _v.SizeY - 1), Mathf.Clamp(z, 0, _v.SizeZ - 1));
        }

        private void Carve(int x, int y, int z)
        {
            if (!_v.InBounds(x, y, z))
            {
                return;
            }
            if (_v.Get(x, y, z) != BlockType.Air)
            {
                _carved.Add(Key(x, y, z));
            }
            _v.SetRaw(x, y, z, BlockType.Air);
        }

        private void Protect(int x, int y, int z)
        {
            _noDecor.Add(Key(x, y, z));
        }

        /// <summary>Walks from a point along a direction and returns the last column whose top is near the given height.</summary>
        private Vector3Int FindEdge(Vector2 start, Vector2 dir, int expectedTop, int tolerance)
        {
            Vector3Int last = new Vector3Int(Mathf.FloorToInt(start.x), expectedTop, Mathf.FloorToInt(start.y));
            for (float t = 0; t < 60f; t += 0.25f)
            {
                Vector2 p = start + dir * t;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                int top = TopSolid(x, z, expectedTop + tolerance);
                if (top == int.MinValue || top < expectedTop - tolerance)
                {
                    break;
                }
                last = new Vector3Int(x, top, z);
            }
            return last;
        }

        private void PlaceLantern(int x, int y, int z, int postHeight)
        {
            for (int i = 0; i < postHeight; i++)
            {
                _v.SetRaw(x, y + i, z, BlockType.Log);
                Protect(x, y + i, z);
            }
            _v.SetRaw(x, y + postHeight, z, BlockType.Lantern);
            Protect(x, y + postHeight, z);
        }

        // ------------------------------------------------------------------ the meadow (start)

        private void BuildMeadowDetails(IslandSpec s)
        {
            int cx = Mathf.FloorToInt(s.Center.x);
            int cz = Mathf.FloorToInt(s.Center.y);
            int top = TopSolid(cx, cz);
            _layout.Spawn = new Vector3(cx + 0.5f, top + 1.02f, cz + 0.5f);
            s.Checkpoint = _layout.Spawn;
            _startIsland = s;
            for (int dx = -2; dx <= 2; dx++)
            {
                for (int dz = -2; dz <= 2; dz++)
                {
                    Protect(cx + dx, top + 1, cz + dz);
                }
            }

            Vector2 toSummit = (_layout.Find("Summit").Center - s.Center).normalized;
            _layout.SpawnYaw = Mathf.Atan2(toSummit.x, toSummit.y) * Mathf.Rad2Deg;

            // A lantern by the spawn for the night, and a small spring at the rim with a thin waterfall.
            int lx = cx - 3;
            int lz = cz + 2;
            PlaceLantern(lx, TopSolid(lx, lz) + 1, lz, 1);

            Vector2 springDir = new Vector2(-0.8f, -0.6f).normalized;
            Vector3Int edge = FindEdge(s.Center, springDir, top, 3);
            int sy = edge.y;
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = new Vector2(edge.x + 0.5f, edge.z + 0.5f) - springDir * i;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                if (TopSolid(x, z) < sy)
                {
                    continue;
                }
                _v.SetRaw(x, sy, z, BlockType.Water);
                _v.SetRaw(x, sy - 1, z, BlockType.Stone);
                for (int k = 1; k < 4; k++)
                {
                    _v.SetRaw(x, sy + k, z, BlockType.Air);
                }
            }
            _layout.Waterfalls.Add(new WaterfallSpec
            {
                Lip = new Vector3(edge.x + 0.5f + springDir.x * 0.5f, sy + 0.86f, edge.z + 0.5f + springDir.y * 0.5f),
                Outward = new Vector3(springDir.x, 0, springDir.y),
                Width = 1f,
                BottomY = GameConfig.CloudSeaHeight - 10f,
                IntoClouds = true
            });

            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f + 0.4f;
                var p = s.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 5f;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                _layout.CreatureSpawns.Add(new Vector3(x + 0.5f, TopSolid(x, z) + 1.05f, z + 0.5f));
            }
        }

        // ------------------------------------------------------------------ the falls

        private void BuildWaterfallIsland(IslandSpec s)
        {
            Vector2 mesaDir = s.MesaDir.normalized;
            Vector2 c = s.Center;

            // Upper pool on the mesa.
            Vector2 pool = c + mesaDir * 8.5f;
            int poolTop = s.MesaTop;
            CarvePool(pool, 3.2f, poolTop, 2);

            // Stream from the pool back toward the island centre, to the mesa lip.
            Vector2 streamDir = -mesaDir;
            Vector2 lip = pool;
            for (float t = 3f; t < 20f; t += 0.5f)
            {
                Vector2 p = pool + streamDir * t;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                int top = TopSolid(x, z, poolTop + 3);
                if (top < poolTop - 1)
                {
                    break;
                }
                lip = p;
                SetWaterColumn(x, poolTop, z);
                Vector2 side = new Vector2(-streamDir.y, streamDir.x);
                Vector2 q = p + side * 0.9f;
                SetWaterColumn(Mathf.FloorToInt(q.x), poolTop, Mathf.FloorToInt(q.y));
            }

            Vector2 lower = lip + streamDir * 3.5f;
            int lowerTop = TopSolid(Mathf.FloorToInt(lower.x), Mathf.FloorToInt(lower.y), poolTop - 2);
            CarvePool(lower, 2.8f, lowerTop, 2);
            _layout.Waterfalls.Add(new WaterfallSpec
            {
                Lip = new Vector3(lip.x + streamDir.x * 0.6f, poolTop + 0.86f, lip.y + streamDir.y * 0.6f),
                Outward = new Vector3(streamDir.x, 0, streamDir.y),
                Width = 3.2f,
                BottomY = lowerTop + 0.86f,
                IntoClouds = false
            });

            // From the lower pool a second stream runs to the island edge and pours into the clouds.
            Vector2 outDir = new Vector2(mesaDir.y, -mesaDir.x);
            Vector2 lip2 = lower;
            for (float t = 2f; t < 30f; t += 0.5f)
            {
                Vector2 p = lower + outDir * t;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                int top = TopSolid(x, z, lowerTop + 4);
                if (top == int.MinValue || top < lowerTop - 2)
                {
                    break;
                }
                lip2 = p;
                for (int k = 1; k <= 4; k++)
                {
                    _v.SetRaw(x, lowerTop + k, z, BlockType.Air);
                }
                SetWaterColumn(x, lowerTop, z);
                Vector2 side = new Vector2(-outDir.y, outDir.x);
                Vector2 q = p + side * 0.9f;
                for (int k = 1; k <= 4; k++)
                {
                    _v.SetRaw(Mathf.FloorToInt(q.x), lowerTop + k, Mathf.FloorToInt(q.y), BlockType.Air);
                }
                SetWaterColumn(Mathf.FloorToInt(q.x), lowerTop, Mathf.FloorToInt(q.y));
            }
            _layout.Waterfalls.Add(new WaterfallSpec
            {
                Lip = new Vector3(lip2.x + outDir.x * 0.7f, lowerTop + 0.86f, lip2.y + outDir.y * 0.7f),
                Outward = new Vector3(outDir.x, 0, outDir.y),
                Width = 3.6f,
                BottomY = GameConfig.CloudSeaHeight - 10f,
                IntoClouds = true
            });

            int cx = Mathf.FloorToInt(c.x - mesaDir.x * 6f);
            int cz = Mathf.FloorToInt(c.y - mesaDir.y * 6f);
            s.Checkpoint = new Vector3(cx + 0.5f, TopSolid(cx, cz) + 1.02f, cz + 0.5f);

            // Mossy cliffs.
            MossifyIsland(s, 0.35f);

            foreach (var wild in _pendingWildFalls)
            {
                AddWildWaterfall(wild);
            }
        }

        private void AddWildWaterfall(IslandSpec s)
        {
            float a = Noise.Hash01(s.Seed, 1, 2, _seed) * Mathf.PI * 2f;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            int top = TopSolid(Mathf.FloorToInt(s.Center.x), Mathf.FloorToInt(s.Center.y));
            if (top == int.MinValue)
            {
                return;
            }
            Vector3Int edge = FindEdge(s.Center, dir, top, 3);
            _v.SetRaw(edge.x, edge.y, edge.z, BlockType.Water);
            _v.SetRaw(edge.x, edge.y + 1, edge.z, BlockType.Air);
            _layout.Waterfalls.Add(new WaterfallSpec
            {
                Lip = new Vector3(edge.x + 0.5f + dir.x * 0.6f, edge.y + 0.86f, edge.z + 0.5f + dir.y * 0.6f),
                Outward = new Vector3(dir.x, 0, dir.y),
                Width = 1.4f,
                BottomY = GameConfig.CloudSeaHeight - 10f,
                IntoClouds = true
            });
        }

        private void SetWaterColumn(int x, int top, int z)
        {
            _v.SetRaw(x, top, z, BlockType.Water);
            for (int k = 1; k <= 3; k++)
            {
                _v.SetRaw(x, top + k, z, BlockType.Air);
            }
            if (!_v.IsSolid(x, top - 1, z))
            {
                _v.SetRaw(x, top - 1, z, BlockType.Stone);
            }
            Protect(x, top + 1, z);
        }

        private void CarvePool(Vector2 center, float radius, int waterTop, int depth)
        {
            int r = Mathf.CeilToInt(radius) + 1;
            int cx = Mathf.FloorToInt(center.x);
            int cz = Mathf.FloorToInt(center.y);
            for (int x = cx - r; x <= cx + r; x++)
            {
                for (int z = cz - r; z <= cz + r; z++)
                {
                    float d = new Vector2(x + 0.5f - center.x, z + 0.5f - center.y).magnitude;
                    float edge = radius + Noise.Perlin2(x * 0.5f, z * 0.5f, 99) * 0.6f;
                    if (d > edge + 1.2f)
                    {
                        continue;
                    }
                    if (d > edge)
                    {
                        // Sandy shore ring.
                        if (_v.Get(x, waterTop, z) == BlockType.Grass)
                        {
                            _v.SetRaw(x, waterTop, z, BlockType.Sand);
                        }
                        continue;
                    }
                    int localDepth = d < radius * 0.6f ? depth : depth - 1;
                    for (int k = 0; k < localDepth; k++)
                    {
                        _v.SetRaw(x, waterTop - k, z, BlockType.Water);
                    }
                    _v.SetRaw(x, waterTop - localDepth, z, BlockType.Sand);
                    for (int k = 1; k <= 4; k++)
                    {
                        _v.SetRaw(x, waterTop + k, z, BlockType.Air);
                    }
                    Protect(x, waterTop + 1, z);
                }
            }
        }

        private void MossifyIsland(IslandSpec s, float amount)
        {
            int reach = Mathf.CeilToInt(s.Radius * 1.3f) + 2;
            int cx = Mathf.FloorToInt(s.Center.x);
            int cz = Mathf.FloorToInt(s.Center.y);
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                for (int z = cz - reach; z <= cz + reach; z++)
                {
                    for (int y = s.Top - 50; y <= s.Top + 20; y++)
                    {
                        if (_v.Get(x, y, z) != BlockType.Stone)
                        {
                            continue;
                        }
                        bool exposed = !_v.IsOpaque(x + 1, y, z) || !_v.IsOpaque(x - 1, y, z) || !_v.IsOpaque(x, y, z + 1) || !_v.IsOpaque(x, y, z - 1);
                        if (exposed && Noise.Perlin3(x * 0.2f, y * 0.2f, z * 0.2f, s.Seed + 7) > 0.5f - amount)
                        {
                            _v.SetRaw(x, y, z, BlockType.MossStone);
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ the crystal spire

        private Vector2 _hollowEntranceOuter;
        private readonly List<Vector3> _spiralPath = new List<Vector3>();

        /// <summary>A spire with a cave mouth facing the island it is reached from, and a spiral ramp up inside.</summary>
        private void BuildCrystalSpire(IslandSpec s, IslandSpec from, int floorY, float turns)
        {
            Vector2 c = s.Center;
            Vector2 toFalls = (from.Center - c).normalized;
            const float spiralRadius = 7.2f;
            int top = s.Top;

            // Straight corridor from outside to the spiral ring.
            for (float t = s.Radius + 6f; t >= spiralRadius - 0.5f; t -= 0.3f)
            {
                Vector2 p = c + toFalls * t;
                CarveTunnelSlice(p, floorY, 1.6f, 4);
                if (t > s.Radius - 3f)
                {
                    _hollowEntranceOuter = p;
                }
            }
            _hollowEntranceOuter = c + toFalls * (s.Radius + 1f);

            // Spiral ramp climbing to the top.
            float theta0 = Mathf.Atan2(toFalls.y, toFalls.x);
            float totalAngle = turns * Mathf.PI * 2f;
            _spiralPath.Clear();
            for (float a = 0f; a <= totalAngle; a += 0.02f)
            {
                float theta = theta0 + a;
                float progress = a / totalAngle;
                float fy = floorY + progress * (top - floorY);
                Vector2 p = c + new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * spiralRadius;
                int floor = Mathf.FloorToInt(fy);
                int height = progress > 0.93f ? (top - floor) + 4 : 4;
                CarveTunnelSlice(p, floor, 1.55f, height);
                if (_spiralPath.Count == 0 || Vector3.Distance(_spiralPath[_spiralPath.Count - 1], new Vector3(p.x, floor + 1, p.y)) > 2.5f)
                {
                    _spiralPath.Add(new Vector3(p.x, floor + 1, p.y));
                }
            }

            // Windows to the outside along the way.
            float[] windowAt = { 0.25f, 0.55f, 0.8f };
            foreach (float w in windowAt)
            {
                float theta = theta0 + w * totalAngle;
                Vector2 dir = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
                int floor = Mathf.FloorToInt(floorY + w * (top - floorY));
                for (float t = spiralRadius; t < s.Radius + 4f; t += 0.4f)
                {
                    Vector2 p = c + dir * t;
                    for (int k = 2; k <= 3; k++)
                    {
                        Carve(Mathf.FloorToInt(p.x), floor + k, Mathf.FloorToInt(p.y));
                        Carve(Mathf.FloorToInt(p.x + dir.y * 0.8f), floor + k, Mathf.FloorToInt(p.y - dir.x * 0.8f));
                    }
                }
            }

            // Central chamber with a still pool, glimpsed from the ramp.
            Vector3 chamber = new Vector3(c.x, floorY + 7f, c.y);
            const float chamberR = 4.6f;
            for (int x = Mathf.FloorToInt(c.x - 6); x <= Mathf.CeilToInt(c.x + 6); x++)
            {
                for (int z = Mathf.FloorToInt(c.y - 6); z <= Mathf.CeilToInt(c.y + 6); z++)
                {
                    for (int y = floorY + 1; y <= floorY + 13; y++)
                    {
                        Vector3 d = new Vector3(x + 0.5f - chamber.x, (y + 0.5f - chamber.y) * 1.25f, z + 0.5f - chamber.z);
                        if (d.magnitude < chamberR + Noise.Perlin3(x * 0.3f, y * 0.3f, z * 0.3f, 5) * 0.8f)
                        {
                            Carve(x, y, z);
                        }
                    }
                }
            }
            for (int x = Mathf.FloorToInt(c.x - 4); x <= Mathf.CeilToInt(c.x + 4); x++)
            {
                for (int z = Mathf.FloorToInt(c.y - 4); z <= Mathf.CeilToInt(c.y + 4); z++)
                {
                    for (int y = floorY + 1; y <= floorY + 4; y++)
                    {
                        if (_v.Get(x, y, z) == BlockType.Air && _v.IsSolid(x, y - 1, z) && y <= floorY + 3)
                        {
                            if (new Vector2(x + 0.5f - c.x, z + 0.5f - c.y).magnitude < 2.6f)
                            {
                                _v.SetRaw(x, y, z, BlockType.Water);
                            }
                        }
                    }
                }
            }
            // Openings from the ramp into the chamber.
            foreach (float w in new[] { 0.12f, 0.45f })
            {
                float theta = theta0 + w * totalAngle;
                Vector2 dir = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
                int floor = Mathf.FloorToInt(floorY + w * (top - floorY));
                for (float t = chamberR - 1f; t <= spiralRadius; t += 0.4f)
                {
                    Vector2 p = c + dir * t;
                    for (int k = 1; k <= 3; k++)
                    {
                        Carve(Mathf.FloorToInt(p.x), floor + k, Mathf.FloorToInt(p.y));
                    }
                }
            }

            // Skyglass grows sparingly in the walls, and in a few clusters in the chamber.
            foreach (int key in _carved)
            {
                int x = key % _v.SizeX;
                int z = (key / _v.SizeX) % _v.SizeZ;
                int y = key / (_v.SizeX * _v.SizeZ);
                if (_v.Get(x, y, z) != BlockType.Air)
                {
                    continue;
                }
                for (int f = 0; f < 6; f++)
                {
                    Vector3Int n = Neighbour(f);
                    int wx = x + n.x;
                    int wy = y + n.y;
                    int wz = z + n.z;
                    if (_v.IsOpaque(wx, wy, wz) && n.y <= 0 && Noise.Hash01(wx, wy, wz, 444) < 0.025f)
                    {
                        _v.SetRaw(wx, wy, wz, BlockType.Skyglass);
                    }
                }
            }
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + 0.3f;
                float yy = chamber.y + (Noise.Hash01(i, 0, 0, 445) - 0.5f) * 6f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 wall = chamber + dir * (chamberR + 0.6f);
                wall.y = yy;
                int len = 2 + (int)(Noise.Hash01(i, 1, 0, 445) * 3f);
                for (int k = 0; k < len; k++)
                {
                    Vector3 p = wall - dir * k + Vector3.up * (k * 0.4f);
                    _v.SetRaw(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z), BlockType.Skyglass);
                }
            }

            // Lanterns flank the cave mouth so it reads as the way forward, even at night.
            Vector2 mouth = c + toFalls * (s.Radius - 1.5f);
            Vector2 side = new Vector2(-toFalls.y, toFalls.x);
            foreach (float sgn in new[] { -2.6f, 2.6f })
            {
                Vector2 p = mouth + side * sgn;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                int ground = floorY;
                if (_v.IsSolid(x, ground, z) && !_v.IsSolid(x, ground + 1, z))
                {
                    _v.SetRaw(x, ground + 1, z, BlockType.Lantern);
                }
                else
                {
                    // Set the lantern into the rock face beside the entrance.
                    _v.SetRaw(x, ground + 2, z, BlockType.Lantern);
                }
            }

            int tx = Mathf.FloorToInt(c.x + toFalls.x * 2f);
            int tz = Mathf.FloorToInt(c.y + toFalls.y * 2f);
            s.Checkpoint = new Vector3(tx + 0.5f, TopSolid(tx, tz) + 1.02f, tz + 0.5f);
        }

        private static Vector3Int Neighbour(int f)
        {
            switch (f)
            {
                case 0: return new Vector3Int(1, 0, 0);
                case 1: return new Vector3Int(-1, 0, 0);
                case 2: return new Vector3Int(0, 1, 0);
                case 3: return new Vector3Int(0, -1, 0);
                case 4: return new Vector3Int(0, 0, 1);
                default: return new Vector3Int(0, 0, -1);
            }
        }

        private void CarveTunnelSlice(Vector2 p, int floor, float halfWidth, int height)
        {
            int r = Mathf.CeilToInt(halfWidth) + 1;
            int px = Mathf.FloorToInt(p.x);
            int pz = Mathf.FloorToInt(p.y);
            for (int x = px - r; x <= px + r; x++)
            {
                for (int z = pz - r; z <= pz + r; z++)
                {
                    float d = new Vector2(x + 0.5f - p.x, z + 0.5f - p.y).magnitude;
                    if (d > halfWidth)
                    {
                        continue;
                    }
                    for (int k = 1; k <= height; k++)
                    {
                        // Round the ceiling a little.
                        if (k == height && d > halfWidth * 0.7f)
                        {
                            continue;
                        }
                        Carve(x, floor + k, z);
                    }
                    if (!_v.IsSolid(x, floor, z) && floor > 0)
                    {
                        _v.SetRaw(x, floor, z, BlockType.Stone);
                    }
                    Protect(x, floor + 1, z);
                }
            }
        }

        // ------------------------------------------------------------------ connectors

        /// <summary>A three-wide bridge between two islands, with broken stretches (start along it, and length) to fill.</summary>
        private void BuildPlankBridge(IslandSpec from, IslandSpec to, int[] gapsFrom, int[] gapsLen, BlockType deck)
        {
            Vector2 dir = (to.Center - from.Center).normalized;
            Vector3Int a = FindEdge(from.Center, dir, from.Top, 2);
            Vector3Int b = FindEdge(to.Center, -dir, TopSolid(Mathf.FloorToInt(to.Center.x - dir.x * (to.Radius - 3)), Mathf.FloorToInt(to.Center.y - dir.y * (to.Radius - 3))), 3);
            Vector2 start = new Vector2(a.x + 0.5f, a.z + 0.5f);
            Vector2 end = new Vector2(b.x + 0.5f, b.z + 0.5f);
            float length = Vector2.Distance(start, end);
            Vector2 side = new Vector2(-dir.y, dir.x);
            int steps = Mathf.CeilToInt(length * 2f);
            int rise = b.y - a.y;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                Vector2 p = Vector2.Lerp(start, end, t);
                float along = t * length;
                int y = a.y + Mathf.RoundToInt(rise * Mathf.Clamp01((along - 1f) / Mathf.Max(1f, length - 2f)));
                bool gap = false;
                for (int g = 0; g < gapsFrom.Length; g++)
                {
                    if (along >= gapsFrom[g] && along < gapsFrom[g] + gapsLen[g])
                    {
                        gap = true;
                    }
                }
                for (float s = -1f; s <= 1f; s += 1f)
                {
                    Vector2 q = p + side * s;
                    int x = Mathf.FloorToInt(q.x);
                    int z = Mathf.FloorToInt(q.y);
                    if (_v.IsSolid(x, y, z) && _v.Get(x, y, z) != deck)
                    {
                        continue;
                    }
                    if (!gap)
                    {
                        _v.SetRaw(x, y, z, deck);
                        _v.SetRaw(x, y + 1, z, BlockType.Air);
                        _v.SetRaw(x, y + 2, z, BlockType.Air);
                        Protect(x, y + 1, z);
                    }
                }
            }
            // Posts with lanterns at both ends and part way along.
            foreach (float t in new[] { 0.02f, 0.5f, 0.98f })
            {
                Vector2 p = Vector2.Lerp(start, end, t) + side * 1.6f;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                int y = a.y + Mathf.RoundToInt(rise * t);
                int ground = TopSolid(x, z, y + 1);
                int baseY = ground != int.MinValue && ground >= y - 1 ? ground + 1 : y;
                if (ground == int.MinValue || ground < y - 1)
                {
                    // Free-hanging post: a short log column below the deck.
                    for (int k = 1; k <= 3; k++)
                    {
                        _v.SetRaw(x, y - k, z, BlockType.Log);
                    }
                }
                PlaceLantern(x, baseY, z, 1);
            }
            _bridgeStart = new Vector3(start.x, a.y + 1, start.y);
            _bridgeEnd = new Vector3(end.x, b.y + 1, end.y);
        }

        private Vector3 _bridgeStart;
        private Vector3 _bridgeEnd;

        private void BuildBridgeRemnants(IslandSpec from, IslandSpec to)
        {
            // Two rotten plank stubs either side of the gap between the mesa and the cave: an old bridge used to be here.
            Vector2 dir = (to.Center - from.Center).normalized;
            Vector3Int edge = FindEdge(from.Center + from.MesaDir.normalized * 6f, dir, from.MesaTop, 1);
            _mesaEdge = new Vector3(edge.x + 0.5f, edge.y + 1, edge.z + 0.5f);
            for (int i = 1; i <= 2; i++)
            {
                Vector2 p = new Vector2(edge.x + 0.5f, edge.z + 0.5f) + dir * i;
                _v.SetRaw(Mathf.FloorToInt(p.x), edge.y, Mathf.FloorToInt(p.y), BlockType.Planks);
            }
            Vector2 mouth = _hollowEntranceOuter;
            for (int i = 0; i < 2; i++)
            {
                Vector2 p = mouth - dir * i;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                if (!_v.IsSolid(x, from.MesaTop, z))
                {
                    _v.SetRaw(x, from.MesaTop, z, BlockType.Planks);
                }
            }
            PlaceLantern(edge.x - Mathf.RoundToInt(dir.y * 2), edge.y + 1, edge.z + Mathf.RoundToInt(dir.x * 2), 1);
        }

        private Vector3 _mesaEdge;
        private readonly List<Vector3> _driftStops = new List<Vector3>();

        private void BuildDriftStones(IslandSpec from, IslandSpec to)
        {
            Vector2 dir = (to.Center - from.Center).normalized;
            Vector2 side = new Vector2(-dir.y, dir.x);
            float total = Vector2.Distance(from.Center, to.Center);
            float[] along = { from.Radius + 3.2f, from.Radius + 7.6f, from.Radius + 12f };
            int[] tops = { from.Top + 2, from.Top + 5, from.Top + 8 };
            float[] offsets = { 1.5f, -1.5f, 1f };
            for (int i = 0; i < along.Length; i++)
            {
                if (along[i] > total - to.Radius - 1f)
                {
                    break;
                }
                Vector2 c = from.Center + dir * along[i] + side * offsets[i];
                var stone = new IslandSpec
                {
                    Name = "Drift " + i,
                    Center = c,
                    Top = tops[i],
                    Radius = 1.9f,
                    Depth = 5f,
                    Profile = 1f,
                    Hills = 0f,
                    Style = IslandStyle.Meadow,
                    Seed = 300 + i,
                    Reachable = false
                };
                FillIsland(_v, stone, _seed);
                _driftStops.Add(new Vector3(c.x, tops[i] + 1, c.y));
            }
        }

        private Vector3 _stairStart;
        private Vector3 _stairEnd;

        private void BuildGrandStair(IslandSpec from, IslandSpec to, HashSet<int> missing)
        {
            // An old ruined stair in two straight flights with a landing, so it can be walked (and rebuilt) square on.
            Vector2 dir = (to.Center - from.Center).normalized;
            int fromTop = TopGround(Mathf.FloorToInt(from.Center.x), Mathf.FloorToInt(from.Center.y));
            Vector3Int a = FindEdge(from.Center, dir, fromTop, 3);
            Vector3Int b = FindEdge(to.Center, -dir, to.Top, 2);
            int dx = b.x - a.x;
            int dz = b.z - a.z;
            int sx = dx >= 0 ? 1 : -1;
            int sz = dz >= 0 ? 1 : -1;
            var path = new List<(Vector2Int cell, bool alongX)>();
            for (int i = 1; i <= Mathf.Abs(dx); i++)
            {
                path.Add((new Vector2Int(a.x + sx * i, a.z), true));
            }
            for (int j = 1; j < Mathf.Abs(dz); j++)
            {
                path.Add((new Vector2Int(b.x, a.z + sz * j), false));
            }
            int rise = Mathf.Max(0, b.y - a.y);
            int n = path.Count;
            int cornerY = a.y;
            for (int i = 0; i < n; i++)
            {
                var (cell, alongX) = path[i];
                int y = a.y + Mathf.Min(rise, Mathf.RoundToInt(rise * (i + 1) / (float)n));
                if (alongX)
                {
                    cornerY = y;
                }
                bool gap = missing.Contains(i) && i < n - 3;
                for (int w = -1; w <= 1; w++)
                {
                    int x = alongX ? cell.x : cell.x + w;
                    int z = alongX ? cell.y + w : cell.y;
                    for (int k = 1; k <= 3; k++)
                    {
                        if (_v.Get(x, y + k, z) != BlockType.PaleBrick || k > 1)
                        {
                            _v.SetRaw(x, y + k, z, BlockType.Air);
                        }
                    }
                    Protect(x, y + 1, z);
                    if (gap)
                    {
                        _v.SetRaw(x, y, z, BlockType.Air);
                        continue;
                    }
                    bool broken = w != 0 && Noise.Hash01(x, y, z, 515) < 0.18f;
                    if (broken)
                    {
                        continue;
                    }
                    _v.SetRaw(x, y, z, w != 0 && i % 4 == 0 ? BlockType.GildedBrick : BlockType.PaleBrick);
                    if (i % 5 == 2 && w == 0)
                    {
                        // Support pillar falling away beneath.
                        int len = 3 + (int)(Noise.Hash01(i, 3, 3, 516) * 6f);
                        for (int k = 1; k <= len; k++)
                        {
                            if (_v.Get(x, y - k, z) == BlockType.Air)
                            {
                                _v.SetRaw(x, y - k, z, BlockType.PaleBrick);
                            }
                        }
                    }
                }
            }
            _stairStart = new Vector3(a.x + 0.5f, a.y + 1, a.z + 0.5f);
            _stairCorner = new Vector3(b.x + 0.5f, cornerY + 1, a.z + 0.5f);
            _stairEnd = new Vector3(b.x + 0.5f, b.y + 1, b.z + 0.5f);
        }

        private Vector3 _stairCorner;

        // ------------------------------------------------------------------ the summit

        private void BuildSummit(IslandSpec s)
        {
            int cx = Mathf.FloorToInt(s.Center.x);
            int cz = Mathf.FloorToInt(s.Center.y);
            int floor = s.Top;
            // Level plaza of pale brick.
            for (int x = cx - 9; x <= cx + 9; x++)
            {
                for (int z = cz - 9; z <= cz + 9; z++)
                {
                    float d = new Vector2(x - cx, z - cz).magnitude;
                    if (d > 8.5f + Noise.Perlin2(x * 0.4f, z * 0.4f, 71) * 1.2f)
                    {
                        continue;
                    }
                    int top = TopSolid(x, z, floor + 6);
                    if (top == int.MinValue)
                    {
                        continue;
                    }
                    for (int y = floor - 2; y <= floor; y++)
                    {
                        if (y > top && y < floor - 1)
                        {
                            continue;
                        }
                        _v.SetRaw(x, y, z, BlockType.PaleBrick);
                    }
                    for (int y = floor + 1; y <= floor + 8; y++)
                    {
                        _v.SetRaw(x, y, z, BlockType.Air);
                    }
                    if (Noise.Hash01(x, floor, z, 72) < 0.12f)
                    {
                        _v.SetRaw(x, floor, z, BlockType.MossStone);
                    }
                    if ((x + z) % 7 == 0 && d > 6.5f)
                    {
                        _v.SetRaw(x, floor, z, BlockType.GildedBrick);
                    }
                }
            }
            // Dais and beacon plinth.
            for (int x = cx - 4; x <= cx + 4; x++)
            {
                for (int z = cz - 4; z <= cz + 4; z++)
                {
                    float d = Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(z - cz));
                    if (d <= 3)
                    {
                        _v.SetRaw(x, floor + 1, z, d == 3 ? BlockType.GildedBrick : BlockType.PaleBrick);
                    }
                    if (d <= 1)
                    {
                        _v.SetRaw(x, floor + 2, z, BlockType.PaleBrick);
                    }
                }
            }
            _v.SetRaw(cx, floor + 2, cz, BlockType.GildedBrick);
            _layout.Beacon = new Vector3(cx + 0.5f, floor + 3, cz + 0.5f);

            // A ring of broken pillars with lanterns, and three tall ruined towers that read from far away.
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                int x = Mathf.RoundToInt(cx + Mathf.Cos(a) * 6.5f);
                int z = Mathf.RoundToInt(cz + Mathf.Sin(a) * 6.5f);
                int h = 3 + (int)(Noise.Hash01(i, 0, 0, 73) * 5f);
                for (int k = 1; k <= h; k++)
                {
                    _v.SetRaw(x, floor + k, z, k == h ? BlockType.GildedBrick : BlockType.PaleBrick);
                }
                if (i % 2 == 0)
                {
                    _v.SetRaw(x, floor + h + 1, z, BlockType.Lantern);
                }
            }
            float[] towerAngles = { 0.9f, 2.9f, 4.6f };
            int[] towerHeights = { 20, 14, 26 };
            for (int t = 0; t < towerAngles.Length; t++)
            {
                int tx = Mathf.RoundToInt(cx + Mathf.Cos(towerAngles[t]) * 10.5f);
                int tz = Mathf.RoundToInt(cz + Mathf.Sin(towerAngles[t]) * 10.5f);
                int baseY = TopSolid(tx, tz, floor + 2);
                if (baseY == int.MinValue)
                {
                    baseY = floor;
                }
                for (int k = -6; k <= towerHeights[t]; k++)
                {
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        for (int oz = -1; oz <= 1; oz++)
                        {
                            bool corner = Mathf.Abs(ox) == 1 && Mathf.Abs(oz) == 1;
                            int topCut = towerHeights[t] - (int)(Noise.Hash01(tx + ox, 0, tz + oz, 74) * 5f);
                            if (k > topCut)
                            {
                                continue;
                            }
                            BlockType block = (k % 6 == 0) ? BlockType.GildedBrick : BlockType.PaleBrick;
                            if (!corner && ox != 0 && oz == 0 && k % 6 == 3)
                            {
                                continue; // narrow windows
                            }
                            _v.SetRaw(tx + ox, baseY + k, tz + oz, block);
                        }
                    }
                }
            }
            // The finish: the checkpoint, and where the next level's climb begins.
            s.Checkpoint = _def.finish;
            _layout.Finish = _def.finish;
        }

        // ------------------------------------------------------------------ planting

        private void PlantTrees(IslandSpec s)
        {
            int planted = 0;
            int attempts = 0;
            bool garden = s.Style == IslandStyle.Garden;
            int wanted = garden ? 1 : s.Trees;
            while (planted < wanted && attempts < 80)
            {
                attempts++;
                float a = Noise.Hash01(s.Seed, attempts, 1, _seed) * Mathf.PI * 2f;
                float r = (garden ? 0.15f : 0.25f + Noise.Hash01(s.Seed, attempts, 2, _seed) * 0.45f) * s.Radius;
                Vector2 p = s.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                int top = TopSolid(x, z);
                if (top == int.MinValue || _v.Get(x, top, z) != BlockType.Grass || _noDecor.Contains(Key(x, top + 1, z)))
                {
                    continue;
                }
                bool crowded = false;
                foreach (var t in _treeSpots)
                {
                    if (Mathf.Abs(t.x - x) + Mathf.Abs(t.z - z) < 7)
                    {
                        crowded = true;
                    }
                }
                if (s == _startIsland && (new Vector2(x - s.Center.x, z - s.Center.y).magnitude < 7f || Vector2.Dot(new Vector2(x - s.Center.x, z - s.Center.y).normalized, (_layout.Find("Summit").Center - s.Center).normalized) > 0.2f))
                {
                    crowded = true;
                }
                if (crowded)
                {
                    continue;
                }
                int height = garden ? 9 : 5 + (int)(Noise.Hash01(x, top, z, 5) * 3f);
                float canopy = garden ? 4.3f : 2.6f + Noise.Hash01(x, top, z, 6) * 0.8f;
                GrowTree(x, top + 1, z, height, canopy);
                _treeSpots.Add(new Vector3Int(x, top, z));
                planted++;
            }
        }

        private void GrowTree(int x, int y, int z, int height, float canopy)
        {
            int r = Mathf.CeilToInt(canopy) + 1;
            int cy = y + height - 1;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        float d = new Vector3(dx, dy * 1.35f, dz).magnitude;
                        float n = Noise.Perlin3((x + dx) * 0.45f, (cy + dy) * 0.45f, (z + dz) * 0.45f, 8) * 1.1f;
                        if (d < canopy + n && _v.Get(x + dx, cy + dy, z + dz) == BlockType.Air)
                        {
                            _v.SetRaw(x + dx, cy + dy, z + dz, BlockType.Leaves);
                        }
                    }
                }
            }
            for (int k = 0; k < height; k++)
            {
                _v.SetRaw(x, y + k, z, BlockType.Log);
            }
            // A couple of branches into the canopy.
            for (int b = 0; b < 2; b++)
            {
                int bx = b == 0 ? 1 : -1;
                int bz = (Noise.Hash(x, y, b, 9) & 1) == 0 ? 1 : 0;
                int by = y + height - 3 + b;
                _v.SetRaw(x + bx, by, z + bz, BlockType.Log);
            }
            // Roots flare at the base.
            _v.SetRaw(x, y - 1, z, BlockType.Dirt);
        }

        private IEnumerable<object> Decorate()
        {
            for (int x = 0; x < _v.SizeX; x++)
            {
                if ((x & 7) == 7)
                {
                    yield return null;
                }
                for (int z = 0; z < _v.SizeZ; z++)
                {
                    for (int y = _v.SizeY - 2; y >= 1; y--)
                    {
                        BlockType b = _v.Get(x, y, z);
                        if (b != BlockType.Grass || _v.Get(x, y + 1, z) != BlockType.Air)
                        {
                            continue;
                        }
                        if (_noDecor.Contains(Key(x, y + 1, z)))
                        {
                            continue;
                        }
                        float patch = Noise.Perlin2(x * 0.14f, z * 0.14f, 909);
                        float r = Noise.Hash01(x, y, z, 910);
                        BlockType plant = BlockType.Air;
                        if (patch > 0.25f && r < 0.4f)
                        {
                            float kind = Noise.Perlin2(x * 0.09f, z * 0.09f, 911);
                            plant = kind > 0.2f ? BlockType.FlowerYellow : (kind < -0.2f ? BlockType.FlowerRed : BlockType.FlowerWhite);
                        }
                        else if (r < 0.3f)
                        {
                            plant = BlockType.TallGrass;
                        }
                        else if (r > 0.97f)
                        {
                            plant = BlockType.Fern;
                        }
                        if (plant != BlockType.Air)
                        {
                            _v.SetRaw(x, y + 1, z, plant);
                        }
                    }
                }
            }
        }

        private IEnumerable<object> HangVines()
        {
            for (int x = 0; x < _v.SizeX; x++)
            {
                if ((x & 7) == 7)
                {
                    yield return null;
                }
                for (int z = 0; z < _v.SizeZ; z++)
                {
                    for (int y = _v.SizeY - 2; y >= 2; y--)
                    {
                        BlockType b = _v.Get(x, y, z);
                        if (!Blocks.IsOpaque(b))
                        {
                            continue;
                        }
                        // Undersides: vines and roots trail down into the void.
                        if (_v.Get(x, y - 1, z) == BlockType.Air && Noise.Hash01(x, y, z, 920) < 0.035f && b != BlockType.PaleBrick && b != BlockType.GildedBrick)
                        {
                            int len = 2 + (int)(Noise.Hash01(x, y, z, 921) * 7f);
                            for (int k = 1; k <= len && _v.Get(x, y - k, z) == BlockType.Air; k++)
                            {
                                _v.SetRaw(x, y - k, z, BlockType.Vine);
                            }
                        }
                        // Rims: vines spill over the grassy edge and hang against the cliff.
                        if (b == BlockType.Grass && Noise.Hash01(x, y, z, 922) < 0.16f)
                        {
                            for (int f = 0; f < 4; f++)
                            {
                                Vector3Int n = f == 0 ? Vector3Int.right : f == 1 ? Vector3Int.left : f == 2 ? new Vector3Int(0, 0, 1) : new Vector3Int(0, 0, -1);
                                int ax = x + n.x;
                                int az = z + n.z;
                                if (_v.Get(ax, y, az) != BlockType.Air || _v.Get(ax, y - 1, az) != BlockType.Air)
                                {
                                    continue;
                                }
                                int len = 2 + (int)(Noise.Hash01(ax, y, az, 923) * 5f);
                                for (int k = 0; k < len && _v.Get(ax, y - k, az) == BlockType.Air && _v.IsOpaque(x, y - k, z); k++)
                                {
                                    _v.SetRaw(ax, y - k, az, BlockType.Vine);
                                }
                                break;
                            }
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ route (for the automated playtest)

        private void BuildRoute()
        {
            var r = _layout.Route;
            IslandSpec meadow = _layout.Find("Meadow");
            IslandSpec steps = _layout.Find("Steps");
            IslandSpec falls = _layout.Find("Falls");
            IslandSpec hollow = _layout.Find("Hollow");
            IslandSpec garden = _layout.Find("Garden");
            IslandSpec summit = _layout.Find("Summit");

            r.Add(new RouteWaypoint(_layout.Spawn, false, "spawn"));
            Vector3 stepsTop = SurfacePoint(steps.Center);
            r.Add(new RouteWaypoint(stepsTop, true, "steps"));
            steps.Checkpoint = stepsTop + Vector3.up * 0.02f;
            r.Add(new RouteWaypoint(_bridgeStart, true, "bridge start"));
            r.Add(new RouteWaypoint(_bridgeEnd, true, "bridge end"));
            r.Add(new RouteWaypoint(falls.Checkpoint, true, "falls"));
            r.Add(new RouteWaypoint(_mesaEdge, true, "mesa edge"));
            Vector3 mouth = new Vector3(_hollowEntranceOuter.x, 81, _hollowEntranceOuter.y);
            r.Add(new RouteWaypoint(mouth, true, "cave mouth"));
            Vector2 toFalls = (falls.Center - hollow.Center).normalized;
            Vector2 inner = hollow.Center + toFalls * 8f;
            r.Add(new RouteWaypoint(new Vector3(inner.x, 81, inner.y), false, "cave inside"));
            for (int i = 1; i < _spiralPath.Count; i++)
            {
                r.Add(new RouteWaypoint(_spiralPath[i], false, "spiral"));
            }
            r.Add(new RouteWaypoint(hollow.Checkpoint, false, "hollow top"));
            foreach (var stop in _driftStops)
            {
                r.Add(new RouteWaypoint(stop, true, "drift stone"));
            }
            r.Add(new RouteWaypoint(SurfacePoint(garden.Center + (summit.Center - garden.Center).normalized * 4f), true, "garden"));
            garden.Checkpoint = SurfacePoint(garden.Center + new Vector2(2.5f, -2.5f));
            r.Add(new RouteWaypoint(_stairStart, true, "stair start"));
            r.Add(new RouteWaypoint(_stairCorner, true, "stair landing"));
            r.Add(new RouteWaypoint(_stairEnd, true, "stair end"));
            r.Add(new RouteWaypoint(_layout.Beacon + Vector3.down * 0.5f, true, "beacon"));

            for (int i = 0; i < 2; i++)
            {
                Vector2 p = garden.Center + new Vector2(i == 0 ? -4f : 3f, i == 0 ? 2f : 4f);
                _layout.CreatureSpawns.Add(SurfacePoint(p) + Vector3.up * 0.05f);
            }
        }

        // ------------------------------------------------------------------ views (for the screenshot tours)

        private void AddView(string name, Vector3 feet, Vector3 lookAt, float timeOfDay = 0.04f, ViewKind kind = ViewKind.Plain, float pitchOffset = 0f)
        {
            _layout.Views.Add(new ViewSpot { Name = name, Feet = feet, LookAt = lookAt, TimeOfDay = timeOfDay, Kind = kind, PitchOffset = pitchOffset });
        }

        private static Vector3 Flat(Vector2 xz, float y)
        {
            return new Vector3(xz.x, y, xz.y);
        }

        private void DescribeLevel1Views()
        {
            IslandSpec meadow = _layout.Find("Meadow");
            IslandSpec steps = _layout.Find("Steps");
            IslandSpec falls = _layout.Find("Falls");
            IslandSpec hollow = _layout.Find("Hollow");
            IslandSpec garden = _layout.Find("Garden");
            IslandSpec summit = _layout.Find("Summit");
            Vector3 beacon = _layout.Beacon;

            AddView("meadow", _layout.Spawn, beacon, pitchOffset: -2f);
            AddView("steps-to-falls", steps.Checkpoint, Flat(falls.Center, falls.Top));

            WaterfallSpec wf = _layout.Waterfalls[0];
            Vector3 side = new Vector3(wf.Outward.z, 0, -wf.Outward.x);
            Vector3 poolStand = wf.Lip + wf.Outward * 9f + side * 3.5f;
            poolStand.y = TopSolid(Mathf.FloorToInt(poolStand.x), Mathf.FloorToInt(poolStand.z), Mathf.Max(90, Mathf.FloorToInt(wf.Lip.y) + 6)) + 1.02f;
            AddView("falls-pool", poolStand, wf.Lip + Vector3.down * 5f);

            // Part way up the spire's stair (BuildCrystalSpire turns 1.3 times from the falls' mesa), looking down
            // into the chamber.
            Vector2 toFalls = (falls.Center - hollow.Center).normalized;
            float theta = Mathf.Atan2(toFalls.y, toFalls.x) + 0.45f * 1.3f * Mathf.PI * 2f;
            Vector2 dir = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
            Vector3 caveStand = new Vector3(hollow.Center.x + dir.x * 7.2f, 0, hollow.Center.y + dir.y * 7.2f);
            int caveFloor = Mathf.FloorToInt(falls.MesaTop + 0.45f * (hollow.Top - falls.MesaTop));
            caveStand.y = TopSolid(Mathf.FloorToInt(caveStand.x), Mathf.FloorToInt(caveStand.z), caveFloor + 2) + 1.02f;
            AddView("skyglass-cave", caveStand, new Vector3(hollow.Center.x, falls.MesaTop + 5f, hollow.Center.y));

            AddView("garden", garden.Checkpoint, beacon + Vector3.up * 8f);
            AddView("summit", beacon + new Vector3(4f, -2f, -4f), Flat(meadow.Center, meadow.Top - 2f));

            // The meadow's rim on the side away from the steps, looking down into the clouds.
            Vector2 away = (meadow.Center - steps.Center).normalized;
            Vector3 edge = Flat(meadow.Center, 0f);
            for (float t = 0f; t < 30f; t += 0.5f)
            {
                Vector2 probe = meadow.Center + away * t;
                int top = TopSolid(Mathf.FloorToInt(probe.x), Mathf.FloorToInt(probe.y), 80);
                if (top < 30)
                {
                    break;
                }
                edge = new Vector3(probe.x, top + 1.02f, probe.y);
            }
            Vector3 awayFlat = new Vector3(away.x, 0, away.y);
            edge -= awayFlat * 0.8f;
            AddView("island-edge", edge, edge + awayFlat * 30f + Vector3.down * 26f);

            AddView("night", garden.Checkpoint, beacon + Vector3.up * 4f, 0.86f);
            AddView("whale", summit.Checkpoint, _layout.WhaleShotLook, kind: ViewKind.Whale);
            AddView("tuft", _layout.Spawn, beacon, kind: ViewKind.Tuft);
        }

        private Vector3 SurfacePoint(Vector2 p)
        {
            int x = Mathf.FloorToInt(p.x);
            int z = Mathf.FloorToInt(p.y);
            int top = TopGround(x, z);
            return new Vector3(x + 0.5f, top + 1.02f, z + 0.5f);
        }
    }
}
