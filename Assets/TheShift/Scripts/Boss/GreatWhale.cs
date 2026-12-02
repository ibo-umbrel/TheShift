using System.Collections.Generic;
using TheShift.Audio;
using UnityEngine;

namespace TheShift.Boss
{
    /// <summary>
    /// The sky whale up close, at a size a fight fits on: body, the blight crusting it, its walkable back, its song,
    /// and its flight (steering, banking, and the rolls and dives the Tenant forces on it). Runs before the player so
    /// the player always stands on the whale's current pose.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class GreatWhale : MonoBehaviour
    {
        private Transform _model;
        private Transform _blight;
        private readonly List<(Transform part, float amplitude, float phase)> _segments = new List<(Transform, float, float)>();
        private Transform _finLeft;
        private Transform _finRight;
        private Material _bodyMaterial;
        private Material _blightMaterial;
        private AudioSource _voice;
        private float _yaw;
        private float _pitch;
        private float _bank;
        private Vector3 _position;
        private float _blightDissolve;

        public WhaleDeck Deck { get; private set; }
        /// <summary>Where the Tenant is rooted, in the whale's space.</summary>
        public Vector3 MountLocal { get; private set; }
        /// <summary>Where a rider sits on the head, in the whale's space.</summary>
        public Vector3 SeatLocal { get; private set; }
        public Material BlightMaterial => _blightMaterial;

        /// <summary>Forward speed in metres per second.</summary>
        public float Speed { get; set; } = 9f;
        /// <summary>Extra roll in degrees (positive rolls the right side down), forced by the Tenant.</summary>
        public float ManeuverRoll { get; set; }
        /// <summary>Extra pitch in degrees (positive raises the head).</summary>
        public float ManeuverPitch { get; set; }
        /// <summary>How strongly the body and tail undulate (0 to 1).</summary>
        public float Undulation { get; set; } = 1f;
        public float Yaw => _yaw;
        public Vector3 Position => _position;
        public Vector3 Forward => transform.forward;

        public void Initialise()
        {
            var prefab = Resources.Load<GameObject>("Models/WhaleGreat");
            if (prefab == null)
            {
                Debug.LogWarning("[TheShift] Great whale model missing");
                return;
            }
            _model = Instantiate(prefab, transform).transform;
            _model.name = "Great whale model";
            ModelRig.Rebuild(_model, ModelRig.Whale);
            // Head along +Z whatever axis convention the model arrived in (the same fix as the climb's whale).
            Transform front = ModelRig.Find(_model, "Front");
            Transform flukes = ModelRig.Find(_model, "Flukes");
            if (front != null && flukes != null)
            {
                Vector3 axis = transform.InverseTransformDirection(front.position - flukes.position);
                axis.y = 0f;
                if (axis.sqrMagnitude > 0.01f)
                {
                    _model.localRotation = Quaternion.Inverse(Quaternion.LookRotation(axis.normalized, Vector3.up));
                }
            }
            // Put the voxel grid on whole numbers of the whale's space, so the walkable deck matches the blocks.
            Vector3 origin = Local("Mark_O");
            _model.localPosition += new Vector3(Mathf.Round(origin.x) - origin.x, Mathf.Round(origin.y) - origin.y, Mathf.Round(origin.z) - origin.z);
            // Centre the body on the root (in whole blocks) so turns swing the whole animal.
            origin = Local("Mark_O");
            Vector3 axisY = (Local("Mark_Y") - origin) / 10f;
            Vector3 centre = origin + axisY * 46f;
            _model.localPosition -= new Vector3(Mathf.Round(centre.x), 0f, Mathf.Round(centre.z));
            origin = Local("Mark_O");
            Vector3 axisX = (Local("Mark_X") - origin) / 10f;
            axisY = (Local("Mark_Y") - origin) / 10f;
            Vector3 axisZ = (Local("Mark_Z") - origin) / 10f;
            MountLocal = Local("Parasite_Mount");
            SeatLocal = Local("Rider_Seat");

            _bodyMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftCreature")) { name = "Great whale" };
            _bodyMaterial.SetFloat("_Emission", 2.6f);
            _bodyMaterial.SetFloat("_Pulse", 0.3f);
            _bodyMaterial.SetFloat("_CellSize", 1f);
            foreach (var r in _model.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = _bodyMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            BuildBlight();

            Deck = new WhaleDeck(transform, Resources.Load<TextAsset>("Models/WhaleDeck"), origin, axisX, axisY, axisZ);

            AddSegment("Body_Mid", 2f, 0.6f);
            AddSegment("Tail_A", 5f, 1.1f);
            AddSegment("Tail_B", 8f, 1.6f);
            AddSegment("Flukes", 13f, 2.2f);
            _finLeft = ModelRig.Find(_model, "Fin_L");
            _finRight = ModelRig.Find(_model, "Fin_R");

            _voice = gameObject.AddComponent<AudioSource>();
            _voice.spatialBlend = 0.35f;
            _voice.rolloffMode = AudioRolloffMode.Custom;
            _voice.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
            _voice.maxDistance = GameConfig.WhaleHearingDistance;
            _voice.dopplerLevel = 0f;
            _voice.spread = 120f;
            _voice.priority = 0;
        }

        private Vector3 Local(string name)
        {
            Transform t = ModelRig.Find(_model, name);
            return t != null ? transform.InverseTransformPoint(t.position) : Vector3.zero;
        }

        private void BuildBlight()
        {
            var prefab = Resources.Load<GameObject>("Models/WhaleBlight");
            if (prefab == null)
            {
                return;
            }
            _blight = Instantiate(prefab, transform).transform;
            _blight.name = "Blight";
            _blight.localPosition = _model.localPosition;
            _blight.localRotation = _model.localRotation;
            _blightMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftCreature")) { name = "Blight" };
            _blightMaterial.SetFloat("_Emission", 3.2f);
            _blightMaterial.SetFloat("_Pulse", 0.85f);
            _blightMaterial.SetFloat("_CellSize", 1f);
            _blightMaterial.SetColor("_EdgeColor", new Color(1f, 0.55f, 0.35f));
            _blightMaterial.SetColor("_Tint", new Color(1.35f, 1.25f, 1.3f));
            _blightMaterial.SetColor("_RimColor", new Color(0.35f, 0.16f, 0.22f));
            // Each blight part rides the whale part beneath it, so the crust bends with the tail.
            var parts = new List<Transform>();
            foreach (Transform child in _blight)
            {
                parts.Add(child);
            }
            foreach (Transform part in parts)
            {
                string bodyName = part.name.Replace("Blight_", "");
                int dot = bodyName.IndexOf('.');
                if (dot >= 0)
                {
                    bodyName = bodyName.Substring(0, dot);
                }
                Transform body = ModelRig.Find(_model, bodyName);
                if (body != null)
                {
                    part.SetParent(body, true);
                }
                var r = part.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = _blightMaterial;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
            }
        }

        private void AddSegment(string name, float amplitude, float phase)
        {
            Transform t = ModelRig.Find(_model, name);
            if (t != null)
            {
                _segments.Add((t, amplitude, phase));
            }
        }

        /// <summary>0 = fully corrupted, 1 = the blight has burnt away. It spreads out from the Tenant's roots.</summary>
        public float BlightDissolve
        {
            get => _blightDissolve;
            set
            {
                _blightDissolve = Mathf.Clamp01(value);
                if (_blightMaterial == null)
                {
                    return;
                }
                _blightMaterial.SetFloat("_Dissolve", _blightDissolve * 1.02f);
                _blightMaterial.SetVector("_DissolveOrigin", transform.TransformPoint(MountLocal));
                _blightMaterial.SetFloat("_DissolveRadius", 70f);
                if (_blight != null && _blightDissolve >= 1f)
                {
                    foreach (var r in GetComponentsInChildren<Renderer>())
                    {
                        if (r.sharedMaterial == _blightMaterial)
                        {
                            r.enabled = false;
                        }
                    }
                }
            }
        }

        /// <summary>Makes the cyan lights along the flanks swell (the freed whale) or dim (the corrupted one).</summary>
        public void SetGlow(float emission, float pulse)
        {
            if (_bodyMaterial != null)
            {
                _bodyMaterial.SetFloat("_Emission", emission);
                _bodyMaterial.SetFloat("_Pulse", pulse);
            }
        }

        // ---------------------------------------------------------------- flight

        /// <summary>Puts the whale somewhere at once (no motion carried over).</summary>
        public void Place(Vector3 position, float yaw)
        {
            _position = position;
            _yaw = yaw;
            _pitch = 0f;
            _bank = 0f;
            ApplyPose(0f);
            Deck?.ResetMotion();
        }

        /// <summary>Swims toward a point, turning and climbing at limited rates and banking into turns.</summary>
        public void Steer(Vector3 target, float dt, float turnRate = 9f, float climbRate = 5f)
        {
            Vector3 to = target - _position;
            float desired = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float turn = Mathf.Clamp(Mathf.DeltaAngle(_yaw, desired), -turnRate * dt, turnRate * dt);
            FlyFree(dt, dt > 0f ? turn / dt : 0f, Mathf.Clamp(to.y * 0.35f, -climbRate, climbRate));
        }

        /// <summary>Flies on with a turn rate (degrees per second) and a climb rate (metres per second).</summary>
        public void FlyFree(float dt, float turnRate, float climb)
        {
            _yaw += turnRate * dt;
            _bank = Mathf.Lerp(_bank, Mathf.Clamp(-turnRate * 1.7f, -24f, 24f), 1f - Mathf.Exp(-1.2f * dt));
            float targetPitch = Mathf.Atan2(climb, Mathf.Max(Speed, 1f)) * Mathf.Rad2Deg;
            _pitch = Mathf.Lerp(_pitch, targetPitch, 1f - Mathf.Exp(-1.5f * dt));
            _position += Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward * (Speed * dt) + Vector3.up * (climb * dt);
            ApplyPose(dt);
        }

        /// <summary>Holds near a point facing a heading, drifting gently (waiting beside the summit).</summary>
        public void Hover(Vector3 position, float yaw, float dt)
        {
            _position = Vector3.Lerp(_position, position, 1f - Mathf.Exp(-1.2f * dt));
            _yaw = Mathf.LerpAngle(_yaw, yaw, 1f - Mathf.Exp(-1.2f * dt));
            _bank = Mathf.Lerp(_bank, 0f, 1f - Mathf.Exp(-1f * dt));
            _pitch = Mathf.Lerp(_pitch, 0f, 1f - Mathf.Exp(-1f * dt));
            ApplyPose(dt);
        }

        private void ApplyPose(float dt)
        {
            float t = Time.time;
            Vector3 bob = Vector3.up * (Mathf.Sin(t * 0.35f) * 0.35f);
            Quaternion rotation = Quaternion.Euler(0f, _yaw, 0f) * Quaternion.Euler(-(_pitch + ManeuverPitch), 0f, 0f) * Quaternion.Euler(0f, 0f, -(_bank + ManeuverRoll));
            transform.SetPositionAndRotation(_position + bob, rotation);
        }

        // ---------------------------------------------------------------- per frame

        private void Update()
        {
            if (_model == null)
            {
                return;
            }
            Deck?.Tick(Time.deltaTime);
            float t = Time.time;
            const float omega = 0.7f;
            foreach (var (part, amplitude, phase) in _segments)
            {
                part.localRotation = Quaternion.Euler(Mathf.Sin(t * omega - phase) * amplitude * Undulation, 0f, 0f);
            }
            float fin = Mathf.Sin(t * omega * 0.8f) * 12f * Mathf.Max(0.3f, Undulation);
            if (_finLeft != null)
            {
                _finLeft.localRotation = Quaternion.Euler(0f, 0f, fin + 5f);
            }
            if (_finRight != null)
            {
                _finRight.localRotation = Quaternion.Euler(0f, 0f, -fin - 5f);
            }
        }

        /// <summary>The whale sings (its song, from the climb) or groans when the Tenant wrenches it.</summary>
        public void Call(SoundId id, float volume, float pitch)
        {
            if (_voice == null)
            {
                return;
            }
            _voice.clip = SoundBank.Get(id);
            _voice.pitch = pitch;
            _voice.volume = volume;
            _voice.Play();
        }
    }
}
