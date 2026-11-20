using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Anything alive whose condition depends on the local water: coral, kelp/seagrass, fish schools.
    /// Health relaxes towards an equilibrium set by pollution stress – slowly down, a bit faster back up –
    /// so cleaning visibly revives the reef within a minute or two of play.
    /// </summary>
    public abstract class EcosystemMember : MonoBehaviour
    {
        public static readonly List<EcosystemMember> All = new List<EcosystemMember>();

        [SerializeField, Range(0f, 1f)] protected float health01 = 1f;
        [SerializeField, Min(0.05f)] protected float weight = 1f;
        [SerializeField, Range(0.2f, 2f), Tooltip("How strongly this organism reacts to pollution.")] protected float sensitivity = 1f;

        public float Health01 => health01;
        public float Weight => weight;
        public abstract EcosystemGroup Group { get; }
        protected abstract Vector3 SamplePoint { get; }

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        public void Configure(float w, float sens, float initialHealth = 1f)
        {
            weight = w;
            sensitivity = sens;
            health01 = initialHealth;
        }

        /// <summary>Pollution stress 0..1 at the organism: toxins, oil, nearby litter and the general microplastic load.</summary>
        protected float Stress()
        {
            Vector3 p = SamplePoint;
            PollutionField pf = PollutionField.Instance;
            float s = pf != null ? pf.Stress01(p) : 0f;
            EcosystemManager em = EcosystemManager.Instance;
            if (em != null) s += em.DebrisPressure(p) + em.AmbientStress;
            return Mathf.Clamp01(s * sensitivity);
        }

        protected float EquilibriumHealth()
        {
            float s = Stress();
            return Mathf.Clamp01(1f - (s - 0.1f) * 1.35f);
        }

        /// <summary>Jump straight to the equilibrium for the current world state (used once at dive start).</summary>
        public void SnapToEquilibrium()
        {
            health01 = EquilibriumHealth();
            ApplyHealth(true);
        }

        public void Tick(float dt)
        {
            float target = EquilibriumHealth();
            float rate = target > health01 ? 1f / 28f : 1f / 55f;
            health01 = Mathf.MoveTowards(health01, target, rate * dt);
            ApplyHealth(false);
        }

        protected abstract void ApplyHealth(bool instant);
    }
}
