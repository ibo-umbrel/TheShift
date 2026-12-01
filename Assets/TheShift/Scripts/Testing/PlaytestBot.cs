using System.Collections;
using System.Collections.Generic;
using TheShift.Player;
using TheShift.World;
using UnityEngine;

namespace TheShift.Testing
{
    /// <summary>
    /// Automated player for the scripted playtest. It drives the real input layer (move, look, jump, mine, place)
    /// along the designed route: gathers blocks, deliberately falls once, bridges gaps, climbs by pillaring and
    /// walks the cave up to the summit. It never edits the world directly.
    /// </summary>
    public sealed class PlaytestBot : MonoBehaviour
    {
        public string Phase { get; private set; } = "idle";
        public int WaypointIndex { get; private set; }
        public int WaypointCount { get; private set; }
        public int Teleports { get; private set; }
        public bool Running { get; private set; }
        public bool Done { get; private set; }
        public bool FallTestPassed { get; private set; }
        public string Failure { get; private set; } = "";
        public readonly List<string> Log = new List<string>();

        private GameDirector _d;
        private PlayerController _p;
        private PlayerInteraction _inter;
        private GameInput _in;
        private GameWorld _world;

        public void Begin(bool skipFallTest)
        {
            if (Running)
            {
                return;
            }
            _d = GameDirector.Instance;
            _p = _d.Player;
            _inter = _d.Interaction;
            _world = _d.World;
            _in = _p.Input;
            StartCoroutine(Run(skipFallTest));
        }

        private void Note(string text)
        {
            string line = $"[{Time.time:F1}] {text}";
            Log.Add(line);
            Debug.Log("[TheShift bot] " + text);
            PlaytestBridge.Event(text);
        }

        private void SetLook(float yaw, float pitch)
        {
            _in.HasLookOverride = true;
            _in.OverrideYaw = yaw;
            _in.OverridePitch = Mathf.Clamp(pitch, -89f, 89f);
        }

        private void AimAt(Vector3 point)
        {
            Vector3 d = point - _p.EyePosition;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            SetLook(yaw, pitch);
        }

        private IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                yield return null;
            }
        }

        private IEnumerator Run(bool skipFallTest)
        {
            Running = true;
            _in.Scripted = true;
            _in.ClearScripted();
            SetLook(_p.Yaw, _p.Pitch);
            yield return Frames(5);

            Phase = "gather";
            yield return Gather(14);
            Note($"gathered {_inter.Inventory.CountAll()} blocks");

            if (!skipFallTest)
            {
                Phase = "fall test";
                yield return FallTest();
            }

            Phase = "gather";
            yield return Gather(64);
            Note($"gathered {_inter.Inventory.CountAll()} blocks");

            var route = _world.Layout.Route;
            WaypointCount = route.Count;
            for (int i = 1; i < route.Count; i++)
            {
                WaypointIndex = i;
                Phase = "route: " + route[i].Label;
                yield return NavigateTo(route[i]);
                if (_d.State == GameState.Ending)
                {
                    break;
                }
            }

            Phase = "waiting for ending";
            float wait = 0f;
            while (_d.State != GameState.Ending && wait < 6f)
            {
                _in.Move = new Vector2(0, 0.3f);
                wait += Time.deltaTime;
                yield return null;
            }
            _in.ClearScripted();
            if (_d.State == GameState.Ending)
            {
                Phase = "summit reached";
                Done = true;
                Note($"summit reached in {_d.PlayTime:F0}s with {Teleports} rescue teleports");
            }
            else
            {
                Failure = "route finished but the ending did not trigger";
                Phase = "failed";
                Note(Failure);
            }
            Running = false;
        }

        // ---------------------------------------------------------------- gathering

        private static bool GoodToMine(BlockType t)
        {
            switch (t)
            {
                case BlockType.Grass:
                case BlockType.Dirt:
                case BlockType.Stone:
                case BlockType.StrataOchre:
                case BlockType.StrataRust:
                case BlockType.StrataCream:
                case BlockType.MossStone:
                case BlockType.Sand:
                    return true;
                default:
                    return false;
            }
        }

        private IEnumerator Gather(int target)
        {
            int failures = 0;
            while (_inter.Inventory.CountAll() < target && failures < 12)
            {
                if (_d.State == GameState.Ending)
                {
                    yield break;
                }
                Vector3Int? candidate = FindMineable();
                if (candidate == null)
                {
                    // Step a little and look again.
                    _in.Move = new Vector2(0.6f, 0.6f);
                    yield return new WaitForSeconds(0.4f);
                    _in.Move = Vector2.zero;
                    failures++;
                    continue;
                }
                Vector3Int c = candidate.Value;
                BlockType before = _world.GetBlock(c);
                AimAt(new Vector3(c.x + 0.5f, c.y + 0.98f, c.z + 0.5f));
                yield return null;
                _in.MineHeld = true;
                float t = 0f;
                while (_world.GetBlock(c) == before && t < 3.5f)
                {
                    AimAt(new Vector3(c.x + 0.5f, c.y + 0.98f, c.z + 0.5f));
                    t += Time.deltaTime;
                    yield return null;
                }
                _in.MineHeld = false;
                if (_world.GetBlock(c) == before)
                {
                    failures++;
                }
                yield return null;
            }
        }

        private Vector3Int? FindMineable()
        {
            Vector3 feet = _p.Position;
            Vector3Int f = Vector3Int.FloorToInt(feet);
            Vector3Int best = default;
            float bestScore = float.MaxValue;
            bool found = false;
            int[] levels = { -1, 0, 1, -2 };
            foreach (int dy in levels)
            for (int r = 2; r <= 4; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r)
                        {
                            continue;
                        }
                        var c = new Vector3Int(f.x + dx, f.y + dy, f.z + dz);
                        if (!GoodToMine(_world.GetBlock(c)))
                        {
                            continue;
                        }
                        // Keep the island's rim intact: only dig where there is ground below, from an exposed top.
                        if (!_world.IsSolid(c.x, c.y - 1, c.z) || _world.IsSolid(c.x, c.y + 1, c.z))
                        {
                            continue;
                        }
                        Vector3 aim = new Vector3(c.x + 0.5f, c.y + 0.98f, c.z + 0.5f);
                        if (!VoxelRaycast.Cast(_world.Volume, _p.EyePosition, aim - _p.EyePosition, GameConfig.ReachDistance - 0.2f, out VoxelHit hit))
                        {
                            continue;
                        }
                        if (hit.Block != c && hit.Block != c + Vector3Int.up)
                        {
                            continue;
                        }
                        float score = r + Mathf.Abs(dy + 1) * 2f + Noise.Hash01(c.x, c.y, c.z, 5) * 0.5f;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            best = c;
                            found = true;
                        }
                    }
                }
            }
            return found ? best : (Vector3Int?)null;
        }

        // ---------------------------------------------------------------- fall test

        private IEnumerator FallTest()
        {
            float yaw = ClearestEdgeHeading();
            int fallsBefore = _d.Fall.FallCount;
            float t = 0f;
            SetLook(yaw, -5f);
            _in.Move = new Vector2(0, 1);
            while (!_d.Fall.Active && t < 12f)
            {
                if (t > 0.6f && new Vector2(_p.Velocity.x, _p.Velocity.z).magnitude < 0.2f && _p.Grounded)
                {
                    _in.JumpPressed = true;
                }
                t += Time.deltaTime;
                yield return null;
                _in.JumpPressed = false;
            }
            _in.Move = Vector2.zero;
            if (!_d.Fall.Active)
            {
                Note("fall test: never fell off the edge");
                yield break;
            }
            Note("fall test: falling");
            float lowest = _p.Position.y;
            t = 0f;
            while (_d.Fall.Active && t < 20f)
            {
                lowest = Mathf.Min(lowest, _p.Position.y);
                t += Time.deltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);
            bool backOnIsland = _p.Grounded && _p.Position.y > 40f;
            FallTestPassed = _d.Fall.FallCount > fallsBefore && backOnIsland;
            Note($"fall test: lowest point {lowest:F0}, respawned at {_p.Position.y:F0}, passed={FallTestPassed}");
        }

        /// <summary>The heading with the shortest walk to the island's edge that avoids water, trees and walls.</summary>
        private float ClearestEdgeHeading()
        {
            Vector3 start = _p.Position;
            int feetY = Mathf.FloorToInt(start.y + 0.05f);
            float bestYaw = 0f;
            float bestDistance = float.MaxValue;
            for (int a = 0; a < 24; a++)
            {
                float yaw = a * 15f;
                Vector3 dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                int y = feetY;
                for (float t = 0.5f; t < 30f; t += 0.5f)
                {
                    Vector3 p = start + dir * t;
                    int x = Mathf.FloorToInt(p.x);
                    int z = Mathf.FloorToInt(p.z);
                    BlockType at = _world.GetBlock(new Vector3Int(x, y, z));
                    BlockType below = _world.GetBlock(new Vector3Int(x, y - 1, z));
                    if (at == BlockType.Water || below == BlockType.Water || Blocks.IsSolid(_world.GetBlock(new Vector3Int(x, y + 1, z))))
                    {
                        break;
                    }
                    if (Blocks.IsSolid(at))
                    {
                        y++; // a one-block step
                        continue;
                    }
                    if (!Blocks.IsSolid(below) && !_world.IsSolid(x, y - 2, z) && !_world.IsSolid(x, y - 3, z))
                    {
                        if (t < bestDistance)
                        {
                            bestDistance = t;
                            bestYaw = yaw;
                        }
                        break;
                    }
                    if (!Blocks.IsSolid(below))
                    {
                        y--;
                    }
                }
            }
            return bestYaw;
        }

        // ---------------------------------------------------------------- navigation

        private IEnumerator NavigateTo(RouteWaypoint wp)
        {
            // Top up on blocks while there is natural ground underfoot, before a stretch that needs building.
            if (wp.AllowBuild && _inter.Inventory.CountAll() < 50 && _p.Grounded && OnNaturalGround())
            {
                _in.Move = Vector2.zero;
                yield return Gather(80);
            }
            float elapsed = 0f;
            float stuckTimer = 0f;
            Vector3 lastCheck = _p.Position;
            float jumpCooldown = 0f;
            float best = float.MaxValue;
            float sinceImproved = 0f;
            float improvedAt = Time.time;
            float startedAt = Time.time;
            float diagTimer = 0f;
            float gatherCooldown = 0f;
            while (true)
            {
                if (_d.State == GameState.Ending)
                {
                    yield break;
                }
                if (_d.Fall.Active)
                {
                    _in.ClearScripted();
                    Note($"fell while heading for {wp.Label}");
                    while (_d.Fall.Active)
                    {
                        yield return null;
                    }
                    yield return new WaitForSeconds(0.3f);
                    continue;
                }

                Vector3 pos = _p.Position;
                Vector3 to = wp.Position - pos;
                float horizontal = new Vector2(to.x, to.z).magnitude;
                if (horizontal < 0.7f && Mathf.Abs(to.y) < 1.7f)
                {
                    _in.Move = Vector2.zero;
                    yield break;
                }

                elapsed += Time.deltaTime;
                gatherCooldown -= Time.deltaTime;
                float score = horizontal + Mathf.Abs(to.y) * 1.5f;
                if (score < best - 0.5f)
                {
                    best = score;
                    improvedAt = Time.time;
                }
                sinceImproved = Time.time - improvedAt;
                if (sinceImproved > 25f || Time.time - startedAt > 150f)
                {
                    Rescue(wp, sinceImproved > 25f ? "no progress for 25s" : "gave up after 150s");
                    yield break;
                }

                diagTimer -= Time.deltaTime;
                if (diagTimer <= 0f)
                {
                    diagTimer = 6f;
                    Note($"to {wp.Label}: dist {horizontal:F1} dy {to.y:F1} inv {_inter.Inventory.CountAll()} grounded {_p.Grounded} water {_p.InWater} pos {_p.Position}");
                }

                if (wp.AllowBuild && _inter.Inventory.CountAll() < 6 && _p.Grounded && gatherCooldown <= 0f)
                {
                    _in.Move = Vector2.zero;
                    int before = _inter.Inventory.CountAll();
                    yield return Gather(40);
                    if (_inter.Inventory.CountAll() <= before)
                    {
                        gatherCooldown = 8f;
                        Note("nothing to gather here");
                    }
                    yield return null;
                    continue;
                }

                float heading = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                Vector3 dir = new Vector3(to.x, 0, to.z).normalized;
                int feetY = Mathf.FloorToInt(pos.y + 0.05f);
                Vector3 ahead = pos + dir * 0.75f;
                int ax = Mathf.FloorToInt(ahead.x);
                int az = Mathf.FloorToInt(ahead.z);
                bool groundAhead = _world.IsSolid(ax, feetY - 1, az);
                bool wallLow = _world.IsSolid(ax, feetY, az);
                bool wallHigh = _world.IsSolid(ax, feetY + 1, az);
                bool needUp = to.y > 1.2f;

                if (_p.Grounded && wallLow && wallHigh)
                {
                    if (needUp && wp.AllowBuild && _inter.Inventory.CountAll() > 0)
                    {
                        yield return Pillar();
                    }
                    else
                    {
                        yield return MineCell(new Vector3Int(ax, feetY + 1, az));
                        yield return MineCell(new Vector3Int(ax, feetY, az));
                    }
                    yield return null;
                    continue;
                }

                bool smallDropAhead = false;
                if (_p.Grounded && !groundAhead && !wallLow && horizontal > 0.9f)
                {
                    int drop = 0;
                    for (int k = 2; k <= 4; k++)
                    {
                        if (_world.IsSolid(ax, feetY - k, az))
                        {
                            drop = k;
                            break;
                        }
                    }
                    bool smallDrop = drop > 0 && !needUp;
                    smallDropAhead = smallDrop;
                    if (!smallDrop && wp.AllowBuild)
                    {
                        if (needUp && to.y > 2.2f)
                        {
                            yield return Pillar();
                        }
                        else
                        {
                            yield return Bridge(heading);
                        }
                        yield return null;
                        continue;
                    }
                }

                if (_p.Grounded && needUp && wp.AllowBuild && horizontal < 1.2f)
                {
                    // Standing under the target: climb straight up.
                    yield return Pillar();
                    yield return null;
                    continue;
                }

                SetLook(heading, -12f);
                // Like a careful player, sneak along narrow ground so a misstep never walks off the side.
                _in.Sneak = NearEdge(pos) && !smallDropAhead;
                _in.Move = new Vector2(0, 1);
                jumpCooldown -= Time.deltaTime;

                stuckTimer += Time.deltaTime;
                if (stuckTimer > 1.2f)
                {
                    float moved = Vector3.Distance(lastCheck, _p.Position);
                    if (moved < 0.35f)
                    {
                        if (jumpCooldown <= 0f && _p.Grounded)
                        {
                            _in.JumpPressed = true;
                            jumpCooldown = 0.8f;
                        }
                        _stuckAccum += stuckTimer;
                        if (_stuckAccum > 12f)
                        {
                            Rescue(wp, "stuck for 12s");
                            _stuckAccum = 0f;
                            yield break;
                        }
                    }
                    else
                    {
                        _stuckAccum = 0f;
                    }
                    lastCheck = _p.Position;
                    stuckTimer = 0f;
                }
                yield return null;
                _in.JumpPressed = false;
            }
        }

        private float _stuckAccum;

        private bool NearEdge(Vector3 pos)
        {
            int y = Mathf.FloorToInt(pos.y - 0.05f);
            int x = Mathf.FloorToInt(pos.x);
            int z = Mathf.FloorToInt(pos.z);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!_world.IsSolid(x + dx, y, z + dz) && !_world.IsSolid(x + dx, y - 1, z + dz) && !_world.IsSolid(x + dx, y + 1, z + dz))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private bool OnNaturalGround()
        {
            Vector3Int below = Vector3Int.FloorToInt(_p.Position + Vector3.down * 0.1f);
            return GoodToMine(_world.GetBlock(below));
        }

        private void Rescue(RouteWaypoint wp, string reason)
        {
            Teleports++;
            Note($"rescue teleport to {wp.Label}: {reason}");
            _p.Teleport(wp.Position + Vector3.up * 0.1f, _p.Yaw, -10f);
        }

        private IEnumerator MineCell(Vector3Int c)
        {
            BlockType before = _world.GetBlock(c);
            if (!Blocks.Get(before).Mineable || Blocks.Get(before).Shape == BlockShape.None)
            {
                yield break;
            }
            _in.Move = Vector2.zero;
            Vector3 center = c + Vector3.one * 0.5f;
            float t = 0f;
            _in.MineHeld = true;
            while (_world.GetBlock(c) == before && t < 3.5f)
            {
                // Aim at the face nearest the eye so neighbouring blocks never get in the way.
                Vector3 toEye = _p.EyePosition - center;
                Vector3 face = Mathf.Abs(toEye.x) > Mathf.Abs(toEye.y) && Mathf.Abs(toEye.x) > Mathf.Abs(toEye.z) ? new Vector3(Mathf.Sign(toEye.x), 0, 0)
                    : (Mathf.Abs(toEye.y) > Mathf.Abs(toEye.z) ? new Vector3(0, Mathf.Sign(toEye.y), 0) : new Vector3(0, 0, Mathf.Sign(toEye.z)));
                AimAt(center + face * 0.48f);
                t += Time.deltaTime;
                yield return null;
            }
            _in.MineHeld = false;
            yield return null;
        }

        private IEnumerator Bridge(float heading)
        {
            float cardinal = Mathf.Round(heading / 90f) * 90f;
            _in.Sneak = true;
            _in.Move = new Vector2(0, 1);
            SetLook(cardinal, -10f);
            float t = 0f;
            float still = 0f;
            Vector3 last = _p.Position;
            while (t < 2f)
            {
                yield return null;
                t += Time.deltaTime;
                float moved = Vector3.Distance(last, _p.Position);
                last = _p.Position;
                still = moved < 0.004f ? still + Time.deltaTime : 0f;
                if (still > 0.15f)
                {
                    break;
                }
            }
            _in.Move = Vector2.zero;
            float[] pitches = { -58f, -45f, -70f, -35f };
            bool placed = false;
            foreach (float pitch in pitches)
            {
                SetLook(cardinal, pitch);
                yield return Frames(2);
                if (_inter.HasPlacementPreview || (_inter.HasTarget && _inter.Target.Distance < 3.5f))
                {
                    int before = _inter.BlocksPlaced;
                    _in.PlacePressed = true;
                    yield return null;
                    _in.PlacePressed = false;
                    yield return Frames(2);
                    if (_inter.BlocksPlaced > before)
                    {
                        placed = true;
                        break;
                    }
                }
            }
            // Stay sneaking while shuffling about at the edge.
            if (!placed)
            {
                // Nudge sideways and retry next loop.
                _in.Move = new Vector2(Random.value < 0.5f ? -1f : 1f, -0.3f);
                yield return new WaitForSeconds(0.25f);
                _in.Move = Vector2.zero;
            }
            else
            {
                _in.Move = new Vector2(0, 1);
                SetLook(cardinal, -10f);
                yield return new WaitForSeconds(0.3f);
                _in.Move = Vector2.zero;
            }
            _in.Sneak = false;
        }

        private IEnumerator Pillar()
        {
            _in.Move = Vector2.zero;
            SetLook(_p.Yaw, -89f);
            float t = 0f;
            while (!_p.Grounded && t < 1f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            // Clear headroom first: a jump lifts the head through the two cells above it.
            for (int k = 2; k <= 3; k++)
            {
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector3 offset = new Vector3((corner & 1) == 0 ? -0.29f : 0.29f, k + 0.05f, (corner & 2) == 0 ? -0.29f : 0.29f);
                    Vector3Int head = Vector3Int.FloorToInt(_p.Position + offset);
                    if (_world.IsSolid(head.x, head.y, head.z))
                    {
                        yield return MineCell(head);
                    }
                }
            }
            SetLook(_p.Yaw, -89f);
            yield return null;
            float startY = _p.Position.y;
            _in.JumpPressed = true;
            yield return null;
            _in.JumpPressed = false;
            t = 0f;
            float maxY = startY;
            while (_p.Position.y < startY + 1.08f && t < 0.7f)
            {
                t += Time.deltaTime;
                maxY = Mathf.Max(maxY, _p.Position.y);
                yield return null;
            }
            _in.PlacePressed = true;
            yield return null;
            _in.PlacePressed = false;
            t = 0f;
            while (!_p.Grounded && t < 1.5f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            yield return null;
            if (_p.Position.y < startY + 0.5f)
            {
                _pillarFailures++;
                Vector3Int above = Vector3Int.FloorToInt(_p.Position + Vector3.up * 2.05f);
                if (_pillarFailures % 5 == 1)
                {
                    Note($"pillar failed at {_p.Position}: rose {maxY - startY:F2}, above {_world.GetBlock(above)}/{_world.GetBlock(above + Vector3Int.up)}, inventory {_inter.Inventory.CountAll()}");
                }
                // Repeated failures in one spot: shuffle sideways to fresh footing and try again.
                if (Vector3.Distance(_p.Position, _lastPillarFail) < 0.05f)
                {
                    _in.Sneak = true;
                    _in.Move = new Vector2(Random.value < 0.5f ? -1f : 1f, Random.Range(-0.5f, 0.5f));
                    yield return new WaitForSeconds(0.35f);
                    _in.Move = Vector2.zero;
                    _in.Sneak = false;
                }
                _lastPillarFail = _p.Position;
            }
        }

        private Vector3 _lastPillarFail;

        private int _pillarFailures;
    }
}
