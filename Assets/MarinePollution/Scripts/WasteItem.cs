using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// One piece of marine debris in the world. Owns its gameplay state (scanned / held / sorted),
    /// leaches toxins as it ages, shows biofouling and can be outlined when focused.
    /// Physics lives in the sibling <see cref="BuoyantBody"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(BuoyantBody))]
    public sealed class WasteItem : MonoBehaviour, IFocusTarget, IScannable
    {
        public enum ItemState { Free, Held, Sorted }

        public static readonly List<WasteItem> Active = new List<WasteItem>();
        public static int InitialCount { get; private set; }

        [SerializeField] WasteType type;
        [SerializeField] GameObject highlightProxy;
        [SerializeField] Vector3 labelOffset = new Vector3(0f, 0.22f, 0f);
        [SerializeField] Renderer[] visuals;

        Rigidbody body;
        BuoyantBody buoyancy;
        MaterialPropertyBlock block;
        float lastFouling = -1f;
        float leachTimer;
        float rejectedUntil;
        static readonly int idFouling = Shader.PropertyToID("_Fouling");

        public WasteType Type => type;
        public ItemState State { get; private set; } = ItemState.Free;
        public bool Scanned { get; private set; }
        public Rigidbody Body => body != null ? body : (body = GetComponent<Rigidbody>());
        public BuoyantBody Buoyancy => buoyancy != null ? buoyancy : (buoyancy = GetComponent<BuoyantBody>());
        public bool IsHeld => State == ItemState.Held;
        public bool CanBeSorted => State != ItemState.Sorted && Time.time >= rejectedUntil;
        /// <summary>True while something (e.g. an active leak) prevents the item from being picked up.</summary>
        public bool Locked { get; set; }

        public void Configure(WasteType t, GameObject proxy, Renderer[] renderers)
        {
            type = t;
            highlightProxy = proxy;
            visuals = renderers;
        }

        void OnEnable()
        {
            Active.Add(this);
        }

        void OnDisable()
        {
            Active.Remove(this);
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            buoyancy = GetComponent<BuoyantBody>();
            if (highlightProxy != null) highlightProxy.SetActive(false);
            block = new MaterialPropertyBlock();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Active.Clear();
            InitialCount = 0;
        }

        /// <summary>Total debris pieces present when the dive started (for progress readouts).</summary>
        public static void ResetInitialCount() => InitialCount = Active.Count;

        /// <summary>Debris that only appears later in the dive (net remnants once the turtle is free) joins the total.</summary>
        public static void AddToInitialCount(int count) => InitialCount += count;

        void Update()
        {
            if (State == ItemState.Sorted || type == null) return;

            float f = Buoyancy.Fouling01;
            if (visuals != null && Mathf.Abs(f - lastFouling) > 0.02f)
            {
                lastFouling = f;
                ApplyFouling(f);
            }

            if (type.leachPerSecond > 0f)
            {
                leachTimer += Time.deltaTime;
                if (leachTimer >= 0.5f)
                {
                    float dt = leachTimer;
                    leachTimer = 0f;
                    PollutionField pf = PollutionField.Instance;
                    if (pf != null) pf.AddToxinMass(transform.position, type.leachPerSecond * dt * Mathf.Lerp(0.2f, 1f, f), 3.2f);
                }
            }
        }

        void ApplyFouling(float f)
        {
            if (block == null) block = new MaterialPropertyBlock();
            for (int i = 0; i < visuals.Length; i++)
            {
                Renderer r = visuals[i];
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetFloat(idFouling, f);
                r.SetPropertyBlock(block);
            }
        }

        // ------------------------------------------------------------------ interaction

        public void SetHeld(bool held)
        {
            if (State == ItemState.Sorted) return;
            State = held ? ItemState.Held : ItemState.Free;
            Buoyancy.Simulating = !held;
            Body.useGravity = !held;
            if (held)
            {
                Body.linearDamping = 4f;
                Body.angularDamping = 6f;
                Body.WakeUp();
                PollutionEvents.RaiseItemGrabbed(this);
            }
            else
            {
                Body.linearDamping = 0.05f;
                Body.angularDamping = 1.6f;
                PollutionEvents.RaiseItemReleased(this);
            }
        }

        /// <summary>Called by a bin that refused the item: it is flung out and cannot be re-sorted for a moment.</summary>
        public void Reject(Vector3 outward)
        {
            rejectedUntil = Time.time + 1.6f;
            Body.WakeUp();
            Body.AddForce((Vector3.up * 0.9f + outward.normalized * 0.8f) * Mathf.Max(Body.mass, 0.05f) * 3.2f, ForceMode.Impulse);
            Body.AddTorque(Random.onUnitSphere * Mathf.Max(Body.mass, 0.05f) * 0.6f, ForceMode.Impulse);
        }

        /// <summary>Consumes the item after it was sorted into the correct bin.</summary>
        public void Consume(Transform sink)
        {
            if (State == ItemState.Sorted) return;
            State = ItemState.Sorted;
            Buoyancy.Simulating = false;
            if (highlightProxy != null) highlightProxy.SetActive(false);
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Body.isKinematic = true;
            StartCoroutine(SinkRoutine(sink));
        }

        System.Collections.IEnumerator SinkRoutine(Transform sink)
        {
            Vector3 start = transform.position;
            Vector3 startScale = transform.localScale;
            Vector3 end = sink != null ? sink.position : start + Vector3.down * 0.3f;
            float t = 0f;
            while (t < 0.55f)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 0.55f);
                float e = k * k * (3f - 2f * k);
                transform.position = Vector3.Lerp(start, end, e);
                transform.localScale = startScale * Mathf.Lerp(1f, 0.1f, e);
                yield return null;
            }
            Destroy(gameObject);
        }

        // ------------------------------------------------------------------ IFocusTarget / IScannable

        bool Known => Scanned || (CodexSystem.Instance != null && type != null && CodexSystem.Instance.IsUnlocked(type.id));

        public FocusKind Kind => FocusKind.Waste;
        public string DisplayName => type == null ? "Debris" : (Known ? type.displayName : "Unidentified debris");
        public string StatusLine => type == null ? string.Empty : (Locked ? "Leaking – seal it first" : (Known ? type.category.Label() + " · " + type.materialName : "Not yet identified"));
        public Vector3 LabelAnchor => transform.position + labelOffset;
        public bool IsAvailable => State != ItemState.Sorted && isActiveAndEnabled;

        public void SetFocused(bool focused)
        {
            if (highlightProxy != null && State != ItemState.Sorted) highlightProxy.SetActive(focused);
        }

        public bool CanScan => State != ItemState.Sorted && !Scanned && type != null;
        public string CodexId => type != null ? type.id : null;

        public void CompleteScan()
        {
            if (Scanned || type == null) return;
            Scanned = true;
            PollutionEvents.RaiseScanned(this, type.id);
        }
    }
}
