using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// Level 2: a longer, harder climb under the same sunset. Instead of heading straight up it winds around the
    /// rim of the world: rock stacks with wider gaps, terraces too tall to stride, a long broken causeway, a
    /// waterfall island with a higher mesa, a deeper spiral cave, a long chain of drift stones, a garden to rest
    /// in, basalt fingers that each stand taller than the last, an old brick aqueduct, the bell ruins and a long
    /// broken stair to the high summit. The difficulty is all distance, gaps and climbs; nothing fights back.
    /// </summary>
    public sealed partial class WorldGenerator
    {
        private readonly List<IslandSpec> _stacks = new List<IslandSpec>();
        private readonly List<IslandSpec> _fingers = new List<IslandSpec>();
        private Vector3 _causewayStart;
        private Vector3 _causewayEnd;
        private Vector3 _aqueductStart;
        private Vector3 _aqueductEnd;

        private WorldLayout GenerateLevel2()
        {
            DefineLevel2Islands();
            DescribeLevel2();
            foreach (var island in _layout.Islands)
            {
                FillIsland(_v, island, _seed);
            }

            IslandSpec shelf = _layout.Find("Shelf");
            IslandSpec terraces = _layout.Find("Terraces");
            IslandSpec twinfalls = _layout.Find("Twinfalls");
            IslandSpec deepglass = _layout.Find("Deepglass");
            IslandSpec garden = _layout.Find("Highgarden");
            IslandSpec ruins = _layout.Find("Ruins");
            IslandSpec summit = _layout.Find("Summit");

            BuildWaterfallIsland(twinfalls);
            BuildCrystalSpire(deepglass, twinfalls, twinfalls.MesaTop, 1.8f);
            BuildDriftChain(deepglass, garden);
            BuildSummit(summit);
            BuildBellRuins(ruins, summit);

            BuildPlankBridge(terraces, twinfalls, new[] { 5, 11, 17 }, new[] { 4, 4, 3 }, BlockType.Planks);
            _causewayStart = _bridgeStart;
            _causewayEnd = _bridgeEnd;
            // The old aqueduct: the same kind of broken bridge, in the summit's pale brick.
            BuildPlankBridge(_fingers[_fingers.Count - 1], ruins, new[] { 4, 11, 19 }, new[] { 4, 5, 4 }, BlockType.PaleBrick);
            _aqueductStart = _bridgeStart;
            _aqueductEnd = _bridgeEnd;

            BuildGrandStair(ruins, summit, new HashSet<int> { 5, 6, 7, 15, 16, 17, 18, 27, 28, 29, 38, 39, 40, 49, 50, 51 });
            BuildBridgeRemnants(twinfalls, deepglass);
            BuildMeadowDetails(shelf);

            foreach (var island in _layout.Islands)
            {
                PlantTrees(island);
            }
            Decorate();
            HangVines();
            BuildRouteLevel2();
            _v.RebuildEmittersAndHeight();
            return _layout;
        }

        // ------------------------------------------------------------------ layout

        private void DefineLevel2Islands()
        {
            var shelf = new IslandSpec { Name = "Shelf", Center = new Vector2(38, 44), Top = 50, Radius = 11, Depth = 24, Profile = 1.3f, Hills = 2f, Style = IslandStyle.Meadow, Seed = 111, Trees = 2, Reachable = true };
            var terraces = new IslandSpec { Name = "Terraces", Center = new Vector2(88, 57), Top = 68, Radius = 10, Depth = 26, Profile = 1.6f, Hills = 1f, Style = IslandStyle.Terraced, Seed = 123, Terrace = 3, Slope = 9f, Reachable = true };
            var twinfalls = new IslandSpec { Name = "Twinfalls", Center = new Vector2(134, 50), Top = 72, Radius = 14, Depth = 38, Profile = 1.7f, Hills = 1.5f, Style = IslandStyle.Waterfall, Seed = 137, Trees = 2, Reachable = true, MesaTop = 86, LedgeTop = 79 };
            var deepglass = new IslandSpec { Name = "Deepglass", Center = new Vector2(159, 79), Top = 120, Radius = 12, Depth = 56, Profile = 3.4f, Hills = 1.5f, Style = IslandStyle.Spire, Seed = 141, Trees = 1, Reachable = true };
            var garden = new IslandSpec { Name = "Highgarden", Center = new Vector2(186, 141), Top = 137, Radius = 10, Depth = 26, Profile = 1.5f, Hills = 1.5f, Style = IslandStyle.Garden, Seed = 153, Slope = 5f, Reachable = true };
            // The ruins' centre is set from the last basalt finger below.
            var ruins = new IslandSpec { Name = "Ruins", Top = 152, Radius = 11, Depth = 30, Profile = 2f, Hills = 1f, Style = IslandStyle.Summit, Seed = 167, Trees = 1, Reachable = true };
            var summit = new IslandSpec { Name = "Summit", Center = new Vector2(62, 150), Top = 168, Radius = 13, Depth = 44, Profile = 2.2f, Hills = 1f, Style = IslandStyle.Summit, Seed = 171, Reachable = true };
            // The mesa faces the spire, so its cliff is the way on.
            twinfalls.MesaDir = (deepglass.Center - twinfalls.Center).normalized;
            garden.SlopeDir = Dir(deepglass.Center - garden.Center);

            // Three rock stacks between the shelf and the terraces, each a little higher, with wider gaps than level 1.
            Vector2[] stackCentres = { new Vector2(55.5f, 49f), new Vector2(63.5f, 55f), new Vector2(72f, 50.5f) };
            for (int i = 0; i < stackCentres.Length; i++)
            {
                _stacks.Add(new IslandSpec { Name = "Stack " + i, Center = stackCentres[i], Top = 53 + i * 3, Radius = i == 1 ? 2.4f : 2.6f, Depth = 9f, Profile = 1.2f, Hills = 0f, Style = IslandStyle.Meadow, Seed = 400 + i, Reachable = true });
            }
            terraces.SlopeDir = Dir(stackCentres[stackCentres.Length - 1] - terraces.Center);

            // Basalt fingers out from the garden: bare stone columns, each three blocks taller.
            Vector2 alongFingers = Dir(new Vector2(-68f, 49f));
            for (int i = 0; i < 4; i++)
            {
                _fingers.Add(new IslandSpec { Name = "Finger " + i, Center = garden.Center + alongFingers * (15f + i * 9f), Top = 140 + i * 3, Radius = 2.2f, Depth = 28f + i * 3f, Profile = 3f, Hills = 0f, Style = IslandStyle.Stone, Seed = 420 + i, Reachable = true });
            }
            // The ruins lie due west of the last finger, so the aqueduct between them runs straight along the blocks.
            ruins.Center = _fingers[_fingers.Count - 1].Center + Vector2.left * 38f;

            _layout.Islands.Add(shelf);
            _layout.Islands.AddRange(_stacks);
            _layout.Islands.Add(terraces);
            _layout.Islands.Add(twinfalls);
            _layout.Islands.Add(deepglass);
            _layout.Islands.Add(garden);
            _layout.Islands.AddRange(_fingers);
            _layout.Islands.Add(ruins);
            _layout.Islands.Add(summit);

            // Scenery inside the world: reachable with effort, never needed. The middle is left open for the whale.
            AddWild("Kestrel", new Vector2(22, 110), 66, 6, 2, true);
            AddWild("Thimble", new Vector2(104, 24), 40, 4, 0, false);
            AddWild("Lantern rock", new Vector2(206, 30), 92, 7, 1, true);
            AddWild("Cairn", new Vector2(112, 112), 104, 6, 1, false);
            AddWild("Wren", new Vector2(138, 118), 126, 4, 0, false);
            AddWild("Gull", new Vector2(206, 204), 130, 6, 1, false);
            AddWild("Moth", new Vector2(24, 196), 120, 6, 1, true);
            AddWild("Spindle", new Vector2(80, 104), 88, 4, 0, false);
        }

        /// <summary>Level 2's island names, hints and the sky whale's paths.</summary>
        private void DescribeLevel2()
        {
            _layout.Banners["Shelf"] = ("The low shelf", "The second climb begins");
            _layout.Banners["Stack 0"] = ("The stacks", "Mind the gaps");
            _layout.Banners["Terraces"] = ("Rust terraces", "Steps too tall to stride");
            _layout.Banners["Twinfalls"] = ("Twin falls", "Two streams, one long drop");
            _layout.Banners["Deepglass"] = ("Deepglass", "The long way up is inside");
            _layout.Banners["Highgarden"] = ("The high garden", "Rest before the fingers");
            _layout.Banners["Finger 0"] = ("The basalt fingers", "Each one taller than the last");
            _layout.Banners["Ruins"] = ("The bell ruins", "Someone lived up here once");
            _layout.Banners["Summit"] = ("The high summit", "The top of the sky");
            _layout.PlaceHints.Add(new PlaceHint { Id = "cave", Island = "Twinfalls", MinHeight = 84f, Text = "Lanterns mark a cave mouth across the gap" });
            _layout.PlaceHints.Add(new PlaceHint { Id = "stair", Island = "Ruins", MinHeight = 150f, Text = "A broken stair runs on to the summit. Fill the gaps as you go" });

            // Rises from the clouds west of the shelf, crosses the open middle of the world above the cairn, swings
            // out past the garden and dives again far to the south.
            _layout.WhaleLoop = new[]
            {
                new Vector3(-30, -80, 30),
                new Vector3(-26, 10, 40),
                new Vector3(-14, 72, 96),
                new Vector3(36, 112, 104),
                new Vector3(112, 146, 112),
                new Vector3(196, 154, 96),
                new Vector3(246, 128, 60),
                new Vector3(232, 110, -30),
                new Vector3(120, 150, -44),
                new Vector3(20, 120, -40),
                new Vector3(-44, 40, -20),
                new Vector3(-52, -80, 10)
            };
            // Crosses the title view above the lettering, between the shelf and the open middle.
            _layout.WhaleTitlePath = new[]
            {
                new Vector3(-40, 104, 96),
                new Vector3(30, 110, 92),
                new Vector3(100, 121, 82),
                new Vector3(176, 117, 28),
                new Vector3(250, 100, -10),
                new Vector3(320, 80, 200),
                new Vector3(0, 70, 330)
            };
            _layout.WhaleShotPoint = 4;
            _layout.WhaleShotLook = new Vector3(112f, 146f, 112f);
        }

        // ------------------------------------------------------------------ the drift chain

        private void BuildDriftChain(IslandSpec from, IslandSpec to)
        {
            // Six small stones, longer than level 1's three, zigzagging up from the spire's top to the garden.
            Vector2 dir = (to.Center - from.Center).normalized;
            Vector2 side = new Vector2(-dir.y, dir.x);
            int[] tops = { 122, 125, 127, 130, 132, 135 };
            float[] offsets = { 1.6f, -1.6f, 1.2f, -1.4f, 1.6f, -1f };
            for (int i = 0; i < tops.Length; i++)
            {
                Vector2 c = from.Center + dir * (from.Radius + 3.4f + i * 7.2f) + side * offsets[i];
                var stone = new IslandSpec
                {
                    Name = "Drift " + i,
                    Center = c,
                    Top = tops[i],
                    Radius = 1.8f,
                    Depth = 5f,
                    Profile = 1f,
                    Hills = 0f,
                    Style = IslandStyle.Meadow,
                    Seed = 440 + i,
                    Reachable = false
                };
                FillIsland(_v, stone, _seed);
                _driftStops.Add(new Vector3(c.x, tops[i] + 1, c.y));
            }
        }

        // ------------------------------------------------------------------ the bell ruins

        private void BuildBellRuins(IslandSpec s, IslandSpec summit)
        {
            int cx = Mathf.FloorToInt(s.Center.x);
            int cz = Mathf.FloorToInt(s.Center.y);
            Vector2 toSummit = (summit.Center - s.Center).normalized;
            Vector2 side = new Vector2(-toSummit.y, toSummit.x);

            // Worn paving over the grass, broken through where the turf has grown back.
            for (int x = cx - 8; x <= cx + 8; x++)
            {
                for (int z = cz - 8; z <= cz + 8; z++)
                {
                    float d = new Vector2(x - cx, z - cz).magnitude;
                    if (d > 7.5f || Noise.Perlin2(x * 0.3f, z * 0.3f, 181) < -0.15f)
                    {
                        continue;
                    }
                    int top = TopSolid(x, z, s.Top + 4);
                    if (top == int.MinValue || Mathf.Abs(top - s.Top) > 2)
                    {
                        continue;
                    }
                    _v.SetRaw(x, top, z, Noise.Hash01(x, top, z, 182) < 0.14f ? BlockType.MossStone : BlockType.PaleBrick);
                    if (_v.Get(x, top - 1, z) == BlockType.Dirt)
                    {
                        _v.SetRaw(x, top - 1, z, BlockType.PaleBrick);
                    }
                    for (int k = 1; k <= 4; k++)
                    {
                        if (_v.Get(x, top + k, z) != BlockType.Log && _v.Get(x, top + k, z) != BlockType.Leaves)
                        {
                            _v.SetRaw(x, top + k, z, BlockType.Air);
                        }
                    }
                    Protect(x, top + 1, z);
                }
            }

            // A ring of broken columns, lanterns on every other one.
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f + 0.4f;
                int x = Mathf.RoundToInt(cx + Mathf.Cos(a) * 8.5f);
                int z = Mathf.RoundToInt(cz + Mathf.Sin(a) * 8.5f);
                // Leave the way to the stair and the way in from the aqueduct open.
                Vector2 at = new Vector2(x - cx, z - cz).normalized;
                if (Vector2.Dot(at, toSummit) > 0.75f)
                {
                    continue;
                }
                int ground = TopSolid(x, z, s.Top + 3);
                if (ground == int.MinValue)
                {
                    continue;
                }
                int h = 2 + (int)(Noise.Hash01(i, 0, 0, 183) * 5f);
                for (int k = 1; k <= h; k++)
                {
                    _v.SetRaw(x, ground + k, z, k == h ? BlockType.GildedBrick : BlockType.PaleBrick);
                }
                if (i % 2 == 0)
                {
                    _v.SetRaw(x, ground + h + 1, z, BlockType.Lantern);
                }
            }

            // The bell frame: two tall posts and a gilded beam, with a lantern hanging where the bell used to be.
            Vector2 frame = s.Center - toSummit * 4f;
            int beamY = s.Top + 7;
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                Vector2 p = frame + side * (2.5f * sgn);
                int x = Mathf.FloorToInt(p.x);
                int z = Mathf.FloorToInt(p.y);
                int ground = TopSolid(x, z, s.Top + 3);
                for (int y = ground + 1; y < beamY; y++)
                {
                    _v.SetRaw(x, y, z, BlockType.PaleBrick);
                }
            }
            for (float t = -3f; t <= 3f; t += 0.5f)
            {
                Vector2 p = frame + side * t;
                _v.SetRaw(Mathf.FloorToInt(p.x), beamY, Mathf.FloorToInt(p.y), BlockType.GildedBrick);
            }
            int bx = Mathf.FloorToInt(frame.x);
            int bz = Mathf.FloorToInt(frame.y);
            _v.SetRaw(bx, beamY - 1, bz, BlockType.Lantern);

            // A lantern post where the stair begins, so the way on reads at night.
            Vector3Int edge = FindEdge(s.Center, toSummit, s.Top, 3);
            PlaceLantern(edge.x + Mathf.RoundToInt(side.x * 2f), TopSolid(edge.x + Mathf.RoundToInt(side.x * 2f), edge.z + Mathf.RoundToInt(side.y * 2f), s.Top + 3) + 1, edge.z + Mathf.RoundToInt(side.y * 2f), 1);

            s.Checkpoint = SurfacePoint(s.Center + side * 2.5f + toSummit * 1.5f);
            Protect(Mathf.FloorToInt(s.Checkpoint.x), Mathf.FloorToInt(s.Checkpoint.y), Mathf.FloorToInt(s.Checkpoint.z));
        }

        // ------------------------------------------------------------------ route (for the automated playtest)

        private void BuildRouteLevel2()
        {
            var r = _layout.Route;
            IslandSpec terraces = _layout.Find("Terraces");
            IslandSpec twinfalls = _layout.Find("Twinfalls");
            IslandSpec deepglass = _layout.Find("Deepglass");
            IslandSpec garden = _layout.Find("Highgarden");
            IslandSpec ruins = _layout.Find("Ruins");

            r.Add(new RouteWaypoint(_layout.Spawn, false, "spawn"));
            foreach (var stack in _stacks)
            {
                stack.Checkpoint = SurfacePoint(stack.Center);
                r.Add(new RouteWaypoint(stack.Checkpoint, true, stack.Name.ToLowerInvariant()));
            }
            terraces.Checkpoint = SurfacePoint(terraces.Center);
            r.Add(new RouteWaypoint(terraces.Checkpoint, true, "terraces"));
            r.Add(new RouteWaypoint(_causewayStart, true, "causeway start"));
            r.Add(new RouteWaypoint(_causewayEnd, true, "causeway end"));
            r.Add(new RouteWaypoint(twinfalls.Checkpoint, true, "twin falls"));
            r.Add(new RouteWaypoint(_mesaEdge, true, "mesa edge"));
            int floor = twinfalls.MesaTop;
            r.Add(new RouteWaypoint(new Vector3(_hollowEntranceOuter.x, floor + 1, _hollowEntranceOuter.y), true, "cave mouth"));
            Vector2 toFrom = (twinfalls.Center - deepglass.Center).normalized;
            Vector2 inner = deepglass.Center + toFrom * 8f;
            r.Add(new RouteWaypoint(new Vector3(inner.x, floor + 1, inner.y), false, "cave inside"));
            for (int i = 1; i < _spiralPath.Count; i++)
            {
                r.Add(new RouteWaypoint(_spiralPath[i], false, "spiral"));
            }
            r.Add(new RouteWaypoint(deepglass.Checkpoint, false, "deepglass top"));
            foreach (var stop in _driftStops)
            {
                r.Add(new RouteWaypoint(stop, true, "drift stone"));
            }
            Vector2 toFingers = (_fingers[0].Center - garden.Center).normalized;
            r.Add(new RouteWaypoint(SurfacePoint(garden.Center + toFingers * 4f), true, "garden"));
            garden.Checkpoint = SurfacePoint(garden.Center + new Vector2(2.5f, -2.5f));
            foreach (var finger in _fingers)
            {
                finger.Checkpoint = SurfacePoint(finger.Center);
                r.Add(new RouteWaypoint(finger.Checkpoint, true, finger.Name.ToLowerInvariant()));
            }
            r.Add(new RouteWaypoint(_aqueductStart, true, "aqueduct start"));
            r.Add(new RouteWaypoint(_aqueductEnd, true, "aqueduct end"));
            r.Add(new RouteWaypoint(ruins.Checkpoint, true, "bell ruins"));
            // The broken stair needs more blocks than anywhere before it: stock up on the turf beyond the paving.
            Vector2 toSummit = (_layout.Find("Summit").Center - ruins.Center).normalized;
            Vector2 rimDir = new Vector2(-toSummit.y, toSummit.x);
            r.Add(new RouteWaypoint(SurfacePoint(ruins.Center + rimDir * 9.5f), true, "ruins rim"));
            r.Add(new RouteWaypoint(_stairStart, true, "stair start", stockUp: true));
            r.Add(new RouteWaypoint(_stairCorner, true, "stair landing"));
            r.Add(new RouteWaypoint(_stairEnd, true, "stair end"));
            r.Add(new RouteWaypoint(_layout.Beacon + Vector3.down * 0.5f, true, "beacon"));

            for (int i = 0; i < 2; i++)
            {
                Vector2 p = garden.Center + new Vector2(i == 0 ? -4f : 3f, i == 0 ? 2f : 4f);
                _layout.CreatureSpawns.Add(SurfacePoint(p) + Vector3.up * 0.05f);
            }
        }
    }
}
