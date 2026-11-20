using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Aggregates the living world into the Ocean Health index and owns the shared debris density map.</summary>
    [DefaultExecutionOrder(-40)]
    public sealed class EcosystemManager : MonoBehaviour
    {
        public static EcosystemManager Instance { get; private set; }

        const int GridSize = 32;
        const float TickInterval = 0.25f;

        [SerializeField] ExperienceSettings settings;
        [SerializeField, Min(40f)] float debrisDomain = 192f;

        readonly float[] debrisGrid = new float[GridSize * GridSize];
        float tickTimer;
        float debrisTimer = 99f;
        float smoothed;
        float lastReported = -100f;
        bool initialized;

        public float OceanHealth => smoothed;
        public float InitialOceanHealth { get; private set; }
        public float CoralHealth01 { get; private set; }
        public float VegetationHealth01 { get; private set; }
        public float FishHealth01 { get; private set; }
        public float WaterQuality01 { get; private set; }
        public float AmbientStress { get; private set; }
        public float DebrisRemaining01 => WasteItem.InitialCount > 0 ? Mathf.Clamp01(WasteItem.Active.Count / (float)WasteItem.InitialCount) : 0f;
        public float BonusHealth { get; set; }

        public void Configure(ExperienceSettings s, float domain)
        {
            settings = s;
            debrisDomain = domain;
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Call once everything is spawned and the pollution field is seeded.</summary>
        public void InitializeWorld()
        {
            RebuildDebrisGrid();
            UpdateAmbient();
            for (int i = 0; i < EcosystemMember.All.Count; i++) EcosystemMember.All[i].SnapToEquilibrium();
            Aggregate();
            smoothed = TargetHealth();
            InitialOceanHealth = smoothed;
            lastReported = smoothed;
            initialized = true;
            PollutionEvents.RaiseOceanHealthChanged(smoothed);
        }

        void Update()
        {
            if (!initialized) return;
            debrisTimer += Time.deltaTime;
            tickTimer += Time.deltaTime;
            if (debrisTimer > 0.5f)
            {
                debrisTimer = 0f;
                RebuildDebrisGrid();
                UpdateAmbient();
            }
            if (tickTimer >= TickInterval)
            {
                float dt = tickTimer;
                tickTimer = 0f;
                var all = EcosystemMember.All;
                for (int i = 0; i < all.Count; i++) all[i].Tick(dt);
                Aggregate();
            }
            smoothed = Mathf.MoveTowards(smoothed, TargetHealth(), Time.deltaTime * 6f);
            if (Mathf.Abs(smoothed - lastReported) >= 0.4f)
            {
                lastReported = smoothed;
                PollutionEvents.RaiseOceanHealthChanged(smoothed);
            }
        }

        float TargetHealth()
        {
            float h = 100f * (0.40f * CoralHealth01 + 0.20f * FishHealth01 + 0.12f * VegetationHealth01 + 0.28f * WaterQuality01);
            return Mathf.Clamp(h + BonusHealth, 0f, 100f);
        }

        void UpdateAmbient()
        {
            // The general microplastic / smothering load that every organism feels while litter remains.
            AmbientStress = 0.46f * DebrisRemaining01;
        }

        void Aggregate()
        {
            float cs = 0, cw = 0, vs = 0, vw = 0, fs = 0, fw = 0;
            var all = EcosystemMember.All;
            for (int i = 0; i < all.Count; i++)
            {
                EcosystemMember m = all[i];
                switch (m.Group)
                {
                    case EcosystemGroup.Coral: cs += m.Health01 * m.Weight; cw += m.Weight; break;
                    case EcosystemGroup.Vegetation: vs += m.Health01 * m.Weight; vw += m.Weight; break;
                    default: fs += m.Health01 * m.Weight; fw += m.Weight; break;
                }
            }
            CoralHealth01 = cw > 0 ? cs / cw : 1f;
            VegetationHealth01 = vw > 0 ? vs / vw : 1f;
            FishHealth01 = fw > 0 ? fs / fw : 1f;

            PollutionField pf = PollutionField.Instance;
            float tox = pf != null ? Mathf.Clamp01(pf.MeanToxin / pf.ToxinMax) : 0f;
            float oil = pf != null && pf.InitialOil > 0f ? pf.OilRemaining01 : 0f;
            WaterQuality01 = Mathf.Clamp01(1f - (tox * 2.2f + oil * 0.45f + DebrisRemaining01 * 0.40f));
        }

        // ------------------------------------------------------------------ debris density

        void RebuildDebrisGrid()
        {
            System.Array.Clear(debrisGrid, 0, debrisGrid.Length);
            Vector2 c = settings != null ? settings.areaCenter : Vector2.zero;
            float half = debrisDomain * 0.5f;
            float cell = debrisDomain / GridSize;
            var items = WasteItem.Active;
            for (int i = 0; i < items.Count; i++)
            {
                WasteItem w = items[i];
                if (w == null || w.State == WasteItem.ItemState.Sorted) continue;
                Vector3 p = w.transform.position;
                int x = Mathf.Clamp(Mathf.FloorToInt((p.x - (c.x - half)) / cell), 0, GridSize - 1);
                int y = Mathf.Clamp(Mathf.FloorToInt((p.z - (c.y - half)) / cell), 0, GridSize - 1);
                debrisGrid[y * GridSize + x] += w.Type != null && w.Type.heavy ? 2f : 1f;
            }
        }

        /// <summary>0..0.45 stress contributed by litter within a few metres of the point.</summary>
        public float DebrisPressure(Vector3 p)
        {
            Vector2 c = settings != null ? settings.areaCenter : Vector2.zero;
            float half = debrisDomain * 0.5f;
            float cell = debrisDomain / GridSize;
            int x = Mathf.FloorToInt((p.x - (c.x - half)) / cell);
            int y = Mathf.FloorToInt((p.z - (c.y - half)) / cell);
            float sum = 0f;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int xx = x + dx, yy = y + dy;
                    if (xx < 0 || yy < 0 || xx >= GridSize || yy >= GridSize) continue;
                    sum += debrisGrid[yy * GridSize + xx] * (dx == 0 && dy == 0 ? 1f : 0.45f);
                }
            return Mathf.Clamp01(sum * 0.045f) * 0.45f;
        }
    }
}
