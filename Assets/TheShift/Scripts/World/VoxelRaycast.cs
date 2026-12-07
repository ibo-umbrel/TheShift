using UnityEngine;

namespace TheShift.World
{
    public struct VoxelHit
    {
        public Vector3Int Block;
        public Vector3Int Normal;
        public float Distance;
        public BlockType Type;
    }

    /// <summary>Anything blocks can be read from by position: one volume, or the whole streamed world.</summary>
    public interface IVoxelSource
    {
        BlockType Get(int x, int y, int z);
    }

    public static class VoxelRaycast
    {
        /// <summary>Grid traversal (Amanatides and Woo). Hits anything targetable: cubes, plants, lanterns.</summary>
        public static bool Cast(IVoxelSource volume, Vector3 origin, Vector3 direction, float maxDistance, out VoxelHit hit)
        {
            hit = default;
            direction.Normalize();
            int x = Mathf.FloorToInt(origin.x);
            int y = Mathf.FloorToInt(origin.y);
            int z = Mathf.FloorToInt(origin.z);
            int stepX = direction.x > 0 ? 1 : -1;
            int stepY = direction.y > 0 ? 1 : -1;
            int stepZ = direction.z > 0 ? 1 : -1;
            float tDeltaX = Mathf.Abs(direction.x) > 1e-6f ? Mathf.Abs(1f / direction.x) : float.MaxValue;
            float tDeltaY = Mathf.Abs(direction.y) > 1e-6f ? Mathf.Abs(1f / direction.y) : float.MaxValue;
            float tDeltaZ = Mathf.Abs(direction.z) > 1e-6f ? Mathf.Abs(1f / direction.z) : float.MaxValue;
            float tMaxX = Mathf.Abs(direction.x) > 1e-6f ? ((stepX > 0 ? (x + 1 - origin.x) : (origin.x - x)) * tDeltaX) : float.MaxValue;
            float tMaxY = Mathf.Abs(direction.y) > 1e-6f ? ((stepY > 0 ? (y + 1 - origin.y) : (origin.y - y)) * tDeltaY) : float.MaxValue;
            float tMaxZ = Mathf.Abs(direction.z) > 1e-6f ? ((stepZ > 0 ? (z + 1 - origin.z) : (origin.z - z)) * tDeltaZ) : float.MaxValue;
            Vector3Int normal = Vector3Int.zero;
            float t = 0f;
            while (t <= maxDistance)
            {
                BlockType type = volume.Get(x, y, z);
                if (IsTargetable(type))
                {
                    hit.Block = new Vector3Int(x, y, z);
                    hit.Normal = normal;
                    hit.Distance = t;
                    hit.Type = type;
                    return true;
                }
                if (tMaxX < tMaxY && tMaxX < tMaxZ)
                {
                    x += stepX;
                    t = tMaxX;
                    tMaxX += tDeltaX;
                    normal = new Vector3Int(-stepX, 0, 0);
                }
                else if (tMaxY < tMaxZ)
                {
                    y += stepY;
                    t = tMaxY;
                    tMaxY += tDeltaY;
                    normal = new Vector3Int(0, -stepY, 0);
                }
                else
                {
                    z += stepZ;
                    t = tMaxZ;
                    tMaxZ += tDeltaZ;
                    normal = new Vector3Int(0, 0, -stepZ);
                }
            }
            return false;
        }

        public static bool IsTargetable(BlockType type)
        {
            BlockShape shape = Blocks.Get(type).Shape;
            return shape == BlockShape.Cube || shape == BlockShape.Cross || shape == BlockShape.Lantern;
        }
    }
}
