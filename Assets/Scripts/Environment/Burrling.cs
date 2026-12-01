using Dawnreach.Audio;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Environment
{
    /// <summary>
    /// Burrlings: round, leaf-eared island critters. They potter about, bolt when you rush or dig
    /// near them, and creep closer if you stand still for a while.
    /// </summary>
    public class Burrling : MonoBehaviour
    {
        private enum State { Idle, Wander, Flee, Curious }

        private const float HopInterval = 0.42f;
        private const float HopHeight = 0.35f;

        private static Mesh sharedMesh;

        private VoxelWorld world;
        private Transform player;
        private Transform body;
        private Vector3 home;
        private State state;
        private float stateTimer;
        private Vector3 target;
        private float hopTimer;
        private float hopProgress = 1f;
        private Vector3 hopFrom;
        private Vector3 hopTo;
        private float yaw;
        private float verticalVelocity;
        private Vector3 lastPlayerPosition;
        private float playerStillTime;
        private float chirpTimer;
        private float squash;

        public static System.Func<float> PlayerNoise;

        public bool IsFleeing => state == State.Flee;

        public void Initialise(VoxelWorld voxelWorld, Transform playerTransform, Material material, Vector3 spawn)
        {
            world = voxelWorld;
            player = playerTransform;
            home = spawn;
            transform.position = spawn;
            if (sharedMesh == null) sharedMesh = BuildModel().BuildMesh(new Vector3(4f, 0f, 4f), 1f / 11f, "Burrling");
            body = VoxelModel.CreateObject("Body", sharedMesh, material, transform).transform;
            yaw = Random.Range(0f, 360f);
            chirpTimer = Random.Range(3f, 9f);
            SetState(State.Idle, Random.Range(0.5f, 2f));
        }

        private static VoxelModel BuildModel()
        {
            var m = new VoxelModel(9, 11, 9);
            var fur = new Color32(214, 186, 140, 255);
            var furDark = new Color32(180, 150, 108, 255);
            var moss = new Color32(104, 140, 70, 255);
            var leaf = new Color32(122, 164, 78, 255);
            var leafDark = new Color32(82, 120, 54, 255);
            var eye = new Color32(24, 20, 18, 255);
            var nose = new Color32(190, 110, 96, 255);
            // Round body.
            for (int z = 0; z < 9; z++)
            for (int y = 0; y < 7; y++)
            for (int x = 0; x < 9; x++)
            {
                float dx = (x - 4f) / 4.3f, dy = (y - 3f) / 3.6f, dz = (z - 4f) / 4.3f;
                if (dx * dx + dy * dy + dz * dz > 1f) continue;
                Color32 c = y >= 4 && z < 6 ? moss : ((x + y + z) % 3 == 0 ? furDark : fur);
                m.Set(x, y, z, c);
            }
            // Face toward +z.
            m.Set(3, 4, 8, eye);
            m.Set(5, 4, 8, eye);
            m.Set(4, 3, 8, nose);
            // Leaf ears that sweep back.
            for (int i = 0; i < 4; i++)
            {
                m.Set(2, 6 + i, 5 - i / 2, i == 3 ? leafDark : leaf);
                m.Set(6, 6 + i, 5 - i / 2, i == 3 ? leafDark : leaf);
                if (i < 3)
                {
                    m.Set(1, 6 + i, 5 - i / 2, leafDark);
                    m.Set(7, 6 + i, 5 - i / 2, leafDark);
                }
            }
            // Tiny feet and a tail tuft.
            m.Set(2, 0, 6, furDark); m.Set(6, 0, 6, furDark); m.Set(2, 0, 2, furDark); m.Set(6, 0, 2, furDark);
            m.Set(4, 4, 0, moss); m.Set(4, 5, 0, leaf);
            return m;
        }

        private void SetState(State next, float duration)
        {
            state = next;
            stateTimer = duration;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (world == null) return;
            ThinkAboutPlayer(dt);
            stateTimer -= dt;

            switch (state)
            {
                case State.Idle:
                    if (stateTimer <= 0f)
                    {
                        Vector2 r = Random.insideUnitCircle * 4f;
                        target = home + new Vector3(r.x, 0f, r.y);
                        SetState(State.Wander, Random.Range(2f, 5f));
                    }
                    break;
                case State.Wander:
                    HopToward(target, 1f);
                    if (stateTimer <= 0f || Flat(transform.position - target).magnitude < 0.6f) SetState(State.Idle, Random.Range(1f, 4f));
                    break;
                case State.Flee:
                    Vector3 away = Flat(transform.position - player.position).normalized;
                    HopToward(transform.position + away * 3f, 1.9f);
                    if (stateTimer <= 0f) SetState(State.Idle, Random.Range(1f, 2f));
                    break;
                case State.Curious:
                    Vector3 toPlayer = Flat(player.position - transform.position);
                    if (toPlayer.magnitude > 2.2f) HopToward(player.position, 0.7f);
                    else FaceToward(player.position, dt);
                    break;
            }

            ApplyGravity(dt);
            AnimateHop(dt);
        }

        private void ThinkAboutPlayer(float dt)
        {
            if (player == null) return;
            float distance = Vector3.Distance(player.position, transform.position);
            float moved = (player.position - lastPlayerPosition).magnitude / Mathf.Max(dt, 0.0001f);
            lastPlayerPosition = player.position;
            playerStillTime = moved < 0.4f ? playerStillTime + dt : 0f;
            float noise = PlayerNoise != null ? PlayerNoise() : 0f;

            if (state != State.Flee && distance < 3.6f && (moved > 3f || noise > 0.5f))
            {
                SetState(State.Flee, Random.Range(1.6f, 2.6f));
                AudioManager.Instance?.PlayAt(Sfx.Squeak, transform.position, 0.6f, 0.15f, 24f);
                return;
            }
            if (state != State.Flee && state != State.Curious && distance < 10f && playerStillTime > 2f)
            {
                SetState(State.Curious, 8f);
                AudioManager.Instance?.PlayAt(Sfx.Chirp, transform.position, 0.5f, 0.2f, 24f);
            }
            if (state == State.Curious && (playerStillTime < 0.1f || distance > 12f)) SetState(State.Idle, 1f);

            chirpTimer -= dt;
            if (chirpTimer <= 0f)
            {
                chirpTimer = Random.Range(6f, 14f);
                if (distance < 20f) AudioManager.Instance?.PlayAt(Sfx.Chirp, transform.position, 0.35f, 0.2f, 22f);
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private void FaceToward(Vector3 point, float dt)
        {
            Vector3 d = Flat(point - transform.position);
            if (d.sqrMagnitude < 0.001f) return;
            float wanted = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            yaw = Mathf.MoveTowardsAngle(yaw, wanted, 360f * dt);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private void HopToward(Vector3 point, float speed)
        {
            FaceToward(point, Time.deltaTime);
            if (hopProgress < 1f) return;
            hopTimer -= Time.deltaTime * speed;
            if (hopTimer > 0f) return;
            hopTimer = HopInterval;
            Vector3 d = Flat(point - transform.position);
            if (d.magnitude < 0.3f) return;
            Vector3 next = transform.position + d.normalized * Mathf.Min(0.55f * Mathf.Max(1f, speed * 0.8f), d.magnitude);
            if (!TryGroundAt(next, out float groundY)) return;
            if (groundY - transform.position.y > 1.05f) return;
            hopFrom = transform.position;
            hopTo = new Vector3(next.x, groundY, next.z);
            hopProgress = 0f;
        }

        /// <summary>Only hop where there's ground close below, so burrlings never leap off an island.</summary>
        private bool TryGroundAt(Vector3 p, out float groundY)
        {
            groundY = 0f;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            int start = Mathf.FloorToInt(transform.position.y) + 1;
            int ground = world.FindGround(x, z, start);
            if (ground < 0 || transform.position.y - (ground + 1) > 1.1f) return false;
            if (world.GetBlock(x, ground + 1, z) == (byte)BlockType.Water) return false;
            if (world.IsSolid(x, ground + 1, z) || world.IsSolid(x, ground + 2, z)) return false;
            groundY = ground + 1f;
            return true;
        }

        private void ApplyGravity(float dt)
        {
            if (hopProgress < 1f) return;
            Vector3 p = transform.position;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            bool supported = world.IsSolid(x, Mathf.FloorToInt(p.y - 0.05f), z);
            if (supported)
            {
                verticalVelocity = 0f;
                return;
            }
            verticalVelocity -= 20f * dt;
            p.y += verticalVelocity * dt;
            int below = Mathf.FloorToInt(p.y);
            if (world.IsSolid(x, below, z))
            {
                p.y = below + 1f;
                verticalVelocity = 0f;
                squash = 0.35f;
            }
            if (p.y < WorldGenerator.CloudLevel)
            {
                // Lost to the clouds: it scampers back home.
                p = home;
                verticalVelocity = 0f;
            }
            transform.position = p;
        }

        private void AnimateHop(float dt)
        {
            squash = Mathf.MoveTowards(squash, 0f, dt * 2.5f);
            float stretch = 0f;
            if (hopProgress < 1f)
            {
                hopProgress = Mathf.Min(1f, hopProgress + dt / 0.28f);
                Vector3 p = Vector3.Lerp(hopFrom, hopTo, hopProgress);
                p.y += Mathf.Sin(hopProgress * Mathf.PI) * HopHeight + (hopTo.y - hopFrom.y) * 0f;
                transform.position = p;
                stretch = Mathf.Sin(hopProgress * Mathf.PI) * 0.18f;
                if (hopProgress >= 1f) squash = 0.22f;
            }
            float sy = 1f + stretch - squash;
            float sxz = 1f - stretch * 0.5f + squash * 0.6f;
            body.localScale = new Vector3(sxz, sy, sxz);
        }
    }
}
