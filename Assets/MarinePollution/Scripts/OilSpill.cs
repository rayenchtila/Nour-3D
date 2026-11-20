using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Owns the surface oil spill: seeds the simulated slick, reports how much is left, lets the skimmer remove it
    /// and drops tar balls from the thickest parts so the consequences also reach the seabed.
    /// </summary>
    public sealed class OilSpill : MonoBehaviour
    {
        public static OilSpill Instance { get; private set; }

        [SerializeField] ExperienceSettings settings;
        [SerializeField] Vector3 center = new Vector3(-18f, 0f, 52f);
        [SerializeField, Min(2f)] float radius = 24f;
        [SerializeField, Min(1f)] float mass = 150f;
        [SerializeField] ParticleSystem tarDrops;
        [SerializeField] ParticleSystem absorbEffect;

        float lastReported = 1f;
        float dropTimer;
        bool completedAnnounced;

        public Vector3 Center => center;
        public float Remaining01 => PollutionField.Instance != null ? PollutionField.Instance.OilRemaining01 : 0f;
        public float Removed01 => 1f - Remaining01;

        public void Configure(ExperienceSettings s, Vector3 c, float r, float m, ParticleSystem tar, ParticleSystem absorb)
        {
            settings = s;
            center = c;
            radius = r;
            mass = m;
            tarDrops = tar;
            absorbEffect = absorb;
        }

        void Awake()
        {
            Instance = this;
            // Seed before anything samples the field (the ecosystem snaps to the world state in the director's Start).
            PollutionField pf = PollutionField.Instance;
            if (pf != null && pf.InitialOil <= 0f) pf.SeedOil(center, radius, mass);
            lastReported = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            PollutionField pf = PollutionField.Instance;
            if (pf == null) return;
            float remaining = pf.OilRemaining01;
            if (Mathf.Abs(remaining - lastReported) >= 0.01f)
            {
                lastReported = remaining;
                PollutionEvents.RaiseOilRemainingChanged(remaining);
            }

            dropTimer += Time.deltaTime;
            if (tarDrops != null && dropTimer > 0.7f && remaining > 0.05f)
            {
                dropTimer = 0f;
                // Find a thick patch near the centre of mass to rain tar from.
                Vector3 p = center + new Vector3(Random.Range(-radius, radius), 0f, Random.Range(-radius, radius)) * 0.8f;
                float thick = pf.SampleOil(p);
                if (thick > 0.35f)
                {
                    tarDrops.transform.position = new Vector3(p.x, (settings != null ? settings.waterLevel : 0f) - 0.15f, p.z);
                    tarDrops.Emit(Mathf.RoundToInt(Mathf.Lerp(1f, 5f, thick)));
                }
            }
        }

        /// <summary>Absorbs oil around a world point. Returns mass removed.</summary>
        public float Skim(Vector3 point, float dt)
        {
            PollutionField pf = PollutionField.Instance;
            if (pf == null || settings == null) return 0f;
            float removed = pf.RemoveOil(point, settings.skimRadius, settings.skimRatePerSecond * dt);
            if (absorbEffect != null)
            {
                absorbEffect.transform.position = point;
                if (!absorbEffect.isPlaying) absorbEffect.Play();
            }
            return removed;
        }

        public void StopAbsorbEffect()
        {
            if (absorbEffect != null && absorbEffect.isPlaying) absorbEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        public bool ConsumeCompletionFlag()
        {
            if (completedAnnounced) return false;
            if (Remaining01 <= 0.12f)
            {
                completedAnnounced = true;
                return true;
            }
            return false;
        }
    }
}
