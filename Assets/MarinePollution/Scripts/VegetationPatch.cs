using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Kelp / seagrass that browns and droops under pollution.</summary>
    public sealed class VegetationPatch : EcosystemMember
    {
        static readonly int idHealth = Shader.PropertyToID("_Health");

        [SerializeField] Renderer[] renderers;
        [SerializeField, Range(0.3f, 1f)] float minHeightFactor = 0.62f;
        Material[] materials;
        Vector3 baseScale;

        public override EcosystemGroup Group => EcosystemGroup.Vegetation;
        protected override Vector3 SamplePoint => transform.position;

        void Awake()
        {
            baseScale = transform.localScale;
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>();
            var list = new System.Collections.Generic.List<Material>();
            foreach (Renderer r in renderers) if (r != null) list.AddRange(r.materials);
            materials = list.ToArray();
        }

        void OnDestroy()
        {
            if (materials == null) return;
            foreach (Material m in materials) if (m != null) Destroy(m);
        }

        protected override void ApplyHealth(bool instant)
        {
            if (materials != null)
                for (int i = 0; i < materials.Length; i++) if (materials[i] != null) materials[i].SetFloat(idHealth, health01);
            transform.localScale = new Vector3(baseScale.x, baseScale.y * Mathf.Lerp(minHeightFactor, 1f, health01), baseScale.z);
        }
    }
}
