using System.Collections.Generic;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Effects
{
    /// <summary>
    /// Little textured cubes that burst from broken blocks and bounce on the ground,
    /// plus drifting motes (pollen by day, fireflies by night). All drawn as one mesh per frame.
    /// </summary>
    public class DebrisSystem : MonoBehaviour
    {
        private struct Particle
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Life;
            public float MaxLife;
            public float Size;
            public int Layer;
            public Color32 Tint;
            public float Emission;
            public bool Gravity;
            public float Spin;
        }

        private const int MaxParticles = 420;

        private readonly List<Particle> particles = new List<Particle>(MaxParticles);
        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<Vector4> uv0 = new List<Vector4>();
        private readonly List<Vector2> uv1 = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();
        private Mesh mesh;
        private VoxelWorld world;
        private Transform viewer;
        private float moteTimer;

        public float NightAmount { get; set; }
        public bool MotesEnabled { get; set; } = true;

        public void Initialise(VoxelWorld voxelWorld, Material material, Transform viewerTransform)
        {
            world = voxelWorld;
            viewer = viewerTransform;
            mesh = new Mesh { name = "Debris" };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Burst(Vector3Int cell, byte block, int count)
        {
            BlockInfo info = Blocks.Get(block);
            Vector3 centre = cell + Vector3.one * 0.5f;
            for (int i = 0; i < count && particles.Count < MaxParticles; i++)
            {
                Vector3 offset = new Vector3(Random.value - 0.5f, Random.value - 0.5f, Random.value - 0.5f) * 0.8f;
                particles.Add(new Particle
                {
                    Position = centre + offset,
                    Velocity = offset * 5f + Vector3.up * Random.Range(2.5f, 5f),
                    Life = 0f,
                    MaxLife = Random.Range(0.7f, 1.3f),
                    Size = Random.Range(0.09f, 0.2f),
                    Layer = Random.value > 0.5f ? info.SideLayer : info.TopLayer,
                    Tint = new Color32(220, 220, 220, 255),
                    Emission = info.Emission,
                    Gravity = true,
                    Spin = Random.Range(-1f, 1f)
                });
            }
        }

        /// <summary>A few chips knocked loose by each pick strike.</summary>
        public void Chips(Vector3 point, Vector3 normal, byte block)
        {
            BlockInfo info = Blocks.Get(block);
            for (int i = 0; i < 3 && particles.Count < MaxParticles; i++)
            {
                particles.Add(new Particle
                {
                    Position = point + normal * 0.05f,
                    Velocity = (normal + Random.insideUnitSphere * 0.8f) * Random.Range(1.5f, 3f) + Vector3.up,
                    MaxLife = Random.Range(0.35f, 0.6f),
                    Size = Random.Range(0.05f, 0.09f),
                    Layer = info.SideLayer,
                    Tint = new Color32(220, 220, 220, 255),
                    Emission = info.Emission,
                    Gravity = true,
                    Spin = Random.Range(-1f, 1f)
                });
            }
        }

        private void SpawnMotes(float dt)
        {
            if (!MotesEnabled || viewer == null) return;
            moteTimer -= dt;
            if (moteTimer > 0f) return;
            moteTimer = 0.12f;
            if (particles.Count >= MaxParticles - 20) return;
            Vector3 p = viewer.position + new Vector3(Random.Range(-14f, 14f), Random.Range(-4f, 6f), Random.Range(-14f, 14f));
            if (world.IsSolid(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z))) return;
            bool firefly = NightAmount > 0.5f;
            particles.Add(new Particle
            {
                Position = p,
                Velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.05f, 0.2f), Random.Range(-0.3f, 0.3f)),
                MaxLife = Random.Range(4f, 7f),
                Size = firefly ? 0.06f : 0.025f,
                Layer = TextureLayer.White,
                // Pollen is barely there by day; fireflies glow at night.
                Tint = firefly ? new Color32(220, 210, 120, 255) : new Color32(170, 150, 110, 255),
                Emission = firefly ? 1f : 0f,
                Gravity = false,
                Spin = 0f
            });
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            SpawnMotes(dt);
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                Particle p = particles[i];
                p.Life += dt;
                if (p.Life >= p.MaxLife)
                {
                    particles.RemoveAt(i);
                    continue;
                }
                if (p.Gravity)
                {
                    p.Velocity.y -= 22f * dt;
                    Vector3 next = p.Position + p.Velocity * dt;
                    if (world.IsSolid(Mathf.FloorToInt(next.x), Mathf.FloorToInt(next.y - p.Size), Mathf.FloorToInt(next.z)))
                    {
                        // Bounce and lose energy.
                        p.Velocity.y = -p.Velocity.y * 0.35f;
                        p.Velocity.x *= 0.6f;
                        p.Velocity.z *= 0.6f;
                        next.y = p.Position.y;
                    }
                    p.Position = next;
                }
                else
                {
                    p.Velocity += new Vector3(Mathf.Sin(Time.time + i), Mathf.Cos(Time.time * 0.7f + i), Mathf.Cos(Time.time * 1.1f + i)) * 0.15f * dt;
                    p.Position += p.Velocity * dt;
                }
                particles[i] = p;
            }
            Rebuild();
        }

        private void Rebuild()
        {
            positions.Clear();
            normals.Clear();
            colors.Clear();
            uv0.Clear();
            uv1.Clear();
            triangles.Clear();
            foreach (Particle p in particles)
            {
                float fade = 1f - Mathf.Clamp01((p.Life - p.MaxLife * 0.7f) / (p.MaxLife * 0.3f));
                float fadeIn = p.Gravity ? 1f : Mathf.Clamp01(p.Life / 1f);
                float size = p.Size * fade * fadeIn;
                if (size < 0.004f) continue;
                Vector2 light = world.SampleLight(p.Position);
                if (p.Emission > 0f) light.y = 1f;
                float flags = p.Emission > 0f ? Mathf.Round(p.Emission * 10f) * 4f : 0f;
                Quaternion rotation = Quaternion.Euler(p.Spin * p.Life * 400f, p.Spin * p.Life * 300f, 0f);
                AddCube(p.Position, size, rotation, p.Layer, p.Tint, light, flags);
            }
            mesh.Clear();
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(triangles, 0, false);
            mesh.bounds = new Bounds(viewer != null ? viewer.position : Vector3.zero, Vector3.one * 400f);
        }

        private static readonly Vector3[] CubeNormals = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };

        private void AddCube(Vector3 centre, float size, Quaternion rotation, int layer, Color32 tint, Vector2 light, float flags)
        {
            float h = size * 0.5f;
            float uvScale = Mathf.Clamp(size * 2f, 0.1f, 0.5f);
            foreach (Vector3 n in CubeNormals)
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(n, u);
                Vector3 nr = rotation * n, ur = rotation * u, vr = rotation * v;
                int start = positions.Count;
                Vector3 c = centre + nr * h;
                positions.Add(c - ur * h - vr * h);
                positions.Add(c - ur * h + vr * h);
                positions.Add(c + ur * h + vr * h);
                positions.Add(c + ur * h - vr * h);
                for (int k = 0; k < 4; k++)
                {
                    normals.Add(nr);
                    colors.Add(tint);
                    uv1.Add(light);
                }
                uv0.Add(new Vector4(0.2f, 0.2f, layer, flags));
                uv0.Add(new Vector4(0.2f, 0.2f + uvScale, layer, flags));
                uv0.Add(new Vector4(0.2f + uvScale, 0.2f + uvScale, layer, flags));
                uv0.Add(new Vector4(0.2f + uvScale, 0.2f, layer, flags));
                // Winding chosen so Cross(p1-p0, p2-p0) faces along the normal.
                if (Vector3.Dot(Vector3.Cross(vr, ur + vr), nr) > 0f)
                {
                    triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                    triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
                }
                else
                {
                    triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
                    triangles.Add(start); triangles.Add(start + 3); triangles.Add(start + 2);
                }
            }
        }
    }
}
