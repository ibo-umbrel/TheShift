using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// A box of blocks. Each level of the climb is one volume (its region); distant scenery islands are small volumes
    /// of their own.
    /// Also holds the cached lighting data the mesher reads.
    /// </summary>
    public sealed class VoxelVolume : IVoxelSource
    {
        public const byte UnknownVisibility = 255;

        public readonly int SizeX;
        public readonly int SizeY;
        public readonly int SizeZ;
        public readonly byte[] Data;

        /// <summary>Per-cell fraction of open sky (0..254), or 255 when not yet computed.</summary>
        public readonly byte[] SkyVisibility;

        public readonly List<Vector3Int> Emitters = new List<Vector3Int>();
        public int MaxSolidY;

        public VoxelVolume(int sizeX, int sizeY, int sizeZ)
        {
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            Data = new byte[sizeX * sizeY * sizeZ];
            SkyVisibility = new byte[Data.Length];
            ClearVisibility();
        }

        public void ClearVisibility()
        {
            for (int i = 0; i < SkyVisibility.Length; i++)
            {
                SkyVisibility[i] = UnknownVisibility;
            }
        }

        public int Index(int x, int y, int z)
        {
            return (y * SizeZ + z) * SizeX + x;
        }

        public bool InBounds(int x, int y, int z)
        {
            return (uint)x < (uint)SizeX && (uint)y < (uint)SizeY && (uint)z < (uint)SizeZ;
        }

        public BlockType Get(int x, int y, int z)
        {
            if ((uint)x >= (uint)SizeX || (uint)y >= (uint)SizeY || (uint)z >= (uint)SizeZ)
            {
                return BlockType.Air;
            }
            return (BlockType)Data[(y * SizeZ + z) * SizeX + x];
        }

        public BlockType Get(Vector3Int p)
        {
            return Get(p.x, p.y, p.z);
        }

        public bool IsOpaque(int x, int y, int z)
        {
            if ((uint)x >= (uint)SizeX || (uint)y >= (uint)SizeY || (uint)z >= (uint)SizeZ)
            {
                return false;
            }
            return Blocks.Defs[Data[(y * SizeZ + z) * SizeX + x]].Opaque;
        }

        public bool IsSolid(int x, int y, int z)
        {
            if ((uint)x >= (uint)SizeX || (uint)y >= (uint)SizeY || (uint)z >= (uint)SizeZ)
            {
                return false;
            }
            return Blocks.Defs[Data[(y * SizeZ + z) * SizeX + x]].Solid;
        }

        /// <summary>Raw write used during generation: no events, no cache invalidation.</summary>
        public void SetRaw(int x, int y, int z, BlockType type)
        {
            if ((uint)x >= (uint)SizeX || (uint)y >= (uint)SizeY || (uint)z >= (uint)SizeZ)
            {
                return;
            }
            Data[(y * SizeZ + z) * SizeX + x] = (byte)type;
        }

        public void RebuildEmittersAndHeight()
        {
            foreach (object _ in RebuildEmittersAndHeightSteps())
            {
            }
        }

        /// <summary>The same scan, pausing every few layers so it can run while the game keeps going.</summary>
        public IEnumerable<object> RebuildEmittersAndHeightSteps()
        {
            Emitters.Clear();
            MaxSolidY = 0;
            for (int y = 0; y < SizeY; y++)
            {
                if ((y & 3) == 3)
                {
                    yield return null;
                }
                for (int z = 0; z < SizeZ; z++)
                {
                    int row = (y * SizeZ + z) * SizeX;
                    for (int x = 0; x < SizeX; x++)
                    {
                        byte b = Data[row + x];
                        if (b == 0)
                        {
                            continue;
                        }
                        if (y > MaxSolidY)
                        {
                            MaxSolidY = y;
                        }
                        if (Blocks.IsEmitter((BlockType)b))
                        {
                            Emitters.Add(new Vector3Int(x, y, z));
                        }
                    }
                }
            }
        }

        /// <summary>Forget cached sky visibility around an edited cell so nearby faces relight on remesh.</summary>
        public void InvalidateVisibility(Vector3Int center, int radius)
        {
            int x0 = Mathf.Max(0, center.x - radius);
            int x1 = Mathf.Min(SizeX - 1, center.x + radius);
            int y0 = Mathf.Max(0, center.y - radius);
            int y1 = Mathf.Min(SizeY - 1, center.y + radius);
            int z0 = Mathf.Max(0, center.z - radius);
            int z1 = Mathf.Min(SizeZ - 1, center.z + radius);
            for (int y = y0; y <= y1; y++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    int row = (y * SizeZ + z) * SizeX;
                    for (int x = x0; x <= x1; x++)
                    {
                        SkyVisibility[row + x] = UnknownVisibility;
                    }
                }
            }
        }
    }
}
