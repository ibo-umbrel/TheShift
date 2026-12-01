using System.Collections.Generic;
using Dawnreach.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dawnreach.World
{
    /// <summary>Reusable vertex buffers for one chunk build.</summary>
    public class ChunkMeshData
    {
        public readonly List<Vector3> Positions = new List<Vector3>(8192);
        public readonly List<Vector3> Normals = new List<Vector3>(8192);
        public readonly List<Color32> Colors = new List<Color32>(8192);
        public readonly List<Vector4> Uv0 = new List<Vector4>(8192);
        public readonly List<Vector2> Uv1 = new List<Vector2>(8192);
        public readonly List<int> OpaqueTriangles = new List<int>(12288);
        public readonly List<int> WaterTriangles = new List<int>(1024);

        public bool IsEmpty => OpaqueTriangles.Count == 0 && WaterTriangles.Count == 0;

        public void Clear()
        {
            Positions.Clear();
            Normals.Clear();
            Colors.Clear();
            Uv0.Clear();
            Uv1.Clear();
            OpaqueTriangles.Clear();
            WaterTriangles.Clear();
        }
    }

    /// <summary>
    /// Turns a 16^3 chunk into a mesh: hidden faces culled, per-vertex ambient occlusion and smooth light.
    /// </summary>
    public class ChunkMesher
    {
        // Sway flags read by the voxel shader (uv0.w).
        public const float FlagNone = 0f;
        public const float FlagLeaves = 1f;
        public const float FlagPlant = 2f;
        public const float FlagHanging = 3f;

        private static readonly Vector3Int[] FaceNormals =
        {
            new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };

        // For each face: base corner, U axis, V axis. Cross(V, U) points out of the face (Unity winding).
        private static readonly Vector3Int[] FaceBase =
        {
            new Vector3Int(0, 1, 0), new Vector3Int(0, 0, 0),
            new Vector3Int(1, 0, 0), new Vector3Int(0, 0, 1),
            new Vector3Int(1, 0, 1), new Vector3Int(0, 0, 0)
        };

        private static readonly Vector3Int[] FaceU =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
            new Vector3Int(-1, 0, 0), new Vector3Int(1, 0, 0)
        };

        private static readonly Vector3Int[] FaceV =
        {
            new Vector3Int(0, 0, 1), new Vector3Int(1, 0, 0),
            new Vector3Int(0, 1, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, 1, 0), new Vector3Int(0, 1, 0)
        };

        // Corner order p0..p3 as (u, v) in {0,1}.
        private static readonly int[] CornerU = { 0, 0, 1, 1 };
        private static readonly int[] CornerV = { 0, 1, 1, 0 };

        private static readonly byte[] AoLevels = { 118, 160, 205, 255 };

        private readonly VoxelWorld world;
        private readonly ChunkMeshData data = new ChunkMeshData();
        private readonly int[] ao = new int[4];
        private readonly Vector2[] cornerLight = new Vector2[4];

        public ChunkMesher(VoxelWorld world)
        {
            this.world = world;
        }

        public ChunkMeshData Build(int cx, int cy, int cz)
        {
            data.Clear();
            int x0 = cx * VoxelWorld.ChunkSize;
            int y0 = cy * VoxelWorld.ChunkSize;
            int z0 = cz * VoxelWorld.ChunkSize;
            for (int y = y0; y < y0 + VoxelWorld.ChunkSize; y++)
            for (int z = z0; z < z0 + VoxelWorld.ChunkSize; z++)
            for (int x = x0; x < x0 + VoxelWorld.ChunkSize; x++)
            {
                byte b = world.GetBlock(x, y, z);
                if (b == 0) continue;
                BlockInfo info = Blocks.Get(b);
                switch (info.Shape)
                {
                    case BlockShape.Cube:
                        AddCube(x, y, z, b, info, x0, y0, z0);
                        break;
                    case BlockShape.Cross:
                        AddCross(x, y, z, b, info, x0, y0, z0);
                        break;
                    case BlockShape.Liquid:
                        AddLiquid(x, y, z, x0, y0, z0);
                        break;
                }
            }
            return data;
        }

        private static Color32 BlockTint(int x, int y, int z, byte b)
        {
            float jitter = (Noise.Hash01(x, y, z, 17) - 0.5f) * 0.08f;
            float r = 1f + jitter, g = 1f + jitter, bl = 1f + jitter;
            if (b == (byte)BlockType.Grass || b == (byte)BlockType.Leaves || b == (byte)BlockType.TallGrass)
            {
                // Broad patches of warmer and cooler green across the islands.
                float patch = Noise.Value2D(x * 0.07f, z * 0.07f, 5) - 0.5f;
                r += patch * 0.28f;
                g += patch * 0.06f;
                bl -= patch * 0.2f;
            }
            return new Color32((byte)Mathf.Clamp(r * 220f, 0, 255), (byte)Mathf.Clamp(g * 220f, 0, 255), (byte)Mathf.Clamp(bl * 220f, 0, 255), 255);
        }

        private bool OccludesAo(int x, int y, int z) => Blocks.IsSolid(world.GetBlock(x, y, z));

        private void AddCube(int x, int y, int z, byte b, BlockInfo info, int x0, int y0, int z0)
        {
            Color32 tint = BlockTint(x, y, z, b);
            float flags = b == (byte)BlockType.Leaves ? FlagLeaves : FlagNone;
            for (int face = 0; face < 6; face++)
            {
                Vector3Int n = FaceNormals[face];
                byte neighbour = world.GetBlock(x + n.x, y + n.y, z + n.z);
                if (Blocks.IsOpaque(neighbour)) continue;
                if (neighbour == b && info.AlphaClip) continue;
                // Islands never need their faces against the world floor or ceiling.
                if (!VoxelWorld.InBounds(x + n.x, y + n.y, z + n.z) && n.y != 0) continue;

                int layer = face == 0 ? info.TopLayer : (face == 1 ? info.BottomLayer : info.SideLayer);
                AddFace(x, y, z, face, layer, tint, flags, info.Emission, x0, y0, z0, true, 0f);
            }
        }

        private void AddFace(int x, int y, int z, int face, int layer, Color32 tint, float flags, float emission,
            int x0, int y0, int z0, bool opaque, float topInset)
        {
            Vector3Int n = FaceNormals[face];
            Vector3Int u = FaceU[face];
            Vector3Int v = FaceV[face];
            Vector3Int b = FaceBase[face];
            int fx = x + n.x, fy = y + n.y, fz = z + n.z;

            for (int corner = 0; corner < 4; corner++)
            {
                int su = CornerU[corner] == 0 ? -1 : 1;
                int sv = CornerV[corner] == 0 ? -1 : 1;
                bool side1 = OccludesAo(fx + u.x * su, fy + u.y * su, fz + u.z * su);
                bool side2 = OccludesAo(fx + v.x * sv, fy + v.y * sv, fz + v.z * sv);
                bool cornerSolid = OccludesAo(fx + u.x * su + v.x * sv, fy + u.y * su + v.y * sv, fz + u.z * su + v.z * sv);
                ao[corner] = (side1 && side2) ? 0 : 3 - ((side1 ? 1 : 0) + (side2 ? 1 : 0) + (cornerSolid ? 1 : 0));

                // Smooth light: average the open cells touching this corner in front of the face.
                float sky = world.GetSkyLight(fx, fy, fz);
                float blk = world.GetBlockLight(fx, fy, fz);
                int count = 1;
                if (!side1)
                {
                    sky += world.GetSkyLight(fx + u.x * su, fy + u.y * su, fz + u.z * su);
                    blk += world.GetBlockLight(fx + u.x * su, fy + u.y * su, fz + u.z * su);
                    count++;
                }
                if (!side2)
                {
                    sky += world.GetSkyLight(fx + v.x * sv, fy + v.y * sv, fz + v.z * sv);
                    blk += world.GetBlockLight(fx + v.x * sv, fy + v.y * sv, fz + v.z * sv);
                    count++;
                }
                if (!cornerSolid && !(side1 && side2))
                {
                    sky += world.GetSkyLight(fx + u.x * su + v.x * sv, fy + u.y * su + v.y * sv, fz + u.z * su + v.z * sv);
                    blk += world.GetBlockLight(fx + u.x * su + v.x * sv, fy + u.y * su + v.y * sv, fz + u.z * su + v.z * sv);
                    count++;
                }
                cornerLight[corner] = new Vector2(sky / (count * 15f), Mathf.Max(blk / (count * 15f), emission > 0f ? 1f : 0f));
            }

            // Texture variation: rotate tops, mirror sides, chosen per block so repeats are hard to spot.
            uint hash = Noise.Hash((int)x, (int)y, (int)z, 99 + face);
            int rotation = face <= 1 ? (int)(hash & 3) : 0;
            bool mirror = face > 1 && ((hash >> 2) & 1) == 1;

            int start = data.Positions.Count;
            Vector3 origin = new Vector3(x - x0, y - y0, z - z0);
            for (int corner = 0; corner < 4; corner++)
            {
                int cu = CornerU[corner];
                int cv = CornerV[corner];
                Vector3 p = origin + (Vector3)b + (Vector3)(u * cu) + (Vector3)(v * cv);
                if (topInset > 0f && p.y - origin.y > 0.99f) p.y -= topInset;
                data.Positions.Add(p);
                data.Normals.Add(n);
                Color32 c = tint;
                c.a = AoLevels[ao[corner]];
                data.Colors.Add(c);

                float tu = cu, tv = cv;
                if (mirror) tu = 1f - tu;
                for (int r = 0; r < rotation; r++)
                {
                    float t = tu;
                    tu = tv;
                    tv = 1f - t;
                }
                float cornerFlags = flags;
                // Packed as flags + 4 * emission tenths; the shader unpacks both.
                if (emission > 0f) cornerFlags += Mathf.Round(emission * 10f) * 4f;
                data.Uv0.Add(new Vector4(tu, tv, layer, cornerFlags));
                data.Uv1.Add(cornerLight[corner]);
            }

            List<int> tris = opaque ? data.OpaqueTriangles : data.WaterTriangles;
            // Flip the diagonal so ambient occlusion interpolates without a visible seam.
            if (ao[0] + ao[2] >= ao[1] + ao[3])
            {
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
            }
            else
            {
                tris.Add(start + 1); tris.Add(start + 2); tris.Add(start + 3);
                tris.Add(start + 1); tris.Add(start + 3); tris.Add(start);
            }
        }

        private void AddCross(int x, int y, int z, byte b, BlockInfo info, int x0, int y0, int z0)
        {
            Color32 tint = BlockTint(x, y, z, b);
            tint.a = 255;
            Vector2 light = new Vector2(world.GetSkyLight(x, y, z) / 15f, world.GetBlockLight(x, y, z) / 15f);
            float jitterX = (Noise.Hash01(x, y, z, 3) - 0.5f) * 0.3f;
            float jitterZ = (Noise.Hash01(x, y, z, 4) - 0.5f) * 0.3f;
            float height = b == (byte)BlockType.TallGrass ? 0.7f + Noise.Hash01(x, y, z, 5) * 0.4f : 1f;
            float flag = b == (byte)BlockType.Vines ? FlagHanging : FlagPlant;
            Vector3 o = new Vector3(x - x0 + 0.5f + jitterX, y - y0, z - z0 + 0.5f + jitterZ);
            const float r = 0.42f;
            AddCrossQuad(o + new Vector3(-r, 0, -r), o + new Vector3(r, 0, r), height, info.SideLayer, tint, light, flag);
            AddCrossQuad(o + new Vector3(-r, 0, r), o + new Vector3(r, 0, -r), height, info.SideLayer, tint, light, flag);
        }

        private void AddCrossQuad(Vector3 a, Vector3 c, float height, int layer, Color32 tint, Vector2 light, float flag)
        {
            // Both windings so the plant is visible from either side.
            for (int side = 0; side < 2; side++)
            {
                int start = data.Positions.Count;
                Vector3 p0 = side == 0 ? a : c;
                Vector3 p3 = side == 0 ? c : a;
                data.Positions.Add(p0);
                data.Positions.Add(p0 + Vector3.up * height);
                data.Positions.Add(p3 + Vector3.up * height);
                data.Positions.Add(p3);
                for (int i = 0; i < 4; i++)
                {
                    data.Normals.Add(Vector3.up);
                    data.Colors.Add(tint);
                    data.Uv1.Add(light);
                }
                float u0 = side == 0 ? 0f : 1f;
                float u1 = 1f - u0;
                data.Uv0.Add(new Vector4(u0, 0, layer, flag));
                data.Uv0.Add(new Vector4(u0, height, layer, flag));
                data.Uv0.Add(new Vector4(u1, height, layer, flag));
                data.Uv0.Add(new Vector4(u1, 0, layer, flag));
                data.OpaqueTriangles.Add(start); data.OpaqueTriangles.Add(start + 1); data.OpaqueTriangles.Add(start + 2);
                data.OpaqueTriangles.Add(start); data.OpaqueTriangles.Add(start + 2); data.OpaqueTriangles.Add(start + 3);
            }
        }

        private void AddLiquid(int x, int y, int z, int x0, int y0, int z0)
        {
            bool waterAbove = world.GetBlock(x, y + 1, z) == (byte)BlockType.Water;
            var tint = new Color32(255, 255, 255, 255);
            for (int face = 0; face < 6; face++)
            {
                Vector3Int n = FaceNormals[face];
                byte neighbour = world.GetBlock(x + n.x, y + n.y, z + n.z);
                if (neighbour == (byte)BlockType.Water || Blocks.IsOpaque(neighbour)) continue;
                if (face == 1 && !VoxelWorld.InBounds(x, y - 1, z)) continue;
                // uv0.w = 0 for still surfaces, 1 for falling sheets.
                float flow = face == 0 || face == 1 ? 0f : (waterAbove ? 1f : 0.5f);
                AddFace(x, y, z, face, TextureLayer.Water, tint, flow, 0f, x0, y0, z0, false, waterAbove ? 0f : 0.12f);
            }
        }
    }

    /// <summary>The GameObject side of a chunk.</summary>
    public class Chunk
    {
        private readonly GameObject gameObject;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;

        public Chunk(Vector3Int coord, Transform parent, Material opaque, Material water)
        {
            gameObject = new GameObject($"Chunk {coord.x},{coord.y},{coord.z}");
            gameObject.transform.SetParent(parent, false);
            gameObject.transform.localPosition = coord * VoxelWorld.ChunkSize;
            mesh = new Mesh { name = gameObject.name };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { opaque, water };
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        public void Apply(ChunkMeshData data)
        {
            gameObject.SetActive(true);
            mesh.Clear();
            mesh.indexFormat = data.Positions.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(data.Positions);
            mesh.SetNormals(data.Normals);
            mesh.SetColors(data.Colors);
            mesh.SetUVs(0, data.Uv0);
            mesh.SetUVs(1, data.Uv1);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(data.OpaqueTriangles, 0, false);
            mesh.SetTriangles(data.WaterTriangles, 1, false);
            mesh.RecalculateBounds();
        }

        public void Clear()
        {
            mesh.Clear();
            gameObject.SetActive(false);
        }
    }
}
