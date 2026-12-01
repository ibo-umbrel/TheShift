using System.Collections.Generic;
using UnityEngine;

namespace TheShift
{
    /// <summary>Small procedural meshes: boxes, cylinders and quads.</summary>
    public static class MeshUtil
    {
        private static readonly Vector3[] BoxNormals =
        {
            Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back
        };

        public static Mesh Box(Vector3 center, Vector3 size, Color color)
        {
            var mesh = new Mesh { name = "Box" };
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            AddBox(verts, normals, colors, uvs, tris, center, size, color);
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void AddBox(List<Vector3> verts, List<Vector3> normals, List<Color> colors, List<Vector2> uvs, List<int> tris, Vector3 center, Vector3 size, Color color)
        {
            Vector3 h = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = BoxNormals[f];
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(n, u);
                Vector3 fc = center + Vector3.Scale(n, h);
                Vector3 hu = Vector3.Scale(u, h);
                Vector3 hv = Vector3.Scale(v, h);
                int i = verts.Count;
                verts.Add(fc - hu - hv);
                verts.Add(fc - hu + hv);
                verts.Add(fc + hu + hv);
                verts.Add(fc + hu - hv);
                for (int k = 0; k < 4; k++)
                {
                    normals.Add(n);
                    colors.Add(color);
                }
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(0, 1));
                uvs.Add(new Vector2(1, 1));
                uvs.Add(new Vector2(1, 0));
                // Pick the winding that faces outward.
                Vector3 cross = Vector3.Cross(verts[i + 1] - verts[i], verts[i + 2] - verts[i]);
                if (Vector3.Dot(cross, n) > 0f)
                {
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
                }
                else
                {
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                    tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
                }
            }
        }

        /// <summary>Open cylinder along +Y with uv.x around and uv.y up.</summary>
        public static Mesh Cylinder(float radius, float height, int segments)
        {
            var mesh = new Mesh { name = "Cylinder" };
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int s = 0; s <= segments; s++)
            {
                float a = (float)s / segments * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                verts.Add(n * radius);
                verts.Add(n * radius + Vector3.up * height);
                normals.Add(n);
                normals.Add(n);
                uvs.Add(new Vector2((float)s / segments, 0));
                uvs.Add(new Vector2((float)s / segments, 1));
            }
            for (int s = 0; s < segments; s++)
            {
                int i = s * 2;
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 3);
                tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
            }
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh Quad(float size)
        {
            var mesh = new Mesh { name = "Quad" };
            float h = size * 0.5f;
            mesh.SetVertices(new List<Vector3> { new Vector3(-h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h), new Vector3(h, 0, -h) });
            mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, 10f, size));
            return mesh;
        }

        /// <summary>The 12 edges of a unit cube as thin quads, for the block selection outline.</summary>
        public static Mesh CubeEdges(float thickness)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const float e = 0.004f;
            float lo = -e;
            float hi = 1f + e;
            for (int axis = 0; axis < 3; axis++)
            {
                for (int a = 0; a < 2; a++)
                {
                    for (int b = 0; b < 2; b++)
                    {
                        Vector3 c = Vector3.zero;
                        Vector3 s = Vector3.one * thickness;
                        float pa = a == 0 ? lo : hi;
                        float pb = b == 0 ? lo : hi;
                        if (axis == 0)
                        {
                            c = new Vector3(0.5f, pa, pb);
                            s.x = 1f + 2 * e;
                        }
                        else if (axis == 1)
                        {
                            c = new Vector3(pa, 0.5f, pb);
                            s.y = 1f + 2 * e;
                        }
                        else
                        {
                            c = new Vector3(pa, pb, 0.5f);
                            s.z = 1f + 2 * e;
                        }
                        AddBox(verts, normals, colors, uvs, tris, c, s, Color.white);
                    }
                }
            }
            var mesh = new Mesh { name = "CubeEdges" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A cube slightly larger than a block, used for the crack overlay.</summary>
        public static Mesh OverlayCube()
        {
            return Box(new Vector3(0.5f, 0.5f, 0.5f), Vector3.one * 1.004f, Color.white);
        }
    }
}
