using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Physically motivated buoyancy and drag for any Rigidbody in the water:
    /// Archimedes force from the (wavy) surface, quadratic drag relative to the local current, slow flooding of trapped
    /// air ("waterlogging") and biofouling that adds mass – so floating litter really does start to sink over time.
    /// Settled debris obeys a friction threshold and goes to sleep instead of being pushed around forever.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DefaultExecutionOrder(-50)]
    public sealed class BuoyantBody : MonoBehaviour
    {
        const float RhoWater = 1025f;
        const float Gravity = 9.81f;
        const float BedAdhesionBase = 0.04f;       // N
        const float BedAdhesionPerWeight = 0.12f;  // fraction of the item's weight in air

        [SerializeField] WasteType type;
        [SerializeField] ExperienceSettings settings;
        [SerializeField, Range(0f, 1f)] float waterlog01;
        [SerializeField, Range(0f, 1f)] float fouling01;

        Rigidbody rb;
        Renderer[] bounds;
        float volume;
        float dryMass;
        float airVolume;
        float dragArea;
        float groundedUntil;
        bool groundedFlag;
        float sleepCheck;

        /// <summary>Set false while the item is carried or otherwise driven by other systems.</summary>
        public bool Simulating { get; set; } = true;
        public float Waterlog01 => waterlog01;
        public float Fouling01 => fouling01;
        public float SubmergedFraction { get; private set; }
        public bool Grounded => rb != null && (rb.IsSleeping() ? groundedFlag : Time.time < groundedUntil);

        public void Configure(WasteType t, ExperienceSettings s)
        {
            type = t;
            settings = s;
            Rebuild();
        }

        /// <summary>Initial physical state at spawn: 0 = dry/buoyant, 1 = flooded (sinks) and 0..1 fouling.</summary>
        public void SetState(float waterlog, float fouling)
        {
            waterlog01 = Mathf.Clamp01(waterlog);
            fouling01 = Mathf.Clamp01(fouling);
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            Rebuild();
        }

        void Rebuild()
        {
            if (rb == null) rb = GetComponent<Rigidbody>();
            if (type == null) return;
            // 1 mL floor only guards against zero; a bag is ~10 mL, so a larger floor would turn it into a balloon
            volume = Mathf.Max(0.000001f, type.volumeLiters * 0.001f);
            dryMass = Mathf.Max(0.002f, type.massKg);
            airVolume = volume * type.airFraction;
            dragArea = type.dragArea * Mathf.Max(0.05f, type.dragCoefficient);
            bounds = GetComponentsInChildren<Renderer>();
            rb.useGravity = true;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 1.6f;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode = type.heavy ? CollisionDetectionMode.Discrete : CollisionDetectionMode.ContinuousDynamic;
            rb.sleepThreshold = 0.03f;
            UpdateMass();
        }

        void UpdateMass()
        {
            float gain = type != null ? type.foulingMassGain : 0.25f;
            float m = dryMass * (1f + gain * fouling01) + airVolume * waterlog01 * RhoWater;
            rb.mass = Mathf.Max(0.002f, m);
        }

        float VerticalHalfExtent()
        {
            float h = 0.03f;
            if (bounds != null)
            {
                for (int i = 0; i < bounds.Length; i++)
                {
                    Renderer r = bounds[i];
                    if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
                    h = Mathf.Max(h, r.bounds.extents.y);
                }
            }
            return h;
        }

        void OnCollisionEnter(Collision c) => NoteContact(c);
        void OnCollisionStay(Collision c) => NoteContact(c);

        void OnCollisionExit(Collision c) => groundedFlag = false;

        void NoteContact(Collision c)
        {
            if (c.contactCount == 0) return;
            if (c.GetContact(0).normal.y > 0.25f)
            {
                groundedUntil = Time.time + 0.15f;
                groundedFlag = true;
            }
        }

        void FixedUpdate()
        {
            if (!Simulating || type == null || settings == null) return;
            float dt = Time.fixedDeltaTime;
            Vector3 p = rb.worldCenterOfMass;
            float surfaceY = settings.waterLevel + OceanWaves.Height(p.x, p.z, Time.time);
            float h = VerticalHalfExtent();
            float depthOfCenter = surfaceY - p.y;
            float sub = Mathf.Clamp01((depthOfCenter + h) / (2f * h));
            SubmergedFraction = sub;

            bool sleeping = rb.IsSleeping();
            if (sleeping)
            {
                sleepCheck += dt;
                if (sleepCheck < 0.5f) return;
                sleepCheck = 0f;
            }

            // ---- slow ageing (game-time compressed) ----
            float age = dt * (sleeping ? 12.5f : 1f);
            if (sub > 0.5f && waterlog01 < 1f)
            {
                waterlog01 = Mathf.Min(1f, waterlog01 + age * type.waterIngressPerMinute / 60f * settings.waterlogTimeScale);
            }
            fouling01 = Mathf.Min(1f, fouling01 + age * type.foulingPerMinute / 60f * settings.foulingTimeScale * (sub > 0.2f ? 1f : 0.25f));
            UpdateMass();

            float mass = rb.mass;
            // ---- buoyancy ----
            float displaced = volume * sub;
            Vector3 force = Vector3.up * (RhoWater * Gravity * displaced);

            // ---- drag relative to water ----
            OceanCurrentField cur = OceanCurrentField.Instance;
            Vector3 flow = cur != null ? cur.Sample(p) : Vector3.zero;
            bool grounded = Grounded;
            if (grounded) flow *= 0.25f; // boundary layer near the bed
            Vector3 vRel = rb.linearVelocity - flow;
            float speed = vRel.magnitude;
            Vector3 drag = -0.5f * RhoWater * dragArea * speed * vRel * Mathf.Max(sub, 0.02f);
            float maxDrag = mass * speed / Mathf.Max(dt, 1e-4f) * 0.8f;
            if (drag.sqrMagnitude > maxDrag * maxDrag) drag = drag.normalized * maxDrag;

            if (grounded)
            {
                // Settled litter is partly embedded in the sediment: the adhesion term keeps very light items (bags, cups)
                // from skating along the bed in a weak current, while heavy items are governed by ordinary friction.
                float normalForce = Mathf.Max(0f, mass * Gravity - force.y);
                float friction = 0.55f * normalForce + BedAdhesionBase + BedAdhesionPerWeight * mass * Gravity;
                float horizontalDrag = new Vector2(drag.x, drag.z).magnitude;
                if (horizontalDrag < friction) drag = new Vector3(0f, drag.y, 0f);
            }
            force += drag;

            if (type.uprightTorque > 0f && sub > 0.05f && sub < 0.95f)
            {
                Vector3 axis = Vector3.Cross(transform.up, Vector3.up);
                rb.AddTorque(axis * (type.uprightTorque * mass * 0.6f), ForceMode.Force);
            }

            // ---- soft keep-in of the dive area ----
            Vector2 off = p.XZ() - settings.areaCenter;
            float dist = off.magnitude;
            float limit = settings.areaRadius - 4f;
            if (dist > limit)
            {
                Vector3 inward = -new Vector3(off.x, 0f, off.y).normalized;
                force += inward * (mass * (dist - limit) * 0.6f);
            }

            if (sleeping)
            {
                // Wake only if the water would actually move it or float it free of the bed.
                float net = force.y - mass * Gravity;
                float horizontal = new Vector2(force.x, force.z).magnitude;
                if (net > 0.02f * mass * Gravity || horizontal > 0.4f * mass * Gravity)
                {
                    rb.WakeUp();
                    rb.AddForce(force, ForceMode.Force);
                }
                return;
            }
            rb.AddForce(force, ForceMode.Force);
        }
    }
}
