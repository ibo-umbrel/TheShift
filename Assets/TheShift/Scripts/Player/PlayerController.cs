using System;
using System.Collections.Generic;
using TheShift.Audio;
using TheShift.World;
using UnityEngine;

namespace TheShift.Player
{
    /// <summary>
    /// First-person movement against the voxel grid: walking, jumping with coyote time and buffering,
    /// automatic one-block step-ups, careful edge walking while sneaking, swimming, and camera feel.
    /// The player can also stand on moving ground (an <see cref="IPlayerFrame"/>), such as the sky whale's back.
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
        public bool MovementEnabled { get; set; }
        public bool LookEnabled { get; set; }
        public float ExtraFov { get; set; }
        public float ShakeAmount { get; set; }
        public float PitchBias { get; set; }
        public float TerminalVelocity { get; set; } = GameConfig.TerminalVelocity;
        public float DistanceWalked { get; private set; }
        public float AirTime { get; private set; }

        public Vector3 Position => transform.position;
        /// <summary>The moving ground the player is standing on, or null on the islands.</summary>
        public IPlayerFrame Frame { get; private set; }
        /// <summary>Moving ground the player is not standing on but still bumps into, such as the whale waiting at the summit.</summary>
        public IPlayerFrame Obstacle { get; set; }
        /// <summary>Feet position in the frame's grid while on moving ground, otherwise in the world.</summary>
        public Vector3 LocalPosition => Frame != null ? _local : transform.position;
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
        private float _safeTimer;
        private Vector3 _local;
        private readonly List<(float time, Vector3 position)> _safeHistory = new List<(float, Vector3)>();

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
            cam.fieldOfView = GameConfig.FieldOfView;
        }

        public void Teleport(Vector3 feet, float yaw, float pitch)
        {
            Frame = null;
            transform.position = feet;
            Velocity = Vector3.zero;
            Yaw = yaw;
            Pitch = pitch;
            _stepSmooth = 0f;
            AirTime = 0f;
            ApplyView(0f);
        }

        /// <summary>Steps onto moving ground, keeping the current momentum and view direction.</summary>
        public void AttachFrame(IPlayerFrame frame)
        {
            if (frame == null || Frame == frame)
            {
                return;
            }
            Quaternion toLocal = Quaternion.Inverse(frame.Rotation);
            _local = frame.WorldToLocal(transform.position);
            Velocity = toLocal * (Velocity - frame.PointVelocity(_local));
            Yaw = HeadingOf(toLocal * (Quaternion.Euler(0, Yaw, 0) * Vector3.forward), Yaw);
            Frame = frame;
            ApplyView(0f);
        }

        /// <summary>Puts the player on moving ground at a point of its grid, at rest.</summary>
        public void TeleportOnFrame(IPlayerFrame frame, Vector3 local, float yaw, float pitch)
        {
            Frame = frame;
            _local = local;
            transform.position = frame.LocalToWorld(local);
            Velocity = Vector3.zero;
            Yaw = yaw;
            Pitch = pitch;
            _stepSmooth = 0f;
            AirTime = 0f;
            ApplyView(0f);
        }

        /// <summary>Leaves moving ground, carrying its velocity into the world.</summary>
        public void DetachFrame()
        {
            if (Frame == null)
            {
                return;
            }
            Vector3 world = Frame.LocalToWorld(_local);
            Velocity = Frame.Rotation * Velocity + Frame.PointVelocity(_local);
            Yaw = HeadingOf(Frame.Rotation * (Quaternion.Euler(0, Yaw, 0) * Vector3.forward), Yaw);
            Frame = null;
            transform.position = world;
            ApplyView(0f);
        }

        /// <summary>A shove in the space the player moves in (the frame's, on moving ground), such as a knockback.</summary>
        public void AddImpulse(Vector3 velocity)
        {
            Velocity += velocity;
            if (velocity.y > 0f)
            {
                Grounded = false;
            }
        }

        private static float HeadingOf(Vector3 direction, float fallback)
        {
            direction.y = 0f;
            return direction.sqrMagnitude < 1e-4f ? fallback : Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        }

        private bool SolidAt(int x, int y, int z)
        {
            if (Frame != null)
            {
                return Frame.IsSolid(x, y, z);
            }
            return _world.IsSolid(x, y, z) || ObstacleAt(x, y, z);
        }

        /// <summary>Whether this world cell lies in a solid block of the obstacle's grid, sampled at the cell's centre.</summary>
        public bool ObstacleAt(int x, int y, int z)
        {
            if (Obstacle == null)
            {
                return false;
            }
            Vector3 local = Obstacle.WorldToLocal(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
            return Obstacle.IsSolid(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y), Mathf.FloorToInt(local.z));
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
                    Yaw += Input.LookDelta.x * GameConfig.MouseSensitivity;
                    // Pitch is positive when looking up, and moving the mouse up gives a positive delta.
                    Pitch += Input.LookDelta.y * GameConfig.MouseSensitivity;
                }
                Pitch = Mathf.Clamp(Pitch, -89f, 89f);
            }

            if (_world != null && _world.Ready)
            {
                Simulate(dt);
            }
            ApplyView(dt);
        }

        private void LateUpdate()
        {
            // Moving ground may have moved after this player's Update: follow it so the view never lags a frame.
            if (Frame != null)
            {
                transform.SetPositionAndRotation(Frame.LocalToWorld(_local), Frame.Rotation * Quaternion.Euler(0, Yaw, 0));
            }
        }

        private void Simulate(float dt)
        {
            Vector3 pos = Frame != null ? _local : transform.position;
            // Safety net: never stay embedded in a block, whatever put the player there.
            for (int k = 0; k < 3 && Collides(pos); k++)
            {
                pos.y = Mathf.Floor(pos.y) + 1f + Epsilon;
                Velocity.y = 0f;
            }
            InWater = IsWater(pos + Vector3.up * 0.3f) || IsWater(pos + Vector3.up * 1.1f);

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

            Quaternion yawRot = Quaternion.Euler(0, Yaw, 0);
            Vector3 wish = (yawRot * new Vector3(move.x, 0, move.y)) * speed;
            Vector3 horizontal = new Vector3(Velocity.x, 0, Velocity.z);
            float accel = Grounded ? GameConfig.GroundAcceleration : GameConfig.AirAcceleration;
            if (Frame != null && Grounded && !sneaking)
            {
                // Slick footing (a rolling whale): the feet barely hold unless the player grips by sneaking.
                accel *= Mathf.Lerp(0.12f, 1f, Frame.Grip);
            }
            horizontal = Vector3.MoveTowards(horizontal, wish, accel * dt);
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
                if (Frame != null)
                {
                    // Gravity seen from tilted ground pulls sideways too, and the frame may push (the wind of a dive).
                    Vector3 gravity = Quaternion.Inverse(Frame.Rotation) * (Vector3.down * GameConfig.Gravity);
                    Vector3 push = Frame.Push * (sneaking && Grounded ? 0.25f : 1f);
                    Velocity.x += (gravity.x + push.x) * dt;
                    Velocity.z += (gravity.z + push.z) * dt;
                    Velocity.y = Mathf.Max(Velocity.y + (gravity.y + push.y) * dt, -TerminalVelocity);
                }
                else
                {
                    Velocity.y = Mathf.Max(Velocity.y - GameConfig.Gravity * dt, -TerminalVelocity);
                }
            }

            bool wasGrounded = Grounded;
            float impact = -Velocity.y;
            Vector3 before = pos;

            pos = MoveHorizontal(pos, 0, Velocity.x * dt, sneaking, wasGrounded);
            pos = MoveHorizontal(pos, 2, Velocity.z * dt, sneaking, wasGrounded);
            pos = MoveVertical(pos, Velocity.y * dt);

            if (!Grounded && Velocity.y <= 0f && Collides(pos + Vector3.down * 0.04f))
            {
                Grounded = true;
            }
            else if (Grounded && !Collides(pos + Vector3.down * 0.04f))
            {
                Grounded = false;
            }

            if (Frame != null)
            {
                _local = pos;
                transform.position = Frame.LocalToWorld(pos);
            }
            else
            {
                transform.position = pos;
            }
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

            TrackSafeGround(pos, dt);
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
            if (Frame != null)
            {
                // The whale's back: hide, moss and crust underfoot.
                AudioManager.Instance?.Play(SoundId.FootSoft, volume, 0.15f, 0.85f);
                return;
            }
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

        private void TrackSafeGround(Vector3 pos, float dt)
        {
            _safeTimer -= dt;
            if (!Grounded || InWater || _safeTimer > 0f || Frame != null)
            {
                return;
            }
            _safeTimer = 0.4f;
            if (!_world.IsSolid(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.y - 0.1f), Mathf.FloorToInt(pos.z)))
            {
                return;
            }
            _safeHistory.Add((Time.time, pos));
            if (_safeHistory.Count > 40)
            {
                _safeHistory.RemoveAt(0);
            }
        }

        /// <summary>Where to put the player back after a fall: solid ground from a few seconds before it began.</summary>
        public Vector3 SafeRespawnPoint(float fallStartTime, Vector3 fallback)
        {
            for (int i = _safeHistory.Count - 1; i >= 0; i--)
            {
                if (_safeHistory[i].time < fallStartTime - 2.2f)
                {
                    return _safeHistory[i].position;
                }
            }
            return _safeHistory.Count > 0 ? _safeHistory[0].position : fallback;
        }

        public void ClearSafeHistory()
        {
            _safeHistory.Clear();
        }

        // ---------------------------------------------------------------- collision

        private bool IsWater(Vector3 p)
        {
            if (Frame != null)
            {
                return false;
            }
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
                        if (SolidAt(x, y, z))
                        {
                            return true;
                        }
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
                    if (SolidAt(x, y, z))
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
            if (!Collides(target))
            {
                if (sneaking && Grounded && !HasGroundUnder(target))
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

        // ---------------------------------------------------------------- view

        private void ApplyView(float dt)
        {
            transform.rotation = Frame != null ? Frame.Rotation * Quaternion.Euler(0, Yaw, 0) : Quaternion.Euler(0, Yaw, 0);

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
                float targetFov = GameConfig.FieldOfView + ExtraFov + (Input.Sprint && Velocity.sqrMagnitude > 25f ? 5f : 0f);
                Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, targetFov, 1f - Mathf.Exp(-6f * dt));
            }
        }
    }
}
