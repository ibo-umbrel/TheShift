using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// Level 4, the giant archway (concept: docs/level-plan.md, references in reference/concept/builds and
    /// reference/concept/levels/004/refs). It starts on the deck of level 3's Christmas tree: a bridge runs east and two
    /// drops lead down onto a forested river valley in the afternoon sun. A giant stone beast stands in the river: up
    /// its tail, along its back past the tent on it, and a drop off its flank to the far bank. Across the valley a huge
    /// red rock arch stands with a town along its flat top. Chains and carved switchback stairs climb its south leg;
    /// along the town's street a shaft drops onto houses hanging under the arch on chains, each a drop lower than the
    /// last; a chain up a second shaft returns to the street, and a last chain climbs the summit tower to the beacon.
    /// The main skills are drops and climbing chains. All numbers are in the region's own block coordinates.
    /// </summary>
    public sealed partial class WorldGenerator
    {
        // ------------------------------------------------------------------ layout numbers

        private const int ArchwayGroundY = 30;              // the valley floor's top block
        private const int ArchwayDeckY = 41;                // level 3's tree deck, which the bridge leaves from
        private const int ArchwayBridgeFromX = 37;
        private const int ArchwayBridgeToX = 70;
        private const int ArchwayBridgeZ = 62;              // the bridge's two rows are z 62 and 63

        private static readonly RectInt DropPillar = new RectInt(72, 60, 6, 6);
        private const int DropPillarTop = 36;
        private static readonly RectInt ValleySpur = new RectInt(79, 58, 14, 10);

        private static readonly Vector2 ArchwayValleyCentre = new Vector2(140f, 120f);
        private const float ArchwayValleyRadiusX = 66f;
        private const float ArchwayValleyRadiusZ = 92f;
        private const int RiverX0 = 124;
        private const int RiverX1 = 132;
        private const int RiverFromZ = 36;
        private const int RiverToZ = 204;

        // The stone beast: an ellipsoid body across the river, its back cut flat, a tail ramp to the west bank.
        private static readonly Vector3 BeastCentre = new Vector3(128f, 40f, 100f);
        private static readonly Vector3 BeastRadii = new Vector3(16f, 8f, 7f);
        private const int BeastBackY = 46;
        private const int BeastTailFromX = 96;
        private const int BeastTailToX = 118;
        private const int BeastPathZ = 97;
        private static readonly RectInt BeastOutcrop = new RectInt(139, 90, 8, 6);
        private const int BeastOutcropTop = 38;

        // The arch: spans z 48..192 along x 168..182, legs z 48..62 and 178..192, flat top, round underside.
        private const int ArchX0 = 168;
        private const int ArchX1 = 182;
        private const int ArchZ0 = 48;
        private const int ArchZ1 = 192;
        private const int ArchLegDepth = 15;
        private const int ArchTopY = 116;
        private const float ArchUnderCentreY = 46f;
        private const float ArchUnderRadius = 60f;
        private const float ArchMidZ = 120f;
        private const int StreetX0 = 172;
        private const int StreetX1 = 178;
        private const int StreetMidX = 175;

        // The south leg's west face: ledges and switchback stairs on x 165..167, chains hanging in column x 164.
        private const int LedgeX0 = 165;
        private const int LedgeX1 = 167;
        private const int ChainX = 164;
        private const int LedgeStep = 11;

        // Shafts through the arch's top, and the hanging houses under it (x 171..179).
        private static readonly RectInt DropShaft = new RectInt(174, 108, 3, 3);
        private static readonly RectInt ClimbShaft = new RectInt(174, 142, 3, 3);
        private static readonly (int z0, int z1, int roof)[] HangingHouses =
        {
            (104, 113, 100), (116, 123, 95), (126, 133, 90), (136, 141, 85)
        };
        private const int HangingX0 = 171;
        private const int HangingX1 = 179;

        // The summit tower at the street's north end.
        private const int TowerCoreZ0 = 177;
        private const int TowerCoreZ1 = 183;
        private const int TowerPlatformY = 147;

        private readonly List<(Vector2 a, Vector2 b)> _archwayPaths = new List<(Vector2, Vector2)>();

        private IEnumerable<object> GenerateGiantArchway()
        {
            _archwayPaths.Add((new Vector2(84f, 62.5f), new Vector2(96.5f, 63.5f)));
            _archwayPaths.Add((new Vector2(96.5f, 63.5f), new Vector2(96.5f, 100.5f)));
            _archwayPaths.Add((new Vector2(147f, 93.5f), new Vector2(156.5f, 93.5f)));
            _archwayPaths.Add((new Vector2(156.5f, 93.5f), new Vector2(164.5f, 49.5f)));

            ArchwayBridge();
            DropPillarAndSpur();
            yield return null;
            foreach (object step in ArchwayValley())
            {
                yield return step;
            }
            ArchwayRiver();
            yield return null;
            foreach (object step in StoneBeast())
            {
                yield return step;
            }
            foreach (object step in BuildArch())
            {
                yield return step;
            }
            LegLedges();
            yield return null;
            foreach (object step in ArchTown())
            {
                yield return step;
            }
            ShaftsAndHangingHouses();
            yield return null;
            SummitTower();
            yield return null;
            foreach (object step in ArchwayForest())
            {
                yield return step;
            }
            DescribeGiantArchway();
            foreach (object step in _v.RebuildEmittersAndHeightSteps())
            {
                yield return step;
            }
        }

        // ------------------------------------------------------------------ shape of the land

        private static bool InArchwayValley(int x, int z)
        {
            float dx = (x + 0.5f - ArchwayValleyCentre.x) / ArchwayValleyRadiusX;
            float dz = (z + 0.5f - ArchwayValleyCentre.y) / ArchwayValleyRadiusZ;
            float angle = Mathf.Atan2(dz, dx);
            float wobble = Noise.Perlin2(Mathf.Cos(angle) * 2f + 7f, Mathf.Sin(angle) * 2f + 3f, 1401) * 0.05f;
            return dx * dx + dz * dz <= (1f + wobble) * (1f + wobble);
        }

        /// <summary>How far in from the valley's rim a column lies, 0 at the rim and 1 in the middle.</summary>
        private static float ArchwayValleyInside(int x, int z)
        {
            float dx = (x + 0.5f - ArchwayValleyCentre.x) / ArchwayValleyRadiusX;
            float dz = (z + 0.5f - ArchwayValleyCentre.y) / ArchwayValleyRadiusZ;
            return Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dz * dz));
        }

        private static bool InArchFootprint(int x, int z, int margin)
        {
            return x >= ArchX0 - margin && x <= ArchX1 + margin && z >= ArchZ0 - margin && z <= ArchZ1 + margin;
        }

        /// <summary>The valley's grass height: rolling hills, flat along the paths, the river, the beast and the arch's feet.</summary>
        private float ArchwayGround(int x, int z)
        {
            Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
            float flat = float.MaxValue;
            foreach (var (a, b) in _archwayPaths)
            {
                flat = Mathf.Min(flat, SegmentDistance(p, a, b) - 3f);
            }
            flat = Mathf.Min(flat, Mathf.Abs(p.x - (RiverX0 + RiverX1) * 0.5f) - 8f);
            flat = Mathf.Min(flat, Mathf.Max(Mathf.Max(90f - p.x, p.x - 162f), Mathf.Max(84f - p.y, p.y - 116f)));
            flat = Mathf.Min(flat, Mathf.Max(Mathf.Max(ArchX0 - 8f - p.x, p.x - ArchX1 - 8f), Mathf.Max(ArchZ0 - 8f - p.y, p.y - ArchZ1 - 8f)));
            flat = Mathf.Min(flat, Mathf.Max(Mathf.Max(ValleySpur.xMin - p.x, p.x - ValleySpur.xMax - 4f), Mathf.Max(ValleySpur.yMin - 4f - p.y, p.y - ValleySpur.yMax - 4f)));
            float hills = Mathf.Max(0f, Noise.Perlin2(x * 0.035f, z * 0.035f, 1402) + 0.15f) * 6f + Noise.Perlin2(x * 0.12f, z * 0.12f, 1403) * 0.7f;
            return ArchwayGroundY + hills * Mathf.Clamp01(flat / 10f);
        }

        private int ArchwayGroundAt(int x, int z)
        {
            return Mathf.RoundToInt(ArchwayGround(x, z));
        }

        private Vector3 ArchwayFeet(float x, float z)
        {
            return new Vector3(x, ArchwayGroundAt(Mathf.FloorToInt(x), Mathf.FloorToInt(z)) + 1.02f, z);
        }

        // ------------------------------------------------------------------ from level 3's tree

        /// <summary>A plank bridge with timber rails from the tree deck's east rim, east over level 3's plateau.</summary>
        private void ArchwayBridge()
        {
            for (int x = ArchwayBridgeFromX; x <= ArchwayBridgeToX; x++)
            {
                for (int z = ArchwayBridgeZ; z <= ArchwayBridgeZ + 1; z++)
                {
                    Put(x, ArchwayDeckY, z, BlockType.Planks);
                    Put(x, ArchwayDeckY - 1, z, BlockType.Timber);
                }
                bool post = (x - ArchwayBridgeFromX) % 4 == 0;
                foreach (int z in new[] { ArchwayBridgeZ - 1, ArchwayBridgeZ + 2 })
                {
                    Put(x, ArchwayDeckY, z, BlockType.Timber);
                    Put(x, ArchwayDeckY + 1, z, BlockType.Timber);
                    if (post)
                    {
                        Put(x, ArchwayDeckY + 2, z, BlockType.Lantern);
                    }
                }
            }
            for (int px = 46; px <= 62; px += 16)
            {
                for (int y = ArchwayDeckY - 2; y >= ArchwayDeckY - 16; y--)
                {
                    Put(px, y, ArchwayBridgeZ, BlockType.ArchRock);
                    Put(px, y, ArchwayBridgeZ + 1, BlockType.ArchRock);
                }
            }
        }

        /// <summary>A red rock pillar to drop onto from the bridge, and a spur of the valley to drop onto from it.</summary>
        private void DropPillarAndSpur()
        {
            RockColumn(DropPillar, DropPillarTop, 22);
            RockColumn(ValleySpur, ArchwayGroundY, 18);
        }

        /// <summary>A block of rock with a grass top, tapering to a point underneath.</summary>
        private void RockColumn(RectInt area, int top, int depth)
        {
            Vector2 c = area.center;
            float radius = Mathf.Max(area.width, area.height) * 0.5f;
            for (int x = area.xMin - 1; x <= area.xMax; x++)
            {
                for (int z = area.yMin - 1; z <= area.yMax; z++)
                {
                    bool inside = area.Contains(new Vector2Int(x, z));
                    float d = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), c) / (radius + 0.8f);
                    if (!inside && d > 0.95f)
                    {
                        continue;
                    }
                    int bottom = top - Mathf.RoundToInt(depth * (1f - d * 0.85f) + Noise.Hash01(x, 0, z, 1411) * 3f);
                    int columnTop = inside ? top : top - 1 - (int)(Noise.Hash01(x, 1, z, 1411) * 3f);
                    for (int y = bottom; y <= columnTop; y++)
                    {
                        Put(x, y, z, y == columnTop ? (inside ? BlockType.Grass : BlockType.MossStone) : (y > columnTop - 2 ? BlockType.Dirt : BlockType.ArchRock));
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
        }

        /// <summary>The valley: grass over a little soil, then red rock in beds, tapering to a rough point below.</summary>
        private IEnumerable<object> ArchwayValley()
        {
            for (int x = 70; x < _v.SizeX - 1; x++)
            {
                if ((x & 1) == 1)
                {
                    yield return null;
                }
                for (int z = 1; z < _v.SizeZ - 1; z++)
                {
                    if (!InArchwayValley(x, z))
                    {
                        continue;
                    }
                    float inside = ArchwayValleyInside(x, z);
                    int top = ArchwayGroundAt(x, z);
                    int depth = 3 + Mathf.RoundToInt(26f * Mathf.Pow(inside, 0.5f) + Noise.Perlin2(x * 0.15f, z * 0.15f, 1412) * 3f);
                    int bottom = Mathf.Max(2, top - depth);
                    for (int y = bottom; y <= top; y++)
                    {
                        BlockType b;
                        if (y == top)
                        {
                            b = BlockType.Grass;
                        }
                        else if (y >= top - 2)
                        {
                            b = BlockType.Dirt;
                        }
                        else
                        {
                            b = (y + (int)(Noise.Perlin2(x * 0.08f, z * 0.08f, 1413) * 3f)) % 9 == 0 ? BlockType.StrataOchre : BlockType.ArchRock;
                        }
                        Put(x, y, z, b);
                    }
                }
            }
        }

        /// <summary>The river: two blocks of water in a stony bed, from a spring pool to a pool at the far end.</summary>
        private void ArchwayRiver()
        {
            for (int z = RiverFromZ; z <= RiverToZ; z++)
            {
                float meander = Mathf.Sin(z * 0.06f) * 1.2f;
                for (int x = RiverX0 - 2; x <= RiverX1 + 2; x++)
                {
                    float edge = Mathf.Abs(x + 0.5f - ((RiverX0 + RiverX1 + 1) * 0.5f + meander));
                    float half = (RiverX1 - RiverX0 + 1) * 0.5f;
                    if (z <= RiverFromZ + 4 || z >= RiverToZ - 4)
                    {
                        half += 2f;
                    }
                    if (edge > half + 1f)
                    {
                        continue;
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                    for (int y = ArchwayGroundY + 1; y <= ArchwayGroundY + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    if (edge > half)
                    {
                        Put(x, ArchwayGroundY, z, BlockType.Sand);
                        continue;
                    }
                    Put(x, ArchwayGroundY, z, BlockType.Air);
                    Put(x, ArchwayGroundY - 1, z, BlockType.Water);
                    Put(x, ArchwayGroundY - 2, z, BlockType.Water);
                    Put(x, ArchwayGroundY - 3, z, Noise.Hash01(x, 2, z, 1421) < 0.5f ? BlockType.Sand : BlockType.Stone);
                }
            }
        }

        // ------------------------------------------------------------------ the stone beast

        private static bool InBeastBody(int x, int y, int z)
        {
            Vector3 d = new Vector3(x + 0.5f - BeastCentre.x, y + 0.5f - BeastCentre.y, z + 0.5f - BeastCentre.z);
            float e = (d.x / BeastRadii.x) * (d.x / BeastRadii.x) + (d.y / BeastRadii.y) * (d.y / BeastRadii.y) + (d.z / BeastRadii.z) * (d.z / BeastRadii.z);
            return e <= 1f && y <= BeastBackY;
        }

        private void StoneSphere(Vector3 centre, float radius, BlockType block)
        {
            int r = Mathf.CeilToInt(radius);
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (dx * dx + dy * dy + dz * dz <= radius * radius)
                        {
                            Put(Mathf.FloorToInt(centre.x) + dx, Mathf.FloorToInt(centre.y) + dy, Mathf.FloorToInt(centre.z) + dz, block);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// A giant long-necked beast of mossy stone standing in the river: four legs, a body with a flat back and a cloth
        /// tent on it, a tail that ramps down to the west bank, a neck rising east to its head, and a rock outcrop below
        /// its flank on the east bank.
        /// </summary>
        private IEnumerable<object> StoneBeast()
        {
            int x0 = Mathf.FloorToInt(BeastCentre.x - BeastRadii.x);
            int x1 = Mathf.CeilToInt(BeastCentre.x + BeastRadii.x);
            for (int x = x0; x <= x1; x++)
            {
                for (int z = Mathf.FloorToInt(BeastCentre.z - BeastRadii.z); z <= Mathf.CeilToInt(BeastCentre.z + BeastRadii.z); z++)
                {
                    for (int y = Mathf.FloorToInt(BeastCentre.y - BeastRadii.y); y <= BeastBackY; y++)
                    {
                        if (InBeastBody(x, y, z))
                        {
                            float pick = Noise.Hash01(x, y, z, 1431);
                            Put(x, y, z, y == BeastBackY ? (pick < 0.6f ? BlockType.MossStone : BlockType.Grass) : (pick < 0.3f ? BlockType.MossStone : BlockType.Stone));
                        }
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            yield return null;
            // Legs, from the river bed up into the body.
            foreach (var (lx, lz) in new[] { (118, 95), (118, 105), (138, 95), (138, 105) })
            {
                for (int y = ArchwayGroundY - 3; y < (int)BeastCentre.y; y++)
                {
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        for (int dz = -2; dz <= 2; dz++)
                        {
                            if (dx * dx + dz * dz <= 5)
                            {
                                Put(lx + dx, y, lz + dz, y < ArchwayGroundY + 1 ? BlockType.MossStone : BlockType.Stone);
                            }
                        }
                    }
                }
            }
            // The tail: a ramp three wide from the west bank up to the back, ridged with moss.
            for (int x = BeastTailFromX; x <= BeastTailToX; x++)
            {
                int top = ArchwayGroundY + Mathf.RoundToInt((x - BeastTailFromX) * (BeastBackY - ArchwayGroundY) / (float)(BeastTailToX - BeastTailFromX));
                int thickness = 2 + (x - BeastTailFromX) / 5;
                for (int z = 99; z <= 101; z++)
                {
                    for (int y = top - thickness; y <= top; y++)
                    {
                        Put(x, y, z, y == top ? BlockType.MossStone : BlockType.Stone);
                    }
                    for (int y = top + 1; y <= top + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            yield return null;
            // The neck, rising east, and the head with dark eyes.
            Vector3 neckFrom = new Vector3(BeastCentre.x + BeastRadii.x - 2f, BeastCentre.y + 3f, BeastCentre.z);
            Vector3 head = new Vector3(BeastCentre.x + 30f, BeastCentre.y + 20f, BeastCentre.z);
            for (int i = 0; i <= 14; i++)
            {
                float t = i / 14f;
                Vector3 p = Vector3.Lerp(neckFrom, head, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 3f;
                StoneSphere(p, 3.2f - t * 0.6f, BlockType.Stone);
            }
            StoneSphere(head, 4.2f, BlockType.MossStone);
            StoneSphere(head + new Vector3(4f, -1f, 0f), 2.6f, BlockType.Stone);
            Put((int)head.x + 1, (int)head.y + 1, (int)head.z - 4, BlockType.Basalt);
            Put((int)head.x + 1, (int)head.y + 1, (int)head.z + 4, BlockType.Basalt);
            yield return null;
            // A cloth tent on its back, red and green stripes, north of the path along the back.
            for (int k = 0; k <= 2; k++)
            {
                for (int x = 126; x <= 131; x++)
                {
                    for (int z = 99 + k; z <= 103 - k; z++)
                    {
                        bool shell = z == 99 + k || z == 103 - k;
                        if (shell)
                        {
                            Put(x, BeastBackY + 1 + k, z, (x + k) % 2 == 0 ? BlockType.RedCloth : BlockType.GreenCloth);
                        }
                    }
                }
            }
            Put(125, BeastBackY + 1, 101, BlockType.Lantern);
            Put(132, BeastBackY + 1, 101, BlockType.Lantern);
            // The outcrop on the east bank below the beast's flank, with steps down east to the valley floor.
            for (int x = BeastOutcrop.xMin; x < BeastOutcrop.xMax; x++)
            {
                for (int z = BeastOutcrop.yMin; z < BeastOutcrop.yMax; z++)
                {
                    for (int y = ArchwayGroundY - 4; y <= BeastOutcropTop; y++)
                    {
                        Put(x, y, z, y == BeastOutcropTop ? BlockType.MossStone : BlockType.ArchRock);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            for (int i = 1; i <= BeastOutcropTop - ArchwayGroundY; i++)
            {
                int x = BeastOutcrop.xMax - 1 + i;
                int top = BeastOutcropTop - i;
                for (int z = 92; z <= 95; z++)
                {
                    for (int y = ArchwayGroundY - 2; y <= top; y++)
                    {
                        Put(x, y, z, y == top ? BlockType.CarvedStone : BlockType.ArchRock);
                    }
                    for (int y = top + 1; y <= top + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
        }

        // ------------------------------------------------------------------ the arch

        /// <summary>The arch's underside height at a point along it, or below the world for its legs.</summary>
        private static float ArchUnderside(int z)
        {
            if (z <= ArchZ0 + ArchLegDepth - 1 || z >= ArchZ1 - ArchLegDepth + 1)
            {
                return float.MinValue;
            }
            float d = z + 0.5f - ArchMidZ;
            return ArchUnderCentreY + Mathf.Sqrt(Mathf.Max(0f, ArchUnderRadius * ArchUnderRadius - d * d));
        }

        /// <summary>
        /// The arch: red rock in beds, legs rooted deep in the valley, a round underside, a flat top with a carved
        /// cornice and moss along its edges.
        /// </summary>
        private IEnumerable<object> BuildArch()
        {
            for (int z = ArchZ0; z <= ArchZ1; z++)
            {
                float under = ArchUnderside(z);
                int bottom = under == float.MinValue ? ArchwayGroundY - 16 : Mathf.CeilToInt(under - 0.5f);
                for (int x = ArchX0; x <= ArchX1; x++)
                {
                    bool face = x == ArchX0 || x == ArchX1;
                    int rough = face && Noise.Hash01(x, 0, z, 1441) < 0.25f ? 1 : 0;
                    for (int y = bottom; y <= ArchTopY; y++)
                    {
                        if (face && rough == 1 && y < ArchTopY - 3 && Noise.Hash01(x, y / 3, z, 1442) < 0.5f)
                        {
                            continue;
                        }
                        BlockType b = BlockType.ArchRock;
                        if (y >= ArchTopY - 1 && face)
                        {
                            b = BlockType.CarvedStone;
                        }
                        else if (y == ArchTopY)
                        {
                            b = BlockType.MossStone;
                        }
                        else if (y < ArchTopY - 1 && y == bottom && under != float.MinValue)
                        {
                            b = BlockType.CarvedStone;
                        }
                        else if ((y + (int)(Noise.Perlin2(x * 0.1f, z * 0.1f, 1443) * 3f)) % 11 == 0)
                        {
                            b = BlockType.StrataOchre;
                        }
                        Put(x, y, z, b);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
                if ((z & 3) == 0)
                {
                    yield return null;
                }
            }
            // The street along the top.
            for (int z = ArchZ0 + 2; z <= ArchZ1 - 2; z++)
            {
                for (int x = StreetX0; x <= StreetX1; x++)
                {
                    Put(x, ArchTopY, z, (x == StreetX0 || x == StreetX1) ? BlockType.Stone : BlockType.CarvedStone);
                }
            }
        }

        // ------------------------------------------------------------------ the south leg's climb

        private int LedgeA => ArchwayGroundY + 12;
        private int LedgeB => LedgeA + 10;
        private int LedgeC => LedgeB + LedgeStep;
        private int LedgeD => LedgeC + LedgeStep;
        private int LedgeE => LedgeD + LedgeStep;
        private int LedgeF => LedgeE + LedgeStep;

        private void LedgeCell(int x, int y, int z)
        {
            Put(x, y, z, BlockType.CarvedStone);
            for (int k = 1; k <= 3; k++)
            {
                Put(x, y + k, z, BlockType.Air);
            }
            if (x == LedgeX1)
            {
                Put(x, y - 1, z, BlockType.ArchRock);
            }
        }

        private void ChainColumn(int x, int z, int fromY, int toY)
        {
            for (int y = fromY; y <= toY; y++)
            {
                Put(x, y, z, BlockType.Chain);
            }
        }

        /// <summary>
        /// Carved ledges and switchback stairs up the south leg's west face, three wide, with a chain between each
        /// stair and the next ledge up: a chain from the ground to ledge A, a stair north to B, a chain to C, a stair
        /// south to D, a chain to E, a stair north to F, and a last long chain to a balcony on the arch's top.
        /// </summary>
        private void LegLedges()
        {
            int top = ArchTopY;
            // A: a landing over the ground at the leg's south end; the chain to it hangs from the ground.
            for (int z = 49; z <= 51; z++)
            {
                for (int x = LedgeX0; x <= LedgeX1; x++)
                {
                    LedgeCell(x, LedgeA, z);
                }
            }
            ChainColumn(ChainX, 49, ArchwayGroundAt(ChainX, 49) + 1, LedgeA);
            // S1 north from A to B.
            for (int z = 52; z <= 62; z++)
            {
                int y = Mathf.Min(LedgeA + 1 + (z - 52), LedgeB);
                for (int x = LedgeX0; x <= LedgeX1; x++)
                {
                    LedgeCell(x, y, z);
                }
            }
            LedgeCell(ChainX, LedgeB, 62);
            ChainColumn(ChainX, 62, LedgeB + 1, LedgeC);
            // C, then S2 south to D.
            for (int z = 60; z <= 62; z++)
            {
                for (int x = LedgeX0; x <= LedgeX1; x++)
                {
                    LedgeCell(x, LedgeC, z);
                }
            }
            for (int z = 59; z >= 48; z--)
            {
                int y = Mathf.Min(LedgeC + (60 - z), LedgeD);
                for (int x = LedgeX0; x <= LedgeX1; x++)
                {
                    LedgeCell(x, y, z);
                }
            }
            LedgeCell(ChainX, LedgeD, 48);
            ChainColumn(ChainX, 48, LedgeD + 1, LedgeE);
            // E, then S3 north to F.
            for (int z = 48; z <= 50; z++)
            {
                for (int x = LedgeX0; x <= LedgeX1; x++)
                {
                    LedgeCell(x, LedgeE, z);
                }
            }
            for (int z = 51; z <= 62; z++)
            {
                int y = Mathf.Min(LedgeE + 1 + (z - 51), LedgeF);
                for (int x = LedgeX0; x <= LedgeX1; x++)
                {
                    LedgeCell(x, y, z);
                }
            }
            LedgeCell(ChainX, LedgeF, 62);
            ChainColumn(ChainX, 62, LedgeF + 1, top);
            // The balcony at the top, part of the arch's top surface.
            for (int z = 56; z <= 62; z++)
            {
                for (int x = LedgeX0; x <= LedgeX1; x++)
                {
                    Put(x, top, z, BlockType.CarvedStone);
                    Put(x, top - 1, z, BlockType.ArchRock);
                    for (int k = 1; k <= 3; k++)
                    {
                        Put(x, top + k, z, BlockType.Air);
                    }
                }
            }
            for (int z = 56; z <= 60; z++)
            {
                Put(LedgeX0, top + 1, z, (z & 1) == 0 ? BlockType.CarvedStone : BlockType.Air);
            }
            PutLanternPost(LedgeX0, top + 1, 55, 2, BlockType.CarvedStone);
        }

        // ------------------------------------------------------------------ the town on top

        private static readonly int[] ArchTownLots = { 66, 75, 84, 93, 118, 127, 152, 161 };

        /// <summary>Small houses with teal tiled roofs along both sides of the street, and lanterns along it.</summary>
        private IEnumerable<object> ArchTown()
        {
            BlockType[] walls = { BlockType.WhiteTrim, BlockType.PaleBrick, BlockType.CarvedStone, BlockType.Timber };
            var style = new CottageStyle
            {
                Ground = (x, z) => ArchTopY,
                Footing = BlockType.CarvedStone,
                Post = BlockType.SpruceLog,
                Trim = BlockType.CarvedStone,
                Floor = ArchTopY
            };
            int index = 0;
            foreach (int z0 in ArchTownLots)
            {
                var west = new RectInt(ArchX0, z0, StreetX0 - ArchX0, 7);
                var east = new RectInt(StreetX1 + 1, z0, ArchX1 - StreetX1, 7);
                BuildCottage(west, walls[index % walls.Length], BlockType.TealTile, index % 2 == 0, index, style);
                BuildCottage(east, walls[(index + 2) % walls.Length], BlockType.TealTile, index % 2 == 1, index + 1, style);
                index += 2;
                yield return null;
            }
            for (int z = 54; z <= 172; z += 8)
            {
                if ((z >= DropShaft.yMin - 3 && z < DropShaft.yMax + 3) || (z >= ClimbShaft.yMin - 3 && z < ClimbShaft.yMax + 3))
                {
                    continue;
                }
                foreach (int x in new[] { StreetX0, StreetX1 })
                {
                    if (_v.Get(x, ArchTopY + 1, z) == BlockType.Air)
                    {
                        PutLanternPost(x, ArchTopY + 1, z, 2, BlockType.Timber);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ under the arch

        /// <summary>
        /// A shaft down through the top onto the first hanging house, the houses hanging under the arch on chains,
        /// each lower than the last, and a second shaft above the last house's balcony with a chain back up.
        /// </summary>
        private void ShaftsAndHangingHouses()
        {
            foreach (RectInt shaft in new[] { DropShaft, ClimbShaft })
            {
                for (int x = shaft.xMin; x < shaft.xMax; x++)
                {
                    for (int z = shaft.yMin; z < shaft.yMax; z++)
                    {
                        for (int y = Mathf.FloorToInt(ArchUnderside(z)) - 1; y <= ArchTopY + 3; y++)
                        {
                            Put(x, y, z, BlockType.Air);
                        }
                    }
                }
                // A low rail round the opening, left open on the side the route comes from or goes to.
                bool openSouth = shaft.Equals(DropShaft);
                for (int x = shaft.xMin - 1; x <= shaft.xMax; x++)
                {
                    for (int z = shaft.yMin - 1; z <= shaft.yMax; z++)
                    {
                        bool ring = x == shaft.xMin - 1 || x == shaft.xMax || z == shaft.yMin - 1 || z == shaft.yMax;
                        if (!ring)
                        {
                            continue;
                        }
                        bool open = openSouth ? z == shaft.yMin - 1 && x >= shaft.xMin && x < shaft.xMax : z == shaft.yMax && x >= shaft.xMin && x < shaft.xMax;
                        if (!open)
                        {
                            Put(x, ArchTopY + 1, z, BlockType.CarvedStone);
                        }
                    }
                }
            }

            BlockType[] walls = { BlockType.WhiteTrim, BlockType.Timber, BlockType.PaleBrick, BlockType.Timber };
            for (int i = 0; i < HangingHouses.Length; i++)
            {
                var (z0, z1, roof) = HangingHouses[i];
                int floor = roof - 6;
                for (int x = HangingX0; x <= HangingX1; x++)
                {
                    for (int z = z0; z <= z1; z++)
                    {
                        bool edgeX = x == HangingX0 || x == HangingX1;
                        bool edgeZ = z == z0 || z == z1;
                        Put(x, floor, z, BlockType.Planks);
                        Put(x, roof, z, BlockType.TealTile);
                        for (int y = floor + 1; y < roof; y++)
                        {
                            BlockType b = BlockType.Air;
                            if (edgeX && edgeZ)
                            {
                                b = BlockType.SpruceLog;
                            }
                            else if (edgeX || edgeZ)
                            {
                                bool window = y == floor + 3 && ((edgeX && (z - z0) % 3 == 1) || (edgeZ && (x - HangingX0) % 3 == 1));
                                b = window ? BlockType.Window : walls[i % walls.Length];
                            }
                            Put(x, y, z, b);
                        }
                        for (int y = roof + 1; y <= roof + 3; y++)
                        {
                            Put(x, y, z, BlockType.Air);
                        }
                    }
                }
                // A rim of carved stone under the floor, and a lantern hanging below.
                Put(StreetMidX, floor - 1, (z0 + z1) / 2, BlockType.Chain);
                Put(StreetMidX, floor - 2, (z0 + z1) / 2, BlockType.Lantern);
                // Chains from the roof's corners up to the arch.
                foreach (int x in new[] { HangingX0, HangingX1 })
                {
                    foreach (int z in new[] { z0, z1 })
                    {
                        int up = Mathf.FloorToInt(ArchUnderside(z));
                        ChainColumn(x, z, roof + 1, up);
                    }
                }
            }
            // The last house's balcony, under the climbing shaft, with the chain up through it to the street.
            var (lastZ0, lastZ1, lastRoof) = HangingHouses[HangingHouses.Length - 1];
            for (int x = StreetMidX - 2; x <= StreetMidX + 2; x++)
            {
                for (int z = lastZ1 + 1; z <= ClimbShaft.yMax - 1; z++)
                {
                    Put(x, lastRoof, z, BlockType.Planks);
                    Put(x, lastRoof - 1, z, BlockType.Timber);
                    bool rail = x == StreetMidX - 2 || x == StreetMidX + 2 || z == ClimbShaft.yMax - 1 && x != StreetMidX;
                    if (rail)
                    {
                        Put(x, lastRoof + 1, z, BlockType.Timber);
                    }
                }
            }
            // The chain hangs by the shaft's north side, so at the top the street is a step away.
            ChainColumn(StreetMidX, ClimbShaft.yMax - 1, lastRoof + 1, ArchTopY);
        }

        // ------------------------------------------------------------------ the summit tower

        /// <summary>
        /// The summit tower at the street's north end: carved stone with arrow-slit windows and red rock bands, a
        /// crenellated platform on top with the beacon's dais, and a chain up its south face from the street.
        /// </summary>
        private void SummitTower()
        {
            int x0 = StreetX0;
            int x1 = StreetX1;
            for (int x = x0; x <= x1; x++)
            {
                for (int z = TowerCoreZ0; z <= TowerCoreZ1; z++)
                {
                    bool edge = x == x0 || x == x1 || z == TowerCoreZ0 || z == TowerCoreZ1;
                    for (int y = ArchTopY + 1; y < TowerPlatformY; y++)
                    {
                        BlockType b = edge ? BlockType.CarvedStone : BlockType.Air;
                        if (edge && (y - ArchTopY) % 8 == 0)
                        {
                            b = BlockType.ArchRock;
                        }
                        else if (edge && (y - ArchTopY) % 8 == 4 && (x == StreetMidX || z == (TowerCoreZ0 + TowerCoreZ1) / 2) && !(z == TowerCoreZ0 && x == StreetMidX))
                        {
                            b = BlockType.Window;
                        }
                        Put(x, y, z, b);
                    }
                }
            }
            for (int x = x0 - 1; x <= x1 + 1; x++)
            {
                for (int z = TowerCoreZ0; z <= TowerCoreZ1 + 2; z++)
                {
                    Put(x, TowerPlatformY, z, BlockType.CarvedStone);
                    Put(x, TowerPlatformY - 1, z, BlockType.ArchRock);
                    for (int k = 1; k <= 4; k++)
                    {
                        Put(x, TowerPlatformY + k, z, BlockType.Air);
                    }
                    bool rim = x == x0 - 1 || x == x1 + 1 || z == TowerCoreZ1 + 2;
                    if (rim && ((x + z) & 1) == 0)
                    {
                        Put(x, TowerPlatformY + 1, z, BlockType.CarvedStone);
                    }
                }
            }
            int cz = (TowerCoreZ0 + TowerCoreZ1 + 2) / 2 + 1;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    Put(StreetMidX + dx, TowerPlatformY + 1, cz + dz, dx == 0 && dz == 0 ? BlockType.GildedBrick : BlockType.PaleBrick);
                }
            }
            _layout.Beacon = new Vector3(StreetMidX + 0.5f, TowerPlatformY + 2, cz + 0.5f);
            ChainColumn(StreetMidX, TowerCoreZ0 - 1, ArchTopY + 1, TowerPlatformY);
            Put(x0 - 1, TowerPlatformY + 2, TowerCoreZ1 + 2, BlockType.Lantern);
            Put(x1 + 1, TowerPlatformY + 2, TowerCoreZ1 + 2, BlockType.Lantern);
        }

        // ------------------------------------------------------------------ the forest

        private IEnumerable<object> ArchwayForest()
        {
            const int cell = 9;
            for (int gx = 76; gx < _v.SizeX; gx += cell)
            {
                yield return null;
                for (int gz = 0; gz < _v.SizeZ; gz += cell)
                {
                    if (Noise.Hash01(gx, 0, gz, 1451) > 0.75f)
                    {
                        continue;
                    }
                    int x = gx + (int)(Noise.Hash01(gx, 1, gz, 1451) * (cell - 2)) + 1;
                    int z = gz + (int)(Noise.Hash01(gx, 2, gz, 1451) * (cell - 2)) + 1;
                    Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
                    if (!InArchwayValley(x, z) || ArchwayValleyInside(x, z) < 0.08f || _blossomKeepClear.Contains(ColumnKey(x, z)))
                    {
                        continue;
                    }
                    bool nearPath = false;
                    foreach (var (a, b) in _archwayPaths)
                    {
                        nearPath |= SegmentDistance(p, a, b) < 6f;
                    }
                    if (nearPath || Mathf.Abs(p.x - (RiverX0 + RiverX1) * 0.5f) < 9f || InArchFootprint(x, z, 7))
                    {
                        continue;
                    }
                    if (p.x > 88f && p.x < 164f && p.y > 82f && p.y < 118f)
                    {
                        continue;
                    }
                    int ground = ArchwayGroundAt(x, z);
                    int height = 6 + (int)(Noise.Hash01(x, 3, z, 1451) * 5f);
                    GrowTree(x, ground + 1, z, height, 3.2f + height * 0.2f);
                }
            }
        }

        // ------------------------------------------------------------------ layout: route, names, whale, views

        private void DescribeGiantArchway()
        {
            Vector3 beacon = _layout.Beacon;
            _layout.Spawn = _def.start;
            _layout.SpawnYaw = 90f;
            _layout.Finish = _def.finish;
            _layout.FinishYaw = 200f;

            var r = _layout.Route;
            float deck = ArchwayDeckY + 1.02f;
            r.Add(new RouteWaypoint(_def.start, false, "start"));
            // Level 3's tree deck is round, about 5 blocks across from its middle at (31.5, 62.5).
            r.Add(new RouteWaypoint(new Vector3(28.5f, deck, 63.5f), false, "tree deck"));
            r.Add(new RouteWaypoint(new Vector3(35.5f, deck, 63.0f), false, "tree deck"));
            r.Add(new RouteWaypoint(new Vector3(36.5f, deck, 63.0f), false, "east bridge"));
            r.Add(new RouteWaypoint(new Vector3(ArchwayBridgeToX - 0.5f, deck, 63.0f), false, "east bridge"));
            r.Add(new RouteWaypoint(new Vector3(DropPillar.center.x, DropPillarTop + 1.02f, 63.0f), false, "rock pillar") { Drop = true });
            r.Add(new RouteWaypoint(new Vector3(85.5f, ArchwayGroundY + 1.02f, 63.0f), false, "valley spur") { Drop = true });
            r.Add(new RouteWaypoint(ArchwayFeet(96.5f, 63.5f), false, "valley path"));
            r.Add(new RouteWaypoint(ArchwayFeet(BeastTailFromX - 1.5f, 100.5f), false, "beast's tail"));
            r.Add(new RouteWaypoint(new Vector3(BeastTailToX + 1.5f, BeastBackY + 1.02f, 100.5f), false, "beast's back"));
            r.Add(new RouteWaypoint(new Vector3(122.5f, BeastBackY + 1.02f, BeastPathZ + 0.5f), false, "beast's back"));
            r.Add(new RouteWaypoint(new Vector3(136.5f, BeastBackY + 1.02f, BeastPathZ + 0.5f), false, "beast's back"));
            r.Add(new RouteWaypoint(new Vector3(142.5f, BeastOutcropTop + 1.02f, 93.5f), false, "east bank rock") { Drop = true });
            r.Add(new RouteWaypoint(ArchwayFeet(156.5f, 93.5f), false, "east bank"));
            r.Add(new RouteWaypoint(ArchwayFeet(ChainX + 0.5f, 49.5f), false, "foot of the arch"));
            r.Add(new RouteWaypoint(new Vector3(166.5f, LedgeA + 1.02f, 50.5f), false, "first ledge") { Climb = true });
            r.Add(new RouteWaypoint(new Vector3(166.5f, LedgeB + 1.02f, 61.5f), false, "carved stair"));
            r.Add(new RouteWaypoint(new Vector3(ChainX + 0.5f, LedgeB + 1.02f, 62.5f), false, "chain"));
            r.Add(new RouteWaypoint(new Vector3(166.5f, LedgeC + 1.02f, 61.5f), false, "second ledge") { Climb = true });
            r.Add(new RouteWaypoint(new Vector3(166.5f, LedgeD + 1.02f, 48.5f), false, "carved stair"));
            r.Add(new RouteWaypoint(new Vector3(ChainX + 0.5f, LedgeD + 1.02f, 48.5f), false, "chain"));
            r.Add(new RouteWaypoint(new Vector3(166.5f, LedgeE + 1.02f, 49.5f), false, "third ledge") { Climb = true });
            r.Add(new RouteWaypoint(new Vector3(166.5f, LedgeF + 1.02f, 61.5f), false, "carved stair"));
            r.Add(new RouteWaypoint(new Vector3(ChainX + 0.5f, LedgeF + 1.02f, 62.5f), false, "chain"));
            float street = ArchTopY + 1.02f;
            r.Add(new RouteWaypoint(new Vector3(166.5f, street, 60.5f), false, "arch top") { Climb = true });
            r.Add(new RouteWaypoint(new Vector3(StreetMidX + 0.5f, street, 60.5f), false, "street"));
            r.Add(new RouteWaypoint(new Vector3(StreetMidX + 0.5f, street, DropShaft.yMin - 1.5f), false, "shaft"));
            for (int i = 0; i < HangingHouses.Length; i++)
            {
                var (z0, z1, roof) = HangingHouses[i];
                float z = i == 0 ? DropShaft.center.y : (z0 + z1 + 1) * 0.5f;
                r.Add(new RouteWaypoint(new Vector3(StreetMidX + 0.5f, roof + 1.02f, z), false, "hanging house") { Drop = true });
            }
            var last = HangingHouses[HangingHouses.Length - 1];
            r.Add(new RouteWaypoint(new Vector3(StreetMidX + 0.5f, last.roof + 1.02f, ClimbShaft.yMin + 1.5f), false, "balcony"));
            r.Add(new RouteWaypoint(new Vector3(StreetMidX + 0.5f, street, ClimbShaft.yMax + 1.5f), false, "street") { Climb = true });
            r.Add(new RouteWaypoint(new Vector3(StreetMidX + 0.5f, street, TowerCoreZ0 - 0.5f), false, "summit tower"));
            r.Add(new RouteWaypoint(new Vector3(StreetMidX + 0.5f, TowerPlatformY + 1.02f, TowerCoreZ0 + 1.5f), false, "tower top") { Climb = true });
            r.Add(new RouteWaypoint(_def.finish, false, "tower top"));
            r.Add(new RouteWaypoint(beacon + Vector3.down * 0.5f, false, "beacon"));

            int valleyIndex = r.FindIndex(w => w.Label == "valley path");
            int beastIndex = r.FindIndex(w => w.Label == "beast's tail");
            int archIndex = r.FindIndex(w => w.Label == "foot of the arch");
            int hangingIndex = r.FindIndex(w => w.Label == "hanging house");
            int towerIndex = r.FindIndex(w => w.Label == "summit tower");
            _layout.Islands.Add(new IslandSpec { Name = "Valley", Center = ArchwayValleyCentre, Top = ArchwayGroundY, Radius = ArchwayValleyRadiusX, Style = IslandStyle.Meadow, Reachable = true, Checkpoint = r[valleyIndex].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Stone beast", Center = new Vector2(BeastCentre.x, BeastCentre.z), Top = BeastBackY, Radius = BeastRadii.x, Style = IslandStyle.Stone, Reachable = true, Checkpoint = r[beastIndex].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Archway", Center = new Vector2(StreetMidX, ArchMidZ), Top = ArchTopY, Radius = 22f, Style = IslandStyle.Terraced, Reachable = true, Checkpoint = r[archIndex].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Hanging houses", Center = new Vector2(StreetMidX, 122f), Top = HangingHouses[0].roof, Radius = 12f, Style = IslandStyle.Garden, Reachable = true, Checkpoint = r[hangingIndex].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Summit tower", Center = new Vector2(StreetMidX, TowerCoreZ0 + 4f), Top = TowerPlatformY, Radius = 5f, Style = IslandStyle.Summit, Reachable = true, Checkpoint = r[towerIndex].Position });
            _layout.Banners["Stone beast"] = ("The stone beast", "Over its back to the far bank");
            _layout.Banners["Archway"] = ("The giant archway", "Climb the chains up its leg");
            _layout.Banners["Hanging houses"] = ("The hanging houses", "Drop from roof to roof");
            _layout.Banners["Summit tower"] = ("The summit tower", "One last chain to the top");
            _layout.PlaceHints.Add(new PlaceHint { Id = "chain-climb", Island = "Archway", MinHeight = ArchwayGroundY, Text = "Hold jump on a chain or rope to climb it" });

            for (int i = 0; i < 3; i++)
            {
                _layout.CreatureSpawns.Add(ArchwayFeet(96.5f + (i - 1) * 2.5f, 74.5f + i * 3f) + Vector3.up * 0.03f);
            }

            // The whale circles high over the valley and the arch, and dives away to the east.
            _layout.WhaleLoop = new[]
            {
                new Vector3(340f, -60f, 120f),
                new Vector3(270f, 120f, 250f),
                new Vector3(150f, 168f, 262f),
                new Vector3(40f, 172f, 200f),
                new Vector3(10f, 165f, 80f),
                new Vector3(90f, 160f, -30f),
                new Vector3(230f, 150f, -20f),
                new Vector3(340f, -60f, 40f)
            };
            _layout.WhaleTitlePath = new[]
            {
                new Vector3(-20f, 160f, 20f),
                new Vector3(60f, 166f, 28f),
                new Vector3(140f, 170f, 34f),
                new Vector3(230f, 160f, 50f),
                new Vector3(330f, 120f, 70f)
            };
            _layout.WhaleShotPoint = 3;
            _layout.WhaleShotLook = _layout.WhaleLoop[3];

            const float afternoon = 0.1f;
            Vector3 archTop = new Vector3(StreetMidX, ArchTopY + 6f, ArchMidZ);
            AddView("approach", r[4].Position, archTop, afternoon);
            AddView("drops", r[5].Position, ArchwayFeet(110f, 90f), afternoon);
            AddView("beast", ArchwayFeet(104.5f, 76.5f), BeastCentre + Vector3.up * 8f, afternoon);
            // The arch is seen from the beast's back and the rock on the east bank, clear of the trees and far enough
            // back to take it in.
            Vector3 onBeast = new Vector3(120.5f, BeastBackY + 1.02f, BeastPathZ + 0.5f);
            Vector3 onRock = new Vector3(142.5f, BeastOutcropTop + 1.02f, 91.5f);
            AddView("arch", onBeast, new Vector3(ArchX0, ArchTopY - 25f, 112f), afternoon);
            AddView("ledges", onRock, new Vector3(LedgeX0, LedgeC, 55f), afternoon);
            AddView("street", r[archIndex + 11].Position, new Vector3(StreetMidX, TowerPlatformY, TowerCoreZ0), afternoon);
            AddView("hanging", new Vector3(136.5f, BeastBackY + 1.02f, BeastPathZ + 0.5f), new Vector3(StreetMidX, HangingHouses[2].roof - 2f, 124f), afternoon);
            AddView("summit", _def.finish, archTop + new Vector3(-30f, -40f, -40f), afternoon);
            AddView("evening", onBeast, archTop, 0.52f);
            AddView("whale", r[valleyIndex].Position, _layout.WhaleShotLook, afternoon, ViewKind.Whale);
            AddView("tuft", r[valleyIndex].Position, ArchwayFeet(96.5f, 76.5f), afternoon, ViewKind.Tuft);
        }
    }
}
