using UnityEngine;

namespace TheShift
{
    /// <summary>Creates the code-built particle systems with sane defaults (no engine default sprites).</summary>
    public static class ParticleFactory
    {
        private static Material _alpha;
        private static Material _additive;
        private static Material _square;
        private static Material _lit;

        public static Material AlphaMaterial => _alpha != null ? _alpha : (_alpha = MakeParticle(5, 10, 0.6f, 0f, 1f, "ParticleAlpha"));
        public static Material AdditiveMaterial => _additive != null ? _additive : (_additive = MakeParticle(5, 1, 0.9f, 0f, 1f, "ParticleAdditive"));
        public static Material SquareMaterial => _square != null ? _square : (_square = MakeParticle(5, 10, 0.6f, 1f, 1f, "ParticleSquare"));

        public static Material LitMaterial
        {
            get
            {
                if (_lit == null)
                {
                    _lit = new Material(Resources.Load<Shader>("Shaders/ShiftVertexLit")) { name = "ParticleLit", hideFlags = HideFlags.DontUnloadUnusedAsset };
                }
                return _lit;
            }
        }

        private static Material MakeParticle(int src, int dst, float softness, float square, float fog, string name)
        {
            var m = new Material(Resources.Load<Shader>("Shaders/ShiftParticle")) { name = name, hideFlags = HideFlags.DontUnloadUnusedAsset };
            m.SetFloat("_SrcBlend", src);
            m.SetFloat("_DstBlend", dst);
            m.SetFloat("_Softness", softness);
            m.SetFloat("_Square", square);
            m.SetFloat("_Fog", fog);
            return m;
        }

        public static ParticleSystem Create(string name, Transform parent, Material material, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.loop = true;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }
    }
}
