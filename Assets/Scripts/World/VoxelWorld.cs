using System.Collections.Generic;
using UnityEngine;

namespace Dawnreach.World
{
    public struct VoxelHit
    {
        public Vector3Int Cell;
        public Vector3Int Normal;
        public float Distance;
        public byte Block;
    }

    /// <summary>
    /// The block grid, its lighting and its chunk meshes. A fixed-size grid keeps lookups cheap;
    /// chunks with nothing in them never get a GameObject.
    /// </summary>
    public class VoxelWorld : MonoBehaviour
    {
        public const int SizeX = 256;
        public const int SizeY = 224;
        public const int SizeZ = 256;
        public const int ChunkSize = 16;
        public const int ChunksX = SizeX / ChunkSize;
        public const int ChunksY = SizeY / ChunkSize;
        public const int ChunksZ = SizeZ / ChunkSize;
        public const byte FullSkyLight = 15;

        private byte[] blocks;
        private byte[] skyLight;
        private byte[] blockLight;
        private Chunk[] chunks;
        private readonly HashSet<int> dirtyChunks = new HashSet<int>();
        private readonly List<int> dirtyBuffer = new List<int>();
        private readonly List<BoundsInt> lightRegions = new List<BoundsInt>();
        private readonly HashSet<int> pendingLightRegions = new HashSet<int>();
        private ChunkMesher mesher;
        private Material opaqueMaterial;
        private Material waterMaterial;
        private int[] lightQueue;

        public event System.Action<Vector3Int, byte, byte> BlockChanged;

        public Material OpaqueMaterial => opaqueMaterial;

        public void Initialise(Material opaque, Material water)
        {
            opaqueMaterial = opaque;
            waterMaterial = water;
            blocks = new byte[SizeX * SizeY * SizeZ];
            skyLight = new byte[blocks.Length];
            blockLight = new byte[blocks.Length];
            chunks = new Chunk[ChunksX * ChunksY * ChunksZ];
            mesher = new ChunkMesher(this);
            for (int i = 0; i < skyLight.Length; i++) skyLight[i] = FullSkyLight;
        }

        // ---------- block access ----------

        public static bool InBounds(int x, int y, int z)
        {
            return (uint)x < SizeX && (uint)y < SizeY && (uint)z < SizeZ;
        }

        public static int Index(int x, int y, int z) => x + SizeX * (z + SizeZ * y);

        public byte GetBlock(int x, int y, int z)
        {
            if (!InBounds(x, y, z)) return 0;
            return blocks[Index(x, y, z)];
        }

        public byte GetBlock(Vector3Int p) => GetBlock(p.x, p.y, p.z);

        public bool IsSolid(int x, int y, int z) => Blocks.IsSolid(GetBlock(x, y, z));

        /// <summary>Raw write used by the generator. Does not touch meshes or lighting.</summary>
        public void SetBlockRaw(int x, int y, int z, BlockType type)
        {
            if (!InBounds(x, y, z)) return;
            blocks[Index(x, y, z)] = (byte)type;
        }

        public void SetBlockRawIfAir(int x, int y, int z, BlockType type)
        {
            if (!InBounds(x, y, z)) return;
            int i = Index(x, y, z);
            if (blocks[i] == 0) blocks[i] = (byte)type;
        }

        /// <summary>Gameplay edit: updates meshes, lighting and listeners.</summary>
        public void SetBlock(Vector3Int p, BlockType type)
        {
            if (!InBounds(p.x, p.y, p.z)) return;
            int i = Index(p.x, p.y, p.z);
            byte old = blocks[i];
            if (old == (byte)type) return;
            blocks[i] = (byte)type;
            MarkDirtyAround(p.x, p.y, p.z);

            // A plant standing on a removed block goes with it.
            if (!Blocks.IsSolid((byte)type) && InBounds(p.x, p.y + 1, p.z))
            {
                byte above = blocks[Index(p.x, p.y + 1, p.z)];
                if (Blocks.Get(above).Shape == BlockShape.Cross && above != (byte)BlockType.Vines)
                {
                    blocks[Index(p.x, p.y + 1, p.z)] = 0;
                    MarkDirtyAround(p.x, p.y + 1, p.z);
                }
            }

            bool lightingAffected = Blocks.IsOpaque(old) != Blocks.IsOpaque((byte)type)
                || Blocks.Get(old).LightEmission != Blocks.Get((byte)type).LightEmission
                || old == (byte)BlockType.Leaves || type == BlockType.Leaves;
            if (lightingAffected) QueueLightingAt(p);

            BlockChanged?.Invoke(p, old, (byte)type);
        }

        public byte GetSkyLight(int x, int y, int z)
        {
            if (!InBounds(x, y, z)) return FullSkyLight;
            return skyLight[Index(x, y, z)];
        }

        public byte GetBlockLight(int x, int y, int z)
        {
            if (!InBounds(x, y, z)) return 0;
            return blockLight[Index(x, y, z)];
        }

        /// <summary>0..1 light level at a world position, for shading creatures and particles.</summary>
        public Vector2 SampleLight(Vector3 position)
        {
            int x = Mathf.FloorToInt(position.x);
            int y = Mathf.FloorToInt(position.y);
            int z = Mathf.FloorToInt(position.z);
            return new Vector2(GetSkyLight(x, y, z) / 15f, GetBlockLight(x, y, z) / 15f);
        }

        /// <summary>Highest solid block in a column at or below startY, or -1.</summary>
        public int FindGround(int x, int z, int startY)
        {
            for (int y = Mathf.Min(startY, SizeY - 1); y >= 0; y--)
            {
                if (IsSolid(x, y, z)) return y;
            }
            return -1;
        }

        // ---------- lighting ----------

        public void AddLightRegion(BoundsInt region)
        {
            var clamped = new BoundsInt(
                Mathf.Max(0, region.xMin), Mathf.Max(0, region.yMin), Mathf.Max(0, region.zMin), 0, 0, 0);
            clamped.xMax = Mathf.Min(SizeX, region.xMax);
            clamped.yMax = Mathf.Min(SizeY, region.yMax);
            clamped.zMax = Mathf.Min(SizeZ, region.zMax);
            lightRegions.Add(clamped);
        }

        public void ComputeAllLighting()
        {
            for (int r = 0; r < lightRegions.Count; r++) ComputeRegionLighting(lightRegions[r], false);
        }

        private void QueueLightingAt(Vector3Int p)
        {
            for (int r = 0; r < lightRegions.Count; r++)
            {
                BoundsInt b = lightRegions[r];
                if (p.x >= b.xMin && p.x < b.xMax && p.y >= b.yMin && p.y < b.yMax && p.z >= b.zMin && p.z < b.zMax)
                {
                    pendingLightRegions.Add(r);
                }
            }
        }

        private void ComputeRegionLighting(BoundsInt region, bool markChanges)
        {
            int volume = region.size.x * region.size.y * region.size.z;
            // The queue is a ring: a cell can be queued again when its light rises, so it may cycle.
            if (lightQueue == null || lightQueue.Length < volume * 2 + 16) lightQueue = new int[volume * 2 + 16];

            byte[] oldSky = null;
            byte[] oldBlock = null;
            if (markChanges)
            {
                oldSky = new byte[volume];
                oldBlock = new byte[volume];
                int k = 0;
                for (int y = region.yMin; y < region.yMax; y++)
                for (int z = region.zMin; z < region.zMax; z++)
                for (int x = region.xMin; x < region.xMax; x++, k++)
                {
                    int i = Index(x, y, z);
                    oldSky[k] = skyLight[i];
                    oldBlock[k] = blockLight[i];
                }
            }

            // Seed: the region's outer shell is open sky; emitters seed block light.
            int head = 0;
            int tail = 0;
            for (int y = region.yMin; y < region.yMax; y++)
            for (int z = region.zMin; z < region.zMax; z++)
            for (int x = region.xMin; x < region.xMax; x++)
            {
                int i = Index(x, y, z);
                bool shell = x == region.xMin || x == region.xMax - 1 || y == region.yMin || y == region.yMax - 1
                    || z == region.zMin || z == region.zMax - 1;
                byte b = blocks[i];
                if (Blocks.IsOpaque(b))
                {
                    skyLight[i] = 0;
                }
                else if (shell)
                {
                    skyLight[i] = FullSkyLight;
                    Enqueue(i, ref tail);
                }
                else
                {
                    skyLight[i] = 0;
                }
            }
            Propagate(skyLight, region, head, tail, true);

            tail = 0;
            for (int y = region.yMin; y < region.yMax; y++)
            for (int z = region.zMin; z < region.zMax; z++)
            for (int x = region.xMin; x < region.xMax; x++)
            {
                int i = Index(x, y, z);
                byte emission = Blocks.Get(blocks[i]).LightEmission;
                blockLight[i] = emission;
                if (emission > 0) Enqueue(i, ref tail);
            }
            Propagate(blockLight, region, 0, tail, false);

            if (markChanges)
            {
                int k = 0;
                for (int y = region.yMin; y < region.yMax; y++)
                for (int z = region.zMin; z < region.zMax; z++)
                for (int x = region.xMin; x < region.xMax; x++, k++)
                {
                    int i = Index(x, y, z);
                    if (oldSky[k] != skyLight[i] || oldBlock[k] != blockLight[i]) MarkDirtyAround(x, y, z);
                }
            }
        }

        private void Propagate(byte[] light, BoundsInt region, int head, int tail, bool sky)
        {
            int strideY = SizeX * SizeZ;
            while (head < tail)
            {
                int i = lightQueue[head++ % lightQueue.Length];
                byte level = light[i];
                if (level <= 1) continue;
                int x = i % SizeX;
                int z = (i / SizeX) % SizeZ;
                int y = i / strideY;
                TrySpread(light, region, x - 1, y, z, level, false, sky, ref tail);
                TrySpread(light, region, x + 1, y, z, level, false, sky, ref tail);
                TrySpread(light, region, x, y, z - 1, level, false, sky, ref tail);
                TrySpread(light, region, x, y, z + 1, level, false, sky, ref tail);
                TrySpread(light, region, x, y + 1, z, level, false, sky, ref tail);
                TrySpread(light, region, x, y - 1, z, level, true, sky, ref tail);
            }
        }

        private void TrySpread(byte[] light, BoundsInt region, int x, int y, int z, byte level, bool down, bool sky, ref int tail)
        {
            if (x < region.xMin || x >= region.xMax || y < region.yMin || y >= region.yMax || z < region.zMin || z >= region.zMax) return;
            int i = Index(x, y, z);
            byte b = blocks[i];
            if (Blocks.IsOpaque(b)) return;
            int next = (sky && down && level == FullSkyLight) ? FullSkyLight : level - 1;
            if (b == (byte)BlockType.Leaves || b == (byte)BlockType.Water) next -= 1;
            if (next <= light[i]) return;
            light[i] = (byte)next;
            Enqueue(i, ref tail);
        }

        private void Enqueue(int index, ref int tail)
        {
            lightQueue[tail++ % lightQueue.Length] = index;
        }

        // ---------- chunks ----------

        private static int ChunkIndex(int cx, int cy, int cz) => cx + ChunksX * (cz + ChunksZ * cy);

        private void MarkDirtyAround(int x, int y, int z)
        {
            int cx = x >> 4, cy = y >> 4, cz = z >> 4;
            MarkChunkDirty(cx, cy, cz);
            int lx = x & 15, ly = y & 15, lz = z & 15;
            if (lx == 0) MarkChunkDirty(cx - 1, cy, cz);
            if (lx == 15) MarkChunkDirty(cx + 1, cy, cz);
            if (ly == 0) MarkChunkDirty(cx, cy - 1, cz);
            if (ly == 15) MarkChunkDirty(cx, cy + 1, cz);
            if (lz == 0) MarkChunkDirty(cx, cy, cz - 1);
            if (lz == 15) MarkChunkDirty(cx, cy, cz + 1);
        }

        private void MarkChunkDirty(int cx, int cy, int cz)
        {
            if ((uint)cx >= ChunksX || (uint)cy >= ChunksY || (uint)cz >= ChunksZ) return;
            dirtyChunks.Add(ChunkIndex(cx, cy, cz));
        }

        /// <summary>Indices of chunks that contain at least one non-air block.</summary>
        public List<Vector3Int> FindOccupiedChunks()
        {
            var occupied = new List<Vector3Int>();
            for (int cy = 0; cy < ChunksY; cy++)
            for (int cz = 0; cz < ChunksZ; cz++)
            for (int cx = 0; cx < ChunksX; cx++)
            {
                if (ChunkHasBlocks(cx, cy, cz)) occupied.Add(new Vector3Int(cx, cy, cz));
            }
            return occupied;
        }

        private bool ChunkHasBlocks(int cx, int cy, int cz)
        {
            int x0 = cx * ChunkSize, y0 = cy * ChunkSize, z0 = cz * ChunkSize;
            for (int y = y0; y < y0 + ChunkSize; y++)
            for (int z = z0; z < z0 + ChunkSize; z++)
            {
                int row = Index(x0, y, z);
                for (int x = 0; x < ChunkSize; x++)
                {
                    if (blocks[row + x] != 0) return true;
                }
            }
            return false;
        }

        public void BuildChunk(Vector3Int c)
        {
            int index = ChunkIndex(c.x, c.y, c.z);
            Chunk chunk = chunks[index];
            ChunkMeshData data = mesher.Build(c.x, c.y, c.z);
            if (data.IsEmpty)
            {
                if (chunk != null) chunk.Clear();
                return;
            }
            if (chunk == null)
            {
                chunk = new Chunk(c, transform, opaqueMaterial, waterMaterial);
                chunks[index] = chunk;
            }
            chunk.Apply(data);
        }

        private void LateUpdate()
        {
            if (pendingLightRegions.Count > 0)
            {
                foreach (int r in pendingLightRegions) ComputeRegionLighting(lightRegions[r], true);
                pendingLightRegions.Clear();
            }
            if (dirtyChunks.Count == 0) return;
            dirtyBuffer.Clear();
            dirtyBuffer.AddRange(dirtyChunks);
            dirtyChunks.Clear();
            foreach (int index in dirtyBuffer)
            {
                int cx = index % ChunksX;
                int cz = (index / ChunksX) % ChunksZ;
                int cy = index / (ChunksX * ChunksZ);
                BuildChunk(new Vector3Int(cx, cy, cz));
            }
        }

        // ---------- queries ----------

        /// <summary>Voxel DDA. Hits anything that isn't air or water.</summary>
        public bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out VoxelHit hit)
        {
            hit = default;
            direction.Normalize();
            int x = Mathf.FloorToInt(origin.x);
            int y = Mathf.FloorToInt(origin.y);
            int z = Mathf.FloorToInt(origin.z);
            int stepX = direction.x > 0 ? 1 : -1;
            int stepY = direction.y > 0 ? 1 : -1;
            int stepZ = direction.z > 0 ? 1 : -1;
            float tDeltaX = direction.x != 0 ? Mathf.Abs(1f / direction.x) : float.MaxValue;
            float tDeltaY = direction.y != 0 ? Mathf.Abs(1f / direction.y) : float.MaxValue;
            float tDeltaZ = direction.z != 0 ? Mathf.Abs(1f / direction.z) : float.MaxValue;
            float tMaxX = direction.x != 0 ? ((stepX > 0 ? (x + 1 - origin.x) : (origin.x - x)) * tDeltaX) : float.MaxValue;
            float tMaxY = direction.y != 0 ? ((stepY > 0 ? (y + 1 - origin.y) : (origin.y - y)) * tDeltaY) : float.MaxValue;
            float tMaxZ = direction.z != 0 ? ((stepZ > 0 ? (z + 1 - origin.z) : (origin.z - z)) * tDeltaZ) : float.MaxValue;
            Vector3Int normal = Vector3Int.zero;
            float t = 0f;
            while (t <= maxDistance)
            {
                byte b = GetBlock(x, y, z);
                if (b != 0 && b != (byte)BlockType.Water)
                {
                    hit = new VoxelHit { Cell = new Vector3Int(x, y, z), Normal = normal, Distance = t, Block = b };
                    return true;
                }
                if (tMaxX < tMaxY && tMaxX < tMaxZ)
                {
                    x += stepX; t = tMaxX; tMaxX += tDeltaX; normal = new Vector3Int(-stepX, 0, 0);
                }
                else if (tMaxY < tMaxZ)
                {
                    y += stepY; t = tMaxY; tMaxY += tDeltaY; normal = new Vector3Int(0, -stepY, 0);
                }
                else
                {
                    z += stepZ; t = tMaxZ; tMaxZ += tDeltaZ; normal = new Vector3Int(0, 0, -stepZ);
                }
            }
            return false;
        }

        /// <summary>True if any solid block overlaps the box.</summary>
        public bool BoxOverlapsSolid(Vector3 min, Vector3 max)
        {
            int x0 = Mathf.FloorToInt(min.x), x1 = Mathf.FloorToInt(max.x - 1e-4f);
            int y0 = Mathf.FloorToInt(min.y), y1 = Mathf.FloorToInt(max.y - 1e-4f);
            int z0 = Mathf.FloorToInt(min.z), z1 = Mathf.FloorToInt(max.z - 1e-4f);
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                if (IsSolid(x, y, z)) return true;
            }
            return false;
        }

        public bool BoxTouchesWater(Vector3 min, Vector3 max)
        {
            int x0 = Mathf.FloorToInt(min.x), x1 = Mathf.FloorToInt(max.x);
            int y0 = Mathf.FloorToInt(min.y), y1 = Mathf.FloorToInt(max.y);
            int z0 = Mathf.FloorToInt(min.z), z1 = Mathf.FloorToInt(max.z);
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                if (GetBlock(x, y, z) == (byte)BlockType.Water) return true;
            }
            return false;
        }
    }
}
