using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// Level 2, the rime spindle (concept images: reference/concept/levels/002). It starts on level 1's summit plaza
    /// and climbs a cold range above it: black basalt pipes capped with snow, thin shelves of ice with icicles
    /// beneath, old copper harp frames and frost lanterns, all wound around one giant fluted column, the spindle.
    /// Where level 1 asks the player to build bridges and stairs, this level is about jumping: pipe-top hops that
    /// each rise a block, a broken copper beam, drops onto narrow teeth, a ring of rising pipes and a long exposed
    /// ledge with gaps spiralling up to the crown. Basalt is slow to mine, so jumping is the quick way up.
    /// </summary>
    public sealed partial class WorldGenerator
    {
        /// <summary>
        /// Cells, in world coordinates, already holding blocks of earlier levels. A level whose start stands on the
        /// previous summit never writes into them.
        /// </summary>
        public Func<int, int, int, bool> OccupiedByEarlierLevels { get; set; }

        // Route pieces of the rime spindle, all in the region's own coordinates.
        private const float PipeRadius = 2.3f;
        private const float ToothRadius = 1.5f;
        private const int LedgeStepLength = 2;
        private const float LedgeInner = 8.2f;
        private const float LedgeOuter = 11.2f;
        private const float LedgeWalk = 9.7f;

        private sealed class Stone
        {
            public string Island;
            public Vector2 Centre;
            public int Top;
            public float Radius;
        }

        private readonly List<Stone> _stones = new List<Stone>();
        private readonly List<(Vector3 point, bool jump, string label)> _rimeRoute = new List<(Vector3, bool, string)>();
        private Vector2 _spindleCentre;

        private IEnumerable<object> GenerateRimeSpindle()
        {
            Vector2 start = new Vector2(_def.start.x, _def.start.z);
            int plazaTop = Mathf.FloorToInt(_def.start.y) - 1;
            Vector2 spindle = new Vector2(Mathf.Floor(_def.summit.x) + 0.5f, Mathf.Floor(_def.summit.z) + 0.5f);
            int crownTop = Mathf.RoundToInt(_def.summit.y);
            _spindleCentre = spindle;

            _layout.Spawn = _def.start;
            _layout.Finish = _def.finish;
            _rimeRoute.Add((_def.start, false, "start"));

            // The gate: a basalt walkway carries the summit plaza out into the cold.
            float gateHeading = 22f;
            Vector2 gateEnd = BuildGate(start, gateHeading, 9.5f, plazaTop);
            _layout.SpawnYaw = 90f - gateHeading;
            yield return null;

            // The shatterpipes: seven hops, each a block higher than the last, zig-zagging slightly.
            Vector2 at = gateEnd;
            float boundary = 0f;
            int top = plazaTop;
            float[] pipeHeadings = { 22f, 18f, 26f, 20f, 28f, 22f, 24f };
            foreach (float heading in pipeHeadings)
            {
                at = Snap(at + Dir(heading) * (boundary + 1.9f + PipeRadius + 0.35f));
                boundary = PipeRadius + 0.35f;
                top++;
                AddStone("Shatterpipes", at, top, PipeRadius, true);
            }
            yield return null;

            // The rime shelf: a wide, thin shelf of ice to rest on, lit by frost lanterns.
            const float shelfRadius = 8.5f;
            Vector2 shelf = Snap(at + Dir(24f) * (boundary + 2.2f + shelfRadius));
            BuildShelf(shelf, shelfRadius, top);
            yield return null;

            // The harp span: a two-wide copper beam north from the shelf, broken in three places, under harp frames.
            int beamX = Mathf.FloorToInt(shelf.x);
            int beamStartZ = Mathf.FloorToInt(shelf.y + shelfRadius);
            int beamEndZ = beamStartZ + 22;
            BuildHarpSpan(beamX, beamStartZ, beamEndZ, top, new[] { 5, 11, 17 });
            yield return null;

            // The comb: two drops onto narrow teeth, then four climbs.
            Vector2 tooth = new Vector2(shelf.x, beamEndZ);
            boundary = 0f;
            int[] combRise = { -2, -2, 1, 1, 1, 1 };
            float[] combGap = { 2.4f, 2.4f, 1.8f, 1.8f, 1.8f, 1.8f };
            for (int i = 0; i < combRise.Length; i++)
            {
                tooth = Snap(tooth + Vector2.up * (boundary + combGap[i] + ToothRadius));
                boundary = ToothRadius;
                top += combRise[i];
                AddStone("The comb", tooth, top, ToothRadius, false);
            }
            yield return null;

            // The organ ring: nine pipes rising around the spindle, turning clockwise.
            Vector2 first = Snap(tooth + Vector2.up * (boundary + 1.7f + PipeRadius + 0.35f));
            float ringRadius = (first - spindle).magnitude;
            float angle = Mathf.Atan2(first.y - spindle.y, first.x - spindle.x);
            float step = 2f * Mathf.Asin((1.4f + 2f * (PipeRadius + 0.35f)) * 0.5f / ringRadius);
            const int ringStones = 9;
            for (int i = 0; i < ringStones; i++)
            {
                Vector2 p = i == 0 ? first : Snap(spindle + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ringRadius);
                top++;
                AddStone("Organ ring", p, top, PipeRadius, true);
                angle -= step;
            }
            angle += step;
            yield return null;

            // The spindle and its ledge, then the crown on top.
            BuildSpindle(spindle, crownTop);
            yield return null;
            BuildLedge(spindle, angle, top + 1, crownTop, new HashSet<int> { 7, 15, 23, 30 });
            yield return null;
            BuildCrown(spindle, crownTop);
            yield return null;

            BuildScatteredPipes(spindle);
            yield return null;
            foreach (object s in HangIcicles())
            {
                yield return s;
            }

            DescribeRimeSpindle(spindle, ringRadius, crownTop);
            BuildRimeRoute();
            foreach (object s in _v.RebuildEmittersAndHeightSteps())
            {
                yield return s;
            }
        }

        // ------------------------------------------------------------------ writing blocks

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

        private static Vector2 Snap(Vector2 p)
        {
            return new Vector2(Mathf.Floor(p.x) + 0.5f, Mathf.Floor(p.y) + 0.5f);
        }

        private static Vector2 Dir(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        private static float YawOf(Vector2 direction)
        {
            return Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        }

        /// <summary>A basalt column: cells within the radius, snow on top, a ragged bottom like the teeth of a comb.</summary>
        private void BuildPipe(Vector2 centre, float radius, int top, int depth, bool snowCap, int seed)
        {
            int reach = Mathf.CeilToInt(radius) + 1;
            int cx = Mathf.FloorToInt(centre.x);
            int cz = Mathf.FloorToInt(centre.y);
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                for (int z = cz - reach; z <= cz + reach; z++)
                {
                    float dx = x + 0.5f - centre.x;
                    float dz = z + 0.5f - centre.y;
                    if (dx * dx + dz * dz > radius * radius)
                    {
                        continue;
                    }
                    int bottom = top - depth - (int)(Noise.Hash01(x, seed, z, 3101) * 5f);
                    for (int y = Mathf.Max(0, bottom); y <= top; y++)
                    {
                        BlockType block = BlockType.Basalt;
                        if (y == top && snowCap)
                        {
                            block = BlockType.Snow;
                        }
                        else if ((y + seed) % 9 == 0 && Noise.Hash01(x, y, z, 3102) > 0.55f)
                        {
                            block = BlockType.PackedIce; // frozen seams between the column drums
                        }
                        Put(x, y, z, block);
                    }
                }
            }
        }

        private void AddStone(string island, Vector2 centre, int top, float radius, bool cluster)
        {
            int seed = _stones.Count * 7 + 3;
            int depth = 10 + (int)(Noise.Hash01(seed, 1, 0, 3111) * 14f);
            BuildPipe(centre, radius, top, depth, true, seed);
            _stones.Add(new Stone { Island = island, Centre = centre, Top = top, Radius = radius });
            _rimeRoute.Add((new Vector3(centre.x, top + 1.02f, centre.y), true, island.ToLowerInvariant()));
            _layout.Islands.Add(new IslandSpec { Name = island, Center = centre, Top = top, Radius = radius, Style = IslandStyle.Pipe, Seed = seed, Reachable = true, Checkpoint = new Vector3(centre.x, top + 1.02f, centre.y) });
            if (cluster)
            {
                // Shorter pipes huddle on the outside of the climbing ones, so each stop reads as a cluster of organ
                // pipes without anything standing in the way of the jumps.
                int extra = 1 + (int)(Noise.Hash01(seed, 2, 0, 3112) * 3f);
                for (int i = 0; i < extra; i++)
                {
                    float a = Noise.Hash01(seed, i, 3, 3113) * Mathf.PI * 2f;
                    Vector2 side = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius + 1.6f + Noise.Hash01(seed, i, 4, 3113) * 1.2f);
                    // Clear of the jumps, and of the ledge that winds round the spindle later.
                    if (TooCloseToRoute(side, 2.4f) || (side - _spindleCentre).magnitude < LedgeOuter + 3.5f)
                    {
                        continue;
                    }
                    int drop = 3 + (int)(Noise.Hash01(seed, i, 5, 3113) * 6f);
                    BuildPipe(Snap(side), 1.2f + Noise.Hash01(seed, i, 6, 3113) * 0.6f, top - drop, depth - 2, true, seed + 31 * (i + 1));
                }
            }
        }

        /// <summary>True when a point lies within the distance of the path between consecutive route stops.</summary>
        private bool TooCloseToRoute(Vector2 p, float distance)
        {
            for (int i = 1; i < _rimeRoute.Count; i++)
            {
                Vector2 a = new Vector2(_rimeRoute[i - 1].point.x, _rimeRoute[i - 1].point.z);
                Vector2 b = new Vector2(_rimeRoute[i].point.x, _rimeRoute[i].point.z);
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude > 0.001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                if ((a + ab * t - p).magnitude < distance)
                {
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ the gate and the shelf

        private Vector2 BuildGate(Vector2 start, float heading, float length, int top)
        {
            Vector2 dir = Dir(heading);
            Vector2 side = new Vector2(-dir.y, dir.x);
            for (float t = 0.5f; t <= length; t += 0.35f)
            {
                for (float w = -1.2f; w <= 1.21f; w += 0.4f)
                {
                    Vector2 p = start + dir * t + side * w;
                    int x = Mathf.FloorToInt(p.x);
                    int z = Mathf.FloorToInt(p.y);
                    Put(x, top, z, (Mathf.Abs(w) > 1f) ? BlockType.Verdigris : BlockType.Basalt);
                    for (int y = top - 3 - (int)(Noise.Hash01(x, 0, z, 3121) * 3f); y < top; y++)
                    {
                        Put(x, y, z, BlockType.Basalt);
                    }
                }
            }
            // Two pipes flank the end of the walkway like gateposts, with frost lanterns on top.
            Vector2 end = start + dir * length;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 post = Snap(end - dir * 1.5f + side * (2.9f * s));
                BuildPipe(post, 0.8f, top + 5, 12, true, 3130 + s);
                Put(Mathf.FloorToInt(post.x), top + 6, Mathf.FloorToInt(post.y), BlockType.FrostLantern);
            }
            _rimeRoute.Add((new Vector3(end.x - dir.x * 1.2f, top + 1.02f, end.y - dir.y * 1.2f), false, "gate"));
            _layout.Islands.Add(new IslandSpec { Name = "Gate", Center = start + dir * (length * 0.6f), Top = top, Radius = length * 0.5f, Style = IslandStyle.Pipe, Reachable = true, Checkpoint = _def.start });
            return end;
        }

        private void BuildShelf(Vector2 centre, float radius, int top)
        {
            int reach = Mathf.CeilToInt(radius + 2f);
            int cx = Mathf.FloorToInt(centre.x);
            int cz = Mathf.FloorToInt(centre.y);
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                for (int z = cz - reach; z <= cz + reach; z++)
                {
                    float dx = x + 0.5f - centre.x;
                    float dz = z + 0.5f - centre.y;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    float a = Mathf.Atan2(dz, dx);
                    // Ragged on the far sides, clean where the route arrives (south-west) and leaves (north).
                    float ragged = Noise.Perlin2(Mathf.Cos(a) * 2.1f, Mathf.Sin(a) * 2.1f, 3141) * 1.6f;
                    bool routeSide = dz > radius * 0.6f || (dx < 0f && dz < 0f);
                    float edge = radius + (routeSide ? 0f : ragged);
                    if (d > edge)
                    {
                        continue;
                    }
                    int thickness = 2 + (int)((1f - d / edge) * 3f) + (Noise.Hash01(x, 0, z, 3142) > 0.85f ? 2 : 0);
                    for (int y = top - thickness; y <= top; y++)
                    {
                        Put(x, y, z, y == top ? BlockType.Snow : BlockType.PackedIce);
                    }
                    // Ice hangs in long blades under the middle of the shelf.
                    if (d < edge - 2f && Noise.Hash01(x, 1, z, 3143) > 0.9f)
                    {
                        int blade = 3 + (int)(Noise.Hash01(x, 2, z, 3143) * 7f);
                        for (int k = 1; k <= blade; k++)
                        {
                            Put(x, top - thickness - k, z, BlockType.PackedIce);
                        }
                    }
                }
            }
            // A low basalt outcrop to lean on, and four frost lanterns on copper posts.
            BuildPipe(Snap(centre + new Vector2(3.5f, -2.5f)), 1.6f, top + 2, 3, true, 3144);
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 0.5f;
                Vector2 p = Snap(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius - 1.5f));
                if (TooCloseToRoute(p, 1.2f))
                {
                    continue;
                }
                PlaceFrostPost(Mathf.FloorToInt(p.x), top + 1, Mathf.FloorToInt(p.y), 2);
            }
            _rimeRoute.Add((new Vector3(centre.x, top + 1.02f, centre.y), true, "rime shelf"));
            _rimeRoute.Add((new Vector3(Mathf.Floor(centre.x) + 1f, top + 1.02f, centre.y + radius - 1.2f), false, "shelf edge"));
            _layout.Islands.Add(new IslandSpec { Name = "Rime shelf", Center = centre, Top = top, Radius = radius, Style = IslandStyle.Shelf, Reachable = true, Checkpoint = new Vector3(centre.x, top + 1.02f, centre.y) });
        }

        private void PlaceFrostPost(int x, int y, int z, int height)
        {
            for (int k = 0; k < height; k++)
            {
                Put(x, y + k, z, BlockType.Verdigris);
            }
            Put(x, y + height, z, BlockType.FrostLantern);
        }

        // ------------------------------------------------------------------ the harp span

        /// <summary>
        /// A two-wide copper beam (cells beamX and beamX + 1) from the shelf's edge north to the comb, with gaps to
        /// jump at the given offsets, under copper frames strung like harps.
        /// </summary>
        private void BuildHarpSpan(int beamX, int fromZ, int toZ, int top, int[] gapsAt)
        {
            var gaps = new HashSet<int>();
            foreach (int g in gapsAt)
            {
                gaps.Add(fromZ + g);
                gaps.Add(fromZ + g + 1);
            }
            for (int z = fromZ; z < toZ; z++)
            {
                if (gaps.Contains(z))
                {
                    continue;
                }
                for (int x = beamX; x <= beamX + 1; x++)
                {
                    Put(x, top, z, BlockType.Verdigris);
                    Put(x, top - 1, z, (z % 3 == 0) ? BlockType.Verdigris : BlockType.Air);
                }
            }
            for (int z = fromZ + 2; z < toZ; z += 6)
            {
                for (int y = top - 4; y <= top + 6; y++)
                {
                    Put(beamX - 2, y, z, BlockType.Verdigris);
                    Put(beamX + 3, y, z, BlockType.Verdigris);
                }
                for (int x = beamX - 2; x <= beamX + 3; x++)
                {
                    Put(x, top + 6, z, BlockType.Verdigris);
                }
                Put(beamX + (z / 6 % 2), top + 5, z, BlockType.FrostLantern);
            }
            float lineX = beamX + 1f;
            _rimeRoute.Add((new Vector3(lineX, top + 1.02f, fromZ + 1.5f), false, "harp span"));
            int last = fromZ;
            foreach (int g in gapsAt)
            {
                _rimeRoute.Add((new Vector3(lineX, top + 1.02f, fromZ + g - 1.2f), false, "harp gap"));
                _rimeRoute.Add((new Vector3(lineX, top + 1.02f, fromZ + g + 3.2f), true, "harp span"));
                last = fromZ + g + 2;
            }
            _rimeRoute.Add((new Vector3(lineX, top + 1.02f, toZ - 0.8f), false, "harp end"));
            for (int z = fromZ; z < toZ; z += 6)
            {
                _layout.Islands.Add(new IslandSpec { Name = "Harp span", Center = new Vector2(lineX, z + 3f), Top = top, Radius = 3f, Style = IslandStyle.Pipe, Reachable = true, Checkpoint = new Vector3(lineX, top + 1.02f, last + 1.5f) });
            }
        }

        // ------------------------------------------------------------------ the spindle, its ledge and the crown

        private float SpindleRadius(float angle)
        {
            // Fluted like an organ pipe: twelve shallow grooves around it.
            return 7.6f + 0.55f * (0.5f + 0.5f * Mathf.Cos(angle * 12f));
        }

        private void BuildSpindle(Vector2 centre, int crownTop)
        {
            int reach = 10;
            int cx = Mathf.FloorToInt(centre.x);
            int cz = Mathf.FloorToInt(centre.y);
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                for (int z = cz - reach; z <= cz + reach; z++)
                {
                    float dx = x + 0.5f - centre.x;
                    float dz = z + 0.5f - centre.y;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    float a = Mathf.Atan2(dz, dx);
                    float r = SpindleRadius(a);
                    if (d > r)
                    {
                        continue;
                    }
                    // The underside narrows to a long point of separate drums, like a stalactite of pipes.
                    float taper = d / r;
                    int bottom = 6 + (int)(taper * taper * 30f) + (int)(Noise.Hash01(x, 0, z, 3151) * 4f);
                    for (int y = bottom; y <= crownTop; y++)
                    {
                        bool groove = Mathf.Cos(a * 12f) < -0.7f;
                        BlockType block = groove && (y % 7 == 0) ? BlockType.PackedIce : BlockType.Basalt;
                        Put(x, y, z, block);
                    }
                }
            }
        }

        /// <summary>
        /// A three-wide ledge clinging to the spindle, climbing a block every few steps clockwise from the landing
        /// at the last ring pipe up to the crown. Some steps are missing: those are jumps.
        /// </summary>
        private void BuildLedge(Vector2 centre, float startAngle, int startTop, int crownTop, HashSet<int> gapsBefore)
        {
            // The landing juts out towards the last ring pipe, one block above it.
            int landingTop = startTop;
            for (float a = startAngle - 0.18f; a <= startAngle + 0.18f; a += 0.02f)
            {
                for (float r = LedgeInner; r <= 13.1f; r += 0.3f)
                {
                    int x = Mathf.FloorToInt(centre.x + Mathf.Cos(a) * r);
                    int z = Mathf.FloorToInt(centre.y + Mathf.Sin(a) * r);
                    for (int y = landingTop - 2; y <= landingTop; y++)
                    {
                        Put(x, y, z, y == landingTop ? BlockType.Snow : BlockType.Basalt);
                    }
                }
            }
            Vector2 landingDir = new Vector2(Mathf.Cos(startAngle), Mathf.Sin(startAngle));
            Vector2 landing = centre + landingDir * 11.5f;
            _rimeRoute.Add((new Vector3(landing.x, landingTop + 1.02f, landing.y), true, "spindle landing"));
            _rimeRoute.Add((new Vector3(centre.x + landingDir.x * LedgeWalk, landingTop + 1.02f, centre.y + landingDir.y * LedgeWalk), false, "spindle ledge"));
            _layout.Islands.Add(new IslandSpec { Name = "The spindle", Center = centre, Top = crownTop, Radius = LedgeOuter, Style = IslandStyle.Pipe, Reachable = true, Checkpoint = new Vector3(landing.x, landingTop + 1.02f, landing.y) });

            float angleStep = LedgeStepLength / LedgeWalk;
            float angle = startAngle - angleStep * 0.5f;
            int height = landingTop;
            int stepIndex = 0;
            bool afterGap = false;
            while (height < crownTop)
            {
                if (gapsBefore.Contains(stepIndex) && !afterGap)
                {
                    // A missing stretch of ledge, as long as one step: jump it.
                    angle -= angleStep;
                    afterGap = true;
                    continue;
                }
                height++;
                float from = angle;
                float to = angle - angleStep;
                for (float a = to; a <= from + 0.001f; a += 0.015f)
                {
                    for (float r = LedgeInner; r <= LedgeOuter; r += 0.3f)
                    {
                        int x = Mathf.FloorToInt(centre.x + Mathf.Cos(a) * r);
                        int z = Mathf.FloorToInt(centre.y + Mathf.Sin(a) * r);
                        int underside = height - 1 - (int)(Noise.Hash01(x, height, z, 3161) * 2f);
                        for (int y = underside; y <= height; y++)
                        {
                            Put(x, y, z, y == height ? BlockType.Snow : BlockType.Basalt);
                        }
                        // Keep headroom clear: the step above must not roof this one.
                        for (int y = height + 1; y <= height + 3; y++)
                        {
                            if (_v.Get(x, y, z) == BlockType.Snow || _v.Get(x, y, z) == BlockType.Basalt)
                            {
                                if (r > SpindleRadius(a) + 0.2f)
                                {
                                    _v.SetRaw(x, y, z, BlockType.Air);
                                }
                            }
                        }
                    }
                }
                float mid = (from + to) * 0.5f;
                var walk = new Vector3(centre.x + Mathf.Cos(mid) * LedgeWalk, height + 1.02f, centre.y + Mathf.Sin(mid) * LedgeWalk);
                _rimeRoute.Add((walk, afterGap, afterGap ? "ledge jump" : "spindle ledge"));
                if (stepIndex % 9 == 4)
                {
                    // Frost lanterns on the outer rim mark the way round in the dark.
                    var post = new Vector2(centre.x + Mathf.Cos(mid) * (LedgeOuter - 0.4f), centre.y + Mathf.Sin(mid) * (LedgeOuter - 0.4f));
                    Put(Mathf.FloorToInt(post.x), height + 1, Mathf.FloorToInt(post.y), BlockType.FrostLantern);
                }
                afterGap = false;
                angle = to;
                stepIndex++;
            }
            _ledgeEndAngle = angle;
        }

        private float _ledgeEndAngle;

        private void BuildCrown(Vector2 centre, int floor)
        {
            int cx = Mathf.FloorToInt(centre.x);
            int cz = Mathf.FloorToInt(centre.y);
            for (int x = cx - 9; x <= cx + 9; x++)
            {
                for (int z = cz - 9; z <= cz + 9; z++)
                {
                    float dx = x + 0.5f - centre.x;
                    float dz = z + 0.5f - centre.y;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    float r = SpindleRadius(Mathf.Atan2(dz, dx));
                    if (d > r)
                    {
                        continue;
                    }
                    BlockType floorBlock = d > r - 1f ? BlockType.Verdigris : (Noise.Hash01(x, floor, z, 3171) < 0.3f ? BlockType.Snow : BlockType.Basalt);
                    Put(x, floor, z, floorBlock);
                    for (int y = floor + 1; y <= floor + 8; y++)
                    {
                        _v.SetRaw(x, y, z, BlockType.Air);
                    }
                }
            }
            // Dais of ice ringed with copper, and the beacon's plinth.
            for (int x = cx - 3; x <= cx + 3; x++)
            {
                for (int z = cz - 3; z <= cz + 3; z++)
                {
                    int d = Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(z - cz));
                    Put(x, floor + 1, z, d == 3 ? BlockType.Verdigris : BlockType.PackedIce);
                    if (d <= 1)
                    {
                        Put(x, floor + 2, z, BlockType.PackedIce);
                    }
                }
            }
            Put(cx, floor + 2, cz, BlockType.Verdigris);
            _layout.Beacon = new Vector3(cx + 0.5f, floor + 3, cz + 0.5f);

            // Frost lanterns on six copper posts, and tall thin pipes around the rim that read from far below. The
            // ledge arrives on one side and the finish faces east, so both stay open.
            float arrive = _ledgeEndAngle;
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) / 6f * Mathf.PI * 2f;
                int x = Mathf.FloorToInt(centre.x + Mathf.Cos(a) * 5f);
                int z = Mathf.FloorToInt(centre.y + Mathf.Sin(a) * 5f);
                PlaceFrostPost(x, floor + 1, z, 1);
            }
            int[] heights = { 18, 9, 24, 13, 7 };
            for (int i = 0; i < heights.Length; i++)
            {
                float a = arrive + 0.9f + i * 1.0f;
                Vector2 p = Snap(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 6.4f);
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 0f)) < 30f)
                {
                    continue;
                }
                BuildPipe(p, 1.1f, floor + heights[i], heights[i], true, 3180 + i);
            }
            _layout.Islands.Add(new IslandSpec { Name = "Summit", Center = centre, Top = floor, Radius = 8f, Style = IslandStyle.Summit, Reachable = true, Checkpoint = _def.finish });
        }

        /// <summary>Lone pipes standing off the route, for depth and silhouette, kept clear of every jump.</summary>
        private void BuildScatteredPipes(Vector2 spindle)
        {
            for (int i = 0; i < 26; i++)
            {
                float a = Noise.Hash01(i, 0, 0, 3191) * Mathf.PI * 2f;
                float dist = 26f + Noise.Hash01(i, 1, 0, 3191) * 40f;
                Vector2 p = Snap(spindle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * dist);
                if (p.x < 6f || p.y < 6f || p.x > _v.SizeX - 6 || p.y > _v.SizeZ - 6 || TooCloseToRoute(p, 6f) || (p - spindle).magnitude < 24f)
                {
                    continue;
                }
                // Keep clear of level 1's summit, which sits at the region's near corner.
                if ((p - new Vector2(_def.start.x, _def.start.z)).magnitude < 18f)
                {
                    continue;
                }
                int top = 20 + (int)(Noise.Hash01(i, 2, 0, 3191) * 50f);
                float radius = 1.2f + Noise.Hash01(i, 3, 0, 3191) * 2.2f;
                BuildPipe(p, radius, top, 8 + (int)(radius * 7f), true, 3200 + i);
            }
            // A tall bourdon pipe in the middle of the organ ring's sweep, far taller than the rest.
            Vector2 bourdon = Snap(spindle + new Vector2(-21f, 14f));
            if (!TooCloseToRoute(bourdon, 5f))
            {
                BuildPipe(bourdon, 2.6f, 62, 40, true, 3230);
            }
        }

        /// <summary>Icicles under every overhang of snow, ice and basalt.</summary>
        private IEnumerable<object> HangIcicles()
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
                        if (b != BlockType.PackedIce && b != BlockType.Basalt && b != BlockType.Verdigris)
                        {
                            continue;
                        }
                        if (_v.Get(x, y - 1, z) == BlockType.Air && Noise.Hash01(x, y, z, 3241) < (b == BlockType.PackedIce ? 0.35f : 0.06f))
                        {
                            Put(x, y - 1, z, BlockType.Icicle);
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ names, hints, the whale and the views

        private void DescribeRimeSpindle(Vector2 spindle, float ringRadius, int crownTop)
        {
            _layout.Banners["Gate"] = ("The gate", "Out of the old summit, into the cold");
            _layout.Banners["Shatterpipes"] = ("The shatterpipes", "Every hop a block higher");
            _layout.Banners["Rime shelf"] = ("The rime shelf", "Ice thin enough to see the sky through");
            _layout.Banners["Harp span"] = ("The harp span", "Old copper, and the wind in its strings");
            _layout.Banners["The comb"] = ("The comb", "Down, then up again");
            _layout.Banners["Organ ring"] = ("The organ ring", "Round and up");
            _layout.Banners["The spindle"] = ("The spindle", "Hold close to the stone");
            _layout.Banners["Summit"] = ("The crown", "Top of the rime spindle");
            _layout.PlaceHints.Add(new PlaceHint { Id = "jump", Island = "Gate", MinHeight = -1000f, Text = "Run and jump from the very edge. Basalt is slow to mine" });
            _layout.PlaceHints.Add(new PlaceHint { Id = "drop", Island = "The comb", MinHeight = -1000f, Text = "Walk, don't run, before the drops: the teeth are narrow" });

            // Under the clouds, rising beside the shelf, circling the spindle high and wide, diving again far out.
            float under = -80f - _def.Origin.y;
            Vector3 c = new Vector3(spindle.x, 0f, spindle.y);
            // Level 1 lies below and to the south-west (towards -x and -z), so the whale rises and dives on the far
            // side and only crosses that way high above it.
            _layout.WhaleLoop = new[]
            {
                c + new Vector3(60f, under, 110f),
                c + new Vector3(60f, 10f, 100f),
                c + new Vector3(40f, 50f, 80f),
                c + new Vector3(-20f, 78f, 70f),
                c + new Vector3(-60f, 96f, 30f),
                c + new Vector3(-40f, 108f, -20f),
                c + new Vector3(20f, 96f, -60f),
                c + new Vector3(70f, 76f, -40f),
                c + new Vector3(100f, 50f, 20f),
                c + new Vector3(110f, 0f, 80f),
                c + new Vector3(90f, under, 110f)
            };
            _layout.WhaleTitlePath = new[]
            {
                c + new Vector3(-160f, 70f, 40f),
                c + new Vector3(-90f, 72f, 70f),
                c + new Vector3(0f, 80f, 90f),
                c + new Vector3(90f, 78f, 60f),
                c + new Vector3(160f, 70f, 0f),
                c + new Vector3(120f, 40f, -160f),
                c + new Vector3(-120f, 40f, -160f)
            };
            _layout.WhaleShotPoint = 4;
            _layout.WhaleShotLook = c + new Vector3(-60f, 96f, 30f);

            Vector3 Stop(string label)
            {
                foreach (var stop in _rimeRoute)
                {
                    if (stop.label == label)
                    {
                        return stop.point;
                    }
                }
                return _def.start;
            }
            Vector3 beacon = _layout.Beacon;
            Stone pipe3 = _stones[3];
            Stone lastPipe = _stones[6];
            IslandSpec shelf = _layout.Find("Rime shelf");
            Stone firstTooth = _stones.Find(s => s.Island == "The comb");
            Stone lastTooth = _stones.FindLast(s => s.Island == "The comb");
            Stone ring4 = _stones.FindAll(s => s.Island == "Organ ring")[4];
            Vector3 Feet(Stone s) => new Vector3(s.Centre.x, s.Top + 1.02f, s.Centre.y);

            AddView("gate", _def.start, Feet(pipe3), pitchOffset: -4f);
            AddView("shatterpipes", Feet(pipe3), Flat(shelf.Center, shelf.Top));
            AddView("rime-shelf", shelf.Checkpoint, Stop("harp end"));
            AddView("harp-span", Stop("harp span"), Feet(firstTooth) + Vector3.up * 2f);
            AddView("comb", Feet(lastTooth), Feet(firstTooth) + Vector3.down * 2f);
            AddView("organ-ring", Feet(ring4), new Vector3(spindle.x, crownTop - 10f, spindle.y));
            Vector3 ledgeView = Stop("ledge jump");
            AddView("spindle-ledge", ledgeView, ledgeView + (ledgeView - new Vector3(spindle.x, ledgeView.y, spindle.y)).normalized * 20f + Vector3.down * 14f);
            AddView("crown", _def.finish, Feet(lastPipe) + Vector3.down * 4f);
            AddView("underside", Feet(lastPipe), new Vector3(shelf.Center.x, shelf.Top - 6f, shelf.Center.y), pitchOffset: -6f);
            AddView("night", Feet(ring4), beacon + Vector3.up * 4f, 0.86f);
            AddView("whale", _def.finish, _layout.WhaleShotLook, kind: ViewKind.Whale);
        }

        private void BuildRimeRoute()
        {
            var r = _layout.Route;
            foreach (var stop in _rimeRoute)
            {
                r.Add(new RouteWaypoint(stop.point, false, stop.label) { Jump = stop.jump });
            }
            r.Add(new RouteWaypoint(_layout.Beacon + Vector3.down * 0.5f, false, "beacon"));
            _layout.FinishYaw = 90f;
        }
    }
}
