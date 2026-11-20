using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>A coral colony that bleaches in dirty water and recovers when the water is clean again.</summary>
    public sealed class CoralColony : EcosystemMember, IFocusTarget, IScannable
    {
        static bool bleachingLearned;
        static readonly int idHealth = Shader.PropertyToID("_Health");

        [SerializeField] Renderer[] renderers;
        Material[] materials;

        public override EcosystemGroup Group => EcosystemGroup.Coral;
        protected override Vector3 SamplePoint => transform.position;

        public void Bind(Renderer[] r) => renderers = r;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLearned() => bleachingLearned = false;

        void Awake()
        {
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>();
            var list = new System.Collections.Generic.List<Material>();
            foreach (Renderer r in renderers) if (r != null) list.AddRange(r.materials); // instantiates per colony
            materials = list.ToArray();
        }

        void OnDestroy()
        {
            if (materials == null) return;
            foreach (Material m in materials) if (m != null) Destroy(m);
        }

        protected override void ApplyHealth(bool instant)
        {
            if (materials == null) return;
            for (int i = 0; i < materials.Length; i++) if (materials[i] != null) materials[i].SetFloat(idHealth, health01);
        }

        public FocusKind Kind => FocusKind.Animal;
        public string DisplayName => "Coral colony";
        public string StatusLine => health01 > 0.78f ? "Healthy" : health01 > 0.4f ? "Stressed – losing colour" : "Bleached";
        public Vector3 LabelAnchor => transform.position + Vector3.up * 0.9f;
        public bool IsAvailable => health01 < 0.8f;
        public void SetFocused(bool focused) { }

        public bool CanScan => !bleachingLearned && health01 < 0.8f;
        public string CodexId => "topic_bleaching";

        public void CompleteScan()
        {
            if (bleachingLearned) return;
            bleachingLearned = true;
            PollutionEvents.RaiseScanned(this, CodexId);
        }
    }
}
