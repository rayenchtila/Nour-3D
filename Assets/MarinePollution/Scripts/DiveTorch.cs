using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OceanDiscovery.Pollution
{
    /// <summary>Toggleable dive torch attached to the head.</summary>
    public sealed class DiveTorch : MonoBehaviour
    {
        [SerializeField] Light spot;
        [SerializeField] DiverInput input;
        [SerializeField, Min(0f)] float intensity = 18f;
        bool on;

        public bool IsOn => on;

        public void Configure(Light l, DiverInput i)
        {
            spot = l;
            input = i;
        }

        void Start()
        {
            if (spot != null)
            {
                spot.enabled = false;
                UniversalAdditionalLightData d = spot.GetUniversalAdditionalLightData();
                if (d != null) d.lightCookieSize = Vector2.one;
            }
        }

        void Update()
        {
            if (input != null && input.TorchPressed) Toggle();
            if (spot != null && on)
            {
                // Torches are weaker in murky water – a small, readable coupling to the pollution state.
                float murk = UnderwaterAtmosphere.Instance != null ? UnderwaterAtmosphere.Instance.Murk : 0f;
                spot.intensity = intensity * (1f - 0.35f * murk);
            }
        }

        public void Toggle()
        {
            on = !on;
            if (spot != null) spot.enabled = on;
        }
    }
}
