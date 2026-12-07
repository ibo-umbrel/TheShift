using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheShift.World
{
    /// <summary>
    /// The continuous world of the climb. It holds the block regions of the loaded levels (at most the previous and
    /// the current one once a load has finished) and answers every block query in world coordinates across them.
    /// Edits go through SetBlock so meshes, lighting and listeners stay in step.
    /// </summary>
    public sealed class GameWorld : MonoBehaviour, IVoxelSource
    {
        public static GameWorld Instance { get; private set; }

        /// <summary>The first levels are built and the climb can begin.</summary>
        public bool Ready { get; private set; }

        /// <summary>Progress of the first build, 0 to 1, for the title's loading bar.</summary>
        public float BuildProgress { get; private set; }

        public Material OpaqueMaterial { get; private set; }
        public Material CutoutMaterial { get; private set; }
        public Material WaterMaterial { get; private set; }

        /// <summary>The level whose climb is under way.</summary>
        public LevelRegion Current { get; private set; }

        /// <summary>The current level's layout, in world coordinates.</summary>
        public WorldLayout Layout => Current?.Layout;

        public int CurrentLevel => Current != null ? Current.Level : Levels.Current;

        /// <summary>Every region, loaded or still loading, oldest first.</summary>
        public IReadOnlyList<LevelRegion> Regions => _regions;

        /// <summary>The level being streamed in, or 0.</summary>
        public int LoadingLevel { get; private set; }

        public event Action<Vector3Int, BlockType, BlockType> BlockChanged;
        public event Action<LevelRegion> RegionActivated;
        public event Action<LevelRegion> RegionUnloading;

        private readonly List<LevelRegion> _regions = new List<LevelRegion>();
        private readonly ChunkMesher _mesher = new ChunkMesher();
        private readonly List<(LevelRegion region, LevelRegion.Chunk chunk)> _dirty = new List<(LevelRegion, LevelRegion.Chunk)>();

        private void Awake()
        {
            Instance = this;
        }

        public void Initialise()
        {
            Shader.SetGlobalTexture("_ShiftBlockTex", BlockTextureFactory.CreateBlockArray());
            Shader.SetGlobalTexture("_ShiftCrackTex", BlockTextureFactory.CreateCrackArray());

            OpaqueMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftVoxel")) { name = "Voxel" };
            CutoutMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftVoxelCutout")) { name = "VoxelCutout" };
            WaterMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftWater")) { name = "Water" };
            OpaqueMaterial.enableInstancing = false;
        }

        // ---------------------------------------------------------------- loading and unloading

        /// <summary>
        /// Builds the current level and the one before it (its start stands on that level's summit), then marks the
        /// world ready. Used when the scene loads; generation runs at once, meshing is spread over frames.
        /// </summary>
        public IEnumerator BuildInitial(int currentLevel, float frameBudgetSeconds)
        {
            int first = Mathf.Max(Levels.First, currentLevel - 1);
            int count = currentLevel - first + 1;
            for (int level = first; level <= currentLevel; level++)
            {
                LevelDefinition definition = LevelCatalog.Get(level);
                if (definition == null)
                {
                    Debug.LogError($"[TheShift] No level {level} in the catalog");
                    continue;
                }
                int index = level - first;
                IEnumerator load = LoadRegion(definition, frameBudgetSeconds, true, p => BuildProgress = (index + p) / count);
                while (load.MoveNext())
                {
                    yield return load.Current;
                }
            }
            SetCurrent(currentLevel);
            Ready = true;
            BuildProgress = 1f;
        }

        /// <summary>
        /// Streams a level in while the game keeps running: generation and meshing are both cut into steps that stay
        /// inside the frame budget. The region stays hidden and out of block queries until it is complete.
        /// </summary>
        public IEnumerator StreamIn(LevelDefinition definition, float frameBudgetSeconds)
        {
            LoadingLevel = definition.number;
            IEnumerator load = LoadRegion(definition, frameBudgetSeconds, false, null);
            while (load.MoveNext())
            {
                yield return load.Current;
            }
            LoadingLevel = 0;
        }

        private IEnumerator LoadRegion(LevelDefinition definition, float frameBudgetSeconds, bool generateAtOnce, Action<float> progress)
        {
            if (RegionOf(definition.number) != null)
            {
                yield break;
            }
            float frameStart = Time.realtimeSinceStartup;
            var region = new LevelRegion(definition, transform);
            _regions.Add(region);
            _regions.Sort((a, b) => a.Level.CompareTo(b.Level));
            Vector3Int size = definition.RegionSize;
            region.Volume = new VoxelVolume(size.x, size.y, size.z);
            var generator = new WorldGenerator(region.Volume, GameConfig.WorldSeed, definition)
            {
                OccupiedByEarlierLevels = (x, y, z) => IsHeldByOtherRegion(region, x, y, z)
            };
            if (generateAtOnce)
            {
                region.Layout = generator.Generate();
            }
            else
            {
                foreach (object _ in generator.GenerateSteps())
                {
                    if (Time.realtimeSinceStartup - frameStart > frameBudgetSeconds)
                    {
                        yield return null;
                        frameStart = Time.realtimeSinceStartup;
                    }
                }
                region.Layout = generator.Result;
            }
            region.Layout.Translate(region.Origin);
            region.Progress = 0.3f;
            progress?.Invoke(region.Progress);

            int cs = region.ChunkSize;
            region.ChunksX = Mathf.CeilToInt((float)size.x / cs);
            region.ChunksY = Mathf.CeilToInt((float)size.y / cs);
            region.ChunksZ = Mathf.CeilToInt((float)size.z / cs);
            region.Chunks = new LevelRegion.Chunk[region.ChunksX, region.ChunksY, region.ChunksZ];
            int total = region.ChunksX * region.ChunksY * region.ChunksZ;
            int done = 0;
            for (int cy = 0; cy < region.ChunksY; cy++)
            {
                for (int cz = 0; cz < region.ChunksZ; cz++)
                {
                    for (int cx = 0; cx < region.ChunksX; cx++)
                    {
                        if (Time.realtimeSinceStartup - frameStart > frameBudgetSeconds)
                        {
                            yield return null;
                            frameStart = Time.realtimeSinceStartup;
                        }
                        BuildChunk(region, cx, cy, cz);
                        done++;
                        region.Progress = 0.3f + 0.7f * done / total;
                        progress?.Invoke(region.Progress);
                    }
                }
            }
            region.Progress = 1f;
            progress?.Invoke(1f);
            region.Active = true;
            region.Root.gameObject.SetActive(true);
            region.Dressing.gameObject.SetActive(true);
            Debug.Log($"[TheShift] Level {definition.number} streamed in at {region.Origin}: {CountMeshVertices(region)} vertices, {region.Volume.Emitters.Count} glowing blocks");
            RegionActivated?.Invoke(region);
        }

        /// <summary>True when another loaded region already has a block in this world cell.</summary>
        private bool IsHeldByOtherRegion(LevelRegion except, int x, int y, int z)
        {
            foreach (var other in _regions)
            {
                if (other != except && other.Active && other.ContainsWorld(x, y, z) && other.GetWorld(x, y, z) != BlockType.Air)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Makes a loaded level the one being climbed.</summary>
        public void SetCurrent(int level)
        {
            LevelRegion region = RegionOf(level);
            if (region != null)
            {
                Current = region;
            }
        }

        /// <summary>Removes a level's blocks, meshes and scenery, a few chunks per frame.</summary>
        public IEnumerator Unload(int level, float frameBudgetSeconds)
        {
            LevelRegion region = RegionOf(level);
            if (region == null || region == Current)
            {
                yield break;
            }
            RegionUnloading?.Invoke(region);
            // Out of every query at once, then taken apart over a few frames.
            region.Active = false;
            _regions.Remove(region);
            _dirty.RemoveAll(d => d.region == region);
            region.Root.gameObject.SetActive(false);
            region.Dressing.gameObject.SetActive(false);
            float frameStart = Time.realtimeSinceStartup;
            foreach (var chunk in region.Chunks)
            {
                if (chunk == null)
                {
                    continue;
                }
                DestroyMesh(chunk.Opaque);
                DestroyMesh(chunk.Cutout);
                DestroyMesh(chunk.Water);
                if (Time.realtimeSinceStartup - frameStart > frameBudgetSeconds)
                {
                    yield return null;
                    frameStart = Time.realtimeSinceStartup;
                }
            }
            Destroy(region.Root.gameObject);
            Destroy(region.Dressing.gameObject);
            region.Volume = null;
            Debug.Log($"[TheShift] Level {level} unloaded");
        }

        private static void DestroyMesh(Mesh mesh)
        {
            if (mesh != null)
            {
                Destroy(mesh);
            }
        }

        public LevelRegion RegionOf(int level)
        {
            foreach (var region in _regions)
            {
                if (region.Level == level)
                {
                    return region;
                }
            }
            return null;
        }

        /// <summary>Levels whose blocks are in the world right now, oldest first, e.g. "1,2".</summary>
        public string ActiveLevelList()
        {
            var parts = new List<string>();
            foreach (var region in _regions)
            {
                if (region.Active)
                {
                    parts.Add(region.Level.ToString());
                }
            }
            return string.Join(",", parts);
        }

        public int ActiveRegionCount
        {
            get
            {
                int n = 0;
                foreach (var region in _regions)
                {
                    if (region.Active)
                    {
                        n++;
                    }
                }
                return n;
            }
        }

        // ---------------------------------------------------------------- meshing

        private void BuildChunk(LevelRegion region, int cx, int cy, int cz)
        {
            int cs = region.ChunkSize;
            VoxelVolume volume = region.Volume;
            var origin = new Vector3Int(cx * cs, cy * cs, cz * cs);
            var size = new Vector3Int(Mathf.Min(cs, volume.SizeX - origin.x), Mathf.Min(cs, volume.SizeY - origin.y), Mathf.Min(cs, volume.SizeZ - origin.z));
            LevelRegion.Chunk chunk = region.Chunks[cx, cy, cz];
            if (chunk == null)
            {
                if (origin.y > volume.MaxSolidY + 1)
                {
                    return;
                }
                chunk = new LevelRegion.Chunk { Origin = origin };
                region.Chunks[cx, cy, cz] = chunk;
            }
            _mesher.Build(volume, origin, size);
            ApplyLayer(region, chunk, ref chunk.Opaque, _mesher.Opaque, "Opaque", OpaqueMaterial, ShadowCastingMode.On);
            ApplyLayer(region, chunk, ref chunk.Cutout, _mesher.Cutout, "Plants", CutoutMaterial, ShadowCastingMode.Off);
            ApplyLayer(region, chunk, ref chunk.Water, _mesher.Water, "Water", WaterMaterial, ShadowCastingMode.Off);
            chunk.Dirty = false;
        }

        private void ApplyLayer(LevelRegion region, LevelRegion.Chunk chunk, ref Mesh mesh, MeshLayer layer, string name, Material material, ShadowCastingMode shadows)
        {
            if (layer.VertexCount == 0 && mesh == null)
            {
                return;
            }
            if (chunk.Root == null)
            {
                chunk.Root = new GameObject($"Chunk {chunk.Origin}");
                chunk.Root.transform.SetParent(region.Root, false);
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

        private void LateUpdate()
        {
            if (_dirty.Count == 0)
            {
                return;
            }
            // Rebuild edited chunks right away so feedback is instant.
            for (int i = 0; i < _dirty.Count; i++)
            {
                var (region, chunk) = _dirty[i];
                int cs = region.ChunkSize;
                BuildChunk(region, chunk.Origin.x / cs, chunk.Origin.y / cs, chunk.Origin.z / cs);
            }
            _dirty.Clear();
        }

        // ---------------------------------------------------------------- block queries (world coordinates)

        public BlockType Get(int x, int y, int z)
        {
            // Newest first: where two regions' boxes overlap, the later level's blocks win.
            for (int i = _regions.Count - 1; i >= 0; i--)
            {
                LevelRegion region = _regions[i];
                if (!region.Active)
                {
                    continue;
                }
                BlockType b = region.GetWorld(x, y, z);
                if (b != BlockType.Air)
                {
                    return b;
                }
            }
            return BlockType.Air;
        }

        public BlockType GetBlock(Vector3Int p)
        {
            return Get(p.x, p.y, p.z);
        }

        public bool IsSolid(int x, int y, int z)
        {
            return Blocks.IsSolid(Get(x, y, z));
        }

        public bool IsOpaque(int x, int y, int z)
        {
            return Blocks.IsOpaque(Get(x, y, z));
        }

        /// <summary>Inside a loaded region, where blocks can be placed.</summary>
        public bool InBounds(Vector3Int p)
        {
            foreach (var region in _regions)
            {
                if (region.Active && region.ContainsWorld(p.x, p.y, p.z))
                {
                    return true;
                }
            }
            return false;
        }

        public int TopSolidY(int x, int z, int fromY)
        {
            int best = int.MinValue;
            foreach (var region in _regions)
            {
                if (!region.Active)
                {
                    continue;
                }
                VoxelVolume v = region.Volume;
                int lx = x - region.Origin.x;
                int lz = z - region.Origin.z;
                if ((uint)lx >= (uint)v.SizeX || (uint)lz >= (uint)v.SizeZ)
                {
                    continue;
                }
                for (int ly = Mathf.Min(fromY - region.Origin.y, v.SizeY - 1); ly >= 0; ly--)
                {
                    if (v.IsSolid(lx, ly, lz))
                    {
                        best = Mathf.Max(best, ly + region.Origin.y);
                        break;
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// The height below which a drop at this spot is a fall into the clouds. It is the fixed fall line, below the
        /// lowest level, wherever any loaded block lies under the spot (the drop may still land on it); over open air
        /// it rises to just below the current level, so a fall off a high level begins without a long wait.
        /// </summary>
        public float FallLineAt(Vector3 position)
        {
            float line = GameConfig.FallLineY;
            if (Current == null)
            {
                return line;
            }
            float levelLine = Current.Origin.y + GameConfig.FallLineY;
            if (levelLine <= line || position.y >= levelLine)
            {
                return line;
            }
            int x = Mathf.FloorToInt(position.x);
            int z = Mathf.FloorToInt(position.z);
            // The body is 0.6 wide: any block under its corners could still catch it.
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (TopSolidY(x + dx, z + dz, Mathf.FloorToInt(position.y)) != int.MinValue)
                    {
                        return line;
                    }
                }
            }
            return levelLine;
        }

        public bool SetBlock(Vector3Int p, BlockType type)
        {
            LevelRegion target = RegionForEdit(p, type);
            if (target == null)
            {
                return false;
            }
            VoxelVolume volume = target.Volume;
            Vector3Int local = target.ToLocal(p.x, p.y, p.z);
            BlockType old = volume.Get(local);
            if (old == type)
            {
                return false;
            }
            volume.SetRaw(local.x, local.y, local.z, type);
            if (Blocks.IsEmitter(old))
            {
                volume.Emitters.Remove(local);
            }
            if (Blocks.IsEmitter(type))
            {
                volume.Emitters.Add(local);
            }
            if (type != BlockType.Air && local.y > volume.MaxSolidY)
            {
                volume.MaxSolidY = local.y;
            }
            volume.InvalidateVisibility(local, 6);

            // Plants resting on a removed block go with it.
            if (type == BlockType.Air)
            {
                var above = local + Vector3Int.up;
                if (Blocks.Get(volume.Get(above)).Shape == BlockShape.Cross && volume.Get(above) != BlockType.Vine && volume.Get(above) != BlockType.Icicle)
                {
                    volume.SetRaw(above.x, above.y, above.z, BlockType.Air);
                }
                var below = local + Vector3Int.down;
                int k = 0;
                while ((volume.Get(below) == BlockType.Vine || volume.Get(below) == BlockType.Icicle) && k < 12)
                {
                    volume.SetRaw(below.x, below.y, below.z, BlockType.Air);
                    below += Vector3Int.down;
                    k++;
                }
            }

            int radius = (Blocks.IsEmitter(old) || Blocks.IsEmitter(type)) ? Mathf.CeilToInt(GameConfig.BlockLightRadius) : 1;
            MarkDirtyAround(target, local, radius);
            BlockChanged?.Invoke(p, old, type);
            return true;
        }

        /// <summary>
        /// The region an edit belongs to: the one holding a block there (mining, or replacing a plant or water), else
        /// the newest region whose box contains the cell.
        /// </summary>
        private LevelRegion RegionForEdit(Vector3Int p, BlockType type)
        {
            for (int i = _regions.Count - 1; i >= 0; i--)
            {
                LevelRegion region = _regions[i];
                if (region.Active && region.ContainsWorld(p.x, p.y, p.z) && region.GetWorld(p.x, p.y, p.z) != BlockType.Air)
                {
                    return region;
                }
            }
            if (type == BlockType.Air)
            {
                return null;
            }
            for (int i = _regions.Count - 1; i >= 0; i--)
            {
                LevelRegion region = _regions[i];
                if (region.Active && region.ContainsWorld(p.x, p.y, p.z))
                {
                    return region;
                }
            }
            return null;
        }

        private void MarkDirtyAround(LevelRegion region, Vector3Int p, int radius)
        {
            int cs = region.ChunkSize;
            int x0 = Mathf.Max(0, (p.x - radius) / cs);
            int x1 = Mathf.Min(region.ChunksX - 1, (p.x + radius) / cs);
            int y0 = Mathf.Max(0, (p.y - radius) / cs);
            int y1 = Mathf.Min(region.ChunksY - 1, (p.y + radius) / cs);
            int z0 = Mathf.Max(0, (p.z - radius) / cs);
            int z1 = Mathf.Min(region.ChunksZ - 1, (p.z + radius) / cs);
            for (int cx = x0; cx <= x1; cx++)
            {
                for (int cy = y0; cy <= y1; cy++)
                {
                    for (int cz = z0; cz <= z1; cz++)
                    {
                        LevelRegion.Chunk c = region.Chunks[cx, cy, cz];
                        if (c == null)
                        {
                            c = new LevelRegion.Chunk { Origin = new Vector3Int(cx * cs, cy * cs, cz * cs) };
                            region.Chunks[cx, cy, cz] = c;
                        }
                        if (!c.Dirty)
                        {
                            c.Dirty = true;
                            _dirty.Add((region, c));
                        }
                    }
                }
            }
        }

        // ---------------------------------------------------------------- statistics

        public int CountMeshVertices()
        {
            int total = 0;
            foreach (var region in _regions)
            {
                if (region.Active)
                {
                    total += CountMeshVertices(region);
                }
            }
            return total;
        }

        private static int CountMeshVertices(LevelRegion region)
        {
            int total = 0;
            foreach (var c in region.Chunks)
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

        public int CountEmitters()
        {
            int total = 0;
            foreach (var region in _regions)
            {
                if (region.Active)
                {
                    total += region.Volume.Emitters.Count;
                }
            }
            return total;
        }
    }
}
