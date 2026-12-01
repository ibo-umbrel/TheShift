using System.Collections.Generic;
using UnityEngine;

namespace TheShift.Network
{
    /// <summary>
    /// Another climber in a LAN game: a small blocky figure in their own colour that follows the network state
    /// smoothly, swings its arms and legs as it walks, looks where its player looks and carries a lit torch.
    /// </summary>
    public sealed class RemotePlayer : MonoBehaviour
    {
        private static readonly Color[] Shirts =
        {
            new Color(0.78f, 0.36f, 0.26f),
            new Color(0.3f, 0.52f, 0.78f),
            new Color(0.4f, 0.66f, 0.36f),
            new Color(0.82f, 0.66f, 0.26f),
            new Color(0.62f, 0.4f, 0.72f)
        };

        private static readonly Color Skin = new Color(0.86f, 0.66f, 0.52f);
        private static readonly Color Hair = new Color(0.32f, 0.21f, 0.13f);
        private static readonly Color Trousers = new Color(0.27f, 0.24f, 0.3f);
        private static readonly Color Boots = new Color(0.22f, 0.16f, 0.12f);

        public byte Id { get; private set; }
        public string DisplayName { get; private set; }
        public Color Colour { get; private set; }
        public bool TorchOn { get; private set; }
        public bool HasState { get; private set; }
        public Vector3 HeadTop => transform.position + Vector3.up * (_sneaking ? 1.75f : 1.95f);

        private Transform _body;
        private Transform _head;
        private Transform _armLeft;
        private Transform _armRight;
        private Transform _legLeft;
        private Transform _legRight;
        private Transform _torch;
        private Transform _flame;

        private Vector3 _targetPosition;
        private float _targetYaw;
        private float _targetPitch;
        private float _yaw;
        private float _pitch;
        private bool _sneaking;
        private float _walkPhase;
        private float _walkAmount;
        private float _torchStrength;

        public void Initialise(byte id, string displayName, Material material)
        {
            Id = id;
            DisplayName = displayName;
            Colour = Shirts[id % Shirts.Length];
            Build(material);
            gameObject.SetActive(false);
        }

        public void ApplyState(Vector3 position, float yaw, float pitch, LanPlayerFlags flags)
        {
            bool first = !HasState;
            HasState = true;
            _targetPosition = position;
            _targetYaw = yaw;
            _targetPitch = pitch;
            _sneaking = (flags & LanPlayerFlags.Sneaking) != 0;
            TorchOn = (flags & LanPlayerFlags.Torch) != 0;
            // Respawns and first sightings jump straight there instead of sliding across the sky.
            if (first || (position - transform.position).sqrMagnitude > 64f)
            {
                transform.position = position;
                _yaw = yaw;
                _pitch = pitch;
            }
            gameObject.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Vector3 before = transform.position;
            transform.position = Vector3.Lerp(before, _targetPosition, 1f - Mathf.Exp(-14f * dt));
            _yaw = Mathf.LerpAngle(_yaw, _targetYaw, 1f - Mathf.Exp(-16f * dt));
            _pitch = Mathf.Lerp(_pitch, _targetPitch, 1f - Mathf.Exp(-16f * dt));
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            Vector3 moved = transform.position - before;
            float speed = dt > 0f ? new Vector2(moved.x, moved.z).magnitude / dt : 0f;
            _walkAmount = Mathf.MoveTowards(_walkAmount, Mathf.Clamp01(speed / GameConfig.WalkSpeed), dt * 6f);
            _walkPhase += speed * dt * 2.2f;
            float swing = Mathf.Sin(_walkPhase) * 38f * _walkAmount;

            _legLeft.localRotation = Quaternion.Euler(swing, 0f, 0f);
            _legRight.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            _armRight.localRotation = Quaternion.Euler(swing * 0.8f, 0f, 0f);
            // The left hand holds the torch up and forward while it is lit.
            Quaternion leftSwing = Quaternion.Euler(-swing * 0.8f, 0f, 0f);
            Quaternion leftTorch = Quaternion.Euler(-70f - _pitch * 0.5f, 0f, -8f);
            _torchStrength = Mathf.MoveTowards(_torchStrength, TorchOn ? 1f : 0f, dt * 4f);
            _armLeft.localRotation = Quaternion.Slerp(leftSwing, leftTorch, Mathf.SmoothStep(0f, 1f, _torchStrength));
            _torch.gameObject.SetActive(_torchStrength > 0.05f);

            _head.localRotation = Quaternion.Euler(Mathf.Clamp(-_pitch, -60f, 60f), 0f, 0f);
            _body.localPosition = new Vector3(0f, _sneaking ? -0.2f : 0f, 0f);
            _body.localRotation = Quaternion.Euler(_sneaking ? 18f : 0f, 0f, 0f);

            if (_torchStrength > 0.05f)
            {
                float t = Time.time + Id * 3.1f;
                _flame.localScale = new Vector3(1f + Mathf.Sin(t * 17f) * 0.1f, 1f + Mathf.PerlinNoise(t * 9f, 0.4f) * 0.35f, 1f + Mathf.Sin(t * 13f) * 0.1f);
                float flicker = 0.88f + 0.12f * Mathf.PerlinNoise(t * 7f, 0.8f);
                TorchLights.Submit(_flame.position + Vector3.up * 0.1f, _torchStrength * flicker * GameConfig.TorchIntensity);
            }
        }

        // ---------------------------------------------------------------- model

        private void Build(Material material)
        {
            var flameMaterial = new Material(material) { name = "Remote torch flame" };
            flameMaterial.SetFloat("_Emission", 2.6f);

            _body = Part("Body", transform, Vector3.zero, material, (Vector3.up * 1.12f, new Vector3(0.5f, 0.72f, 0.28f), Colour));
            _head = Part("Head", _body, new Vector3(0f, 1.48f, 0f), material,
                (new Vector3(0f, 0.21f, 0f), new Vector3(0.42f, 0.42f, 0.42f), Skin),
                (new Vector3(0f, 0.4f, -0.02f), new Vector3(0.45f, 0.08f, 0.45f), Hair),
                (new Vector3(0f, 0.27f, -0.2f), new Vector3(0.45f, 0.2f, 0.06f), Hair),
                (new Vector3(-0.09f, 0.22f, 0.212f), new Vector3(0.07f, 0.06f, 0.01f), new Color(0.12f, 0.1f, 0.12f)),
                (new Vector3(0.09f, 0.22f, 0.212f), new Vector3(0.07f, 0.06f, 0.01f), new Color(0.12f, 0.1f, 0.12f)));
            _armLeft = Part("Left arm", _body, new Vector3(-0.35f, 1.42f, 0f), material,
                (new Vector3(0f, -0.3f, 0f), new Vector3(0.18f, 0.62f, 0.2f), Colour * 0.9f),
                (new Vector3(0f, -0.66f, 0f), new Vector3(0.16f, 0.12f, 0.18f), Skin));
            _armRight = Part("Right arm", _body, new Vector3(0.35f, 1.42f, 0f), material,
                (new Vector3(0f, -0.3f, 0f), new Vector3(0.18f, 0.62f, 0.2f), Colour * 0.9f),
                (new Vector3(0f, -0.66f, 0f), new Vector3(0.16f, 0.12f, 0.18f), Skin));
            _legLeft = Part("Left leg", transform, new Vector3(-0.13f, 0.76f, 0f), material,
                (new Vector3(0f, -0.32f, 0f), new Vector3(0.22f, 0.64f, 0.24f), Trousers),
                (new Vector3(0f, -0.7f, 0.02f), new Vector3(0.24f, 0.12f, 0.28f), Boots));
            _legRight = Part("Right leg", transform, new Vector3(0.13f, 0.76f, 0f), material,
                (new Vector3(0f, -0.32f, 0f), new Vector3(0.22f, 0.64f, 0.24f), Trousers),
                (new Vector3(0f, -0.7f, 0.02f), new Vector3(0.24f, 0.12f, 0.28f), Boots));

            _torch = Part("Torch", _armLeft, new Vector3(0f, -0.7f, 0.05f), material,
                (new Vector3(0f, -0.05f, 0.12f), new Vector3(0.06f, 0.06f, 0.5f), new Color(0.48f, 0.32f, 0.18f, 0f)));
            _torch.localRotation = Quaternion.Euler(0f, 0f, 0f);
            _flame = Part("Flame", _torch, new Vector3(0f, -0.05f, 0.4f), flameMaterial,
                (Vector3.zero, new Vector3(0.1f, 0.1f, 0.1f), new Color(1f, 0.55f, 0.18f, 1f)),
                (new Vector3(0f, 0f, 0.07f), new Vector3(0.06f, 0.06f, 0.07f), new Color(1f, 0.85f, 0.45f, 1f)));
            _torch.gameObject.SetActive(false);
        }

        private static Transform Part(string name, Transform parent, Vector3 pivot, Material material, params (Vector3 center, Vector3 size, Color color)[] boxes)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = pivot;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            foreach (var (center, size, color) in boxes)
            {
                var c = color;
                if (c.a > 0.99f && material.GetFloat("_Emission") < 0.01f)
                {
                    // Vertex alpha is the emission mask in the vertex-lit shader; plain parts carry none.
                    c.a = 0f;
                }
                MeshUtil.AddBox(verts, normals, colors, uvs, tris, center, size, c);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var geo = new GameObject("Mesh");
            geo.transform.SetParent(root, false);
            geo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = geo.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            return root;
        }
    }
}
