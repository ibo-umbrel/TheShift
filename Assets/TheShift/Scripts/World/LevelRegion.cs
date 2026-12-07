using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// The blocks of one level: its own volume, placed in the continuous world at Origin, with its chunk meshes and
    /// the scenery that belongs to it (waterfalls, creatures, distant islands). GameWorld streams regions in and out.
    /// </summary>
    public sealed class LevelRegion
    {
        internal sealed class Chunk
        {
            public Vector3Int Origin;
            public GameObject Root;
            public Mesh Opaque;
            public Mesh Cutout;
            public Mesh Water;
            public bool Dirty;
        }

        public LevelDefinition Definition { get; }
        public int Level => Definition.number;
        public Vector3Int Origin { get; }
        public VoxelVolume Volume { get; internal set; }
        public WorldLayout Layout { get; internal set; }
        public int ChunkSize { get; }

        /// <summary>Blocks, meshes and scenery parent. Hidden until the region is fully built.</summary>
        public Transform Root { get; }

        /// <summary>Scenery that belongs to this level and goes when it unloads.</summary>
        public Transform Dressing { get; }

        /// <summary>Fully generated and meshed: it answers block queries, collides and is drawn.</summary>
        public bool Active { get; internal set; }

        /// <summary>Generation and meshing progress while it loads, 0 to 1.</summary>
        public float Progress { get; internal set; }

        internal Chunk[,,] Chunks;
        internal int ChunksX;
        internal int ChunksY;
        internal int ChunksZ;

        internal LevelRegion(LevelDefinition definition, Transform parent)
        {
            Definition = definition;
            Origin = definition.Origin;
            ChunkSize = definition.ChunkSize;
            var root = new GameObject($"Level {definition.number} · {definition.name}");
            root.transform.SetParent(parent, false);
            root.transform.position = Origin;
            root.SetActive(false);
            Root = root.transform;
            var dressing = new GameObject("Scenery");
            dressing.transform.SetParent(parent, false);
            dressing.SetActive(false);
            Dressing = dressing.transform;
        }

        /// <summary>The cell of this region's volume at a world position.</summary>
        public Vector3Int ToLocal(int x, int y, int z)
        {
            return new Vector3Int(x - Origin.x, y - Origin.y, z - Origin.z);
        }

        public bool ContainsWorld(int x, int y, int z)
        {
            return Volume != null && Volume.InBounds(x - Origin.x, y - Origin.y, z - Origin.z);
        }

        public BlockType GetWorld(int x, int y, int z)
        {
            return Volume.Get(x - Origin.x, y - Origin.y, z - Origin.z);
        }

        /// <summary>World-space bounds of the region's box.</summary>
        public Bounds WorldBounds
        {
            get
            {
                Vector3 size = Definition.RegionSize;
                return new Bounds(Origin + size * 0.5f, size);
            }
        }
    }
}
