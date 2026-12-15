using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// Level 3, Winterlight village (concept: docs/level-plan.md, references in reference/concept/builds and
    /// reference/concept/levels/003/refs). It starts on top of level 2's clock tower: a lit bridge runs east to a snowy
    /// plateau at dusk. A frozen lake is slid across, jumping three channels of open water that only an ice run-up
    /// clears safely. Past the village square and its market, a stair leads up onto a row of snowy roofs, crossed ridge to
    /// ridge. A sky walk reaches the timber scaffold beside a giant snowman house, an ice chute slides down to the giant
    /// Christmas tree, and a garland winds up the tree to the deck under the star, where the beacon stands. The main
    /// skill is sliding on ice, with roof hops. All numbers are in the region's own block coordinates.
    /// </summary>
    public sealed partial class WorldGenerator
    {
        // ------------------------------------------------------------------ layout numbers

        private const int WinterGroundY = 40;               // the plateau's snow, the lake ice and the bridge deck
        private const int WinterBridgeFromX = 30;
        private const int WinterBridgeToX = 53;
        private const int WinterBridgeZ = 38;               // the bridge's two rows are z 38 and 39

        private static readonly Vector2 WinterLobeA = new Vector2(64f, 44f);
        private const float WinterLobeARadius = 13f;
        private static readonly Vector2 WinterLobeB = new Vector2(86f, 68f);
        private const float WinterLobeBRadius = 27f;
        private static readonly Vector2 WinterMain = new Vector2(142f, 122f);
        private const float WinterMainRadius = 66f;

        // The lake: an ellipse of slippery ice crossed south to north along x = 86, with three channels of open water.
        private static readonly Vector2 LakeCentre = new Vector2(86f, 68f);
        private const float LakeRadiusX = 16f;
        private const float LakeRadiusZ = 18f;
        private const int LakeRouteX = 86;
        private static readonly int[] LakeChannelStarts = { 58, 68, 78 };
        private const int LakeChannelWidth = 4;

        private static readonly Vector2 WinterSquare = new Vector2(108.5f, 98.5f);
        private const float WinterSquareRadius = 6.5f;

        // The roof row: four houses along z with their ridges on x = 130, each floor a block higher.
        private const int RoofRowX0 = 127;
        private const int RoofRowWidth = 7;
        private const int RoofRidgeX = 130;
        private static readonly int[] RoofRowZ0 = { 104, 116, 128, 140 };
        private const int RoofHouseLength = 8;
        private const int RoofStairFromZ = 94;              // the stair up to the first ridge runs z 94..102

        // The scaffold beside the snowman: flights along z in two lanes, landings at each end, a spine between.
        private const int ScaffoldLaneA = 164;              // cells 164..165
        private const int ScaffoldLaneB = 167;              // cells 167..168
        private const int ScaffoldSouthZ = 140;             // landings z 140..141 and 150..151
        private const int ScaffoldNorthZ = 150;
        private const int ScaffoldBase = 52;                // the first landing, level with the last ridge
        private const int ScaffoldFlight = 8;

        private static readonly Vector2 SnowmanCentre = new Vector2(152.5f, 152.5f);
        private const int SnowmanHill = 6;

        // The chute: three cells wide on x 175..177, from the scaffold's top walkway down to the tree's platform.
        private const int ChuteX0 = 175;
        private const int ChuteX1 = 177;
        private const int ChuteTopZ = 149;
        private const int ChuteBottomZ = 114;
        private const int PlatformY = 65;

        // The Christmas tree: a cone of spruce from y 43 (radius 14) to its cut top at y 90, the deck at 91.
        private static readonly Vector2 XmasTreeCentre = new Vector2(176.5f, 100.5f);
        private const int XmasTreeConeBase = 43;
        private const float XmasTreeConeRadius = 14f;
        private const float XmasTreeConeHeight = 56f;
        private const int XmasTreeDeckY = 91;
        private const float XmasTreeDeckRadius = 5.2f;
        private const int GarlandPitch = 14;                // blocks climbed per turn
        private const int GarlandTop = 90;
        private const float GarlandHalfWidth = 1.6f;
        private static readonly Vector3 WinterFinish = new Vector3(169.5f, 91.02f, 102.5f);

        private readonly List<(Vector2 a, Vector2 b)> _winterPaths = new List<(Vector2, Vector2)>();

        private IEnumerable<object> GenerateWinterlightVillage()
        {
            _winterPaths.Add((new Vector2(53.5f, 39f), new Vector2(86.5f, 46.5f)));
            _winterPaths.Add((new Vector2(86.5f, 89.5f), new Vector2(100.5f, 96.5f)));
            _winterPaths.Add((new Vector2(100.5f, 96.5f), new Vector2(130.5f, 92.5f)));

            WinterBridge();
            yield return null;
            foreach (object step in WinterPlateau())
            {
                yield return step;
            }
            FrozenLake();
            yield return null;
            WinterPaths();
            WinterSquareAndMarket();
            yield return null;
            foreach (object step in WinterHouses())
            {
                yield return step;
            }
            SkyWalk();
            yield return null;
            Snowman();
            yield return null;
            Scaffold();
            IceChute();
            yield return null;
            foreach (object step in ChristmasTree())
            {
                yield return step;
            }
            foreach (object step in PlantSpruces())
            {
                yield return step;
            }
            DescribeWinterlightVillage();
            foreach (object step in _v.RebuildEmittersAndHeightSteps())
            {
                yield return step;
            }
        }

        // ------------------------------------------------------------------ shape of the land

        private static float LobeInside(Vector2 p, Vector2 centre, float radius)
        {
            return 1f - Vector2.Distance(p, centre) / radius;
        }

        /// <summary>How far inside the plateau's outline a column lies: 0 outside, rising towards each lobe's middle.</summary>
        private static float WinterInside(int x, int z)
        {
            Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
            Vector2 d = p - WinterMain;
            float angle = Mathf.Atan2(d.y, d.x);
            float radius = WinterMainRadius + Noise.Perlin2(Mathf.Cos(angle) * 2f + 3f, Mathf.Sin(angle) * 2f + 5f, 1301) * 5f;
            float main = 1f - d.magnitude / radius;
            float a = LobeInside(p, WinterLobeA, WinterLobeARadius);
            float b = LobeInside(p, WinterLobeB, WinterLobeBRadius);
            return Mathf.Max(0f, Mathf.Max(main, Mathf.Max(a, b)));
        }

        private static bool InLake(int x, int z)
        {
            float dx = (x + 0.5f - LakeCentre.x) / LakeRadiusX;
            float dz = (z + 0.5f - LakeCentre.y) / LakeRadiusZ;
            return dx * dx + dz * dz <= 1f;
        }

        private static bool InLakeChannel(int z)
        {
            foreach (int start in LakeChannelStarts)
            {
                if (z >= start && z < start + LakeChannelWidth)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The snow's height: soft drifts and hills, flat where the climb crosses (the paths, the lake and its shore,
        /// the village, round the tree), and a hill under the snowman.
        /// </summary>
        private float WinterGround(int x, int z)
        {
            Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
            float flat = float.MaxValue;
            foreach (var (a, b) in _winterPaths)
            {
                flat = Mathf.Min(flat, SegmentDistance(p, a, b) - 3f);
            }
            float lakeX = (p.x - LakeCentre.x) / (LakeRadiusX + 5f);
            float lakeZ = (p.y - LakeCentre.y) / (LakeRadiusZ + 5f);
            flat = Mathf.Min(flat, (Mathf.Sqrt(lakeX * lakeX + lakeZ * lakeZ) - 1f) * 20f);
            float villageX = Mathf.Max(0f, Mathf.Max(98f - p.x, p.x - 138f));
            float villageZ = Mathf.Max(0f, Mathf.Max(88f - p.y, p.y - 152f));
            flat = Mathf.Min(flat, Mathf.Sqrt(villageX * villageX + villageZ * villageZ));
            flat = Mathf.Min(flat, Vector2.Distance(p, XmasTreeCentre) - 20f);
            flat = Mathf.Min(flat, Vector2.Distance(p, WinterLobeA) - 8f);
            flat = Mathf.Min(flat, Mathf.Max(0f, Mathf.Max(160f - p.x, p.x - 182f)) + Mathf.Max(0f, Mathf.Max(108f - p.y, p.y - 156f)));
            float drift = Mathf.Max(0f, Noise.Perlin2(x * 0.04f, z * 0.04f, 1302) + 0.2f) * 4f + Noise.Perlin2(x * 0.11f, z * 0.11f, 1303) * 0.6f;
            float h = WinterGroundY + drift * Mathf.Clamp01(flat / 8f);
            float hill = 1f - Vector2.Distance(p, SnowmanCentre) / 16f;
            if (hill > 0f)
            {
                h = Mathf.Max(h, WinterGroundY + SnowmanHill * Mathf.SmoothStep(0f, 1f, hill));
            }
            return h;
        }

        private int WinterGroundAt(int x, int z)
        {
            return Mathf.RoundToInt(WinterGround(x, z));
        }

        private bool NearWinterPath(Vector2 p, float distance)
        {
            foreach (var (a, b) in _winterPaths)
            {
                if (SegmentDistance(p, a, b) < distance)
                {
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ from level 2's tower

        /// <summary>A plank bridge with string-lit rails from the clock tower's top balcony east to the plateau.</summary>
        private void WinterBridge()
        {
            for (int x = WinterBridgeFromX; x <= WinterBridgeToX; x++)
            {
                for (int z = WinterBridgeZ; z <= WinterBridgeZ + 1; z++)
                {
                    Put(x, WinterGroundY, z, BlockType.Planks);
                    Put(x, WinterGroundY - 1, z, BlockType.Timber);
                    if (Noise.Hash01(x, 1, z, 1311) < 0.35f)
                    {
                        Put(x, WinterGroundY - 2, z, BlockType.Icicle);
                    }
                }
                bool post = (x - WinterBridgeFromX) % 4 == 0;
                foreach (int z in new[] { WinterBridgeZ - 1, WinterBridgeZ + 2 })
                {
                    Put(x, WinterGroundY, z, BlockType.Timber);
                    Put(x, WinterGroundY + 1, z, post ? BlockType.Timber : BlockType.StringLights);
                    if (post)
                    {
                        Put(x, WinterGroundY + 2, z, BlockType.Lantern);
                    }
                }
            }
            // Two piers taper down into the dusk.
            foreach (int px in new[] { 38, 47 })
            {
                for (int y = WinterGroundY - 2; y >= WinterGroundY - 20; y--)
                {
                    int r = y > WinterGroundY - 12 ? 1 : 0;
                    for (int dx = -r; dx <= r; dx++)
                    {
                        for (int dz = 0; dz <= 1; dz++)
                        {
                            Put(px + dx, y, WinterBridgeZ + dz, (y & 3) == 0 ? BlockType.PackedIce : BlockType.Basalt);
                        }
                    }
                }
            }
        }

        /// <summary>Snow over a little soil and a deep body of basalt with ice seams, tapering to a point beneath.</summary>
        private IEnumerable<object> WinterPlateau()
        {
            for (int x = 40; x < _v.SizeX - 1; x++)
            {
                if ((x & 1) == 1)
                {
                    yield return null;
                }
                for (int z = 1; z < _v.SizeZ - 1; z++)
                {
                    float inside = WinterInside(x, z);
                    if (inside <= 0f)
                    {
                        continue;
                    }
                    int top = WinterGroundAt(x, z);
                    int depth = 3 + Mathf.RoundToInt(34f * Mathf.Pow(inside, 0.55f) + Noise.Perlin2(x * 0.2f, z * 0.2f, 1321) * 3f);
                    int bottom = Mathf.Max(2, top - depth);
                    for (int y = bottom; y <= top; y++)
                    {
                        BlockType b;
                        if (y == top)
                        {
                            b = BlockType.Snow;
                        }
                        else if (y >= top - 2)
                        {
                            b = BlockType.Dirt;
                        }
                        else
                        {
                            b = (y + (int)(Noise.Perlin2(x * 0.1f, z * 0.1f, 1322) * 4f)) % 7 == 0 ? BlockType.PackedIce : BlockType.Basalt;
                        }
                        Put(x, y, z, b);
                    }
                    if (HasIcicleUnder(x, z, bottom))
                    {
                        Put(x, bottom - 1, z, BlockType.Icicle);
                    }
                }
            }
        }

        private static bool HasIcicleUnder(int x, int z, int bottom)
        {
            return bottom > 3 && Noise.Hash01(x, bottom, z, 1323) < 0.08f;
        }

        /// <summary>
        /// The frozen lake: slippery ice over dark water, flat with the shore, and three channels of open water across
        /// it, each four blocks wide: further than a safe jump from snow, easy with a run-up on the ice.
        /// </summary>
        private void FrozenLake()
        {
            int x0 = Mathf.FloorToInt(LakeCentre.x - LakeRadiusX) - 1;
            int x1 = Mathf.CeilToInt(LakeCentre.x + LakeRadiusX) + 1;
            int z0 = Mathf.FloorToInt(LakeCentre.y - LakeRadiusZ) - 1;
            int z1 = Mathf.CeilToInt(LakeCentre.y + LakeRadiusZ) + 1;
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    if (!InLake(x, z))
                    {
                        continue;
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                    for (int y = WinterGroundY + 1; y <= WinterGroundY + 4; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    Put(x, WinterGroundY, z, InLakeChannel(z) ? BlockType.Water : BlockType.LakeIce);
                    for (int y = WinterGroundY - 3; y < WinterGroundY; y++)
                    {
                        Put(x, y, z, BlockType.Water);
                    }
                    Put(x, WinterGroundY - 4, z, BlockType.PackedIce);
                }
            }
            // Reeds of ice frozen at the shore, and lanterns on poles at each end of the crossing.
            for (int x = x0 - 2; x <= x1 + 2; x++)
            {
                for (int z = z0 - 2; z <= z1 + 2; z++)
                {
                    if (InLake(x, z) || !(InLake(x + 1, z) || InLake(x - 1, z) || InLake(x, z + 1) || InLake(x, z - 1)))
                    {
                        continue;
                    }
                    if (Mathf.Abs(x - LakeRouteX) > 3 && Noise.Hash01(x, 2, z, 1331) < 0.3f)
                    {
                        Put(x, WinterGroundY + 1, z, BlockType.Icicle);
                    }
                }
            }
            foreach (int z in new[] { z0 - 1, z1 + 1 })
            {
                PutLanternPost(LakeRouteX - 2, WinterGroundY + 1, z, 2, BlockType.SpruceLog);
                PutLanternPost(LakeRouteX + 3, WinterGroundY + 1, z, 2, BlockType.SpruceLog);
            }
        }

        /// <summary>Trodden cobble lanes along the route, and candy-cane posts where the lane enters the village.</summary>
        private void WinterPaths()
        {
            foreach (var (a, b) in _winterPaths)
            {
                int minX = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - 3);
                int maxX = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + 3);
                int minZ = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - 3);
                int maxZ = Mathf.CeilToInt(Mathf.Max(a.y, b.y) + 3);
                for (int x = minX; x <= maxX; x++)
                {
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        float d = SegmentDistance(new Vector2(x + 0.5f, z + 0.5f), a, b);
                        if (d > 1.4f || WinterInside(x, z) <= 0f || InLake(x, z))
                        {
                            continue;
                        }
                        _blossomKeepClear.Add(ColumnKey(x, z));
                        float pick = Noise.Hash01(x, 3, z, 1341);
                        if (d > 0.9f && pick < 0.4f)
                        {
                            continue;
                        }
                        int ground = WinterGroundAt(x, z);
                        Put(x, ground, z, pick < 0.6f ? BlockType.Stone : (pick < 0.85f ? BlockType.DeepRock : BlockType.PackedIce));
                    }
                }
            }
            foreach (int dz in new[] { -2, 2 })
            {
                int x = 99;
                int z = 96 + dz;
                int g = WinterGroundAt(x, z);
                for (int y = g + 1; y <= g + 4; y++)
                {
                    Put(x, y, z, BlockType.CandyCane);
                }
                Put(x + 1, g + 4, z, BlockType.CandyCane);
                Put(x + 1, g + 3, z, BlockType.CandyCane);
                _blossomKeepClear.Add(ColumnKey(x, z));
            }
        }

        /// <summary>The village square: cobbles, a small decorated tree, lantern posts and four market stalls.</summary>
        private void WinterSquareAndMarket()
        {
            int cx = Mathf.FloorToInt(WinterSquare.x);
            int cz = Mathf.FloorToInt(WinterSquare.y);
            int r = Mathf.CeilToInt(WinterSquareRadius) + 5;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    int x = cx + dx;
                    int z = cz + dz;
                    if (d > WinterSquareRadius + 4.5f)
                    {
                        continue;
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                    if (d > WinterSquareRadius)
                    {
                        continue;
                    }
                    int g = WinterGroundAt(x, z);
                    Put(x, g, z, (Mathf.FloorToInt(d) % 2 == 0) ? BlockType.PaleBrick : BlockType.Stone);
                    for (int y = g + 1; y <= g + 4; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                }
            }
            // The square's tree stands on its north side, clear of the lane across the south.
            int firZ = cz + 3;
            GrowFir(cx, WinterGroundAt(cx, firZ) + 1, firZ, 9, 3.2f, true);
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 0.5f;
                int x = Mathf.RoundToInt(cx + Mathf.Cos(a) * 5.5f);
                int z = Mathf.RoundToInt(cz + Mathf.Sin(a) * 5.5f);
                if (!NearWinterPath(new Vector2(x + 0.5f, z + 0.5f), 1.8f))
                {
                    PutLanternPost(x, WinterGroundAt(x, z) + 1, z, 2, BlockType.SpruceLog);
                }
            }
            // Market stalls round the square's north side, away from the lane along its south.
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * (0.15f + i * 0.23f);
                int sx = Mathf.RoundToInt(cx + Mathf.Cos(a) * 9f);
                int sz = Mathf.RoundToInt(cz + Mathf.Sin(a) * 9f);
                MarketStall(sx, sz, i);
            }
        }

        /// <summary>A stall: four timber posts, a counter with parcels, a striped cloth awning and a lantern.</summary>
        private void MarketStall(int cx, int cz, int index)
        {
            int g = WinterGroundAt(cx, cz);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 0; dz++)
                {
                    int x = cx + dx;
                    int z = cz + dz;
                    bool corner = dx != 0;
                    Put(x, g, z, BlockType.Planks);
                    for (int y = g + 1; y <= g + 3; y++)
                    {
                        Put(x, y, z, corner ? BlockType.Timber : BlockType.Air);
                    }
                    if (!corner)
                    {
                        Put(x, g + 1, z, BlockType.Planks);
                        if (dz == 0)
                        {
                            Put(x, g + 2, z, index % 2 == 0 ? BlockType.GiftBox : BlockType.Lantern);
                        }
                    }
                    Put(x, g + 4, z, (dx + index) % 2 == 0 ? BlockType.RedCloth : BlockType.WhiteTrim);
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
        }

        // ------------------------------------------------------------------ the village and its roofs

        private static readonly (int x, int z, int w, int d)[] WinterHouseLots =
        {
            (112, 106, 7, 6), (100, 108, 6, 7), (116, 82, 7, 6), (104, 76, 6, 7), (138, 92, 7, 6), (142, 104, 6, 7),
            (110, 120, 7, 6), (112, 134, 6, 7), (96, 122, 7, 6), (142, 118, 7, 6)
        };

        private CottageStyle WinterCottage(int? floor)
        {
            return new CottageStyle { Ground = WinterGroundAt, Footing = BlockType.Stone, Post = BlockType.SpruceLog, Trim = BlockType.Timber, Floor = floor };
        }

        private bool WinterLotFree(RectInt lot)
        {
            for (int x = lot.xMin - 2; x < lot.xMax + 2; x++)
            {
                for (int z = lot.yMin - 2; z < lot.yMax + 2; z++)
                {
                    Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
                    if (WinterInside(x, z) < 0.1f || InLake(x, z) || _blossomKeepClear.Contains(ColumnKey(x, z)))
                    {
                        return false;
                    }
                    if (NearWinterPath(p, 2.5f) || Vector2.Distance(p, WinterSquare) < WinterSquareRadius + 5f)
                    {
                        return false;
                    }
                    if (x >= RoofRowX0 - 3 && x < RoofRowX0 + RoofRowWidth + 3 && z >= RoofStairFromZ - 2)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>
        /// The houses: timber and pale brick with deep snow on their roofs and warm windows. The four in the roof row
        /// step up a block each, so their ridges make a path of short hops; a stair climbs to the first ridge.
        /// </summary>
        private IEnumerable<object> WinterHouses()
        {
            BlockType[] walls = { BlockType.Timber, BlockType.PaleBrick, BlockType.Timber, BlockType.Stone };
            for (int i = 0; i < RoofRowZ0.Length; i++)
            {
                var lot = new RectInt(RoofRowX0, RoofRowZ0[i], RoofRowWidth, RoofHouseLength);
                _cottageLots.Add(lot);
                BuildCottage(lot, walls[i % walls.Length], BlockType.Snow, true, i, WinterCottage(WinterGroundY + i));
                yield return null;
            }
            // The stair onto the first ridge, three wide, a step a block, on a timber frame.
            int ridge = RoofRidgeY(0);
            for (int z = RoofStairFromZ; z < RoofRowZ0[0] - 1; z++)
            {
                int top = ridge - (RoofRowZ0[0] - 2 - z);
                for (int x = RoofRidgeX - 1; x <= RoofRidgeX + 1; x++)
                {
                    Put(x, top, z, BlockType.Planks);
                    for (int y = WinterGroundY + 1; y < top; y++)
                    {
                        Put(x, y, z, x == RoofRidgeX ? BlockType.Air : BlockType.Timber);
                    }
                    for (int y = top + 1; y <= top + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            PutLanternPost(RoofRidgeX - 2, WinterGroundY + 1, RoofStairFromZ, 2, BlockType.Timber);
            PutLanternPost(RoofRidgeX + 2, WinterGroundY + 1, RoofStairFromZ, 2, BlockType.Timber);
            // String lights along every eave of the roof row.
            for (int i = 0; i < RoofRowZ0.Length; i++)
            {
                int eave = WinterGroundY + i + 5;
                for (int z = RoofRowZ0[i] - 1; z <= RoofRowZ0[i] + RoofHouseLength; z++)
                {
                    if ((z & 1) == 0)
                    {
                        Put(RoofRowX0 - 1, eave - 1, z, BlockType.Icicle);
                        Put(RoofRowX0 + RoofRowWidth, eave - 1, z, BlockType.Icicle);
                    }
                }
            }

            int built = 0;
            foreach (var (x, z, w, d) in WinterHouseLots)
            {
                var lot = new RectInt(x, z, w, d);
                if (!WinterLotFree(lot))
                {
                    continue;
                }
                Vector2 centre = new Vector2(x + w * 0.5f, z + d * 0.5f);
                bool doorSouth = centre.y > WinterSquare.y;
                _cottageLots.Add(lot);
                BuildCottage(lot, walls[built % walls.Length], built % 3 == 2 ? BlockType.Slate : BlockType.Snow, doorSouth, built, WinterCottage(null));
                built++;
                yield return null;
            }
        }

        /// <summary>The height of a roof-row house's ridge block (BuildCottage's roof: floor + 5 + layers - 1).</summary>
        private static int RoofRidgeY(int house)
        {
            return WinterGroundY + house + 5 + (RoofRowWidth + 3) / 2 - 1;
        }

        /// <summary>A timber sky walk from the last ridge east to the scaffold, lit along both rails.</summary>
        private void SkyWalk()
        {
            int y = ScaffoldBase;
            for (int x = RoofRidgeX + 1; x < ScaffoldLaneA; x++)
            {
                for (int z = ScaffoldSouthZ; z <= ScaffoldSouthZ + 1; z++)
                {
                    Put(x, y, z, BlockType.Planks);
                    for (int k = 1; k <= 3; k++)
                    {
                        Put(x, y + k, z, BlockType.Air);
                    }
                }
                bool post = (x - RoofRidgeX) % 4 == 0;
                foreach (int z in new[] { ScaffoldSouthZ - 1, ScaffoldSouthZ + 2 })
                {
                    if (x <= RoofRowX0 + RoofRowWidth)
                    {
                        continue;
                    }
                    Put(x, y, z, BlockType.Timber);
                    Put(x, y + 1, z, post ? BlockType.Timber : BlockType.StringLights);
                }
                if (post && x > RoofRowX0 + RoofRowWidth + 1)
                {
                    for (int k = y - 1; k > WinterGroundAt(x, ScaffoldSouthZ); k--)
                    {
                        Put(x, k, ScaffoldSouthZ, BlockType.SpruceLog);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ the snowman house

        private void SnowSphere(Vector3 centre, float radius, int seed)
        {
            int r = Mathf.CeilToInt(radius);
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        Vector3 p = new Vector3(dx, dy, dz);
                        if (p.magnitude > radius + Noise.Perlin3(dx * 0.4f, dy * 0.4f, dz * 0.4f, seed) * 0.4f)
                        {
                            continue;
                        }
                        Put(Mathf.FloorToInt(centre.x) + dx, Mathf.FloorToInt(centre.y) + dy, Mathf.FloorToInt(centre.z) + dz, BlockType.Snow);
                    }
                }
            }
        }

        /// <summary>
        /// The snowman house on its hill: three balls of snow, coal eyes and buttons, a carrot nose, stick arms, a top hat
        /// with a red band, a door and lit windows; all facing south towards the village.
        /// </summary>
        private void Snowman()
        {
            int cx = Mathf.FloorToInt(SnowmanCentre.x);
            int cz = Mathf.FloorToInt(SnowmanCentre.y);
            int g = WinterGroundY + SnowmanHill;
            var body = new Vector3(cx, g + 8, cz);
            var middle = new Vector3(cx, g + 20, cz);
            var head = new Vector3(cx, g + 30, cz);
            SnowSphere(body, 9f, 1351);
            SnowSphere(middle, 6.5f, 1352);
            SnowSphere(head, 4.5f, 1353);
            for (int x = cx - 12; x <= cx + 12; x++)
            {
                for (int z = cz - 12; z <= cz + 12; z++)
                {
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            // Face: coal eyes, a carrot nose and a smile on the south side of the head.
            int faceZ = cz - 5;
            Put(cx - 2, (int)head.y + 1, faceZ + 1, BlockType.Basalt);
            Put(cx + 2, (int)head.y + 1, faceZ + 1, BlockType.Basalt);
            Put(cx, (int)head.y, faceZ, BlockType.StrataOchre);
            Put(cx, (int)head.y, faceZ - 1, BlockType.StrataOchre);
            Put(cx, (int)head.y, faceZ - 2, BlockType.StrataOchre);
            for (int dx = -2; dx <= 2; dx++)
            {
                Put(cx + dx, (int)head.y - 2 + (Mathf.Abs(dx) == 2 ? 1 : 0), faceZ + 1, BlockType.Basalt);
            }
            // Buttons down the middle ball.
            for (int k = -3; k <= 3; k += 3)
            {
                Put(cx, (int)middle.y + k, cz - 7, BlockType.Basalt);
            }
            // Stick arms, raised a little, east and west.
            for (int k = 0; k < 7; k++)
            {
                Put(cx - 6 - k, (int)middle.y + 1 + k / 2, cz, BlockType.SpruceLog);
                Put(cx + 6 + Mathf.Min(k, 3), (int)middle.y + 1 + k / 2, cz - Mathf.Max(0, k - 3), BlockType.SpruceLog);
            }
            // The hat: a wide brim and a tall crown with a red band.
            int brim = (int)head.y + 4;
            for (int dx = -6; dx <= 6; dx++)
            {
                for (int dz = -6; dz <= 6; dz++)
                {
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d <= 5.8f)
                    {
                        Put(cx + dx, brim, cz + dz, BlockType.Basalt);
                    }
                    if (d <= 3.6f)
                    {
                        for (int y = brim + 1; y <= brim + 7; y++)
                        {
                            Put(cx + dx, y, cz + dz, y == brim + 1 || y == brim + 2 ? BlockType.RedCloth : BlockType.Basalt);
                        }
                    }
                }
            }
            Put(cx + 3, brim + 2, cz - 2, BlockType.Bauble);
            // A door and windows on the body: it is a house.
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int y = g + 1; y <= g + 3; y++)
                {
                    Put(cx + dx, y, cz - 9, dx == 0 && y == g + 3 ? BlockType.Lantern : BlockType.Timber);
                }
            }
            foreach (var (wx, wy) in new[] { (-5, 8), (5, 8), (-3, 12), (3, 12) })
            {
                float d = Mathf.Sqrt(81f - wx * wx - (wy - 8) * (wy - 8));
                Put(cx + wx, g + wy, Mathf.RoundToInt(cz - d), BlockType.Window);
            }
        }

        /// <summary>
        /// The scaffold beside the snowman: three flights of eight steps that switch back between two lanes, timber
        /// landings at each end, a lit timber spine between the lanes and rails on the outside. It climbs from the sky
        /// walk to the top walkway, which runs east to the ice chute.
        /// </summary>
        private void Scaffold()
        {
            int h = ScaffoldBase;
            ScaffoldLanding(ScaffoldSouthZ, h);
            for (int flight = 0; flight < 3; flight++)
            {
                bool north = flight % 2 == 0;
                int lane = north ? ScaffoldLaneA : ScaffoldLaneB;
                int railX = north ? ScaffoldLaneA - 1 : ScaffoldLaneB + 2;
                for (int i = 0; i < ScaffoldFlight; i++)
                {
                    h++;
                    int z = north ? ScaffoldSouthZ + 2 + i : ScaffoldNorthZ - 1 - i;
                    for (int x = lane; x <= lane + 1; x++)
                    {
                        Put(x, h, z, BlockType.Planks);
                        Put(x, h - 1, z, BlockType.Timber);
                        for (int y = h + 1; y <= h + 3; y++)
                        {
                            Put(x, y, z, BlockType.Air);
                        }
                    }
                    Put(railX, h + 1, z, i % 3 == 0 ? BlockType.Timber : BlockType.StringLights);
                    Put(railX, h, z, BlockType.Timber);
                }
                ScaffoldLanding(north ? ScaffoldNorthZ : ScaffoldSouthZ, h);
            }
            // The spine between the lanes, from the ground to above the top landing.
            for (int z = ScaffoldSouthZ + 2; z < ScaffoldNorthZ; z++)
            {
                for (int y = WinterGroundAt(ScaffoldLaneA + 2, z); y <= h + 3; y++)
                {
                    Put(ScaffoldLaneA + 2, y, z, (y + z) % 5 == 0 ? BlockType.StringLights : BlockType.Timber);
                }
            }
            // The top walkway east to the chute.
            for (int x = ScaffoldLaneA + 5; x <= ChuteX1; x++)
            {
                for (int z = ScaffoldNorthZ; z <= ScaffoldNorthZ + 1; z++)
                {
                    Put(x, h, z, BlockType.Planks);
                    Put(x, h - 1, z, BlockType.Timber);
                    for (int y = h + 1; y <= h + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                }
                Put(x, h + 1, ScaffoldNorthZ + 2, x % 3 == 0 ? BlockType.Timber : BlockType.StringLights);
                Put(x, h, ScaffoldNorthZ + 2, BlockType.Timber);
            }
            Put(ChuteX1 + 1, h + 1, ScaffoldNorthZ, BlockType.Timber);
            Put(ChuteX1 + 1, h + 1, ScaffoldNorthZ + 1, BlockType.Timber);
            Put(ChuteX1 + 1, h + 2, ScaffoldNorthZ + 1, BlockType.Lantern);
        }

        /// <summary>A landing across both lanes and the spine, on posts at its corners.</summary>
        private void ScaffoldLanding(int z0, int y)
        {
            for (int x = ScaffoldLaneA; x <= ScaffoldLaneB + 1; x++)
            {
                for (int z = z0; z <= z0 + 1; z++)
                {
                    Put(x, y, z, BlockType.Planks);
                    for (int k = 1; k <= 3; k++)
                    {
                        Put(x, y + k, z, BlockType.Air);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            foreach (int x in new[] { ScaffoldLaneA, ScaffoldLaneB + 1 })
            {
                foreach (int z in new[] { z0, z0 + 1 })
                {
                    if ((z == z0) == (z0 == ScaffoldSouthZ))
                    {
                        for (int k = y - 1; k > WinterGroundAt(x, z); k--)
                        {
                            if (_v.Get(x, k, z) == BlockType.Air)
                            {
                                Put(x, k, z, BlockType.SpruceLog);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>The scaffold's top step height.</summary>
        private static int ScaffoldTop => ScaffoldBase + 3 * ScaffoldFlight;

        /// <summary>
        /// The ice chute: a slippery run three wide between snow walls, dropping a block every few cells from the top
        /// walkway down to the platform at the foot of the garland. Its trestles stand on the snow.
        /// </summary>
        private void IceChute()
        {
            for (int z = ChuteTopZ; z >= ChuteBottomZ; z--)
            {
                int top = ChuteHeight(z);
                for (int x = ChuteX0 - 1; x <= ChuteX1 + 1; x++)
                {
                    bool wall = x < ChuteX0 || x > ChuteX1;
                    Put(x, top, z, wall ? BlockType.Snow : BlockType.LakeIce);
                    Put(x, top - 1, z, BlockType.Timber);
                    if (wall)
                    {
                        Put(x, top + 1, z, z % 4 == 0 ? BlockType.StringLights : BlockType.Snow);
                    }
                    else
                    {
                        for (int y = top + 1; y <= top + 4; y++)
                        {
                            Put(x, y, z, BlockType.Air);
                        }
                    }
                }
                if (z % 6 == 0)
                {
                    foreach (int x in new[] { ChuteX0 - 1, ChuteX1 + 1 })
                    {
                        for (int y = top - 2; y > WinterGroundAt(x, z); y--)
                        {
                            Put(x, y, z, BlockType.SpruceLog);
                        }
                    }
                }
                for (int x = ChuteX0 - 3; x <= ChuteX1 + 3; x++)
                {
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
        }

        private static int ChuteHeight(int z)
        {
            float t = (z - ChuteBottomZ) / (float)(ChuteTopZ + 1 - ChuteBottomZ);
            return PlatformY + 1 + Mathf.RoundToInt(t * (ScaffoldTop - PlatformY - 1));
        }

        // ------------------------------------------------------------------ the Christmas tree

        private static float XmasTreeRadiusAt(float y)
        {
            return XmasTreeConeRadius * Mathf.Clamp01(1f - (y - XmasTreeConeBase) / XmasTreeConeHeight);
        }

        /// <summary>Where the garland's middle runs at a height: out from the cone, never closer than past the deck's rim.</summary>
        private static float GarlandRadius(float y)
        {
            return Mathf.Max(XmasTreeRadiusAt(y) + 2.2f, XmasTreeDeckRadius + GarlandHalfWidth);
        }

        private static float GarlandEndAngle => (GarlandTop - PlatformY) / (float)GarlandPitch * Mathf.PI * 2f;

        private static int GarlandHeight(float angle)
        {
            return PlatformY + Mathf.Min(GarlandTop - PlatformY, Mathf.FloorToInt(angle / (Mathf.PI * 2f) * GarlandPitch));
        }

        private static Vector2 GarlandPoint(float angle, int height)
        {
            float r = GarlandRadius(height);
            return XmasTreeCentre + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * r;
        }

        /// <summary>
        /// The Christmas tree: a trunk, a cone of spruce in drooping tiers hung with baubles and lights, a platform on
        /// its north side where the chute ends, a garland that winds up round it a block at a time, the deck on its
        /// cut top with the beacon's dais, the star floating above, and parcels round its foot.
        /// </summary>
        private IEnumerable<object> ChristmasTree()
        {
            int cx = Mathf.FloorToInt(XmasTreeCentre.x);
            int cz = Mathf.FloorToInt(XmasTreeCentre.y);
            int ground = WinterGroundAt(cx, cz);
            int reach = Mathf.CeilToInt(XmasTreeConeRadius) + 9;
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                for (int z = cz - reach; z <= cz + reach; z++)
                {
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int y = ground - 2; y < XmasTreeDeckY; y++)
                    {
                        Put(cx + dx, y, cz + dz, BlockType.SpruceLog);
                    }
                }
            }
            for (int y = XmasTreeConeBase; y < XmasTreeDeckY; y++)
            {
                float tier = ((y - XmasTreeConeBase) % 5) / 4f;
                float radius = XmasTreeRadiusAt(y) * (0.78f + 0.22f * tier);
                int r = Mathf.CeilToInt(radius);
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        Vector2 p = new Vector2(cx + dx + 0.5f, cz + dz + 0.5f);
                        float d = Vector2.Distance(p, XmasTreeCentre);
                        if (d > radius + Noise.Hash01(cx + dx, y, cz + dz, 1361) * 0.5f - 0.25f)
                        {
                            continue;
                        }
                        BlockType b = BlockType.SpruceLeaves;
                        bool surface = d > radius - 1.2f;
                        if (surface)
                        {
                            float pick = Noise.Hash01(cx + dx, y, cz + dz, 1362);
                            float spiral = Mathf.Repeat(Mathf.Atan2(p.x - XmasTreeCentre.x, p.y - XmasTreeCentre.y) / (Mathf.PI * 2f) * 3f - y / 9f, 1f);
                            if (spiral < 0.06f)
                            {
                                b = BlockType.StringLights;
                            }
                            else if (pick < 0.07f)
                            {
                                b = BlockType.Bauble;
                            }
                            else if (tier >= 0.99f && pick < 0.45f)
                            {
                                b = BlockType.Snow;
                            }
                        }
                        if (_v.Get(cx + dx, y, cz + dz) == BlockType.Air)
                        {
                            Put(cx + dx, y, cz + dz, b);
                        }
                    }
                }
                if ((y & 3) == 0)
                {
                    yield return null;
                }
            }

            // The platform where the chute arrives, at the garland's foot.
            for (int x = ChuteX0 - 4; x <= ChuteX1 + 4; x++)
            {
                for (int z = ChuteBottomZ - 6; z < ChuteBottomZ; z++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), XmasTreeCentre);
                    if (d <= XmasTreeRadiusAt(PlatformY) + 0.6f)
                    {
                        continue;
                    }
                    Put(x, PlatformY, z, (x + z) % 2 == 0 ? BlockType.RedCloth : BlockType.GreenCloth);
                    Put(x, PlatformY - 1, z, BlockType.Timber);
                    for (int y = PlatformY + 1; y <= PlatformY + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    bool rim = x == ChuteX0 - 4 || x == ChuteX1 + 4;
                    if (rim)
                    {
                        Put(x, PlatformY + 1, z, z % 2 == 0 ? BlockType.StringLights : BlockType.Timber);
                    }
                }
            }
            foreach (int x in new[] { ChuteX0 - 4, ChuteX1 + 4 })
            {
                for (int y = PlatformY - 2; y > WinterGroundAt(x, ChuteBottomZ - 1); y--)
                {
                    Put(x, y, ChuteBottomZ - 1, BlockType.SpruceLog);
                }
            }
            yield return null;

            // The garland: a ribbon three blocks wide, red outside and green inside, a block higher every 1/14 turn.
            float end = GarlandEndAngle;
            for (float a = 0f; a <= end; a += 0.004f)
            {
                int h = GarlandHeight(a);
                Vector2 centre = GarlandPoint(a, h);
                int r = Mathf.CeilToInt(GarlandHalfWidth);
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        int x = Mathf.FloorToInt(centre.x) + dx;
                        int z = Mathf.FloorToInt(centre.y) + dz;
                        Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
                        if (Vector2.Distance(p, centre) > GarlandHalfWidth)
                        {
                            continue;
                        }
                        float d = Vector2.Distance(p, XmasTreeCentre);
                        if (d <= XmasTreeDeckRadius || d <= XmasTreeRadiusAt(h) + 0.5f)
                        {
                            continue;
                        }
                        bool outer = d > GarlandRadius(h) + 0.5f;
                        BlockType tread = outer ? ((x * 7 + z * 3) % 6 == 0 ? BlockType.StringLights : BlockType.RedCloth) : BlockType.GreenCloth;
                        Put(x, h, z, tread);
                        for (int y = h + 1; y <= h + 3; y++)
                        {
                            BlockType above = _v.Get(x, y, z);
                            if (above != BlockType.Air && above != BlockType.RedCloth && above != BlockType.GreenCloth && above != BlockType.StringLights)
                            {
                                Put(x, y, z, BlockType.Air);
                            }
                        }
                    }
                }
            }
            yield return null;
            // A landing at the garland's top, the finish: one step below the deck.
            int fx = Mathf.FloorToInt(WinterFinish.x);
            int fz = Mathf.FloorToInt(WinterFinish.z);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    float d = Vector2.Distance(new Vector2(fx + dx + 0.5f, fz + dz + 0.5f), XmasTreeCentre);
                    if (d <= XmasTreeDeckRadius)
                    {
                        continue;
                    }
                    Put(fx + dx, GarlandTop, fz + dz, BlockType.GreenCloth);
                    for (int y = GarlandTop + 1; y <= GarlandTop + 3; y++)
                    {
                        Put(fx + dx, y, fz + dz, BlockType.Air);
                    }
                }
            }

            // The deck on the cut top, with a gold rim, and the beacon's dais.
            int dr = Mathf.CeilToInt(XmasTreeDeckRadius);
            for (int dx = -dr; dx <= dr; dx++)
            {
                for (int dz = -dr; dz <= dr; dz++)
                {
                    Vector2 p = new Vector2(cx + dx + 0.5f, cz + dz + 0.5f);
                    float d = Vector2.Distance(p, XmasTreeCentre);
                    if (d > XmasTreeDeckRadius)
                    {
                        continue;
                    }
                    Put(cx + dx, XmasTreeDeckY, cz + dz, d > XmasTreeDeckRadius - 1f ? BlockType.GildedBrick : ((dx + dz) % 2 == 0 ? BlockType.Snow : BlockType.PaleBrick));
                    Put(cx + dx, XmasTreeDeckY - 1, cz + dz, BlockType.SpruceLeaves);
                    for (int y = XmasTreeDeckY + 1; y <= XmasTreeDeckY + 4; y++)
                    {
                        Put(cx + dx, y, cz + dz, BlockType.Air);
                    }
                }
            }
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    Put(cx + dx, XmasTreeDeckY + 1, cz + dz, dx == 0 && dz == 0 ? BlockType.GildedBrick : BlockType.PaleBrick);
                }
            }
            _layout.Beacon = new Vector3(XmasTreeCentre.x, XmasTreeDeckY + 2, XmasTreeCentre.y);

            // The star: five points of glowing gold, floating above the deck and facing south.
            const int starY = XmasTreeDeckY + 14;
            for (int dx = -6; dx <= 6; dx++)
            {
                for (int dy = -6; dy <= 6; dy++)
                {
                    float angle = Mathf.Atan2(dx, dy);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float spike = Mathf.Abs(Mathf.Repeat(angle / (Mathf.PI * 2f) * 5f, 1f) - 0.5f) * 2f;
                    if (r <= 2.6f + spike * 3.6f)
                    {
                        Put(cx + dx, starY + dy, cz, BlockType.StarGold);
                        if (r < 3f)
                        {
                            Put(cx + dx, starY + dy, cz + 1, BlockType.StarGold);
                        }
                    }
                }
            }

            // Parcels piled round the tree's foot.
            for (int i = 0; i < 14; i++)
            {
                float a = i * 0.45f + 0.3f;
                float d = XmasTreeConeRadius + 1.5f + Noise.Hash01(i, 0, 0, 1363) * 2f;
                int x = Mathf.FloorToInt(XmasTreeCentre.x + Mathf.Sin(a) * d);
                int z = Mathf.FloorToInt(XmasTreeCentre.y + Mathf.Cos(a) * d);
                if (z >= ChuteBottomZ - 7 && x >= ChuteX0 - 5 && x <= ChuteX1 + 5)
                {
                    continue;
                }
                int g = WinterGroundAt(x, z);
                int height = 1 + (int)(Noise.Hash01(i, 1, 0, 1363) * 2f);
                for (int y = g + 1; y <= g + height; y++)
                {
                    Put(x, y, z, BlockType.GiftBox);
                }
            }
        }

        // ------------------------------------------------------------------ spruce forest

        /// <summary>A spruce or fir: a straight trunk and tiers of needles narrowing to a point, snow on each tier.</summary>
        private void GrowFir(int x, int y, int z, int height, float radius, bool decorated)
        {
            for (int k = 0; k < height; k++)
            {
                Put(x, y + k, z, BlockType.SpruceLog);
            }
            for (int k = 2; k <= height + 1; k++)
            {
                float t = (k - 2) / (float)(height - 1);
                float tier = ((k - 2) % 3) / 2f;
                float r = radius * (1f - t) * (0.7f + 0.3f * tier) + 0.4f;
                int ri = Mathf.CeilToInt(r);
                for (int dx = -ri; dx <= ri; dx++)
                {
                    for (int dz = -ri; dz <= ri; dz++)
                    {
                        if ((dx == 0 && dz == 0 && k < height) || dx * dx + dz * dz > r * r)
                        {
                            continue;
                        }
                        BlockType b = BlockType.SpruceLeaves;
                        float pick = Noise.Hash01(x + dx, y + k, z + dz, 1371);
                        if (decorated && pick < 0.12f)
                        {
                            b = pick < 0.06f ? BlockType.Bauble : BlockType.StringLights;
                        }
                        else if (tier >= 0.99f && pick < 0.5f)
                        {
                            b = BlockType.Snow;
                        }
                        if (_v.Get(x + dx, y + k, z + dz) == BlockType.Air)
                        {
                            Put(x + dx, y + k, z + dz, b);
                        }
                    }
                }
            }
            Put(x, y + height + 2, z, decorated ? BlockType.StarGold : BlockType.Snow);
        }

        private IEnumerable<object> PlantSpruces()
        {
            const int cell = 7;
            for (int gx = 44; gx < _v.SizeX; gx += cell)
            {
                yield return null;
                for (int gz = 0; gz < _v.SizeZ; gz += cell)
                {
                    if (Noise.Hash01(gx, 0, gz, 1381) > 0.72f)
                    {
                        continue;
                    }
                    int x = gx + (int)(Noise.Hash01(gx, 1, gz, 1381) * (cell - 2)) + 1;
                    int z = gz + (int)(Noise.Hash01(gx, 2, gz, 1381) * (cell - 2)) + 1;
                    Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
                    if (WinterInside(x, z) < 0.06f || _blossomKeepClear.Contains(ColumnKey(x, z)) || NearWinterPath(p, 6.5f))
                    {
                        continue;
                    }
                    if (InLake(x, z) || InLake(x + 3, z) || InLake(x - 3, z) || InLake(x, z + 3) || InLake(x, z - 3))
                    {
                        continue;
                    }
                    if (Vector2.Distance(p, WinterSquare) < WinterSquareRadius + 6f || Vector2.Distance(p, XmasTreeCentre) < XmasTreeConeRadius + 10f || Vector2.Distance(p, WinterLobeA) < WinterLobeARadius)
                    {
                        continue;
                    }
                    if (x >= RoofRowX0 - 5 && x <= RoofRowX0 + RoofRowWidth + 5 && z >= RoofStairFromZ - 4 && z <= ScaffoldNorthZ + 4)
                    {
                        continue;
                    }
                    if (x >= RoofRowX0 && x <= ChuteX1 + 6 && z >= ScaffoldSouthZ - 5 && z <= ScaffoldNorthZ + 6)
                    {
                        continue;
                    }
                    if (NearWinterLot(x, z, 3))
                    {
                        continue;
                    }
                    int ground = WinterGroundAt(x, z);
                    int height = 7 + (int)(Noise.Hash01(x, 3, z, 1381) * 6f);
                    GrowFir(x, ground + 1, z, height, 2.6f + height * 0.18f, false);
                }
            }
        }

        private bool NearWinterLot(int x, int z, int margin)
        {
            foreach (RectInt lot in _cottageLots)
            {
                if (x >= lot.xMin - margin && x < lot.xMax + margin && z >= lot.yMin - margin && z < lot.yMax + margin)
                {
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ layout: route, names, whale, views

        private Vector3 WinterFeet(float x, float z)
        {
            return new Vector3(x, WinterGroundAt(Mathf.FloorToInt(x), Mathf.FloorToInt(z)) + 1.02f, z);
        }

        private void DescribeWinterlightVillage()
        {
            Vector3 beacon = _layout.Beacon;
            _layout.Spawn = _def.start;
            _layout.SpawnYaw = 90f;
            _layout.Finish = _def.finish;
            _layout.FinishYaw = 30f;

            var r = _layout.Route;
            float feet = WinterGroundY + 1.02f;
            r.Add(new RouteWaypoint(_def.start, false, "start"));
            r.Add(new RouteWaypoint(new Vector3(29.5f, feet, 38.5f), false, "tower balcony"));
            r.Add(new RouteWaypoint(new Vector3(WinterBridgeToX + 0.5f, feet, 39f), false, "lantern bridge"));
            r.Add(new RouteWaypoint(new Vector3(LakeRouteX + 0.5f, feet, 46.5f), false, "lake shore"));
            r.Add(new RouteWaypoint(new Vector3(LakeRouteX + 0.5f, feet, 55.5f), false, "lake ice") { Slide = true });
            r.Add(new RouteWaypoint(new Vector3(LakeRouteX + 0.5f, feet, 64.5f), false, "open water") { Slide = true, Jump = true });
            r.Add(new RouteWaypoint(new Vector3(LakeRouteX + 0.5f, feet, 74.5f), false, "open water") { Slide = true, Jump = true });
            r.Add(new RouteWaypoint(new Vector3(LakeRouteX + 0.5f, feet, 84.0f), false, "open water") { Slide = true, Jump = true });
            r.Add(new RouteWaypoint(new Vector3(LakeRouteX + 0.5f, feet, 89.5f), false, "north shore") { Slide = true });
            r.Add(new RouteWaypoint(WinterFeet(100.5f, 96.5f), false, "village lane"));
            r.Add(new RouteWaypoint(WinterFeet(RoofRidgeX + 0.5f, 92.5f), false, "roof stair"));
            for (int i = 0; i < RoofRowZ0.Length; i++)
            {
                float y = RoofRidgeY(i) + 1.02f;
                var start = new RouteWaypoint(new Vector3(RoofRidgeX + 0.5f, y, RoofRowZ0[i] - 0.5f), false, "roof ridge") { Jump = i > 0 };
                r.Add(start);
                if (i < RoofRowZ0.Length - 1)
                {
                    r.Add(new RouteWaypoint(new Vector3(RoofRidgeX + 0.5f, y, RoofRowZ0[i] + RoofHouseLength - 0.5f), false, "roof ridge"));
                }
            }
            float sky = ScaffoldBase + 1.02f;
            r.Add(new RouteWaypoint(new Vector3(RoofRidgeX + 0.5f, sky, ScaffoldSouthZ + 1f), false, "sky walk"));
            r.Add(new RouteWaypoint(new Vector3(ScaffoldLaneA + 1f, sky, ScaffoldSouthZ + 1f), false, "scaffold"));
            int h = ScaffoldBase;
            for (int flight = 0; flight < 3; flight++)
            {
                bool north = flight % 2 == 0;
                h += ScaffoldFlight;
                float lane = (north ? ScaffoldLaneA : ScaffoldLaneB) + 1f;
                float z = (north ? ScaffoldNorthZ : ScaffoldSouthZ) + 1f;
                r.Add(new RouteWaypoint(new Vector3(lane, h + 1.02f, z), false, "scaffold stair"));
                if (flight < 2)
                {
                    float nextLane = (north ? ScaffoldLaneB : ScaffoldLaneA) + 1f;
                    r.Add(new RouteWaypoint(new Vector3(nextLane, h + 1.02f, z), false, "scaffold landing"));
                }
            }
            float topFeet = ScaffoldTop + 1.02f;
            r.Add(new RouteWaypoint(new Vector3(ChuteX0 + 1.5f, topFeet, ScaffoldNorthZ + 1f), false, "chute top"));
            r.Add(new RouteWaypoint(new Vector3(ChuteX0 + 1.5f, ChuteHeight(ChuteBottomZ) + 1.02f, ChuteBottomZ + 0.5f), false, "ice chute") { Slide = true });
            r.Add(new RouteWaypoint(new Vector3(ChuteX0 + 1.5f, PlatformY + 1.02f, ChuteBottomZ - 2.5f), false, "garland foot"));
            float end = GarlandEndAngle;
            const float stepAngle = Mathf.PI / 6f;
            for (float a = stepAngle; a < end - stepAngle * 0.5f; a += stepAngle)
            {
                int gh = GarlandHeight(a);
                Vector2 p = GarlandPoint(a, gh);
                r.Add(new RouteWaypoint(new Vector3(p.x, gh + 1.02f, p.y), false, "garland"));
            }
            r.Add(new RouteWaypoint(_def.finish, false, "garland top"));
            r.Add(new RouteWaypoint(beacon + Vector3.down * 0.5f, false, "beacon"));

            int lakeIndex = 4;
            int villageIndex = 9;
            int roofIndex = 11;
            int scaffoldIndex = r.FindIndex(w => w.Label == "scaffold");
            int garlandIndex = r.FindIndex(w => w.Label == "garland foot");
            _layout.Islands.Add(new IslandSpec { Name = "Plateau", Center = WinterMain, Top = WinterGroundY, Radius = WinterMainRadius, Style = IslandStyle.Stone, Reachable = true, Checkpoint = r[2].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Lake", Center = LakeCentre, Top = WinterGroundY, Radius = LakeRadiusZ, Style = IslandStyle.Waterfall, Reachable = true, Checkpoint = r[3].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Village", Center = new Vector2(118f, 112f), Top = WinterGroundY, Radius = 20f, Style = IslandStyle.Garden, Reachable = true, Checkpoint = r[villageIndex].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Snowman", Center = SnowmanCentre, Top = WinterGroundY + SnowmanHill, Radius = 14f, Style = IslandStyle.Terraced, Reachable = true, Checkpoint = r[scaffoldIndex].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Tree", Center = XmasTreeCentre, Top = XmasTreeDeckY, Radius = XmasTreeConeRadius, Style = IslandStyle.Summit, Reachable = true, Checkpoint = r[garlandIndex].Position });
            _layout.Banners["Lake"] = ("Mirror lake", "Run on the ice to jump the open water");
            _layout.Banners["Village"] = ("Winterlight", "Over the snowy rooftops");
            _layout.Banners["Snowman"] = ("The snowman house", "Up the scaffold and down the chute");
            _layout.Banners["Tree"] = ("The Christmas tree", "Follow the garland to the star");
            _layout.PlaceHints.Add(new PlaceHint { Id = "ice-run", Island = "Lake", MinHeight = WinterGroundY - 1f, Text = "Ice is slippery: a run-up on it jumps further" });

            for (int i = 0; i < 3; i++)
            {
                _layout.CreatureSpawns.Add(WinterFeet(WinterSquare.x - 3f + i * 3f, WinterSquare.y + 3f) + Vector3.up * 0.03f);
            }

            // The whale circles high over the plateau, clear of the tree's star, and dives away in the east.
            _layout.WhaleLoop = new[]
            {
                new Vector3(320f, -80f, 140f),
                new Vector3(260f, 70f, 230f),
                new Vector3(150f, 124f, 250f),
                new Vector3(40f, 128f, 190f),
                new Vector3(20f, 118f, 90f),
                new Vector3(100f, 112f, -20f),
                new Vector3(230f, 100f, 10f),
                new Vector3(320f, -80f, 60f)
            };
            _layout.WhaleTitlePath = new[]
            {
                new Vector3(-20f, 100f, 10f),
                new Vector3(60f, 108f, 20f),
                new Vector3(140f, 112f, 34f),
                new Vector3(220f, 100f, 60f),
                new Vector3(320f, 70f, 80f)
            };
            _layout.WhaleShotPoint = 3;
            _layout.WhaleShotLook = _layout.WhaleLoop[3];

            Vector3 star = new Vector3(XmasTreeCentre.x, XmasTreeDeckY + 10f, XmasTreeCentre.y);
            const float dusk = 0.42f;
            AddView("approach", r[2].Position, star, dusk);
            AddView("lake", r[3].Position, new Vector3(LakeRouteX + 0.5f, WinterGroundY, 70f), dusk);
            AddView("village", r[villageIndex].Position, WinterFeet(RoofRidgeX + 0.5f, 98f) + Vector3.up * 7f, dusk);
            AddView("rooftops", r[roofIndex].Position, r[roofIndex + 3].Position, dusk);
            AddView("snowman", WinterFeet(156.5f, 114.5f), new Vector3(SnowmanCentre.x, WinterGroundY + 26f, SnowmanCentre.y), dusk);
            AddView("chute", r[garlandIndex - 2].Position, star, dusk);
            AddView("garland", WinterFeet(148.5f, 78.5f), new Vector3(XmasTreeCentre.x, PlatformY + 7f, XmasTreeCentre.y), dusk);
            AddView("summit", _def.finish, WinterFeet(WinterSquare.x, WinterSquare.y), dusk);
            AddView("night", r[villageIndex].Position, star, 0.8f);
            AddView("whale", r[3].Position, _layout.WhaleShotLook, dusk, ViewKind.Whale);
            AddView("tuft", r[villageIndex].Position, WinterFeet(WinterSquare.x, WinterSquare.y + 3f), dusk, ViewKind.Tuft);
        }
    }
}
