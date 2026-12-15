using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheShift.World
{
    /// <summary>Vertex streams for one mesh layer (opaque blocks, plants or water).</summary>
    public sealed class MeshLayer
    {
        public readonly List<Vector3> Positions = new List<Vector3>(8192);
        public readonly List<Vector3> Normals = new List<Vector3>(8192);
        public readonly List<Vector4> Uv0 = new List<Vector4>(8192);
        public readonly List<Color32> Colors = new List<Color32>(8192);
        public readonly List<int> Indices = new List<int>(12288);

        public int VertexCount => Positions.Count;

        public void Clear()
        {
            Positions.Clear();
            Normals.Clear();
            Uv0.Clear();
            Colors.Clear();
            Indices.Clear();
        }

        public void ApplyTo(Mesh mesh)
        {
            mesh.Clear();
            if (Positions.Count == 0)
            {
                return;
            }
            mesh.indexFormat = Positions.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(Positions);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uv0);
            mesh.SetColors(Colors);
            mesh.SetTriangles(Indices, 0, true);
        }
    }

    /// <summary>
    /// Turns a region of a voxel volume into meshes. Only faces touching non-opaque neighbours are emitted,
    /// each vertex carries ambient occlusion, sky visibility and glow light.
    /// </summary>
    public sealed class ChunkMesher
    {
        public readonly MeshLayer Opaque = new MeshLayer();
        public readonly MeshLayer Cutout = new MeshLayer();
        public readonly MeshLayer Water = new MeshLayer();

        private static readonly Vector3Int[] FaceNormals =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };

        // Corners in Unity's clockwise front-face order: bottom-left, top-left, top-right, bottom-right.
        private static readonly Vector3Int[][] FaceCorners =
        {
            new[] { new Vector3Int(1, 0, 0), new Vector3Int(1, 1, 0), new Vector3Int(1, 1, 1), new Vector3Int(1, 0, 1) },
            new[] { new Vector3Int(0, 0, 1), new Vector3Int(0, 1, 1), new Vector3Int(0, 1, 0), new Vector3Int(0, 0, 0) },
            new[] { new Vector3Int(0, 1, 0), new Vector3Int(0, 1, 1), new Vector3Int(1, 1, 1), new Vector3Int(1, 1, 0) },
            new[] { new Vector3Int(1, 0, 0), new Vector3Int(1, 0, 1), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, 0) },
            new[] { new Vector3Int(1, 0, 1), new Vector3Int(1, 1, 1), new Vector3Int(0, 1, 1), new Vector3Int(0, 0, 1) },
            new[] { new Vector3Int(0, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(1, 1, 0), new Vector3Int(1, 0, 0) }
        };

        private static readonly Vector2[] CornerUv = { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        private static readonly float[] AoCurve = { 0.42f, 0.62f, 0.8f, 1f };

        private readonly List<Vector3Int> _emitters = new List<Vector3Int>();
        private Color32[] _lightCache;
        private bool[] _lightKnown;
        private int _cacheDim;
        private Vector3Int _cacheOrigin;

        private VoxelVolume _volume;

        public void Build(VoxelVolume volume, Vector3Int origin, Vector3Int size)
        {
            _volume = volume;
            Opaque.Clear();
            Cutout.Clear();
            Water.Clear();

            Vector3Int max = origin + size - Vector3Int.one;
            VoxelLighting.GatherEmitters(volume, origin, max, _emitters);
            PrepareLightCache(origin, size);

            for (int y = origin.y; y <= max.y; y++)
            {
                if (y > volume.MaxSolidY + 1)
                {
                    break;
                }
                for (int z = origin.z; z <= max.z; z++)
                {
                    for (int x = origin.x; x <= max.x; x++)
                    {
                        BlockType type = volume.Get(x, y, z);
                        if (type == BlockType.Air)
                        {
                            continue;
                        }
                        ref readonly BlockDef def = ref Blocks.Get(type);
                        switch (def.Shape)
                        {
                            case BlockShape.Cube:
                                EmitCube(x, y, z, origin, type, in def);
                                break;
                            case BlockShape.Cross:
                                EmitCross(x, y, z, origin, type, in def);
                                break;
                            case BlockShape.Lantern:
                                EmitLantern(x, y, z, origin, in def);
                                break;
                            case BlockShape.Liquid:
                                EmitWater(x, y, z, origin);
                                break;
                        }
                    }
                }
            }
        }

        private void PrepareLightCache(Vector3Int origin, Vector3Int size)
        {
            int dim = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) + 2;
            int count = dim * dim * dim;
            if (_lightCache == null || _lightCache.Length < count)
            {
                _lightCache = new Color32[count];
                _lightKnown = new bool[count];
            }
            System.Array.Clear(_lightKnown, 0, count);
            _cacheDim = dim;
            _cacheOrigin = origin - Vector3Int.one;
        }

        private Color32 CellLight(int x, int y, int z)
        {
            if (_emitters.Count == 0)
            {
                return new Color32(0, 0, 0, 0);
            }
            int lx = x - _cacheOrigin.x;
            int ly = y - _cacheOrigin.y;
            int lz = z - _cacheOrigin.z;
            if ((uint)lx >= (uint)_cacheDim || (uint)ly >= (uint)_cacheDim || (uint)lz >= (uint)_cacheDim)
            {
                return VoxelLighting.BlockLight(_volume, x, y, z, _emitters);
            }
            int i = (ly * _cacheDim + lz) * _cacheDim + lx;
            if (!_lightKnown[i])
            {
                _lightCache[i] = VoxelLighting.BlockLight(_volume, x, y, z, _emitters);
                _lightKnown[i] = true;
            }
            return _lightCache[i];
        }

        private static int TextureRotation(int x, int y, int z)
        {
            return (int)(Noise.Hash(x, y, z, 913) & 3);
        }

        private void EmitCube(int x, int y, int z, Vector3Int origin, BlockType type, in BlockDef def)
        {
            // See-through cubes (glass) go in the cutout layer and leave out faces shared with their own kind.
            MeshLayer target = def.Opaque ? Opaque : Cutout;
            for (int f = 0; f < 6; f++)
            {
                Vector3Int n = FaceNormals[f];
                int nx = x + n.x;
                int ny = y + n.y;
                int nz = z + n.z;
                if (_volume.IsOpaque(nx, ny, nz) || (!def.Opaque && _volume.Get(nx, ny, nz) == type))
                {
                    continue;
                }
                TexLayer layer = f == 2 ? def.Top : (f == 3 ? def.Bottom : def.Side);
                int rotation = (def.RotateTexture && (f == 2 || f == 3)) ? TextureRotation(x, y, z) : 0;
                if (def.RotateTexture && f != 2 && f != 3 && (Noise.Hash(x, y, z, 77) & 1) == 1 && layer != TexLayer.GrassSide)
                {
                    rotation = -1; // mirror horizontally
                }
                EmitFace(target, x, y, z, origin, f, layer, rotation, 1f);
            }
        }

        private void EmitFace(MeshLayer target, int x, int y, int z, Vector3Int origin, int face, TexLayer layer, int rotation, float extent)
        {
            Vector3Int n = FaceNormals[face];
            Vector3Int[] corners = FaceCorners[face];
            int fx = x + n.x;
            int fy = y + n.y;
            int fz = z + n.z;

            int baseIndex = target.VertexCount;
            var ao = new int[4];
            Vector3 normal = n;
            for (int c = 0; c < 4; c++)
            {
                Vector3Int corner = corners[c];
                // In-plane neighbour directions for this corner.
                Vector3Int u = Vector3Int.zero;
                Vector3Int v = Vector3Int.zero;
                if (n.x != 0)
                {
                    u = new Vector3Int(0, corner.y == 1 ? 1 : -1, 0);
                    v = new Vector3Int(0, 0, corner.z == 1 ? 1 : -1);
                }
                else if (n.y != 0)
                {
                    u = new Vector3Int(corner.x == 1 ? 1 : -1, 0, 0);
                    v = new Vector3Int(0, 0, corner.z == 1 ? 1 : -1);
                }
                else
                {
                    u = new Vector3Int(corner.x == 1 ? 1 : -1, 0, 0);
                    v = new Vector3Int(0, corner.y == 1 ? 1 : -1, 0);
                }
                bool s1 = _volume.IsOpaque(fx + u.x, fy + u.y, fz + u.z);
                bool s2 = _volume.IsOpaque(fx + v.x, fy + v.y, fz + v.z);
                bool cc = _volume.IsOpaque(fx + u.x + v.x, fy + u.y + v.y, fz + u.z + v.z);
                int level = (s1 && s2) ? 0 : 3 - ((s1 ? 1 : 0) + (s2 ? 1 : 0) + (cc ? 1 : 0));
                ao[c] = level;

                // Smooth lighting: average over the open cells around this corner.
                float sky = VoxelLighting.SkyVisibility(_volume, fx, fy, fz);
                Color32 l0 = CellLight(fx, fy, fz);
                int count = 1;
                float lr = l0.r, lg = l0.g, lb = l0.b;
                if (!s1)
                {
                    sky += VoxelLighting.SkyVisibility(_volume, fx + u.x, fy + u.y, fz + u.z);
                    Color32 l = CellLight(fx + u.x, fy + u.y, fz + u.z);
                    lr += l.r; lg += l.g; lb += l.b;
                    count++;
                }
                if (!s2)
                {
                    sky += VoxelLighting.SkyVisibility(_volume, fx + v.x, fy + v.y, fz + v.z);
                    Color32 l = CellLight(fx + v.x, fy + v.y, fz + v.z);
                    lr += l.r; lg += l.g; lb += l.b;
                    count++;
                }
                if (!cc && (!s1 || !s2))
                {
                    sky += VoxelLighting.SkyVisibility(_volume, fx + u.x + v.x, fy + u.y + v.y, fz + u.z + v.z);
                    Color32 l = CellLight(fx + u.x + v.x, fy + u.y + v.y, fz + u.z + v.z);
                    lr += l.r; lg += l.g; lb += l.b;
                    count++;
                }
                sky /= count;

                Vector3 pos = new Vector3(x - origin.x + corner.x, y - origin.y + corner.y, z - origin.z + corner.z);
                if (extent < 1f && n.y == 0)
                {
                    pos.y = y - origin.y + corner.y * extent;
                }
                target.Positions.Add(pos);
                target.Normals.Add(normal);
                Vector2 uv = RotateUv(CornerUv[c], rotation);
                target.Uv0.Add(new Vector4(uv.x, uv.y, (float)layer, sky));
                target.Colors.Add(new Color32((byte)(lr / count), (byte)(lg / count), (byte)(lb / count), (byte)(AoCurve[level] * 255f)));
            }

            if (ao[0] + ao[2] < ao[1] + ao[3])
            {
                target.Indices.Add(baseIndex + 1);
                target.Indices.Add(baseIndex + 2);
                target.Indices.Add(baseIndex + 3);
                target.Indices.Add(baseIndex + 1);
                target.Indices.Add(baseIndex + 3);
                target.Indices.Add(baseIndex + 0);
            }
            else
            {
                target.Indices.Add(baseIndex + 0);
                target.Indices.Add(baseIndex + 1);
                target.Indices.Add(baseIndex + 2);
                target.Indices.Add(baseIndex + 0);
                target.Indices.Add(baseIndex + 2);
                target.Indices.Add(baseIndex + 3);
            }
        }

        private static Vector2 RotateUv(Vector2 uv, int rotation)
        {
            switch (rotation)
            {
                case -1: return new Vector2(1f - uv.x, uv.y);
                case 1: return new Vector2(uv.y, 1f - uv.x);
                case 2: return new Vector2(1f - uv.x, 1f - uv.y);
                case 3: return new Vector2(1f - uv.y, uv.x);
                default: return uv;
            }
        }

        private void EmitCross(int x, int y, int z, Vector3Int origin, BlockType type, in BlockDef def)
        {
            uint h = Noise.Hash(x, y, z, 4242);
            float jx = ((h & 0xFF) / 255f - 0.5f) * 0.3f;
            float jz = (((h >> 8) & 0xFF) / 255f - 0.5f) * 0.3f;
            float height = type == BlockType.Vine ? 1f : 0.75f + ((h >> 16) & 0xFF) / 255f * 0.35f;
            float sky = VoxelLighting.SkyVisibility(_volume, x, y, z);
            Color32 light = CellLight(x, y, z);
            bool vine = type == BlockType.Vine;
            Vector3 b = new Vector3(x - origin.x + 0.5f + jx, y - origin.y, z - origin.z + 0.5f + jz);
            const float r = 0.42f;
            AddCrossQuad(b + new Vector3(-r, 0, -r), b + new Vector3(r, 0, r), height, def.Side, sky, light, vine);
            AddCrossQuad(b + new Vector3(r, 0, -r), b + new Vector3(-r, 0, r), height, def.Side, sky, light, vine);
        }

        private void AddCrossQuad(Vector3 a, Vector3 b, float height, TexLayer layer, float sky, Color32 light, bool vine)
        {
            MeshLayer t = Cutout;
            int i = t.VertexCount;
            Vector3 up = new Vector3(0, height, 0);
            // Alpha carries sway weight for plants: tips move, roots stay put. Vines sway everywhere a little.
            byte swayBottom = vine ? (byte)120 : (byte)0;
            byte swayTop = vine ? (byte)60 : (byte)255;
            t.Positions.Add(a);
            t.Positions.Add(a + up);
            t.Positions.Add(b + up);
            t.Positions.Add(b);
            for (int k = 0; k < 4; k++)
            {
                t.Normals.Add(Vector3.up);
            }
            t.Uv0.Add(new Vector4(0, 0, (float)layer, sky));
            t.Uv0.Add(new Vector4(0, 1, (float)layer, sky));
            t.Uv0.Add(new Vector4(1, 1, (float)layer, sky));
            t.Uv0.Add(new Vector4(1, 0, (float)layer, sky));
            t.Colors.Add(new Color32(light.r, light.g, light.b, swayBottom));
            t.Colors.Add(new Color32(light.r, light.g, light.b, swayTop));
            t.Colors.Add(new Color32(light.r, light.g, light.b, swayTop));
            t.Colors.Add(new Color32(light.r, light.g, light.b, swayBottom));
            t.Indices.Add(i);
            t.Indices.Add(i + 1);
            t.Indices.Add(i + 2);
            t.Indices.Add(i);
            t.Indices.Add(i + 2);
            t.Indices.Add(i + 3);
        }

        private void EmitLantern(int x, int y, int z, Vector3Int origin, in BlockDef def)
        {
            const float lo = 0.28f;
            const float hi = 0.72f;
            const float top = 0.6f;
            float sky = VoxelLighting.SkyVisibility(_volume, x, y, z);
            Vector3 o = new Vector3(x - origin.x, y - origin.y, z - origin.z);
            for (int f = 0; f < 6; f++)
            {
                Vector3Int n = FaceNormals[f];
                Vector3Int[] corners = FaceCorners[f];
                int baseIndex = Opaque.VertexCount;
                TexLayer layer = (f == 2 || f == 3) ? def.Top : def.Side;
                for (int c = 0; c < 4; c++)
                {
                    Vector3Int k = corners[c];
                    Vector3 p = new Vector3(k.x == 1 ? hi : lo, k.y == 1 ? top : 0f, k.z == 1 ? hi : lo);
                    Opaque.Positions.Add(o + p);
                    Opaque.Normals.Add(n);
                    Opaque.Uv0.Add(new Vector4(CornerUv[c].x, CornerUv[c].y, (float)layer, Mathf.Max(sky, 0.6f)));
                    Opaque.Colors.Add(new Color32(255, 170, 90, 255));
                }
                Opaque.Indices.Add(baseIndex);
                Opaque.Indices.Add(baseIndex + 1);
                Opaque.Indices.Add(baseIndex + 2);
                Opaque.Indices.Add(baseIndex);
                Opaque.Indices.Add(baseIndex + 2);
                Opaque.Indices.Add(baseIndex + 3);
            }
        }

        private void EmitWater(int x, int y, int z, Vector3Int origin)
        {
            bool waterAbove = _volume.Get(x, y + 1, z) == BlockType.Water;
            const float surface = 0.86f;
            for (int f = 0; f < 6; f++)
            {
                Vector3Int n = FaceNormals[f];
                BlockType neighbour = _volume.Get(x + n.x, y + n.y, z + n.z);
                if (neighbour == BlockType.Water || Blocks.IsOpaque(neighbour))
                {
                    continue;
                }
                if (f == 3)
                {
                    continue;
                }
                Vector3Int[] corners = FaceCorners[f];
                int baseIndex = Water.VertexCount;
                float sky = VoxelLighting.SkyVisibility(_volume, x + n.x, y + n.y, z + n.z);
                for (int c = 0; c < 4; c++)
                {
                    Vector3Int k = corners[c];
                    float py = k.y == 1 ? (waterAbove ? 1f : surface) : 0f;
                    Water.Positions.Add(new Vector3(x - origin.x + k.x, y - origin.y + py, z - origin.z + k.z));
                    Water.Normals.Add(n);
                    Water.Uv0.Add(new Vector4(CornerUv[c].x, CornerUv[c].y, 0f, sky));
                    Water.Colors.Add(new Color32(255, 255, 255, 255));
                }
                Water.Indices.Add(baseIndex);
                Water.Indices.Add(baseIndex + 1);
                Water.Indices.Add(baseIndex + 2);
                Water.Indices.Add(baseIndex);
                Water.Indices.Add(baseIndex + 2);
                Water.Indices.Add(baseIndex + 3);
            }
        }
    }
}
