using UnityEngine;

namespace TheShift.Player
{
    /// <summary>Small cube that flies from a broken block into the player's pocket.</summary>
    public sealed class ItemFlight : MonoBehaviour
    {
        private Vector3 _from;
        private Transform _to;
        private float _t = -1f;
        private Material _material;

        public static ItemFlight Create(Transform parent)
        {
            var go = new GameObject("Item flight");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Box(Vector3.zero, Vector3.one * 0.22f, Color.white);
            var r = go.AddComponent<MeshRenderer>();
            var f = go.AddComponent<ItemFlight>();
            f._material = new Material(ParticleFactory.LitMaterial);
            r.sharedMaterial = f._material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return f;
        }

        public void Launch(Vector3 from, Color color, Transform to)
        {
            _from = from;
            _to = to;
            _t = 0f;
            _material.SetColor("_Tint", color);
            gameObject.SetActive(true);
            transform.position = from;
        }

        private void Update()
        {
            if (_t < 0f)
            {
                return;
            }
            _t += Time.deltaTime / 0.32f;
            if (_t >= 1f || _to == null)
            {
                _t = -1f;
                gameObject.SetActive(false);
                return;
            }
            Vector3 target = _to.position + _to.forward * 0.4f + _to.up * -0.35f;
            float e = _t * _t;
            transform.position = Vector3.Lerp(_from, target, e) + Vector3.up * Mathf.Sin(_t * Mathf.PI) * 0.5f;
            transform.localScale = Vector3.one * (1f - e * 0.7f);
            transform.Rotate(new Vector3(300f, 420f, 0) * Time.deltaTime);
        }
    }
}
