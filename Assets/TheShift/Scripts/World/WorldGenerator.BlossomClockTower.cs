using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// Level 2, the blossom clock tower (concept: docs/level-plan.md, references in reference/concept/builds and
    /// reference/concept/levels/002/refs). It starts on level 1's summit plaza: an arched bridge and three petal
    /// stones lead east onto a wide floating valley of blossom trees and flower meadows, with a stream that falls off
    /// the valley's edge, a village of painted cottages round a fountain, and a giant blossom tree with a house in its
    /// branches. A plank bridge runs from the tree house to a tall pink clock tower; its outside stair winds up three
    /// sides, a run of ledges is hopped past the west clock face, and a last flight reaches the terrace on top, where
    /// the beacon stands between four slate-capped turrets. The main skill is climbing, with a few short jumps.
    /// All numbers are in the region's own block coordinates; the catalog's start, summit and finish come from them.
    /// </summary>
    public sealed partial class WorldGenerator
    {
        // ------------------------------------------------------------------ layout numbers

        private const int BlossomBridgeFloor = 40;          // level 1's summit plaza floor, in this region
        private const int BlossomEntryZ = 72;               // the bridge and petal stones run east along this row
        private static readonly int[] BlossomStoneCentres = { 49, 56, 63 };
        private const int BlossomLandMinX = 68;             // the valley's west cliff
        private static readonly Vector2 BlossomValleyCentre = new Vector2(128f, 104f);
        private const float BlossomValleyRadius = 64f;
        private static readonly Vector2 BlossomEntryLobe = new Vector2(79f, 73f);
        private const float BlossomEntryLobeRadius = 11f;
        private static readonly Vector2 BlossomRim = new Vector2(70.5f, 72.5f);
        private static readonly Vector2 BlossomLane = new Vector2(84.5f, 78.5f);
        private static readonly Vector2 BlossomGate = new Vector2(98.5f, 86.5f);
        private static readonly Vector2 BlossomSquareCentre = new Vector2(104.5f, 96.5f);
        private static readonly Vector2 BlossomSquareStop = new Vector2(108.5f, 94.5f);
        private const float BlossomSquareRadius = 7f;
        private const int BlossomEntryGround = 44;
        private const int BlossomFlatGround = 46;           // around the great tree and the tower
        private const int BlossomSquareGround = 45;

        // The great tree: a 5x5 trunk, a square spiral stair two cells wide round it, a deck 20 blocks up.
        private const int TreeX = 122;
        private const int TreeZ = 118;
        private const int TreeStairInner = 3;
        private const int TreeStepsPerSide = 5;
        private const int TreeDeckRadius = 7;
        private const int TreeDeck = BlossomFlatGround + 4 * TreeStepsPerSide; // 66

        // The clock tower: walls 11 wide, the stair band two cells wide outside them, 11 steps a side.
        private const int TowerX = 152;
        private const int TowerZ = 130;
        private const int TowerHalf = 5;
        private const int TowerBand = TowerHalf + 1;        // stair band at Chebyshev distance 6 and 7
        private const int TowerStepsPerSide = 2 * TowerHalf + 1;
        private const int TowerCorbelBase = TreeDeck + 3 * TowerStepsPerSide;   // NW corner, 99
        private const int TowerTop = TowerCorbelBase + 3 + 6;                    // the terrace floor, 108
        private const int TowerClockCentre = TowerTop - 9;
        private const float TowerClockRadius = 4.3f;

        private static readonly Vector2 BlossomStreamSpring = new Vector2(0f, 140f);

        private readonly List<(Vector2 a, Vector2 b)> _blossomPaths = new List<(Vector2, Vector2)>();
        private readonly HashSet<int> _blossomKeepClear = new HashSet<int>();
        private readonly List<RectInt> _cottageLots = new List<RectInt>();
        private readonly int[] _streamLevel = new int[512];

        private IEnumerable<object> GenerateBlossomClockTower()
        {
            _blossomPaths.Add((BlossomRim, BlossomLane));
            _blossomPaths.Add((BlossomLane, BlossomGate));
            _blossomPaths.Add((BlossomGate, BlossomSquareStop));
            _blossomPaths.Add((BlossomSquareStop, new Vector2(TreeX + 0.5f - 3.5f, TreeZ + 0.5f - 3.5f)));

            BuildEntryBridge();
            BuildPetalStones();
            yield return null;
            foreach (object step in BuildValley())
            {
                yield return step;
            }
            BuildStream();
            yield return null;
            BuildPaths();
            BuildSquare();
            yield return null;
            foreach (object step in BuildCottages())
            {
                yield return step;
            }
            BuildGreatTree();
            yield return null;
            foreach (object step in GrowGreatCrown())
            {
                yield return step;
            }
            BuildSkyBridge();
            foreach (object step in BuildClockTower())
            {
                yield return step;
            }
            foreach (object step in PlantBlossomTrees())
            {
                yield return step;
            }
            foreach (object step in DecorateBlossomValley())
            {
                yield return step;
            }
            DescribeBlossomClockTower();
            foreach (object step in _v.RebuildEmittersAndHeightSteps())
            {
                yield return step;
            }
        }

        // ------------------------------------------------------------------ shared helpers

        private static int ColumnKey(int x, int z)
        {
            return x * 1024 + z;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        private float DistanceToPaths(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (var (a, b) in _blossomPaths)
            {
                best = Mathf.Min(best, SegmentDistance(p, a, b));
            }
            return best;
        }

        /// <summary>How far inside the valley's outline a column lies: 0 outside, rising to 1 at the centre.</summary>
        private static float ValleyInside(int x, int z)
        {
            if (x < BlossomLandMinX)
            {
                return 0f;
            }
            Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
            Vector2 d = p - BlossomValleyCentre;
            float angle = Mathf.Atan2(d.y, d.x);
            float radius = BlossomValleyRadius + Noise.Perlin2(Mathf.Cos(angle) * 2.2f + 11f, Mathf.Sin(angle) * 2.2f + 7f, 1201) * 8f;
            float main = 1f - d.magnitude / radius;
            float lobe = 1f - Vector2.Distance(p, BlossomEntryLobe) / BlossomEntryLobeRadius;
            return Mathf.Max(0f, Mathf.Max(main, lobe));
        }

        /// <summary>The valley's ground height: gentle hills, flattened where the climb needs level ground.</summary>
        private static int ValleyGround(int x, int z)
        {
            Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
            float h = BlossomFlatGround + Noise.Perlin2(x * 0.035f, z * 0.035f, 1202) * 2.4f + Noise.Perlin2(x * 0.09f, z * 0.09f, 1203) * 0.8f;
            h = Mathf.Lerp(BlossomEntryGround, h, Mathf.InverseLerp(6f, 26f, Vector2.Distance(p, BlossomRim)));
            h = Mathf.Lerp(BlossomSquareGround, h, Mathf.InverseLerp(9f, 16f, Vector2.Distance(p, BlossomSquareCentre)));
            h = Mathf.Lerp(BlossomFlatGround, h, Mathf.InverseLerp(10f, 20f, Vector2.Distance(p, new Vector2(TreeX + 0.5f, TreeZ + 0.5f))));
            h = Mathf.Lerp(BlossomFlatGround, h, Mathf.InverseLerp(11f, 22f, Vector2.Distance(p, new Vector2(TowerX + 0.5f, TowerZ + 0.5f))));
            return Mathf.RoundToInt(h);
        }

        private static float StreamX(int z)
        {
            return 92f + Mathf.Sin(z * 0.07f) * 5f;
        }

        private bool InStream(int x, int z)
        {
            return z <= BlossomStreamSpring.y && Mathf.Abs(x + 0.5f - StreamX(z)) < 1.6f;
        }

        private void PutLanternPost(int x, int y, int z, int height, BlockType post)
        {
            for (int k = 0; k < height; k++)
            {
                Put(x, y + k, z, post);
            }
            Put(x, y + height, z, BlockType.Lantern);
        }

        // ------------------------------------------------------------------ from level 1's summit to the valley

        /// <summary>An arched gate and a railed bridge east off level 1's summit plaza, on a slender pier.</summary>
        private void BuildEntryBridge()
        {
            const int fromX = 28;
            const int toX = 44;
            int z0 = BlossomEntryZ - 1;
            int z1 = BlossomEntryZ + 1;
            for (int x = fromX; x <= toX; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    Put(x, BlossomBridgeFloor, z, x % 4 == 0 ? BlockType.WhiteTrim : BlockType.PaleBrick);
                    Put(x, BlossomBridgeFloor - 1, z, BlockType.Rosestone);
                }
                if (x >= 33)
                {
                    BlockType rail = x % 3 == 0 ? BlockType.WhiteTrim : BlockType.PinkPlaster;
                    Put(x, BlossomBridgeFloor + 1, z0 - 1, rail);
                    Put(x, BlossomBridgeFloor + 1, z1 + 1, rail);
                    Put(x, BlossomBridgeFloor, z0 - 1, BlockType.Rosestone);
                    Put(x, BlossomBridgeFloor, z1 + 1, BlockType.Rosestone);
                }
            }
            // The gate: two pink pillars and a white lintel with a rose-tiled cap, a lantern hanging beneath.
            const int gateX = 33;
            for (int y = BlossomBridgeFloor + 1; y <= BlossomBridgeFloor + 5; y++)
            {
                Put(gateX, y, z0 - 1, y == BlossomBridgeFloor + 5 ? BlockType.WhiteTrim : BlockType.PinkPlaster);
                Put(gateX, y, z1 + 1, y == BlossomBridgeFloor + 5 ? BlockType.WhiteTrim : BlockType.PinkPlaster);
            }
            for (int z = z0 - 2; z <= z1 + 2; z++)
            {
                Put(gateX, BlossomBridgeFloor + 6, z, BlockType.WhiteTrim);
                Put(gateX, BlossomBridgeFloor + 7, z, z == z0 - 2 || z == z1 + 2 ? BlockType.Air : BlockType.RoseTile);
            }
            Put(gateX, BlossomBridgeFloor + 8, BlossomEntryZ, BlockType.RoseTile);
            Put(gateX, BlossomBridgeFloor + 5, BlossomEntryZ, BlockType.Lantern);
            // Lanterns at the far end.
            PutLanternPost(toX, BlossomBridgeFloor + 1, z0 - 1, 2, BlockType.WhiteTrim);
            PutLanternPost(toX, BlossomBridgeFloor + 1, z1 + 1, 2, BlockType.WhiteTrim);
            // A pier under the middle, tapering to a point.
            for (int y = BlossomBridgeFloor - 2; y >= BlossomBridgeFloor - 22; y--)
            {
                int r = y > BlossomBridgeFloor - 14 ? 1 : 0;
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        Put(39 + dx, y, BlossomEntryZ + dz, (y & 3) == 0 ? BlockType.WhiteTrim : BlockType.Rosestone);
                    }
                }
            }
        }

        /// <summary>Three round stepping islets, each a block higher, two blocks apart: the first jumps.</summary>
        private void BuildPetalStones()
        {
            for (int i = 0; i < BlossomStoneCentres.Length; i++)
            {
                int cx = BlossomStoneCentres[i];
                int cz = BlossomEntryZ;
                int top = BlossomBridgeFloor + 1 + i;
                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d > 2.3f)
                        {
                            continue;
                        }
                        int depth = 2 + Mathf.RoundToInt((2.3f - d) * 3.2f) + (int)(Noise.Hash01(cx + dx, i, cz + dz, 1211) * 2f);
                        for (int y = top - depth; y <= top; y++)
                        {
                            Put(cx + dx, y, cz + dz, y == top ? BlockType.BlossomTurf : (y == top - 1 ? BlockType.Dirt : BlockType.Rosestone));
                        }
                        if (d > 1.9f && Noise.Hash01(cx + dx, top, cz + dz, 1212) < 0.45f)
                        {
                            Put(cx + dx, top + 1, cz + dz, Noise.Hash01(cx, dx, dz, 1213) < 0.5f ? BlockType.FlowerPink : BlockType.FlowerLilac);
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ the valley

        /// <summary>
        /// The valley: petal turf over a little soil and a deep body of rosestone that tapers to a ragged point
        /// beneath, so it floats like the islands below it.
        /// </summary>
        private IEnumerable<object> BuildValley()
        {
            for (int x = BlossomLandMinX; x < _v.SizeX - 1; x++)
            {
                if ((x & 1) == 1)
                {
                    yield return null;
                }
                for (int z = 1; z < _v.SizeZ - 1; z++)
                {
                    float inside = ValleyInside(x, z);
                    if (inside <= 0f)
                    {
                        continue;
                    }
                    int top = ValleyGround(x, z);
                    int depth = 3 + Mathf.RoundToInt(36f * Mathf.Pow(inside, 0.55f) + Noise.Perlin2(x * 0.2f, z * 0.2f, 1221) * 3f);
                    int bottom = Mathf.Max(2, top - depth);
                    bool greenPatch = Noise.Perlin2(x * 0.05f, z * 0.05f, 1222) > 0.42f;
                    for (int y = bottom; y <= top; y++)
                    {
                        BlockType b;
                        if (y == top)
                        {
                            b = greenPatch ? BlockType.Grass : BlockType.BlossomTurf;
                        }
                        else if (y >= top - 2)
                        {
                            b = BlockType.Dirt;
                        }
                        else
                        {
                            b = (y + (int)(Noise.Perlin2(x * 0.1f, z * 0.1f, 1223) * 4f)) % 9 == 0 ? BlockType.StrataCream : BlockType.Rosestone;
                        }
                        Put(x, y, z, b);
                    }
                }
            }
        }

        /// <summary>
        /// A stream from a mossy spring in the north, winding south across the valley in a stepped channel and pouring
        /// off the southern cliff into the clouds.
        /// </summary>
        private void BuildStream()
        {
            int level = int.MaxValue;
            int lastLandZ = int.MinValue;
            for (int z = (int)BlossomStreamSpring.y; z >= 1; z--)
            {
                int sx = Mathf.FloorToInt(StreamX(z));
                if (ValleyInside(sx, z) <= 0.02f)
                {
                    break;
                }
                level = Mathf.Min(level, ValleyGround(sx, z) - 1);
                _streamLevel[z] = level;
                lastLandZ = z;
                for (int x = sx - 2; x <= sx + 2; x++)
                {
                    if (!InStream(x, z))
                    {
                        if (ValleyInside(x, z) > 0f && Noise.Hash01(x, 0, z, 1231) < 0.4f)
                        {
                            Put(x, ValleyGround(x, z), z, BlockType.MossStone);
                        }
                        continue;
                    }
                    int ground = ValleyGround(x, z);
                    for (int y = level + 1; y <= ground + 1; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    Put(x, level, z, BlockType.Water);
                    Put(x, level - 1, z, BlockType.Water);
                    Put(x, level - 2, z, BlockType.MossStone);
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }

            // The spring: a small pool in front of a heap of mossy rock.
            int springX = Mathf.FloorToInt(StreamX((int)BlossomStreamSpring.y));
            int springZ = (int)BlossomStreamSpring.y;
            int springLevel = _streamLevel[springZ];
            if (springLevel == 0)
            {
                return;
            }
            for (int dx = -4; dx <= 4; dx++)
            {
                for (int dz = -3; dz <= 7; dz++)
                {
                    int x = springX + dx;
                    int z = springZ + dz;
                    float d = new Vector2(dx, dz * 0.8f).magnitude;
                    if (dz >= 2 && d < 5f)
                    {
                        int heap = ValleyGround(x, z) + Mathf.RoundToInt((5f - d) * 0.9f);
                        for (int y = ValleyGround(x, z); y <= heap; y++)
                        {
                            Put(x, y, z, Noise.Hash01(x, y, z, 1232) < 0.6f ? BlockType.MossStone : BlockType.Rosestone);
                        }
                        _blossomKeepClear.Add(ColumnKey(x, z));
                    }
                    else if (dz < 2 && d < 2.6f)
                    {
                        for (int y = springLevel + 1; y <= ValleyGround(x, z) + 1; y++)
                        {
                            Put(x, y, z, BlockType.Air);
                        }
                        Put(x, springLevel, z, BlockType.Water);
                        Put(x, springLevel - 1, z, BlockType.MossStone);
                        _blossomKeepClear.Add(ColumnKey(x, z));
                    }
                }
            }

            // Where the channel meets the cliff the water spills over.
            if (lastLandZ != int.MinValue)
            {
                float x = StreamX(lastLandZ);
                _layout.Waterfalls.Add(new WaterfallSpec
                {
                    Lip = new Vector3(x, _streamLevel[lastLandZ] + 0.86f, lastLandZ - 0.1f),
                    Outward = new Vector3(0f, 0f, -1f),
                    Width = 2.6f,
                    BottomY = GameConfig.CloudSeaHeight - 10f,
                    IntoClouds = true
                });
            }
        }

        /// <summary>Cobbled lanes along the route, with a plank bridge and lanterns where a lane crosses the stream.</summary>
        private void BuildPaths()
        {
            const float halfWidth = 1.4f;
            foreach (var (a, b) in _blossomPaths)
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
                        if (d > halfWidth + 1.2f || ValleyInside(x, z) <= 0f)
                        {
                            continue;
                        }
                        int ground = ValleyGround(x, z);
                        if (InStream(x, z) || InStream(x - 1, z) || InStream(x + 1, z))
                        {
                            // Over the water: a plank deck at ground height, rails along its sides.
                            if (d <= halfWidth)
                            {
                                Put(x, ground, z, BlockType.Planks);
                            }
                            else if (InStream(x, z))
                            {
                                Put(x, ground, z, BlockType.Planks);
                                Put(x, ground + 1, z, BlockType.WhiteTrim);
                            }
                            _blossomKeepClear.Add(ColumnKey(x, z));
                            continue;
                        }
                        if (d > halfWidth)
                        {
                            continue;
                        }
                        float pick = Noise.Hash01(x, ground, z, 1241);
                        bool edge = d > halfWidth - 0.5f;
                        if (edge && pick < 0.3f)
                        {
                            _blossomKeepClear.Add(ColumnKey(x, z));
                            continue;
                        }
                        Put(x, ground, z, pick < 0.55f ? BlockType.Stone : (pick < 0.85f ? BlockType.PaleBrick : BlockType.MossStone));
                        for (int y = ground + 1; y <= ground + 3; y++)
                        {
                            if (_v.Get(x, y, z) != BlockType.Air && !Blocks.IsSolid(_v.Get(x, y, z)))
                            {
                                Put(x, y, z, BlockType.Air);
                            }
                        }
                        _blossomKeepClear.Add(ColumnKey(x, z));
                    }
                }
            }
            // Lanterns at both ends of the stream bridge.
            Vector2 dir = (BlossomGate - BlossomLane).normalized;
            Vector2 side = new Vector2(-dir.y, dir.x);
            for (float t = 0f; t < Vector2.Distance(BlossomLane, BlossomGate); t += 0.5f)
            {
                Vector2 p = BlossomLane + dir * t;
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                if (!InStream(x, z))
                {
                    continue;
                }
                foreach (float along in new[] { -3.2f, 3.2f })
                {
                    foreach (float across in new[] { -2.6f, 2.6f })
                    {
                        Vector2 q = p + dir * along + side * across;
                        int qx = Mathf.FloorToInt(q.x);
                        int qz = Mathf.FloorToInt(q.y);
                        if (!InStream(qx, qz))
                        {
                            PutLanternPost(qx, ValleyGround(qx, qz) + 1, qz, 1, BlockType.WhiteTrim);
                            _blossomKeepClear.Add(ColumnKey(qx, qz));
                        }
                    }
                }
                break;
            }
        }

        /// <summary>The village square: a round paved court with a fountain and lantern posts.</summary>
        private void BuildSquare()
        {
            int cx = Mathf.FloorToInt(BlossomSquareCentre.x);
            int cz = Mathf.FloorToInt(BlossomSquareCentre.y);
            int r = Mathf.CeilToInt(BlossomSquareRadius);
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > BlossomSquareRadius)
                    {
                        continue;
                    }
                    int x = cx + dx;
                    int z = cz + dz;
                    int ground = ValleyGround(x, z);
                    BlockType paving = d < 2.6f ? BlockType.WhiteTrim : ((Mathf.FloorToInt(d) % 2 == 0) ? BlockType.PaleBrick : BlockType.Stone);
                    Put(x, ground, z, paving);
                    for (int y = ground + 1; y <= ground + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                    // The fountain: a white rim round a pool, and a column in the middle with a lantern.
                    if (d >= 1.5f && d < 2.6f)
                    {
                        Put(x, ground + 1, z, BlockType.WhiteTrim);
                    }
                    else if (d < 1.5f && (dx != 0 || dz != 0))
                    {
                        Put(x, ground, z, BlockType.Water);
                        Put(x, ground - 1, z, BlockType.WhiteTrim);
                    }
                }
            }
            int g = ValleyGround(cx, cz);
            Put(cx, g, cz, BlockType.WhiteTrim);
            Put(cx, g + 1, cz, BlockType.PinkPlaster);
            Put(cx, g + 2, cz, BlockType.WhiteTrim);
            Put(cx, g + 3, cz, BlockType.Lantern);
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 0.5f + 0.4f;
                int x = Mathf.RoundToInt(cx + Mathf.Cos(a) * 6.2f);
                int z = Mathf.RoundToInt(cz + Mathf.Sin(a) * 6.2f);
                if (DistanceToPaths(new Vector2(x + 0.5f, z + 0.5f)) > 1.8f)
                {
                    PutLanternPost(x, ValleyGround(x, z) + 1, z, 2, BlockType.BlossomLog);
                }
            }
        }

        // ------------------------------------------------------------------ the village

        private static readonly (int x, int z, int w, int d)[] CottageCandidates =
        {
            (90, 100, 7, 6), (93, 107, 6, 7), (110, 83, 7, 6), (115, 91, 6, 7), (99, 72, 7, 6), (76, 84, 6, 7),
            (80, 60, 7, 6), (101, 110, 7, 6), (71, 92, 6, 6), (132, 95, 7, 6), (139, 108, 6, 7), (102, 58, 7, 6),
            (118, 70, 7, 7), (84, 112, 6, 7), (126, 84, 6, 6)
        };

        private bool LotIsFree(RectInt lot)
        {
            for (int x = lot.xMin - 2; x < lot.xMax + 2; x++)
            {
                for (int z = lot.yMin - 2; z < lot.yMax + 2; z++)
                {
                    Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
                    if (ValleyInside(x, z) < 0.12f || InStream(x, z) || InStream(x - 2, z) || InStream(x + 2, z))
                    {
                        return false;
                    }
                    if (DistanceToPaths(p) < 2.2f || Vector2.Distance(p, BlossomSquareCentre) < BlossomSquareRadius + 1.5f)
                    {
                        return false;
                    }
                    if (Vector2.Distance(p, new Vector2(TreeX + 0.5f, TreeZ + 0.5f)) < 13f || Vector2.Distance(p, new Vector2(TowerX + 0.5f, TowerZ + 0.5f)) < 15f)
                    {
                        return false;
                    }
                }
            }
            foreach (RectInt other in _cottageLots)
            {
                if (new RectInt(other.xMin - 3, other.yMin - 3, other.width + 6, other.height + 6).Overlaps(lot))
                {
                    return false;
                }
            }
            return true;
        }

        private IEnumerable<object> BuildCottages()
        {
            BlockType[] walls = { BlockType.PinkPlaster, BlockType.LilacPlaster, BlockType.WhiteTrim, BlockType.PinkPlaster };
            BlockType[] roofs = { BlockType.RoseTile, BlockType.Slate, BlockType.RoseTile, BlockType.Slate };
            int built = 0;
            foreach (var (x, z, w, d) in CottageCandidates)
            {
                var lot = new RectInt(x, z, w, d);
                if (!LotIsFree(lot))
                {
                    continue;
                }
                _cottageLots.Add(lot);
                Vector2 centre = new Vector2(x + w * 0.5f, z + d * 0.5f);
                // The door faces the nearest lane.
                bool doorSouth = NearestPathPoint(centre).y < centre.y;
                BuildCottage(lot, walls[built % walls.Length], roofs[built % roofs.Length], doorSouth, built);
                built++;
                yield return null;
            }
        }

        private Vector2 NearestPathPoint(Vector2 p)
        {
            Vector2 best = p;
            float bestDistance = float.MaxValue;
            foreach (var (a, b) in _blossomPaths)
            {
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                Vector2 q = a + ab * t;
                float d = Vector2.Distance(p, q);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = q;
                }
            }
            return best;
        }

        /// <summary>What a cottage stands on and is trimmed with, so each level can give its houses its own look.</summary>
        private sealed class CottageStyle
        {
            public Func<int, int, int> Ground;
            public BlockType Footing;
            public BlockType Post;
            public BlockType Trim;
            /// <summary>The floor's height, or null to use the ground under the middle of the lot.</summary>
            public int? Floor;
        }

        private void BuildCottage(RectInt lot, BlockType wall, BlockType roof, bool doorSouth, int index)
        {
            var style = new CottageStyle { Ground = ValleyGround, Footing = BlockType.Rosestone, Post = BlockType.BlossomLog, Trim = BlockType.WhiteTrim };
            BuildCottage(lot, wall, roof, doorSouth, index, style);
        }

        /// <summary>
        /// A cottage: a stone footing, walls between wooden corner posts, four-pane windows, a plank door under a
        /// lintel, a stepped gable roof with overhangs and a stone chimney, flowers along the front (on grass or petal
        /// turf) and a lantern by the door. The ridge runs along the lot's longer side.
        /// </summary>
        private void BuildCottage(RectInt lot, BlockType wall, BlockType roof, bool doorSouth, int index, CottageStyle style)
        {
            int x0 = lot.xMin;
            int x1 = lot.xMax - 1;
            int z0 = lot.yMin;
            int z1 = lot.yMax - 1;
            int floor = style.Floor ?? style.Ground(x0 + lot.width / 2, z0 + lot.height / 2);
            for (int x = x0 - 1; x <= x1 + 1; x++)
            {
                for (int z = z0 - 1; z <= z1 + 1; z++)
                {
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    int ground = style.Ground(x, z);
                    for (int y = Mathf.Min(ground, floor) - 2; y <= floor; y++)
                    {
                        Put(x, y, z, y == floor ? BlockType.Planks : style.Footing);
                    }
                    for (int y = floor + 1; y <= floor + 12; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    bool edgeX = x == x0 || x == x1;
                    bool edgeZ = z == z0 || z == z1;
                    if (!edgeX && !edgeZ)
                    {
                        continue;
                    }
                    for (int y = floor + 1; y <= floor + 4; y++)
                    {
                        BlockType b = edgeX && edgeZ ? style.Post : (y == floor + 1 ? style.Footing : wall);
                        Put(x, y, z, b);
                    }
                }
            }
            // Windows: two on each long wall, one on each end.
            bool alongX = lot.width >= lot.height;
            int wy = floor + 3;
            if (alongX)
            {
                foreach (int x in new[] { x0 + 2, x1 - 2 })
                {
                    Put(x, wy, z0, BlockType.Window);
                    Put(x, wy, z1, BlockType.Window);
                }
                Put(x0, wy, (z0 + z1) / 2, BlockType.Window);
                Put(x1, wy, (z0 + z1) / 2, BlockType.Window);
            }
            else
            {
                foreach (int z in new[] { z0 + 2, z1 - 2 })
                {
                    Put(x0, wy, z, BlockType.Window);
                    Put(x1, wy, z, BlockType.Window);
                }
                Put((x0 + x1) / 2, wy, z0, BlockType.Window);
                Put((x0 + x1) / 2, wy, z1, BlockType.Window);
            }
            // The door, centred on the side facing the lane, with flowers and a lantern outside.
            int doorZ = doorSouth ? z0 : z1;
            int outZ = doorSouth ? z0 - 1 : z1 + 1;
            int doorX = (x0 + x1) / 2;
            Put(doorX, floor + 1, doorZ, BlockType.Planks);
            Put(doorX, floor + 2, doorZ, BlockType.Planks);
            Put(doorX, floor + 3, doorZ, style.Trim);
            if (alongX)
            {
                Put(doorX - 1, wy, doorZ, wall);
                Put(doorX + 1, wy, doorZ, wall);
            }
            PutLanternPost(doorX + 2, floor + 1, outZ, 1, style.Trim);
            for (int x = x0; x <= x1; x++)
            {
                if (x == doorX || x == doorX + 2)
                {
                    continue;
                }
                int ground = style.Ground(x, outZ);
                if (_v.Get(x, ground, outZ) == BlockType.BlossomTurf || _v.Get(x, ground, outZ) == BlockType.Grass)
                {
                    Put(x, ground + 1, outZ, (x + index) % 2 == 0 ? BlockType.FlowerPink : BlockType.FlowerLilac);
                }
            }

            // The roof: stepped gables along the longer side, a block of overhang all round.
            int across = alongX ? lot.height : lot.width;
            int ridgeLayers = (across + 3) / 2;
            int roofTop = floor + 5;
            for (int k = 0; k < ridgeLayers; k++)
            {
                int y = floor + 5 + k;
                roofTop = y;
                for (int x = x0 - 1; x <= x1 + 1; x++)
                {
                    for (int z = z0 - 1; z <= z1 + 1; z++)
                    {
                        int a = alongX ? z : x;
                        int lo = (alongX ? z0 : x0) - 1 + k;
                        int hi = (alongX ? z1 : x1) + 1 - k;
                        if (a < lo || a > hi)
                        {
                            continue;
                        }
                        bool gableEnd = alongX ? (x == x0 || x == x1) : (z == z0 || z == z1);
                        bool shell = a == lo || a == hi;
                        if (shell)
                        {
                            Put(x, y, z, roof);
                        }
                        else if (gableEnd)
                        {
                            Put(x, y, z, wall);
                        }
                    }
                }
            }
            // Chimney.
            int chimneyX = alongX ? x1 - 1 : x0 + 1;
            int chimneyZ = alongX ? z0 + 1 : z1 - 1;
            for (int y = floor + 4; y <= roofTop + 2; y++)
            {
                Put(chimneyX, y, chimneyZ, BlockType.Stone);
            }
        }

        // ------------------------------------------------------------------ trees

        /// <summary>A blossom tree: a short dark trunk with a branch or two and a wide, soft pink crown.</summary>
        private void GrowBlossomTree(int x, int y, int z, int height, float canopy, int seed)
        {
            int r = Mathf.CeilToInt(canopy) + 1;
            int cy = y + height;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dy = -2; dy <= r; dy++)
                    {
                        float d = new Vector3(dx, dy * 1.6f, dz).magnitude;
                        float n = Noise.Perlin3((x + dx) * 0.5f, (cy + dy) * 0.5f, (z + dz) * 0.5f, 1251 + seed) * 1.2f;
                        if (d < canopy + n && _v.Get(x + dx, cy + dy, z + dz) == BlockType.Air)
                        {
                            Put(x + dx, cy + dy, z + dz, BlockType.BlossomLeaves);
                        }
                    }
                    // Petal curtains hang a block or two below the crown's rim.
                    float rim = Mathf.Sqrt(dx * dx + dz * dz);
                    if (rim > canopy - 1.2f && rim < canopy + 0.2f && Noise.Hash01(x + dx, seed, z + dz, 1252) < 0.35f)
                    {
                        int hang = 1 + (int)(Noise.Hash01(x + dx, seed, z + dz, 1253) * 2f);
                        for (int k = 1; k <= hang; k++)
                        {
                            if (_v.Get(x + dx, cy - 2 - k, z + dz) == BlockType.Air)
                            {
                                Put(x + dx, cy - 2 - k, z + dz, BlockType.BlossomLeaves);
                            }
                        }
                    }
                }
            }
            for (int k = 0; k < height; k++)
            {
                Put(x, y + k, z, BlockType.BlossomLog);
            }
            int bx = (Noise.Hash(x, y, z, 1254) & 1) == 0 ? 1 : -1;
            Put(x + bx, y + height - 1, z, BlockType.BlossomLog);
            Put(x, y + height - 2, z + bx, BlockType.BlossomLog);
        }

        private IEnumerable<object> PlantBlossomTrees()
        {
            const int cell = 9;
            for (int gx = BlossomLandMinX; gx < _v.SizeX; gx += cell)
            {
                yield return null;
                for (int gz = 0; gz < _v.SizeZ; gz += cell)
                {
                    if (Noise.Hash01(gx, 0, gz, 1261) > 0.78f)
                    {
                        continue;
                    }
                    int x = gx + (int)(Noise.Hash01(gx, 1, gz, 1261) * (cell - 2)) + 1;
                    int z = gz + (int)(Noise.Hash01(gx, 2, gz, 1261) * (cell - 2)) + 1;
                    Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
                    if (ValleyInside(x, z) < 0.08f || _blossomKeepClear.Contains(ColumnKey(x, z)))
                    {
                        continue;
                    }
                    if (DistanceToPaths(p) < 4.5f || Vector2.Distance(p, BlossomSquareCentre) < BlossomSquareRadius + 4f || Vector2.Distance(p, BlossomRim) < 9f)
                    {
                        continue;
                    }
                    if (Vector2.Distance(p, new Vector2(TreeX + 0.5f, TreeZ + 0.5f)) < 17f || Vector2.Distance(p, new Vector2(TowerX + 0.5f, TowerZ + 0.5f)) < 14f)
                    {
                        continue;
                    }
                    if (Mathf.Abs(x + 0.5f - StreamX(z)) < 4f || NearLot(x, z, 4))
                    {
                        continue;
                    }
                    // Keep the sky bridge's line clear.
                    if (z >= 119 && z <= 128 && x >= TreeX && x <= TowerX)
                    {
                        continue;
                    }
                    int ground = ValleyGround(x, z);
                    int height = 4 + (int)(Noise.Hash01(x, 3, z, 1261) * 3f);
                    float canopy = 3.2f + Noise.Hash01(x, 4, z, 1261) * 1.6f;
                    GrowBlossomTree(x, ground + 1, z, height, canopy, gx * 31 + gz);
                }
            }
        }

        private bool NearLot(int x, int z, int margin)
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

        // ------------------------------------------------------------------ the great tree

        /// <summary>Chebyshev ring distance of a cell from the great tree's centre cell.</summary>
        private static int TreeRing(int x, int z)
        {
            return Mathf.Max(Mathf.Abs(x - TreeX), Mathf.Abs(z - TreeZ));
        }

        /// <summary>
        /// The great tree: a 5x5 trunk with roots, a stair two cells wide winding once round it (five steps a side,
        /// corners flat), a plank deck with rails at the top of the stair, a tree house on the deck's north side and
        /// a huge crown of blossom above.
        /// </summary>
        private void BuildGreatTree()
        {
            int ground = BlossomFlatGround;
            for (int x = TreeX - TreeDeckRadius - 3; x <= TreeX + TreeDeckRadius + 3; x++)
            {
                for (int z = TreeZ - TreeDeckRadius - 3; z <= TreeZ + TreeDeckRadius + 3; z++)
                {
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            // Trunk, rounded at the corners, and roots flaring on the north and east.
            for (int dx = -2; dx <= 2; dx++)
            {
                for (int dz = -2; dz <= 2; dz++)
                {
                    if (Mathf.Abs(dx) == 2 && Mathf.Abs(dz) == 2)
                    {
                        continue;
                    }
                    for (int y = ground - 3; y <= TreeDeck + 16; y++)
                    {
                        Put(TreeX + dx, y, TreeZ + dz, BlockType.BlossomLog);
                    }
                }
            }
            for (int i = -2; i <= 2; i++)
            {
                if (Noise.Hash01(i, 0, 0, 1271) < 0.6f)
                {
                    Put(TreeX + i, ground + 1, TreeZ + 3, BlockType.BlossomLog);
                }
                if (Noise.Hash01(i, 1, 0, 1271) < 0.6f)
                {
                    Put(TreeX + 3, ground + 1, TreeZ + i, BlockType.BlossomLog);
                }
            }

            // The stair: south side west to east, east side south to north, north side east to west, west side
            // north to south, each step a block higher; the corners are flat landings.
            int height = ground;
            foreach (var (side, step) in TreeStairSteps())
            {
                height = ground + step;
                foreach (Vector2Int c in side)
                {
                    Put(c.x, height, c.y, BlockType.Planks);
                    for (int y = height - 1; y >= Mathf.Max(ground + 1, height - 1); y--)
                    {
                        Put(c.x, y, c.y, BlockType.BlossomLog);
                    }
                    for (int y = height + 1; y <= height + 3; y++)
                    {
                        if (_v.Get(c.x, y, c.y) != BlockType.Planks)
                        {
                            Put(c.x, y, c.y, BlockType.Air);
                        }
                    }
                }
            }

            // The deck, with the stairwell over the west side left open.
            for (int x = TreeX - TreeDeckRadius; x <= TreeX + TreeDeckRadius; x++)
            {
                for (int z = TreeZ - TreeDeckRadius; z <= TreeZ + TreeDeckRadius; z++)
                {
                    int ring = TreeRing(x, z);
                    if (ring < TreeStairInner)
                    {
                        continue;
                    }
                    bool stairwell = x <= TreeX - TreeStairInner && x >= TreeX - TreeStairInner - 1 && z >= TreeZ - 1 && z <= TreeZ + 2;
                    if (stairwell)
                    {
                        continue;
                    }
                    Put(x, TreeDeck, z, BlockType.Planks);
                    if (ring == TreeDeckRadius)
                    {
                        Put(x, TreeDeck - 1, z, BlockType.BlossomLog);
                        bool exit = x == TreeX + TreeDeckRadius && (z == TreeZ + 5 || z == TreeZ + 6);
                        if (!exit)
                        {
                            bool corner = Mathf.Abs(x - TreeX) == TreeDeckRadius && Mathf.Abs(z - TreeZ) == TreeDeckRadius;
                            bool post = corner || (x + z) % 4 == 0;
                            Put(x, TreeDeck + 1, z, post ? BlockType.BlossomLog : BlockType.Planks);
                            if (corner)
                            {
                                Put(x, TreeDeck + 2, z, BlockType.BlossomLog);
                                Put(x, TreeDeck + 3, z, BlockType.Lantern);
                            }
                        }
                    }
                }
            }
            // Struts from the trunk out under the deck.
            for (int i = 0; i < 4; i++)
            {
                int sx = i < 2 ? 1 : 0;
                int sz = i < 2 ? 0 : 1;
                int sign = i % 2 == 0 ? 1 : -1;
                for (int k = 3; k <= TreeDeckRadius; k++)
                {
                    int y = TreeDeck - 1 - (TreeDeckRadius - k) / 2;
                    Put(TreeX + sx * sign * k, y, TreeZ + sz * sign * k, BlockType.BlossomLog);
                }
            }

            BuildTreeHouse();
        }

        /// <summary>The great tree's stair, side by side: the cells of each step or landing and its rise above the ground.</summary>
        private static IEnumerable<(List<Vector2Int> cells, int step)> TreeStairSteps()
        {
            int a = TreeStairInner;
            int b = TreeStairInner + 1;
            int span = TreeStepsPerSide / 2;
            // Landing at the start (south-west corner), on the ground.
            yield return (Square(TreeX - b, TreeX - a, TreeZ - b, TreeZ - a), 0);
            int step = 0;
            // South side, west to east.
            for (int i = -span; i <= span; i++)
            {
                step++;
                yield return (Square(TreeX + i, TreeX + i, TreeZ - b, TreeZ - a), step);
            }
            yield return (Square(TreeX + a, TreeX + b, TreeZ - b, TreeZ - a), step);
            // East side, south to north.
            for (int i = -span; i <= span; i++)
            {
                step++;
                yield return (Square(TreeX + a, TreeX + b, TreeZ + i, TreeZ + i), step);
            }
            yield return (Square(TreeX + a, TreeX + b, TreeZ + a, TreeZ + b), step);
            // North side, east to west.
            for (int i = span; i >= -span; i--)
            {
                step++;
                yield return (Square(TreeX + i, TreeX + i, TreeZ + a, TreeZ + b), step);
            }
            yield return (Square(TreeX - b, TreeX - a, TreeZ + a, TreeZ + b), step);
            // West side, north to south, ending level with the deck.
            for (int i = span; i >= -span; i--)
            {
                step++;
                yield return (Square(TreeX - b, TreeX - a, TreeZ + i, TreeZ + i), step);
            }
        }

        private static List<Vector2Int> Square(int x0, int x1, int z0, int z1)
        {
            var cells = new List<Vector2Int>();
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    cells.Add(new Vector2Int(x, z));
                }
            }
            return cells;
        }

        /// <summary>A little house on the deck's north side, built against the trunk, its door facing east.</summary>
        private void BuildTreeHouse()
        {
            int x0 = TreeX - 2;
            int x1 = TreeX + 3;
            int z0 = TreeZ + 3;
            int z1 = TreeZ + 7;
            int floor = TreeDeck;
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    Put(x, floor, z, BlockType.Planks);
                    bool edgeX = x == x0 || x == x1;
                    bool edgeZ = z == z0 || z == z1;
                    for (int y = floor + 1; y <= floor + 4; y++)
                    {
                        BlockType b = BlockType.Air;
                        if (edgeX && edgeZ)
                        {
                            b = BlockType.BlossomLog;
                        }
                        else if (edgeX || edgeZ)
                        {
                            b = BlockType.PinkPlaster;
                        }
                        if (b != BlockType.Air || _v.Get(x, y, z) != BlockType.BlossomLog)
                        {
                            Put(x, y, z, b);
                        }
                    }
                }
            }
            Put(x1, floor + 1, z0 + 2, BlockType.Planks);
            Put(x1, floor + 2, z0 + 2, BlockType.Planks);
            Put(x1, floor + 3, z0 + 2, BlockType.WhiteTrim);
            Put(x0 + 2, floor + 3, z1, BlockType.Window);
            Put(x0 + 4, floor + 3, z1, BlockType.Window);
            Put(x0, floor + 3, z0 + 2, BlockType.Window);
            Put(x1 + 1, floor + 3, z0 + 3, BlockType.Lantern);
            for (int k = 0; k < 4; k++)
            {
                int y = floor + 5 + k;
                for (int x = x0 - 1; x <= x1 + 1; x++)
                {
                    for (int z = z0 - 1 + k; z <= z1 + 1 - k; z++)
                    {
                        bool shell = z == z0 - 1 + k || z == z1 + 1 - k;
                        if (shell && _v.Get(x, y, z) == BlockType.Air)
                        {
                            Put(x, y, z, BlockType.RoseTile);
                        }
                        else if (!shell && (x == x0 || x == x1) && _v.Get(x, y, z) == BlockType.Air)
                        {
                            Put(x, y, z, BlockType.PinkPlaster);
                        }
                    }
                }
            }
        }

        /// <summary>A huge crown of blossom over the deck: one wide dome and six lobes on branches.</summary>
        private IEnumerable<object> GrowGreatCrown()
        {
            Vector3 centre = new Vector3(TreeX + 0.5f, TreeDeck + 15f, TreeZ + 0.5f);
            var blobs = new List<(Vector3 c, Vector3 r)> { (centre, new Vector3(12f, 6.5f, 12f)) };
            for (int i = 0; i < 6; i++)
            {
                float a = (i + Noise.Hash01(i, 0, 0, 1281) * 0.5f) / 6f * Mathf.PI * 2f;
                Vector3 c = centre + new Vector3(Mathf.Cos(a) * 9f, -3f + Noise.Hash01(i, 1, 0, 1281) * 4f, Mathf.Sin(a) * 9f);
                blobs.Add((c, new Vector3(5.5f, 3.8f, 5.5f)));
                // A branch out to each blob.
                for (float t = 2f; t < 8f; t += 0.5f)
                {
                    Vector3 p = new Vector3(TreeX + 0.5f, TreeDeck + 9f, TreeZ + 0.5f) + (c - new Vector3(TreeX + 0.5f, TreeDeck + 9f, TreeZ + 0.5f)).normalized * t;
                    Put(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z), BlockType.BlossomLog);
                }
            }
            int minY = TreeDeck + 8;
            for (int x = TreeX - 18; x <= TreeX + 18; x++)
            {
                yield return null;
                for (int z = TreeZ - 18; z <= TreeZ + 18; z++)
                {
                    for (int y = minY; y <= TreeDeck + 23; y++)
                    {
                        if (_v.Get(x, y, z) != BlockType.Air)
                        {
                            continue;
                        }
                        float n = Noise.Perlin3(x * 0.3f, y * 0.3f, z * 0.3f, 1282) * 0.18f;
                        foreach (var (c, r) in blobs)
                        {
                            Vector3 d = new Vector3((x + 0.5f - c.x) / r.x, (y + 0.5f - c.y) / r.y, (z + 0.5f - c.z) / r.z);
                            if (d.sqrMagnitude < 1f + n)
                            {
                                Put(x, y, z, BlockType.BlossomLeaves);
                                break;
                            }
                        }
                    }
                }
            }
            // Curtains of blossom hang from the crown's underside, and a few lanterns on cords.
            for (int x = TreeX - 18; x <= TreeX + 18; x++)
            {
                for (int z = TreeZ - 18; z <= TreeZ + 18; z++)
                {
                    if (_v.Get(x, minY, z) != BlockType.BlossomLeaves || Noise.Hash01(x, 0, z, 1283) > 0.3f)
                    {
                        continue;
                    }
                    if (TreeRing(x, z) <= TreeDeckRadius + 1 || (z >= TreeZ + 3 && z <= TreeZ + 8 && x >= TreeX + 4))
                    {
                        continue;
                    }
                    int hang = 1 + (int)(Noise.Hash01(x, 1, z, 1283) * 3f);
                    for (int k = 1; k <= hang; k++)
                    {
                        Put(x, minY - k, z, k == hang && Noise.Hash01(x, 2, z, 1283) < 0.15f ? BlockType.Lantern : BlockType.BlossomLeaves);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ the sky bridge and the clock tower

        /// <summary>A plank bridge with rope rails and blossom-wood posts from the tree deck to the tower's stair.</summary>
        private void BuildSkyBridge()
        {
            int z0 = TowerZ - TowerBand - 1;   // 123
            int z1 = TowerZ - TowerBand;       // 124
            int fromX = TreeX + TreeDeckRadius + 1;
            int toX = TowerX - TowerBand - 2;
            for (int x = fromX; x <= toX; x++)
            {
                Put(x, TreeDeck, z0, BlockType.Planks);
                Put(x, TreeDeck, z1, BlockType.Planks);
                bool post = (x - fromX) % 4 == 0 || x == toX;
                Put(x, TreeDeck + 1, z0 - 1, post ? BlockType.BlossomLog : BlockType.Planks);
                Put(x, TreeDeck + 1, z1 + 1, post ? BlockType.BlossomLog : BlockType.Planks);
                Put(x, TreeDeck, z0 - 1, BlockType.BlossomLog);
                Put(x, TreeDeck, z1 + 1, BlockType.BlossomLog);
                if (post)
                {
                    Put(x, TreeDeck + 2, z0 - 1, BlockType.BlossomLog);
                    Put(x, TreeDeck + 2, z1 + 1, BlockType.BlossomLog);
                    if ((x - fromX) % 8 == 0)
                    {
                        Put(x, TreeDeck + 3, z0 - 1, BlockType.Lantern);
                        Put(x, TreeDeck + 3, z1 + 1, BlockType.Lantern);
                    }
                }
            }
        }

        /// <summary>Chebyshev ring distance of a cell from the tower's centre cell.</summary>
        private static int TowerRing(int x, int z)
        {
            return Mathf.Max(Mathf.Abs(x - TowerX), Mathf.Abs(z - TowerZ));
        }

        /// <summary>
        /// The clock tower: a rosestone plinth, pink plaster walls with white corners and bands, arched windows, a
        /// clock on each face, and on top a terrace with a crenellated parapet, four turrets with slate spires and the
        /// beacon on a gilded dais. Outside, the stair: from the sky bridge's landing up the south, east and north
        /// sides, three ledges to hop down the west side past the clock, and a last flight up the south side.
        /// </summary>
        private IEnumerable<object> BuildClockTower()
        {
            int ground = BlossomFlatGround;
            for (int x = TowerX - 10; x <= TowerX + 10; x++)
            {
                for (int z = TowerZ - 10; z <= TowerZ + 10; z++)
                {
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            // Plinth.
            for (int x = TowerX - 7; x <= TowerX + 7; x++)
            {
                for (int z = TowerZ - 7; z <= TowerZ + 7; z++)
                {
                    int ring = TowerRing(x, z);
                    for (int y = ground - 4; y <= ground + 1; y++)
                    {
                        if (ring == 7 && y == ground + 1)
                        {
                            continue;
                        }
                        Put(x, y, z, ring >= 6 && y == ground + 1 ? BlockType.WhiteTrim : BlockType.Rosestone);
                    }
                }
            }
            yield return null;
            // Walls, hollow inside.
            for (int x = TowerX - TowerHalf; x <= TowerX + TowerHalf; x++)
            {
                for (int z = TowerZ - TowerHalf; z <= TowerZ + TowerHalf; z++)
                {
                    bool wall = TowerRing(x, z) == TowerHalf;
                    bool corner = Mathf.Abs(x - TowerX) >= TowerHalf - 1 && Mathf.Abs(z - TowerZ) >= TowerHalf - 1;
                    for (int y = ground + 2; y < TowerTop; y++)
                    {
                        if (!wall)
                        {
                            Put(x, y, z, (y - ground) % 11 == 0 ? BlockType.Planks : BlockType.Air);
                            continue;
                        }
                        bool band = (y - ground) % 11 == 0 || y == TowerTop - 1;
                        Put(x, y, z, corner || band ? BlockType.WhiteTrim : BlockType.PinkPlaster);
                    }
                }
                if ((x & 1) == 1)
                {
                    yield return null;
                }
            }
            // Arched windows on every face below the clocks, and a door on the south face.
            for (int face = 0; face < 4; face++)
            {
                for (int y = ground + 5; y + 1 < TowerClockCentre - 6; y += 11)
                {
                    foreach (int u in new[] { -3, 3 })
                    {
                        PutOnFace(face, u, y, BlockType.Window);
                        PutOnFace(face, u, y + 1, BlockType.Window);
                        PutOnFace(face, u, y + 2, BlockType.WhiteTrim);
                        PutOnFace(face, u, y - 1, BlockType.WhiteTrim);
                    }
                }
                BuildClockFace(face);
            }
            for (int u = -1; u <= 1; u++)
            {
                for (int y = ground + 2; y <= ground + 4; y++)
                {
                    PutOnFace(0, u, y, BlockType.Planks);
                }
                PutOnFace(0, u, ground + 5, BlockType.WhiteTrim);
            }

            yield return null;
            BuildTowerStair();
            yield return null;
            BuildTowerTop();
            yield return null;
        }

        /// <summary>
        /// Writes a block on a face of the tower's walls: face 0 south, 1 east, 2 north, 3 west; u runs along the
        /// face from left to right as seen from outside.
        /// </summary>
        private void PutOnFace(int face, int u, int y, BlockType type)
        {
            switch (face)
            {
                case 0:
                    Put(TowerX + u, y, TowerZ - TowerHalf, type);
                    break;
                case 1:
                    Put(TowerX + TowerHalf, y, TowerZ + u, type);
                    break;
                case 2:
                    Put(TowerX - u, y, TowerZ + TowerHalf, type);
                    break;
                default:
                    Put(TowerX - TowerHalf, y, TowerZ - u, type);
                    break;
            }
        }

        /// <summary>A round white clock face with a gilded rim, slate hour marks and hands at ten to twelve.</summary>
        private void BuildClockFace(int face)
        {
            int r = Mathf.CeilToInt(TowerClockRadius);
            for (int u = -r; u <= r; u++)
            {
                for (int v = -r; v <= r; v++)
                {
                    float d = Mathf.Sqrt(u * u + v * v);
                    if (d > TowerClockRadius)
                    {
                        continue;
                    }
                    BlockType b = d > TowerClockRadius - 1f ? BlockType.GildedBrick : BlockType.WhiteTrim;
                    bool mark = (u == 0 && Mathf.Abs(v) == 3) || (v == 0 && Mathf.Abs(u) == 3);
                    bool minuteHand = u == 0 && v >= 0 && v <= 2;
                    bool hourHand = (u == -1 && v == 1) || (u == -2 && v == 1);
                    if (mark || minuteHand || hourHand)
                    {
                        b = BlockType.Slate;
                    }
                    PutOnFace(face, u, TowerClockCentre + v, b);
                }
            }
        }

        private void PutStep(int x, int z, int top, BlockType tread)
        {
            Put(x, top, z, tread);
            Put(x, top - 1, z, BlockType.PinkPlaster);
            for (int y = top + 1; y <= top + 3; y++)
            {
                Put(x, y, z, BlockType.Air);
            }
        }

        /// <summary>The outside stair, landings, parapets and the three ledges, as described on BuildClockTower.</summary>
        private void BuildTowerStair()
        {
            int a = TowerBand;
            int b = TowerBand + 1;
            int h = TreeDeck;
            // The landing the sky bridge arrives at, on a slender white pillar down to the plinth.
            foreach (Vector2Int c in Square(TowerX - b, TowerX - a, TowerZ - b, TowerZ - a))
            {
                PutStep(c.x, c.y, h, BlockType.WhiteTrim);
                for (int y = h - 2; y > BlossomFlatGround + 1; y--)
                {
                    Put(c.x, y, c.y, BlockType.WhiteTrim);
                }
            }
            // South side, west to east.
            for (int i = -TowerHalf; i <= TowerHalf; i++)
            {
                h++;
                PutStep(TowerX + i, TowerZ - b, h, BlockType.WhiteTrim);
                PutStep(TowerX + i, TowerZ - a, h, BlockType.WhiteTrim);
                Put(TowerX + i, h + 1, TowerZ - b - 1, BlockType.PinkPlaster);
                Put(TowerX + i, h, TowerZ - b - 1, BlockType.WhiteTrim);
            }
            foreach (Vector2Int c in Square(TowerX + a, TowerX + b, TowerZ - b, TowerZ - a))
            {
                PutStep(c.x, c.y, h, BlockType.WhiteTrim);
            }
            // East side, south to north.
            for (int i = -TowerHalf; i <= TowerHalf; i++)
            {
                h++;
                PutStep(TowerX + a, TowerZ + i, h, BlockType.WhiteTrim);
                PutStep(TowerX + b, TowerZ + i, h, BlockType.WhiteTrim);
                Put(TowerX + b + 1, h + 1, TowerZ + i, BlockType.PinkPlaster);
                Put(TowerX + b + 1, h, TowerZ + i, BlockType.WhiteTrim);
            }
            foreach (Vector2Int c in Square(TowerX + a, TowerX + b, TowerZ + a, TowerZ + b))
            {
                PutStep(c.x, c.y, h, BlockType.WhiteTrim);
            }
            // North side, east to west.
            for (int i = TowerHalf; i >= -TowerHalf; i--)
            {
                h++;
                PutStep(TowerX + i, TowerZ + a, h, BlockType.WhiteTrim);
                PutStep(TowerX + i, TowerZ + b, h, BlockType.WhiteTrim);
                Put(TowerX + i, h + 1, TowerZ + b + 1, BlockType.PinkPlaster);
                Put(TowerX + i, h, TowerZ + b + 1, BlockType.WhiteTrim);
            }
            foreach (Vector2Int c in Square(TowerX - b, TowerX - a, TowerZ + a, TowerZ + b))
            {
                PutStep(c.x, c.y, h, BlockType.WhiteTrim);
            }
            // West side: two ledges two cells long, two-block gaps between, each a block higher, then the landing.
            int[][] ledges = { new[] { 3, 2 }, new[] { -1, -2 } };
            foreach (int[] ledge in ledges)
            {
                h++;
                foreach (int dz in ledge)
                {
                    PutStep(TowerX - a, TowerZ + dz, h, BlockType.GildedBrick);
                    PutStep(TowerX - b, TowerZ + dz, h, BlockType.GildedBrick);
                    Put(TowerX - a, h - 2, TowerZ + dz, BlockType.WhiteTrim);
                }
            }
            h++;
            foreach (Vector2Int c in Square(TowerX - b, TowerX - a, TowerZ - b, TowerZ - TowerHalf))
            {
                PutStep(c.x, c.y, h, BlockType.WhiteTrim);
            }
            // The last flight up the south side, then a balcony along the rest of it at the terrace's height.
            for (int i = -TowerHalf; i <= TowerHalf; i++)
            {
                h = Mathf.Min(h + 1, TowerTop);
                PutStep(TowerX + i, TowerZ - b, h, BlockType.WhiteTrim);
                PutStep(TowerX + i, TowerZ - a, h, BlockType.WhiteTrim);
                Put(TowerX + i, h + 1, TowerZ - b - 1, BlockType.PinkPlaster);
                Put(TowerX + i, h, TowerZ - b - 1, BlockType.WhiteTrim);
            }
        }

        /// <summary>The terrace, its parapet with an opening on the south, four turrets and the beacon's dais.</summary>
        private void BuildTowerTop()
        {
            int floor = TowerTop;
            for (int x = TowerX - TowerHalf; x <= TowerX + TowerHalf; x++)
            {
                for (int z = TowerZ - TowerHalf; z <= TowerZ + TowerHalf; z++)
                {
                    int ring = TowerRing(x, z);
                    Put(x, floor, z, ring == 2 ? BlockType.GildedBrick : ((x + z) % 2 == 0 ? BlockType.WhiteTrim : BlockType.PinkPlaster));
                    for (int y = floor + 1; y <= floor + 4; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    if (ring == TowerHalf)
                    {
                        bool opening = z == TowerZ - TowerHalf && Mathf.Abs(x - TowerX) <= 1;
                        if (!opening)
                        {
                            Put(x, floor + 1, z, BlockType.WhiteTrim);
                            if ((x + z) % 2 == 0)
                            {
                                Put(x, floor + 2, z, BlockType.WhiteTrim);
                            }
                        }
                    }
                }
            }
            // Turrets in the four corners with slate spires and a lantern finial.
            foreach (int sx in new[] { -1, 1 })
            {
                foreach (int sz in new[] { -1, 1 })
                {
                    int tx = TowerX + sx * (TowerHalf - 1);
                    int tz = TowerZ + sz * (TowerHalf - 1);
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            bool corner = dx != 0 && dz != 0;
                            for (int y = floor + 1; y <= floor + 6; y++)
                            {
                                Put(tx + dx, y, tz + dz, corner ? BlockType.WhiteTrim : (y == floor + 4 && (dx == 0) != (dz == 0) ? BlockType.Window : BlockType.PinkPlaster));
                            }
                            Put(tx + dx, floor + 7, tz + dz, BlockType.WhiteTrim);
                        }
                    }
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        for (int dz = -2; dz <= 2; dz++)
                        {
                            if (Mathf.Abs(dx) == 2 || Mathf.Abs(dz) == 2)
                            {
                                Put(tx + dx, floor + 7, tz + dz, BlockType.Slate);
                            }
                            if (Mathf.Abs(dx) <= 1 && Mathf.Abs(dz) <= 1)
                            {
                                Put(tx + dx, floor + 8, tz + dz, BlockType.Slate);
                            }
                        }
                    }
                    for (int y = floor + 9; y <= floor + 12; y++)
                    {
                        Put(tx, y, tz, BlockType.Slate);
                    }
                    Put(tx, floor + 13, tz, BlockType.GildedBrick);
                    Put(tx, floor + 14, tz, BlockType.Lantern);
                }
            }
            // The beacon's dais, as on level 1's summit.
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    Put(TowerX + dx, floor + 1, TowerZ + dz, dx == 0 && dz == 0 ? BlockType.GildedBrick : BlockType.PaleBrick);
                }
            }
            _layout.Beacon = new Vector3(TowerX + 0.5f, floor + 2, TowerZ + 0.5f);
        }

        // ------------------------------------------------------------------ flowers

        private IEnumerable<object> DecorateBlossomValley()
        {
            for (int x = BlossomLandMinX; x < _v.SizeX; x++)
            {
                if ((x & 3) == 3)
                {
                    yield return null;
                }
                for (int z = 0; z < _v.SizeZ; z++)
                {
                    if (ValleyInside(x, z) <= 0f || _blossomKeepClear.Contains(ColumnKey(x, z)))
                    {
                        continue;
                    }
                    int y = ValleyGround(x, z);
                    BlockType top = _v.Get(x, y, z);
                    if ((top != BlockType.BlossomTurf && top != BlockType.Grass) || _v.Get(x, y + 1, z) != BlockType.Air)
                    {
                        continue;
                    }
                    float patch = Noise.Perlin2(x * 0.12f, z * 0.12f, 1291);
                    float r = Noise.Hash01(x, y, z, 1292);
                    BlockType plant = BlockType.Air;
                    if (patch > 0.15f && r < 0.5f)
                    {
                        float kind = Noise.Perlin2(x * 0.07f, z * 0.07f, 1293);
                        plant = kind > 0.25f ? BlockType.FlowerLilac : (kind < -0.25f ? BlockType.FlowerWhite : BlockType.FlowerPink);
                        if (r < 0.06f)
                        {
                            plant = BlockType.FlowerYellow;
                        }
                    }
                    else if (r < 0.22f)
                    {
                        plant = BlockType.TallGrass;
                    }
                    if (plant != BlockType.Air)
                    {
                        Put(x, y + 1, z, plant);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ layout: route, names, whale, views

        private Vector3 ValleyFeet(Vector2 p)
        {
            int x = Mathf.FloorToInt(p.x);
            int z = Mathf.FloorToInt(p.y);
            return new Vector3(p.x, ValleyGround(x, z) + 1.02f, p.y);
        }

        private void DescribeBlossomClockTower()
        {
            Vector3 beacon = _layout.Beacon;
            _layout.Spawn = _def.start;
            _layout.SpawnYaw = 90f;
            _layout.Finish = _def.finish;
            _layout.FinishYaw = 270f;

            float treeMidW = TreeX + 0.5f - (TreeStairInner + 0.5f);
            float treeMidE = TreeX + 0.5f + (TreeStairInner + 0.5f);
            float treeMidS = TreeZ + 0.5f - (TreeStairInner + 0.5f);
            float treeMidN = TreeZ + 0.5f + (TreeStairInner + 0.5f);
            float towerMidW = TowerX + 0.5f - (TowerBand + 0.5f);
            float towerMidE = TowerX + 0.5f + (TowerBand + 0.5f);
            float towerMidS = TowerZ + 0.5f - (TowerBand + 0.5f);
            float towerMidN = TowerZ + 0.5f + (TowerBand + 0.5f);
            int g = BlossomFlatGround;
            int s = TreeStepsPerSide;
            int t = TowerStepsPerSide;

            var r = _layout.Route;
            r.Add(new RouteWaypoint(_def.start, false, "start"));
            r.Add(new RouteWaypoint(new Vector3(43.5f, BlossomBridgeFloor + 1.02f, BlossomEntryZ + 0.5f), false, "blossom bridge"));
            for (int i = 0; i < BlossomStoneCentres.Length; i++)
            {
                r.Add(new RouteWaypoint(new Vector3(BlossomStoneCentres[i] + 0.5f, BlossomBridgeFloor + 2 + i + 0.02f, BlossomEntryZ + 0.5f), false, "petal stone") { Jump = true });
            }
            r.Add(new RouteWaypoint(ValleyFeet(BlossomRim), false, "valley rim") { Jump = true });
            r.Add(new RouteWaypoint(ValleyFeet(BlossomLane), false, "lane"));
            r.Add(new RouteWaypoint(ValleyFeet(BlossomGate), false, "village gate"));
            r.Add(new RouteWaypoint(ValleyFeet(BlossomSquareStop), false, "village square"));
            r.Add(new RouteWaypoint(new Vector3(treeMidW, g + 1.02f, treeMidS), false, "great tree"));
            r.Add(new RouteWaypoint(new Vector3(treeMidE, g + s + 1.02f, treeMidS), false, "tree stair"));
            r.Add(new RouteWaypoint(new Vector3(treeMidE, g + 2 * s + 1.02f, treeMidN), false, "tree stair"));
            r.Add(new RouteWaypoint(new Vector3(treeMidW, g + 3 * s + 1.02f, treeMidN), false, "tree stair"));
            r.Add(new RouteWaypoint(new Vector3(treeMidW, TreeDeck + 1.02f, treeMidS), false, "tree deck"));
            r.Add(new RouteWaypoint(new Vector3(TreeX + 5.5f, TreeDeck + 1.02f, TreeZ - 5.5f), false, "tree deck"));
            r.Add(new RouteWaypoint(new Vector3(TreeX + 5.5f, TreeDeck + 1.02f, towerMidS), false, "sky bridge"));
            r.Add(new RouteWaypoint(new Vector3(towerMidW, TreeDeck + 1.02f, towerMidS), false, "tower landing"));
            r.Add(new RouteWaypoint(new Vector3(towerMidE, TreeDeck + t + 1.02f, towerMidS), false, "tower stair"));
            r.Add(new RouteWaypoint(new Vector3(towerMidE, TreeDeck + 2 * t + 1.02f, towerMidN), false, "tower stair"));
            r.Add(new RouteWaypoint(new Vector3(towerMidW, TowerCorbelBase + 1.02f, towerMidN), false, "clock gallery"));
            r.Add(new RouteWaypoint(new Vector3(towerMidW, TowerCorbelBase + 2.02f, TowerZ + 3f), false, "clock ledge") { Jump = true });
            r.Add(new RouteWaypoint(new Vector3(towerMidW, TowerCorbelBase + 3.02f, TowerZ - 1f), false, "clock ledge") { Jump = true });
            r.Add(new RouteWaypoint(new Vector3(towerMidW, TowerCorbelBase + 4.02f, towerMidS), false, "west landing") { Jump = true });
            r.Add(new RouteWaypoint(new Vector3(TowerX + 0.5f, TowerTop + 1.02f, towerMidS), false, "last flight"));
            r.Add(new RouteWaypoint(new Vector3(TowerX + 0.5f, TowerTop + 1.02f, TowerZ - 2.5f), false, "terrace"));
            r.Add(new RouteWaypoint(beacon + Vector3.down * 0.5f, false, "beacon"));

            // Places, with the names shown on arrival.
            Vector2 stones = new Vector2(BlossomStoneCentres[1] + 0.5f, BlossomEntryZ + 0.5f);
            _layout.Islands.Add(new IslandSpec { Name = "Petal stones", Center = stones, Top = BlossomBridgeFloor + 2, Radius = 10f, Style = IslandStyle.Meadow, Reachable = true, Checkpoint = r[2].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Blossom valley", Center = BlossomValleyCentre, Top = BlossomFlatGround, Radius = 60f, Style = IslandStyle.Garden, Reachable = true, Checkpoint = r[5].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Village", Center = BlossomSquareCentre, Top = BlossomSquareGround, Radius = 12f, Style = IslandStyle.Garden, Reachable = true, Checkpoint = r[8].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Great tree", Center = new Vector2(TreeX + 0.5f, TreeZ + 0.5f), Top = TreeDeck, Radius = 8f, Style = IslandStyle.Garden, Reachable = true, Checkpoint = r[13].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Clock tower", Center = new Vector2(TowerX + 0.5f, TowerZ + 0.5f), Top = TowerTop, Radius = 9f, Style = IslandStyle.Summit, Reachable = true, Checkpoint = _def.finish });
            _layout.Banners["Petal stones"] = ("The petal stones", "Three hops to the blossom valley");
            _layout.Banners["Blossom valley"] = ("The blossom valley", "Where the petals never stop falling");
            _layout.Banners["Village"] = ("Rosewick", "A village of painted cottages");
            _layout.Banners["Great tree"] = ("The great blossom", "A house in the branches");
            _layout.Banners["Clock tower"] = ("The clock tower", "Climb past the hours to the top");
            _layout.PlaceHints.Add(new PlaceHint { Id = "clock-ledges", Island = "Clock tower", MinHeight = TowerCorbelBase - 1f, Text = "Hop along the golden ledges past the clock" });

            for (int i = 0; i < 3; i++)
            {
                Vector2 p = BlossomSquareCentre + new Vector2(-9f + i * 3f, 10f + i);
                _layout.CreatureSpawns.Add(ValleyFeet(p) + Vector3.up * 0.03f);
            }

            // The whale rises in the east, circles the valley high above the tower and dives again in the south.
            _layout.WhaleLoop = new[]
            {
                new Vector3(300f, -90f, 150f),
                new Vector3(240f, 60f, 180f),
                new Vector3(175f, 112f, 205f),
                new Vector3(85f, 122f, 190f),
                new Vector3(40f, 108f, 130f),
                new Vector3(62f, 116f, 30f),
                new Vector3(140f, 132f, 0f),
                new Vector3(232f, 98f, 40f),
                new Vector3(300f, -90f, 60f)
            };
            _layout.WhaleTitlePath = new[]
            {
                new Vector3(30f, 104f, 175f),
                new Vector3(92f, 112f, 150f),
                new Vector3(170f, 114f, 80f),
                new Vector3(236f, 92f, 10f),
                new Vector3(320f, 70f, -60f)
            };
            _layout.WhaleShotPoint = 3;
            _layout.WhaleShotLook = _layout.WhaleLoop[3];

            Vector3 towerTop = new Vector3(TowerX + 0.5f, TowerTop + 4f, TowerZ + 0.5f);
            AddView("approach", r[1].Position, towerTop + Vector3.down * 24f);
            AddView("petal-stones", r[1].Position, ValleyFeet(BlossomRim) + Vector3.up * 2f);
            AddView("valley", r[5].Position, towerTop + Vector3.down * 20f);
            AddView("stream-bridge", r[6].Position, ValleyFeet(new Vector2(StreamX(110), 110f)));
            AddView("village", r[8].Position, ValleyFeet(BlossomSquareCentre + new Vector2(-8f, 6f)) + Vector3.up * 2f);
            AddView("great-tree", ValleyFeet(new Vector2(96.5f, 98.5f)), new Vector3(TreeX + 0.5f, TreeDeck - 4f, TreeZ + 0.5f));
            AddView("tree-deck", r[14].Position, new Vector3(TowerX + 0.5f, TreeDeck + 14f, TowerZ + 0.5f));
            AddView("clock-ledges", r[19].Position, new Vector3(towerMidW, TowerCorbelBase + 2f, TowerZ - 4f));
            AddView("summit", _def.finish, ValleyFeet(BlossomSquareCentre));
            AddView("night", r[15].Position, towerTop, 0.86f);
            AddView("whale", r[15].Position, _layout.WhaleShotLook, kind: ViewKind.Whale);
            AddView("tuft", r[8].Position, ValleyFeet(BlossomSquareCentre + new Vector2(-6f, 10f)), kind: ViewKind.Tuft);
        }
    }
}
