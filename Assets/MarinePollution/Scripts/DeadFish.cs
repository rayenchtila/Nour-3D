using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>A dead fish that only exists where the water is poisoned and fades away once it recovers.</summary>
    public sealed class DeadFish : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] float threshold = 0.3f;
        [SerializeField] Renderer[] renderers;
        Vector3 baseScale;
        float visible;
        float timer;

        public void Configure(float stressThreshold, Renderer[] r)
        {
            threshold = stressThreshold;
            renderers = r;
        }

        void Awake()
        {
            baseScale = transform.localScale;
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>();
        }

        void Update()
        {
            timer += Time.deltaTime;
            if (timer < 0.3f) return;
            float dt = timer;
            timer = 0f;
            PollutionField pf = PollutionField.Instance;
            EcosystemManager em = EcosystemManager.Instance;
            float stress = pf != null ? pf.Stress01(transform.position) : 0f;
            if (em != null) stress += em.DebrisPressure(transform.position) * 0.5f;
            float target = stress > threshold ? 1f : 0f;
            visible = Mathf.MoveTowards(visible, target, dt * (target > visible ? 0.8f : 0.08f));
            bool show = visible > 0.02f;
            transform.localScale = baseScale * Mathf.SmoothStep(0f, 1f, visible);
            if (renderers != null)
                foreach (Renderer r in renderers) if (r != null && r.enabled != show) r.enabled = show;
        }
    }
}
