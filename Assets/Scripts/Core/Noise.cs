using UnityEngine;

namespace Dawnreach.Core
{
    /// <summary>Deterministic hash-based noise, so the world is the same on every run and platform.</summary>
    public static class Noise
    {
        public static uint Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B9u;
                h ^= (uint)x * 0x85EBCA6Bu;
                h = (h << 13) | (h >> 19);
                h ^= (uint)y * 0xC2B2AE35u;
                h = (h << 11) | (h >> 21);
                h ^= (uint)z * 0x27D4EB2Fu;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return h;
            }
        }

        /// <summary>Uniform value in [0,1).</summary>
        public static float Hash01(int x, int y, int z, int seed)
        {
            return (Hash(x, y, z, seed) & 0xFFFFFF) / 16777216f;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        public static float Value2D(float x, float y, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = Smooth(x - x0);
            float fy = Smooth(y - y0);
            float a = Hash01(x0, y0, 0, seed);
            float b = Hash01(x0 + 1, y0, 0, seed);
            float c = Hash01(x0, y0 + 1, 0, seed);
            float d = Hash01(x0 + 1, y0 + 1, 0, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        public static float Value3D(float x, float y, float z, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            int z0 = Mathf.FloorToInt(z);
            float fx = Smooth(x - x0);
            float fy = Smooth(y - y0);
            float fz = Smooth(z - z0);
            float c000 = Hash01(x0, y0, z0, seed);
            float c100 = Hash01(x0 + 1, y0, z0, seed);
            float c010 = Hash01(x0, y0 + 1, z0, seed);
            float c110 = Hash01(x0 + 1, y0 + 1, z0, seed);
            float c001 = Hash01(x0, y0, z0 + 1, seed);
            float c101 = Hash01(x0 + 1, y0, z0 + 1, seed);
            float c011 = Hash01(x0, y0 + 1, z0 + 1, seed);
            float c111 = Hash01(x0 + 1, y0 + 1, z0 + 1, seed);
            float x00 = Mathf.Lerp(c000, c100, fx);
            float x10 = Mathf.Lerp(c010, c110, fx);
            float x01 = Mathf.Lerp(c001, c101, fx);
            float x11 = Mathf.Lerp(c011, c111, fx);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, fy), Mathf.Lerp(x01, x11, fy), fz);
        }

        /// <summary>Fractal 2D noise in roughly [0,1].</summary>
        public static float Fbm2D(float x, float y, int seed, int octaves)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            float total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value2D(x, y, seed + i * 31) * amplitude;
                total += amplitude;
                x *= 2.03f;
                y *= 2.03f;
                amplitude *= 0.5f;
            }
            return sum / total;
        }

        public static float Fbm3D(float x, float y, float z, int seed, int octaves)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            float total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value3D(x, y, z, seed + i * 31) * amplitude;
                total += amplitude;
                x *= 2.03f;
                y *= 2.03f;
                z *= 2.03f;
                amplitude *= 0.5f;
            }
            return sum / total;
        }
    }
}
