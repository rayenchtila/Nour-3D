using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>One load-bearing line of an abandoned fishing net that must be cut with the line cutter.</summary>
    public sealed class NetStrand : MonoBehaviour, IFocusTarget
    {
        [SerializeField] GhostNet net;
        [SerializeField] ExperienceSettings settings;
        [SerializeField] Transform visual;
        [SerializeField] ParticleSystem snapBurst;
        [SerializeField] Vector3 labelOffset = new Vector3(0f, 0.3f, 0f);

        float lastInput = -10f;
        Vector3 visualScale = Vector3.one;
        float vanish = -1f;

        public bool IsCut { get; private set; }
        public float CutProgress { get; private set; }

        public void Configure(GhostNet owner, ExperienceSettings s, Transform visualRoot, ParticleSystem burst)
        {
            net = owner;
            settings = s;
            visual = visualRoot;
            snapBurst = burst;
            if (visual != null) visualScale = visual.localScale;
        }

        void Awake()
        {
            if (visual != null) visualScale = visual.localScale;
        }

        public bool ApplyCutter(float dt)
        {
            if (IsCut) return false;
            lastInput = Time.time;
            float need = settings != null ? settings.cutSeconds : 2f;
            CutProgress = Mathf.Clamp01(CutProgress + dt / need);
            if (CutProgress >= 1f)
            {
                Cut();
                return true;
            }
            return false;
        }

        void Cut()
        {
            if (IsCut) return;
            IsCut = true;
            CutProgress = 1f;
            vanish = 0f;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (snapBurst != null) snapBurst.Play();
            PollutionEvents.RaiseSfxAt(transform.position, "net_cut");
            if (net != null) net.NotifyCut(this);
            PollutionEvents.RaiseNetStrandCut(this);
        }

        void Update()
        {
            if (!IsCut && CutProgress > 0f && Time.time - lastInput > 0.4f)
                CutProgress = Mathf.Max(0f, CutProgress - Time.deltaTime * 0.4f);

            if (vanish >= 0f && visual != null)
            {
                vanish += Time.deltaTime / 0.6f;
                float k = Mathf.Clamp01(vanish);
                visual.localScale = Vector3.Lerp(visualScale, new Vector3(0.0f, visualScale.y, 0.0f), k * k);
                if (k >= 1f) visual.gameObject.SetActive(false);
            }
        }

        public FocusKind Kind => FocusKind.NetStrand;
        public string DisplayName => IsCut ? "Net line (cut)" : "Tight net line";
        public string StatusLine => IsCut ? "Released" : "Holding the turtle in place";
        public Vector3 LabelAnchor => transform.position + labelOffset;
        public bool IsAvailable => !IsCut;
        public void SetFocused(bool focused) { }
    }
}
