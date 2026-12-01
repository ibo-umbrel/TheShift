using UnityEngine;

namespace Dawnreach.Environment
{
    /// <summary>
    /// The column of light above the summit. It is faint by day and strong at night, so the goal
    /// is always visible without a waypoint marker. When lit at the end it flares up.
    /// </summary>
    public class SummitBeacon : MonoBehaviour
    {
        private Material material;
        private float ignite;
        private SkySystem sky;

        public bool Ignited { get; private set; }

        public void Initialise(Shader beamShader, Vector3 beaconPosition, SkySystem skySystem)
        {
            sky = skySystem;
            transform.position = beaconPosition;
            material = new Material(beamShader) { name = "Beacon beam" };
            material.SetColor("_Color", new Color(1f, 0.72f, 0.42f));

            var beam = new GameObject("Beam");
            beam.transform.SetParent(transform, false);
            beam.AddComponent<MeshFilter>().sharedMesh = BuildCylinder(1.1f, 420f, 16);
            var renderer = beam.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var halo = new GameObject("Halo");
            halo.transform.SetParent(transform, false);
            halo.AddComponent<MeshFilter>().sharedMesh = BuildCylinder(3.2f, 260f, 16);
            var haloRenderer = halo.AddComponent<MeshRenderer>();
            haloRenderer.sharedMaterial = material;
            haloRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Ignite()
        {
            Ignited = true;
        }

        private void Update()
        {
            if (material == null) return;
            if (Ignited) ignite = Mathf.MoveTowards(ignite, 1f, Time.deltaTime * 0.5f);
            float night = sky != null ? sky.Night : 0f;
            float pulse = 1f + Mathf.Sin(Time.time * 1.3f) * 0.08f;
            float intensity = Mathf.Lerp(0.35f, 1.1f, night) * pulse + ignite * 2.5f;
            material.SetFloat("_Intensity", intensity);
        }

        private static Mesh BuildCylinder(float radius, float height, int sides)
        {
            var vertices = new Vector3[(sides + 1) * 2];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[sides * 6];
            for (int i = 0; i <= sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices[i * 2] = n * radius;
                vertices[i * 2 + 1] = n * radius * 1.6f + Vector3.up * height;
                normals[i * 2] = n;
                normals[i * 2 + 1] = n;
                uvs[i * 2] = new Vector2(i / (float)sides, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)sides, 1f);
            }
            int t = 0;
            for (int i = 0; i < sides; i++)
            {
                int a = i * 2;
                triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = a + 3;
                triangles[t++] = a; triangles[t++] = a + 3; triangles[t++] = a + 2;
            }
            var mesh = new Mesh { name = "Beam", vertices = vertices, normals = normals, uv = uvs, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
