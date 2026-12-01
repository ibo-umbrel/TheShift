using System.Collections.Generic;
using TheShift.Audio;
using UnityEngine;

namespace TheShift.Environment
{
    /// <summary>
    /// The sky whale: an enormous, harmless creature carrying a small garden on its back. It rises out of the
    /// cloud sea, swims slowly between the islands and dives again, calling as it goes.
    /// </summary>
    public sealed class WhaleController : MonoBehaviour
    {
        private const float Speed = 7.2f;
        private const float Scale = 1.0f;

        // Rises from the clouds south-west of the meadow, swims high over the climb and dives again far to the west.
        // WorldCheck (editor) verifies these keep well clear of every island.
        private static readonly Vector3[] LoopPoints =
        {
            new Vector3(10, -80, 15),
            new Vector3(12, 12, 22),
            new Vector3(24, 70, 72),
            new Vector3(60, 122, 105),
            new Vector3(130, 168, 88),
            new Vector3(192, 145, 78),
            new Vector3(226, 118, 150),
            new Vector3(204, 150, 232),
            new Vector3(120, 188, 240),
            new Vector3(52, 140, 232),
            new Vector3(-40, 62, 240),
            new Vector3(-36, -80, 60)
        };

        // Crosses the title view above the lettering, threading between the falls and the hollow.
        private static readonly Vector3[] TitlePoints =
        {
            new Vector3(-40, 116, 205),
            new Vector3(18, 116, 158),
            new Vector3(86, 113, 96),
            new Vector3(160, 108, 50),
            new Vector3(230, 100, 0),
            new Vector3(320, 80, 200),
            new Vector3(0, 70, 330)
        };

        private Transform _model;
        private readonly List<(Transform part, float amplitude, float phase)> _segments = new List<(Transform, float, float)>();
        private Transform _finLeft;
        private Transform _finRight;
        private AudioSource _voice;
        private float _distance;
        private float _nextCall;
        private Vector3[] _path;
        private float[] _cumulative;
        private float _length;
        private Quaternion _bank = Quaternion.identity;

        public Vector3 Position => transform.position;

        public void Initialise()
        {
            var prefab = Resources.Load<GameObject>("Models/Whale");
            if (prefab == null)
            {
                Debug.LogWarning("Whale model missing");
                return;
            }
            _model = Instantiate(prefab, transform).transform;
            _model.name = "Whale model";
            ModelRig.Rebuild(_model, ModelRig.Whale);
            _model.localScale = Vector3.one * Scale;
            // Point the head along +Z whatever axis convention the exported model arrived in.
            var front = Find(_model, "Front");
            var flukes = Find(_model, "Flukes");
            if (front != null && flukes != null)
            {
                Vector3 axis = front.position - flukes.position;
                axis.y = 0f;
                if (axis.sqrMagnitude > 0.01f)
                {
                    _model.localRotation = Quaternion.Inverse(Quaternion.LookRotation(axis.normalized, Vector3.up));
                }
            }
            // Pivot about the middle of the body so turns swing the whole animal, not just its tail.
            var bounds = new Bounds(_model.position, Vector3.zero);
            foreach (var r in _model.GetComponentsInChildren<Renderer>())
            {
                bounds.Encapsulate(r.bounds);
            }
            _model.position += transform.position - new Vector3(bounds.center.x, transform.position.y, bounds.center.z);
            var material = new Material(Resources.Load<Shader>("Shaders/ShiftVertexLit")) { name = "Whale" };
            foreach (var r in _model.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            AddSegment("Body_Mid", 3f, 0.6f);
            AddSegment("Tail_A", 6f, 1.1f);
            AddSegment("Tail_B", 9f, 1.6f);
            AddSegment("Flukes", 14f, 2.2f);
            _finLeft = Find(_model, "Fin_L");
            _finRight = Find(_model, "Fin_R");

            // Mostly non-positional so the song carries across the whole sky; the 3D share only gives it a direction.
            // Distance is handled in UpdateVoice with a gentle curve, so Unity's own rolloff is kept flat.
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.spatialBlend = 0.45f;
            _voice.rolloffMode = AudioRolloffMode.Custom;
            _voice.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
            _voice.minDistance = 1f;
            _voice.maxDistance = GameConfig.WhaleHearingDistance;
            _voice.dopplerLevel = 0f;
            _voice.spread = 120f;
            _voice.priority = 0;
            _voice.volume = 1f;
            UseTitlePath();
        }

        private void AddSegment(string name, float amplitude, float phase)
        {
            var t = Find(_model, name);
            if (t != null)
            {
                _segments.Add((t, amplitude, phase));
            }
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>())
            {
                if (t.name == name || t.name.StartsWith(name + "."))
                {
                    return t;
                }
            }
            return null;
        }

        public void UseTitlePath()
        {
            SetPath(TitlePoints);
            _distance = _cumulative[24] - 30f;
            _nextCall = Time.time + 4f;
        }

        /// <summary>Starts the main loop below the clouds so the whale rises into view early in the climb.</summary>
        public void UseGamePath()
        {
            SetPath(LoopPoints);
            _distance = _cumulative[0] + 10f;
            _nextCall = Time.time + 12f;
        }

        /// <summary>How far along its loop the whale is, so guests on a LAN game see it in the same place.</summary>
        public float PathDistance
        {
            get => _distance;
            set => _distance = value;
        }

        /// <summary>Moves the whale to a point of its loop (used for screenshots).</summary>
        public void DebugJumpTo(int loopPoint)
        {
            SetPath(LoopPoints);
            _distance = _cumulative[Mathf.Clamp(loopPoint, 0, LoopPoints.Length - 1) * 24];
        }

        /// <summary>Points along the loop (or title path), for clearance checks.</summary>
        public static List<Vector3> SamplePath(bool title, int samplesPerSpan)
        {
            Vector3[] points = title ? TitlePoints : LoopPoints;
            var list = new List<Vector3>();
            int n = points.Length;
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < samplesPerSpan; k++)
                {
                    list.Add(CatmullRom(points[(i - 1 + n) % n], points[i], points[(i + 1) % n], points[(i + 2) % n], (float)k / samplesPerSpan));
                }
            }
            return list;
        }

        private void SetPath(Vector3[] points)
        {
            const int samplesPerSpan = 24;
            var list = new List<Vector3>();
            int n = points.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = points[(i - 1 + n) % n];
                Vector3 p1 = points[i];
                Vector3 p2 = points[(i + 1) % n];
                Vector3 p3 = points[(i + 2) % n];
                for (int s = 0; s < samplesPerSpan; s++)
                {
                    list.Add(CatmullRom(p0, p1, p2, p3, (float)s / samplesPerSpan));
                }
            }
            _path = list.ToArray();
            _cumulative = new float[_path.Length + 1];
            for (int i = 0; i < _path.Length; i++)
            {
                _cumulative[i + 1] = _cumulative[i] + Vector3.Distance(_path[i], _path[(i + 1) % _path.Length]);
            }
            _length = _cumulative[_path.Length];
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private Vector3 Sample(float distance)
        {
            distance = Mathf.Repeat(distance, _length);
            int lo = 0;
            int hi = _path.Length;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (_cumulative[mid] <= distance)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }
            float seg = _cumulative[lo + 1] - _cumulative[lo];
            float f = seg > 0f ? (distance - _cumulative[lo]) / seg : 0f;
            return Vector3.Lerp(_path[lo], _path[(lo + 1) % _path.Length], f);
        }

        private void Update()
        {
            if (_model == null || _path == null)
            {
                return;
            }
            float dt = Time.deltaTime;
            _distance += Speed * dt;
            Vector3 p = Sample(_distance);
            Vector3 ahead = Sample(_distance + 6f);
            Vector3 further = Sample(_distance + 18f);
            Vector3 forward = (ahead - p).normalized;
            Vector3 nextForward = (further - ahead).normalized;

            // Bank into turns like a big animal leaning on the air.
            float turn = Vector3.SignedAngle(new Vector3(forward.x, 0, forward.z), new Vector3(nextForward.x, 0, nextForward.z), Vector3.up);
            Quaternion targetBank = Quaternion.Euler(0, 0, Mathf.Clamp(-turn * 1.4f, -18f, 18f));
            _bank = Quaternion.Slerp(_bank, targetBank, 1f - Mathf.Exp(-0.8f * dt));

            float t = Time.time;
            Vector3 bob = Vector3.up * Mathf.Sin(t * 0.35f) * 1.2f;
            transform.position = p + bob;
            transform.rotation = Quaternion.LookRotation(forward, Vector3.up) * _bank;

            // Slow vertical undulation travels from the body to the flukes.
            const float omega = 0.75f;
            foreach (var (part, amplitude, phase) in _segments)
            {
                part.localRotation = Quaternion.Euler(Mathf.Sin(t * omega - phase) * amplitude, 0, 0);
            }
            float fin = Mathf.Sin(t * omega * 0.8f) * 14f;
            if (_finLeft != null)
            {
                _finLeft.localRotation = Quaternion.Euler(0, 0, fin + 6f);
            }
            if (_finRight != null)
            {
                _finRight.localRotation = Quaternion.Euler(0, 0, -fin - 6f);
            }

            UpdateVoice();
        }

        private void UpdateVoice()
        {
            var listener = Camera.main != null ? Camera.main.transform.position : transform.position;
            float distance = Vector3.Distance(listener, transform.position);
            float closeness = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(60f, GameConfig.WhaleHearingDistance, distance));
            _voice.volume = Mathf.Lerp(GameConfig.WhaleFarVolume, 1f, closeness);

            if (Time.time > _nextCall && transform.position.y > GameConfig.CloudSeaHeight - 10f)
            {
                _voice.clip = SoundBank.Get(SoundId.WhaleCall);
                _voice.pitch = Random.Range(0.94f, 1.04f);
                _voice.Play();
                AudioManager.Instance?.Duck(_voice.clip.length * 0.7f);
                _nextCall = Time.time + Random.Range(20f, 32f);
            }
        }
    }
}
