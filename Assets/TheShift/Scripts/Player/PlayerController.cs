using System;
using TheShift.Audio;
using TheShift.World;
using UnityEngine;

namespace TheShift.Player
{
    /// <summary>
    /// First-person movement against the voxel grid: walking, jumping with coyote time and buffering,
    /// automatic one-block step-ups, careful edge walking while sneaking, swimming, sliding on slippery ice, climbing
    /// chains and ropes, and camera feel.
    /// </summary>
    public sealed class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        public readonly GameInput Input = new GameInput();
        public Camera Camera { get; private set; }
        public Transform CameraRig { get; private set; }

        public Vector3 Velocity;
        public float Yaw;
        public float Pitch;
        public bool Grounded { get; private set; }
        public bool InWater { get; private set; }
        /// <summary>Standing on slippery ice: slow to speed up, slow to stop, and a faster top speed.</summary>
        public bool OnIce { get; private set; }
        /// <summary>Touching a chain or rope: forward or jump climbs it, sneak holds on, otherwise a slow slide down.</summary>
        public bool Climbing { get; private set; }
        /// <summary>The lift the player is standing on, if any.</summary>
        public Lift RidingLift => _riding;
        public bool MovementEnabled { get; set; }
        public bool LookEnabled { get; set; }
        public float ExtraFov { get; set; }
        public float ShakeAmount { get; set; }
        public float PitchBias { get; set; }
        public float TerminalVelocity { get; set; } = GameConfig.TerminalVelocity;
        public float DistanceWalked { get; private set; }
        public float AirTime { get; private set; }

        public Vector3 Position => transform.position;
        public Vector3 EyePosition => CameraRig.position;
        public Vector3 LookDirection => CameraRig.forward;

        public event Action<float> Landed;

        private GameWorld _world;
        private float _coyote;
        private float _jumpBuffer;
        private float _stepSmooth;
        private float _landDip;
        private float _landDipVelocity;
        private float _bobPhase;
        private float _bobAmount;
        private float _footDistance;
        private Lift _riding;

        private const float HalfWidth = GameConfig.PlayerWidth * 0.5f;
        private const float Height = GameConfig.PlayerHeight;
        private const float Epsilon = 0.001f;

        private void Awake()
        {
            Instance = this;
        }

        public void Initialise(GameWorld world, Camera cam)
        {
            _world = world;
            CameraRig = new GameObject("Camera rig").transform;
            CameraRig.SetParent(transform, false);
            CameraRig.localPosition = new Vector3(0, GameConfig.EyeHeight, 0);
            Camera = cam;
            cam.transform.SetParent(CameraRig, false);
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1400f;
            cam.fieldOfView = GameSettings.FieldOfView;
        }

        public void Teleport(Vector3 feet, float yaw, float pitch)
        {
            transform.position = feet;
            Velocity = Vector3.zero;
            Yaw = yaw;
            Pitch = pitch;
            _stepSmooth = 0f;
            AirTime = 0f;
            ApplyView(0f);
        }

        /// <summary>
        /// Puts the player at a spot as if the climb had just begun there: no motion, jump timing, landing dip,
        /// shake or field-of-view change is carried over from what happened before (used after a fall).
        /// </summary>
        public void ResetTo(Vector3 feet, float yaw, float pitch)
        {
            Grounded = false;
            _coyote = 0f;
            _jumpBuffer = 0f;
            _landDip = 0f;
            _landDipVelocity = 0f;
            _bobAmount = 0f;
            _footDistance = 0f;
            ShakeAmount = 0f;
            ExtraFov = 0f;
            PitchBias = 0f;
            TerminalVelocity = GameConfig.TerminalVelocity;
            if (Camera != null)
            {
                Camera.fieldOfView = GameSettings.FieldOfView;
            }
            Teleport(feet, yaw, pitch);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Input.BeginFrame();

            if (LookEnabled)
            {
                if (Input.HasLookOverride)
                {
                    Yaw = Input.OverrideYaw;
                    Pitch = Input.OverridePitch;
                }
                else
                {
                    Yaw += Input.LookDelta.x * GameSettings.MouseSensitivity;
                    // Pitch is positive when looking up, and moving the mouse up gives a positive delta.
                    Pitch += Input.LookDelta.y * GameSettings.MouseSensitivity * (GameSettings.InvertMouseY ? -1f : 1f);
                }
                Pitch = Mathf.Clamp(Pitch, -89f, 89f);
            }

            if (_world != null && _world.Ready)
            {
                Simulate(dt);
            }
            ApplyView(dt);
        }

        private void Simulate(float dt)
        {
            Vector3 pos = transform.position;
            // Safety net: never stay embedded in a block, whatever put the player there.
            for (int k = 0; k < 3 && Collides(pos); k++)
            {
                pos.y = Mathf.Floor(pos.y) + 1f + Epsilon;
                Velocity.y = 0f;
            }
            InWater = IsWater(pos + Vector3.up * 0.3f) || IsWater(pos + Vector3.up * 1.1f);
            pos = RideAndAvoidLifts(pos);

            Vector2 move = MovementEnabled ? Input.Move : Vector2.zero;
            bool sneaking = MovementEnabled && Input.Sneak;
            float speed = GameConfig.WalkSpeed;
            if (MovementEnabled && Input.Sprint && move.y > 0.1f && !sneaking)
            {
                speed = GameConfig.SprintSpeed;
            }
            if (sneaking)
            {
                speed *= 0.42f;
            }
            if (InWater)
            {
                speed *= 0.6f;
            }

            OnIce = Grounded && !InWater && SlipperyUnder(pos);
            Climbing = !InWater && TouchesClimbable(pos);
            if (OnIce)
            {
                speed *= GameConfig.IceSpeedFactor;
            }

            Quaternion yawRot = Quaternion.Euler(0, Yaw, 0);
            Vector3 wish = (yawRot * new Vector3(move.x, 0, move.y)) * speed;
            Vector3 horizontal = new Vector3(Velocity.x, 0, Velocity.z);
            float accel = Grounded ? (OnIce ? GameConfig.IceAcceleration : GameConfig.GroundAcceleration) : GameConfig.AirAcceleration;
            if (!Grounded && !InWater && wish.sqrMagnitude > 0.01f && horizontal.sqrMagnitude > wish.sqrMagnitude)
            {
                // In the air a run-up faster than the player could reach on foot (from ice) is kept: steering only.
                wish = wish.normalized * horizontal.magnitude;
            }
            horizontal = Vector3.MoveTowards(horizontal, wish, accel * dt);
            if (Climbing && !Grounded)
            {
                // Hugging the chain: pushing forward climbs instead of carrying the player past it.
                horizontal = Vector3.ClampMagnitude(horizontal, GameConfig.ClimbHorizontalSpeed);
            }
            Velocity.x = horizontal.x;
            Velocity.z = horizontal.z;

            // Jumping: buffered presses and a little grace after walking off a ledge.
            _coyote = Grounded ? GameConfig.CoyoteTime : _coyote - dt;
            _jumpBuffer = MovementEnabled && Input.JumpPressed ? GameConfig.JumpBufferTime : _jumpBuffer - dt;
            if (InWater)
            {
                float target = MovementEnabled && Input.JumpHeld ? 3.2f : -1.6f;
                Velocity.y = Mathf.MoveTowards(Velocity.y, target, 18f * dt);
            }
            else if (Climbing && (!Grounded || move.y > 0.1f || (MovementEnabled && Input.JumpHeld)))
            {
                bool up = MovementEnabled && (move.y > 0.1f || Input.JumpHeld);
                if (up)
                {
                    Velocity.y = GameConfig.ClimbSpeed;
                }
                else if (sneaking)
                {
                    Velocity.y = 0f;
                }
                else
                {
                    Velocity.y = Mathf.Max(Velocity.y - GameConfig.Gravity * dt, -GameConfig.ClimbSlideSpeed);
                }
                _jumpBuffer = 0f;
                _coyote = 0f;
            }
            else
            {
                if (_jumpBuffer > 0f && _coyote > 0f)
                {
                    Velocity.y = GameConfig.JumpVelocity;
                    _jumpBuffer = 0f;
                    _coyote = 0f;
                    Grounded = false;
                    AudioManager.Instance?.Play(SoundId.Jump, 0.25f);
                }
                Velocity.y = Mathf.Max(Velocity.y - GameConfig.Gravity * dt, -TerminalVelocity);
            }

            bool wasGrounded = Grounded;
            float impact = -Velocity.y;
            Vector3 before = pos;

            pos = MoveHorizontal(pos, 0, Velocity.x * dt, sneaking, wasGrounded);
            pos = MoveHorizontal(pos, 2, Velocity.z * dt, sneaking, wasGrounded);
            float feetBeforeFall = pos.y;
            pos = MoveVertical(pos, Velocity.y * dt);
            pos = LandOnLifts(feetBeforeFall, pos);
            bool onLift = _riding != null && Mathf.Abs(pos.y - _riding.Top) < 0.06f && OverFootprint(_riding, pos);

            if (!Grounded && Velocity.y <= 0f && Collides(pos + Vector3.down * 0.04f))
            {
                Grounded = true;
            }
            else if (Grounded && !onLift && !Collides(pos + Vector3.down * 0.04f))
            {
                Grounded = false;
            }

            transform.position = pos;
            AirTime = Grounded ? 0f : AirTime + dt;

            if (Grounded && !wasGrounded && impact > 4f)
            {
                OnLanded(impact);
            }

            // Footsteps follow distance travelled on the ground.
            Vector3 delta = pos - before;
            float walked = new Vector2(delta.x, delta.z).magnitude;
            DistanceWalked += walked;
            if (Grounded && walked > 0f)
            {
                _footDistance += walked;
                _bobPhase += walked * 2.1f;
                if (_footDistance > (speed > GameConfig.WalkSpeed ? 2.4f : 2.0f))
                {
                    _footDistance = 0f;
                    PlayFootstep(pos, sneaking ? 0.15f : 0.32f);
                }
            }
            _bobAmount = Mathf.MoveTowards(_bobAmount, Grounded && walked > 0.001f ? 1f : 0f, dt * 5f);
        }

        private void OnLanded(float impact)
        {
            float strength = Mathf.Clamp01((impact - 4f) / 22f);
            _landDipVelocity -= 1.5f + strength * 5f;
            if (impact > 15f)
            {
                ShakeAmount = Mathf.Max(ShakeAmount, strength * 0.8f);
                AudioManager.Instance?.Play(SoundId.LandHard, 0.6f + strength * 0.4f);
            }
            else
            {
                AudioManager.Instance?.Play(SoundId.Land, 0.3f + strength * 0.4f);
            }
            PlayFootstep(transform.position, 0.4f);
            Landed?.Invoke(impact);
        }

        private void PlayFootstep(Vector3 pos, float volume)
        {
            Vector3Int below = Vector3Int.FloorToInt(pos + Vector3.down * 0.1f);
            BlockType type = _world.GetBlock(below);
            if (type == BlockType.Air)
            {
                return;
            }
            SoundMaterial material = Blocks.Get(type).Sound;
            BlockType at = _world.GetBlock(Vector3Int.FloorToInt(pos + Vector3.up * 0.1f));
            if (Blocks.Get(at).Shape == BlockShape.Cross)
            {
                AudioManager.Instance?.Play(SoundId.FootPlant, volume * 0.6f, 0.15f);
            }
            AudioManager.Instance?.Play(AudioManager.FootFor(material), volume, 0.12f);
        }

        // ---------------------------------------------------------------- collision

        private bool IsWater(Vector3 p)
        {
            return _world.GetBlock(Vector3Int.FloorToInt(p)) == BlockType.Water;
        }

        public bool Collides(Vector3 feet)
        {
            int x0 = Mathf.FloorToInt(feet.x - HalfWidth);
            int x1 = Mathf.FloorToInt(feet.x + HalfWidth - Epsilon);
            int y0 = Mathf.FloorToInt(feet.y);
            int y1 = Mathf.FloorToInt(feet.y + Height - Epsilon);
            int z0 = Mathf.FloorToInt(feet.z - HalfWidth);
            int z1 = Mathf.FloorToInt(feet.z + HalfWidth - Epsilon);
            for (int x = x0; x <= x1; x++)
            {
                for (int y = y0; y <= y1; y++)
                {
                    for (int z = z0; z <= z1; z++)
                    {
                        if (_world.IsSolid(x, y, z))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>True when any cell the body touches (with a little reach) holds a chain or rope.</summary>
        private bool TouchesClimbable(Vector3 feet)
        {
            const float reach = 0.1f;
            int x0 = Mathf.FloorToInt(feet.x - HalfWidth - reach);
            int x1 = Mathf.FloorToInt(feet.x + HalfWidth + reach);
            int y0 = Mathf.FloorToInt(feet.y);
            int y1 = Mathf.FloorToInt(feet.y + Height - Epsilon);
            int z0 = Mathf.FloorToInt(feet.z - HalfWidth - reach);
            int z1 = Mathf.FloorToInt(feet.z + HalfWidth + reach);
            for (int x = x0; x <= x1; x++)
            {
                for (int y = y0; y <= y1; y++)
                {
                    for (int z = z0; z <= z1; z++)
                    {
                        if (Blocks.IsClimbable(_world.GetBlock(new Vector3Int(x, y, z))))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>True when the block under the middle of the feet is slippery, or, at an edge, any block underfoot is.</summary>
        private bool SlipperyUnder(Vector3 feet)
        {
            int y = Mathf.FloorToInt(feet.y - 0.05f);
            BlockType centre = _world.GetBlock(new Vector3Int(Mathf.FloorToInt(feet.x), y, Mathf.FloorToInt(feet.z)));
            if (Blocks.IsSolid(centre))
            {
                return Blocks.IsSlippery(centre);
            }
            int x0 = Mathf.FloorToInt(feet.x - HalfWidth + 0.05f);
            int x1 = Mathf.FloorToInt(feet.x + HalfWidth - 0.05f);
            int z0 = Mathf.FloorToInt(feet.z - HalfWidth + 0.05f);
            int z1 = Mathf.FloorToInt(feet.z + HalfWidth - 0.05f);
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    if (Blocks.IsSlippery(_world.GetBlock(new Vector3Int(x, y, z))))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public bool HasGroundUnder(Vector3 feet)
        {
            int y = Mathf.FloorToInt(feet.y - 0.05f);
            int x0 = Mathf.FloorToInt(feet.x - HalfWidth + 0.05f);
            int x1 = Mathf.FloorToInt(feet.x + HalfWidth - 0.05f);
            int z0 = Mathf.FloorToInt(feet.z - HalfWidth + 0.05f);
            int z1 = Mathf.FloorToInt(feet.z + HalfWidth - 0.05f);
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    if (_world.IsSolid(x, y, z))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private Vector3 MoveHorizontal(Vector3 pos, int axis, float delta, bool sneaking, bool wasGrounded)
        {
            if (Mathf.Abs(delta) < 1e-6f)
            {
                return pos;
            }
            Vector3 target = pos;
            target[axis] += delta;
            Lift side = LiftInTheWay(target);
            if (side != null)
            {
                // A deck a little above the feet is stepped onto, like a block's edge; otherwise its side is a wall.
                float rise = side.Top - target.y;
                if ((wasGrounded || _coyote > 0f) && rise > 0f && rise <= 0.55f && !Collides(new Vector3(target.x, side.Top + Epsilon, target.z)))
                {
                    target.y = side.Top + Epsilon;
                    _stepSmooth -= rise;
                    _riding = side;
                    Velocity.y = 0f;
                    return target;
                }
                Velocity[axis] = 0f;
                return pos;
            }
            if (!Collides(target))
            {
                // Sneaking keeps the player on whatever holds them up: blocks, or the deck of the lift they ride.
                if (sneaking && Grounded && !HasGroundUnder(target) && !(_riding != null && OverFootprint(_riding, target)))
                {
                    Velocity[axis] = 0f;
                    return pos;
                }
                return target;
            }

            // Walk straight up one-block steps instead of making the player jump every stair.
            if ((wasGrounded || _coyote > 0f || InWater) && Velocity.y <= 0.5f)
            {
                Vector3 raised = target + Vector3.up * 1.0f;
                Vector3 headroom = pos + Vector3.up * 1.0f;
                if (!Collides(raised) && !Collides(headroom))
                {
                    // Settle onto the step surface.
                    raised.y = Mathf.Floor(raised.y + Epsilon) + Epsilon;
                    if (Collides(raised))
                    {
                        raised.y += 1f - Epsilon;
                    }
                    _stepSmooth -= raised.y - pos.y;
                    Velocity.y = 0f;
                    return raised;
                }
            }

            // Slide flush against the wall.
            if (delta > 0f)
            {
                float edge = Mathf.Floor(target[axis] + HalfWidth);
                target[axis] = edge - HalfWidth - Epsilon;
            }
            else
            {
                float edge = Mathf.Floor(target[axis] - HalfWidth) + 1f;
                target[axis] = edge + HalfWidth + Epsilon;
            }
            if (Collides(target))
            {
                target[axis] = pos[axis];
            }
            Velocity[axis] = 0f;
            return target;
        }

        private Vector3 MoveVertical(Vector3 pos, float delta)
        {
            Vector3 target = pos;
            target.y += delta;
            if (!Collides(target))
            {
                if (delta < 0f)
                {
                    Grounded = false;
                }
                return target;
            }
            if (delta < 0f)
            {
                target.y = Mathf.Floor(target.y) + 1f + Epsilon;
                if (Collides(target))
                {
                    target.y = pos.y;
                }
                Grounded = true;
            }
            else
            {
                target.y = Mathf.Floor(target.y + Height) - Height - Epsilon;
                if (Collides(target))
                {
                    target.y = pos.y;
                }
            }
            Velocity.y = 0f;
            return target;
        }

        // ---------------------------------------------------------------- lifts

        private static bool OverFootprint(Lift lift, Vector3 feet)
        {
            return feet.x + HalfWidth > lift.MinX && feet.x - HalfWidth < lift.MaxX && feet.z + HalfWidth > lift.MinZ && feet.z - HalfWidth < lift.MaxZ;
        }

        /// <summary>True when a body standing at these feet overlaps the deck's one-block slab.</summary>
        private static bool OverlapsDeck(Lift lift, Vector3 feet)
        {
            return OverFootprint(lift, feet) && feet.y < lift.Top - 0.02f && feet.y + Height > lift.Top - 1f;
        }

        private static Lift LiftInTheWay(Vector3 feet)
        {
            foreach (Lift lift in Lift.Active)
            {
                if (OverlapsDeck(lift, feet))
                {
                    return lift;
                }
            }
            return null;
        }

        /// <summary>
        /// Carries a rider with the deck, and pushes the player out from under a deck coming down onto them.
        /// </summary>
        private Vector3 RideAndAvoidLifts(Vector3 pos)
        {
            if (_riding != null && (!_riding.isActiveAndEnabled || !OverFootprint(_riding, pos) || pos.y > _riding.Top + 0.3f || pos.y < _riding.Top - 0.6f))
            {
                _riding = null;
            }
            if (_riding != null && Velocity.y <= Mathf.Max(0f, _riding.VerticalSpeed) + 0.01f)
            {
                pos.y = _riding.Top + Epsilon;
                Velocity.y = 0f;
                Grounded = true;
            }
            foreach (Lift lift in Lift.Active)
            {
                if (lift != _riding && OverlapsDeck(lift, pos))
                {
                    if (pos.y > lift.Top - 0.5f)
                    {
                        pos.y = lift.Top + Epsilon;
                        _riding = lift;
                        Grounded = true;
                    }
                    else
                    {
                        pos.y = lift.Top - 1f - Height - Epsilon;
                        Velocity.y = Mathf.Min(Velocity.y, lift.VerticalSpeed);
                    }
                    Velocity.y = Mathf.Min(Velocity.y, 0f);
                }
            }
            return pos;
        }

        /// <summary>Stops a fall on a deck the feet passed through this frame (Simulate plays the landing).</summary>
        private Vector3 LandOnLifts(float feetBefore, Vector3 pos)
        {
            foreach (Lift lift in Lift.Active)
            {
                if (pos.y >= lift.Top || !OverFootprint(lift, pos))
                {
                    continue;
                }
                // The deck may have risen a little this frame, so a small allowance below its top still counts.
                float allowance = 0.05f + Mathf.Max(0f, lift.VerticalSpeed) * Time.deltaTime;
                if (feetBefore >= lift.Top - allowance && Velocity.y <= Mathf.Max(0f, lift.VerticalSpeed) + 0.01f)
                {
                    pos.y = lift.Top + Epsilon;
                    Velocity.y = 0f;
                    Grounded = true;
                    _riding = lift;
                }
            }
            return pos;
        }

        // ---------------------------------------------------------------- view

        private void ApplyView(float dt)
        {
            transform.rotation = Quaternion.Euler(0, Yaw, 0);

            _stepSmooth = Mathf.Lerp(_stepSmooth, 0f, 1f - Mathf.Exp(-14f * dt));
            // Landing dip is a damped spring.
            _landDipVelocity += (-_landDip * 90f - _landDipVelocity * 14f) * dt;
            _landDip += _landDipVelocity * dt;
            _landDip = Mathf.Clamp(_landDip, -0.5f, 0.2f);

            float bobY = Mathf.Sin(_bobPhase * 2f) * 0.035f * _bobAmount;
            float bobX = Mathf.Cos(_bobPhase) * 0.025f * _bobAmount;
            CameraRig.localPosition = new Vector3(bobX, GameConfig.EyeHeight + _stepSmooth + _landDip * 0.35f + bobY, 0);

            ShakeAmount = Mathf.MoveTowards(ShakeAmount, 0f, dt * 1.5f);
            float t = Time.time * 22f;
            float shakeX = (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * ShakeAmount * 6f;
            float shakeY = (Mathf.PerlinNoise(0.7f, t) - 0.5f) * ShakeAmount * 6f;
            float roll = (Mathf.PerlinNoise(t * 0.7f, 5.1f) - 0.5f) * ShakeAmount * 5f;
            CameraRig.localRotation = Quaternion.Euler(Mathf.Clamp(-(Pitch + PitchBias), -89f, 89f) + shakeX, shakeY, roll);

            if (Camera != null)
            {
                float targetFov = GameSettings.FieldOfView + ExtraFov + (Input.Sprint && Velocity.sqrMagnitude > 25f ? 5f : 0f);
                Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, targetFov, 1f - Mathf.Exp(-6f * dt));
            }
        }
    }
}
