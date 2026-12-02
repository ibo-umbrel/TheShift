using UnityEngine;

namespace TheShift.Player
{
    /// <summary>
    /// Moving ground the player can stand on, such as the sky whale's back. While attached, the player simulates in
    /// the frame's own voxel grid (one unit per block, axis-aligned), so walking, jumping and step-ups work exactly
    /// as they do on the islands, and the frame carries the player through the world.
    /// </summary>
    public interface IPlayerFrame
    {
        /// <summary>Whether the block cell at these frame coordinates is solid.</summary>
        bool IsSolid(int x, int y, int z);

        Vector3 LocalToWorld(Vector3 local);
        Vector3 WorldToLocal(Vector3 world);
        Quaternion Rotation { get; }

        /// <summary>World velocity of a point fixed to the frame, so leaving it keeps the momentum.</summary>
        Vector3 PointVelocity(Vector3 local);

        /// <summary>Extra acceleration in frame space, such as the wind of a dive (metres per second squared).</summary>
        Vector3 Push { get; }

        /// <summary>Footing from 0 (slick) to 1 (normal). Sneaking always grips fully.</summary>
        float Grip { get; }
    }
}
