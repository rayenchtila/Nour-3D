using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// What the sea does when the diver hits it from the boat: a fountain of droplets, a ring of foam on the surface, a cloud of
    /// bubbles under it and a trail of bubbles that thins out behind the diver. Strength follows the speed of the impact.
    /// </summary>
    public sealed class WaterEntryEffects : MonoBehaviour
    {
        [SerializeField] DiverController diver;
        [SerializeField] ParticleSystem droplets;
        [SerializeField] ParticleSystem foam;
        [SerializeField] ParticleSystem bubbleBurst;
        [SerializeField] ParticleSystem bubbleTrail;
        [SerializeField, Min(0.1f)] float trailSeconds = 2.4f;

        float trailUntil;
        float trailStrength;

        void OnEnable()
        {
            if (diver != null) diver.WaterEntered += OnEntry;
        }

        void OnDisable()
        {
            if (diver != null) diver.WaterEntered -= OnEntry;
        }

        static void Burst(ParticleSystem ps, Vector3 position, int count)
        {
            if (ps == null || count <= 0) return;
            ps.transform.position = position;
            ps.Emit(count);
        }

        void OnEntry(Vector3 surfacePoint, Vector3 velocity)
        {
            float strength = Mathf.InverseLerp(1.5f, 7.5f, velocity.magnitude);
            Burst(droplets, surfacePoint, Mathf.RoundToInt(Mathf.Lerp(36f, 130f, strength)));
            Burst(foam, surfacePoint + Vector3.up * 0.03f, Mathf.RoundToInt(Mathf.Lerp(12f, 40f, strength)));
            Burst(bubbleBurst, surfacePoint + Vector3.down * 0.45f, Mathf.RoundToInt(Mathf.Lerp(50f, 180f, strength)));
            trailStrength = Mathf.Lerp(0.5f, 1f, strength);
            trailUntil = Time.time + trailSeconds * (0.6f + 0.4f * strength);
            PollutionEvents.RaiseSfxAt(surfacePoint, "splash");
        }

        void Update()
        {
            if (bubbleTrail == null || diver == null) return;
            float left = trailUntil - Time.time;
            var emission = bubbleTrail.emission;
            emission.rateOverTime = left > 0f ? 70f * trailStrength * Mathf.Clamp01(left / trailSeconds) : 0f;
            if (left > 0f) bubbleTrail.transform.position = diver.Body.position;
        }
    }
}
