using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Analytic surface wave model. The very same three-wave sum is evaluated in the water shader
    /// (parameters are pushed as global shader arrays) so floating litter rides exactly the waves that are rendered.
    /// </summary>
    public static class OceanWaves
    {
        const int Count = 3;

        struct Wave
        {
            public Vector2 dir;
            public float length;
            public float amplitude;
            public float speed;
            public float phase;
            public float K;
            public float Omega;
        }

        static readonly Wave[] waves = new Wave[Count];
        static readonly Vector4[] packedA = new Vector4[Count]; // dir.x, dir.y, k, amplitude
        static readonly Vector4[] packedB = new Vector4[Count]; // omega, phase, -, -
        static readonly int idA = Shader.PropertyToID("_MP_WaveA");
        static readonly int idB = Shader.PropertyToID("_MP_WaveB");
        static readonly int idTime = Shader.PropertyToID("_MP_WaveTime");

        static OceanWaves()
        {
            Set(0, new Vector2(0.80f, 0.60f), 15f, 0.13f, 1.5f, 0.3f);
            Set(1, new Vector2(-0.45f, 0.89f), 8.5f, 0.07f, 1.2f, 1.7f);
            Set(2, new Vector2(0.15f, -0.99f), 4.2f, 0.035f, 0.9f, 4.1f);
        }

        static void Set(int i, Vector2 dir, float length, float amp, float speed, float phase)
        {
            dir.Normalize();
            float k = 2f * Mathf.PI / length;
            waves[i] = new Wave { dir = dir, length = length, amplitude = amp, speed = speed, phase = phase, K = k, Omega = k * speed };
            packedA[i] = new Vector4(dir.x, dir.y, k, amp);
            packedB[i] = new Vector4(k * speed, phase, 0f, 0f);
        }

        /// <summary>Wave elevation relative to the mean water level.</summary>
        public static float Height(float x, float z, float t)
        {
            float h = 0f;
            for (int i = 0; i < Count; i++)
            {
                ref readonly Wave w = ref waves[i];
                h += w.amplitude * Mathf.Sin(w.K * (w.dir.x * x + w.dir.y * z) - w.Omega * t + w.phase);
            }
            return h;
        }

        /// <summary>Surface normal (pointing up) from the analytic derivative.</summary>
        public static Vector3 Normal(float x, float z, float t)
        {
            float dx = 0f, dz = 0f;
            for (int i = 0; i < Count; i++)
            {
                ref readonly Wave w = ref waves[i];
                float c = w.amplitude * w.K * Mathf.Cos(w.K * (w.dir.x * x + w.dir.y * z) - w.Omega * t + w.phase);
                dx += c * w.dir.x;
                dz += c * w.dir.y;
            }
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        /// <summary>Horizontal orbital velocity of the dominant wave at the given depth below the surface.</summary>
        public static Vector2 OrbitalVelocity(float x, float z, float t, float depth)
        {
            ref readonly Wave w = ref waves[0];
            float decay = Mathf.Exp(-w.K * Mathf.Max(0f, depth));
            float v = w.amplitude * w.Omega * decay * Mathf.Cos(w.K * (w.dir.x * x + w.dir.y * z) - w.Omega * t + w.phase);
            return w.dir * v;
        }

        public static void PushGlobals(float t)
        {
            Shader.SetGlobalVectorArray(idA, packedA);
            Shader.SetGlobalVectorArray(idB, packedB);
            Shader.SetGlobalFloat(idTime, t);
        }
    }
}
