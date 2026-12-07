using UnityEngine;

namespace TheShift.Environment
{
    /// <summary>The column of warm light rising from the summit. Visible from everywhere, it is the goal.</summary>
    public sealed class Beacon : MonoBehaviour
    {
        public Vector3 Position { get; private set; }
        private ParticleSystem _motes;
        private Material _core;
        private float _flare;

        public void Initialise(Vector3 position)
        {
            Position = position;
            transform.position = position;
            var shader = Resources.Load<Shader>("Shaders/ShiftBeam");

            _core = new Material(shader) { name = "Beacon core" };
            _core.SetColor("_Color", new Color(1f, 0.82f, 0.5f));
            _core.SetFloat("_Intensity", 2.2f);
            AddCylinder("Core", 0.9f, 420f, _core);

            var halo = new Material(shader) { name = "Beacon halo" };
            halo.SetColor("_Color", new Color(1f, 0.6f, 0.35f));
            halo.SetFloat("_Intensity", 0.45f);
            AddCylinder("Halo", 2.6f, 300f, halo);

            _motes = ParticleFactory.Create("Motes", transform, ParticleFactory.AdditiveMaterial, 200);
            var main = _motes.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = new Color(1f, 0.78f, 0.45f, 0.9f);
            main.startSpeed = 0f;
            var shape = _motes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 3.5f;
            shape.rotation = new Vector3(-90f, 0, 0);
            var velocity = _motes.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var emission = _motes.emission;
            emission.rateOverTime = 26f;
            var col = _motes.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            _motes.Play();
        }

        private void AddCylinder(string name, float radius, float height, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Cylinder(radius, height, 24);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Moves the column to the next level's summit, at its normal strength.</summary>
        public void MoveTo(Vector3 position)
        {
            Position = position;
            transform.position = position;
            _flare = 0f;
            _core.SetFloat("_Intensity", 2.2f);
            var emission = _motes.emission;
            emission.rateOverTime = 26f;
            _motes.Clear();
        }

        /// <summary>Called when the player reaches the summit: the light surges.</summary>
        public void Flare()
        {
            _flare = 1f;
            var emission = _motes.emission;
            emission.rateOverTime = 90f;
        }

        private void Update()
        {
            if (_flare > 0f)
            {
                _flare = Mathf.Max(0.35f, _flare - Time.deltaTime * 0.15f);
                _core.SetFloat("_Intensity", 2.2f + _flare * 4f);
            }
        }
    }
}
