using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// A corroded drum leaking toxins (and a little oil that rises to the surface) into the pollution field until
    /// the diver clamps the leak with sealant. Teaches "stop the source before you clean up".
    /// </summary>
    public sealed class LeakSource : MonoBehaviour, IFocusTarget, IScannable
    {
        public static readonly List<LeakSource> All = new List<LeakSource>();

        /// <summary>
        /// Most leaks that existed at once. Sealed drums are carried to the bins and leave <see cref="All"/>,
        /// so progress read-outs ("3 of 3") need this remembered total.
        /// </summary>
        public static int Total { get; private set; }

        [SerializeField] ExperienceSettings settings;
        [SerializeField] Transform emitPoint;
        [SerializeField, Min(0f)] float toxinRate = 0.55f;
        [SerializeField, Min(0.5f)] float toxinRadius = 6f;
        [SerializeField, Min(0f)] float oilRate = 0.04f;
        [SerializeField] ParticleSystem plume;
        [SerializeField] ParticleSystem droplets;
        [SerializeField] GameObject clamp;
        [SerializeField] string displayName = "Leaking drum";

        float lastSealInput = -10f;
        float forceTimer;
        public bool IsSealed { get; private set; }
        public float SealProgress { get; private set; }

        public void Configure(ExperienceSettings s, Transform emit, ParticleSystem plumePs, ParticleSystem dropPs, GameObject clampObj)
        {
            settings = s;
            emitPoint = emit;
            plume = plumePs;
            droplets = dropPs;
            clamp = clampObj;
        }

        void OnEnable()
        {
            All.Add(this);
            if (All.Count > Total) Total = All.Count;
        }

        void OnDisable() => All.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            Total = 0;
        }

        WasteItem item;

        void Start()
        {
            item = GetComponent<WasteItem>();
            if (item != null) item.Locked = true;
            if (clamp != null) clamp.SetActive(false);
            if (plume != null) plume.Play();
            if (droplets != null) droplets.Play();
        }

        Vector3 Origin => emitPoint != null ? emitPoint.position : transform.position;

        /// <summary>Releases pollutants for <paramref name="dt"/> seconds (also used to pre-warm the field before the dive).</summary>
        public void EmitFor(float dt)
        {
            if (IsSealed) return;
            PollutionField pf = PollutionField.Instance;
            if (pf == null) return;
            Vector3 o = Origin;
            pf.AddToxinMass(o, toxinRate * dt, toxinRadius);
            if (oilRate > 0f)
            {
                float wl = settings != null ? settings.waterLevel : 0f;
                // Oil rises: it appears at the surface, carried downstream a little.
                OceanCurrentField cur = OceanCurrentField.Instance;
                Vector3 drift = cur != null ? cur.Sample(new Vector3(o.x, wl - 1f, o.z)) * 6f : Vector3.zero;
                pf.AddOilMass(new Vector3(o.x + drift.x, wl, o.z + drift.z), oilRate * dt, 4.5f);
            }
        }

        void Update()
        {
            if (IsSealed) return;
            EmitFor(Time.deltaTime);

            // Bend the plume with the current.
            forceTimer += Time.deltaTime;
            if (plume != null && forceTimer > 0.4f)
            {
                forceTimer = 0f;
                OceanCurrentField cur = OceanCurrentField.Instance;
                if (cur != null)
                {
                    Vector3 v = cur.Sample(Origin);
                    var f = plume.forceOverLifetime;
                    f.enabled = true;
                    f.space = ParticleSystemSimulationSpace.World;
                    f.x = v.x * 3.5f;
                    f.z = v.z * 3.5f;
                }
            }

            // Sealing progress relaxes if the diver stops.
            if (SealProgress > 0f && Time.time - lastSealInput > 0.4f)
                SealProgress = Mathf.Max(0f, SealProgress - Time.deltaTime * 0.35f);
        }

        /// <summary>Applies sealant for <paramref name="dt"/> seconds. Returns true the moment the leak is sealed.</summary>
        public bool ApplySealant(float dt)
        {
            if (IsSealed) return false;
            lastSealInput = Time.time;
            float need = settings != null ? settings.sealSeconds : 3f;
            SealProgress = Mathf.Clamp01(SealProgress + dt / need);
            if (SealProgress >= 1f)
            {
                Seal();
                return true;
            }
            return false;
        }

        public void Seal()
        {
            if (IsSealed) return;
            IsSealed = true;
            SealProgress = 1f;
            if (item != null) item.Locked = false;
            if (clamp != null) clamp.SetActive(true);
            if (plume != null) plume.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (droplets != null) droplets.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            PollutionField pf = PollutionField.Instance;
            if (pf != null) pf.ScrubToxin(Origin, toxinRadius * 0.8f, 0.35f);
            PollutionEvents.RaiseSfxAt(Origin, "seal_done");
            PollutionEvents.RaiseLeakSealed(this);
        }

        // IFocusTarget
        public FocusKind Kind => FocusKind.Leak;
        public string DisplayName => IsSealed ? displayName + " (sealed)" : displayName;
        public string StatusLine => IsSealed ? "Leak stopped" : "Releasing toxins into the water";
        public Vector3 LabelAnchor => transform.position + Vector3.up * 0.95f;
        public bool IsAvailable => true;
        public void SetFocused(bool focused) { }

        // IScannable
        public bool CanScan => !scanned;
        public string CodexId => "topic_leak";
        bool scanned;

        public void CompleteScan()
        {
            if (scanned) return;
            scanned = true;
            PollutionEvents.RaiseScanned(this, CodexId);
        }
    }
}
