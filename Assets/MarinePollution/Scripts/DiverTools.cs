using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Base class for the four tools on the diver's belt. Tools are plain objects driven by <see cref="DiverToolbelt"/>.</summary>
    public abstract class DiverTool
    {
        protected readonly DiverToolbelt belt;
        protected DiverTool(DiverToolbelt b) => belt = b;

        protected DiverInput Input => belt.Input;
        protected FocusDetector Focus => belt.Focus;
        protected ExperienceSettings Settings => belt.Settings;

        public abstract ToolId Id { get; }
        public abstract string DisplayName { get; }
        public abstract string Description { get; }
        public virtual float Range => Settings != null ? Settings.interactRange : 3.4f;
        /// <summary>0..1 progress of the current timed action (scan / cut / seal), for the HUD ring.</summary>
        public float Progress { get; protected set; }
        public bool IsWorking { get; protected set; }
        public Vector3 WorkPoint { get; protected set; }
        public virtual Color BeamColor => new Color(0.4f, 1f, 0.9f);

        public virtual void OnEquip() { Progress = 0f; IsWorking = false; }
        public virtual void OnUnequip() { Progress = 0f; IsWorking = false; }
        public abstract void Tick(float dt);
        /// <summary>Should the focus outline be shown for this target while this tool is equipped?</summary>
        public abstract bool Accepts(IFocusTarget t);
        /// <summary>One line of context-sensitive guidance for the HUD.</summary>
        public abstract string Prompt(IFocusTarget focus);

        protected string Use => belt.Input.BindingLabel("Use");
        protected string Scan => belt.Input.BindingLabel("Scan");
        protected string Release => belt.Input.BindingLabel("Release");
    }

    /// <summary>Hands + scanner: grab and carry debris, identify things with the scanner.</summary>
    public sealed class GrabberTool : DiverTool
    {
        IScannable scanTarget;
        public GrabberTool(DiverToolbelt b) : base(b) { }

        public override ToolId Id => ToolId.Grabber;
        public override string DisplayName => "Grabber & Scanner";
        public override string Description => "Pick up debris and identify it with the scanner.";

        public override void OnUnequip()
        {
            base.OnUnequip();
            if (!belt.Held.IsExternalCarry) belt.Held.Release();   // a hand keeps what it holds when the tool changes
            scanTarget = null;
        }

        /// <summary>In VR the hands grab (XR Grab Interactable); the trigger belongs to the scanner and the tools.</summary>
        bool HandsGrab => belt.Diver != null && belt.Diver.ExternalHead;

        public override void Tick(float dt)
        {
            HeldItemController held = belt.Held;
            IFocusTarget f = Focus.Current;
            float dist = Focus.CurrentDistance;

            if (!HandsGrab && Input.UsePressed)
            {
                if (held.Held != null) held.Release();
                else if (f is WasteItem w && w.IsAvailable && dist <= Range)
                {
                    if (w.Locked) PollutionEvents.RaiseToast("This drum is still leaking. Seal it with the sealant tool first.", ToastKind.Warning);
                    else held.TryGrab(w);
                }
            }
            if (!HandsGrab && Input.ReleasePressed && held.Held != null) held.Release();

            // Scanner: works on the carried item as well as on whatever is under the reticle.
            IScannable target = null;
            if (held.Held != null) target = held.Held;
            else if (f is IScannable s && dist <= Range) target = s;

            if (Input.ScanHeld && target != null && target.CanScan)
            {
                if (!ReferenceEquals(scanTarget, target)) { scanTarget = target; Progress = 0f; }
                IsWorking = true;
                Progress += dt / Mathf.Max(0.1f, Settings.scanSeconds);
                WorkPoint = target is IFocusTarget ft ? ft.LabelAnchor : Vector3.zero;
                if (Progress >= 1f)
                {
                    target.CompleteScan();
                    Progress = 0f;
                    scanTarget = null;
                    IsWorking = false;
                }
            }
            else
            {
                IsWorking = false;
                Progress = Mathf.MoveTowards(Progress, 0f, dt * 3f);
                if (target == null || !target.CanScan) scanTarget = null;
            }
        }

        public override Color BeamColor => new Color(0.4f, 0.85f, 1f);

        public override bool Accepts(IFocusTarget t) => t is WasteItem || (t is IScannable s && s.CanScan);

        public override string Prompt(IFocusTarget focus)
        {
            HeldItemController held = belt.Held;
            if (held.Held != null)
            {
                string scanHint = held.Held.CanScan ? $"  ·  Hold {Scan} to scan" : string.Empty;
                if (HandsGrab) return $"Let go of the grip over the matching bin{scanHint}";
                return $"Release {Use} over the matching bin{scanHint}";
            }
            if (focus is WasteItem w)
            {
                if (w.Locked) return "Seal the leak first (tool 3)";
                string grab = HandsGrab ? "Squeeze the grip to grab" : $"{Use} grab";
                return w.CanScan ? $"{grab}  ·  Hold {Scan} to scan" : grab;
            }
            if (focus is IScannable s && s.CanScan) return $"Hold {Scan} to scan";
            return string.Empty;
        }
    }

    /// <summary>Line cutter for ghost-net strands.</summary>
    public sealed class CutterTool : DiverTool
    {
        public CutterTool(DiverToolbelt b) : base(b) { }
        public override ToolId Id => ToolId.Cutter;
        public override string DisplayName => "Line cutter";
        public override string Description => "Cuts nets and lines without hurting trapped animals.";
        public override Color BeamColor => new Color(1f, 0.95f, 0.75f);

        public override void Tick(float dt)
        {
            IFocusTarget f = Focus.Current;
            if (Input.UseHeld && f is NetStrand strand && !strand.IsCut && Focus.CurrentDistance <= Range)
            {
                IsWorking = true;
                WorkPoint = strand.transform.position;
                strand.ApplyCutter(dt);
                Progress = strand.CutProgress;
            }
            else
            {
                IsWorking = false;
                Progress = f is NetStrand s2 ? s2.CutProgress : Mathf.MoveTowards(Progress, 0f, dt * 2f);
            }
        }

        public override bool Accepts(IFocusTarget t) => t is NetStrand s && !s.IsCut;
        public override string Prompt(IFocusTarget focus) => focus is NetStrand s && !s.IsCut ? $"Hold {Use} to cut" : string.Empty;
    }

    /// <summary>Sealant gun that clamps leaking drums.</summary>
    public sealed class SealantTool : DiverTool
    {
        public SealantTool(DiverToolbelt b) : base(b) { }
        public override ToolId Id => ToolId.Sealant;
        public override string DisplayName => "Leak sealant";
        public override string Description => "Clamps and seals leaking containers.";
        public override Color BeamColor => new Color(0.45f, 1f, 0.55f);

        public override void Tick(float dt)
        {
            LeakSource leak = LeakOf(Focus.Current);
            if (Input.UseHeld && leak != null && !leak.IsSealed && Focus.CurrentDistance <= Range)
            {
                IsWorking = true;
                WorkPoint = leak.transform.position + Vector3.up * 0.4f;
                leak.ApplySealant(dt);
                Progress = leak.SealProgress;
            }
            else
            {
                IsWorking = false;
                Progress = leak != null ? leak.SealProgress : Mathf.MoveTowards(Progress, 0f, dt * 2f);
            }
        }

        /// <summary>
        /// A leaking drum is a piece of debris and a leak source on one object, and the reticle reports the debris first,
        /// so the leak has to be looked up on the object under the reticle.
        /// </summary>
        static LeakSource LeakOf(IFocusTarget t) => t as LeakSource ?? (t is Component c ? c.GetComponent<LeakSource>() : null);

        public override bool Accepts(IFocusTarget t) { LeakSource l = LeakOf(t); return l != null && !l.IsSealed; }
        public override string Prompt(IFocusTarget focus) { LeakSource l = LeakOf(focus); return l != null && !l.IsSealed ? $"Hold {Use} to seal the leak" : string.Empty; }
    }

    /// <summary>Sorbent skimmer that soaks oil off the surface where the diver aims.</summary>
    public sealed class SkimmerTool : DiverTool
    {
        public SkimmerTool(DiverToolbelt b) : base(b) { }
        public override ToolId Id => ToolId.Skimmer;
        public override string DisplayName => "Sorbent skimmer";
        public override string Description => "Aim at the surface slick and hold to soak up oil.";
        public override float Range => 9f;
        public override Color BeamColor => new Color(1f, 0.72f, 0.3f);

        public bool AimValid { get; private set; }
        public Vector3 AimPoint { get; private set; }
        public float OilUnderAim { get; private set; }

        public override void OnUnequip()
        {
            base.OnUnequip();
            if (OilSpill.Instance != null) OilSpill.Instance.StopAbsorbEffect();
        }

        public override void Tick(float dt)
        {
            Transform head = belt.Diver.Head;
            float waterY = Settings.waterLevel;
            belt.Diver.GetAim(out Vector3 o, out Vector3 d); // the camera ray in third person, the head in first person
            AimValid = false;
            OilUnderAim = 0f;
            if (d.y > 0.03f)
            {
                float t = (waterY - o.y) / d.y;
                if (t > 0.1f && Vector3.Distance(o + d * t, head.position) <= Range) // reach is measured from the diver
                {
                    AimValid = true;
                    AimPoint = o + d * t;
                    PollutionField pf = PollutionField.Instance;
                    if (pf != null) OilUnderAim = pf.SampleOil(AimPoint);
                }
            }

            OilSpill spill = OilSpill.Instance;
            if (Input.UseHeld && AimValid && spill != null)
            {
                IsWorking = true;
                WorkPoint = AimPoint;
                float removed = spill.Skim(AimPoint, dt);
                Progress = spill.Removed01;
                if (removed > 0f) PollutionEvents.RaiseSfx("skim_tick");
            }
            else
            {
                IsWorking = false;
                if (spill != null) spill.StopAbsorbEffect();
                Progress = spill != null ? spill.Removed01 : 0f;
            }
        }

        public override bool Accepts(IFocusTarget t) => false;

        public override string Prompt(IFocusTarget focus)
        {
            if (!AimValid) return "Swim up and aim at the oil on the surface";
            return OilUnderAim > 0.05f ? $"Hold {Use} to soak up oil" : "No oil here – look for the dark slick";
        }
    }
}
