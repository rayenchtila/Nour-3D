using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Procedural, time-varying current model: a tidal-modulated base flow that is strongest at the surface,
    /// slowly evolving mesoscale eddies and the orbital motion of surface waves.
    /// Everything that drifts (litter, oil, toxins, particles) samples this one field.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class OceanCurrentField : MonoBehaviour
    {
        public static OceanCurrentField Instance { get; private set; }

        [SerializeField] ExperienceSettings settings;

        public ExperienceSettings Settings => settings;
        public float WaterLevel => settings != null ? settings.waterLevel : 0f;

        public void Configure(ExperienceSettings s) => settings = s;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Water velocity in m/s at a world position.</summary>
        public Vector3 Sample(Vector3 p) => Sample(p, Time.time);

        public Vector3 Sample(Vector3 p, float t)
        {
            ExperienceSettings s = settings;
            if (s == null) return Vector3.zero;

            float depth = Mathf.Max(0f, s.waterLevel - p.y);
            Vector2 dir = s.currentDirection.normalized;

            float tide = 1f + s.tideStrength * Mathf.Sin(t * (2f * Mathf.PI / s.tidePeriod));
            float depthProfile = Mathf.Lerp(1f, 0.55f, 1f - Mathf.Exp(-depth / 12f));
            float surfaceBoost = Mathf.Lerp(s.surfaceDriftBoost, 1f, Mathf.Clamp01(depth / 3f));
            Vector2 flow = dir * (s.currentSpeed * tide * depthProfile * surfaceBoost);

            Vector2 eddy = Noise.Curl(p.x * s.eddyScale + t * 0.004f, p.z * s.eddyScale - t * 0.003f) * (s.eddyStrength * 0.5f);
            Vector2 orbital = depth < 4f ? OceanWaves.OrbitalVelocity(p.x, p.z, t, depth) : Vector2.zero;
            float vertical = (Noise.Perlin(p.x * 0.05f + t * 0.03f, p.z * 0.05f) - 0.5f) * 0.03f;

            return new Vector3(flow.x + eddy.x + orbital.x, vertical, flow.y + eddy.y + orbital.y);
        }

        /// <summary>Surface elevation (mean level + waves) at an x/z position.</summary>
        public float SurfaceY(float x, float z) => WaterLevel + OceanWaves.Height(x, z, Time.time);
    }
}
