using TheShift.Audio;
using TheShift.Player;
using TheShift.World;
using UnityEngine;

namespace TheShift.Environment
{
    /// <summary>
    /// A tuft: a small moss creature that hops about its island. It turns to watch the player, comes closer if
    /// the player keeps still, and scatters when the player rushes at it or breaks blocks nearby.
    /// </summary>
    public sealed class Creature : MonoBehaviour
    {
        public enum Mood
        {
            Idle,
            Wander,
            Watch,
            Approach,
            Flee
        }

        private GameWorld _world;
        private PlayerController _player;
        private Transform _body;
        private Transform _ears;
        private Vector3 _home;
        private Mood _mood = Mood.Idle;
        private float _moodTimer;
        private float _stillTimer;
        private float _chirpCooldown;

        private bool _hopping;
        private Vector3 _hopFrom;
        private Vector3 _hopTo;
        private float _hopT;
        private float _hopDuration;
        private float _hopHeight;
        private float _yaw;
        private float _targetYaw;
        private float _squash;
        private float _earPerk;
        private Vector3 _goal;
        private bool _hasGoal;

        public Mood CurrentMood => _mood;
        public bool IsFleeing => _mood == Mood.Flee;

        public void Initialise(GameWorld world, PlayerController player, Vector3 position, GameObject prefab, Material material, int seed)
        {
            _world = world;
            _player = player;
            _home = position;
            transform.position = position;
            _yaw = seed * 77f % 360f;
            _targetYaw = _yaw;
            var model = prefab != null ? Instantiate(prefab, transform) : BuildFallback();
            ModelRig.Rebuild(model.transform, ModelRig.Tuft);
            model.transform.localScale = Vector3.one * 0.9f;
            foreach (var t in model.GetComponentsInChildren<Transform>())
            {
                if (t.name == "Front")
                {
                    Vector3 axis = t.position - model.transform.position;
                    axis.y = 0f;
                    if (axis.sqrMagnitude > 0.0001f)
                    {
                        model.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(axis.normalized, Vector3.up));
                    }
                }
            }
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            _body = model.transform;
            foreach (var t in model.GetComponentsInChildren<Transform>())
            {
                if (t.name.StartsWith("Ears"))
                {
                    _ears = t;
                }
            }
            _moodTimer = 1f + (seed % 3);
            if (PlayerInteraction.Instance != null)
            {
                PlayerInteraction.Instance.BlockBroken += OnBlockBroken;
            }
        }

        private GameObject BuildFallback()
        {
            var go = new GameObject("Tuft");
            go.transform.SetParent(transform, false);
            var child = new GameObject("Body");
            child.transform.SetParent(go.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Box(new Vector3(0, 0.25f, 0), new Vector3(0.5f, 0.45f, 0.5f), new Color(0.35f, 0.5f, 0.25f));
            child.AddComponent<MeshRenderer>();
            return go;
        }

        private void OnDestroy()
        {
            if (PlayerInteraction.Instance != null)
            {
                PlayerInteraction.Instance.BlockBroken -= OnBlockBroken;
            }
        }

        private void OnBlockBroken(Vector3Int block, BlockType type)
        {
            if (Vector3.Distance(block, transform.position) < 5f)
            {
                Startle();
            }
        }

        private void Startle()
        {
            if (_mood != Mood.Flee)
            {
                AudioManager.Instance?.PlayAt(SoundId.CreatureChirp, transform.position, 0.7f, 0.1f, 25f, 1.35f);
            }
            _mood = Mood.Flee;
            _moodTimer = 2.5f;
            _squash = -0.4f;
        }

        private void Update()
        {
            if (_world == null || !_world.Ready)
            {
                return;
            }
            float dt = Time.deltaTime;
            _chirpCooldown -= dt;
            _moodTimer -= dt;

            Vector3 toPlayer = _player != null ? _player.Position - transform.position : Vector3.one * 999f;
            float distance = new Vector2(toPlayer.x, toPlayer.z).magnitude;
            bool playerNear = distance < 7.5f && Mathf.Abs(toPlayer.y) < 4f && _player.MovementEnabled;
            float playerSpeed = _player != null ? new Vector2(_player.Velocity.x, _player.Velocity.z).magnitude : 0f;
            _stillTimer = playerNear && playerSpeed < 0.5f ? _stillTimer + dt : 0f;

            if (playerNear && distance < 3.5f && playerSpeed > GameConfig.WalkSpeed * 0.85f && _mood != Mood.Approach)
            {
                Startle();
            }

            switch (_mood)
            {
                case Mood.Idle:
                case Mood.Wander:
                    if (playerNear)
                    {
                        _mood = Mood.Watch;
                        if (_chirpCooldown <= 0f)
                        {
                            AudioManager.Instance?.PlayAt(SoundId.CreatureChirp, transform.position, 0.55f, 0.15f, 22f);
                            _chirpCooldown = 6f;
                            _squash = 0.3f;
                        }
                    }
                    else if (_moodTimer <= 0f && !_hopping)
                    {
                        PickWanderGoal();
                        _moodTimer = Random.Range(2.5f, 5f);
                    }
                    break;
                case Mood.Watch:
                    _targetYaw = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
                    _hasGoal = false;
                    if (!playerNear)
                    {
                        _mood = Mood.Wander;
                        _moodTimer = 1f;
                    }
                    else if (_stillTimer > 2.2f && distance > 2.2f)
                    {
                        _mood = Mood.Approach;
                    }
                    break;
                case Mood.Approach:
                    _targetYaw = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
                    if (!playerNear || playerSpeed > 1.5f)
                    {
                        _mood = Mood.Watch;
                    }
                    else if (distance > 1.8f)
                    {
                        _goal = _player.Position;
                        _hasGoal = true;
                    }
                    else
                    {
                        _hasGoal = false;
                        if (_chirpCooldown <= 0f)
                        {
                            AudioManager.Instance?.PlayAt(SoundId.CreatureChirp, transform.position, 0.5f, 0.2f, 18f, 1.15f);
                            _chirpCooldown = 4f;
                            _squash = 0.35f;
                        }
                    }
                    break;
                case Mood.Flee:
                    if (_player != null)
                    {
                        Vector3 away = transform.position - _player.Position;
                        away.y = 0f;
                        if (away.sqrMagnitude < 0.01f)
                        {
                            away = Vector3.forward;
                        }
                        _goal = transform.position + away.normalized * 3f;
                        _hasGoal = true;
                    }
                    if (_moodTimer <= 0f)
                    {
                        _mood = Mood.Wander;
                        _moodTimer = 2f;
                    }
                    break;
            }

            if (!_hopping && _hasGoal)
            {
                Vector3 d = _goal - transform.position;
                d.y = 0;
                if (d.magnitude < 0.4f)
                {
                    _hasGoal = false;
                }
                else
                {
                    TryHop(d.normalized, _mood == Mood.Flee);
                }
            }

            UpdateHop(dt);
            Animate(dt, playerNear);
        }

        private void PickWanderGoal()
        {
            if (Random.value < 0.35f)
            {
                _hasGoal = false;
                return;
            }
            Vector2 r = Random.insideUnitCircle * 4.5f;
            _goal = _home + new Vector3(r.x, 0, r.y);
            _hasGoal = true;
            _mood = Mood.Wander;
        }

        private void TryHop(Vector3 direction, bool fast)
        {
            float length = fast ? 1.1f : 0.75f;
            Vector3 target = transform.position + direction * length;
            int x = Mathf.FloorToInt(target.x);
            int z = Mathf.FloorToInt(target.z);
            int currentY = Mathf.FloorToInt(transform.position.y + 0.1f);
            int ground = int.MinValue;
            for (int y = currentY + 1; y >= currentY - 2; y--)
            {
                if (_world.IsSolid(x, y - 1, z) && !_world.IsSolid(x, y, z) && !_world.IsSolid(x, y + 1, z))
                {
                    ground = y;
                    break;
                }
            }
            // Never hop off an edge or up a wall; stay away from the island rim.
            if (ground == int.MinValue || Mathf.Abs(ground - currentY) > 1 || !HasSafeFooting(x, ground, z))
            {
                _hasGoal = false;
                _targetYaw += 120f;
                return;
            }
            _hopping = true;
            _hopFrom = transform.position;
            _hopTo = new Vector3(target.x, ground + 0.02f, target.z);
            _hopT = 0f;
            _hopDuration = fast ? 0.24f : 0.34f;
            _hopHeight = (fast ? 0.55f : 0.4f) + Mathf.Max(0f, ground - currentY);
            _targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            _squash = -0.25f;
        }

        private bool HasSafeFooting(int x, int y, int z)
        {
            int solid = 0;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (_world.IsSolid(x + dx, y - 1, z + dz) || _world.IsSolid(x + dx, y - 2, z + dz))
                    {
                        solid++;
                    }
                }
            }
            return solid >= 9;
        }

        private void UpdateHop(float dt)
        {
            if (!_hopping)
            {
                return;
            }
            _hopT += dt / _hopDuration;
            float t = Mathf.Clamp01(_hopT);
            Vector3 p = Vector3.Lerp(_hopFrom, _hopTo, t);
            p.y += Mathf.Sin(t * Mathf.PI) * _hopHeight;
            transform.position = p;
            if (_hopT >= 1f)
            {
                _hopping = false;
                _squash = -0.3f;
                if (Random.value < 0.25f)
                {
                    AudioManager.Instance?.PlayAt(SoundId.CreatureHop, transform.position, 0.25f, 0.2f, 12f);
                }
            }
        }

        private void Animate(float dt, bool playerNear)
        {
            _yaw = Mathf.MoveTowardsAngle(_yaw, _targetYaw, 360f * dt);
            transform.rotation = Quaternion.Euler(0, _yaw, 0);

            _squash = Mathf.MoveTowards(_squash, 0f, dt * 2.2f);
            float breathe = Mathf.Sin(Time.time * 3.1f + _home.x) * 0.03f;
            float stretch = _hopping ? 0.12f : _squash;
            if (_body != null)
            {
                _body.localScale = new Vector3(0.9f * (1f - stretch * 0.5f), 0.9f * (1f + stretch + breathe), 0.9f * (1f - stretch * 0.5f));
            }
            _earPerk = Mathf.MoveTowards(_earPerk, playerNear ? 1f : 0f, dt * 3f);
            if (_ears != null)
            {
                float flop = _hopping ? Mathf.Sin(_hopT * Mathf.PI) * -25f : Mathf.Sin(Time.time * 2f + _home.z) * 4f;
                _ears.localRotation = Quaternion.Euler(-12f * _earPerk + flop, 0, 0);
            }
        }
    }
}
