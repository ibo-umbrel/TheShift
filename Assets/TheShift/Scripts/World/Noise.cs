using UnityEngine;

namespace TheShift.World
{
    /// <summary>Deterministic hash and gradient noise so the world is identical on every run and platform.</summary>
    public static class Noise
    {
        public static uint Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u;
                h ^= (uint)x * 0x85EBCA77u;
                h = (h << 13) | (h >> 19);
                h ^= (uint)y * 0xC2B2AE3Du;
                h = (h << 17) | (h >> 15);
                h ^= (uint)z * 0x27D4EB2Fu;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return h;
            }
        }

        public static float Hash01(int x, int y, int z, int seed)
        {
            return (Hash(x, y, z, seed) & 0xFFFFFF) / 16777215f;
        }

        private static float Fade(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private static float Grad2(int ix, int iy, int seed, float dx, float dy)
        {
            uint h = Hash(ix, iy, 0, seed) & 7;
            switch (h)
            {
                case 0: return dx + dy;
                case 1: return dx - dy;
                case 2: return -dx + dy;
                case 3: return -dx - dy;
                case 4: return dx;
                case 5: return -dx;
                case 6: return dy;
                default: return -dy;
            }
        }

        private static float Grad3(int ix, int iy, int iz, int seed, float dx, float dy, float dz)
        {
            uint h = Hash(ix, iy, iz, seed) % 12;
            switch (h)
            {
                case 0: return dx + dy;
                case 1: return -dx + dy;
                case 2: return dx - dy;
                case 3: return -dx - dy;
                case 4: return dx + dz;
                case 5: return -dx + dz;
                case 6: return dx - dz;
                case 7: return -dx - dz;
                case 8: return dy + dz;
                case 9: return -dy + dz;
                case 10: return dy - dz;
                default: return -dy - dz;
            }
        }

        /// <summary>Perlin noise in roughly [-1, 1].</summary>
        public static float Perlin2(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float u = Fade(fx);
            float v = Fade(fy);
            float a = Mathf.Lerp(Grad2(ix, iy, seed, fx, fy), Grad2(ix + 1, iy, seed, fx - 1f, fy), u);
            float b = Mathf.Lerp(Grad2(ix, iy + 1, seed, fx, fy - 1f), Grad2(ix + 1, iy + 1, seed, fx - 1f, fy - 1f), u);
            return Mathf.Lerp(a, b, v) * 0.9f;
        }

        public static float Perlin3(float x, float y, float z, int seed)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            int iz = Mathf.FloorToInt(z);
            float fx = x - ix;
            float fy = y - iy;
            float fz = z - iz;
            float u = Fade(fx);
            float v = Fade(fy);
            float w = Fade(fz);
            float x00 = Mathf.Lerp(Grad3(ix, iy, iz, seed, fx, fy, fz), Grad3(ix + 1, iy, iz, seed, fx - 1f, fy, fz), u);
            float x10 = Mathf.Lerp(Grad3(ix, iy + 1, iz, seed, fx, fy - 1f, fz), Grad3(ix + 1, iy + 1, iz, seed, fx - 1f, fy - 1f, fz), u);
            float x01 = Mathf.Lerp(Grad3(ix, iy, iz + 1, seed, fx, fy, fz - 1f), Grad3(ix + 1, iy, iz + 1, seed, fx - 1f, fy, fz - 1f), u);
            float x11 = Mathf.Lerp(Grad3(ix, iy + 1, iz + 1, seed, fx, fy - 1f, fz - 1f), Grad3(ix + 1, iy + 1, iz + 1, seed, fx - 1f, fy - 1f, fz - 1f), u);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, v), Mathf.Lerp(x01, x11, v), w);
        }

        public static float Fbm2(float x, float y, int seed, int octaves)
        {
            float sum = 0f;
            float amp = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Perlin2(x, y, seed + i * 101) * amp;
                norm += amp;
                amp *= 0.5f;
                x *= 2.03f;
                y *= 2.03f;
            }
            return sum / norm;
        }
    }
}
