using System.Collections;
using TheShift.World;
using UnityEngine;

namespace TheShift.Environment
{
    /// <summary>
    /// Islands far beyond the playable area that give every view a background layer. Built at double block
    /// scale and meshed once; fog melts them into the sky.
    /// </summary>
    public sealed class DistantScenery : MonoBehaviour
    {
        public IEnumerator Build(GameWorld world, float frameBudget)
        {
            var mesher = new ChunkMesher();
            Vector2 worldCenter = new Vector2(GameConfig.WorldSizeX * 0.5f, GameConfig.WorldSizeZ * 0.5f);
            const int count = 22;
            float frameStart = Time.realtimeSinceStartup;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Noise.Hash01(i, 0, 0, 501) * 0.6f) / count * Mathf.PI * 2f;
                float distance = 230f + Noise.Hash01(i, 1, 0, 501) * 380f;
                float scale = distance > 380f ? 3f : 2f;
                float radius = 6f + Noise.Hash01(i, 2, 0, 501) * 10f;
                int top = (int)(radius * 2.6f + 4);
                int size = Mathf.CeilToInt(radius * 2.8f) + 4;
                int height = top + 4 + (int)(radius * 2.2f);
                var volume = new VoxelVolume(size, height + 12, size);
                var spec = new IslandSpec
                {
                    Name = "Distant " + i,
                    Center = new Vector2(size * 0.5f, size * 0.5f),
                    Top = top,
                    Radius = radius,
                    Depth = radius * (1.6f + Noise.Hash01(i, 3, 0, 501) * 1.2f),
                    Profile = 1.2f + Noise.Hash01(i, 4, 0, 501),
                    Hills = 1.5f,
                    Style = i % 5 == 0 ? IslandStyle.Stone : IslandStyle.Wild,
                    Seed = 900 + i
                };
                WorldGenerator.FillIsland(volume, spec, GameConfig.WorldSeed);
                AddTrees(volume, spec, i);
                volume.RebuildEmittersAndHeight();
                mesher.Build(volume, Vector3Int.zero, new Vector3Int(volume.SizeX, volume.SizeY, volume.SizeZ));

                float elevation = Mathf.Lerp(-30f, 190f, Noise.Hash01(i, 5, 0, 501));
                Vector3 position = new Vector3(worldCenter.x + Mathf.Cos(angle) * distance, elevation, worldCenter.y + Mathf.Sin(angle) * distance);
                var go = new GameObject(spec.Name);
                go.transform.SetParent(transform, false);
                go.transform.position = position - new Vector3(size * 0.5f, top, size * 0.5f) * scale;
                go.transform.localScale = Vector3.one * scale;
                go.transform.rotation = Quaternion.identity;
                AddLayer(go, mesher.Opaque, world.OpaqueMaterial, true);
                AddLayer(go, mesher.Cutout, world.CutoutMaterial, false);

                if (Time.realtimeSinceStartup - frameStart > frameBudget)
                {
                    yield return null;
                    frameStart = Time.realtimeSinceStartup;
                }
            }
        }

        private static void AddTrees(VoxelVolume v, IslandSpec spec, int seed)
        {
            int trees = spec.Style == IslandStyle.Stone ? 0 : 1 + (int)(Noise.Hash01(seed, 9, 0, 502) * 3f);
            for (int t = 0; t < trees; t++)
            {
                float a = Noise.Hash01(seed, t, 1, 503) * Mathf.PI * 2f;
                float r = Noise.Hash01(seed, t, 2, 503) * spec.Radius * 0.55f;
                int x = Mathf.FloorToInt(spec.Center.x + Mathf.Cos(a) * r);
                int z = Mathf.FloorToInt(spec.Center.y + Mathf.Sin(a) * r);
                int y = v.SizeY - 1;
                while (y > 0 && !v.IsSolid(x, y, z))
                {
                    y--;
                }
                if (v.Get(x, y, z) != BlockType.Grass)
                {
                    continue;
                }
                int h = 4 + (int)(Noise.Hash01(seed, t, 3, 503) * 3f);
                for (int k = 1; k <= h; k++)
                {
                    v.SetRaw(x, y + k, z, BlockType.Log);
                }
                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        for (int dy = -1; dy <= 2; dy++)
                        {
                            if (dx * dx + dz * dz + dy * dy * 2 <= 6 && v.Get(x + dx, y + h + dy, z + dz) == BlockType.Air)
                            {
                                v.SetRaw(x + dx, y + h + dy, z + dz, BlockType.Leaves);
                            }
                        }
                    }
                }
            }
        }

        private static void AddLayer(GameObject parent, MeshLayer layer, Material material, bool shadows)
        {
            if (layer.VertexCount == 0)
            {
                return;
            }
            var mesh = new Mesh { name = parent.name };
            layer.ApplyTo(mesh);
            var go = new GameObject(material.name);
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
