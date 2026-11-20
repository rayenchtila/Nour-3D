using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Owns the tool set, tool switching/unlocking, the working beam and hands the per-frame tick to the active tool.
    /// </summary>
    [DefaultExecutionOrder(-5)]
    public sealed class DiverToolbelt : MonoBehaviour
    {
        [SerializeField] DiverInput input;
        [SerializeField] DiverController diver;
        [SerializeField] FocusDetector focus;
        [SerializeField] HeldItemController held;
        [SerializeField] ExperienceSettings settings;
        [SerializeField] LineRenderer beam;
        [SerializeField] Transform beamOrigin;

        DiverTool[] tools;
        readonly bool[] unlocked = { true, true, true, true };   // every tool is in hand from the start: no chapter has to be finished first
        int active;

        public DiverInput Input => input;
        public DiverController Diver => diver;
        public FocusDetector Focus => focus;
        public HeldItemController Held => held;
        public ExperienceSettings Settings => settings;
        public DiverTool Active => tools[active];
        public DiverTool[] Tools => tools;
        public bool ControlEnabled { get; set; } = true;

        public void Configure(DiverInput i, DiverController d, FocusDetector f, HeldItemController h, ExperienceSettings s, LineRenderer lr, Transform lrOrigin)
        {
            input = i;
            diver = d;
            focus = f;
            held = h;
            settings = s;
            beam = lr;
            beamOrigin = lrOrigin;
        }

        /// <summary>Where the working beam starts (the tool in the third-person avatar's hand).</summary>
        public void SetBeamOrigin(Transform origin)
        {
            if (origin != null) beamOrigin = origin;
        }

        void Awake()
        {
            tools = new DiverTool[]
            {
                new GrabberTool(this),
                new CutterTool(this),
                new SealantTool(this),
                new SkimmerTool(this),
            };
            if (beam != null) beam.enabled = false;
        }

        void Start()
        {
            tools[active].OnEquip();
            PollutionEvents.RaiseToolChanged(Active.Id);
        }

        public bool IsUnlocked(ToolId id) => unlocked[(int)id];

        public void Unlock(ToolId id, bool announce = true)
        {
            if (unlocked[(int)id]) return;
            unlocked[(int)id] = true;
            PollutionEvents.RaiseToolUnlocked(id);
            if (announce)
            {
                DiverTool t = tools[(int)id];
                PollutionEvents.RaiseToast($"New tool: {t.DisplayName} (press {(int)id + 1})", ToastKind.Success);
            }
        }

        public void UnlockAll()
        {
            for (int i = 0; i < unlocked.Length; i++) Unlock((ToolId)i, false);
        }

        public void Select(ToolId id)
        {
            int idx = (int)id;
            if (idx == active || !unlocked[idx]) return;
            tools[active].OnUnequip();
            active = idx;
            tools[active].OnEquip();
            PollutionEvents.RaiseToolChanged(Active.Id);
            PollutionEvents.RaiseSfx("tool_switch");
        }

        int NextUnlocked(int from, int dir)
        {
            for (int k = 1; k <= tools.Length; k++)
            {
                int i = ((from + dir * k) % tools.Length + tools.Length) % tools.Length;
                if (unlocked[i]) return i;
            }
            return from;
        }

        void Update()
        {
            if (!ControlEnabled || input == null)
            {
                if (beam != null) beam.enabled = false;
                return;
            }

            int hot = input.ToolHotkey;
            if (hot >= 0 && hot < tools.Length)
            {
                if (unlocked[hot]) Select((ToolId)hot);
                else PollutionEvents.RaiseToast("That tool is not available yet.", ToastKind.Info);
            }
            if (input.ToolNextPressed) Select((ToolId)NextUnlocked(active, 1));
            if (input.ToolPrevPressed) Select((ToolId)NextUnlocked(active, -1));

            DiverTool tool = tools[active];
            focus.MaxRange = tool.Range;
            focus.HighlightFilter = tool.Accepts;
            tool.Tick(Time.deltaTime);
            UpdateBeam(tool);
        }

        void UpdateBeam(DiverTool tool)
        {
            if (beam == null) return;
            bool show = tool.IsWorking && tool.Id != ToolId.Grabber;
            beam.enabled = show;
            if (!show) return;
            Vector3 start = beamOrigin != null ? beamOrigin.position : diver.Head.position;
            Vector3 end = tool.WorkPoint;
            int n = beam.positionCount;
            for (int i = 0; i < n; i++)
            {
                float t = n <= 1 ? 1f : i / (float)(n - 1);
                Vector3 p = Vector3.Lerp(start, end, t);
                // a living wobble along the beam
                Vector3 side = Vector3.Cross((end - start).normalized, Vector3.up) * Mathf.Sin(t * 14f - Time.time * 18f) * 0.012f * Mathf.Sin(t * Mathf.PI);
                beam.SetPosition(i, p + side);
            }
            Color c = tool.BeamColor;
            beam.startColor = new Color(c.r, c.g, c.b, 0.9f);
            beam.endColor = new Color(c.r, c.g, c.b, 0.2f);
        }
    }
}
