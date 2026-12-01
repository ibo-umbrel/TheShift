using Dawnreach.Audio;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Player
{
    /// <summary>
    /// First-person movement against the voxel grid: box collision, one-block auto step,
    /// swimming, landing weight, footsteps, and the long fall into the clouds.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public const float HalfWidth = 0.3f;
        public const float BodyHeight = 1.8f;
        public const float EyeHeight = 1.62f;

        private const float Gravity = 26f;
        private const float JumpSpeed = 8.5f;
        private const float WalkSpeed = 4.4f;
        private const float SprintSpeed = 6.3f;
        private const float GroundAcceleration = 60f;
        private const float AirAcceleration = 16f;
        private const float TerminalVelocity = 48f;
        private const float BaseFov = 72f;

        private VoxelWorld world;
        private Transform head;
        private Camera viewCamera;
        private Vector3 velocity;
        private float pitch;
        private float yaw;
        private float stepOffset;
        private float landingDip;
        private float landingDipVelocity;
        private float bobPhase;
        private float lastStepPhase;
        private float shake;
        private float groundedTime;
        private float airTime;
        private float highestAirY;
        private float fallBlend;
        private float lookUpPull;
        private float respawnFade;

        public PlayerInputState Input { get; } = new PlayerInputState();
        public bool Grounded { get; private set; }
        public bool InWater { get; private set; }
        public bool Falling { get; private set; }
        public bool ControlEnabled { get; set; } = true;
        public Vector3 Velocity => velocity;
        public Vector3 LastSafePosition { get; private set; }
        public float Whiteout { get; private set; }
        public int FallCount { get; private set; }
        public float Pitch => pitch;
        public float Yaw => yaw;
        public Transform Head => head;
        public Vector3 EyePosition => head.position;

        public event System.Action FallStarted;
        public event System.Action Respawned;

        public void Initialise(VoxelWorld voxelWorld, Camera cam, Vector3 spawn, float spawnYaw)
        {
            world = voxelWorld;
            head = new GameObject("Head").transform;
            head.SetParent(transform, false);
            head.localPosition = new Vector3(0f, EyeHeight, 0f);
            viewCamera = cam;
            AttachCamera();
            Teleport(spawn, spawnYaw, 0f);
            LastSafePosition = spawn;
        }

        public void AttachCamera()
        {
            viewCamera.transform.SetParent(head, false);
            viewCamera.transform.localPosition = Vector3.zero;
            viewCamera.transform.localRotation = Quaternion.identity;
            viewCamera.fieldOfView = BaseFov;
        }

        public void Teleport(Vector3 feet, float newYaw, float newPitch)
        {
            transform.position = feet;
            velocity = Vector3.zero;
            yaw = newYaw;
            pitch = newPitch;
            ApplyLook();
        }

        public void AddShake(float amount)
        {
            shake = Mathf.Max(shake, amount);
        }

        public void SetLook(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = Mathf.Clamp(newPitch, -89f, 89f);
            ApplyLook();
        }

        private void ApplyLook()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            head.localRotation = Quaternion.Euler(-pitch, 0f, 0f);
        }

        private void Update()
        {
            if (world == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            if (ControlEnabled)
            {
                yaw += Input.LookDelta.x;
                pitch = Mathf.Clamp(pitch + Input.LookDelta.y, -89f, 89f);
            }
            // While falling the view drifts up toward the island you left, unless you look elsewhere.
            if (Falling && Input.LookDelta.sqrMagnitude < 0.01f)
            {
                lookUpPull = Mathf.MoveTowards(lookUpPull, 1f, dt * 0.6f);
                pitch = Mathf.Lerp(pitch, 62f, dt * 0.9f * lookUpPull);
            }
            ApplyLook();

            Move(dt);
            UpdateFall(dt);
            UpdateCameraEffects(dt);
        }

        // ---------- movement ----------

        private void Move(float dt)
        {
            Vector3 p = transform.position;
            InWater = world.BoxTouchesWater(new Vector3(p.x - HalfWidth, p.y + 0.2f, p.z - HalfWidth), new Vector3(p.x + HalfWidth, p.y + 1.2f, p.z + HalfWidth));

            Vector2 move = ControlEnabled ? Input.Move : Vector2.zero;
            Vector3 wish = (transform.forward * move.y + transform.right * move.x);
            float speed = (Input.Sprint && ControlEnabled ? SprintSpeed : WalkSpeed) * (InWater ? 0.55f : 1f);
            Vector3 targetHorizontal = wish * speed;
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            float accel = Grounded ? GroundAcceleration : (Falling ? AirAcceleration * 0.4f : AirAcceleration);
            horizontal = Vector3.MoveTowards(horizontal, targetHorizontal, accel * dt);
            velocity.x = horizontal.x;
            velocity.z = horizontal.z;

            if (InWater)
            {
                velocity.y = Mathf.MoveTowards(velocity.y, ControlEnabled && Input.Jump ? 3.2f : -2.2f, 18f * dt);
            }
            else
            {
                velocity.y = Mathf.Max(velocity.y - Gravity * dt, -TerminalVelocity);
                if (Grounded && ControlEnabled && Input.Jump)
                {
                    velocity.y = JumpSpeed;
                    Grounded = false;
                    AudioManager.Instance?.Play(Sfx.Jump, 0.25f);
                }
            }

            float fallSpeed = -velocity.y;
            bool wasGrounded = Grounded;
            Vector3 delta = velocity * dt;
            int substeps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y), Mathf.Abs(delta.z)) / 0.4f);
            substeps = Mathf.Max(1, substeps);
            Grounded = false;
            for (int i = 0; i < substeps; i++)
            {
                MoveAxis(0, delta.x / substeps, wasGrounded);
                MoveAxis(2, delta.z / substeps, wasGrounded);
                MoveAxis(1, delta.y / substeps, wasGrounded);
            }
            if (!Grounded && velocity.y <= 0f)
            {
                // Standing exactly on a block top.
                Vector3 q = transform.position;
                if (world.BoxOverlapsSolid(new Vector3(q.x - HalfWidth + 0.01f, q.y - 0.02f, q.z - HalfWidth + 0.01f), new Vector3(q.x + HalfWidth - 0.01f, q.y, q.z + HalfWidth - 0.01f)))
                {
                    Grounded = true;
                }
            }

            if (Grounded && !wasGrounded) OnLanded(fallSpeed);
            if (Grounded)
            {
                groundedTime += dt;
                airTime = 0f;
                highestAirY = transform.position.y;
                TrackSafePosition();
            }
            else
            {
                groundedTime = 0f;
                airTime += dt;
                highestAirY = Mathf.Max(highestAirY, transform.position.y);
            }

            Footsteps(dt);
        }

        private bool Overlaps(Vector3 p)
        {
            return world.BoxOverlapsSolid(new Vector3(p.x - HalfWidth, p.y, p.z - HalfWidth), new Vector3(p.x + HalfWidth, p.y + BodyHeight, p.z + HalfWidth));
        }

        private void MoveAxis(int axis, float amount, bool wasGrounded)
        {
            if (amount == 0f) return;
            Vector3 p = transform.position;
            Vector3 next = p;
            next[axis] += amount;
            if (!Overlaps(next))
            {
                transform.position = next;
                return;
            }

            if (axis != 1)
            {
                // One-block step up, smoothed on the camera so it reads as a stride, not a teleport.
                Vector3 stepped = next;
                stepped.y = Mathf.Floor(p.y + 0.01f) + 1f;
                if (wasGrounded && stepped.y - p.y <= 1.05f && !Overlaps(stepped) && !Overlaps(new Vector3(p.x, stepped.y, p.z)))
                {
                    stepOffset -= stepped.y - p.y;
                    transform.position = stepped;
                    Grounded = true;
                    return;
                }
                if (amount > 0f) next[axis] = Mathf.Floor(next[axis] + HalfWidth) - HalfWidth - 0.001f;
                else next[axis] = Mathf.Floor(next[axis] - HalfWidth) + 1f + HalfWidth + 0.001f;
                if (!Overlaps(next)) transform.position = next;
                if (axis == 0) velocity.x = 0f; else velocity.z = 0f;
                return;
            }

            if (amount < 0f)
            {
                next.y = Mathf.Floor(next.y) + 1f;
                Grounded = true;
            }
            else
            {
                next.y = Mathf.Floor(next.y + BodyHeight) - BodyHeight - 0.001f;
            }
            if (!Overlaps(next)) transform.position = next;
            velocity.y = 0f;
        }

        private void TrackSafePosition()
        {
            if (groundedTime < 0.35f || InWater) return;
            Vector3 p = transform.position;
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y) - 1, z = Mathf.FloorToInt(p.z);
            if (!world.IsSolid(x, y, z)) return;
            // Only remember spots with ground around them, not the tip of a half-built bridge.
            int support = 0;
            if (world.IsSolid(x + 1, y, z)) support++;
            if (world.IsSolid(x - 1, y, z)) support++;
            if (world.IsSolid(x, y, z + 1)) support++;
            if (world.IsSolid(x, y, z - 1)) support++;
            if (support >= 3) LastSafePosition = new Vector3(x + 0.5f, y + 1f, z + 0.5f);
        }

        private void OnLanded(float impactSpeed)
        {
            if (impactSpeed > 3.5f)
            {
                float strength = Mathf.Clamp01((impactSpeed - 3.5f) / 14f);
                landingDipVelocity = -(1.2f + strength * 4f);
                byte under = world.GetBlock(Mathf.FloorToInt(transform.position.x), Mathf.FloorToInt(transform.position.y - 0.5f), Mathf.FloorToInt(transform.position.z));
                AudioManager.Instance?.Play(AudioManager.StepFor(Blocks.Get(under).Sound), 0.5f + strength * 0.4f, 0.1f, 0.85f);
                if (strength > 0.25f) AudioManager.Instance?.Play(Sfx.Land, 0.3f + strength * 0.6f);
                if (strength > 0.5f) AddShake(0.08f * strength);
            }
        }

        private void Footsteps(float dt)
        {
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            float speed = horizontal.magnitude;
            if (!Grounded || speed < 0.5f)
            {
                bobPhase = Mathf.MoveTowards(bobPhase, Mathf.Round(bobPhase), dt * 2f);
                return;
            }
            bobPhase += dt * speed * 0.42f;
            // One step every half cycle of the bob.
            float stepIndex = Mathf.Floor(bobPhase * 2f);
            if (stepIndex != lastStepPhase)
            {
                lastStepPhase = stepIndex;
                byte under = world.GetBlock(Mathf.FloorToInt(transform.position.x), Mathf.FloorToInt(transform.position.y - 0.5f), Mathf.FloorToInt(transform.position.z));
                AudioManager.Instance?.Play(AudioManager.StepFor(Blocks.Get(under).Sound), 0.22f + speed * 0.025f, 0.12f);
            }
        }

        // ---------- falling ----------

        private void UpdateFall(float dt)
        {
            float y = transform.position.y;
            if (!Falling && !Grounded && velocity.y < -14f && highestAirY - y > 8f && NothingBelow(36))
            {
                Falling = true;
                lookUpPull = 0f;
                FallCount++;
                FallStarted?.Invoke();
            }

            if (Falling)
            {
                fallBlend = Mathf.MoveTowards(fallBlend, 1f, dt * 0.8f);
                float cloud = WorldGenerator.CloudLevel;
                Whiteout = Mathf.Clamp01(1f - (y - cloud) / 16f);
                if (y < cloud - 3f || (Grounded && fallBlend > 0.2f))
                {
                    Respawn();
                }
            }
            else
            {
                fallBlend = Mathf.MoveTowards(fallBlend, 0f, dt * 1.5f);
                if (respawnFade > 0f)
                {
                    respawnFade = Mathf.MoveTowards(respawnFade, 0f, dt * 0.8f);
                    Whiteout = respawnFade;
                }
                else
                {
                    Whiteout = 0f;
                }
            }
            if (AudioManager.Instance != null) AudioManager.Instance.FallIntensity = Mathf.Max(fallBlend, Mathf.Clamp01((-velocity.y - 18f) / 20f));
        }

        private bool NothingBelow(int depth)
        {
            Vector3 p = transform.position;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            int y = Mathf.FloorToInt(p.y);
            for (int i = 1; i <= depth; i++)
            {
                if (world.IsSolid(x, y - i, z)) return false;
            }
            return true;
        }

        public void Respawn()
        {
            Falling = false;
            respawnFade = 1f;
            Whiteout = 1f;
            Vector3 safe = LastSafePosition;
            // Never drop the player back inside something they built over the spot.
            while (Overlaps(safe) && safe.y < VoxelWorld.SizeY - 2) safe.y += 1f;
            Teleport(safe, yaw, -10f);
            landingDipVelocity = -2f;
            Respawned?.Invoke();
        }

        // ---------- camera ----------

        private void UpdateCameraEffects(float dt)
        {
            stepOffset = Mathf.Lerp(stepOffset, 0f, 1f - Mathf.Exp(-12f * dt));
            // Spring for the landing dip.
            landingDipVelocity += (-landingDip * 90f - landingDipVelocity * 14f) * dt;
            landingDip += landingDipVelocity * dt;
            landingDip = Mathf.Clamp(landingDip, -0.4f, 0.2f);

            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            float bobAmount = Grounded ? Mathf.Clamp01(speed / WalkSpeed) : 0f;
            float bobY = Mathf.Abs(Mathf.Sin(bobPhase * Mathf.PI)) * 0.05f * bobAmount;
            float bobX = Mathf.Sin(bobPhase * Mathf.PI) * 0.025f * bobAmount;

            shake = Mathf.MoveTowards(shake, 0f, dt * 0.5f);
            float fallShake = fallBlend * 0.03f;
            Vector3 jitter = Random.insideUnitSphere * (shake + fallShake);

            head.localPosition = new Vector3(bobX, EyeHeight + stepOffset + landingDip + bobY, 0f) + jitter;
            float roll = Mathf.Sin(Time.time * 0.9f) * 6f * fallBlend;
            head.localRotation = Quaternion.Euler(-pitch, 0f, roll);
            float sprintFov = Input.Sprint && speed > WalkSpeed + 0.5f ? 5f : 0f;
            viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, BaseFov + sprintFov + fallBlend * 26f, dt * 4f);
        }
    }
}
