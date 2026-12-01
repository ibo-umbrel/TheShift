using UnityEngine;

namespace TheShift.Environment
{
    /// <summary>The sea of clouds far below: a dense base and two drifting wispy layers that follow the camera.</summary>
    public sealed class CloudSea : MonoBehaviour
    {
        private Transform _follow;
        private Transform[] _layers;

        public void Initialise(Transform follow)
        {
            _follow = follow;
            var shader = Resources.Load<Shader>("Shaders/ShiftCloudSea");
            var mesh = MeshUtil.Quad(9000f);
            float[] heights = { GameConfig.CloudSeaHeight - 10f, GameConfig.CloudSeaHeight - 1f, GameConfig.CloudSeaHeight + 7f };
            float[] coverage = { -1f, 0.36f, 0.5f };
            float[] alpha = { 1f, 0.85f, 0.55f };
            float[] scale = { 0.008f, 0.012f, 0.017f };
            _layers = new Transform[heights.Length];
            for (int i = 0; i < heights.Length; i++)
            {
                var go = new GameObject($"Cloud layer {i}");
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(0, heights[i], 0);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                var m = new Material(shader) { name = $"Clouds {i}" };
                m.SetFloat("_Coverage", coverage[i]);
                m.SetFloat("_Alpha", alpha[i]);
                m.SetFloat("_Scale", scale[i]);
                m.SetFloat("_Seed", i * 13.7f);
                m.renderQueue = 2950 + i;
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                _layers[i] = go.transform;
            }
        }

        private void LateUpdate()
        {
            if (_follow == null)
            {
                return;
            }
            Vector3 p = _follow.position;
            foreach (var layer in _layers)
            {
                // Snap so the world-space cloud pattern never swims with the camera.
                layer.position = new Vector3(Mathf.Round(p.x / 50f) * 50f, layer.position.y, Mathf.Round(p.z / 50f) * 50f);
            }
        }
    }
}
