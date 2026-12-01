using System.Collections;
using System.Collections.Generic;
using Dawnreach.Core;
using Dawnreach.Player;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Testing
{
    /// <summary>
    /// Plays the game from the title screen to the summit through the same input state a person uses:
    /// it walks, jumps, digs for blocks, bridges and builds stairs between islands, deliberately falls
    /// off once, and climbs the summit stair. Used by the automated playtests.
    /// </summary>
    public class PlaytestBot : MonoBehaviour
    {
        private GameRoot game;
        private PlayerController player;
        private PlayerInteraction interaction;
        private VoxelWorld world;
        private Coroutine routine;
        private readonly HashSet<Vector3Int> protectedCells = new HashSet<Vector3Int>();

        public bool Active { get; private set; }
        public bool Finished { get; private set; }
        private string status = "idle";

        public string Status
        {
            get => status;
            private set
            {
                if (status == value) return;
                status = value;
                Debug.Log($"[Dawnreach bot] {Time.time:0}s {value} (y {(player != null ? player.transform.position.y : 0f):0.0}, blocks {(game != null && game.Inventory != null ? game.Inventory.TotalBlocks : 0)})");
            }
        }
        public string Result { get; private set; } = "";
        public int FallbackPlacements { get; private set; }
        public int AimedPlacements { get; private set; }
        public bool FallTested { get; private set; }
        public int IslandIndex { get; private set; }

        public void Initialise(GameRoot root)
        {
            game = root;
        }

        public void Run(string mode)
        {
            if (Active) return;
            Active = true;
            Finished = false;
            Result = "running";
            routine = StartCoroutine(Play(mode));
        }

        private PlayerInputState Input => player.Input;

        private IEnumerator Play(string mode)
        {
            if (game.Phase == GamePhase.Title) game.BeginClimb();
            while (game.Phase != GamePhase.Playing) yield return null;
            player = game.Player;
            interaction = game.Interaction;
            world = game.World;
            float started = Time.time;

            List<Island> route = game.Layout.Route;
            for (int i = 0; i < route.Count; i++)
            {
                IslandIndex = i;
                Island island = route[i];
                Status = $"crossing {island.Name}";
                List<Vector3> waypoints = island.RouteWaypoints;
                for (int w = 0; w < waypoints.Count; w++)
                {
                    // Gather on solid ground before heading out to the edge, like a player would.
                    if (w == waypoints.Count - 1 && i < route.Count - 1) yield return GatherFor(route[i + 1].EntryRim);
                    yield return WalkTo(waypoints[w], 30f);
                    if (game.Phase == GamePhase.Ending) break;
                }
                if (game.Phase == GamePhase.Ending) break;
                if (i == 0 && mode == "full")
                {
                    yield return FallTest();
                    yield return WalkTo(waypoints[waypoints.Count - 1], 30f);
                }
                if (i < route.Count - 1)
                {
                    Vector3Int target = route[i + 1].EntryRim;
                    Status = $"bridging from {island.Name} to {route[i + 1].Name}";
                    yield return Bridge(target);
                }
            }

            // Walk onto the summit platform toward the lantern.
            Status = "approaching the lantern";
            float deadline = Time.time + 20f;
            while (game.Phase != GamePhase.Ending && Time.time < deadline)
            {
                Steer(game.Layout.BeaconPosition, false);
                yield return null;
            }
            Release();
            Result = game.Phase == GamePhase.Ending ? "success" : "failed: did not reach the lantern";
            Status = $"done in {Time.time - started:0}s";
            Active = false;
            Finished = true;
        }

        // ---------- primitives ----------

        private void Release()
        {
            Input.Move = Vector2.zero;
            Input.Jump = false;
            Input.MineHeld = false;
            Input.PlaceHeld = false;
            Input.PlacePressed = false;
            Input.Sprint = false;
        }

        private void Look(Vector3 point)
        {
            Vector3 d = point - player.EyePosition;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            player.SetLook(yaw, pitch);
        }

        private void Steer(Vector3 target, bool sprint)
        {
            Vector3 d = target - player.transform.position;
            d.y = 0f;
            if (d.magnitude < 0.15f)
            {
                Input.Move = Vector2.zero;
                return;
            }
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            player.SetLook(yaw, -20f);
            float speed = Mathf.Clamp01(d.magnitude / 0.8f);
            Input.Move = new Vector2(0f, Mathf.Max(0.35f, speed));
            Input.Sprint = sprint && d.magnitude > 4f;
        }

        private Vector3Int FeetCell()
        {
            Vector3 p = player.transform.position;
            return new Vector3Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 0.01f), Mathf.FloorToInt(p.z));
        }

        private static Vector3 Centre(Vector3Int c) => new Vector3(c.x + 0.5f, c.y, c.z + 0.5f);

        /// <summary>Walks to a point, digging through anything in the way. Survives falls by retrying.</summary>
        private IEnumerator WalkTo(Vector3 target, float timeout)
        {
            float deadline = Time.time + timeout;
            Vector3 lastProgressPoint = player.transform.position;
            float lastProgressTime = Time.time;
            while (Time.time < deadline && game.Phase == GamePhase.Playing)
            {
                Vector3 flat = target - player.transform.position;
                flat.y = 0f;
                if (flat.magnitude < 0.45f && Mathf.Abs(target.y - player.transform.position.y) < 1.6f) break;
                if (player.Falling)
                {
                    Release();
                    while (player.Falling) yield return null;
                    yield return new WaitForSeconds(0.5f);
                    lastProgressTime = Time.time;
                    continue;
                }
                Steer(target, true);
                Input.Jump = false;
                if (Vector3.Distance(player.transform.position, lastProgressPoint) > 0.6f)
                {
                    lastProgressPoint = player.transform.position;
                    lastProgressTime = Time.time;
                }
                else if (Time.time - lastProgressTime > 0.7f)
                {
                    // Stuck: jump, and dig out whatever is in front at feet and head height.
                    Input.Jump = true;
                    yield return null;
                    Input.Jump = false;
                    yield return ClearAhead(target);
                    lastProgressTime = Time.time;
                    lastProgressPoint = player.transform.position;
                }
                yield return null;
            }
            Release();
        }

        private IEnumerator ClearAhead(Vector3 target)
        {
            Vector3 d = target - player.transform.position;
            d.y = 0f;
            d.Normalize();
            Vector3Int feet = FeetCell();
            Vector3Int ahead = new Vector3Int(Mathf.FloorToInt(player.transform.position.x + d.x * 0.9f), feet.y, Mathf.FloorToInt(player.transform.position.z + d.z * 0.9f));
            for (int dy = 2; dy >= 0; dy--)
            {
                Vector3Int cell = ahead + Vector3Int.up * dy;
                if (world.IsSolid(cell.x, cell.y, cell.z) && !protectedCells.Contains(cell))
                {
                    if (dy == 0 && !world.IsSolid(cell.x, cell.y + 1, cell.z) && !world.IsSolid(cell.x, cell.y + 2, cell.z)) continue;
                    yield return Mine(cell, 4f);
                }
            }
            Input.Move = Vector2.zero;
        }

        /// <summary>Aims at a block and holds the dig button until it breaks.</summary>
        private IEnumerator Mine(Vector3Int cell, float timeout)
        {
            float deadline = Time.time + timeout;
            Release();
            while (Time.time < deadline && world.GetBlock(cell) != 0 && game.Phase == GamePhase.Playing)
            {
                Look(cell + Vector3.one * 0.5f);
                yield return null;
                bool onTarget = interaction.HasTarget && interaction.Target.Cell == cell;
                Input.MineHeld = onTarget;
                if (!onTarget)
                {
                    // Something else is in the way; dig that if it isn't part of our path.
                    if (interaction.HasTarget && !protectedCells.Contains(interaction.Target.Cell) && interaction.Target.Cell.y >= FeetCell().y)
                    {
                        Input.MineHeld = true;
                    }
                    else
                    {
                        break;
                    }
                }
            }
            Input.MineHeld = false;
            yield return null;
        }

        /// <summary>Places a block at a cell by aiming like a player and right clicking. Falls back to a direct call.</summary>
        private IEnumerator Place(Vector3Int cell)
        {
            Release();
            Vector3 aim = cell + Vector3.one * 0.5f;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                // Try the cell centre and the faces next to existing blocks.
                Look(attempt == 0 ? aim : aim + Random.insideUnitSphere * 0.45f + Vector3.down * 0.3f);
                yield return null;
                if (interaction.HasPlacement && interaction.PlacementCell == cell)
                {
                    Input.PlacePressed = true;
                    yield return null;
                    // A click lasts one frame.
                    Input.PlacePressed = false;
                    if (world.IsSolid(cell.x, cell.y, cell.z))
                    {
                        AimedPlacements++;
                        protectedCells.Add(cell);
                        yield break;
                    }
                }
            }
            if (interaction.TryPlace(cell))
            {
                FallbackPlacements++;
                protectedCells.Add(cell);
            }
            yield return null;
        }

        // ---------- bigger moves ----------

        private IEnumerator GatherFor(Vector3Int target)
        {
            Vector3Int feet = FeetCell();
            int horizontal = Mathf.Abs(target.x - feet.x) + Mathf.Abs(target.z - feet.z);
            int rise = Mathf.Max(0, target.y - feet.y);
            int needed = horizontal + rise + 8;
            Status = $"digging {needed} blocks for the crossing";
            int guard = 0;
            int misses = 0;
            while (game.Inventory.TotalBlocks < needed && guard++ < 160 && game.Phase == GamePhase.Playing)
            {
                Vector3Int? candidate = FindMineable(target);
                if (!candidate.HasValue || misses > 4)
                {
                    // Nothing left in reach: shuffle sideways and look again.
                    misses = 0;
                    Vector3 toTarget = Centre(target) - player.transform.position;
                    Vector3 sideways = Vector3.Cross(Vector3.up, toTarget.normalized) * (guard % 2 == 0 ? 3f : -3f);
                    yield return WalkTo(player.transform.position + sideways, 4f);
                    continue;
                }
                int before = game.Inventory.TotalBlocks;
                yield return Mine(candidate.Value, 3f);
                if (game.Inventory.TotalBlocks <= before) misses++;
                else misses = 0;
            }
        }

        private Vector3Int? FindMineable(Vector3Int crossingTarget)
        {
            Vector3Int feet = FeetCell();
            Vector3 toTarget = Centre(crossingTarget) - player.transform.position;
            toTarget.y = 0f;
            toTarget.Normalize();
            Vector3Int? best = null;
            float bestScore = float.MaxValue;
            for (int dy = -1; dy <= 2; dy++)
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 4; dx++)
            {
                Vector3Int c = new Vector3Int(feet.x + dx, feet.y + dy, feet.z + dz);
                byte b = world.GetBlock(c);
                if (!Blocks.IsSolid(b) || !Blocks.Get(b).IsMineable || !Blocks.Get(b).Collectable) continue;
                if (protectedCells.Contains(c)) continue;
                // Ground is only dug off to the side of the walking line, never on it or under our feet.
                Vector3 offset = new Vector3(dx, 0f, dz);
                float lateral = Mathf.Abs(Vector3.Cross(toTarget, offset).y);
                if (dy == -1 && (lateral < 1.6f || (Mathf.Abs(dx) <= 1 && Mathf.Abs(dz) <= 1))) continue;
                // Only blocks with an open face toward us can actually be reached.
                float distance = Vector3.Distance(player.EyePosition, c + Vector3.one * 0.5f);
                if (distance > PlayerInteraction.Reach - 0.5f) continue;
                if (!world.Raycast(player.EyePosition, (c + Vector3.one * 0.5f) - player.EyePosition, PlayerInteraction.Reach, out VoxelHit hit) || hit.Cell != c) continue;
                float score = distance + (dy == -1 ? 1.5f : 0f) + Blocks.Get(b).Hardness * 2f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }
            return best;
        }

        private IEnumerator Bridge(Vector3Int target)
        {
            Status = $"bridging toward {target}";
            float deadline = Time.time + 150f;
            Vector3Int lastFeet = FeetCell();
            int stuckCount = 0;
            while (Time.time < deadline && game.Phase == GamePhase.Playing)
            {
                if (player.Falling)
                {
                    Release();
                    while (player.Falling) yield return null;
                    yield return new WaitForSeconds(0.6f);
                }
                Vector3Int feet = FeetCell();
                int dx = target.x - feet.x, dz = target.z - feet.z;
                if (Mathf.Abs(dx) + Mathf.Abs(dz) <= 1 && feet.y >= target.y - 1)
                {
                    yield return WalkTo(Centre(target), 6f);
                    yield break;
                }

                // Centre on our cell so the next block never overlaps the body.
                yield return CentreOn(feet);
                if (game.Inventory.TotalBlocks < 2) yield return GatherFor(target);

                Vector3Int step = Mathf.Abs(dx) >= Mathf.Abs(dz) ? new Vector3Int((int)Mathf.Sign(dx), 0, 0) : new Vector3Int(0, 0, (int)Mathf.Sign(dz));
                Vector3Int next = feet + step;
                if (target.y > feet.y) next.y += 1;
                Vector3Int support = next + Vector3Int.down;

                // Clear headroom (a cliff face or overhang) before building into it.
                for (int h = 0; h <= 1; h++)
                {
                    Vector3Int head = next + Vector3Int.up * h;
                    if (world.IsSolid(head.x, head.y, head.z)) yield return Mine(head, 4f);
                }
                if (next.y > feet.y && world.IsSolid(feet.x, feet.y + 2, feet.z)) yield return Mine(feet + Vector3Int.up * 2, 4f);

                if (!world.IsSolid(support.x, support.y, support.z))
                {
                    yield return Place(support);
                }
                protectedCells.Add(support);

                // Step onto it.
                Status = $"bridging: stepping to {next}";
                float stepDeadline = Time.time + 3f;
                while (Time.time < stepDeadline && FeetCell() != next && !player.Falling)
                {
                    Steer(Centre(next), false);
                    if (next.y > feet.y && player.Grounded) Input.Jump = Time.time > stepDeadline - 2.2f;
                    yield return null;
                }
                Release();
                if (FeetCell() == lastFeet)
                {
                    if (++stuckCount > 6)
                    {
                        Status = "bridging stuck; retrying from a new angle";
                        stuckCount = 0;
                        yield return WalkTo(player.transform.position - (Vector3)step * 1.2f, 2f);
                    }
                }
                else
                {
                    stuckCount = 0;
                }
                lastFeet = FeetCell();
                yield return null;
            }
        }

        private IEnumerator CentreOn(Vector3Int cell)
        {
            float deadline = Time.time + 1.2f;
            while (Time.time < deadline)
            {
                Vector3 d = Centre(cell) - player.transform.position;
                d.y = 0f;
                if (d.magnitude < 0.12f) break;
                Vector3 local = Quaternion.Euler(0f, -player.Yaw, 0f) * d;
                Input.Move = new Vector2(local.x, local.z).normalized * Mathf.Clamp(d.magnitude * 2f, 0.25f, 0.6f);
                yield return null;
            }
            Input.Move = Vector2.zero;
            yield return null;
        }

        /// <summary>Steps off the side of the first island on purpose to check the long fall and the return.</summary>
        private IEnumerator FallTest()
        {
            Status = "fall test: stepping off the edge";
            Island island = game.Layout.Route[0];
            Vector2 side = new Vector2(-island.ExitDirection.y, island.ExitDirection.x);
            Vector3 edge = new Vector3(island.Centre.x + side.x * island.Radius * 1.6f, player.transform.position.y, island.Centre.y + side.y * island.Radius * 1.6f);
            int fallsBefore = player.FallCount;
            bool respawned = false;
            System.Action onRespawn = () => respawned = true;
            player.Respawned += onRespawn;
            float deadline = Time.time + 25f;
            while (Time.time < deadline && !respawned)
            {
                if (!player.Falling) Steer(edge, true);
                else Release();
                yield return null;
            }
            player.Respawned -= onRespawn;
            Release();
            FallTested = respawned && player.FallCount > fallsBefore;
            Status = FallTested ? "fall test passed" : "fall test FAILED";
            yield return new WaitForSeconds(1.5f);
        }
    }
}
