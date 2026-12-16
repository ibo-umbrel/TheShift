using System.Collections;
using System.Collections.Generic;
using TheShift.Player;
using TheShift.World;
using UnityEngine;

namespace TheShift.Testing
{
    /// <summary>
    /// Automated player for the scripted playtest. It drives the real input layer (move, look, jump, mine, place)
    /// along each level's designed route: gathers blocks, deliberately falls off to test the checkpoint, bridges
    /// gaps, climbs by pillaring, jumps the gaps a route marks as jumps, and carries on through each summit cutscene
    /// into the next level until the last summit. It never edits the world directly.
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
        /// <summary>Levels whose fall test has run, and whether each passed, e.g. "1:pass,2:pass".</summary>
        public string FallTests { get; private set; } = "";
        public int LevelsClimbed { get; private set; }
        public string Failure { get; private set; } = "";
        public readonly List<string> Log = new List<string>();

        private GameDirector _d;
        private PlayerController _p;
        private PlayerInteraction _inter;
        private GameInput _in;
        private GameWorld _world;
        private bool _restartRoute;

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

            FallTestPassed = true;
            while (true)
            {
                int level = _world.CurrentLevel;
                int teleportsBefore = Teleports;
                Note($"climbing level {level} from {_p.Position}, levels loaded {_world.ActiveLevelList()}");
                // Only the first level is built from gathered blocks; later ones are jumped.
                bool builds = HasBuildStretch();
                if (builds)
                {
                    Phase = "gather";
                    yield return Gather(14);
                    Note($"gathered {_inter.Inventory.CountAll()} blocks");
                }

                if (!skipFallTest)
                {
                    Phase = $"fall test (level {level})";
                    yield return FallTest();
                }

                if (builds)
                {
                    Phase = "gather";
                    yield return Gather(64);
                    Note($"gathered {_inter.Inventory.CountAll()} blocks");
                }

                var route = _world.Layout.Route;
                WaypointCount = route.Count;
                for (int i = 1; i < route.Count; i++)
                {
                    WaypointIndex = i;
                    Phase = $"level {level} route: " + route[i].Label;
                    yield return NavigateTo(route[i]);
                    if (_d.State == GameState.Ending || _d.State == GameState.Cutscene)
                    {
                        break;
                    }
                    if (_restartRoute)
                    {
                        // A fall wakes the player at the level's checkpoint, its start: follow the route again from there.
                        _restartRoute = false;
                        Note("back at the checkpoint after a fall, following the route again");
                        i = 0;
                    }
                }

                Phase = $"waiting for level {level} summit";
                float wait = 0f;
                while (_d.State != GameState.Ending && _d.State != GameState.Cutscene && wait < 6f)
                {
                    _in.Move = new Vector2(0, 0.3f);
                    wait += Time.deltaTime;
                    yield return null;
                }
                _in.ClearScripted();
                if (_d.State == GameState.Ending)
                {
                    LevelsClimbed++;
                    Phase = "summit reached";
                    Done = true;
                    Note($"level {level} summit reached in {_d.PlayTime:F0}s with {Teleports - teleportsBefore} rescue teleports on this level; that was the last summit");
                    break;
                }
                if (_d.State != GameState.Cutscene)
                {
                    Failure = $"level {level} route finished but the summit did not trigger";
                    Phase = "failed";
                    Note(Failure);
                    break;
                }
                LevelsClimbed++;
                Note($"level {level} summit reached in {_d.PlayTime:F0}s with {Teleports - teleportsBefore} rescue teleports on this level; summit cutscene");
                Phase = $"summit cutscene (level {level} to {level + 1})";
                float cutscene = 0f;
                while (_d.State == GameState.Cutscene && cutscene < 90f)
                {
                    cutscene += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (_d.State != GameState.Playing || _world.CurrentLevel != level + 1)
                {
                    Failure = $"the cutscene after level {level} ended in state {_d.State} on level {_world.CurrentLevel}";
                    Phase = "failed";
                    Note(Failure);
                    break;
                }
                SetLook(_p.Yaw, _p.Pitch);
                yield return Frames(5);
            }
            _in.ClearScripted();
            Running = false;
        }

        /// <summary>Whether the current level's route has stretches to build across (only then is gathering worth it).</summary>
        private bool HasBuildStretch()
        {
            foreach (var wp in _world.Layout.Route)
            {
                if (wp.AllowBuild)
                {
                    return true;
                }
            }
            return false;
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
                        if (!VoxelRaycast.Cast(_world, _p.EyePosition, aim - _p.EyePosition, GameConfig.ReachDistance - 0.2f, out VoxelHit hit))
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

        /// <summary>
        /// Checks the fall line and the respawn: the line lies below anything that can hold a block, high drops onto
        /// blocks land without starting the long fall, and each real fall off the island crosses the line and wakes
        /// the player at the level's checkpoint (its start, the previous summit) with nothing left over from the fall.
        /// </summary>
        private IEnumerator FallTest()
        {
            int level = _world.CurrentLevel;
            bool lineClear = FallLineBelowEveryBlock();
            bool dropsOk = true;
            yield return HighDropChecks(ok => dropsOk = ok);
            bool fallsOk = true;
            for (int i = 1; i <= RepeatedFalls; i++)
            {
                bool ok = false;
                yield return RealFall(i, result => ok = result);
                fallsOk &= ok;
            }
            bool passed = lineClear && dropsOk && fallsOk;
            FallTestPassed = (FallTests.Length == 0 || FallTestPassed) && passed;
            FallTests += (FallTests.Length > 0 ? "," : "") + $"{level}:{(passed ? "pass" : "fail")}";
            Note($"fall test on level {level}: fall line clear={lineClear}, high drops ok={dropsOk}, {RepeatedFalls} falls ok={fallsOk}, passed={passed}");
        }

        private const int RepeatedFalls = 3;

        /// <summary>
        /// The fixed fall line must lie below every loaded region, so nothing can be generated or placed at or below
        /// it, and the raised line over open air must lie below the current level's region.
        /// </summary>
        private bool FallLineBelowEveryBlock()
        {
            int lowest = int.MaxValue;
            bool placeable = false;
            int lineCell = Mathf.FloorToInt(GameConfig.FallLineY);
            foreach (LevelRegion region in _world.Regions)
            {
                if (!region.Active)
                {
                    continue;
                }
                VoxelVolume v = region.Volume;
                int regionLowest = int.MaxValue;
                for (int y = 0; y < v.SizeY && regionLowest == int.MaxValue; y++)
                {
                    for (int z = 0; z < v.SizeZ && regionLowest == int.MaxValue; z++)
                    {
                        for (int x = 0; x < v.SizeX; x++)
                        {
                            if (v.IsSolid(x, y, z))
                            {
                                regionLowest = y + region.Origin.y;
                                break;
                            }
                        }
                    }
                }
                lowest = Mathf.Min(lowest, regionLowest);
                placeable |= region.Origin.y <= lineCell + 1;
            }
            float raised = _world.Current.Origin.y + GameConfig.FallLineY;
            bool ok = lowest > GameConfig.FallLineY && !placeable && raised < _world.Current.Origin.y;
            Note($"fall line at y={GameConfig.FallLineY} (raised to {raised} over open air on level {_world.CurrentLevel}): lowest block y={lowest}, blocks placeable at the line={placeable}, ok={ok}");
            return ok;
        }

        /// <summary>
        /// Drops the player from high above blocks at the island's edge, including with the body's centre over open
        /// air and only the edge of the body over the block, and drifting in from over the void. Every drop must land
        /// on the blocks without the long fall starting.
        /// </summary>
        private IEnumerator HighDropChecks(System.Action<bool> done)
        {
            Vector3 home = _p.Position;
            float homeYaw = _p.Yaw;
            bool found = FindEdgeColumn(home, out Vector3Int block, out Vector3Int outward);
            // Round a start on the previous level's land there may be no edge over open air: use the first route stop
            // that has one.
            foreach (var wp in _world.Layout.Route)
            {
                if (found)
                {
                    break;
                }
                found = FindEdgeColumn(wp.Position, out block, out outward);
            }
            if (!found)
            {
                Note("high drop: found no island edge to test on");
                done(false);
                yield break;
            }
            bool allOk = true;
            int[] heights = { 3, 6, 12, 24 };
            string[] kinds = { "centre over the block", "centre over the void, edge on the block", "drifting in from the void" };
            Vector3 dir = outward;
            Vector3 blockTop = new Vector3(block.x + 0.5f, block.y + 1f, block.z + 0.5f);
            foreach (int h in heights)
            {
                for (int k = 0; k < kinds.Length; k++)
                {
                    Vector3 feet = blockTop + Vector3.up * h;
                    if (k == 1)
                    {
                        // Centre 0.75 out from the block's centre: the body still overlaps the block by 0.05.
                        feet += dir * 0.75f;
                    }
                    else if (k == 2)
                    {
                        // Clear of the block entirely, steering back towards the island while falling.
                        feet += dir * 1.2f;
                    }
                    int fallsBefore = _d.Fall.FallCount;
                    float yawToIsland = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;
                    _p.Teleport(feet, yawToIsland, -30f);
                    SetLook(yawToIsland, -30f);
                    _in.Move = k == 2 ? new Vector2(0, 0.35f) : Vector2.zero;
                    float t = 0f;
                    float peakSpeed = 0f;
                    yield return null;
                    while (!_p.Grounded && !_d.Fall.Active && t < 6f)
                    {
                        peakSpeed = Mathf.Max(peakSpeed, -_p.Velocity.y);
                        t += Time.deltaTime;
                        yield return null;
                    }
                    _in.Move = Vector2.zero;
                    yield return new WaitForSeconds(0.4f);
                    float landedOn = _p.Position.y;
                    bool ok = _p.Grounded && !_d.Fall.Active && _d.Fall.FallCount == fallsBefore && landedOn > block.y - 3f;
                    allOk &= ok;
                    Note($"high drop {h} blocks, {kinds[k]}: peak speed {peakSpeed:F1} m/s, landed at y={landedOn:F2} (block top {block.y + 1}), fall started={_d.Fall.FallCount != fallsBefore}, ok={ok}");
                    if (_d.Fall.Active)
                    {
                        while (_d.Fall.Active)
                        {
                            yield return null;
                        }
                    }
                }
            }
            _p.Teleport(home, homeYaw, -5f);
            SetLook(homeYaw, -5f);
            yield return new WaitForSeconds(0.5f);
            done(allOk);
        }

        /// <summary>A top block near the start with open air under the column beside it, down to the bottom of the world.</summary>
        private bool FindEdgeColumn(Vector3 near, out Vector3Int block, out Vector3Int outward)
        {
            Vector3Int[] dirs = { Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
            int cx = Mathf.FloorToInt(near.x);
            int cz = Mathf.FloorToInt(near.z);
            int fromY = Mathf.FloorToInt(near.y) + 4;
            for (int r = 1; r < 30; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r)
                        {
                            continue;
                        }
                        int x = cx + dx;
                        int z = cz + dz;
                        int top = _world.TopSolidY(x, z, fromY);
                        if (top == int.MinValue || top < near.y - 6f || Blocks.Get(_world.GetBlock(new Vector3Int(x, top, z))).Shape != BlockShape.Cube)
                        {
                            continue;
                        }
                        if (_world.IsSolid(x, top + 1, z) || _world.GetBlock(new Vector3Int(x, top + 1, z)) == BlockType.Water)
                        {
                            continue;
                        }
                        foreach (var d in dirs)
                        {
                            if (_world.TopSolidY(x + d.x, z + d.z, top + 40) == int.MinValue && _world.TopSolidY(x + d.x * 2, z + d.z * 2, top + 40) == int.MinValue)
                            {
                                block = new Vector3Int(x, top, z);
                                outward = d;
                                return true;
                            }
                        }
                    }
                }
            }
            block = default;
            outward = default;
            return false;
        }

        /// <summary>Walks off the island's edge, falls past the fall line and checks everything is reset after the respawn.</summary>
        private IEnumerator RealFall(int index, System.Action<bool> done)
        {
            float yaw = ClearestEdgeHeading(_p.Position, out bool overOpenAir);
            if (!overOpenAir)
            {
                // Round the start every edge drops onto a lower level's land (the start is on the previous level's
                // tower): fall from the first stop on the route that has open air off its edge instead.
                foreach (var wp in _world.Layout.Route)
                {
                    float stopYaw = ClearestEdgeHeading(wp.Position, out bool stopOpenAir);
                    if (stopOpenAir)
                    {
                        _p.Teleport(wp.Position + Vector3.up * 0.1f, stopYaw, -5f);
                        yield return Frames(5);
                        yaw = stopYaw;
                        break;
                    }
                }
            }
            Vector3 from = _p.Position;
            int fallsBefore = _d.Fall.FallCount;
            float t = 0f;
            SetLook(yaw, -5f);
            _in.Move = new Vector2(0, 1);
            // Over a lower level the line only applies once nothing is left below: remember whether it did a frame ago.
            bool lineAppliedBefore = true;
            while (!_d.Fall.Active && t < 15f)
            {
                lineAppliedBefore = _world.FallLineAt(_p.Position) > GameConfig.FallLineY;
                if (!_p.Grounded && _p.Position.y < from.y - 2f)
                {
                    // Off the edge: drop straight down the open air found below it instead of gliding on to land.
                    _in.Move = Vector2.zero;
                }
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
                Note($"fall {index}: never fell off the edge (heading {yaw:F0} from {from}, ended at {_p.Position})");
                done(false);
                yield break;
            }
            float startedAt = _p.Position.y;
            // Let go of the scripted view so the respawn's own heading shows.
            _in.HasLookOverride = false;
            float lowest = _p.Position.y;
            t = 0f;
            while (_d.Fall.Active && t < 20f)
            {
                lowest = Mathf.Min(lowest, _p.Position.y);
                t += Time.deltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);

            Vector3 spawn = _d.Fall.Checkpoint;
            float line = _d.Fall.LastFallLine;
            Vector3 pos = _p.Position;
            float horizontal = new Vector2(pos.x - spawn.x, pos.z - spawn.z).magnitude;
            var hands = Object.FindAnyObjectByType<FirstPersonHands>();
            float fallAudio = TheShift.Audio.AudioManager.Instance != null ? TheShift.Audio.AudioManager.Instance.FallIntensity : 0f;
            float fallFx = PostFx.Instance != null ? PostFx.Instance.FallAmount : 0f;
            var checks = new List<string>();
            void Check(bool ok, string what)
            {
                if (!ok)
                {
                    checks.Add(what);
                }
            }
            Check(_d.Fall.FallCount == fallsBefore + 1, $"fall count {_d.Fall.FallCount - fallsBefore}");
            // Detected as the line is crossed: at most a couple of frames' worth of falling below it.
            Check(startedAt < line && (startedAt > line - 4f || !lineAppliedBefore), $"started at y={startedAt:F1}");
            Check(horizontal < 0.6f && Mathf.Abs(pos.y - spawn.y) < 1.1f, $"respawned {horizontal:F2} m from the checkpoint");
            Check(Vector3.Distance(spawn, _world.Layout.Spawn) < 0.01f, $"checkpoint {spawn} is not the level's start {_world.Layout.Spawn}");
            Check(_p.Grounded, "not grounded");
            Check(_p.Velocity.magnitude < 0.5f, $"velocity {_p.Velocity.magnitude:F2}");
            Check(Mathf.Abs(Mathf.DeltaAngle(_p.Yaw, _d.Fall.CheckpointYaw)) < 1f, $"yaw {_p.Yaw:F1} vs {_d.Fall.CheckpointYaw:F1}");
            Check(_p.ExtraFov == 0f && _p.PitchBias == 0f && _p.ShakeAmount < 0.05f, $"camera fov+{_p.ExtraFov:F1} bias {_p.PitchBias:F1} shake {_p.ShakeAmount:F2}");
            Check(Mathf.Abs(_p.Camera.fieldOfView - GameSettings.FieldOfView) < 1f, $"field of view {_p.Camera.fieldOfView:F1}");
            Check(_p.TerminalVelocity == GameConfig.TerminalVelocity, $"terminal velocity {_p.TerminalVelocity}");
            Check(hands == null || hands.FallPose == 0f, "hands still in the fall pose");
            Check(_p.MovementEnabled, "movement still disabled");
            Check(fallAudio == 0f && fallFx == 0f, $"fall audio {fallAudio:F2} fx {fallFx:F2}");
            bool passed = checks.Count == 0;
            Note($"fall {index} on level {_world.CurrentLevel}: started at y={startedAt:F1} (line {line}), lowest {lowest:F0}, respawned at {pos} " +
                $"({horizontal:F2} m from the checkpoint {spawn}), passed={passed}{(passed ? "" : " [" + string.Join(", ", checks) + "]")}");
            done(passed);
        }

        /// <summary>The fall checks alone (desktop "-falltest"): no climb.</summary>
        public IEnumerator FallChecksOnly()
        {
            _d = GameDirector.Instance;
            _p = _d.Player;
            _inter = _d.Interaction;
            _world = _d.World;
            _in = _p.Input;
            Running = true;
            _in.Scripted = true;
            _in.ClearScripted();
            SetLook(_p.Yaw, _p.Pitch);
            yield return Frames(5);
            Phase = "fall test";
            yield return FallTest();
            _in.ClearScripted();
            _in.HasLookOverride = false;
            _in.Scripted = false;
            Running = false;
            Phase = "done";
        }

        /// <summary>
        /// The heading with the shortest walk to the island's edge that avoids water, trees and walls. An edge over
        /// open air wins over a nearer one above a lower level's land (from the top of the previous level's tower, a
        /// step off most sides lands on that level instead of falling).
        /// </summary>
        private float ClearestEdgeHeading(Vector3 start, out bool overOpenAir)
        {
            int feetY = Mathf.FloorToInt(start.y + 0.05f);
            float bestYaw = 0f;
            float bestDistance = float.MaxValue;
            float bestVoidYaw = 0f;
            float bestVoidDistance = float.MaxValue;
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
                        if (t < bestVoidDistance && OpenAirBelow(x, y, z))
                        {
                            bestVoidDistance = t;
                            bestVoidYaw = yaw;
                        }
                        break;
                    }
                    if (!Blocks.IsSolid(below))
                    {
                        y--;
                    }
                }
            }
            overOpenAir = bestVoidDistance < float.MaxValue;
            return overOpenAir ? bestVoidYaw : bestYaw;
        }

        /// <summary>True when nothing solid lies below the cell, within a little more than a level's height.</summary>
        /// <summary>The lift whose deck is nearest the feet across the ground, within 4 m, or null.</summary>
        private static Lift NearestLift(Vector3 pos)
        {
            Lift best = null;
            float bestDistance = 4f;
            foreach (Lift lift in Lift.Active)
            {
                float dx = Mathf.Max(0f, Mathf.Max(lift.MinX - pos.x, pos.x - lift.MaxX));
                float dz = Mathf.Max(0f, Mathf.Max(lift.MinZ - pos.z, pos.z - lift.MaxZ));
                float distance = Mathf.Sqrt(dx * dx + dz * dz);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = lift;
                }
            }
            return best;
        }

        /// <summary>The middle of the climbable column nearest the body, at the body's height, or the position itself.</summary>
        private Vector3 NearestClimbableCentre(Vector3 pos)
        {
            Vector3 best = pos;
            float bestDistance = float.MaxValue;
            int fx = Mathf.FloorToInt(pos.x);
            int fz = Mathf.FloorToInt(pos.z);
            int fy = Mathf.FloorToInt(pos.y);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dy = 0; dy <= 1; dy++)
                    {
                        if (!Blocks.IsClimbable(_world.GetBlock(new Vector3Int(fx + dx, fy + dy, fz + dz))))
                        {
                            continue;
                        }
                        Vector3 centre = new Vector3(fx + dx + 0.5f, pos.y, fz + dz + 0.5f);
                        float distance = (centre - pos).sqrMagnitude;
                        if (distance < bestDistance)
                        {
                            bestDistance = distance;
                            best = centre;
                        }
                    }
                }
            }
            return best;
        }

        private bool OpenAirBelow(int x, int y, int z)
        {
            for (int k = 1; k <= OpenAirDepth; k++)
            {
                if (_world.IsSolid(x, y - k, z))
                {
                    return false;
                }
            }
            return true;
        }

        private const int OpenAirDepth = 220;

        // ---------------------------------------------------------------- navigation

        private IEnumerator NavigateTo(RouteWaypoint wp)
        {
            // Top up on blocks while there is natural ground underfoot, before a stretch that needs building.
            int stockFloor = wp.StockUp ? 90 : 50;
            if (wp.AllowBuild && _inter.Inventory.CountAll() < stockFloor && _p.Grounded && OnNaturalGround())
            {
                _in.Move = Vector2.zero;
                yield return Gather(wp.StockUp ? 110 : 80);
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
            // Counted rather than watched: a fall can begin and end inside a building step that does not check for it.
            int fallsAtStart = _d.Fall.FallCount;
            while (true)
            {
                if (_d.State == GameState.Ending || _d.State == GameState.Cutscene)
                {
                    _in.ClearScripted();
                    yield break;
                }
                if (_d.Fall.Active || _d.Fall.FallCount != fallsAtStart)
                {
                    _in.ClearScripted();
                    Note($"fell while heading for {wp.Label}");
                    while (_d.Fall.Active)
                    {
                        yield return null;
                    }
                    yield return new WaitForSeconds(0.3f);
                    _restartRoute = true;
                    yield break;
                }

                Vector3 pos = _p.Position;
                Vector3 to = wp.Position - pos;
                float horizontal = new Vector2(to.x, to.z).magnitude;
                if (horizontal < 0.7f && Mathf.Abs(to.y) < 1.7f)
                {
                    _in.Move = Vector2.zero;
                    _in.JumpHeld = false;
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

                // A lift: board only while the deck waits at the bottom with time to spare, stand still in the middle on
                // the way up, and walk off once it has stopped at the top.
                if (wp.Ride && to.y > 0.6f)
                {
                    Lift lift = NearestLift(pos);
                    if (lift != null)
                    {
                        _in.Sneak = false;
                        _in.Sprint = false;
                        _in.JumpHeld = false;
                        Vector3 toMiddle = lift.DeckCentre - pos;
                        toMiddle.y = 0f;
                        if (_p.RidingLift == lift)
                        {
                            if (toMiddle.magnitude > 0.5f && lift.WaitLeftAtBottom() > 0f)
                            {
                                SetLook(Mathf.Atan2(toMiddle.x, toMiddle.z) * Mathf.Rad2Deg, -12f);
                                _in.Move = new Vector2(0, 0.6f);
                            }
                            else
                            {
                                _in.Move = Vector2.zero;
                            }
                            yield return null;
                            continue;
                        }
                        if (lift.WaitLeftAtBottom() < 1.2f)
                        {
                            _in.Move = Vector2.zero;
                            yield return null;
                            continue;
                        }
                        SetLook(Mathf.Atan2(toMiddle.x, toMiddle.z) * Mathf.Rad2Deg, -12f);
                        _in.Move = new Vector2(0, 1f);
                        yield return null;
                        continue;
                    }
                }

                // On a chain or rope below the top: hold jump to climb straight up, keeping to the chain's middle so
                // the head does not catch on a ledge beside it.
                if (wp.Climb && _p.Climbing && to.y > 0.3f)
                {
                    Vector3 toChain = NearestClimbableCentre(pos) - pos;
                    toChain.y = 0f;
                    if (toChain.magnitude > 0.15f)
                    {
                        SetLook(Mathf.Atan2(toChain.x, toChain.z) * Mathf.Rad2Deg, -12f);
                        _in.Move = new Vector2(0, 0.5f);
                    }
                    else
                    {
                        _in.Move = Vector2.zero;
                    }
                    _in.Sneak = false;
                    _in.Sprint = false;
                    _in.JumpHeld = true;
                    yield return null;
                    continue;
                }
                _in.JumpHeld = false;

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

                if (_p.Grounded && wallLow && wallHigh && !wp.Climb)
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

                // A gap the route means to be jumped: run (or walk, for a drop) to the very edge, then leap.
                if (wp.Jump && _p.Grounded && horizontal > 0.9f)
                {
                    Vector3 probe = pos + dir * 0.42f;
                    int px = Mathf.FloorToInt(probe.x);
                    int pz = Mathf.FloorToInt(probe.z);
                    if (!_world.IsSolid(px, feetY - 1, pz) && !_world.IsSolid(px, feetY, pz) && !_world.IsSolid(px, feetY - 2, pz))
                    {
                        yield return Leap(wp);
                        yield return null;
                        continue;
                    }
                }

                bool smallDropAhead = false;
                if (_p.Grounded && !groundAhead && !wallLow && horizontal > 0.9f && !wp.Jump && !wp.Drop && !wp.Climb)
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
                // Like a careful player, sneak along narrow ground so a misstep never walks off the side; but run up
                // to a jump, since sneaking stops at the edge and a sneaking jump falls short.
                // On ice, run flat out and never sneak: the slide needs the speed, and sneaking stops it at the gap.
                // A drop leg steps off on purpose, and a climb hugs the chain, so neither sneaks.
                _in.Sneak = NearEdge(pos) && !smallDropAhead && !wp.Jump && !wp.Slide && !wp.Drop && !wp.Climb && !wp.Ride;
                _in.Sprint = (wp.Jump && to.y > -1.2f && horizontal > 1.5f) || wp.Slide;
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

        /// <summary>
        /// Jumps from the edge towards a waypoint: sprinting for a level or rising jump, walking for a drop, and
        /// steering towards the target in the air like a player would.
        /// </summary>
        private IEnumerator Leap(RouteWaypoint wp)
        {
            Vector3 to = wp.Position - _p.Position;
            bool drop = to.y < -1.2f;
            _in.Sneak = false;
            _in.Sprint = !drop;
            _in.Move = new Vector2(0, 1);
            _in.JumpPressed = true;
            float startY = _p.Position.y;
            yield return null;
            _in.JumpPressed = false;
            float t = 0f;
            while (t < 2.5f && !_d.Fall.Active && (t < 0.1f || !_p.Grounded))
            {
                Vector3 d = wp.Position - _p.Position;
                SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -12f);
                // Stop pushing once over the target, so a short hop does not carry on past a narrow top.
                _in.Move = new Vector2(0, new Vector2(d.x, d.z).magnitude > 0.6f ? 1f : 0f);
                t += Time.deltaTime;
                yield return null;
            }
            _in.Sprint = false;
            _jumps++;
            if (_jumps <= 40 || _jumps % 10 == 0)
            {
                Note($"jump {_jumps} towards {wp.Label}: from y={startY:F2} landed at {_p.Position} (target {wp.Position}), fell={_d.Fall.Active}");
            }
        }

        private int _jumps;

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
