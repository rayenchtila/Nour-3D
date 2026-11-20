using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Exhaled regulator bubbles that rise from the diver's mouth on a breathing rhythm.</summary>
    public sealed class DiverBubbles : MonoBehaviour
    {
        [SerializeField] ParticleSystem bubbles;
        [SerializeField] DiverController diver;
        [SerializeField, Min(1f)] float interval = 4.6f;
        float timer = 1.5f;

        public void Configure(ParticleSystem ps, DiverController d)
        {
            bubbles = ps;
            diver = d;
        }

        void Update()
        {
            if (bubbles == null) return;
            float effort = diver != null ? diver.Effort : 0f;
            timer -= Time.deltaTime * (1f + effort * 0.8f);
            if (timer > 0f) return;
            timer = interval + Random.Range(-0.6f, 0.6f);
            if (UnderwaterAtmosphere.Instance != null && !UnderwaterAtmosphere.Instance.IsUnderwater) return;
            bubbles.Emit(Random.Range(6, 11));
        }
    }
}
