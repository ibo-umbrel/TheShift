using UnityEngine;

namespace TheShift.Boss
{
    /// <summary>
    /// One of the Tenant's four tentacles: six jointed segments that reach for a target with a few passes of cyclic
    /// coordinate descent each frame, blended in at a set stiffness, and an eye at the wrist (a weak point).
    /// </summary>
    public sealed class TentacleArm
    {
        public enum ArmState
        {
            Idle,
            Rear,
            Slam,
            Pinned,
            Recover,
            Retracted
        }

        private const int SegmentCount = 6;
        private readonly Transform[] _segments = new Transform[SegmentCount];
        private readonly Quaternion[] _before = new Quaternion[SegmentCount];
        private readonly Vector3 _axisLocal;
        private readonly float _segmentLength;
        private readonly Renderer _eyeRenderer;
        private readonly Vector3 _eyeFaceLocal;

        public Transform Root { get; }
        public Transform Eye { get; }
        public Renderer[] Renderers { get; }
        public bool EyeAlive { get; private set; } = true;
        public ArmState State { get; set; } = ArmState.Idle;
        public float StateTime { get; set; }
        /// <summary>Where the tip reaches for, in world space.</summary>
        public Vector3 Target { get; set; }
        /// <summary>How fast the arm follows its target (higher snaps harder).</summary>
        public float Stiffness { get; set; } = 3f;
        /// <summary>The deck point a slam is aimed at, in the whale's space.</summary>
        public Vector3 SlamLocal { get; set; }
        public float Reach => _segmentLength * SegmentCount;

        public TentacleArm(Transform root, Material material)
        {
            Root = root;
            for (int i = 0; i < SegmentCount; i++)
            {
                _segments[i] = ModelRig.Find(root, "Seg_" + i);
            }
            Eye = ModelRig.Find(root, "Eye");
            ModelRig.Rebuild(root, ModelRig.Tentacle);
            Vector3 along = _segments[1].position - _segments[0].position;
            _segmentLength = along.magnitude;
            _axisLocal = _segments[SegmentCount - 1].InverseTransformDirection(along.normalized);
            Renderers = root.GetComponentsInChildren<Renderer>();
            foreach (var r in Renderers)
            {
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            if (Eye != null)
            {
                _eyeRenderer = Eye.GetComponent<Renderer>();
                // The wrist eye looks up in the rest pose.
                _eyeFaceLocal = Eye.InverseTransformDirection(root.up);
            }
        }

        public Vector3 Tip => _segments[SegmentCount - 1].position + _segments[SegmentCount - 1].TransformDirection(_axisLocal) * _segmentLength;
        public Vector3 EyePosition => Eye != null ? Eye.position : Tip;
        public Transform Segment(int i) => _segments[i];

        /// <summary>Bursts the wrist eye. The arm keeps fighting blind.</summary>
        public void PopEye()
        {
            EyeAlive = false;
            if (_eyeRenderer != null)
            {
                _eyeRenderer.enabled = false;
            }
        }

        public void Solve(float dt)
        {
            for (int i = 0; i < SegmentCount; i++)
            {
                _before[i] = _segments[i].localRotation;
            }
            for (int pass = 0; pass < 6; pass++)
            {
                for (int j = SegmentCount - 1; j >= 0; j--)
                {
                    Transform s = _segments[j];
                    Vector3 toTip = Tip - s.position;
                    Vector3 toTarget = Target - s.position;
                    if (toTip.sqrMagnitude < 1e-4f || toTarget.sqrMagnitude < 1e-4f)
                    {
                        continue;
                    }
                    Quaternion q = Quaternion.FromToRotation(toTip, toTarget);
                    // Small steps per joint keep the curl spread along the arm instead of kinking at the tip.
                    s.rotation = Quaternion.Slerp(Quaternion.identity, q, j == 0 ? 0.35f : 0.55f) * s.rotation;
                }
            }
            float k = 1f - Mathf.Exp(-Stiffness * dt);
            for (int i = 0; i < SegmentCount; i++)
            {
                _segments[i].localRotation = Quaternion.Slerp(_before[i], _segments[i].localRotation, k);
            }
        }

        /// <summary>Turns the wrist eye toward a point, a little.</summary>
        public void LookAt(Vector3 world)
        {
            if (Eye == null || !EyeAlive)
            {
                return;
            }
            Vector3 dir = Eye.parent.InverseTransformDirection((world - Eye.position).normalized);
            Quaternion want = Quaternion.FromToRotation(_eyeFaceLocal, dir);
            Eye.localRotation = Quaternion.RotateTowards(Quaternion.identity, want, 50f);
        }
    }
}
