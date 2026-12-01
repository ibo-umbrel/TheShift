using UnityEngine;

namespace Dawnreach.Environment
{
    /// <summary>The sea of clouds far below the islands: a solid floor plus drifting wisp layers.</summary>
    public class CloudSea : MonoBehaviour
    {
        private const float PlaneSize = 3000f;
        private readonly Transform[] layers = new Transform[3];
        private Transform followTarget;

        public void Initialise(Shader shader, float cloudLevel, Transform target)
        {
            followTarget = target;
            Mesh plane = BuildPlane();
            float[] heights = { cloudLevel, cloudLevel + 7f, cloudLevel + 15f };
            float[] opacity = { 1f, 0.75f, 0.45f };
            for (int i = 0; i < layers.Length; i++)
            {
                var material = new Material(shader) { name = "Cloud layer " + i };
                material.SetFloat("_Layer", i);
                material.SetFloat("_Opacity", opacity[i]);
                material.renderQueue = 2950 + i;
                var go = new GameObject("Cloud layer " + i);
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(0f, heights[i], 0f);
                go.AddComponent<MeshFilter>().sharedMesh = plane;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                layers[i] = go.transform;
            }
        }

        private static Mesh BuildPlane()
        {
            // A modest grid so the plane doesn't suffer precision problems at the horizon.
            const int cells = 24;
            var vertices = new Vector3[(cells + 1) * (cells + 1)];
            var triangles = new int[cells * cells * 6];
            for (int z = 0; z <= cells; z++)
            for (int x = 0; x <= cells; x++)
            {
                vertices[z * (cells + 1) + x] = new Vector3((x / (float)cells - 0.5f) * PlaneSize, 0f, (z / (float)cells - 0.5f) * PlaneSize);
            }
            int t = 0;
            for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                int i = z * (cells + 1) + x;
                triangles[t++] = i; triangles[t++] = i + cells + 1; triangles[t++] = i + cells + 2;
                triangles[t++] = i; triangles[t++] = i + cells + 2; triangles[t++] = i + 1;
            }
            var mesh = new Mesh { name = "Cloud plane", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(PlaneSize, 10f, PlaneSize));
            return mesh;
        }

        private void LateUpdate()
        {
            if (followTarget == null) return;
            Vector3 p = followTarget.position;
            foreach (Transform layer in layers)
            {
                // Snap to whole metres; the shader samples in world space so the pattern never slides.
                layer.position = new Vector3(Mathf.Round(p.x), layer.position.y, Mathf.Round(p.z));
            }
        }
    }
}
