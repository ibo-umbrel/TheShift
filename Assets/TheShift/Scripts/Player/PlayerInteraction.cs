using System;
using TheShift.Audio;
using TheShift.World;
using UnityEngine;

namespace TheShift.Player
{
    /// <summary>
    /// Mining and placing. Mining swings the pick with a wind-up and an impact, cracks the block and bursts it into
    /// debris; placing has a bridging assist so building out over the void feels natural.
    /// </summary>
    public sealed class PlayerInteraction : MonoBehaviour
    {
        public static PlayerInteraction Instance { get; private set; }

        public Inventory Inventory { get; } = new Inventory();
        public bool InteractionEnabled { get; set; }
        public bool HasTarget { get; private set; }
        public VoxelHit Target { get; private set; }
        public bool HasPlacementPreview { get; private set; }
        public Vector3Int PlacementPreview { get; private set; }
        public int BlocksMined { get; private set; }
        public int BlocksPlaced { get; private set; }

        /// <summary>Raised when a block breaks: position and type. Creatures listen to this.</summary>
        public event Action<Vector3Int, BlockType> BlockBroken;
        public event Action<Vector3Int, BlockType> BlockPlaced;
        public event Action<string> HintRequested;

        private PlayerController _player;
        private GameWorld _world;
        private FirstPersonHands _hands;

        private Vector3Int _miningBlock;
        private float _miningProgress;
        private float _swingTimer;
        private float _impactAt = -1f;
        private float _placeCooldown;

        private Transform _outline;
        private Material _outlineMaterial;
        private Transform _crack;
        private Material _crackMaterial;
        private ParticleSystem _debris;
        private ParticleSystem _dust;
        private Transform _debrisFloor;
        private ItemFlight[] _flights;
        private int _nextFlight;

        private void Awake()
        {
            Instance = this;
        }

        public void Initialise(PlayerController player, GameWorld world, FirstPersonHands hands)
        {
            _player = player;
            _world = world;
            _hands = hands;

            var overlayShader = Resources.Load<Shader>("Shaders/ShiftOverlay");
            _outlineMaterial = new Material(overlayShader) { name = "Selection" };
            _outlineMaterial.SetColor("_Color", new Color(0.08f, 0.06f, 0.05f, 0.75f));
            _outlineMaterial.SetFloat("_Stage", -1f);
            _outline = MakeOverlay("Selection outline", MeshUtil.CubeEdges(0.022f), _outlineMaterial);

            _crackMaterial = new Material(overlayShader) { name = "Crack" };
            _crackMaterial.SetFloat("_Stage", 0f);
            _crack = MakeOverlay("Crack", MeshUtil.OverlayCube(), _crackMaterial);

            // Square chips that spin as they fly: they read as broken bits of block at a glance.
            _debris = ParticleFactory.Create("Debris", transform, ParticleFactory.SquareMaterial, 300);
            var main = _debris.main;
            main.loop = false;
            main.gravityModifier = 1.6f;
            var collision = _debris.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            _debrisFloor = new GameObject("Debris floor").transform;
            _debrisFloor.SetParent(transform, false);
            collision.SetPlane(0, _debrisFloor);
            collision.bounce = 0.25f;
            collision.dampen = 0.5f;
            collision.lifetimeLoss = 0f;
            var size = _debris.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            _debris.Play();

            _dust = ParticleFactory.Create("Dust", transform, ParticleFactory.SquareMaterial, 200);
            var dm = _dust.main;
            dm.loop = false;
            dm.gravityModifier = 0.3f;
            var dcol = _dust.colorOverLifetime;
            dcol.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            dcol.color = g;
            _dust.Play();

            _flights = new ItemFlight[6];
            for (int i = 0; i < _flights.Length; i++)
            {
                _flights[i] = ItemFlight.Create(transform);
            }

            Inventory.SelectionChanged += _ => _hands.SetHeldBlock(Inventory.SelectedStack);
            Inventory.SlotChanged += _ => _hands.SetHeldBlock(Inventory.SelectedStack);
        }

        private Transform MakeOverlay(string name, Mesh mesh, Material material)
        {
            // Kept in world space: parented to the player it would inherit the view's yaw and sit skewed on the block.
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _placeCooldown -= dt;
            if (_world == null || !_world.Ready || !InteractionEnabled)
            {
                HasTarget = false;
                HasPlacementPreview = false;
                _outline.gameObject.SetActive(false);
                _crack.gameObject.SetActive(false);
                return;
            }
            GameInput input = _player.Input;

            if (input.SlotSelect >= 0)
            {
                Inventory.Select(input.SlotSelect);
                AudioManager.Instance?.Play(SoundId.UiHover, 0.4f);
            }
            if (Mathf.Abs(input.Scroll) > 0.01f)
            {
                Inventory.Cycle(input.Scroll > 0 ? -1 : 1);
                AudioManager.Instance?.Play(SoundId.UiHover, 0.3f);
            }

            HasTarget = VoxelRaycast.Cast(_world.Volume, _player.EyePosition, _player.LookDirection, GameConfig.ReachDistance, out VoxelHit hit);
            Target = hit;
            UpdatePlacementPreview();

            if (HasPlacementPreview)
            {
                _outline.gameObject.SetActive(true);
                _outline.position = PlacementPreview;
                _outline.localScale = Vector3.one;
            }
            else if (HasTarget)
            {
                _outline.gameObject.SetActive(true);
                _outline.position = hit.Block;
                bool plant = Blocks.Get(hit.Type).Shape == BlockShape.Cross;
                _outline.localScale = plant ? new Vector3(1f, 0.8f, 1f) : Vector3.one;
            }
            else
            {
                _outline.gameObject.SetActive(false);
            }
            _outlineMaterial.SetColor("_Color", HasPlacementPreview ? new Color(1f, 0.92f, 0.75f, 0.6f) : new Color(0.08f, 0.06f, 0.05f, 0.75f));

            UpdateMining(input, dt);
            if (input.PlacePressed && _placeCooldown <= 0f)
            {
                TryPlace();
            }
        }

        // ---------------------------------------------------------------- mining

        private void UpdateMining(GameInput input, float dt)
        {
            _swingTimer -= dt;
            bool mining = input.MineHeld && HasTarget && Blocks.Get(Target.Type).Mineable;
            if (!mining)
            {
                _miningProgress = Mathf.MoveTowards(_miningProgress, 0f, dt * 2f);
                if (_miningProgress <= 0f)
                {
                    _crack.gameObject.SetActive(false);
                }
                if (input.MineHeld && _swingTimer <= 0f)
                {
                    // Swinging at air still swings.
                    _hands.Swing();
                    _swingTimer = GameConfig.SwingInterval;
                }
                return;
            }

            if (Target.Block != _miningBlock)
            {
                _miningBlock = Target.Block;
                _miningProgress = 0f;
            }

            ref readonly BlockDef def = ref Blocks.Get(Target.Type);
            _miningProgress += dt / Mathf.Max(0.05f, def.Hardness);

            if (_swingTimer <= 0f)
            {
                _hands.Swing();
                _swingTimer = GameConfig.SwingInterval;
                _impactAt = Time.time + GameConfig.SwingInterval * 0.42f;
            }
            if (_impactAt > 0f && Time.time >= _impactAt)
            {
                _impactAt = -1f;
                Vector3 point = _player.EyePosition + _player.LookDirection * Target.Distance;
                AudioManager.Instance?.PlayAt(AudioManager.HitFor(def.Sound), point, 0.55f, 0.12f, 20f);
                EmitDust(point, Target.Normal, def.ParticleColor, 5);
                _player.ShakeAmount = Mathf.Max(_player.ShakeAmount, 0.03f);
            }

            int stage = Mathf.Clamp(Mathf.FloorToInt(_miningProgress * BlockTextureFactory.CrackStages), 0, BlockTextureFactory.CrackStages - 1);
            bool cube = def.Shape == BlockShape.Cube;
            _crack.gameObject.SetActive(cube && _miningProgress > 0.05f);
            _crack.position = Target.Block;
            _crackMaterial.SetFloat("_Stage", stage);

            if (_miningProgress >= 1f)
            {
                Break(Target.Block, Target.Type);
                _miningProgress = 0f;
                _crack.gameObject.SetActive(false);
            }
        }

        private void Break(Vector3Int block, BlockType type)
        {
            ref readonly BlockDef def = ref Blocks.Get(type);
            _world.SetBlock(block, BlockType.Air);
            BlocksMined++;
            Vector3 center = block + Vector3.one * 0.5f;
            AudioManager.Instance?.PlayAt(AudioManager.BreakFor(def.Sound), center, 0.8f, 0.1f, 25f);
            EmitDebris(block, def.ParticleColor, def.Shape == BlockShape.Cube ? 14 : 6);
            EmitDust(center, Vector3Int.up, def.ParticleColor, 8);
            _player.ShakeAmount = Mathf.Max(_player.ShakeAmount, def.Shape == BlockShape.Cube ? 0.08f : 0f);

            if (def.Drop != BlockType.Air && Inventory.Add(def.Drop))
            {
                _flights[_nextFlight].Launch(center, Blocks.Get(def.Drop).ParticleColor, _player.CameraRig);
                _nextFlight = (_nextFlight + 1) % _flights.Length;
                int count = Inventory.CountAll();
                AudioManager.Instance?.Play(SoundId.Pickup, 0.3f, 0.05f, 1f + Mathf.Min(count, 30) * 0.004f);
            }
            BlockBroken?.Invoke(block, type);
        }

        private void EmitDebris(Vector3Int block, Color color, int count)
        {
            _debrisFloor.position = new Vector3(0, block.y + 0.02f, 0);
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                p.position = block + new Vector3(UnityEngine.Random.Range(0.15f, 0.85f), UnityEngine.Random.Range(0.2f, 0.85f), UnityEngine.Random.Range(0.15f, 0.85f));
                Vector3 outward = (p.position - (block + Vector3.one * 0.5f)).normalized;
                p.velocity = outward * UnityEngine.Random.Range(1.2f, 3.2f) + Vector3.up * UnityEngine.Random.Range(1.5f, 3.5f);
                p.startSize = UnityEngine.Random.Range(0.09f, 0.18f);
                p.startLifetime = UnityEngine.Random.Range(0.7f, 1.3f);
                float shade = UnityEngine.Random.Range(0.75f, 1.15f);
                p.startColor = new Color(color.r * shade, color.g * shade, color.b * shade, 1f);
                p.rotation = UnityEngine.Random.Range(0f, 360f);
                p.angularVelocity = UnityEngine.Random.Range(-500f, 500f);
                _debris.Emit(p, 1);
            }
        }

        private void EmitDust(Vector3 point, Vector3Int normal, Color color, int count)
        {
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                p.position = point + (Vector3)normal * 0.05f + UnityEngine.Random.insideUnitSphere * 0.15f;
                p.velocity = ((Vector3)normal * UnityEngine.Random.Range(0.6f, 1.6f) + UnityEngine.Random.insideUnitSphere * 0.9f);
                p.startSize = UnityEngine.Random.Range(0.04f, 0.09f);
                p.startLifetime = UnityEngine.Random.Range(0.3f, 0.6f);
                p.startColor = Color.Lerp(color, Color.white, 0.2f);
                _dust.Emit(p, 1);
            }
        }

        // ---------------------------------------------------------------- placing

        private void UpdatePlacementPreview()
        {
            HasPlacementPreview = false;
            if (Inventory.SelectedStack.IsEmpty)
            {
                return;
            }
            // Pillaring: mid-jump and looking straight down, the block goes into the cell just vacated,
            // even when standing at a rim where the view ray would miss the ground.
            if (_player.Pitch < -70f && !_player.Grounded)
            {
                Vector3 feet = _player.Position;
                var under = new Vector3Int(Mathf.FloorToInt(feet.x), Mathf.FloorToInt(feet.y - 1f), Mathf.FloorToInt(feet.z));
                if (IsReplaceable(_world.GetBlock(under)) && !IntersectsPlayer(under) && HasSolidNeighbour(under))
                {
                    HasPlacementPreview = true;
                    PlacementPreview = under;
                    return;
                }
            }
            // A hit far below the feet means the player is looking down past an edge, not at that distant block.
            bool farBelow = HasTarget && Target.Distance > 3f && Target.Block.y < Mathf.FloorToInt(_player.Position.y) - 1;
            if ((!HasTarget || farBelow) && TryAssistTarget(out Vector3Int cell))
            {
                HasPlacementPreview = true;
                PlacementPreview = cell;
            }
        }

        /// <summary>
        /// Looking down past an edge at nothing: offer the cell in front of the block underfoot, so bridges can be
        /// built out over the drop without crouching and looking backwards.
        /// </summary>
        private bool TryAssistTarget(out Vector3Int cell)
        {
            cell = default;
            if (_player.Pitch > -18f)
            {
                return false;
            }
            Vector3 feet = _player.Position;
            Vector3 look = _player.LookDirection;
            Vector3 flat = new Vector3(look.x, 0, look.z);
            if (flat.sqrMagnitude < 0.0001f)
            {
                return false;
            }
            Vector3Int dir = Mathf.Abs(flat.x) > Mathf.Abs(flat.z) ? new Vector3Int(flat.x > 0 ? 1 : -1, 0, 0) : new Vector3Int(0, 0, flat.z > 0 ? 1 : -1);
            int groundY = Mathf.FloorToInt(feet.y - 0.05f);
            // Find a supporting block under the player's footprint, preferring the one nearest the edge we face.
            float half = GameConfig.PlayerWidth * 0.5f - 0.02f;
            Vector3Int best = default;
            bool found = false;
            float bestScore = float.MinValue;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var c = new Vector3Int(Mathf.FloorToInt(feet.x + sx * half), groundY, Mathf.FloorToInt(feet.z + sz * half));
                    if (!_world.IsSolid(c.x, c.y, c.z))
                    {
                        continue;
                    }
                    float score = Vector3.Dot(c, (Vector3)dir);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = c;
                        found = true;
                    }
                }
            }
            if (!found)
            {
                return false;
            }
            Vector3Int candidate = best + dir;
            if (!IsReplaceable(_world.GetBlock(candidate)))
            {
                return false;
            }
            if (Vector3.Distance(_player.EyePosition, candidate + Vector3.one * 0.5f) > GameConfig.ReachDistance)
            {
                return false;
            }
            cell = candidate;
            return true;
        }

        private bool HasSolidNeighbour(Vector3Int c)
        {
            return _world.IsSolid(c.x, c.y - 1, c.z) || _world.IsSolid(c.x + 1, c.y, c.z) || _world.IsSolid(c.x - 1, c.y, c.z)
                || _world.IsSolid(c.x, c.y, c.z + 1) || _world.IsSolid(c.x, c.y, c.z - 1);
        }

        private static bool IsReplaceable(BlockType type)
        {
            BlockShape s = Blocks.Get(type).Shape;
            return type == BlockType.Air || s == BlockShape.Cross || s == BlockShape.Liquid;
        }

        private void TryPlace()
        {
            if (Inventory.SelectedStack.IsEmpty)
            {
                Inventory.SelectNextFilled();
                if (Inventory.SelectedStack.IsEmpty)
                {
                    HintRequested?.Invoke("empty");
                    return;
                }
            }
            Vector3Int cell;
            if (HasPlacementPreview)
            {
                cell = PlacementPreview;
            }
            else if (HasTarget)
            {
                bool plant = Blocks.Get(Target.Type).Shape == BlockShape.Cross;
                cell = plant ? Target.Block : Target.Block + Target.Normal;
            }
            else
            {
                return;
            }
            if (!_world.Volume.InBounds(cell.x, cell.y, cell.z) || !IsReplaceable(_world.GetBlock(cell)))
            {
                return;
            }
            if (IntersectsPlayer(cell))
            {
                return;
            }
            BlockType type = Inventory.SelectedStack.Type;
            if (!_world.SetBlock(cell, type))
            {
                return;
            }
            Inventory.ConsumeSelected();
            Inventory.SelectNextFilled();
            BlocksPlaced++;
            _placeCooldown = 0.12f;
            _hands.Place();
            Vector3 center = cell + Vector3.one * 0.5f;
            AudioManager.Instance?.PlayAt(SoundId.Place, center, 0.7f, 0.12f, 20f);
            AudioManager.Instance?.PlayAt(AudioManager.HitFor(Blocks.Get(type).Sound), center, 0.35f, 0.1f, 20f);
            EmitDust(center + Vector3.down * 0.45f, Vector3Int.up, new Color(0.9f, 0.85f, 0.75f), 6);
            BlockPlaced?.Invoke(cell, type);
        }

        private bool IntersectsPlayer(Vector3Int cell)
        {
            Vector3 p = _player.Position;
            float h = GameConfig.PlayerWidth * 0.5f;
            bool x = cell.x < p.x + h && cell.x + 1 > p.x - h;
            bool y = cell.y < p.y + GameConfig.PlayerHeight && cell.y + 1 > p.y;
            bool z = cell.z < p.z + h && cell.z + 1 > p.z - h;
            return x && y && z;
        }
    }
}
