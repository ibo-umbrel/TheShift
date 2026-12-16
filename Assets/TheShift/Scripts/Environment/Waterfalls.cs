using System.Collections.Generic;
using TheShift.Audio;
using TheShift.World;
using UnityEngine;

namespace TheShift.Environment
{
    /// <summary>Builds the falling-water ribbons, their spray and their roar from the layout.</summary>
    public sealed class Waterfalls : MonoBehaviour
    {
        public void Build(IEnumerable<WaterfallSpec> specs, Transform parent)
        {
            var material = new Material(Resources.Load<Shader>("Shaders/ShiftWaterfall")) { name = "Waterfall" };
            int index = 0;
            foreach (var spec in specs)
            {
                var go = new GameObject($"Waterfall {index}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = BuildRibbon(spec, index * 0.37f);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;

                AddSpray(go.transform, spec);
                AddSound(go.transform, spec);
                index++;
            }
        }

        private static Vector3 PathPoint(WaterfallSpec spec, float fallen)
        {
            // Water leaves the lip with some forward speed and arcs out a little as it drops.
            float outward = 0.35f + Mathf.Sqrt(Mathf.Max(0f, fallen)) * 0.32f;
            return spec.Lip + spec.Outward * outward + Vector3.down * fallen;
        }

        private static Mesh BuildRibbon(WaterfallSpec spec, float seed)
        {
            float total = spec.Lip.y - spec.BottomY;
            Vector3 side = Vector3.Cross(Vector3.up, spec.Outward).normalized;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector4>();
            var colors = new List<Color>();
            var tris = new List<int>();

            // Several thin sheets give the column some depth and a ragged silhouette.
            float[] depthOffsets = { 0f, 0.35f, -0.3f };
            float[] widthScale = { 1f, 0.8f, 0.7f };
            for (int sheet = 0; sheet < depthOffsets.Length; sheet++)
            {
                int start = verts.Count;
                var samples = new List<float> { 0f, 0.15f, 0.4f, 0.8f, 1.4f, 2.2f };
                for (float f = 3.2f; f < total; f *= 1.28f)
                {
                    samples.Add(f);
                }
                samples.Add(total);
                for (int i = 0; i < samples.Count; i++)
                {
                    float fallen = samples[i];
                    Vector3 center = fallen < 0f ? spec.Lip - spec.Outward * 0.4f : PathPoint(spec, fallen);
                    center += spec.Outward * depthOffsets[sheet];
                    float spread = 1f + Mathf.Clamp01(fallen / 40f) * 0.5f;
                    float halfWidth = spec.Width * 0.5f * widthScale[sheet] * spread;
                    verts.Add(center - side * halfWidth);
                    verts.Add(center + side * halfWidth);
                    normals.Add(spec.Outward);
                    normals.Add(spec.Outward);
                    float f0 = Mathf.Max(0f, fallen);
                    uvs.Add(new Vector4(0f, f0, total, seed + sheet * 3.1f));
                    uvs.Add(new Vector4(1f, f0, total, seed + sheet * 3.1f));
                    colors.Add(Color.white);
                    colors.Add(Color.white);
                }
                for (int i = 0; i < samples.Count - 1; i++)
                {
                    int a = start + i * 2;
                    tris.Add(a); tris.Add(a + 1); tris.Add(a + 3);
                    tris.Add(a); tris.Add(a + 3); tris.Add(a + 2);
                }
            }
            var mesh = new Mesh { name = "Waterfall" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddSpray(Transform parent, WaterfallSpec spec)
        {
            var lip = ParticleFactory.Create("Lip spray", parent, ParticleFactory.AlphaMaterial, 60);
            lip.transform.position = PathPoint(spec, 0.6f);
            var main = lip.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startColor = new Color(1f, 1f, 1f, 0.35f);
            main.gravityModifier = 0.4f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
            var shape = lip.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(spec.Width, 0.2f, 0.3f);
            shape.rotation = new Vector3(0, Quaternion.LookRotation(spec.Outward).eulerAngles.y, 0);
            var emission = lip.emission;
            emission.rateOverTime = 12f * spec.Width;
            Fade(lip);
            lip.Play();

            if (!spec.IntoClouds)
            {
                var splash = ParticleFactory.Create("Splash", parent, ParticleFactory.AlphaMaterial, 160);
                splash.transform.position = PathPoint(spec, spec.Lip.y - spec.BottomY) + Vector3.up * 0.2f;
                var m = splash.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.4f);
                m.startColor = new Color(1f, 1f, 1f, 0.3f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
                m.gravityModifier = 0.15f;
                var s = splash.shape;
                s.enabled = true;
                s.shapeType = ParticleSystemShapeType.Hemisphere;
                s.radius = spec.Width * 0.6f;
                var e = splash.emission;
                e.rateOverTime = 30f;
                Fade(splash);
                splash.Play();
            }
        }

        private static void Fade(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
        }

        private static void AddSound(Transform parent, WaterfallSpec spec)
        {
            var go = new GameObject("Roar");
            go.transform.SetParent(parent, false);
            go.transform.position = PathPoint(spec, Mathf.Min(6f, spec.Lip.y - spec.BottomY));
            var source = go.AddComponent<AudioSource>();
            source.clip = SoundBank.Get(SoundId.WaterfallLoop);
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 3f * spec.Width;
            source.maxDistance = 70f;
            source.dopplerLevel = 0f;
            source.priority = 24;
            AmbienceVolume.Attach(source, Mathf.Clamp01(0.15f + spec.Width * 0.12f) * GameConfig.AmbienceVolume);
            source.Play();
        }
    }
}
