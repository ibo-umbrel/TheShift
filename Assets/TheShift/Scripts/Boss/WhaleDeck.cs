using System.Collections.Generic;
using System.Globalization;
using TheShift.Player;
using UnityEngine;

namespace TheShift.Boss
{
    /// <summary>
    /// The great whale's back as ground: a voxel grid in the whale's own space, built from the solid columns that
    /// make_boss.py writes (WhaleDeck.txt). The blight and the Tenant's stump are separate layers, so they stop
    /// being solid when they burn away.
    /// </summary>
    public sealed class WhaleDeck : IPlayerFrame
    {
        public const int KindBody = 0;
        public const int KindBlight = 1;
        public const int KindParasite = 2;

        private struct Run
        {
            public int X;
            public int Y;
            public int ZMin;
            public int ZMax;
            public int Kind;
        }

        private readonly Transform _frame;
        private readonly List<Run> _runs = new List<Run>();
        private readonly bool[] _kindOn = { true, true, true };
        private readonly Vector3 _origin;
        private readonly Vector3 _axisX;
        private readonly Vector3 _axisY;
        private readonly Vector3 _axisZ;
        private bool[] _solid;
        private Vector3Int _min;
        private Vector3Int _size;
        private Matrix4x4 _previous;
        private Matrix4x4 _current;
        private float _dt = 1f / 60f;

        public Vector3 Push { get; set; }
        public float Grip { get; set; } = 1f;
        public Quaternion Rotation => _frame.rotation;
        public Vector3Int Min => _min;
        public Vector3Int Max => _min + _size - Vector3Int.one;

        /// <param name="frame">The whale's root; its local space is the grid (one unit per block).</param>
        /// <param name="origin">Where voxel (0, 0, 0) of the Blender model lies in that space.</param>
        public WhaleDeck(Transform frame, TextAsset data, Vector3 origin, Vector3 axisX, Vector3 axisY, Vector3 axisZ)
        {
            _frame = frame;
            _origin = origin;
            _axisX = axisX;
            _axisY = axisY;
            _axisZ = axisZ;
            Parse(data != null ? data.text : "");
            Rebuild();
            _current = _previous = frame.localToWorldMatrix;
        }

        private void Parse(string text)
        {
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }
                string[] p = line.Split(' ');
                if (p.Length < 5)
                {
                    continue;
                }
                _runs.Add(new Run
                {
                    X = int.Parse(p[0], CultureInfo.InvariantCulture),
                    Y = int.Parse(p[1], CultureInfo.InvariantCulture),
                    ZMin = int.Parse(p[2], CultureInfo.InvariantCulture),
                    ZMax = int.Parse(p[3], CultureInfo.InvariantCulture),
                    Kind = int.Parse(p[4], CultureInfo.InvariantCulture)
                });
            }
            if (_runs.Count == 0)
            {
                Debug.LogWarning("[TheShift] Whale deck data missing: the whale's back will not be solid");
            }
        }

        public int RunCount => _runs.Count;

        /// <summary>Makes a layer solid or not (the blight and the stump burn away when the Tenant dies).</summary>
        public void SetKind(int kind, bool solid)
        {
            if (_kindOn[kind] == solid)
            {
                return;
            }
            _kindOn[kind] = solid;
            Rebuild();
        }

        /// <summary>A Blender voxel coordinate in the whale's space.</summary>
        public Vector3 VoxelToLocal(Vector3 voxel)
        {
            return _origin + _axisX * voxel.x + _axisY * voxel.y + _axisZ * voxel.z;
        }

        private Vector3Int VoxelCell(int x, int y, int z)
        {
            return Vector3Int.FloorToInt(VoxelToLocal(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f)));
        }

        private void Rebuild()
        {
            if (_runs.Count == 0)
            {
                _solid = new bool[1];
                _size = Vector3Int.one;
                _min = new Vector3Int(0, -1000, 0);
                return;
            }
            var lo = new Vector3Int(int.MaxValue, int.MaxValue, int.MaxValue);
            var hi = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);
            foreach (var r in _runs)
            {
                Vector3Int a = VoxelCell(r.X, r.Y, r.ZMin);
                Vector3Int b = VoxelCell(r.X, r.Y, r.ZMax);
                lo = Vector3Int.Min(lo, Vector3Int.Min(a, b));
                hi = Vector3Int.Max(hi, Vector3Int.Max(a, b));
            }
            _min = lo;
            _size = hi - lo + Vector3Int.one;
            _solid = new bool[_size.x * _size.y * _size.z];
            foreach (var r in _runs)
            {
                if (!_kindOn[r.Kind])
                {
                    continue;
                }
                for (int z = r.ZMin; z <= r.ZMax; z++)
                {
                    Vector3Int c = VoxelCell(r.X, r.Y, z) - _min;
                    _solid[(c.y * _size.z + c.z) * _size.x + c.x] = true;
                }
            }
        }

        public bool IsSolid(int x, int y, int z)
        {
            x -= _min.x;
            y -= _min.y;
            z -= _min.z;
            if ((uint)x >= (uint)_size.x || (uint)y >= (uint)_size.y || (uint)z >= (uint)_size.z)
            {
                return false;
            }
            return _solid[(y * _size.z + z) * _size.x + x];
        }

        /// <summary>The height to stand at on this column of the grid, searching down from fromY, or int.MinValue.</summary>
        public int StandHeight(int x, int z, int fromY)
        {
            for (int y = Mathf.Min(fromY, Max.y); y >= _min.y; y--)
            {
                if (IsSolid(x, y, z) && !IsSolid(x, y + 1, z) && !IsSolid(x, y + 2, z))
                {
                    return y + 1;
                }
            }
            return int.MinValue;
        }

        /// <summary>Whether a straight line in the grid passes through solid cells (cover from the Glare).</summary>
        public bool Blocked(Vector3 from, Vector3 to)
        {
            float length = Vector3.Distance(from, to);
            int steps = Mathf.CeilToInt(length / 0.4f);
            for (int i = 1; i < steps; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, (float)i / steps);
                if (IsSolid(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z)))
                {
                    return true;
                }
            }
            return false;
        }

        public Vector3 LocalToWorld(Vector3 local)
        {
            return _frame.TransformPoint(local);
        }

        public Vector3 WorldToLocal(Vector3 world)
        {
            return _frame.InverseTransformPoint(world);
        }

        public Vector3 PointVelocity(Vector3 local)
        {
            return (_current.MultiplyPoint3x4(local) - _previous.MultiplyPoint3x4(local)) / _dt;
        }

        /// <summary>Call once per frame after the whale has moved, so point velocities are current.</summary>
        public void Tick(float dt)
        {
            _previous = _current;
            _current = _frame.localToWorldMatrix;
            _dt = Mathf.Max(dt, 1e-4f);
        }

        /// <summary>Forget the previous pose (after a teleport), so the next velocity is not a huge jump.</summary>
        public void ResetMotion()
        {
            _current = _previous = _frame.localToWorldMatrix;
        }
    }
}
