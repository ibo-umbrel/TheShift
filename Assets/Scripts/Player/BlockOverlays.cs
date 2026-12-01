using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Player
{
    /// <summary>The thin outline on the targeted block, the cracks while mining, and the placement ghost.</summary>
    public class BlockOverlays : MonoBehaviour
    {
        private static readonly int LayerId = Shader.PropertyToID("_Layer");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Transform outline;
        private Transform crack;
        private Transform ghost;
        private Material crackMaterial;
        private Material ghostMaterial;

        public void Initialise(Shader overlayShader, Texture2DArray blockArray)
        {
            var outlineMaterial = new Material(overlayShader) { name = "Outline" };
            outlineMaterial.SetColor(ColorId, new Color(0.08f, 0.06f, 0.04f, 0.75f));
            outlineMaterial.SetFloat(LayerId, -1f);
            outline = MakeObject("Outline", BuildEdges(1.004f, 0.022f), outlineMaterial);

            crackMaterial = new Material(overlayShader) { name = "Crack" };
            crackMaterial.SetTexture("_BlockArray", blockArray);
            crackMaterial.SetColor(ColorId, new Color(0.05f, 0.04f, 0.03f, 0.85f));
            crack = MakeObject("Crack", BuildCube(1.003f), crackMaterial);

            ghostMaterial = new Material(overlayShader) { name = "Ghost" };
            ghostMaterial.SetColor(ColorId, new Color(1f, 0.93f, 0.75f, 0.5f));
            ghostMaterial.SetFloat(LayerId, -1f);
            ghost = MakeObject("Ghost", BuildEdges(0.96f, 0.03f), ghostMaterial);
            Hide();
        }

        private Transform MakeObject(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        public void Hide()
        {
            outline.gameObject.SetActive(false);
            crack.gameObject.SetActive(false);
            ghost.gameObject.SetActive(false);
        }

        public void Show(Vector3Int? target, float progress, Vector3Int? placement)
        {
            outline.gameObject.SetActive(target.HasValue);
            if (target.HasValue) outline.position = target.Value + Vector3.one * 0.5f;

            bool cracking = target.HasValue && progress > 0.02f;
            crack.gameObject.SetActive(cracking);
            if (cracking)
            {
                crack.position = target.Value + Vector3.one * 0.5f;
                int stage = Mathf.Clamp(Mathf.FloorToInt(progress * TextureLayer.CrackCount), 0, TextureLayer.CrackCount - 1);
                crackMaterial.SetFloat(LayerId, TextureLayer.CrackFirst + stage);
            }

            ghost.gameObject.SetActive(placement.HasValue);
            if (placement.HasValue)
            {
                ghost.position = placement.Value + Vector3.one * 0.5f;
                float pulse = 0.35f + Mathf.Sin(Time.time * 5f) * 0.12f;
                ghostMaterial.SetColor(ColorId, new Color(1f, 0.9f, 0.68f, pulse));
            }
        }

        /// <summary>Twelve thin bars around a cube: an outline that works in WebGL (no wide lines there).</summary>
        private static Mesh BuildEdges(float size, float thickness)
        {
            var combine = new System.Collections.Generic.List<CombineInstance>();
            Mesh bar = BuildCube(1f);
            float h = size * 0.5f;
            for (int axis = 0; axis < 3; axis++)
            {
                for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                {
                    Vector3 position = Vector3.zero;
                    Vector3 scale = Vector3.one * thickness;
                    scale[axis] = size + thickness;
                    int i1 = (axis + 1) % 3, i2 = (axis + 2) % 3;
                    position[i1] = a * h;
                    position[i2] = b * h;
                    combine.Add(new CombineInstance { mesh = bar, transform = Matrix4x4.TRS(position, Quaternion.identity, scale) });
                }
            }
            var mesh = new Mesh { name = "Edges" };
            mesh.CombineMeshes(combine.ToArray(), true, true);
            return mesh;
        }

        private static Mesh BuildCube(float size)
        {
            float h = size * 0.5f;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var triangles = new System.Collections.Generic.List<int>();
            Vector3[] normals = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            foreach (Vector3 n in normals)
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(n, u);
                int start = vertices.Count;
                Vector3 c = n * h;
                vertices.Add(c - u * h - v * h);
                vertices.Add(c - u * h + v * h);
                vertices.Add(c + u * h + v * h);
                vertices.Add(c + u * h - v * h);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(1, 0));
                if (Vector3.Dot(Vector3.Cross(v, u + v), n) > 0f)
                {
                    triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
                else
                {
                    triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
                }
            }
            var mesh = new Mesh { name = "Cube" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
