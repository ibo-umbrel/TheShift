using System.Collections.Generic;
using TheShift.World;
using UnityEngine;

namespace TheShift.Player
{
    /// <summary>
    /// The arms in view: the right hand swings the pick (wind-up, strike, recovery), the left hand holds the block
    /// that will be placed, and both fly up when the player falls.
    /// </summary>
    public sealed class FirstPersonHands : MonoBehaviour
    {
        private Transform _right;
        private Transform _left;
        private Transform _heldBlock;
        private MeshFilter _heldFilter;
        private Material _litMaterial;
        private BlockType _heldType = BlockType.Air;
        private Transform _torch;
        private Transform _flame;
        private bool _torchOn;

        private float _swing = -1f;
        private float _place = -1f;
        private float _fall;
        private Vector2 _sway;
        private Vector2 _lastLook;
        private PlayerController _player;

        private static readonly Vector3 RightRest = new Vector3(0.4f, -0.4f, 0.5f);
        private static readonly Vector3 LeftRest = new Vector3(-0.38f, -0.42f, 0.55f);

        public float FallPose
        {
            get => _fall;
            set => _fall = Mathf.Clamp01(value);
        }

        public void Initialise(PlayerController player, Transform cameraRig, Material voxelMaterial)
        {
            _player = player;
            transform.SetParent(cameraRig, false);
            _litMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftVertexLit")) { name = "Hands" };
            _litMaterial.SetFloat("_NoFog", 1f);

            _right = BuildArm("Right arm", true);
            _left = BuildArm("Left arm", false);

            var pickModel = Resources.Load<GameObject>("Models/Pickaxe");
            Transform pick;
            if (pickModel != null)
            {
                pick = Instantiate(pickModel).transform;
                foreach (var r in pick.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = _litMaterial;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                pick = BuildFallbackPick();
            }
            pick.name = "Pick";
            pick.SetParent(_right, false);
            pick.localPosition = new Vector3(0.02f, -0.02f, 0.06f);
            pick.localRotation = Quaternion.Euler(38f, -18f, -22f);
            pick.localScale = Vector3.one * 0.44f;

            var held = new GameObject("Held block");
            held.transform.SetParent(_left, false);
            held.transform.localPosition = new Vector3(0.02f, 0.06f, 0.2f);
            held.transform.localRotation = Quaternion.Euler(15f, 35f, 10f);
            held.transform.localScale = Vector3.one * 0.2f;
            _heldFilter = held.AddComponent<MeshFilter>();
            var heldRenderer = held.AddComponent<MeshRenderer>();
            heldRenderer.sharedMaterial = voxelMaterial;
            heldRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _heldBlock = held.transform;
            _heldBlock.gameObject.SetActive(false);
            BuildTorch();
            _left.gameObject.SetActive(false);
        }

        /// <summary>A small voxel torch for the left hand: a wooden stick, a wrapped head and a glowing flame.</summary>
        private void BuildTorch()
        {
            _torch = new GameObject("Torch").transform;
            _torch.SetParent(_left, false);
            _torch.localPosition = new Vector3(0.01f, 0.0f, 0.1f);
            _torch.localRotation = Quaternion.Euler(20f, 0f, 6f);
            var stickMaterial = _litMaterial;
            var flameMaterial = new Material(_litMaterial) { name = "Torch flame" };
            flameMaterial.SetFloat("_Emission", 2.6f);

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            MeshUtil.AddBox(verts, normals, colors, uvs, tris, new Vector3(0, 0.08f, 0), new Vector3(0.045f, 0.36f, 0.045f), new Color(0.48f, 0.32f, 0.18f, 0f));
            MeshUtil.AddBox(verts, normals, colors, uvs, tris, new Vector3(0, 0.26f, 0), new Vector3(0.065f, 0.06f, 0.065f), new Color(0.3f, 0.2f, 0.13f, 0f));
            AddPart(_torch, "Stick", verts, normals, colors, uvs, tris, stickMaterial);

            verts.Clear(); normals.Clear(); colors.Clear(); uvs.Clear(); tris.Clear();
            MeshUtil.AddBox(verts, normals, colors, uvs, tris, new Vector3(0, 0.03f, 0), new Vector3(0.07f, 0.07f, 0.07f), new Color(1f, 0.55f, 0.18f, 1f));
            MeshUtil.AddBox(verts, normals, colors, uvs, tris, new Vector3(0, 0.08f, 0), new Vector3(0.045f, 0.05f, 0.045f), new Color(1f, 0.82f, 0.4f, 1f));
            MeshUtil.AddBox(verts, normals, colors, uvs, tris, new Vector3(0, 0.115f, 0), new Vector3(0.022f, 0.03f, 0.022f), new Color(1f, 0.95f, 0.7f, 1f));
            _flame = new GameObject("Flame").transform;
            _flame.SetParent(_torch, false);
            _flame.localPosition = new Vector3(0, 0.29f, 0);
            AddPart(_flame, "Flame mesh", verts, normals, colors, uvs, tris, flameMaterial);
            _torch.gameObject.SetActive(false);
        }

        private static void AddPart(Transform parent, string name, List<Vector3> verts, List<Vector3> normals, List<Color> colors, List<Vector2> uvs, List<int> tris, Material material)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>While the torch is lit the left hand holds it instead of the block (the hotbar still shows it).</summary>
        public void SetTorch(bool on)
        {
            _torchOn = on;
            _torch.gameObject.SetActive(on);
            _heldBlock.gameObject.SetActive(_heldType != BlockType.Air && !on);
            _left.gameObject.SetActive(on || _heldType != BlockType.Air || _fall > 0.01f);
        }

        private Transform BuildArm(string name, bool right)
        {
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var sleeve = new Color(0.5f, 0.6f, 0.56f);
            var cuff = new Color(0.62f, 0.48f, 0.3f);
            var skin = new Color(0.86f, 0.66f, 0.52f);
            // Sleeve runs back from the hand toward the shoulder.
            MeshUtil.AddBox(verts, normals, colors, uvs, tris, new Vector3(0, -0.02f, -0.24f), new Vector3(0.13f, 0.13f, 0.42f), sleeve);
            MeshUtil.AddBox(verts, normals, colors, uvs, tris, new Vector3(0, -0.02f, -0.03f), new Vector3(0.14f, 0.14f, 0.05f), cuff);
            MeshUtil.AddBox(verts, normals, colors, uvs, tris, new Vector3(0, -0.01f, 0.06f), new Vector3(0.11f, 0.11f, 0.13f), skin);
            MeshUtil.AddBox(verts, normals, colors, uvs, tris, new Vector3(right ? -0.06f : 0.06f, 0.0f, 0.07f), new Vector3(0.04f, 0.05f, 0.08f), skin * 0.95f);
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
            r.sharedMaterial = _litMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;
        }

        private Transform BuildFallbackPick()
        {
            var root = new GameObject("Pick").transform;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            MeshUtil.AddBox(verts, normals, colors, uvs, tris, new Vector3(0, 0.18f, 0), new Vector3(0.04f, 0.5f, 0.04f), new Color(0.45f, 0.3f, 0.18f));
            MeshUtil.AddBox(verts, normals, colors, uvs, tris, new Vector3(0, 0.42f, 0), new Vector3(0.36f, 0.06f, 0.06f), new Color(0.6f, 0.58f, 0.55f));
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            var go = new GameObject("Mesh");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = _litMaterial;
            return root;
        }

        public void SetHeldBlock(ItemStack stack)
        {
            BlockType type = stack.IsEmpty ? BlockType.Air : stack.Type;
            _left.gameObject.SetActive(type != BlockType.Air || _fall > 0.01f || _torchOn);
            _heldBlock.gameObject.SetActive(type != BlockType.Air && !_torchOn);
            if (type == _heldType || type == BlockType.Air)
            {
                _heldType = type;
                return;
            }
            _heldType = type;
            // Mesh a one-block volume so the held block uses the exact world textures.
            var volume = new VoxelVolume(1, 1, 1);
            volume.SetRaw(0, 0, 0, type);
            volume.MaxSolidY = 0;
            var mesher = new ChunkMesher();
            mesher.Build(volume, Vector3Int.zero, Vector3Int.one);
            var mesh = new Mesh { name = "Held " + type };
            var layer = mesher.Opaque.VertexCount > 0 ? mesher.Opaque : mesher.Cutout;
            layer.ApplyTo(mesh);
            var verts = new List<Vector3>();
            mesh.GetVertices(verts);
            for (int i = 0; i < verts.Count; i++)
            {
                verts[i] -= Vector3.one * 0.5f;
            }
            mesh.SetVertices(verts);
            mesh.RecalculateBounds();
            _heldFilter.sharedMesh = mesh;
            _heldBlock.GetComponent<MeshRenderer>().sharedMaterial = mesher.Opaque.VertexCount > 0 ? GameWorld.Instance.OpaqueMaterial : GameWorld.Instance.CutoutMaterial;
        }

        public void Swing()
        {
            if (_swing < 0f || _swing > 0.7f)
            {
                _swing = 0f;
            }
        }

        public void Place()
        {
            _place = 0f;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (_player == null)
            {
                return;
            }

            // Arms lag a touch behind the view, which makes looking around feel physical.
            Vector2 look = new Vector2(_player.Yaw, _player.Pitch);
            Vector2 delta = look - _lastLook;
            _lastLook = look;
            if (Mathf.Abs(delta.x) > 90f)
            {
                delta.x = 0f;
            }
            _sway = Vector2.Lerp(_sway, new Vector2(Mathf.Clamp(-delta.x * 0.004f, -0.05f, 0.05f), Mathf.Clamp(-delta.y * 0.004f, -0.05f, 0.05f)), 1f - Mathf.Exp(-10f * dt));
            float speed = new Vector2(_player.Velocity.x, _player.Velocity.z).magnitude;
            float walk = _player.Grounded ? Mathf.Clamp01(speed / GameConfig.WalkSpeed) : 0f;
            float bobT = _player.DistanceWalked * 2.1f;
            Vector3 bob = new Vector3(Mathf.Cos(bobT) * 0.012f, Mathf.Abs(Mathf.Sin(bobT)) * 0.018f, 0) * walk;
            float breathe = Mathf.Sin(Time.time * 1.6f) * 0.004f;

            // Right arm: the pick.
            Vector3 rPos = RightRest + (Vector3)_sway + bob + Vector3.up * breathe;
            Quaternion rRot = Quaternion.Euler(8f, -12f, 4f);
            if (_swing >= 0f)
            {
                _swing += dt / GameConfig.SwingInterval;
                float s = _swing;
                float windUp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s / 0.35f));
                float strike = Mathf.Clamp01((s - 0.35f) / 0.12f);
                float recover = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s - 0.5f) / 0.5f));
                float angle = windUp * -38f + strike * 95f - recover * 57f;
                rRot = rRot * Quaternion.Euler(-angle, 0, angle * 0.25f);
                rPos += new Vector3(-0.04f, 0.06f, 0.04f) * windUp + new Vector3(-0.06f, -0.1f, 0.12f) * strike * (1f - recover);
                if (_swing >= 1f)
                {
                    _swing = -1f;
                }
            }

            // Left arm: the block, pushed forward when placing.
            Vector3 lPos = LeftRest + (Vector3)_sway * 0.8f + bob * 0.8f + Vector3.up * breathe;
            Quaternion lRot = Quaternion.Euler(5f, 10f, -4f);
            if (_place >= 0f)
            {
                _place += dt / 0.22f;
                float p = Mathf.Sin(Mathf.Clamp01(_place) * Mathf.PI);
                lPos += new Vector3(0.08f, 0.08f, 0.16f) * p;
                lRot = lRot * Quaternion.Euler(-25f * p, 0, 0);
                if (_place >= 1f)
                {
                    _place = -1f;
                }
            }

            // Falling: both arms thrown up into view and flailing against the wind.
            if (_fall > 0.001f)
            {
                _left.gameObject.SetActive(true);
                float t = Time.time;
                Vector3 rFall = new Vector3(0.32f + Mathf.Sin(t * 9f) * 0.03f, 0.05f + Mathf.Sin(t * 11f) * 0.04f, 0.5f);
                Vector3 lFall = new Vector3(-0.34f + Mathf.Sin(t * 8f + 1f) * 0.03f, 0.03f + Mathf.Sin(t * 10f + 2f) * 0.04f, 0.5f);
                Quaternion rF = Quaternion.Euler(-70f + Mathf.Sin(t * 13f) * 8f, -15f, 10f);
                Quaternion lF = Quaternion.Euler(-70f + Mathf.Sin(t * 12f + 1f) * 8f, 15f, -10f);
                rPos = Vector3.Lerp(rPos, rFall, _fall);
                lPos = Vector3.Lerp(lPos, lFall, _fall);
                rRot = Quaternion.Slerp(rRot, rF, _fall);
                lRot = Quaternion.Slerp(lRot, lF, _fall);
            }
            else if (_heldType == BlockType.Air && !_torchOn)
            {
                _left.gameObject.SetActive(false);
            }
            if (_torchOn)
            {
                float t = Time.time;
                _flame.localScale = new Vector3(1f + Mathf.Sin(t * 17f) * 0.08f, 1f + Mathf.PerlinNoise(t * 9f, 0.2f) * 0.3f, 1f + Mathf.Sin(t * 13f + 1f) * 0.08f);
            }

            _right.localPosition = rPos;
            _right.localRotation = rRot;
            _left.localPosition = lPos;
            _left.localRotation = lRot;
        }
    }
}
