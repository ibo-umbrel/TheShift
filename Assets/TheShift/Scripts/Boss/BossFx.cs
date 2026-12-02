using TheShift.Player;
using UnityEngine;

namespace TheShift.Boss
{
    /// <summary>
    /// Game feel for the fight: bursts of voxel chips and glowing motes, screen shake, a short hitstop on heavy
    /// blows, and the warnings painted on the whale's back (rings and aim lines) before an attack lands.
    /// </summary>
    public sealed class BossFx : MonoBehaviour
    {
        public static readonly Color Rose = new Color(1f, 0.3f, 0.56f);
        public static readonly Color Amber = new Color(1f, 0.72f, 0.3f);
        public static readonly Color Chitin = new Color(0.22f, 0.11f, 0.18f);
        public static readonly Color Bone = new Color(0.9f, 0.86f, 0.74f);
        public static readonly Color Cyan = new Color(0.45f, 0.95f, 1f);

        private ParticleSystem _chips;
        private ParticleSystem _motes;
        private ParticleSystem _wind;
        private PlayerController _player;
        private float _hitstopUntil;
        private float _scaleBeforeHitstop = 1f;
        private bool _inHitstop;
        private Mesh _quad;
        private Mesh _beamMesh;

        public void Initialise(PlayerController player)
        {
            _player = player;
            _chips = ParticleFactory.Create("Boss chips", transform, ParticleFactory.SquareMaterial, 600);
            var main = _chips.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.gravityModifier = 1.6f;
            var renderer = _chips.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            _chips.Play();

            _motes = ParticleFactory.Create("Boss motes", transform, ParticleFactory.AdditiveMaterial, 500);
            main = _motes.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.gravityModifier = -0.15f;
            var size = _motes.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            _motes.Play();

            // Streaks of air rushing past during a dive, around the camera.
            _wind = ParticleFactory.Create("Dive wind", player.CameraRig, ParticleFactory.AdditiveMaterial, 200);
            _wind.transform.localPosition = new Vector3(0f, 0f, 8f);
            main = _wind.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = new Color(1f, 0.92f, 0.95f, 0.4f);
            var shape = _wind.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 5f;
            var velocity = _wind.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.z = new ParticleSystem.MinMaxCurve(-40f, -55f);
            var windRenderer = _wind.GetComponent<ParticleSystemRenderer>();
            windRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            windRenderer.velocityScale = 0.06f;
            windRenderer.lengthScale = 2f;
            _wind.Play();
            SetWind(0f);

            _quad = BuildQuad();
            _beamMesh = BuildBeamMesh();
        }

        /// <summary>Chips of shell or flesh flying from a hit.</summary>
        public void Chips(Vector3 position, Color color, int count, float speed, float size = 0.16f)
        {
            var emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                emit.position = position + Random.insideUnitSphere * 0.3f;
                emit.velocity = Random.onUnitSphere * speed * Random.Range(0.4f, 1f) + Vector3.up * speed * 0.5f;
                emit.startSize = size * Random.Range(0.6f, 1.3f);
                emit.startColor = Color.Lerp(color, color * 0.6f, Random.value);
                emit.startLifetime = Random.Range(0.5f, 1.1f);
                _chips.Emit(emit, 1);
            }
        }

        /// <summary>Glowing motes (eye bursts, the beam, the blight burning off).</summary>
        public void Motes(Vector3 position, Color color, int count, float speed, float size = 0.25f, float spread = 0.3f)
        {
            var emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                emit.position = position + Random.insideUnitSphere * spread;
                emit.velocity = Random.onUnitSphere * speed * Random.Range(0.3f, 1f);
                emit.startSize = size * Random.Range(0.6f, 1.4f);
                emit.startColor = color;
                emit.startLifetime = Random.Range(0.6f, 1.4f);
                _motes.Emit(emit, 1);
            }
        }

        public void SetWind(float amount)
        {
            var emission = _wind.emission;
            emission.rateOverTime = 160f * amount;
        }

        public void Shake(float amount)
        {
            if (_player != null)
            {
                _player.ShakeAmount = Mathf.Max(_player.ShakeAmount, amount);
            }
        }

        /// <summary>Freezes the world for a moment so a heavy blow lands with weight.</summary>
        public void Hitstop(float seconds)
        {
            if (!_inHitstop)
            {
                if (Time.timeScale <= 0f)
                {
                    return;
                }
                _scaleBeforeHitstop = Time.timeScale;
                _inHitstop = true;
                Time.timeScale = _scaleBeforeHitstop * 0.05f;
            }
            _hitstopUntil = Mathf.Max(_hitstopUntil, Time.unscaledTime + seconds);
        }

        /// <summary>Ends any hitstop at once (pausing, cutscenes).</summary>
        public void CancelHitstop()
        {
            if (_inHitstop)
            {
                _inHitstop = false;
                Time.timeScale = _scaleBeforeHitstop;
            }
        }

        private void Update()
        {
            if (_inHitstop && Time.unscaledTime >= _hitstopUntil)
            {
                CancelHitstop();
            }
        }

        // ---------------------------------------------------------------- warnings

        public Telegraph Ring(Transform frame, Vector3 local, float radius, Color color)
        {
            var t = new Telegraph(frame, _quad, 0, color);
            t.Place(local, Vector3.forward, radius * 2f, radius * 2f);
            return t;
        }

        public Telegraph Line(Transform frame, Color color)
        {
            return new Telegraph(frame, _quad, 1, color);
        }

        /// <summary>A beam made of two crossed strips along +Z, one unit long.</summary>
        public Telegraph Beam(Transform parent, Color color)
        {
            var t = new Telegraph(parent, _beamMesh, 1, color);
            t.SetActive(false);
            return t;
        }

        private static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "Telegraph quad" };
            mesh.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildBeamMesh()
        {
            var mesh = new Mesh { name = "Beam" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 0f, 1f), new Vector3(-0.5f, 0f, 1f),
                new Vector3(0f, -0.5f, 0f), new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.5f, 1f), new Vector3(0f, -0.5f, 1f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>One warning decal (or beam) on the whale.</summary>
    public sealed class Telegraph
    {
        private readonly GameObject _go;
        private readonly Material _material;

        public Telegraph(Transform parent, Mesh mesh, int mode, Color color)
        {
            _go = new GameObject("Telegraph");
            _go.transform.SetParent(parent, false);
            _go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = _go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _material = new Material(Resources.Load<Shader>("Shaders/ShiftTelegraph")) { name = "Telegraph" };
            _material.SetColor("_Color", color);
            _material.SetFloat("_Mode", mode);
            renderer.sharedMaterial = _material;
        }

        public Transform Transform => _go.transform;

        public float Progress
        {
            set => _material.SetFloat("_Progress", Mathf.Clamp01(value));
        }

        public float Alpha
        {
            set => _material.SetFloat("_Alpha", Mathf.Clamp01(value));
        }

        public void SetActive(bool on)
        {
            _go.SetActive(on);
        }

        /// <summary>Lays the decal flat at a local point, its length along a direction.</summary>
        public void Place(Vector3 local, Vector3 direction, float width, float length)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-4f)
            {
                direction = Vector3.forward;
            }
            _go.transform.localPosition = local;
            _go.transform.localRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            _go.transform.localScale = new Vector3(width, 1f, length);
        }

        /// <summary>Stretches a beam from one world point to another.</summary>
        public void Span(Vector3 from, Vector3 to, float width)
        {
            Vector3 d = to - from;
            if (d.sqrMagnitude < 1e-4f)
            {
                return;
            }
            _go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(d.normalized));
            Vector3 parentScale = _go.transform.parent != null ? _go.transform.parent.lossyScale : Vector3.one;
            _go.transform.localScale = new Vector3(width / parentScale.x, width / parentScale.y, d.magnitude / parentScale.z);
        }

        public void Destroy()
        {
            Object.Destroy(_material);
            Object.Destroy(_go);
        }
    }
}
