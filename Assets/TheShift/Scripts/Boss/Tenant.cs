using System.Collections.Generic;
using UnityEngine;

namespace TheShift.Boss
{
    /// <summary>
    /// Hollowmere, the Tenant: the parasite rooted in the whale's back. This class poses its body (rising out of the
    /// crust, turning to watch the player, talking, charging its great eye, sagging when spent, withering when it
    /// dies), its nine eyes and its four tentacles. The fight logic in BossEncounter decides what it does.
    /// </summary>
    public sealed class Tenant : MonoBehaviour
    {
        public const string DisplayName = "Hollowmere, the Tenant";
        private const float Scale = 1.3f;

        public enum Pose
        {
            Idle,
            Roar,
            Glare,
            Braced,
            Exhausted,
            Dying
        }

        private Transform _pivot;
        private Transform _model;
        private Transform _trunk;
        private Transform _head;
        private Transform _jaw;
        private Transform _eyeCentre;
        private readonly List<Transform> _eyes = new List<Transform>();
        private readonly List<bool> _eyeAlive = new List<bool>();
        private readonly Dictionary<Transform, Renderer[]> _partRenderers = new Dictionary<Transform, Renderer[]>();
        private readonly Dictionary<Renderer, float> _flash = new Dictionary<Renderer, float>();
        private MaterialPropertyBlock _block;
        private Material _material;
        private Vector3 _faceLocal;
        private Vector3 _upLocal;
        private Quaternion _trunkRest;
        private Quaternion _headRest;
        private Quaternion _jawRest;
        private float _yaw;
        private float _headDown;
        private float _jawOpen;
        private float _talk;
        private float _blink;
        private float _nextBlink;
        private float _flinch;
        private float _charge;
        private float _dying;
        private float _risenHeight;
        private float _sag;
        private Vector3 _lookTarget;

        public TentacleArm[] Arms { get; } = new TentacleArm[4];
        public Pose CurrentPose { get; set; } = Pose.Idle;
        /// <summary>0 = buried in the crust, 1 = fully risen.</summary>
        public float Emerge { get; set; } = 1f;
        public float Charge { get => _charge; set => _charge = Mathf.Clamp01(value); }
        /// <summary>How far it sinks back into the crust, in metres (it lays its head on the deck when spent).</summary>
        public float Sag { get; set; }
        public bool CentreEyeAlive { get; private set; } = true;
        public Material Material => _material;
        public Transform Pivot => _pivot;

        public void Initialise(Transform whale, Vector3 mountLocal)
        {
            _block = new MaterialPropertyBlock();
            _material = new Material(Resources.Load<Shader>("Shaders/ShiftCreature")) { name = "Tenant" };
            _material.SetFloat("_Emission", 3.4f);
            _material.SetFloat("_Pulse", 0.6f);
            _material.SetFloat("_CellSize", 0.35f);
            _material.SetColor("_EdgeColor", new Color(1f, 0.4f, 0.6f));
            // Its chitin is near black: a lifted tint and a rose rim keep its shape readable in any light.
            _material.SetColor("_Tint", new Color(1.5f, 1.35f, 1.4f));
            _material.SetColor("_RimColor", new Color(0.55f, 0.22f, 0.3f));

            _pivot = new GameObject("Tenant pivot").transform;
            _pivot.SetParent(whale, false);
            _pivot.localPosition = mountLocal;
            transform.SetParent(_pivot, false);

            var prefab = Resources.Load<GameObject>("Models/Parasite");
            if (prefab == null)
            {
                Debug.LogWarning("[TheShift] Parasite model missing");
                return;
            }
            _model = Instantiate(prefab, transform).transform;
            _model.name = "Tenant model";
            _model.localScale = Vector3.one * Scale;
            ModelRig.Rebuild(_model, ModelRig.Parasite);
            _trunk = ModelRig.Find(_model, "Trunk");
            _head = ModelRig.Find(_model, "Head");
            _jaw = ModelRig.Find(_model, "Jaw");
            _eyeCentre = ModelRig.Find(_model, "Eye_C");
            for (int i = 0; i < 8; i++)
            {
                Transform e = ModelRig.Find(_model, "Eye_" + i);
                if (e != null)
                {
                    _eyes.Add(e);
                    _eyeAlive.Add(true);
                }
            }
            // Face the pivot's +Z: the face looks from the head toward the great eye.
            Vector3 face = _eyeCentre.position - _head.position;
            face.y = 0f;
            if (face.sqrMagnitude > 1e-4f)
            {
                Vector3 faceInModel = _model.InverseTransformDirection(face.normalized);
                _model.localRotation = Quaternion.Inverse(Quaternion.LookRotation(faceInModel, Vector3.up));
            }
            _faceLocal = _model.InverseTransformDirection(_pivot.forward);
            _upLocal = _model.InverseTransformDirection(_pivot.up);
            _trunkRest = _trunk.localRotation;
            _headRest = _head.localRotation;
            _jawRest = _jaw.localRotation;

            foreach (var r in _model.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = _material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            foreach (Transform part in new[] { _trunk, _head, _jaw, _eyeCentre })
            {
                _partRenderers[part] = part.GetComponents<Renderer>();
            }

            var tentaclePrefab = Resources.Load<GameObject>("Models/Tentacle");
            for (int i = 0; i < Arms.Length; i++)
            {
                Transform socket = ModelRig.Find(_model, "Socket_" + i);
                if (tentaclePrefab == null || socket == null)
                {
                    continue;
                }
                var arm = Instantiate(tentaclePrefab, socket).transform;
                arm.name = "Tentacle " + i;
                arm.localScale = Vector3.one;
                arm.localPosition = Vector3.zero;
                Arms[i] = new TentacleArm(arm, _material);
                // Point the arm's rest direction outward from the trunk.
                Vector3 seg = ModelRig.Find(arm, "Seg_1").position - ModelRig.Find(arm, "Seg_0").position;
                Vector3 outward = socket.position - _trunk.position;
                outward.y = 0f;
                arm.rotation = Quaternion.FromToRotation(seg.normalized, (outward.normalized + Vector3.up * 0.6f).normalized) * arm.rotation;
                Arms[i].Target = Arms[i].Tip;
            }
            _risenHeight = 0f;
            _nextBlink = Time.time + 2f;
        }

        public Vector3 HeadPosition => _head != null ? _head.position : transform.position;
        public Vector3 CentreEyePosition => _eyeCentre != null ? _eyeCentre.position : transform.position;
        public Vector3 Forward => _trunk != null ? _trunk.TransformDirection(_faceLocal) : transform.forward;

        /// <summary>Where it looks: its head and eyes turn toward this point.</summary>
        public void LookAt(Vector3 world)
        {
            _lookTarget = world;
        }

        /// <summary>How open its mouth is while it speaks (0 to 1), set each frame by the speech system.</summary>
        public void Talk(float amount)
        {
            _talk = amount;
        }

        public void Flinch()
        {
            _flinch = 1f;
        }

        /// <summary>A white flash over a part that was hit.</summary>
        public void FlashPart(Transform part)
        {
            Renderer[] renderers;
            if (!_partRenderers.TryGetValue(part, out renderers))
            {
                renderers = part.GetComponentsInChildren<Renderer>();
                _partRenderers[part] = renderers;
            }
            foreach (var r in renderers)
            {
                _flash[r] = 1f;
            }
        }

        public void FlashArm(TentacleArm arm)
        {
            foreach (var r in arm.Renderers)
            {
                _flash[r] = 1f;
            }
        }

        public int SmallEyesAlive
        {
            get
            {
                int n = 0;
                foreach (bool a in _eyeAlive)
                {
                    n += a ? 1 : 0;
                }
                return n;
            }
        }

        /// <summary>Bursts one of the small face eyes (the death sequence pops them one by one).</summary>
        public Vector3 PopSmallEye()
        {
            for (int i = 0; i < _eyes.Count; i++)
            {
                if (_eyeAlive[i])
                {
                    _eyeAlive[i] = false;
                    var r = _eyes[i].GetComponent<Renderer>();
                    if (r != null)
                    {
                        r.enabled = false;
                    }
                    return _eyes[i].position;
                }
            }
            return CentreEyePosition;
        }

        public void PopCentreEye()
        {
            CentreEyeAlive = false;
            var r = _eyeCentre != null ? _eyeCentre.GetComponent<Renderer>() : null;
            if (r != null)
            {
                r.enabled = false;
            }
        }

        public Transform CentreEye => _eyeCentre;

        /// <summary>Withers away: 0 alive, 1 gone (dissolves from the crown down into the whale).</summary>
        public float Dying
        {
            get => _dying;
            set
            {
                _dying = Mathf.Clamp01(value);
                _material.SetFloat("_Dissolve", Mathf.Clamp01((_dying - 0.25f) / 0.75f) * 1.02f);
                _material.SetVector("_DissolveOrigin", HeadPosition + Vector3.up * 8f);
                _material.SetFloat("_DissolveRadius", 30f);
            }
        }

        private void Update()
        {
            if (_model == null)
            {
                return;
            }
            float dt = Time.deltaTime;
            float t = Time.time;

            // Rising out of the crust.
            _risenHeight = Mathf.Lerp(-9f, 0f, Mathf.SmoothStep(0f, 1f, Emerge));
            _sag = Mathf.Lerp(_sag, Sag, 1f - Mathf.Exp(-2.5f * dt));
            transform.localPosition = new Vector3(0f, _risenHeight - _dying * 3f - _sag, 0f);

            // Turn the trunk toward what it watches.
            Vector3 toTarget = _pivot.InverseTransformDirection(_lookTarget - _pivot.position);
            float wantYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            float turnSpeed = CurrentPose == Pose.Glare ? 26f : 55f;
            _yaw = Mathf.MoveTowardsAngle(_yaw, wantYaw, turnSpeed * dt);
            transform.localRotation = Quaternion.Euler(0f, _yaw, 0f);

            // Breathing sway, flinch and poses on the trunk and head.
            _flinch = Mathf.MoveTowards(_flinch, 0f, dt * 2.5f);
            float headDownTarget = CurrentPose == Pose.Exhausted ? 1f : (CurrentPose == Pose.Dying ? 0.6f : 0f);
            _headDown = Mathf.MoveTowards(_headDown, headDownTarget, dt * (headDownTarget > _headDown ? 1.1f : 0.8f));
            float sway = Mathf.Sin(t * 0.9f) * 2.5f;
            float roar = CurrentPose == Pose.Roar ? 1f : 0f;
            Vector3 side = Vector3.Cross(_upLocal, _faceLocal);
            Quaternion trunkBend = Quaternion.AngleAxis(sway + _flinch * -14f + _headDown * 38f - roar * 10f, side)
                                   * Quaternion.AngleAxis(Mathf.Sin(t * 0.6f) * 3f, _faceLocal);
            _trunk.localRotation = trunkBend * _trunkRest;
            float headPitch = _headDown * 30f + _flinch * -18f - roar * 22f + (CurrentPose == Pose.Glare ? 12f : 0f);
            if (_lookTarget != Vector3.zero && CurrentPose != Pose.Exhausted && CurrentPose != Pose.Dying)
            {
                Vector3 toLook = _head.position - _lookTarget;
                float horizontal = new Vector2(toLook.x, toLook.z).magnitude;
                headPitch += Mathf.Clamp(Mathf.Atan2(toLook.y, horizontal) * Mathf.Rad2Deg, -20f, 30f);
            }
            _head.localRotation = Quaternion.AngleAxis(headPitch, side) * Quaternion.AngleAxis(Mathf.Sin(t * 1.3f) * 4f * (1f - _headDown), _faceLocal) * _headRest;

            // The jaw: slack while talking, wide for a roar, hanging when spent.
            float jawTarget = Mathf.Max(_talk * 18f, roar * 34f, _headDown * 20f, CurrentPose == Pose.Dying ? 30f : 0f);
            _jawOpen = Mathf.Lerp(_jawOpen, jawTarget, 1f - Mathf.Exp(-14f * dt));
            _jaw.localRotation = Quaternion.AngleAxis(_jawOpen, side) * _jawRest;

            UpdateEyes(dt, t);
            UpdateFlashes(dt);
        }

        private void UpdateEyes(float dt, float t)
        {
            if (Time.time > _nextBlink)
            {
                _blink = 1f;
                _nextBlink = Time.time + Random.Range(2.2f, 5.5f);
            }
            _blink = Mathf.MoveTowards(_blink, 0f, dt * 7f);
            float squash = 1f - Mathf.Sin(_blink * Mathf.PI) * 0.85f;
            for (int i = 0; i < _eyes.Count; i++)
            {
                if (!_eyeAlive[i])
                {
                    continue;
                }
                Transform e = _eyes[i];
                AimEye(e, 40f);
                // Each small eye blinks a little out of step with the others.
                float own = 1f - Mathf.Sin(Mathf.Clamp01(_blink * 1.4f - i * 0.05f) * Mathf.PI) * 0.85f;
                e.localScale = new Vector3(1f, own, 1f);
            }
            if (_eyeCentre != null && CentreEyeAlive)
            {
                AimEye(_eyeCentre, 25f);
                float swell = 1f + _charge * 0.18f + Mathf.Sin(t * 30f) * _charge * 0.04f;
                _eyeCentre.localScale = new Vector3(swell, squash * swell, swell);
            }
            _material.SetFloat("_Emission", 3.4f + _charge * 5f);
        }

        private void AimEye(Transform eye, float maxAngle)
        {
            if (_lookTarget == Vector3.zero)
            {
                return;
            }
            Vector3 dir = eye.parent.InverseTransformDirection((_lookTarget - eye.position).normalized);
            Quaternion want = Quaternion.FromToRotation(_faceLocal, dir);
            eye.localRotation = Quaternion.Slerp(eye.localRotation, Quaternion.RotateTowards(Quaternion.identity, want, maxAngle), 1f - Mathf.Exp(-10f * Time.deltaTime));
        }

        private readonly List<Renderer> _flashDone = new List<Renderer>();

        private void UpdateFlashes(float dt)
        {
            if (_flash.Count == 0)
            {
                return;
            }
            _flashDone.Clear();
            var keys = new List<Renderer>(_flash.Keys);
            foreach (var r in keys)
            {
                float v = Mathf.MoveTowards(_flash[r], 0f, dt * 6f);
                _flash[r] = v;
                if (r == null)
                {
                    _flashDone.Add(r);
                    continue;
                }
                if (v <= 0f)
                {
                    r.SetPropertyBlock(null);
                    _flashDone.Add(r);
                    continue;
                }
                r.GetPropertyBlock(_block);
                _block.SetFloat("_Flash", v);
                r.SetPropertyBlock(_block);
            }
            foreach (var r in _flashDone)
            {
                _flash.Remove(r);
            }
        }
    }
}
