using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// Level 5, the glass garden, the last level (concept: docs/level-plan.md, references in reference/concept/builds
    /// and reference/concept/levels/005/refs). From the top of level 4's summit tower a bridge leads onto the walls of
    /// an old city of orange roofs. Along the south wall, over three broken gaps, up a stair onto the arena's ring and
    /// round it, a drop onto the market hall's roof and along the east wall to a glass bridge into the greenhouse: a
    /// glass dome on iron ribs full of jungle. Inside, a drop to the boardwalks over the ponds, a lift up to the giant
    /// tree's deck, a chain up its trunk and a second lift up through the dome's crown to the cupola with the beacon.
    /// The main skill is timing: lifts that keep their own timetable. All numbers are in the region's own coordinates.
    /// </summary>
    public sealed partial class WorldGenerator
    {
        // ------------------------------------------------------------------ layout numbers

        private const int GardenTowerFloor = 40;            // level 4's summit platform, which the bridge leaves from
        private const int GardenBridgeFromX = 29;
        private const int GardenBridgeZ = 42;               // the bridge's rows are z 42 and 43

        // The walled city: ground 30, walls three thick with their walk on top at 40.
        private const int CityGround = 30;
        private const int CityWallTop = 40;
        private const int CityX0 = 56;
        private const int CityX1 = 144;
        private const int CityZ0 = 34;
        private const int CityZ1 = 146;
        private static readonly int[] WallGaps = { 74, 86 };         // each three blocks wide in the south wall
        private const int InnerStairX = 107;                // a stair up the inside of the south wall, x 107..116

        // The arena: marble seats rising to a ring walk at 46 (feet 47).
        private static readonly Vector2 ArenaCentre = new Vector2(100.5f, 72.5f);
        private const float ArenaField = 12f;
        private const float ArenaRingInner = 21f;
        private const float ArenaRingOuter = 24f;
        private const int ArenaRingTop = 46;
        private const int ArenaStairX0 = 99;
        private const int ArenaStairX1 = 101;

        private static readonly RectInt MarketHall = new RectInt(126, 66, 12, 13);
        private const int MarketRoof = 41;

        // The greenhouse: a glass sphere cap on the garden island (ground 32).
        private static readonly Vector3 DomeCentre = new Vector3(185.5f, 34f, 90.5f);
        private const float DomeRadius = 30f;
        private const int GardenGround = 32;
        private const int GlassBridgeToX = 157;
        private const int BalconyX0 = 158;
        private const int BalconyX1 = 163;
        private const int BoardwalkY = 33;
        private static readonly RectInt[] Boardwalks =
        {
            new RectInt(164, 89, 13, 3), new RectInt(174, 89, 3, 9), new RectInt(174, 95, 14, 3)
        };

        // The giant tree, its two decks, and the lifts.
        private static readonly Vector2Int TreeTrunk = new Vector2Int(195, 95);   // 3 x 3 from here
        private const int TreeDeckLow = 46;
        private const int TreeDeckHigh = 55;
        private const int TreeChainX = 194;
        private const int TreeChainZ = 96;
        private static readonly RectInt HighWalkA = new RectInt(184, 95, 8, 3);
        private static readonly RectInt HighWalkB = new RectInt(184, 92, 3, 3);
        private static readonly Vector2Int LiftOneCorner = new Vector2Int(188, 95);
        private static readonly Vector2Int LiftTwoCorner = new Vector2Int(184, 89);
        private const int CupolaFloor = 65;
        private const float CupolaRadius = 6.5f;

        private IEnumerable<object> GenerateGlassGarden()
        {
            GardenBridge();
            foreach (object step in GardenIslands())
            {
                yield return step;
            }
            foreach (object step in CityWalls())
            {
                yield return step;
            }
            foreach (object step in Arena())
            {
                yield return step;
            }
            MarketHallAndWalkway();
            yield return null;
            foreach (object step in CityHouses())
            {
                yield return step;
            }
            foreach (object step in GlassDome())
            {
                yield return step;
            }
            GreenhouseWalks();
            yield return null;
            GiantJungleTree();
            yield return null;
            Cupola();
            yield return null;
            foreach (object step in JungleAndPonds())
            {
                yield return step;
            }
            DescribeGlassGarden();
            foreach (object step in _v.RebuildEmittersAndHeightSteps())
            {
                yield return step;
            }
        }

        // ------------------------------------------------------------------ the land

        /// <summary>The top of the land at a column: 30 in the city, 32 in the garden, or -1 off the islands.</summary>
        private static int GardenLandTop(int x, int z)
        {
            float px = x + 0.5f;
            float pz = z + 0.5f;
            // The city: a rounded rectangle a few blocks outside its walls.
            float cx = Mathf.Max(0f, Mathf.Max(CityX0 - 5f - px, px - CityX1 - 4f));
            float cz = Mathf.Max(0f, Mathf.Max(CityZ0 - 5f - pz, pz - CityZ1 - 5f));
            if (cx * cx + cz * cz < 16f)
            {
                return CityGround;
            }
            float dx = px - DomeCentre.x;
            float dz = pz - DomeCentre.z;
            return dx * dx + dz * dz < (DomeRadius + 4f) * (DomeRadius + 4f) ? GardenGround : -1;
        }

        /// <summary>How far in from the land's edge a column lies, for the depth of the rock under it.</summary>
        private static float GardenInside(int x, int z)
        {
            float px = x + 0.5f;
            float pz = z + 0.5f;
            float city = Mathf.Min(Mathf.Min(px - (CityX0 - 9f), CityX1 + 8f - px), Mathf.Min(pz - (CityZ0 - 9f), CityZ1 + 9f - pz));
            float garden = DomeRadius + 4f - Vector2.Distance(new Vector2(px, pz), new Vector2(DomeCentre.x, DomeCentre.z));
            return Mathf.Max(city, garden);
        }

        private IEnumerable<object> GardenIslands()
        {
            for (int x = 1; x < _v.SizeX - 1; x++)
            {
                if ((x & 1) == 1)
                {
                    yield return null;
                }
                for (int z = 1; z < _v.SizeZ - 1; z++)
                {
                    int top = GardenLandTop(x, z);
                    if (top < 0)
                    {
                        continue;
                    }
                    float inside = Mathf.Clamp01(GardenInside(x, z) / 30f);
                    int depth = 3 + Mathf.RoundToInt(28f * Mathf.Sqrt(inside) + Noise.Perlin2(x * 0.12f, z * 0.12f, 1501) * 3f);
                    for (int y = Mathf.Max(1, top - depth); y <= top; y++)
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
                            b = (y + (int)(Noise.Perlin2(x * 0.07f, z * 0.07f, 1502) * 3f)) % 7 == 0 ? BlockType.StrataCream : BlockType.Stone;
                        }
                        Put(x, y, z, b);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ from level 4's tower

        /// <summary>A stone bridge with lantern posts from the summit tower's east rim to the city's west wall.</summary>
        private void GardenBridge()
        {
            for (int x = GardenBridgeFromX; x < CityX0; x++)
            {
                for (int z = GardenBridgeZ; z <= GardenBridgeZ + 1; z++)
                {
                    Put(x, GardenTowerFloor, z, BlockType.CreamStone);
                    Put(x, GardenTowerFloor - 1, z, BlockType.DarkIron);
                }
                foreach (int z in new[] { GardenBridgeZ - 1, GardenBridgeZ + 2 })
                {
                    Put(x, GardenTowerFloor, z, BlockType.CreamStone);
                    if (x > GardenBridgeFromX)
                    {
                        Put(x, GardenTowerFloor + 1, z, (x - GardenBridgeFromX) % 6 == 3 ? BlockType.Lantern : BlockType.CreamStone);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ the walled city

        private static bool InWallGap(int x)
        {
            foreach (int g in WallGaps)
            {
                if (x >= g && x <= g + 2)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Cream stone walls round the city with crenels on their outer edge, broken in two places along the south
        /// wall, and towers with orange roofs at three corners (the south-west one, where the route turns, is open).
        /// </summary>
        private IEnumerable<object> CityWalls()
        {
            for (int x = CityX0; x <= CityX1; x++)
            {
                for (int z = CityZ0; z <= CityZ1; z++)
                {
                    bool south = z <= CityZ0 + 2;
                    bool north = z >= CityZ1 - 2;
                    bool west = x <= CityX0 + 2;
                    bool east = x >= CityX1 - 2;
                    if (!south && !north && !west && !east)
                    {
                        continue;
                    }
                    bool broken = south && !west && !east && InWallGap(x);
                    int top = broken ? CityWallTop - 6 - (int)(Noise.Hash01(x, 0, z, 1511) * 3f) : CityWallTop;
                    for (int y = CityGround - 2; y <= top; y++)
                    {
                        BlockType b = y == top && !broken ? BlockType.CreamStone : ((y + x + z) % 5 == 0 ? BlockType.PaleBrick : BlockType.CreamStone);
                        Put(x, y, z, b);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                    bool outer = (south && z == CityZ0) || (north && z == CityZ1) || (west && x == CityX0) || (east && x == CityX1);
                    bool gate = (west && z >= GardenBridgeZ - 1 && z <= GardenBridgeZ + 2) || (east && z >= GardenBridgeDoorZ0 - 1 && z <= GardenBridgeDoorZ0 + 3);
                    if (outer && !broken && !gate && ((x + z) & 1) == 0)
                    {
                        Put(x, CityWallTop + 1, z, BlockType.CreamStone);
                    }
                }
                if ((x & 7) == 0)
                {
                    yield return null;
                }
            }
            // A stair inside the south wall, from the street up to the wall walk, for anyone who falls into the city.
            for (int x = InnerStairX; x <= InnerStairX + 9; x++)
            {
                int top = CityWallTop - (x - InnerStairX);
                for (int z = CityZ0 + 3; z <= CityZ0 + 4; z++)
                {
                    for (int y = CityGround; y <= top; y++)
                    {
                        Put(x, y, z, y == top ? BlockType.PaleBrick : BlockType.CreamStone);
                    }
                    for (int y = top + 1; y <= top + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                    _blossomKeepClear.Add(ColumnKey(x, z + 2));
                }
            }
            // Rubble at the foot of each break.
            foreach (int g in WallGaps)
            {
                for (int x = g - 1; x <= g + 3; x++)
                {
                    for (int z = CityZ0 - 2; z <= CityZ0 + 4; z++)
                    {
                        if (Noise.Hash01(x, 1, z, 1512) < 0.35f && _v.Get(x, CityGround + 1, z) == BlockType.Air)
                        {
                            Put(x, CityGround + 1, z, BlockType.CreamStone);
                        }
                    }
                }
            }
            // Corner towers: north-west, north-east and south-east.
            foreach (var (tx, tz) in new[] { (CityX0 - 2, CityZ1 - 4), (CityX1 - 4, CityZ1 - 4), (CityX1 - 4, CityZ0 - 2) })
            {
                for (int x = tx; x < tx + 7; x++)
                {
                    for (int z = tz; z < tz + 7; z++)
                    {
                        bool edge = x == tx || x == tx + 6 || z == tz || z == tz + 6;
                        for (int y = CityGround - 2; y <= CityWallTop + 6; y++)
                        {
                            Put(x, y, z, edge || y == CityWallTop + 6 ? BlockType.CreamStone : BlockType.Air);
                        }
                        if (edge && (y0Window(x, z, tx, tz)))
                        {
                            Put(x, CityWallTop + 3, z, BlockType.Window);
                        }
                    }
                }
                for (int k = 0; k <= 4; k++)
                {
                    for (int x = tx - 1 + k; x <= tx + 7 - k; x++)
                    {
                        for (int z = tz - 1 + k; z <= tz + 7 - k; z++)
                        {
                            bool shell = x == tx - 1 + k || x == tx + 7 - k || z == tz - 1 + k || z == tz + 7 - k;
                            if (shell)
                            {
                                Put(x, CityWallTop + 7 + k, z, BlockType.OrangeTile);
                            }
                        }
                    }
                }
                Put(tx + 3, CityWallTop + 12, tz + 3, BlockType.OrangeTile);
                yield return null;
            }
        }

        private static bool y0Window(int x, int z, int tx, int tz)
        {
            return (x == tx + 3 && (z == tz || z == tz + 6)) || (z == tz + 3 && (x == tx || x == tx + 6));
        }

        private static float ArenaRadius(int x, int z)
        {
            return Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), ArenaCentre);
        }

        /// <summary>
        /// The arena: a sand field, marble tiers of seats rising all round, and an outer ring three blocks thick with
        /// two rows of arched recesses and a walk on top behind a crenelled parapet. A stair climbs to the ring from the
        /// south wall, and the parapet is open there and on the east side, above the market hall.
        /// </summary>
        private IEnumerable<object> Arena()
        {
            int r = Mathf.CeilToInt(ArenaRingOuter) + 1;
            int cx = Mathf.FloorToInt(ArenaCentre.x);
            int cz = Mathf.FloorToInt(ArenaCentre.y);
            for (int x = cx - r; x <= cx + r; x++)
            {
                for (int z = cz - r; z <= cz + r; z++)
                {
                    float d = ArenaRadius(x, z);
                    if (d >= ArenaRingOuter + 0.9f)
                    {
                        continue;
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                    float angle = Mathf.Atan2(z + 0.5f - ArenaCentre.y, x + 0.5f - ArenaCentre.x) * Mathf.Rad2Deg;
                    if (d < ArenaField)
                    {
                        Put(x, CityGround, z, BlockType.Sand);
                        continue;
                    }
                    if (d < ArenaRingInner)
                    {
                        // Seats a block up per block out, so they can be climbed back to the ring's foot.
                        int seat = CityGround + 1 + Mathf.FloorToInt(d - ArenaField);
                        bool aisle = Mathf.Repeat(angle, 45f) < 2.5f;
                        for (int y = CityGround; y <= seat; y++)
                        {
                            Put(x, y, z, y == seat ? (aisle ? BlockType.CreamStone : BlockType.Marble) : BlockType.CreamStone);
                        }
                        continue;
                    }
                    if (d < ArenaRingOuter)
                    {
                        bool outerFace = d >= ArenaRingOuter - 1f;
                        float arc = Mathf.Repeat(angle * 22f / 360f * Mathf.PI * 2f, Mathf.PI * 2f);
                        for (int y = CityGround; y <= ArenaRingTop; y++)
                        {
                            // Two rows of arched recesses: full width below, narrower in their top row for the curve.
                            bool row = (y >= 32 && y <= 36) || (y >= 39 && y <= 43);
                            bool archTop = y == 36 || y == 43;
                            bool recess = outerFace && row && Mathf.Abs(arc - Mathf.PI) < (archTop ? 1.0f : 1.7f);
                            BlockType b = y == ArenaRingTop ? BlockType.Marble : (y == 37 || y == 44 ? BlockType.PaleBrick : BlockType.CreamStone);
                            Put(x, y, z, recess ? BlockType.Air : b);
                        }
                        continue;
                    }
                    // The parapet, open over the south stair and the east drop (gates are cut below).
                    bool openSouth = Mathf.Abs(Mathf.DeltaAngle(angle, -90f)) < 9f;
                    bool openEast = Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) < 9f;
                    if (!openSouth && !openEast && ((x + z) & 1) == 0)
                    {
                        for (int y = CityGround; y <= ArenaRingTop + 1; y++)
                        {
                            Put(x, y, z, BlockType.CreamStone);
                        }
                    }
                }
                if ((x & 3) == 0)
                {
                    yield return null;
                }
            }
            // Gates through the ring at ground level to the north, east and west, so a fall into the arena can walk out.
            foreach (float gate in new[] { 0f, 90f, 180f })
            {
                for (int x = cx - r; x <= cx + r; x++)
                {
                    for (int z = cz - r; z <= cz + r; z++)
                    {
                        float d = ArenaRadius(x, z);
                        float angle = Mathf.Atan2(z + 0.5f - ArenaCentre.y, x + 0.5f - ArenaCentre.x) * Mathf.Rad2Deg;
                        float across = Mathf.Abs(Mathf.Sin(Mathf.DeltaAngle(angle, gate) * Mathf.Deg2Rad)) * d;
                        if (d < ArenaField || d > ArenaRingOuter + 1f || across > 1.6f || Mathf.Abs(Mathf.DeltaAngle(angle, gate)) > 45f)
                        {
                            continue;
                        }
                        Put(x, CityGround, z, BlockType.CreamStone);
                        for (int y = CityGround + 1; y <= CityGround + 4; y++)
                        {
                            Put(x, y, z, BlockType.Air);
                        }
                    }
                }
            }
            // The stair from the south wall: one block up per block north, then flat to the ring.
            int ringEdge = Mathf.FloorToInt(ArenaCentre.y - ArenaRingInner);
            for (int z = CityZ0 + 3; z <= ringEdge; z++)
            {
                int top = Mathf.Min(CityWallTop + 1 + (z - (CityZ0 + 3)), ArenaRingTop);
                for (int x = ArenaStairX0 - 1; x <= ArenaStairX1 + 1; x++)
                {
                    bool side = x < ArenaStairX0 || x > ArenaStairX1;
                    for (int y = CityGround; y <= top; y++)
                    {
                        Put(x, y, z, y == top ? (side ? BlockType.CreamStone : BlockType.Marble) : BlockType.CreamStone);
                    }
                    for (int y = top + 1; y <= top + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    if (side && (z & 1) == 0)
                    {
                        Put(x, top + 1, z, BlockType.CreamStone);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            // Banners of orange cloth hang from the ring between the recesses, and lanterns stand on the parapet.
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f + 0.2f;
                int x = Mathf.FloorToInt(ArenaCentre.x + Mathf.Cos(a) * (ArenaRingOuter - 0.5f));
                int z = Mathf.FloorToInt(ArenaCentre.y + Mathf.Sin(a) * (ArenaRingOuter - 0.5f));
                if (_v.Get(x, ArenaRingTop + 1, z) == BlockType.CreamStone)
                {
                    Put(x, ArenaRingTop + 2, z, BlockType.Lantern);
                }
            }
        }

        /// <summary>A cream stone market hall with arched openings and a flat roof, and a plank walk to the east wall.</summary>
        private void MarketHallAndWalkway()
        {
            for (int x = MarketHall.xMin; x < MarketHall.xMax; x++)
            {
                for (int z = MarketHall.yMin; z < MarketHall.yMax; z++)
                {
                    bool edgeX = x == MarketHall.xMin || x == MarketHall.xMax - 1;
                    bool edgeZ = z == MarketHall.yMin || z == MarketHall.yMax - 1;
                    for (int y = CityGround; y < MarketRoof; y++)
                    {
                        BlockType b = BlockType.Air;
                        if (y == CityGround)
                        {
                            b = BlockType.CreamStone;
                        }
                        else if (edgeX && edgeZ)
                        {
                            b = BlockType.PaleBrick;
                        }
                        else if (edgeX || edgeZ)
                        {
                            int along = edgeX ? z - MarketHall.yMin : x - MarketHall.xMin;
                            bool arch = y <= CityGround + 4 && along % 4 != 0;
                            b = arch ? BlockType.Air : (y == MarketRoof - 1 ? BlockType.PaleBrick : BlockType.CreamStone);
                        }
                        Put(x, y, z, b);
                    }
                    Put(x, MarketRoof, z, BlockType.CreamStone);
                    bool parapet = (edgeZ || x == MarketHall.xMax - 1) && !(x == MarketHall.xMax - 1 && z >= 71 && z <= 73);
                    if (parapet && ((x + z) & 1) == 0)
                    {
                        Put(x, MarketRoof + 1, z, BlockType.OrangeTile);
                    }
                    for (int y = MarketRoof + 1 + (parapet ? 1 : 0); y <= MarketRoof + 4; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            // Stalls under the hall.
            for (int x = MarketHall.xMin + 2; x < MarketHall.xMax - 2; x += 3)
            {
                Put(x, CityGround + 1, MarketHall.yMin + 3, BlockType.Planks);
                Put(x, CityGround + 1, MarketHall.yMax - 4, BlockType.Planks);
                Put(x, CityGround + 2, MarketHall.yMin + 3, (x & 1) == 0 ? BlockType.FlowerYellow : BlockType.FlowerRed);
            }
            for (int x = MarketHall.xMax; x < CityX1 - 2; x++)
            {
                for (int z = 71; z <= 73; z++)
                {
                    Put(x, CityWallTop, z, BlockType.Planks);
                    Put(x, CityWallTop - 1, z, BlockType.DarkIron);
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
        }

        /// <summary>
        /// Houses of cream stone and pale brick with orange roofs in a grid of streets, leaving room round the arena,
        /// the market hall, the stair and inside the walls.
        /// </summary>
        private IEnumerable<object> CityHouses()
        {
            BlockType[] walls = { BlockType.CreamStone, BlockType.WhiteTrim, BlockType.PaleBrick, BlockType.CreamStone };
            var style = new CottageStyle
            {
                Ground = (x, z) => CityGround,
                Footing = BlockType.CreamStone,
                Post = BlockType.Timber,
                Trim = BlockType.WhiteTrim,
                Floor = CityGround
            };
            // Streets of cream paving between the lots.
            for (int x = CityX0 + 3; x < CityX1 - 2; x++)
            {
                for (int z = CityZ0 + 3; z < CityZ1 - 2; z++)
                {
                    bool street = (x - 62) % 10 >= 7 || (z - 42) % 10 >= 7;
                    if (street && _v.Get(x, CityGround, z) == BlockType.Grass)
                    {
                        Put(x, CityGround, z, (x * 3 + z) % 5 == 0 ? BlockType.PaleBrick : BlockType.CreamStone);
                    }
                }
            }
            yield return null;
            int index = 0;
            for (int lx = 62; lx + 7 <= CityX1 - 4; lx += 10)
            {
                for (int lz = 42; lz + 7 <= CityZ1 - 4; lz += 10)
                {
                    var lot = new RectInt(lx, lz, 7, 7);
                    if (LotBlocked(lot) || Noise.Hash01(lx, 0, lz, 1521) < 0.12f)
                    {
                        continue;
                    }
                    BuildCottage(lot, walls[index % walls.Length], BlockType.OrangeTile, ((lx + lz) / 10) % 2 == 0, index, style);
                    index++;
                    if (index % 4 == 0)
                    {
                        yield return null;
                    }
                }
            }
            // Lantern posts at the street corners.
            for (int x = 69; x < CityX1 - 4; x += 20)
            {
                for (int z = 49; z < CityZ1 - 4; z += 20)
                {
                    if (!_blossomKeepClear.Contains(ColumnKey(x, z)) && _v.Get(x, CityGround + 1, z) == BlockType.Air)
                    {
                        PutLanternPost(x, CityGround + 1, z, 2, BlockType.DarkIron);
                    }
                }
            }
        }

        private bool LotBlocked(RectInt lot)
        {
            for (int x = lot.xMin - 1; x <= lot.xMax; x++)
            {
                for (int z = lot.yMin - 1; z <= lot.yMax; z++)
                {
                    if (_blossomKeepClear.Contains(ColumnKey(x, z)) || ArenaRadius(x, z) < ArenaRingOuter + 3f)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ the greenhouse

        private static float DomeDistance(int x, int y, int z)
        {
            return Vector3.Distance(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), DomeCentre);
        }

        private static bool InLiftShaft(int x, int z, Vector2Int corner)
        {
            return x >= corner.x && x < corner.x + 3 && z >= corner.y && z < corner.y + 3;
        }

        /// <summary>
        /// The dome: a glass shell one block thick on a cream stone base, with dark iron ribs every 30 degrees and two
        /// rings round it, a door on the west side for the glass bridge, and the lift's oculus at its crown.
        /// </summary>
        private IEnumerable<object> GlassDome()
        {
            int r = Mathf.CeilToInt(DomeRadius) + 1;
            for (int x = (int)DomeCentre.x - r; x <= (int)DomeCentre.x + r; x++)
            {
                for (int z = (int)DomeCentre.z - r; z <= (int)DomeCentre.z + r; z++)
                {
                    for (int y = GardenGround + 1; y <= (int)(DomeCentre.y + DomeRadius) + 1; y++)
                    {
                        float d = DomeDistance(x, y, z);
                        if (d > DomeRadius || d <= DomeRadius - 1.1f)
                        {
                            continue;
                        }
                        float flat = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), new Vector2(DomeCentre.x, DomeCentre.z));
                        float angle = Mathf.Atan2(z + 0.5f - DomeCentre.z, x + 0.5f - DomeCentre.x) * Mathf.Rad2Deg;
                        float ribWidth = flat > 1f ? 0.6f / flat * Mathf.Rad2Deg : 360f;
                        bool rib = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 30f) * 30f)) < ribWidth;
                        bool ring = y == 44 || y == 54;
                        BlockType b = y <= GardenGround + 2 ? BlockType.CreamStone : (rib || ring ? BlockType.DarkIron : BlockType.Glass);
                        Put(x, y, z, b);
                    }
                }
                if ((x & 3) == 0)
                {
                    yield return null;
                }
            }
            // The door, and the oculus over the second lift.
            for (int x = GlassBridgeToX - 4; x <= GlassBridgeToX + 1; x++)
            {
                for (int z = GardenBridgeDoorZ0; z <= GardenBridgeDoorZ0 + 2; z++)
                {
                    for (int y = CityWallTop + 1; y <= CityWallTop + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                }
            }
            for (int x = LiftTwoCorner.x; x < LiftTwoCorner.x + 3; x++)
            {
                for (int z = LiftTwoCorner.y; z < LiftTwoCorner.y + 3; z++)
                {
                    for (int y = TreeDeckHigh; y <= CupolaFloor + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                }
            }
        }

        private const int GardenBridgeDoorZ0 = 89;

        /// <summary>
        /// The glass bridge from the east wall, the balcony inside the door, the boardwalks over the ponds on iron
        /// posts, and the walks up in the tree, all clear of the lift shafts.
        /// </summary>
        private void GreenhouseWalks()
        {
            for (int x = CityX1 + 1; x <= GlassBridgeToX; x++)
            {
                for (int z = GardenBridgeDoorZ0 - 1; z <= GardenBridgeDoorZ0 + 3; z++)
                {
                    bool rail = z == GardenBridgeDoorZ0 - 1 || z == GardenBridgeDoorZ0 + 3;
                    Put(x, CityWallTop, z, rail ? BlockType.DarkIron : BlockType.Marble);
                    if (rail && DomeDistance(x, CityWallTop + 1, z) > DomeRadius)
                    {
                        Put(x, CityWallTop + 1, z, BlockType.Glass);
                    }
                }
                Put(x, CityWallTop - 1, GardenBridgeDoorZ0 + 1, BlockType.DarkIron);
            }
            // A stair from the garden ground up to the glass bridge's north side, for anyone who falls off the dome.
            for (int x = CityX1 + 2; x <= CityX1 + 10; x++)
            {
                int top = CityWallTop - (x - (CityX1 + 2));
                for (int z = GardenBridgeDoorZ0 + 4; z <= GardenBridgeDoorZ0 + 5; z++)
                {
                    for (int y = CityGround - 2; y <= top; y++)
                    {
                        Put(x, y, z, y == top ? BlockType.Marble : BlockType.CreamStone);
                    }
                    for (int y = top + 1; y <= top + 3; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                }
            }
            Put(CityX1 + 2, CityWallTop + 1, GardenBridgeDoorZ0 + 3, BlockType.Air);
            for (int x = BalconyX0; x <= BalconyX1; x++)
            {
                for (int z = GardenBridgeDoorZ0 - 2; z <= GardenBridgeDoorZ0 + 4; z++)
                {
                    bool rail = z == GardenBridgeDoorZ0 - 2 || z == GardenBridgeDoorZ0 + 4;
                    Put(x, CityWallTop, z, BlockType.Planks);
                    if (rail)
                    {
                        Put(x, CityWallTop + 1, z, BlockType.DarkIron);
                    }
                    for (int y = CityWallTop + 1 + (rail ? 1 : 0); y <= CityWallTop + 4; y++)
                    {
                        Put(x, y, z, BlockType.Air);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
            for (int y = GardenGround + 1; y < CityWallTop; y++)
            {
                Put(BalconyX0, y, GardenBridgeDoorZ0 - 2, BlockType.DarkIron);
                Put(BalconyX0, y, GardenBridgeDoorZ0 + 4, BlockType.DarkIron);
            }
            foreach (RectInt walk in Boardwalks)
            {
                Walk(walk, BoardwalkY, 1);
            }
            Walk(HighWalkA, TreeDeckHigh, 0);
            Walk(HighWalkB, TreeDeckHigh, 0);
        }

        /// <summary>Planks on a floor height with headroom above, iron posts down to the ground every few blocks.</summary>
        private void Walk(RectInt area, int y, int postsEvery)
        {
            for (int x = area.xMin; x < area.xMax; x++)
            {
                for (int z = area.yMin; z < area.yMax; z++)
                {
                    // Leave the shafts open only where a lift travels: the high walk passes over the first lift's top.
                    if ((InLiftShaft(x, z, LiftOneCorner) && y <= TreeDeckLow + 3) || (InLiftShaft(x, z, LiftTwoCorner) && y >= TreeDeckHigh))
                    {
                        continue;
                    }
                    Put(x, y, z, BlockType.Planks);
                    for (int k = 1; k <= 3; k++)
                    {
                        Put(x, y + k, z, BlockType.Air);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                    bool corner = (x == area.xMin || x == area.xMax - 1) && (z == area.yMin || z == area.yMax - 1);
                    if (postsEvery > 0 && corner)
                    {
                        for (int py = y - 1; py > GardenGround - 2 && !Blocks.IsSolid(_v.Get(x, py, z)); py--)
                        {
                            Put(x, py, z, BlockType.DarkIron);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// The giant tree: a trunk three blocks across up into a crown of jungle leaves under the glass, a low deck
        /// beside the first lift's top and a high deck above it, joined by a chain down the trunk's west side.
        /// </summary>
        private void GiantJungleTree()
        {
            Vector2 centre = new Vector2(TreeTrunk.x + 1.5f, TreeTrunk.y + 1.5f);
            int crownY = 61;
            for (int x = TreeTrunk.x - 7; x <= TreeTrunk.x + 9; x++)
            {
                for (int z = TreeTrunk.y - 7; z <= TreeTrunk.y + 9; z++)
                {
                    for (int y = crownY - 3; y <= crownY + 4; y++)
                    {
                        float d = new Vector3(x + 0.5f - centre.x, (y - crownY) * 1.6f, z + 0.5f - centre.y).magnitude;
                        if (d < 7f + Noise.Perlin3(x * 0.4f, y * 0.4f, z * 0.4f, 1531) * 1.5f && DomeDistance(x, y, z) < DomeRadius - 1.5f)
                        {
                            Put(x, y, z, BlockType.JungleLeaves);
                        }
                    }
                }
            }
            for (int x = TreeTrunk.x; x < TreeTrunk.x + 3; x++)
            {
                for (int z = TreeTrunk.y; z < TreeTrunk.y + 3; z++)
                {
                    for (int y = GardenGround - 1; y <= crownY; y++)
                    {
                        Put(x, y, z, BlockType.Log);
                    }
                }
            }
            Deck(centre, 5.6f, TreeDeckLow, false);
            Deck(centre, 4.6f, TreeDeckHigh, true);
            ChainColumn(TreeChainX, TreeChainZ, TreeDeckLow + 1, TreeDeckHigh);
        }

        /// <summary>A round plank deck round the trunk with an iron rim, leaving the chain's hole when asked.</summary>
        private void Deck(Vector2 centre, float radius, int y, bool chainHole)
        {
            int r = Mathf.CeilToInt(radius);
            for (int x = (int)centre.x - r - 1; x <= (int)centre.x + r; x++)
            {
                for (int z = (int)centre.y - r - 1; z <= (int)centre.y + r; z++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), centre);
                    bool trunk = x >= TreeTrunk.x && x < TreeTrunk.x + 3 && z >= TreeTrunk.y && z < TreeTrunk.y + 3;
                    if (d > radius || trunk || (chainHole && x == TreeChainX && z == TreeChainZ) || InLiftShaft(x, z, LiftOneCorner))
                    {
                        continue;
                    }
                    Put(x, y, z, d > radius - 1f ? BlockType.DarkIron : BlockType.Planks);
                    for (int k = 1; k <= 3; k++)
                    {
                        Put(x, y + k, z, BlockType.Air);
                    }
                    _blossomKeepClear.Add(ColumnKey(x, z));
                }
            }
        }

        /// <summary>The cupola on the dome's crown: a marble floor round the oculus, pillars, a small glass cap and the beacon.</summary>
        private void Cupola()
        {
            Vector2 c = new Vector2(DomeCentre.x, DomeCentre.z);
            int r = Mathf.CeilToInt(CupolaRadius);
            for (int x = (int)c.x - r - 1; x <= (int)c.x + r; x++)
            {
                for (int z = (int)c.y - r - 1; z <= (int)c.y + r; z++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), c);
                    if (d > CupolaRadius || InLiftShaft(x, z, LiftTwoCorner))
                    {
                        continue;
                    }
                    Put(x, CupolaFloor, z, d > CupolaRadius - 1f ? BlockType.DarkIron : BlockType.Marble);
                    Put(x, CupolaFloor - 1, z, BlockType.CreamStone);
                }
            }
            // Pillars at the four diagonals, and a glass cap with an iron rim over them, clear of the lift.
            const int capY = CupolaFloor + 6;
            foreach (var (dx, dz) in new[] { (-4, -4), (4, -4), (-4, 4), (4, 4) })
            {
                for (int y = CupolaFloor + 1; y < capY; y++)
                {
                    Put((int)c.x + dx, y, (int)c.y + dz, BlockType.Marble);
                }
            }
            for (int x = (int)c.x - 5; x <= (int)c.x + 5; x++)
            {
                for (int z = (int)c.y - 5; z <= (int)c.y + 5; z++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), c);
                    if (d > 5.5f)
                    {
                        continue;
                    }
                    int y = capY + (d < 2.5f ? 2 : (d < 4.2f ? 1 : 0));
                    Put(x, y, z, d > 4.6f ? BlockType.DarkIron : BlockType.Glass);
                }
            }
            Put((int)c.x, capY + 3, (int)c.y, BlockType.GildedBrick);
            // The beacon's dais, just south of the oculus.
            int bx = LiftTwoCorner.x + 1;
            int bz = LiftTwoCorner.y - 2;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    Put(bx + dx, CupolaFloor + 1, bz + dz, dx == 0 && dz == 0 ? BlockType.GildedBrick : BlockType.PaleBrick);
                }
            }
            _layout.Beacon = new Vector3(bx + 0.5f, CupolaFloor + 2, bz + 0.5f);
            Put((int)c.x + 4, CupolaFloor + 1, (int)c.y - 3, BlockType.Lantern);
            Put((int)c.x - 4, CupolaFloor + 1, (int)c.y + 3, BlockType.Lantern);
        }

        /// <summary>Two ponds, jungle trees with vines, ferns and flowers on the greenhouse floor, clear of the walks.</summary>
        private IEnumerable<object> JungleAndPonds()
        {
            foreach (var (px, pz, rx, rz) in new[] { (170f, 101f, 6f, 8f), (198f, 78f, 7f, 5f) })
            {
                for (int x = (int)(px - rx) - 1; x <= (int)(px + rx) + 1; x++)
                {
                    for (int z = (int)(pz - rz) - 1; z <= (int)(pz + rz) + 1; z++)
                    {
                        float ex = (x + 0.5f - px) / rx;
                        float ez = (z + 0.5f - pz) / rz;
                        float e = ex * ex + ez * ez;
                        if (e > 1.3f)
                        {
                            continue;
                        }
                        if (e > 1f)
                        {
                            Put(x, GardenGround, z, BlockType.Sand);
                            continue;
                        }
                        Put(x, GardenGround, z, BlockType.Water);
                        Put(x, GardenGround - 1, z, BlockType.Water);
                        Put(x, GardenGround - 2, z, BlockType.Sand);
                        if (_v.Get(x, GardenGround + 1, z) != BlockType.Planks)
                        {
                            Put(x, GardenGround + 1, z, BlockType.Air);
                        }
                    }
                }
            }
            yield return null;
            Vector2 dome = new Vector2(DomeCentre.x, DomeCentre.z);
            for (int i = 0; i < 70; i++)
            {
                float a = i * 2.39996f;
                float d = 4f + (i * 37 % 100) / 100f * (DomeRadius - 7f);
                int x = Mathf.FloorToInt(dome.x + Mathf.Cos(a) * d);
                int z = Mathf.FloorToInt(dome.y + Mathf.Sin(a) * d);
                if (_v.Get(x, GardenGround, z) != BlockType.Grass || NearGardenRoute(x, z, 5))
                {
                    continue;
                }
                int height = 6 + (i % 5);
                float canopy = 2.4f + (i % 3) * 0.5f;
                if (GardenGround + height + canopy + 2 > DomeCentre.y + Mathf.Sqrt(Mathf.Max(0f, DomeRadius * DomeRadius - d * d)) - 2f)
                {
                    continue;
                }
                JungleTree(x, GardenGround + 1, z, height, canopy);
                if (i % 8 == 0)
                {
                    yield return null;
                }
            }
            // Ferns, flowers and vines on the floor; vines hang from the decks' rims.
            for (int x = (int)(dome.x - DomeRadius); x <= (int)(dome.x + DomeRadius); x++)
            {
                for (int z = (int)(dome.y - DomeRadius); z <= (int)(dome.y + DomeRadius); z++)
                {
                    if (_v.Get(x, GardenGround, z) != BlockType.Grass || _v.Get(x, GardenGround + 1, z) != BlockType.Air || DomeDistance(x, GardenGround + 1, z) > DomeRadius - 1.5f)
                    {
                        continue;
                    }
                    float h = Noise.Hash01(x, 2, z, 1541);
                    if (h < 0.22f)
                    {
                        Put(x, GardenGround + 1, z, BlockType.Fern);
                    }
                    else if (h < 0.27f)
                    {
                        Put(x, GardenGround + 1, z, h < 0.25f ? BlockType.FlowerRed : BlockType.FlowerYellow);
                    }
                }
            }
            foreach (int deckY in new[] { TreeDeckLow, TreeDeckHigh })
            {
                for (int x = TreeTrunk.x - 7; x <= TreeTrunk.x + 9; x++)
                {
                    for (int z = TreeTrunk.y - 7; z <= TreeTrunk.y + 9; z++)
                    {
                        if (_v.Get(x, deckY, z) != BlockType.DarkIron || Noise.Hash01(x, deckY, z, 1542) > 0.35f)
                        {
                            continue;
                        }
                        int length = 2 + (int)(Noise.Hash01(x, 3, z, 1542) * 5f);
                        for (int k = 1; k <= length; k++)
                        {
                            if (_v.Get(x, deckY - k, z) != BlockType.Air || InLiftShaft(x, z, LiftOneCorner) || InLiftShaft(x, z, LiftTwoCorner))
                            {
                                break;
                            }
                            Put(x, deckY - k, z, BlockType.Vine);
                        }
                    }
                }
            }
        }

        private static bool NearGardenRoute(int x, int z, float margin)
        {
            Vector2 p = new Vector2(x + 0.5f, z + 0.5f);
            foreach (RectInt walk in Boardwalks)
            {
                if (p.x > walk.xMin - margin && p.x < walk.xMax + margin && p.y > walk.yMin - margin && p.y < walk.yMax + margin)
                {
                    return true;
                }
            }
            foreach (Vector2Int corner in new[] { LiftOneCorner, LiftTwoCorner })
            {
                if (p.x > corner.x - margin && p.x < corner.x + 3 + margin && p.y > corner.y - margin && p.y < corner.y + 3 + margin)
                {
                    return true;
                }
            }
            bool balcony = p.x < BalconyX1 + margin + 3 && p.y > GardenBridgeDoorZ0 - 2 - margin && p.y < GardenBridgeDoorZ0 + 5 + margin;
            bool tree = Vector2.Distance(p, new Vector2(TreeTrunk.x + 1.5f, TreeTrunk.y + 1.5f)) < 8f + margin;
            return balcony || tree;
        }

        /// <summary>A small jungle tree: a straight trunk, a flat crown of big leaves and a few vines hanging from it.</summary>
        private void JungleTree(int x, int y, int z, int height, float canopy)
        {
            int top = y + height;
            int r = Mathf.CeilToInt(canopy) + 1;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        float d = new Vector3(dx, dy * 2f, dz).magnitude;
                        if (d < canopy + Noise.Perlin3((x + dx) * 0.5f, (top + dy) * 0.5f, (z + dz) * 0.5f, 1551) && _v.Get(x + dx, top + dy, z + dz) == BlockType.Air)
                        {
                            Put(x + dx, top + dy, z + dz, BlockType.JungleLeaves);
                            if (dy == -1 && Noise.Hash01(x + dx, top, z + dz, 1552) < 0.18f)
                            {
                                for (int k = 1; k <= 3 && _v.Get(x + dx, top - 1 - k, z + dz) == BlockType.Air; k++)
                                {
                                    Put(x + dx, top - 1 - k, z + dz, BlockType.Vine);
                                }
                            }
                        }
                    }
                }
            }
            for (int k = 0; k < height; k++)
            {
                Put(x, y + k, z, BlockType.Log);
            }
        }

        // ------------------------------------------------------------------ layout: route, lifts, names, whale, views

        private void DescribeGlassGarden()
        {
            Vector3 beacon = _layout.Beacon;
            _layout.Spawn = _def.start;
            _layout.SpawnYaw = 90f;
            _layout.Finish = _def.finish;
            _layout.FinishYaw = 270f;

            var liftOne = new LiftSpec { Name = "tree lift", Corner = new Vector3Int(LiftOneCorner.x, BoardwalkY, LiftOneCorner.y), BottomTop = BoardwalkY + 1, TopTop = TreeDeckLow + 1, Phase = 0f };
            var liftTwo = new LiftSpec { Name = "crown lift", Corner = new Vector3Int(LiftTwoCorner.x, TreeDeckHigh, LiftTwoCorner.y), BottomTop = TreeDeckHigh + 1, TopTop = CupolaFloor + 1, Phase = 4f };
            _layout.Lifts.Add(liftOne);
            _layout.Lifts.Add(liftTwo);

            var r = _layout.Route;
            float tower = GardenTowerFloor + 1.02f;
            float wall = CityWallTop + 1.02f;
            float ring = ArenaRingTop + 1.02f;
            r.Add(new RouteWaypoint(_def.start, false, "start"));
            r.Add(new RouteWaypoint(new Vector3(26.5f, tower, GardenBridgeZ + 0.5f), false, "tower top"));
            r.Add(new RouteWaypoint(new Vector3(GardenBridgeFromX - 0.5f, tower, GardenBridgeZ + 0.5f), false, "tower rim"));
            r.Add(new RouteWaypoint(new Vector3(CityX0 - 1.5f, tower, GardenBridgeZ + 0.5f), false, "bridge"));
            r.Add(new RouteWaypoint(new Vector3(CityX0 + 1.5f, wall, GardenBridgeZ + 0.5f), false, "west wall"));
            r.Add(new RouteWaypoint(new Vector3(CityX0 + 1.5f, wall, CityZ0 + 1.5f), false, "south wall"));
            foreach (int g in WallGaps)
            {
                r.Add(new RouteWaypoint(new Vector3(g - 1.5f, wall, CityZ0 + 1.5f), false, "south wall"));
                r.Add(new RouteWaypoint(new Vector3(g + 3.5f, wall, CityZ0 + 1.5f), false, "broken wall") { Jump = true });
            }
            r.Add(new RouteWaypoint(new Vector3(ArenaCentre.x, wall, CityZ0 + 1.5f), false, "arena stair"));
            r.Add(new RouteWaypoint(new Vector3(ArenaCentre.x, ring, ArenaCentre.y - 27f), false, "arena stair"));
            r.Add(new RouteWaypoint(new Vector3(ArenaCentre.x, ring, ArenaCentre.y - 22.5f), false, "arena ring"));
            for (int k = 1; k <= 3; k++)
            {
                float a = (-90f + k * 22.5f) * Mathf.Deg2Rad;
                r.Add(new RouteWaypoint(new Vector3(ArenaCentre.x + Mathf.Cos(a) * 22.5f, ring, ArenaCentre.y + Mathf.Sin(a) * 22.5f), false, "arena ring"));
            }
            r.Add(new RouteWaypoint(new Vector3(ArenaCentre.x + 22.5f, ring, ArenaCentre.y), false, "arena ring"));
            float hall = MarketRoof + 1.02f;
            r.Add(new RouteWaypoint(new Vector3(MarketHall.xMin + 2.5f, hall, 72.5f), false, "market hall roof") { Drop = true });
            r.Add(new RouteWaypoint(new Vector3(MarketHall.xMax - 1.5f, hall, 72.5f), false, "market hall roof"));
            r.Add(new RouteWaypoint(new Vector3(CityX1 - 1.5f, wall, 72.5f), false, "east wall"));
            r.Add(new RouteWaypoint(new Vector3(CityX1 - 1.5f, wall, GardenBridgeDoorZ0 + 1.5f), false, "east wall"));
            r.Add(new RouteWaypoint(new Vector3(GlassBridgeToX - 4.5f, wall, GardenBridgeDoorZ0 + 1.5f), false, "glass bridge"));
            r.Add(new RouteWaypoint(new Vector3(BalconyX1 - 0.5f, wall, GardenBridgeDoorZ0 + 1.5f), false, "greenhouse balcony"));
            float board = BoardwalkY + 1.02f;
            r.Add(new RouteWaypoint(new Vector3(BalconyX1 + 3.5f, board, GardenBridgeDoorZ0 + 1.5f), false, "boardwalk") { Drop = true });
            r.Add(new RouteWaypoint(new Vector3(175.5f, board, GardenBridgeDoorZ0 + 1.5f), false, "boardwalk"));
            r.Add(new RouteWaypoint(new Vector3(175.5f, board, 96.5f), false, "boardwalk"));
            r.Add(new RouteWaypoint(new Vector3(LiftOneCorner.x - 1.5f, board, 96.5f), false, "tree lift"));
            r.Add(new RouteWaypoint(new Vector3(TreeTrunk.x - 2.5f, TreeDeckLow + 1.02f, 96.5f), false, "tree deck") { Ride = true });
            r.Add(new RouteWaypoint(new Vector3(TreeChainX - 0.5f, TreeDeckHigh + 1.02f, TreeChainZ + 0.5f), false, "high deck") { Climb = true });
            r.Add(new RouteWaypoint(new Vector3(HighWalkA.xMin + 2.5f, TreeDeckHigh + 1.02f, 96.5f), false, "high walk"));
            r.Add(new RouteWaypoint(new Vector3(LiftTwoCorner.x + 1.5f, TreeDeckHigh + 1.02f, HighWalkB.yMin + 1.0f), false, "crown lift"));
            r.Add(new RouteWaypoint(_def.finish, false, "cupola") { Ride = true });
            r.Add(new RouteWaypoint(beacon + Vector3.down * 0.5f, false, "beacon"));

            int wallIndex = r.FindIndex(w => w.Label == "west wall");
            int arenaIndex = r.FindIndex(w => w.Label == "arena ring");
            int greenhouseIndex = r.FindIndex(w => w.Label == "greenhouse balcony");
            int treeIndex = r.FindIndex(w => w.Label == "tree deck");
            _layout.Islands.Add(new IslandSpec { Name = "Walled city", Center = new Vector2(100f, 90f), Top = CityWallTop, Radius = 48f, Style = IslandStyle.Terraced, Reachable = true, Checkpoint = r[wallIndex].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Arena", Center = ArenaCentre, Top = ArenaRingTop, Radius = ArenaRingOuter, Style = IslandStyle.Stone, Reachable = true, Checkpoint = r[arenaIndex].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Greenhouse", Center = new Vector2(DomeCentre.x, DomeCentre.z), Top = GardenGround, Radius = DomeRadius, Style = IslandStyle.Garden, Reachable = true, Checkpoint = r[greenhouseIndex].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Giant tree", Center = new Vector2(TreeTrunk.x + 1.5f, TreeTrunk.y + 1.5f), Top = TreeDeckHigh, Radius = 5f, Style = IslandStyle.Wild, Reachable = true, Checkpoint = r[treeIndex].Position });
            _layout.Islands.Add(new IslandSpec { Name = "Cupola", Center = new Vector2(DomeCentre.x, DomeCentre.z), Top = CupolaFloor, Radius = CupolaRadius, Style = IslandStyle.Summit, Reachable = true, Checkpoint = _def.finish });
            _layout.Banners["Walled city"] = ("The walled city", "Along the walls to the arena");
            _layout.Banners["Arena"] = ("The arena", "Round the ring and down to the market");
            _layout.Banners["Greenhouse"] = ("The glass garden", "Ride the lifts up through the jungle");
            _layout.Banners["Cupola"] = ("The cupola", "The top of the world");
            _layout.PlaceHints.Add(new PlaceHint { Id = "lift-ride", Island = "Greenhouse", MinHeight = GardenGround, Text = "Lifts keep their own time: step on while one waits at the bottom" });

            Vector2 floor = new Vector2(166.5f, 80.5f);
            for (int i = 0; i < 3; i++)
            {
                _layout.CreatureSpawns.Add(new Vector3(floor.x + i * 2f, GardenGround + 1.05f, floor.y + i));
            }

            // The whale circles high over the city and the dome, and dives away to the east.
            _layout.WhaleLoop = new[]
            {
                new Vector3(330f, -60f, 160f),
                new Vector3(260f, 110f, 250f),
                new Vector3(140f, 118f, 262f),
                new Vector3(30f, 120f, 200f),
                new Vector3(0f, 115f, 90f),
                new Vector3(70f, 112f, -30f),
                new Vector3(220f, 108f, -20f),
                new Vector3(330f, -60f, 60f)
            };
            _layout.WhaleTitlePath = new[]
            {
                new Vector3(-20f, 104f, 0f),
                new Vector3(70f, 110f, 6f),
                new Vector3(150f, 112f, 12f),
                new Vector3(240f, 104f, 26f),
                new Vector3(330f, 80f, 50f)
            };
            _layout.WhaleShotPoint = 3;
            _layout.WhaleShotLook = _layout.WhaleLoop[3];

            const float morning = 0.08f;
            Vector3 domeTop = new Vector3(DomeCentre.x, DomeCentre.y + DomeRadius, DomeCentre.z);
            AddView("approach", r[2].Position, new Vector3(110f, 40f, 90f), morning);
            AddView("wall", r[wallIndex + 1].Position, r[wallIndex + 7].Position, morning);
            AddView("arena", r[arenaIndex].Position, new Vector3(ArenaCentre.x, CityGround + 4f, ArenaCentre.y + 10f), morning);
            AddView("city", r[arenaIndex + 4].Position, new Vector3(110f, CityGround + 6f, 125f), morning);
            AddView("greenhouse", new Vector3(CityX1 - 1.5f, wall, 72.5f), domeTop + Vector3.down * 12f, morning);
            AddView("jungle", r[greenhouseIndex].Position, new Vector3(TreeTrunk.x, TreeDeckLow, TreeTrunk.y), morning);
            AddView("lift", r[treeIndex - 3].Position, new Vector3(LiftOneCorner.x + 1.5f, TreeDeckLow - 2f, LiftOneCorner.y + 1.5f), morning);
            AddView("summit", _def.finish, new Vector3(80f, CupolaFloor - 8f, 70f), morning);
            AddView("evening", r[2].Position, new Vector3(140f, 45f, 90f), 0.5f);
            AddView("whale", r[wallIndex].Position, _layout.WhaleShotLook, morning, ViewKind.Whale);
            AddView("tuft", r[greenhouseIndex + 1].Position, new Vector3(floor.x, GardenGround + 1f, floor.y), morning, ViewKind.Tuft);
        }
    }
}
