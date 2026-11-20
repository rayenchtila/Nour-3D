using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// A sorting bin on the recovery station. Items released inside its volume are checked against the bin's
    /// category: matches are swallowed (score + education), mismatches are rejected with an explanation.
    /// </summary>
    public sealed class WasteBin : MonoBehaviour, IFocusTarget
    {
        public static readonly List<WasteBin> All = new List<WasteBin>();

        [SerializeField] BinCategory category;
        [SerializeField] Transform mouth;
        [SerializeField] Transform fillVisual;
        [SerializeField] Renderer[] glowRenderers;
        [SerializeField] ParticleSystem acceptBurst;
        [SerializeField] ParticleSystem rejectBurst;
        [SerializeField, Min(0.1f)] float settleSeconds = 0.35f;
        [SerializeField, Min(1)] int visualCapacity = 24;

        readonly Dictionary<WasteItem, float> inside = new Dictionary<WasteItem, float>();
        readonly List<WasteItem> scratch = new List<WasteItem>();
        float pulse;                 // 0..0.55: the rim lights up in the bin's own colour while an item is held over the mouth
        static readonly int idEmission = Shader.PropertyToID("_EmissionColor");
        static readonly int idBaseColor = Shader.PropertyToID("_BaseColor");

        // Result feedback: after every sort attempt the whole bin lights up green (accepted) or red (refused) and a short
        // point light tints the water around it, so the outcome is readable from across the station.
        const float FlashSeconds = 1.7f;
        static readonly Color AcceptColor = new Color(0.37f, 0.83f, 0.55f);
        static readonly Color RejectColor = new Color(0.93f, 0.28f, 0.22f);
        float flash;
        Color flashColor = Color.white;
        Light feedbackLight;

        // The rim and the walls glow through their own material instances (never the shared assets, so one bin lights up
        // without the other four). The baked bin materials were saved without the _EMISSION keyword, so it is switched on
        // here (black at rest: the bins look exactly as baked); the walls are also tinted through _BaseColor, which needs no
        // keyword and therefore still reads in a build whose shader variants were stripped.
        Material[] glowMaterials;
        Color[] glowTint;            // the walls' baked _BaseColor
        Color[] lastEmission;
        Color[] lastTint;
        int rimCount;

        /// <summary>0..1 strength of the result flash that is currently playing (0 when idle).</summary>
        public float FlashStrength => Mathf.Clamp01(flash);
        /// <summary>True when the most recent flash was a refusal (wrong item).</summary>
        public bool LastFlashWasRejection { get; private set; }

        public BinCategory Category => category;
        public int Count { get; private set; }
        public int Rejected { get; private set; }
        public Vector3 MouthPosition => mouth != null ? mouth.position : transform.position;

        public void Configure(BinCategory c, Transform mouthT, Transform fill, Renderer[] glow, ParticleSystem accept, ParticleSystem reject)
        {
            category = c;
            mouth = mouthT;
            fillVisual = fill;
            glowRenderers = glow;
            acceptBurst = accept;
            rejectBurst = reject;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        void Awake()
        {
            UpdateFill();
            CollectGlowTargets();       // at load, so the emissive shader variant is compiled before the first result needs it
        }

        void OnDestroy()
        {
            if (glowMaterials == null) return;
            for (int i = 0; i < glowMaterials.Length; i++)
                if (glowMaterials[i] != null) Destroy(glowMaterials[i]);
        }

        static bool TryGetItem(Collider other, out WasteItem item)
        {
            item = null;
            Rigidbody rb = other.attachedRigidbody;
            return rb != null && rb.TryGetComponent(out item);
        }

        void OnTriggerEnter(Collider other)
        {
            if (!TryGetItem(other, out WasteItem item) || inside.ContainsKey(item)) return;
            inside[item] = 0f;
        }

        void OnTriggerExit(Collider other)
        {
            if (TryGetItem(other, out WasteItem item)) inside.Remove(item);
        }

        void Update()
        {
            if (inside.Count > 0)
            {
                scratch.Clear();
                foreach (var kv in inside) scratch.Add(kv.Key);
                for (int i = 0; i < scratch.Count; i++)
                {
                    WasteItem item = scratch[i];
                    if (item == null || item.State == WasteItem.ItemState.Sorted) { inside.Remove(item); continue; }
                    if (item.IsHeld) { inside[item] = 0f; continue; }
                    if (!item.CanBeSorted) continue;
                    float t = inside[item] + Time.deltaTime;
                    inside[item] = t;
                    if (t >= settleSeconds)
                    {
                        inside.Remove(item);
                        Evaluate(item);
                    }
                }
            }

            // glow feedback
            bool holdingHere = false;
            foreach (var kv in inside) if (kv.Key != null && kv.Key.IsHeld) { holdingHere = true; break; }
            pulse = Mathf.MoveTowards(pulse, holdingHere ? 0.55f : 0f, Time.deltaTime * 2f);
            if (flash > 0f) flash = Mathf.Max(0f, flash - Time.deltaTime / FlashSeconds);
            float k = Mathf.Clamp01(flash * 1.6f);       // holds near full strength for a moment, then fades out
            k = k * k * (3f - 2f * k);
            ApplyGlow(pulse, k);        // cheap: a material is only touched when its colours actually change
            UpdateFeedbackLight(k);
        }

        /// <summary>Immediately sorts an item into this bin (used by assists and automated tests).</summary>
        public bool Deposit(WasteItem item)
        {
            if (item == null || !item.CanBeSorted) return false;
            bool correct = item.Type != null && item.Type.category == category;
            Evaluate(item);
            return correct;
        }

        void Evaluate(WasteItem item)
        {
            bool correct = item.Type != null && item.Type.category == category;
            if (correct)
            {
                Count++;
                Flash(AcceptColor, false);
                if (acceptBurst != null) { acceptBurst.transform.position = MouthPosition; acceptBurst.Play(); }
                PollutionEvents.RaiseSfxAt(MouthPosition, "sort_ok");
                item.Consume(mouth != null ? mouth : transform);
                UpdateFill();
            }
            else
            {
                Rejected++;
                Flash(RejectColor, true);
                if (rejectBurst != null) { rejectBurst.transform.position = MouthPosition; rejectBurst.Play(); }
                PollutionEvents.RaiseSfxAt(MouthPosition, "sort_bad");
                Vector3 outward = item.transform.position - transform.position;
                outward.y = 0f;
                if (outward.sqrMagnitude < 0.01f) outward = transform.forward;
                item.Reject(outward);
            }
            PollutionEvents.RaiseItemSorted(item, this, correct);
        }

        void Flash(Color c, bool rejection)
        {
            flashColor = c;
            flash = 1f;
            LastFlashWasRejection = rejection;
        }

        /// <summary>Gives the rim and the walls their own material instances (the walls share the rim's material asset).</summary>
        void CollectGlowTargets()
        {
            if (glowMaterials != null) return;
            var targets = new List<Renderer>(2);
            if (glowRenderers != null)
                for (int i = 0; i < glowRenderers.Length; i++)
                    if (glowRenderers[i] != null) targets.Add(glowRenderers[i]);
            rimCount = targets.Count;
            Transform walls = transform.Find("Walls");
            if (walls != null && walls.TryGetComponent(out Renderer wallRenderer)) targets.Add(wallRenderer);

            glowMaterials = new Material[targets.Count];
            glowTint = new Color[targets.Count];
            lastEmission = new Color[targets.Count];
            lastTint = new Color[targets.Count];
            for (int i = 0; i < targets.Count; i++)
            {
                Material m = targets[i].material;       // an instance owned by this bin, destroyed in OnDestroy
                glowMaterials[i] = m;
                glowTint[i] = m != null && m.HasProperty(idBaseColor) ? m.GetColor(idBaseColor) : Color.white;
                lastTint[i] = glowTint[i];
                lastEmission[i] = Color.black;
                if (m == null || !m.HasProperty(idEmission)) continue;
                m.EnableKeyword("_EMISSION");
                m.SetColor(idEmission, Color.black);
            }
        }

        void ApplyGlow(float hold, float flashK)
        {
            if (glowMaterials == null) CollectGlowTargets();
            Color own = category.ColorValue();
            // rim: the bin's own colour while an item is held over it, then the result colour; walls: the result colour only
            Color rim = own * (hold * 1.6f) + flashColor * (flashK * 2.6f);
            Color wall = flashColor * (flashK * 0.7f);      // modest: lit albedo plus a strong emission bleaches to white
            for (int i = 0; i < glowMaterials.Length; i++)
            {
                Material m = glowMaterials[i];
                if (m == null) continue;
                bool isRim = i < rimCount;
                Color emit = isRim ? rim : wall;
                if (lastEmission[i] != emit) { lastEmission[i] = emit; m.SetColor(idEmission, emit); }
                if (isRim) continue;
                Color tint = Color.Lerp(glowTint[i], new Color(flashColor.r * 0.8f, flashColor.g * 0.8f, flashColor.b * 0.8f, glowTint[i].a), flashK * 0.75f);
                if (lastTint[i] != tint) { lastTint[i] = tint; m.SetColor(idBaseColor, tint); }
            }
        }

        void UpdateFeedbackLight(float k)
        {
            if (k <= 0.002f)
            {
                if (feedbackLight != null && feedbackLight.enabled) feedbackLight.enabled = false;
                return;
            }
            if (feedbackLight == null)
            {
                var go = new GameObject("FeedbackLight");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 1.4f, -0.5f);
                feedbackLight = go.AddComponent<Light>();
                feedbackLight.type = LightType.Point;
                feedbackLight.range = 4.2f;
                feedbackLight.shadows = LightShadows.None;
            }
            feedbackLight.enabled = true;
            feedbackLight.color = flashColor;
            feedbackLight.intensity = 14f * k;
        }

        void UpdateFill()
        {
            if (fillVisual == null) return;
            float f = Mathf.Clamp01(Count / (float)visualCapacity);
            fillVisual.gameObject.SetActive(Count > 0);
            Vector3 s = fillVisual.localScale;
            s.y = Mathf.Lerp(0.08f, 1f, f);
            fillVisual.localScale = s;
        }

        // IFocusTarget
        public FocusKind Kind => FocusKind.Bin;
        public string DisplayName => category.Label() + " bin";
        public string StatusLine => category.Description();
        public Vector3 LabelAnchor => transform.position + Vector3.up * 1.15f;
        public bool IsAvailable => true;
        public void SetFocused(bool focused) { }
    }

    public static class BinColors
    {
        // parsed once per category: the HUD asks for these every frame for every piece of debris
        static Color[] cache;

        public static Color ColorValue(this BinCategory c)
        {
            if (cache == null)
            {
                var values = (BinCategory[])System.Enum.GetValues(typeof(BinCategory));
                int max = 0;
                foreach (BinCategory v in values) max = Mathf.Max(max, (int)v);
                var table = new Color[max + 1];
                foreach (BinCategory v in values)
                {
                    ColorUtility.TryParseHtmlString(v.Hex(), out Color col);
                    table[(int)v] = col;
                }
                cache = table;
            }
            int i = (int)c;
            if (i >= 0 && i < cache.Length) return cache[i];
            ColorUtility.TryParseHtmlString(c.Hex(), out Color fallback);
            return fallback;
        }
    }
}
