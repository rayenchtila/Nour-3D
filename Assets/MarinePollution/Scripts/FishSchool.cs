using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// A boids school. The number of fish that stay is tied to the water quality around the school's home range:
    /// in polluted water fish leave (and some turn up dead nearby), in clean water the school fills back up.
    /// </summary>
    public sealed class FishSchool : EcosystemMember
    {
        sealed class Fish
        {
            public Transform t;
            public Vector3 vel;
            public float scale;
            public float targetScale;
            public float seed;
        }

        [SerializeField] GameObject fishPrefab;
        [SerializeField, Min(1)] int maxFish = 16;
        [SerializeField] Vector3 home;
        [SerializeField, Min(2f)] float homeRadius = 12f;
        [SerializeField] Vector2 depthBand = new Vector2(-12f, -4f);
        [SerializeField, Min(0.1f)] float baseSpeed = 1.0f;
        [SerializeField, Min(0.02f)] float fishLength = 0.3f;
        [SerializeField, Range(0f, 0.6f)] float sizeVariation = 0.2f;
        [SerializeField] bool shy = true;

        Fish[] fish;
        Vector3 waypoint;
        float waypointTimer;
        int activeCount;
        DiverController diver;
        float gradientTimer;
        Vector3 pollutionAvoid;

        public override EcosystemGroup Group => EcosystemGroup.Fish;
        protected override Vector3 SamplePoint => home;
        public int ActiveFish => activeCount;
        public int MaxFish => maxFish;

        public void Configure(GameObject prefab, int count, Vector3 homePos, float radius, Vector2 band, float speed, float length, bool isShy)
        {
            fishPrefab = prefab;
            maxFish = count;
            home = homePos;
            homeRadius = radius;
            depthBand = band;
            baseSpeed = speed;
            fishLength = length;
            shy = isShy;
        }

        void Start()
        {
            diver = FindAnyObjectByType<DiverController>();
            fish = new Fish[maxFish];
            for (int i = 0; i < maxFish; i++)
            {
                Vector2 o = Random.insideUnitCircle * homeRadius * 0.6f;
                Vector3 p = new Vector3(home.x + o.x, Random.Range(depthBand.x, depthBand.y), home.z + o.y);
                GameObject go = Instantiate(fishPrefab, p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), transform);
                go.name = "Fish_" + i;
                float s = fishLength * (1f + Random.Range(-sizeVariation, sizeVariation));
                fish[i] = new Fish { t = go.transform, vel = go.transform.forward * baseSpeed, scale = 0f, targetScale = s, seed = Random.value * 100f };
                go.transform.localScale = Vector3.zero;
                go.SetActive(false);
            }
            PickWaypoint();
            ApplyHealth(true);
        }

        void PickWaypoint()
        {
            Vector2 o = Random.insideUnitCircle * homeRadius;
            waypoint = new Vector3(home.x + o.x, Random.Range(depthBand.x, depthBand.y), home.z + o.y);
            waypointTimer = Random.Range(6f, 12f);
        }

        protected override void ApplyHealth(bool instant)
        {
            if (fish == null) return;
            activeCount = Mathf.Clamp(Mathf.CeilToInt(maxFish * health01 - 0.001f), 0, maxFish);
            if (instant)
            {
                for (int i = 0; i < fish.Length; i++)
                {
                    bool on = i < activeCount;
                    fish[i].scale = on ? FullScale(i) : 0f;
                    fish[i].t.gameObject.SetActive(on);
                    fish[i].t.localScale = Vector3.one * fish[i].scale;
                }
            }
        }

        float FullScale(int i) => fish[i].targetScale;

        void Update()
        {
            if (fish == null) return;
            float dt = Time.deltaTime;
            waypointTimer -= dt;
            if (waypointTimer <= 0f) PickWaypoint();

            // Fish that should not be here swim away; new ones swim in from the edge.
            for (int i = 0; i < fish.Length; i++)
            {
                Fish f = fish[i];
                bool want = i < activeCount;
                if (want && !f.t.gameObject.activeSelf)
                {
                    Vector2 edge = Random.insideUnitCircle.normalized * homeRadius * 1.1f;
                    f.t.position = new Vector3(home.x + edge.x, Random.Range(depthBand.x, depthBand.y), home.z + edge.y);
                    f.t.gameObject.SetActive(true);
                }
                float goal = want ? f.targetScale : 0f;
                f.scale = Mathf.MoveTowards(f.scale, goal, dt * f.targetScale * 0.6f);
                f.t.localScale = Vector3.one * f.scale;
                if (!want && f.scale <= 0.001f && f.t.gameObject.activeSelf) f.t.gameObject.SetActive(false);
            }

            // Look up where the water is bad, a few times per second.
            gradientTimer -= dt;
            if (gradientTimer <= 0f)
            {
                gradientTimer = 0.4f;
                pollutionAvoid = PollutionGradient(home);
            }

            Terrain terrain = Terrain.activeTerrain;
            Vector3 diverPos = diver != null ? diver.Head.position : new Vector3(1e6f, 0f, 1e6f);
            for (int i = 0; i < fish.Length; i++)
            {
                Fish f = fish[i];
                if (!f.t.gameObject.activeSelf) continue;
                Vector3 pos = f.t.position;

                Vector3 coh = Vector3.zero, ali = Vector3.zero, sep = Vector3.zero;
                int n = 0;
                for (int j = 0; j < fish.Length; j++)
                {
                    if (j == i || !fish[j].t.gameObject.activeSelf) continue;
                    Vector3 d = fish[j].t.position - pos;
                    float sq = d.sqrMagnitude;
                    if (sq > 16f) continue;
                    coh += fish[j].t.position;
                    ali += fish[j].vel;
                    if (sq < 0.35f + f.scale * f.scale * 6f) sep -= d / Mathf.Max(sq, 0.02f);
                    n++;
                }
                Vector3 steer = Vector3.zero;
                if (n > 0)
                {
                    coh = coh / n - pos;
                    ali = ali / n;
                    steer += coh.normalized * 0.7f + ali.normalized * 0.9f + sep * 0.45f;
                }
                steer += (waypoint - pos).normalized * 0.9f;
                // keep to the home range and depth band
                Vector3 fromHome = pos - home; fromHome.y = 0f;
                if (fromHome.magnitude > homeRadius) steer -= fromHome.normalized * (fromHome.magnitude - homeRadius) * 0.3f;
                if (pos.y < depthBand.x) steer.y += (depthBand.x - pos.y) * 0.8f;
                if (pos.y > depthBand.y) steer.y -= (pos.y - depthBand.y) * 0.8f;
                if (terrain != null)
                {
                    float floor = terrain.SampleHeight(pos) + terrain.transform.position.y + 0.8f;
                    if (pos.y < floor) steer.y += (floor - pos.y) * 2.5f + 0.5f;
                }
                // avoid toxic water
                steer += pollutionAvoid * 2.4f;

                float speed = baseSpeed * (0.85f + 0.3f * Mathf.PerlinNoise(f.seed, Time.time * 0.3f));
                if (shy)
                {
                    Vector3 away = pos - diverPos;
                    float dsq = away.sqrMagnitude;
                    if (dsq < 16f)
                    {
                        steer += away.normalized * (4f - Mathf.Sqrt(dsq)) * 1.8f;
                        speed *= 1.0f + (4f - Mathf.Sqrt(dsq)) * 0.25f;
                    }
                }

                Vector3 desired = steer.sqrMagnitude > 0.0001f ? steer.normalized * speed : f.vel;
                f.vel = Vector3.Lerp(f.vel, desired, 1f - Mathf.Exp(-2.6f * dt));
                float mag = f.vel.magnitude;
                if (mag > speed * 1.8f) f.vel *= speed * 1.8f / mag;
                f.t.position = pos + f.vel * dt;
                if (f.vel.sqrMagnitude > 0.0004f)
                    f.t.rotation = Quaternion.Slerp(f.t.rotation, Quaternion.LookRotation(f.vel, Vector3.up), 1f - Mathf.Exp(-6f * dt));
            }
        }

        static Vector3 PollutionGradient(Vector3 p)
        {
            PollutionField pf = PollutionField.Instance;
            if (pf == null) return Vector3.zero;
            const float e = 4f;
            float c = pf.SampleToxin(p);
            if (c < 0.05f) return Vector3.zero;
            float gx = pf.SampleToxin(p + Vector3.right * e) - pf.SampleToxin(p - Vector3.right * e);
            float gz = pf.SampleToxin(p + Vector3.forward * e) - pf.SampleToxin(p - Vector3.forward * e);
            Vector3 g = new Vector3(-gx, 0f, -gz);
            return g.sqrMagnitude > 1e-6f ? g.normalized * Mathf.Clamp01(c) : Vector3.zero;
        }
    }
}
