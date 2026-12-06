using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheShift.World
{
    /// <summary>
    /// Owns the playable voxel volume and its chunk meshes. Edits go through SetBlock so meshes, lighting and
    /// listeners stay in step.
    /// </summary>
    public sealed class GameWorld : MonoBehaviour
    {
        public static GameWorld Instance { get; private set; }

        public VoxelVolume Volume { get; private set; }
        public WorldLayout Layout { get; private set; }
        public bool Ready { get; private set; }
        public float BuildProgress { get; private set; }

        public Material OpaqueMaterial { get; private set; }
        public Material CutoutMaterial { get; private set; }
        public Material WaterMaterial { get; private set; }

        public event Action<Vector3Int, BlockType, BlockType> BlockChanged;

        private sealed class Chunk
        {
            public Vector3Int Origin;
            public GameObject Root;
            public Mesh Opaque;
            public Mesh Cutout;
            public Mesh Water;
            public bool Dirty;
        }

        private Chunk[,,] _chunks;
        private int _chunksX;
        private int _chunksY;
        private int _chunksZ;
        private readonly ChunkMesher _mesher = new ChunkMesher();
        private readonly List<Chunk> _dirty = new List<Chunk>();

        private void Awake()
        {
            Instance = this;
        }

        public void Initialise()
        {
            Volume = new VoxelVolume(GameConfig.WorldSizeX, GameConfig.WorldSizeY, GameConfig.WorldSizeZ);
            var generator = new WorldGenerator(Volume, GameConfig.WorldSeed, Levels.Current);
            Layout = generator.Generate();

            Shader.SetGlobalTexture("_ShiftBlockTex", BlockTextureFactory.CreateBlockArray());
            Shader.SetGlobalTexture("_ShiftCrackTex", BlockTextureFactory.CreateCrackArray());

            OpaqueMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftVoxel")) { name = "Voxel" };
            CutoutMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftVoxelCutout")) { name = "VoxelCutout" };
            WaterMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftWater")) { name = "Water" };
            OpaqueMaterial.enableInstancing = false;

            int cs = GameConfig.ChunkSize;
            _chunksX = Mathf.CeilToInt((float)Volume.SizeX / cs);
            _chunksY = Mathf.CeilToInt((float)Volume.SizeY / cs);
            _chunksZ = Mathf.CeilToInt((float)Volume.SizeZ / cs);
            _chunks = new Chunk[_chunksX, _chunksY, _chunksZ];
        }

        /// <summary>Meshes the whole world, spread over frames so the title screen keeps animating.</summary>
        public IEnumerator BuildAll(float frameBudgetSeconds)
        {
            int total = _chunksX * _chunksY * _chunksZ;
            int done = 0;
            float frameStart = Time.realtimeSinceStartup;
            for (int cy = 0; cy < _chunksY; cy++)
            {
                for (int cz = 0; cz < _chunksZ; cz++)
                {
                    for (int cx = 0; cx < _chunksX; cx++)
                    {
                        BuildChunk(cx, cy, cz);
                        done++;
                        BuildProgress = (float)done / total;
                        if (Time.realtimeSinceStartup - frameStart > frameBudgetSeconds)
                        {
                            yield return null;
                            frameStart = Time.realtimeSinceStartup;
                        }
                    }
                }
            }
            Ready = true;
            BuildProgress = 1f;
        }

        private void BuildChunk(int cx, int cy, int cz)
        {
            int cs = GameConfig.ChunkSize;
            var origin = new Vector3Int(cx * cs, cy * cs, cz * cs);
            var size = new Vector3Int(Mathf.Min(cs, Volume.SizeX - origin.x), Mathf.Min(cs, Volume.SizeY - origin.y), Mathf.Min(cs, Volume.SizeZ - origin.z));
            Chunk chunk = _chunks[cx, cy, cz];
            if (chunk == null)
            {
                if (origin.y > Volume.MaxSolidY + 1)
                {
                    return;
                }
                chunk = new Chunk { Origin = origin };
                _chunks[cx, cy, cz] = chunk;
            }
            _mesher.Build(Volume, origin, size);
            ApplyLayer(chunk, ref chunk.Opaque, _mesher.Opaque, "Opaque", OpaqueMaterial, ShadowCastingMode.On);
            ApplyLayer(chunk, ref chunk.Cutout, _mesher.Cutout, "Plants", CutoutMaterial, ShadowCastingMode.Off);
            ApplyLayer(chunk, ref chunk.Water, _mesher.Water, "Water", WaterMaterial, ShadowCastingMode.Off);
            chunk.Dirty = false;
        }

        private void ApplyLayer(Chunk chunk, ref Mesh mesh, MeshLayer layer, string name, Material material, ShadowCastingMode shadows)
        {
            if (layer.VertexCount == 0 && mesh == null)
            {
                return;
            }
            if (chunk.Root == null)
            {
                chunk.Root = new GameObject($"Chunk {chunk.Origin}");
                chunk.Root.transform.SetParent(transform, false);
                chunk.Root.transform.localPosition = chunk.Origin;
            }
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                mesh.MarkDynamic();
                var go = new GameObject(name);
                go.transform.SetParent(chunk.Root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = shadows;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            layer.ApplyTo(mesh);
        }

        public BlockType GetBlock(Vector3Int p)
        {
            return Volume.Get(p.x, p.y, p.z);
        }

        public bool SetBlock(Vector3Int p, BlockType type)
        {
            if (!Volume.InBounds(p.x, p.y, p.z))
            {
                return false;
            }
            BlockType old = Volume.Get(p);
            if (old == type)
            {
                return false;
            }
            Volume.SetRaw(p.x, p.y, p.z, type);
            if (Blocks.IsEmitter(old))
            {
                Volume.Emitters.Remove(p);
            }
            if (Blocks.IsEmitter(type))
            {
                Volume.Emitters.Add(p);
            }
            if (type != BlockType.Air && p.y > Volume.MaxSolidY)
            {
                Volume.MaxSolidY = p.y;
            }
            Volume.InvalidateVisibility(p, 6);

            // Plants resting on a removed block go with it.
            if (type == BlockType.Air)
            {
                var above = p + Vector3Int.up;
                if (Blocks.Get(Volume.Get(above)).Shape == BlockShape.Cross && Volume.Get(above) != BlockType.Vine)
                {
                    Volume.SetRaw(above.x, above.y, above.z, BlockType.Air);
                }
                var below = p + Vector3Int.down;
                int k = 0;
                while (Volume.Get(below) == BlockType.Vine && k < 12)
                {
                    Volume.SetRaw(below.x, below.y, below.z, BlockType.Air);
                    below += Vector3Int.down;
                    k++;
                }
            }

            int radius = (Blocks.IsEmitter(old) || Blocks.IsEmitter(type)) ? Mathf.CeilToInt(GameConfig.BlockLightRadius) : 1;
            MarkDirtyAround(p, radius);
            BlockChanged?.Invoke(p, old, type);
            return true;
        }

        private void MarkDirtyAround(Vector3Int p, int radius)
        {
            int cs = GameConfig.ChunkSize;
            int x0 = Mathf.Max(0, (p.x - radius) / cs);
            int x1 = Mathf.Min(_chunksX - 1, (p.x + radius) / cs);
            int y0 = Mathf.Max(0, (p.y - radius) / cs);
            int y1 = Mathf.Min(_chunksY - 1, (p.y + radius) / cs);
            int z0 = Mathf.Max(0, (p.z - radius) / cs);
            int z1 = Mathf.Min(_chunksZ - 1, (p.z + radius) / cs);
            for (int cx = x0; cx <= x1; cx++)
            {
                for (int cy = y0; cy <= y1; cy++)
                {
                    for (int cz = z0; cz <= z1; cz++)
                    {
                        Chunk c = _chunks[cx, cy, cz];
                        if (c == null)
                        {
                            c = new Chunk { Origin = new Vector3Int(cx * cs, cy * cs, cz * cs) };
                            _chunks[cx, cy, cz] = c;
                        }
                        if (!c.Dirty)
                        {
                            c.Dirty = true;
                            _dirty.Add(c);
                        }
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (!Ready || _dirty.Count == 0)
            {
                return;
            }
            // Rebuild edited chunks right away so feedback is instant.
            int cs = GameConfig.ChunkSize;
            for (int i = 0; i < _dirty.Count; i++)
            {
                Chunk c = _dirty[i];
                BuildChunk(c.Origin.x / cs, c.Origin.y / cs, c.Origin.z / cs);
            }
            _dirty.Clear();
        }

        // ---- queries used by player, creatures and the playtest ----

        public bool IsSolid(int x, int y, int z)
        {
            return Volume.IsSolid(x, y, z);
        }

        public int TopSolidY(int x, int z, int fromY)
        {
            for (int y = Mathf.Min(fromY, Volume.SizeY - 1); y >= 0; y--)
            {
                if (Volume.IsSolid(x, y, z))
                {
                    return y;
                }
            }
            return int.MinValue;
        }

        public int CountMeshVertices()
        {
            int total = 0;
            foreach (var c in _chunks)
            {
                if (c == null)
                {
                    continue;
                }
                total += c.Opaque != null ? c.Opaque.vertexCount : 0;
                total += c.Cutout != null ? c.Cutout.vertexCount : 0;
                total += c.Water != null ? c.Water.vertexCount : 0;
            }
            return total;
        }
    }
}
