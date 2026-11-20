using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// A green sea turtle. It starts entangled in a ghost net (thrashing, bubbles, distress) and, once freed, glides
    /// away and keeps cruising a loop around the reef. Flipper strokes are driven procedurally.
    /// </summary>
    public sealed class SeaTurtle : MonoBehaviour, IFocusTarget, IScannable
    {
        enum Mode { Entangled, Relief, Cruising }

        [SerializeField] Transform body;
        [SerializeField] Transform[] frontFlippers;  // [0] left, [1] right
        [SerializeField] Transform[] rearFlippers;
        [SerializeField] Transform head;
        [SerializeField] Transform[] route = System.Array.Empty<Transform>();
        [SerializeField] ParticleSystem distressBubbles;
        [SerializeField, Min(0.1f)] float cruiseSpeed = 1.05f;
        [SerializeField, Min(0f)] float terrainClearance = 1.6f;

        Mode mode = Mode.Entangled;
        Vector3 anchorPos;
        Quaternion anchorRot;
        float modeTime;
        int routeIndex;
        float phase;
        float burstSeed;
        Quaternion[] frontRest;
        Quaternion[] rearRest;
        Quaternion headRest;
        bool scanned;

        public bool IsFree => mode != Mode.Entangled;

        public void Configure(Transform bodyT, Transform[] front, Transform[] rear, Transform headT, Transform[] waypoints, ParticleSystem bubbles)
        {
            body = bodyT;
            frontFlippers = front;
            rearFlippers = rear;
            head = headT;
            route = waypoints;
            distressBubbles = bubbles;
        }

        void Awake()
        {
            anchorPos = transform.position;
            anchorRot = transform.rotation;
            burstSeed = Random.value * 100f;
            frontRest = CaptureRest(frontFlippers);
            rearRest = CaptureRest(rearFlippers);
            if (head != null) headRest = head.localRotation;
        }

        static Quaternion[] CaptureRest(Transform[] ts)
        {
            if (ts == null) return System.Array.Empty<Quaternion>();
            var r = new Quaternion[ts.Length];
            for (int i = 0; i < ts.Length; i++) r[i] = ts[i] != null ? ts[i].localRotation : Quaternion.identity;
            return r;
        }

        void Start()
        {
            if (distressBubbles != null && mode == Mode.Entangled) distressBubbles.Play();
        }

        public void Free()
        {
            if (mode != Mode.Entangled) return;
            mode = Mode.Relief;
            modeTime = 0f;
            if (distressBubbles != null) distressBubbles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            PollutionEvents.RaiseSfxAt(transform.position, "turtle_free");
            PollutionEvents.RaiseAnimalFreed(this);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            modeTime += dt;
            switch (mode)
            {
                case Mode.Entangled: UpdateEntangled(dt); break;
                case Mode.Relief: UpdateRelief(dt); break;
                default: UpdateCruising(dt); break;
            }
        }

        void UpdateEntangled(float dt)
        {
            float t = Time.time;
            // Struggle in bursts: smooth noise gates the thrashing so it feels exhausted rather than mechanical.
            float burst = Mathf.SmoothStep(0.15f, 0.85f, Mathf.PerlinNoise(t * 0.45f + burstSeed, 3.1f));
            float thrash = Mathf.Sin(t * 9f) * 38f * burst;
            Pose(frontFlippers, frontRest, new Vector3(0f, 0f, 1f), thrash, 0f, true);
            Pose(rearFlippers, rearRest, new Vector3(0f, 0f, 1f), Mathf.Sin(t * 7f + 1f) * 16f * burst, 0f, true);
            if (head != null) head.localRotation = headRest * Quaternion.Euler(Mathf.Sin(t * 5.3f) * 9f * burst, Mathf.Sin(t * 3.1f) * 14f * burst, 0f);
            transform.position = anchorPos + new Vector3(Mathf.Sin(t * 8f) * 0.035f, Mathf.Sin(t * 6.2f) * 0.03f, 0f) * burst;
            transform.rotation = anchorRot * Quaternion.Euler(Mathf.Sin(t * 4f) * 4f * burst, 0f, Mathf.Sin(t * 5.1f) * 6f * burst);
        }

        void UpdateRelief(float dt)
        {
            Pose(frontFlippers, frontRest, new Vector3(0f, 0f, 1f), Mathf.Sin(Time.time * 2.4f) * 14f, 0f, true);
            Pose(rearFlippers, rearRest, new Vector3(0f, 0f, 1f), 0f, 0f, true);
            transform.position += transform.up * (0.25f * dt);
            if (modeTime > 2.5f)
            {
                mode = Mode.Cruising;
                modeTime = 0f;
                routeIndex = NearestWaypoint();
            }
        }

        void UpdateCruising(float dt)
        {
            if (route == null || route.Length == 0)
            {
                transform.position += transform.forward * (cruiseSpeed * dt);
                AnimateSwim(dt);
                return;
            }
            Transform target = route[routeIndex % route.Length];
            Vector3 to = target.position - transform.position;
            if (to.magnitude < 2.5f)
            {
                routeIndex = (routeIndex + 1) % route.Length;
                target = route[routeIndex];
                to = target.position - transform.position;
            }
            Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 35f * dt);
            Vector3 p = transform.position + transform.forward * (cruiseSpeed * dt);
            p.y += Mathf.Sin(Time.time * 0.6f + burstSeed) * 0.15f * dt;
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                float floor = terrain.SampleHeight(p) + terrain.transform.position.y + terrainClearance;
                p.y = Mathf.Max(p.y, Mathf.Lerp(p.y, floor, 0.5f));
            }
            transform.position = p;
            AnimateSwim(dt);
        }

        void AnimateSwim(float dt)
        {
            // Slow powerful strokes with glide pauses.
            phase += dt * 4.4f;
            float glide = Mathf.SmoothStep(0.25f, 0.6f, Mathf.PerlinNoise(Time.time * 0.12f + burstSeed, 7.7f));
            float stroke = Mathf.Sin(phase) * 32f * glide;
            Pose(frontFlippers, frontRest, new Vector3(0f, 0f, 1f), stroke, 0f, true);
            Pose(rearFlippers, rearRest, new Vector3(0f, 0f, 1f), Mathf.Sin(phase * 0.5f) * 10f * glide, 0f, true);
            if (head != null) head.localRotation = headRest * Quaternion.Euler(Mathf.Sin(phase * 0.5f) * 3f, 0f, 0f);
            if (body != null) body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(phase) * 4f * glide);
        }

        static void Pose(Transform[] ts, Quaternion[] rest, Vector3 axis, float degrees, float lag, bool mirror)
        {
            if (ts == null) return;
            for (int i = 0; i < ts.Length; i++)
            {
                if (ts[i] == null || i >= rest.Length) continue;
                float sign = mirror && i % 2 == 1 ? -1f : 1f;
                ts[i].localRotation = rest[i] * Quaternion.AngleAxis(degrees * sign, axis);
            }
        }

        int NearestWaypoint()
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < route.Length; i++)
            {
                if (route[i] == null) continue;
                float d = (route[i].position - transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        // IFocusTarget
        public FocusKind Kind => FocusKind.Animal;
        public string DisplayName => "Green sea turtle";
        public string StatusLine => IsFree ? "Free and swimming" : "Entangled in a ghost net";
        public Vector3 LabelAnchor => transform.position + Vector3.up * 0.8f;
        public bool IsAvailable => true;
        public void SetFocused(bool focused) { }

        // IScannable
        public bool CanScan => !scanned;
        public string CodexId => "topic_turtle";

        public void CompleteScan()
        {
            if (scanned) return;
            scanned = true;
            PollutionEvents.RaiseScanned(this, CodexId);
        }
    }
}
