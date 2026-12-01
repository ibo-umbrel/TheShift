using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// Ambient lighting baked into vertices: how much open sky each air cell can see (so caves are dark and
    /// overhangs shaded) and the light that glowing blocks throw onto their surroundings.
    /// </summary>
    public static class VoxelLighting
    {
        private static readonly Vector3[] RayDirections;
        private static readonly float[] RayWeights;
        private static readonly float RayWeightSum;

        static VoxelLighting()
        {
            var dirs = new List<Vector3>();
            var weights = new List<float>();
            dirs.Add(Vector3.up);
            weights.Add(1.6f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                dirs.Add(Dir(a, 55f));
                weights.Add(1.0f);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                dirs.Add(Dir(a, 18f));
                weights.Add(0.9f);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                dirs.Add(Dir(a, -35f));
                weights.Add(0.45f);
            }
            RayDirections = dirs.ToArray();
            RayWeights = weights.ToArray();
            float sum = 0f;
            foreach (float w in RayWeights)
            {
                sum += w;
            }
            RayWeightSum = sum;
        }

        private static Vector3 Dir(float azimuth, float elevationDeg)
        {
            float e = elevationDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(azimuth) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(azimuth) * Mathf.Cos(e)).normalized;
        }

        /// <summary>Sky visibility of an air cell in 0..1, cached in the volume.</summary>
        public static float SkyVisibility(VoxelVolume volume, int x, int y, int z)
        {
            if (!volume.InBounds(x, y, z))
            {
                return 1f;
            }
            int index = volume.Index(x, y, z);
            byte cached = volume.SkyVisibility[index];
            if (cached != VoxelVolume.UnknownVisibility)
            {
                return cached / 254f;
            }
            float value = ComputeVisibility(volume, x, y, z);
            volume.SkyVisibility[index] = (byte)Mathf.RoundToInt(value * 254f);
            return value;
        }

        private static float ComputeVisibility(VoxelVolume volume, int cx, int cy, int cz)
        {
            int length = GameConfig.SkyVisibilityRayLength;
            float total = 0f;
            float ox = cx + 0.5f;
            float oy = cy + 0.5f;
            float oz = cz + 0.5f;
            int maxY = volume.MaxSolidY;
            for (int r = 0; r < RayDirections.Length; r++)
            {
                Vector3 d = RayDirections[r];
                float contribution = 1f;
                for (int s = 1; s <= length; s++)
                {
                    float px = ox + d.x * s;
                    float py = oy + d.y * s;
                    float pz = oz + d.z * s;
                    int ix = Mathf.FloorToInt(px);
                    int iy = Mathf.FloorToInt(py);
                    int iz = Mathf.FloorToInt(pz);
                    if ((uint)ix >= (uint)volume.SizeX || (uint)iz >= (uint)volume.SizeZ || iy < 0 || (iy > maxY && d.y >= 0f))
                    {
                        break;
                    }
                    if (volume.IsOpaque(ix, iy, iz))
                    {
                        // Distant blockers let some light around them; close ones shut it out.
                        float t = (float)s / length;
                        contribution = t * t * 0.55f;
                        break;
                    }
                }
                total += contribution * RayWeights[r];
            }
            return total / RayWeightSum;
        }

        /// <summary>Collects emitters that could light anything inside the given box.</summary>
        public static void GatherEmitters(VoxelVolume volume, Vector3Int min, Vector3Int max, List<Vector3Int> result)
        {
            result.Clear();
            int r = Mathf.CeilToInt(GameConfig.BlockLightRadius) + 1;
            foreach (var e in volume.Emitters)
            {
                if (e.x >= min.x - r && e.x <= max.x + r && e.y >= min.y - r && e.y <= max.y + r && e.z >= min.z - r && e.z <= max.z + r)
                {
                    result.Add(e);
                }
            }
        }

        /// <summary>Light reaching an air cell from nearby glowing blocks, with a simple line-of-sight test.</summary>
        public static Color BlockLight(VoxelVolume volume, int x, int y, int z, List<Vector3Int> emitters)
        {
            Color sum = Color.black;
            float radius = GameConfig.BlockLightRadius;
            for (int i = 0; i < emitters.Count; i++)
            {
                Vector3Int e = emitters[i];
                float dx = e.x - x;
                float dy = e.y - y;
                float dz = e.z - z;
                float dist = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                if (dist >= radius)
                {
                    continue;
                }
                if (dist > 1.5f && !LineOfSight(volume, x, y, z, e, dist))
                {
                    continue;
                }
                float f = 1f - dist / radius;
                f *= f;
                BlockType type = volume.Get(e.x, e.y, e.z);
                Color emission = Blocks.Get(type).Emission;
                sum += emission * f;
            }
            sum.r = Mathf.Min(sum.r, 1f);
            sum.g = Mathf.Min(sum.g, 1f);
            sum.b = Mathf.Min(sum.b, 1f);
            return sum;
        }

        private static bool LineOfSight(VoxelVolume volume, int x, int y, int z, Vector3Int target, float dist)
        {
            float sx = x + 0.5f;
            float sy = y + 0.5f;
            float sz = z + 0.5f;
            float tx = target.x + 0.5f;
            float ty = target.y + 0.5f;
            float tz = target.z + 0.5f;
            int steps = Mathf.CeilToInt(dist);
            for (int s = 1; s < steps; s++)
            {
                float t = (float)s / steps;
                int ix = Mathf.FloorToInt(Mathf.Lerp(sx, tx, t));
                int iy = Mathf.FloorToInt(Mathf.Lerp(sy, ty, t));
                int iz = Mathf.FloorToInt(Mathf.Lerp(sz, tz, t));
                if (ix == target.x && iy == target.y && iz == target.z)
                {
                    return true;
                }
                if (volume.IsOpaque(ix, iy, iz))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
