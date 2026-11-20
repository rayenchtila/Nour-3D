using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Small deterministic noise helpers built on <see cref="Mathf.PerlinNoise"/>.</summary>
    public static class Noise
    {
        const float Offset = 1000f; // PerlinNoise mirrors around the origin; keep samples positive.

        public static float Perlin(float x, float y) => Mathf.PerlinNoise(x + Offset, y + Offset);

        /// <summary>Fractal Brownian motion in [0,1].</summary>
        public static float Fbm(float x, float y, int octaves = 4, float lacunarity = 2f, float gain = 0.5f)
        {
            float amp = 0.5f, freq = 1f, sum = 0f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Mathf.PerlinNoise(x * freq + Offset + i * 31.7f, y * freq + Offset + i * 17.3f);
                norm += amp;
                amp *= gain;
                freq *= lacunarity;
            }
            return sum / norm;
        }

        /// <summary>Ridged multifractal in [0,1] – good for reef crests and rock ridges.</summary>
        public static float Ridged(float x, float y, int octaves = 4)
        {
            float amp = 0.5f, freq = 1f, sum = 0f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = Mathf.PerlinNoise(x * freq + Offset + i * 13.1f, y * freq + Offset + i * 7.9f);
                n = 1f - Mathf.Abs(n * 2f - 1f);
                sum += amp * n * n;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.05f;
            }
            return sum / norm;
        }

        /// <summary>Divergence-free 2D vector field derived from the curl of an fbm potential.</summary>
        public static Vector2 Curl(float x, float y)
        {
            const float e = 0.05f;
            float dx = Fbm(x + e, y, 3) - Fbm(x - e, y, 3);
            float dy = Fbm(x, y + e, 3) - Fbm(x, y - e, 3);
            return new Vector2(dy, -dx) / (2f * e);
        }

        /// <summary>Integer hash mapped to [0,1).</summary>
        public static float Hash01(int seed)
        {
            unchecked
            {
                uint x = (uint)seed;
                x ^= x >> 16; x *= 0x7feb352dU;
                x ^= x >> 15; x *= 0x846ca68bU;
                x ^= x >> 16;
                return (x & 0xFFFFFF) / 16777216f;
            }
        }

        public static float Hash01(float a, float b) => Hash01(Mathf.FloorToInt(a * 73.1f) * 7919 + Mathf.FloorToInt(b * 91.7f) * 104729);
    }

    /// <summary>Misc math helpers shared by gameplay systems.</summary>
    public static class MathX
    {
        public static float Damp(float current, float target, float lambda, float dt) =>
            Mathf.Lerp(current, target, 1f - Mathf.Exp(-lambda * dt));

        public static Vector3 Damp(Vector3 current, Vector3 target, float lambda, float dt) =>
            Vector3.Lerp(current, target, 1f - Mathf.Exp(-lambda * dt));

        public static float Remap(float v, float a, float b, float c, float d) =>
            c + (d - c) * Mathf.Clamp01(Mathf.InverseLerp(a, b, v));

        public static float SmoothStep(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public static Vector2 XZ(this Vector3 v) => new Vector2(v.x, v.z);
        public static Vector3 WithY(this Vector3 v, float y) => new Vector3(v.x, y, v.z);
        public static Vector3 FromXZ(Vector2 v, float y = 0f) => new Vector3(v.x, y, v.y);
    }
}
