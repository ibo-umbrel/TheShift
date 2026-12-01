using UnityEngine;

namespace TheShift.Environment
{
    /// <summary>Drifting motes around the player: golden dust in the sunset, fireflies after dark.</summary>
    public sealed class AmbientParticles : MonoBehaviour
    {
        private ParticleSystem _dust;
        private ParticleSystem _fireflies;
        private Transform _follow;
        private DayNightCycle _cycle;

        public void Initialise(Transform follow, DayNightCycle cycle)
        {
            _follow = follow;
            _cycle = cycle;

            _dust = ParticleFactory.Create("Sunset dust", transform, ParticleFactory.AdditiveMaterial, 120);
            var main = _dust.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startColor = new Color(1f, 0.8f, 0.55f, 0.5f);
            Volume(_dust, 18f);
            Drift(_dust, 0.25f);
            FadeInOut(_dust);
            _dust.Play();

            _fireflies = ParticleFactory.Create("Fireflies", transform, ParticleFactory.AdditiveMaterial, 90);
            var fm = _fireflies.main;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
            fm.startColor = new Color(1f, 0.78f, 0.35f, 1f);
            var renderer = _fireflies.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = new Material(ParticleFactory.AdditiveMaterial) { name = "Fireflies" };
            renderer.sharedMaterial.SetFloat("_Boost", 3f);
            renderer.sharedMaterial.SetFloat("_Fog", 0.3f);
            Volume(_fireflies, 22f);
            Drift(_fireflies, 0.6f);
            var noise = _fireflies.noise;
            noise.enabled = true;
            noise.strength = 0.8f;
            noise.frequency = 0.4f;
            FadeInOut(_fireflies);
            _fireflies.Play();
        }

        private static void Volume(ParticleSystem ps, float radius)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
        }

        private static void Drift(ParticleSystem ps, float speed)
        {
            var v = ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-speed, speed);
            v.y = new ParticleSystem.MinMaxCurve(-speed * 0.3f, speed * 0.6f);
            v.z = new ParticleSystem.MinMaxCurve(-speed, speed);
        }

        private static void FadeInOut(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        private void LateUpdate()
        {
            if (_follow == null)
            {
                return;
            }
            transform.position = _follow.position;
            float night = _cycle.NightAmount;
            var dustEmission = _dust.emission;
            dustEmission.rateOverTime = 14f * (1f - night);
            var fireEmission = _fireflies.emission;
            // Fireflies only gather near ground, not high in empty air during a fall.
            fireEmission.rateOverTime = 10f * night * (_follow.position.y > 20f ? 1f : 0f);
        }
    }
}
