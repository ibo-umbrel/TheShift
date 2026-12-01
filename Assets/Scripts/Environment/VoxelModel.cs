using System.Collections.Generic;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Environment
{
    /// <summary>
    /// A small coloured voxel volume (creatures, the whale, the pickaxe) turned into a mesh
    /// that uses the same shader and vertex layout as the world.
    /// </summary>
    public class VoxelModel
    {
        public readonly int SizeX, SizeY, SizeZ;
        private readonly Color32[] cells;
        private readonly float[] glow;

        public VoxelModel(int sizeX, int sizeY, int sizeZ)
        {
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            cells = new Color32[sizeX * sizeY * sizeZ];
            glow = new float[cells.Length];
        }

        private int Index(int x, int y, int z) => x + SizeX * (y + SizeY * z);

        public bool InBounds(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < SizeX && y < SizeY && z < SizeZ;

        public void Set(int x, int y, int z, Color32 color, float emission = 0f)
        {
            if (!InBounds(x, y, z)) return;
            color.a = 255;
            cells[Index(x, y, z)] = color;
            glow[Index(x, y, z)] = emission;
        }

        public void Clear(int x, int y, int z)
        {
            if (!InBounds(x, y, z)) return;
            cells[Index(x, y, z)] = default;
            glow[Index(x, y, z)] = 0f;
        }

        public bool Filled(int x, int y, int z) => InBounds(x, y, z) && cells[Index(x, y, z)].a > 0;

        public Color32 Get(int x, int y, int z) => cells[Index(x, y, z)];

        private static readonly Vector3Int[] Normals =
        {
            new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(1, 0, 0),
            new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };
        private static readonly Vector3Int[] Bases =
        {
            new Vector3Int(0, 1, 0), new Vector3Int(0, 0, 0), new Vector3Int(1, 0, 0),
            new Vector3Int(0, 0, 1), new Vector3Int(1, 0, 1), new Vector3Int(0, 0, 0)
        };
        private static readonly Vector3Int[] Us =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1), new Vector3Int(-1, 0, 0), new Vector3Int(1, 0, 0)
        };
        private static readonly Vector3Int[] Vs =
        {
            new Vector3Int(0, 0, 1), new Vector3Int(1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, 1, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, 1, 0)
        };
        private static readonly byte[] Ao = { 120, 165, 210, 255 };

        /// <summary>Builds a mesh. Pivot is in voxel units; scale converts voxels to metres.</summary>
        public Mesh BuildMesh(Vector3 pivot, float scale, string name)
        {
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color32>();
            var uv0 = new List<Vector4>();
            var uv1 = new List<Vector2>();
            var triangles = new List<int>();
            int[] ao = new int[4];

            for (int z = 0; z < SizeZ; z++)
            for (int y = 0; y < SizeY; y++)
            for (int x = 0; x < SizeX; x++)
            {
                if (!Filled(x, y, z)) continue;
                Color32 c = Get(x, y, z);
                float emission = glow[Index(x, y, z)];
                for (int f = 0; f < 6; f++)
                {
                    Vector3Int n = Normals[f];
                    if (Filled(x + n.x, y + n.y, z + n.z)) continue;
                    Vector3Int u = Us[f], v = Vs[f];
                    int fx = x + n.x, fy = y + n.y, fz = z + n.z;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        int su = corner >= 2 ? 1 : -1;
                        int sv = corner == 1 || corner == 2 ? 1 : -1;
                        bool s1 = Filled(fx + u.x * su, fy + u.y * su, fz + u.z * su);
                        bool s2 = Filled(fx + v.x * sv, fy + v.y * sv, fz + v.z * sv);
                        bool cc = Filled(fx + u.x * su + v.x * sv, fy + u.y * su + v.y * sv, fz + u.z * su + v.z * sv);
                        ao[corner] = s1 && s2 ? 0 : 3 - ((s1 ? 1 : 0) + (s2 ? 1 : 0) + (cc ? 1 : 0));
                    }
                    int start = positions.Count;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        int cu = corner >= 2 ? 1 : 0;
                        int cv = corner == 1 || corner == 2 ? 1 : 0;
                        Vector3 p = new Vector3(x, y, z) + (Vector3)Bases[f] + (Vector3)(u * cu) + (Vector3)(v * cv);
                        positions.Add((p - pivot) * scale);
                        normals.Add(n);
                        // Colours are authored at full brightness; the shader expects 220 as neutral.
                        Color32 tint = new Color32((byte)(c.r * 220 / 255), (byte)(c.g * 220 / 255), (byte)(c.b * 220 / 255), Ao[ao[corner]]);
                        colors.Add(tint);
                        float flags = emission > 0f ? Mathf.Round(emission * 10f) * 4f : 0f;
                        uv0.Add(new Vector4(cu, cv, TextureLayer.White, flags));
                        uv1.Add(new Vector2(1f, emission > 0f ? 1f : 0f));
                    }
                    if (ao[0] + ao[2] >= ao[1] + ao[3])
                    {
                        triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                        triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
                    }
                    else
                    {
                        triangles.Add(start + 1); triangles.Add(start + 2); triangles.Add(start + 3);
                        triangles.Add(start + 1); triangles.Add(start + 3); triangles.Add(start);
                    }
                }
            }

            var mesh = new Mesh { name = name };
            if (positions.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject CreateObject(string name, Mesh mesh, Material material, Transform parent, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
