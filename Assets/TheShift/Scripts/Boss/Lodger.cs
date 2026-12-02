using UnityEngine;

namespace TheShift.Boss
{
    /// <summary>
    /// A Lodger: a tick the size of a dog that hatches from a brood sac and scuttles over the whale's back toward the
    /// player. It rears up before it lunges (the warning), so it can be dodged or struck first. Two hits kill it.
    /// It lives in the whale's space, standing on the deck grid.
    /// </summary>
    public sealed class Lodger
    {
        public enum LodgerState
        {
            Hatching,
            Chase,
            Rear,
            Lunge,
            Recover,
            Dead
        }

        private const float Speed = 3.4f;
        private const float RearTime = 0.55f;
        private const float LungeTime = 0.28f;
        private const float LungeSpeed = 10f;

        private readonly WhaleDeck _deck;
        private readonly Transform _root;
        private readonly Transform _body;
        private readonly Transform[] _legs = new Transform[6];
        private readonly Quaternion[] _legRest = new Quaternion[6];
        private readonly Renderer[] _renderers;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private Vector3 _local;
        private Vector3 _lungeDir;
        private float _heading;
        private float _flash;
        private float _gait;
        private bool _hitPlayer;

        public LodgerState State { get; private set; } = LodgerState.Hatching;
        public float StateTime { get; private set; }
        public int Health { get; private set; } = 2;
        public bool Alive => State != LodgerState.Dead;
        public Vector3 Local => _local;
        public Vector3 WorldCentre => _deck.LocalToWorld(_local + Vector3.up * 0.6f);
        public float Radius { get; }
        /// <summary>Set for one frame when a lunge connects with the player.</summary>
        public bool StruckPlayer { get; private set; }
        public Vector3 LungeDirection => _lungeDir;
        public bool JustReared { get; private set; }

        public Lodger(Transform whale, WhaleDeck deck, GameObject prefab, Material material, Vector3 local)
        {
            _deck = deck;
            _local = local;
            _root = new GameObject("Lodger").transform;
            _root.SetParent(whale, false);
            if (prefab != null)
            {
                var model = Object.Instantiate(prefab, _root).transform;
                ModelRig.Rebuild(model, ModelRig.Lodger);
                _body = ModelRig.Find(model, "Body");
                // Face +Z: the model's Front marker shows which way its head points.
                Transform front = ModelRig.Find(model, "Front");
                if (front != null && _body != null)
                {
                    Vector3 f = model.InverseTransformDirection(front.position - _body.position);
                    f.y = 0f;
                    if (f.sqrMagnitude > 1e-4f)
                    {
                        model.localRotation = Quaternion.Inverse(Quaternion.LookRotation(f.normalized, Vector3.up));
                    }
                }
                string[] names = { "Leg_L0", "Leg_L1", "Leg_L2", "Leg_R0", "Leg_R1", "Leg_R2" };
                for (int i = 0; i < names.Length; i++)
                {
                    _legs[i] = ModelRig.Find(model, names[i]);
                    _legRest[i] = _legs[i] != null ? _legs[i].localRotation : Quaternion.identity;
                }
                _renderers = model.GetComponentsInChildren<Renderer>();
                foreach (var r in _renderers)
                {
                    r.sharedMaterial = material;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                Bounds b = new Bounds(_root.position, Vector3.zero);
                foreach (var r in _renderers)
                {
                    b.Encapsulate(r.bounds);
                }
                Radius = Mathf.Max(0.6f, b.extents.magnitude * 0.7f);
            }
            else
            {
                _renderers = new Renderer[0];
                Radius = 0.7f;
            }
            _root.localScale = Vector3.one * 0.01f;
            _heading = Random.Range(0f, 360f);
            Apply(0f);
        }

        public void Tick(float dt, Vector3 playerLocal, bool playerOnDeck)
        {
            StruckPlayer = false;
            JustReared = false;
            StateTime += dt;
            Vector3 toPlayer = playerLocal - _local;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            switch (State)
            {
                case LodgerState.Hatching:
                    _root.localScale = Vector3.one * Mathf.SmoothStep(0.01f, 1f, StateTime / 0.7f);
                    if (StateTime > 0.8f)
                    {
                        SetState(LodgerState.Chase);
                    }
                    break;
                case LodgerState.Chase:
                    if (playerOnDeck && distance > 0.1f)
                    {
                        TurnToward(toPlayer, dt, 360f);
                        if (distance > 2.0f)
                        {
                            Move(Quaternion.Euler(0f, _heading, 0f) * Vector3.forward * (Speed * dt));
                            _gait += dt * 14f;
                        }
                        else if (StateTime > 0.4f)
                        {
                            _lungeDir = toPlayer / distance;
                            SetState(LodgerState.Rear);
                            JustReared = true;
                        }
                    }
                    break;
                case LodgerState.Rear:
                    if (StateTime > RearTime)
                    {
                        _hitPlayer = false;
                        SetState(LodgerState.Lunge);
                    }
                    break;
                case LodgerState.Lunge:
                    Move(_lungeDir * (LungeSpeed * dt));
                    _gait += dt * 30f;
                    if (!_hitPlayer && playerOnDeck)
                    {
                        Vector3 d = playerLocal - _local;
                        if (new Vector2(d.x, d.z).magnitude < 1.1f && Mathf.Abs(d.y) < 1.6f)
                        {
                            _hitPlayer = true;
                            StruckPlayer = true;
                        }
                    }
                    if (StateTime > LungeTime)
                    {
                        SetState(LodgerState.Recover);
                    }
                    break;
                case LodgerState.Recover:
                    if (StateTime > 1.1f)
                    {
                        SetState(LodgerState.Chase);
                    }
                    break;
                case LodgerState.Dead:
                    _root.localScale = Vector3.one * Mathf.Max(0.01f, 1f - StateTime * 4f);
                    break;
            }
            Apply(dt);
        }

        private void SetState(LodgerState s)
        {
            State = s;
            StateTime = 0f;
        }

        private void TurnToward(Vector3 direction, float dt, float rate)
        {
            float want = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            _heading = Mathf.MoveTowardsAngle(_heading, want, rate * dt);
        }

        /// <summary>Walks over the deck, stepping up and down blocks, but never off an edge.</summary>
        private void Move(Vector3 step)
        {
            Vector3 next = _local + step;
            int stand = _deck.StandHeight(Mathf.FloorToInt(next.x), Mathf.FloorToInt(next.z), Mathf.FloorToInt(_local.y) + 1);
            if (stand == int.MinValue || stand > _local.y + 1.2f || stand < _local.y - 2.5f)
            {
                return;
            }
            next.y = Mathf.MoveTowards(_local.y, stand, 0.6f);
            _local = next;
        }

        /// <summary>Takes a hit; returns true when it dies.</summary>
        public bool Hit(Vector3 pushLocal)
        {
            if (!Alive)
            {
                return false;
            }
            Health--;
            _flash = 1f;
            Move(pushLocal);
            if (State == LodgerState.Rear || State == LodgerState.Lunge)
            {
                SetState(LodgerState.Recover);
            }
            if (Health <= 0)
            {
                SetState(LodgerState.Dead);
                return true;
            }
            return false;
        }

        public bool Gone => State == LodgerState.Dead && StateTime > 0.3f;

        private void Apply(float dt)
        {
            float rear = State == LodgerState.Rear ? Mathf.SmoothStep(0f, 1f, StateTime / RearTime) : (State == LodgerState.Lunge ? 1f - StateTime / LungeTime : 0f);
            float bob = Mathf.Abs(Mathf.Sin(_gait)) * 0.08f;
            float shiver = State == LodgerState.Rear ? Mathf.Sin(StateTime * 70f) * 3f : 0f;
            _root.localPosition = _local + Vector3.up * bob;
            _root.localRotation = Quaternion.Euler(0f, _heading + shiver, 0f) * Quaternion.Euler(-rear * 38f, 0f, 0f);
            for (int i = 0; i < 6; i++)
            {
                if (_legs[i] == null)
                {
                    continue;
                }
                float phase = _gait + (i % 2 == 0 ? 0f : Mathf.PI) + (i >= 3 ? Mathf.PI : 0f);
                float swing = Mathf.Sin(phase) * 22f;
                float lift = State == LodgerState.Rear && i % 3 == 0 ? -40f * rear : 0f;
                _legs[i].localRotation = Quaternion.Euler(lift, swing, 0f) * _legRest[i];
            }
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 6f);
            foreach (var r in _renderers)
            {
                r.GetPropertyBlock(_block);
                _block.SetFloat("_Flash", _flash);
                _block.SetFloat("_Dissolve", State == LodgerState.Dead ? Mathf.Clamp01(StateTime * 3f) : 0f);
                _block.SetVector("_DissolveOrigin", _root.position);
                _block.SetFloat("_DissolveRadius", 1.5f);
                r.SetPropertyBlock(_block);
            }
        }

        public void Destroy()
        {
            Object.Destroy(_root.gameObject);
        }
    }

    /// <summary>A brood sac grown into the whale's back: pulses, hatches Lodgers, bursts after four hits.</summary>
    public sealed class BroodSac
    {
        private readonly Transform _root;
        private readonly Transform _model;
        private readonly Renderer[] _renderers;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private float _flash;
        private float _swell;
        private float _phase;
        private float _burst;

        public Vector3 Local { get; }
        public int Health { get; private set; } = 4;
        public bool Alive => Health > 0;
        public float HatchTimer { get; set; }
        public float Radius { get; }
        public Vector3 WorldCentre => _root.position + _root.up * Radius * 0.8f;
        public Transform Root => _root;

        public BroodSac(Transform whale, GameObject prefab, Material material, Vector3 local, float phase)
        {
            Local = local;
            _phase = phase;
            _root = new GameObject("Brood sac").transform;
            _root.SetParent(whale, false);
            _root.localPosition = local;
            _root.localRotation = Quaternion.Euler(0f, phase * 57f, 0f);
            if (prefab != null)
            {
                _model = Object.Instantiate(prefab, _root).transform;
                _renderers = _model.GetComponentsInChildren<Renderer>();
                foreach (var r in _renderers)
                {
                    r.sharedMaterial = material;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                Bounds b = new Bounds(_root.position, Vector3.zero);
                foreach (var r in _renderers)
                {
                    b.Encapsulate(r.bounds);
                }
                Radius = Mathf.Max(1f, Mathf.Max(b.extents.x, b.extents.z));
            }
            else
            {
                _renderers = new Renderer[0];
                Radius = 1.2f;
            }
            _root.localScale = Vector3.one * 0.01f;
        }

        /// <summary>0 = buried, 1 = grown. They push up out of the crust when the second phase begins.</summary>
        public float Grow { get; set; }

        /// <summary>Swells before it hatches a Lodger (0 to 1).</summary>
        public void Swell(float amount)
        {
            _swell = amount;
        }

        public bool Hit()
        {
            if (!Alive)
            {
                return false;
            }
            Health--;
            _flash = 1f;
            return Health <= 0;
        }

        public void Tick(float dt)
        {
            float t = Time.time + _phase;
            if (!Alive)
            {
                _burst += dt;
            }
            float pulse = 1f + Mathf.Sin(t * 3.1f) * 0.04f + _swell * 0.16f;
            float scale = Mathf.SmoothStep(0.01f, 1f, Grow) * pulse * (Alive ? 1f : Mathf.Max(0.01f, 1f - _burst * 3f));
            _root.localScale = new Vector3(scale, scale * (1f + Mathf.Sin(t * 3.1f + 0.6f) * 0.03f), scale);
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 6f);
            foreach (var r in _renderers)
            {
                r.GetPropertyBlock(_block);
                _block.SetFloat("_Flash", _flash);
                r.SetPropertyBlock(_block);
            }
        }

        public bool Gone => !Alive && _burst > 0.4f;

        public void Destroy()
        {
            Object.Destroy(_root.gameObject);
        }
    }
}
