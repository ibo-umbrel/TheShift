using Dawnreach.Audio;
using Dawnreach.Effects;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Player
{
    /// <summary>
    /// Mining and placing. Holding left click chips away at the targeted block; right click places
    /// the selected block on the face you look at, or (reach-around) out over an edge in front of you,
    /// which makes bridging over the void natural.
    /// </summary>
    public class PlayerInteraction : MonoBehaviour
    {
        public const float Reach = 5.5f;
        private const float HitInterval = 0.24f;
        private const float PlaceRepeat = 0.22f;

        private VoxelWorld world;
        private PlayerController controller;
        private Inventory inventory;
        private DebrisSystem debris;
        private Viewmodel viewmodel;
        private BlockOverlays overlays;

        private Vector3Int miningCell;
        private bool mining;
        private float mineProgress;
        private float hitTimer;
        private float placeTimer;

        public bool HasTarget { get; private set; }
        public VoxelHit Target { get; private set; }
        public bool HasPlacement { get; private set; }
        public Vector3Int PlacementCell { get; private set; }
        public float MineProgress => mining ? mineProgress : 0f;
        public int BlocksMined { get; private set; }
        public int BlocksPlaced { get; private set; }
        /// <summary>Recent digging noise, 0..1, so critters can be startled.</summary>
        public float Noise { get; private set; }

        public event System.Action<Vector3Int, BlockType> Mined;
        public event System.Action<Vector3Int, BlockType> Placed;
        public event System.Action PlaceFailedEmpty;

        public void Initialise(VoxelWorld voxelWorld, PlayerController playerController, Inventory playerInventory,
            DebrisSystem debrisSystem, Viewmodel view, BlockOverlays blockOverlays)
        {
            world = voxelWorld;
            controller = playerController;
            inventory = playerInventory;
            debris = debrisSystem;
            viewmodel = view;
            overlays = blockOverlays;
        }

        private void Update()
        {
            if (world == null) return;
            float dt = Time.deltaTime;
            Noise = Mathf.MoveTowards(Noise, 0f, dt * 0.8f);
            PlayerInputState input = controller.Input;

            if (!controller.ControlEnabled)
            {
                mining = false;
                overlays.Hide();
                return;
            }

            if (input.SlotPressed >= 0) inventory.Select(input.SlotPressed);
            if (input.Scroll != 0f) inventory.Cycle(input.Scroll > 0 ? -1 : 1);

            Transform eye = controller.Head;
            HasTarget = world.Raycast(eye.position, eye.forward, Reach, out VoxelHit hit);
            Target = hit;
            UpdatePlacementCandidate(eye);

            UpdateMining(input, dt);
            UpdatePlacing(input, dt);

            overlays.Show(HasTarget ? hit.Cell : (Vector3Int?)null, mining ? mineProgress : 0f,
                HasPlacement && !inventory.SelectedSlot.IsEmpty && !mining ? PlacementCell : (Vector3Int?)null);
        }

        private void UpdateMining(PlayerInputState input, float dt)
        {
            if (!input.MineHeld || !HasTarget)
            {
                mining = false;
                mineProgress = 0f;
                viewmodel.Swinging = false;
                return;
            }
            BlockInfo info = Blocks.Get(Target.Block);
            viewmodel.Swinging = true;
            if (!info.IsMineable)
            {
                mining = false;
                return;
            }
            if (!mining || Target.Cell != miningCell)
            {
                mining = true;
                miningCell = Target.Cell;
                mineProgress = 0f;
                hitTimer = 0.05f;
            }

            mineProgress += dt / Mathf.Max(0.05f, info.Hardness);
            hitTimer -= dt;
            if (hitTimer <= 0f)
            {
                hitTimer = HitInterval;
                Vector3 point = controller.Head.position + controller.Head.forward * Target.Distance;
                debris.Chips(point, Target.Normal, Target.Block);
                AudioManager.Instance?.PlayAt(AudioManager.HitFor(info.Sound), point, 0.55f, 0.1f);
                Noise = Mathf.Min(1f, Noise + 0.35f);
            }

            if (mineProgress >= 1f) Break(Target.Cell, Target.Block);
        }

        private void Break(Vector3Int cell, byte block)
        {
            BlockInfo info = Blocks.Get(block);
            world.SetBlock(cell, BlockType.Air);
            debris.Burst(cell, block, info.Shape == BlockShape.Cross ? 5 : 14);
            AudioManager.Instance?.PlayAt(AudioManager.BreakFor(info.Sound), cell + Vector3.one * 0.5f, 0.8f, 0.1f);
            controller.AddShake(0.02f);
            if (info.Collectable) inventory.Add((BlockType)block);
            BlocksMined++;
            mining = false;
            mineProgress = 0f;
            Noise = 1f;
            Mined?.Invoke(cell, (BlockType)block);
        }

        private void UpdatePlacing(PlayerInputState input, float dt)
        {
            placeTimer -= dt;
            bool wantPlace = input.PlacePressed || (input.PlaceHeld && placeTimer <= 0f);
            if (!wantPlace) return;
            placeTimer = PlaceRepeat;
            if (inventory.SelectedSlot.IsEmpty)
            {
                if (input.PlacePressed) PlaceFailedEmpty?.Invoke();
                return;
            }
            if (!HasPlacement) return;
            TryPlace(PlacementCell);
        }

        /// <summary>Places the selected block at a cell if it's a legal spot. Shared by the bot.</summary>
        public bool TryPlace(Vector3Int cell)
        {
            if (!CanPlaceAt(cell)) return false;
            if (!inventory.TakeSelected(out BlockType type)) return false;
            world.SetBlock(cell, type);
            BlocksPlaced++;
            viewmodel.Punch();
            AudioManager.Instance?.PlayAt(Sfx.Place, cell + Vector3.one * 0.5f, 0.75f, 0.1f);
            Placed?.Invoke(cell, type);
            return true;
        }

        public bool CanPlaceAt(Vector3Int cell)
        {
            if (!VoxelWorld.InBounds(cell.x, cell.y, cell.z)) return false;
            byte existing = world.GetBlock(cell);
            BlockShape shape = Blocks.Get(existing).Shape;
            if (shape == BlockShape.Cube) return false;
            if (Vector3.Distance(controller.Head.position, cell + Vector3.one * 0.5f) > Reach + 1f) return false;
            // Never inside the player.
            Vector3 p = controller.transform.position;
            Bounds body = new Bounds(p + Vector3.up * PlayerController.BodyHeight * 0.5f,
                new Vector3(PlayerController.HalfWidth * 2f - 0.02f, PlayerController.BodyHeight - 0.02f, PlayerController.HalfWidth * 2f - 0.02f));
            Bounds block = new Bounds(cell + Vector3.one * 0.5f, Vector3.one);
            if (body.Intersects(block)) return false;
            return HasSolidNeighbour(cell);
        }

        private bool HasSolidNeighbour(Vector3Int c)
        {
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0 || dz != 0) && world.IsSolid(c.x + dx, c.y + dy, c.z + dz)) return true;
            }
            return false;
        }

        private void UpdatePlacementCandidate(Transform eye)
        {
            HasPlacement = false;
            if (HasTarget)
            {
                Vector3Int cell = Target.Cell + Target.Normal;
                // Clicking a plant replaces it rather than stacking on top.
                if (Blocks.Get(Target.Block).Shape == BlockShape.Cross) cell = Target.Cell;
                if (CanPlaceAt(cell))
                {
                    PlacementCell = cell;
                    HasPlacement = true;
                }
                return;
            }

            // Reach-around: looking out over an edge places the next block of a bridge or stair.
            Vector3 forward = eye.forward;
            Vector3 flat = new Vector3(forward.x, 0f, forward.z);
            if (flat.sqrMagnitude < 0.01f) return;
            flat.Normalize();
            Vector3 feet = controller.transform.position;
            Vector3 ahead = feet + flat * 0.95f;
            int x = Mathf.FloorToInt(ahead.x), z = Mathf.FloorToInt(ahead.z);
            int y = Mathf.FloorToInt(feet.y + 0.01f);
            bool lookingDown = controller.Pitch < -12f;
            Vector3Int below = new Vector3Int(x, y - 1, z);
            Vector3Int level = new Vector3Int(x, y, z);
            Vector3Int first = lookingDown ? below : level;
            Vector3Int second = lookingDown ? level : below;
            if (!world.IsSolid(below.x, below.y, below.z) && CanPlaceAt(first) && first != new Vector3Int(Mathf.FloorToInt(feet.x), y, Mathf.FloorToInt(feet.z)))
            {
                PlacementCell = first;
                HasPlacement = true;
            }
            else if (CanPlaceAt(second))
            {
                PlacementCell = second;
                HasPlacement = true;
            }
        }
    }
}
