using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.UI
{
    /// <summary>
    /// Drives the in-dive HUD (UXML + USS, UI Toolkit only): mission card, ocean health, readouts, pollution map,
    /// toasts, reticle with action progress, world-anchored focus label, objective guidance and the tool bar.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudController : MonoBehaviour
    {
        [SerializeField] ExperienceDirector director;
        [SerializeField] DiverController diver;
        [SerializeField] DiverToolbelt toolbelt;
        [SerializeField] FocusDetector focus;
        [SerializeField] HeldItemController held;
        [SerializeField] MissionManager missions;
        [SerializeField] EcosystemManager ecosystem;
        [SerializeField] ScoreSystem score;
        [SerializeField] ExperienceSettings settings;

        const int MapPixels = 128;
        const int BigMapPixels = 192;       // one texel per metre of the 192 m dive area: the full-screen map is crisper than the corner one
        const float BigMapMargin = 48f;     // panel pixels kept free above and below the full-screen map

        sealed class BinPopup
        {
            public WasteBin bin;
            public VisualElement card;
            public float until;
        }

        struct EdgeCandidate
        {
            public float distance;
            public MarkerLayer.Marker marker;
        }

        UIDocument doc;
        VisualElement root, hud;
        Label missionTitle, missionBrief, healthValue, healthState, healthDelta;
        Label readoutDepth, readoutQuality, readoutDebris, hint, bannerTitle, bannerText;
        TrendArrow qualityArrow;
        Label learnTitle, learnFact, focusName, focusStatus, carryName, carryTarget, scoreValue, scoreSub, guideLabel, boundary, mapKey, learnKey;
        VisualElement objectives, missionMeter, toasts, banner, learnCard, reticleRing, focusLabel, focusChip, guide, guideDiamond, carry, carryChip, mapPanel;
        RingMeter healthRing, reticleProgress;
        MiniMapView minimap;
        MarkerLayer markerLayer;
        VisualElement binFeedback, step;
        Label stepKicker, stepTitle, stepSub;
        StatusGlyph stepGlyph;
        readonly List<MarkerLayer.Marker> markerBuffer = new List<MarkerLayer.Marker>(48);
        readonly List<float> markerDistance = new List<float>(48);
        readonly List<EdgeCandidate> edgeCandidates = new List<EdgeCandidate>(32);
        readonly List<BinPopup> binPopups = new List<BinPopup>(4);
        readonly HashSet<ObjectiveRuntime> announced = new HashSet<ObjectiveRuntime>();
        readonly List<VisualElement> objectiveRows = new List<VisualElement>();
        readonly List<Label> objectiveValues = new List<Label>();

        VisualElement bigMap, bigFrame;
        MiniMapView bigMinimap;
        Label bigTurtleTag, bigMapKey;
        SeaTurtle turtle;

        Texture2D mapTexture;
        Color32[] mapPixels;
        Texture2D bigMapTexture;
        Color32[] bigMapPixels;
        float mapTimer;
        float slowTimer;
        float bannerHideAt;
        float learnHideAt;
        float stepHideAt;
        bool mapVisible = true;
        bool mapExpanded;
        bool markersVisible = true;
        bool bound;
        MissionRuntime shownMission;

        /// <summary>The yellow of the turtle's arrow and of its icon on the map.</summary>
        public static readonly Color TurtleColor = new Color(1f, 0.87f, 0.15f);
        static readonly string[] TurtleText = new string[300];

        static readonly Color Danger = new Color(0.898f, 0.376f, 0.302f);
        static readonly Color Warn = new Color(0.949f, 0.698f, 0.298f);
        static readonly Color Accent = new Color(0.282f, 0.82f, 0.753f);
        static readonly Color Ok = new Color(0.373f, 0.827f, 0.553f);
        static readonly Color Unknown = new Color(0.92f, 0.96f, 0.97f);
        static readonly string[] DistanceText = new string[100];

        const int MaxEdgeMarkers = 8;
        const float EdgeSeparation = 34f;   // panel pixels between two edge arrows, so a cluster of debris reads as one direction

        public void Configure(ExperienceDirector d, DiverController dv, DiverToolbelt tb, FocusDetector f, HeldItemController h, MissionManager m, EcosystemManager e, ScoreSystem s, ExperienceSettings st)
        {
            director = d; diver = dv; toolbelt = tb; focus = f; held = h; missions = m; ecosystem = e; score = s; settings = st;
        }

        void Awake() => doc = GetComponent<UIDocument>();

        void Start() => Bind();

        void OnEnable()
        {
            PollutionEvents.Toast += OnToast;
            PollutionEvents.MissionStarted += OnMissionStarted;
            PollutionEvents.MissionProgressed += OnMissionProgressed;
            PollutionEvents.MissionCompleted += OnMissionCompleted;
            PollutionEvents.CodexUnlocked += OnCodexUnlocked;
            PollutionEvents.ItemSorted += OnItemSorted;
            UserPrefs.Changed += OnPrefs;
        }

        void OnDisable()
        {
            PollutionEvents.Toast -= OnToast;
            PollutionEvents.MissionStarted -= OnMissionStarted;
            PollutionEvents.MissionProgressed -= OnMissionProgressed;
            PollutionEvents.MissionCompleted -= OnMissionCompleted;
            PollutionEvents.CodexUnlocked -= OnCodexUnlocked;
            PollutionEvents.ItemSorted -= OnItemSorted;
            UserPrefs.Changed -= OnPrefs;
        }

        void OnDestroy()
        {
            if (mapTexture != null) Destroy(mapTexture);
            if (bigMapTexture != null) Destroy(bigMapTexture);
        }

        void Bind()
        {
            if (bound) return;
            root = doc.rootVisualElement;
            if (root == null) return;
            hud = root.Q("hud");
            if (hud == null) return;

            missionTitle = root.Q<Label>("mission-title");
            missionBrief = root.Q<Label>("mission-brief");
            objectives = root.Q("objectives");
            missionMeter = root.Q("mission-meter");
            healthRing = root.Q<RingMeter>("health-ring");
            healthValue = root.Q<Label>("health-value");
            healthState = root.Q<Label>("health-state");
            healthDelta = root.Q<Label>("health-delta");
            readoutDepth = root.Q<Label>("readout-depth");
            readoutQuality = root.Q<Label>("readout-quality");
            qualityArrow = root.Q<TrendArrow>("readout-quality-arrow");
            readoutDebris = root.Q<Label>("readout-debris");
            mapPanel = root.Q("map-panel");
            minimap = root.Q<MiniMapView>("minimap");
            mapKey = root.Q<Label>("map-key");
            bigMap = root.Q("bigmap");
            bigFrame = root.Q("bigmap-frame");
            bigMinimap = root.Q<MiniMapView>("bigmap-view");
            bigTurtleTag = root.Q<Label>("bigmap-turtle-tag");
            bigMapKey = root.Q<Label>("bigmap-key");
            bigMap.RegisterCallback<GeometryChangedEvent>(_ => LayoutBigMap());
            turtle = Object.FindAnyObjectByType<SeaTurtle>();
            toasts = root.Q("toasts");
            banner = root.Q("banner");
            bannerTitle = root.Q<Label>("banner-title");
            bannerText = root.Q<Label>("banner-text");
            learnCard = root.Q("learn-card");
            learnTitle = root.Q<Label>("learn-title");
            learnFact = root.Q<Label>("learn-fact");
            learnKey = root.Q<Label>("learn-key");
            reticleRing = root.Q("reticle-ring");
            reticleProgress = root.Q<RingMeter>("reticle-progress");
            focusLabel = root.Q("focus-label");
            focusChip = root.Q("focus-chip");
            focusName = root.Q<Label>("focus-name");
            focusStatus = root.Q<Label>("focus-status");
            guide = root.Q("guide");
            guideDiamond = root.Q("guide-diamond");
            guideLabel = root.Q<Label>("guide-label");
            boundary = root.Q<Label>("boundary");
            hint = root.Q<Label>("hint");
            carry = root.Q("carry");
            carryChip = root.Q("carry-chip");
            carryName = root.Q<Label>("carry-name");
            carryTarget = root.Q<Label>("carry-target");
            scoreValue = root.Q<Label>("score-value");
            scoreSub = root.Q<Label>("score-sub");
            markerLayer = root.Q<MarkerLayer>("markers");
            binFeedback = root.Q("bin-feedback");
            step = root.Q("step");
            stepKicker = root.Q<Label>("step-kicker");
            stepTitle = root.Q<Label>("step-title");
            stepSub = root.Q<Label>("step-sub");
            stepGlyph = root.Q<StatusGlyph>("step-glyph");
            stepGlyph.Set(StatusGlyph.GlyphKind.Success, Ok);

            reticleProgress.Thickness = 3f;
            reticleProgress.ShowTrack = false;
            reticleProgress.Fill = Accent;
            healthRing.Thickness = 7f;

            mapTexture = new Texture2D(MapPixels, MapPixels, TextureFormat.RGBA32, false, true)
            {
                name = "MP_MiniMap",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            mapPixels = new Color32[MapPixels * MapPixels];
            minimap.SetTexture(mapTexture);

            mapVisible = UserPrefs.ShowMiniMap;
            markersVisible = UserPrefs.ShowMarkers;
            ApplyMapVisibility();
            bound = true;
            hud.style.display = DisplayStyle.None;
            RefreshKeyLabels();
        }

        void OnPrefs()
        {
            if (!bound) return;
            mapVisible = UserPrefs.ShowMiniMap;
            markersVisible = UserPrefs.ShowMarkers;
            ApplyMapVisibility();
        }

        void ApplyMapVisibility() => mapPanel.style.display = mapVisible ? DisplayStyle.Flex : DisplayStyle.None;

        void RefreshKeyLabels()
        {
            if (toolbelt == null || toolbelt.Input == null) return;
            DiverInput inp = toolbelt.Input;
            string codexKey = inp.BindingLabel("Codex");
            string mapKeyLabel = inp.BindingLabel("Map");
            if (!string.IsNullOrEmpty(codexKey)) learnKey.text = codexKey.ToUpperInvariant();
            if (!string.IsNullOrEmpty(mapKeyLabel))
            {
                mapKey.text = mapKeyLabel.ToUpperInvariant();
                bigMapKey.text = mapKeyLabel.ToUpperInvariant();
            }
        }

        // ------------------------------------------------------------------ events

        void OnToast(string message, ToastKind kind)
        {
            if (!bound) return;
            var el = new VisualElement();
            el.AddToClassList("toast");
            el.AddToClassList("toast--" + kind.ToString().ToLowerInvariant());
            var label = new Label(message);
            label.AddToClassList("toast__text");
            label.pickingMode = PickingMode.Ignore;
            el.pickingMode = PickingMode.Ignore;
            el.Add(label);
            toasts.Add(el);
            while (toasts.childCount > 3) toasts.RemoveAt(0);
            el.schedule.Execute(() => el.AddToClassList("is-in")).StartingIn(20);
            long life = kind == ToastKind.Learn ? 6500 : 4200;
            el.schedule.Execute(() => el.RemoveFromClassList("is-in")).StartingIn(life);
            el.schedule.Execute(() => { if (el.parent != null) el.parent.Remove(el); }).StartingIn(life + 400);
        }

        void OnMissionStarted(MissionRuntime m)
        {
            if (!bound) return;
            ShowMission(m);
            step.RemoveFromClassList("is-in");      // the previous chapter's celebration makes room for the new briefing
            stepHideAt = 0f;
            bannerTitle.text = m.def.title;
            bannerText.text = m.def.briefing;
            banner.AddToClassList("is-in");
            bannerHideAt = Time.unscaledTime + 8f;
            PollutionEvents.RaiseToast("New objective: " + m.def.title, ToastKind.Info);
        }

        void OnMissionProgressed(MissionRuntime m)
        {
            if (!bound || m != shownMission) return;
            RefreshObjectives(m);
        }

        void OnMissionCompleted(MissionRuntime m)
        {
            if (!bound) return;
            if (m == shownMission) RefreshObjectives(m);   // a chapter finished out of order is not the one on the card
            // the chapter's last step is celebrated as the chapter itself: banner for the lesson, toast for the bonus
            string note = ((m.def.completionNote ?? string.Empty) + " " + (m.def.lesson ?? string.Empty)).Trim();
            if (note.Length == 0) note = "Well done, the site is a little cleaner.";
            ShowStepBanner("CHAPTER " + m.number + " COMPLETE", m.def.title, note, 6.5f);
            PollutionEvents.RaiseToast("Chapter bonus · +" + m.def.completionBonus, ToastKind.Success);
        }

        // ------------------------------------------------------------------ step + bin feedback

        void AnnounceStep(MissionRuntime m, ObjectiveRuntime done)
        {
            string next = null;
            foreach (ObjectiveRuntime o in m.objectives)
                if (!o.Complete) { next = o.def.description; break; }
            ShowStepBanner("STEP COMPLETE", done.def.description, next != null ? "Next: " + next : string.Empty, 4.2f);
            PollutionEvents.RaiseSfx("quiz_right");
        }

        void ShowStepBanner(string kicker, string title, string sub, float seconds)
        {
            stepKicker.text = kicker;
            stepTitle.text = title;
            stepSub.text = sub;
            stepSub.style.display = string.IsNullOrEmpty(sub) ? DisplayStyle.None : DisplayStyle.Flex;
            step.AddToClassList("is-in");
            stepHideAt = Time.unscaledTime + seconds;
            banner.RemoveFromClassList("is-in");    // the celebration takes the place of the chapter intro
            bannerHideAt = 0f;
        }

        static Label MakeLabel(string text, string cssClass)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList(cssClass);
            return l;
        }

        /// <summary>A card over the bin that just took (or refused) an item: check mark and green when it was right, cross and red when it was wrong.</summary>
        void OnItemSorted(WasteItem item, WasteBin bin, bool correct)
        {
            if (!bound || bin == null || binFeedback == null) return;
            // one card at a time: the newest result is the one the player is looking at, and two cards would overlap
            for (int i = 0; i < binPopups.Count; i++) binPopups[i].card.RemoveFromHierarchy();
            binPopups.Clear();

            WasteType type = item != null ? item.Type : null;
            string itemName = type != null ? type.displayName : "Item";
            BinCategory right = type != null ? type.category : bin.Category;

            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.AddToClassList("panel");
            card.AddToClassList("hud-binfb");
            card.AddToClassList(correct ? "hud-binfb--ok" : "hud-binfb--error");

            var glyph = new StatusGlyph();
            glyph.AddToClassList("hud-binfb__glyph");
            glyph.Set(correct ? StatusGlyph.GlyphKind.Success : StatusGlyph.GlyphKind.Error, correct ? Ok : Danger);
            card.Add(glyph);

            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("hud-binfb__text");
            text.Add(MakeLabel(correct ? "CORRECT BIN" : "WRONG BIN", "hud-binfb__title"));
            if (correct)
            {
                text.Add(MakeLabel(itemName + " sorted into " + bin.Category.Label(), "hud-binfb__detail"));
                text.Add(MakeLabel(bin.Count + (bin.Count == 1 ? " item" : " items") + " in this bin", "hud-binfb__hint"));
            }
            else
            {
                text.Add(MakeLabel(itemName + " does not go in " + bin.Category.Label(), "hud-binfb__detail"));
                text.Add(MakeLabel("Take it to the <color=" + right.Hex() + ">" + right.Label() + "</color> bin", "hud-binfb__hint"));
            }
            card.Add(text);

            var tail = new VisualElement { pickingMode = PickingMode.Ignore };
            tail.AddToClassList("hud-binfb__tail");
            card.Add(tail);

            binFeedback.Add(card);
            var popup = new BinPopup { bin = bin, card = card, until = Time.unscaledTime + (correct ? 2.6f : 3.8f) };
            binPopups.Add(popup);
            PlaceOnBin(popup);
            card.schedule.Execute(() => card.AddToClassList("is-in")).StartingIn(30);
        }

        void PlaceOnBin(BinPopup p)
        {
            Camera cam = diver != null ? diver.ViewCamera : null;
            Vector2 size = root.layout.size;
            if (float.IsNaN(size.x) || size.x < 64f) return;
            float x = size.x * 0.5f, y = size.y * 0.32f;       // behind the diver: park it under the toasts
            if (cam != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(p.bin.LabelAnchor);
                if (vp.z > 0.05f) { x = vp.x * size.x; y = (1f - vp.y) * size.y; }
            }
            p.card.style.left = Mathf.Clamp(x, 210f, Mathf.Max(210f, size.x - 210f));
            p.card.style.top = Mathf.Clamp(y, 150f, Mathf.Max(150f, size.y - 110f));
        }

        void UpdateBinPopups()
        {
            if (binPopups.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = binPopups.Count - 1; i >= 0; i--)
            {
                BinPopup p = binPopups[i];
                if (p.bin == null || now > p.until + 0.45f)
                {
                    p.card.RemoveFromHierarchy();
                    binPopups.RemoveAt(i);
                    continue;
                }
                if (now > p.until) p.card.RemoveFromClassList("is-in");
                PlaceOnBin(p);
            }
        }

        bool HasPopupFor(WasteBin bin)
        {
            for (int i = 0; i < binPopups.Count; i++)
                if (binPopups[i].bin == bin) return true;
            return false;
        }

        void OnCodexUnlocked(string id)
        {
            if (!bound || CodexSystem.Instance == null) return;
            CodexEntryView e = CodexSystem.Instance.Find(id);
            if (e == null) return;
            learnTitle.text = e.title;
            string fact = e.waste != null ? e.waste.PersistenceLabel + " in the ocean. " + FirstSentence(e.summary) : FirstSentence(string.IsNullOrEmpty(e.keyFact) ? e.summary : e.keyFact);
            learnFact.text = fact;
            learnCard.AddToClassList("is-in");
            learnHideAt = Time.unscaledTime + 9f;
        }

        static string FirstSentence(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            int i = s.IndexOf(". ", System.StringComparison.Ordinal);
            return i > 0 && i < 160 ? s.Substring(0, i + 1) : s;
        }

        // ------------------------------------------------------------------ mission card

        void ShowMission(MissionRuntime m)
        {
            shownMission = m;
            missionTitle.text = m.def.title;
            missionBrief.text = m.def.briefing;
            objectives.Clear();
            objectiveRows.Clear();
            objectiveValues.Clear();
            announced.Clear();
            foreach (ObjectiveRuntime o in m.objectives)
            {
                if (o.Complete) announced.Add(o);   // already done when the chapter opened: nothing to celebrate
                var row = new VisualElement();
                row.AddToClassList("obj");
                row.pickingMode = PickingMode.Ignore;
                var check = new VisualElement();
                check.AddToClassList("obj__check");
                check.pickingMode = PickingMode.Ignore;
                var label = new Label(o.def.description);
                label.AddToClassList("obj__label");
                label.pickingMode = PickingMode.Ignore;
                var value = new Label(o.ProgressLabel);
                value.AddToClassList("obj__value");
                value.pickingMode = PickingMode.Ignore;
                row.Add(check); row.Add(label); row.Add(value);
                objectives.Add(row);
                objectiveRows.Add(row);
                objectiveValues.Add(value);
            }
            RefreshObjectives(m);
        }

        void RefreshObjectives(MissionRuntime m)
        {
            ObjectiveRuntime finished = null;
            for (int i = 0; i < m.objectives.Length && i < objectiveRows.Count; i++)
            {
                ObjectiveRuntime o = m.objectives[i];
                objectiveValues[i].text = o.ProgressLabel;
                objectiveRows[i].EnableInClassList("is-done", o.Complete);
                if (o.Complete && announced.Add(o)) finished = o;   // first time this step is seen complete
            }
            missionMeter.style.width = Length.Percent(m.Fraction * 100f);
            // the chapter's last step is announced as the chapter (OnMissionCompleted); every other step gets its own banner
            if (finished != null && m == shownMission && !m.AllObjectivesComplete) AnnounceStep(m, finished);
        }

        // ------------------------------------------------------------------ per-frame

        void Update()
        {
            if (!bound)
            {
                Bind();
                return;
            }

            GameState st = director != null ? director.State : GameState.Diving;
            if (mapExpanded && st != GameState.Diving) SetMapExpanded(false, st);   // a pause, Informations or the results take over the screen
            bool show = st == GameState.Diving || st == GameState.Paused;
            hud.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            float now = Time.unscaledTime;
            if (bannerHideAt > 0f && now > bannerHideAt) { banner.RemoveFromClassList("is-in"); bannerHideAt = 0f; }
            if (learnHideAt > 0f && now > learnHideAt) { learnCard.RemoveFromClassList("is-in"); learnHideAt = 0f; }
            if (stepHideAt > 0f && now > stepHideAt) { step.RemoveFromClassList("is-in"); stepHideAt = 0f; }
            UpdateBinPopups();

            if (director != null && director.Input != null && director.Input.MapPressed && st == GameState.Diving)
            {
                SetMapExpanded(!mapExpanded, st);   // M: the map fills the screen, M again puts it back in the corner
            }

            if (st == GameState.Diving)
            {
                UpdateReticleAndFocus();
                UpdateGuidance();
                UpdateCarry();
                UpdateHint();
                UpdateBoundary();
                UpdateMarkers();
            }

            slowTimer += Time.unscaledDeltaTime;
            if (slowTimer > 0.1f)
            {
                slowTimer = 0f;
                UpdateReadouts();
                if (turtle == null) turtle = Object.FindAnyObjectByType<SeaTurtle>();
                if (missions != null && missions.Current != null && missions.Current != shownMission) ShowMission(missions.Current);
                else if (shownMission != null) RefreshObjectives(shownMission);
            }

            mapTimer += Time.unscaledDeltaTime;
            if (mapExpanded)
            {
                if (mapTimer > 0.4f)
                {
                    mapTimer = 0f;
                    UpdateMap(bigMapTexture, bigMapPixels, BigMapPixels);
                }
                UpdateMapMarkers(bigMinimap);
                UpdateBigMapTag();
            }
            else if (mapVisible)
            {
                if (mapTimer > 0.2f)
                {
                    mapTimer = 0f;
                    UpdateMap(mapTexture, mapPixels, MapPixels);
                }
                UpdateMapMarkers(minimap);
            }
        }

        // ------------------------------------------------------------------ full-screen map

        /// <summary>Opens or closes the full-screen map. While it is up the diver stays put and the tools sleep; Esc, Tab and M stay live.</summary>
        void SetMapExpanded(bool on, GameState st)
        {
            if (mapExpanded == on || bigMap == null) return;
            mapExpanded = on;
            bigMap.EnableInClassList("is-open", on);
            if (on)
            {
                EnsureBigMap();
                LayoutBigMap();
                mapTimer = float.MaxValue;      // draw the first picture in this very frame
            }
            // after a pause the director gives gameplay back itself, so only a plain open/close by the key touches the input
            DiverInput input = director != null ? director.Input : null;
            if (input != null && st == GameState.Diving) input.GameplayEnabled = !on;
        }

        void EnsureBigMap()
        {
            if (bigMapTexture != null) return;
            bigMapTexture = new Texture2D(BigMapPixels, BigMapPixels, TextureFormat.RGBA32, false, true)
            {
                name = "MP_BigMap",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            bigMapPixels = new Color32[BigMapPixels * BigMapPixels];
            bigMinimap.SetTexture(bigMapTexture);
        }

        /// <summary>The map is a square: as tall as the screen allows, centred, with the dark backdrop on both sides.</summary>
        void LayoutBigMap()
        {
            if (bigFrame == null || root == null) return;
            Vector2 size = root.layout.size;
            if (float.IsNaN(size.x) || size.x < 64f || size.y < 64f) return;
            float side = Mathf.Floor(Mathf.Min(size.x, size.y) - 2f * BigMapMargin);
            bigFrame.style.width = side;
            bigFrame.style.height = side;
        }

        /// <summary>The word beside the turtle's icon on the full-screen map.</summary>
        void UpdateBigMapTag()
        {
            PollutionField pf = PollutionField.Instance;
            float side = bigFrame.resolvedStyle.width;
            if (turtle == null || pf == null || float.IsNaN(side) || side < 64f)
            {
                bigTurtleTag.style.display = DisplayStyle.None;
                return;
            }
            Vector2 uv = MapUv(pf, turtle.transform.position);
            float k = Mathf.Clamp(side / 258f, 1f, 2.6f);
            bigTurtleTag.style.display = DisplayStyle.Flex;
            bigTurtleTag.style.left = uv.x * side + 15f * k;     // just right of the icon
            bigTurtleTag.style.top = (1f - uv.y) * side - 11f;
            bigTurtleTag.style.color = turtle.IsFree ? Ok : TurtleColor;
            bigTurtleTag.text = turtle.IsFree ? "TURTLE  ·  FREE" : "TURTLE";
        }

        static Vector2 MapUv(PollutionField pf, Vector3 world) =>
            new Vector2((world.x - pf.DomainMin.x) / pf.DomainSize, (world.z - pf.DomainMin.y) / pf.DomainSize);

        void UpdateReadouts()
        {
            if (ecosystem != null)
            {
                float h = ecosystem.OceanHealth;
                healthValue.text = Mathf.RoundToInt(h).ToString();
                healthRing.Value = h / 100f;
                Color c = h < 35f ? Danger : h < 60f ? Warn : Accent;
                healthRing.Fill = c;
                healthState.text = h < 25f ? "Critical" : h < 45f ? "Poor" : h < 65f ? "Recovering" : h < 85f ? "Healthy" : "Thriving";
                healthState.style.color = c;
                float delta = h - ecosystem.InitialOceanHealth;
                healthDelta.text = (delta >= 0 ? "+" : "") + Mathf.RoundToInt(delta) + " since arrival";
            }
            if (diver != null)
            {
                float d = Mathf.Max(0f, diver.Depth);
                readoutDepth.text = d.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m";
                PollutionField pf = PollutionField.Instance;
                float stress = pf != null ? pf.Stress01(diver.Head.position) : 0f;
                string q; Color qc;
                if (stress < 0.14f) { q = "Good"; qc = Ok; }
                else if (stress < 0.4f) { q = "Fair"; qc = Warn; }
                else { q = "Poor"; qc = Danger; }
                readoutQuality.text = q;
                readoutQuality.style.color = qc;
                qualityArrow.Set(q == "Good", qc);   // up and green for good water, down when it is not good
            }
            readoutDebris.text = WasteItem.Active.Count.ToString();
            if (score != null)
            {
                SessionStats s = score.Stats;
                scoreValue.text = s.score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
                scoreSub.text = s.sortedCorrect + " sorted  ·  " + Mathf.RoundToInt(s.SortAccuracy * 100f) + "% accuracy";
            }
        }

        void UpdateReticleAndFocus()
        {
            DiverTool tool = toolbelt != null ? toolbelt.Active : null;
            IFocusTarget f = focus != null ? focus.Current : null;
            bool actionable = f != null && tool != null && (tool.Accepts(f) || (tool.Id == ToolId.Grabber));
            if (tool is SkimmerTool sk) actionable = sk.AimValid && sk.OilUnderAim > 0.05f;
            reticleRing.EnableInClassList("is-target", actionable);

            float prog = tool != null ? tool.Progress : 0f;
            bool showProgress = tool != null && tool.Id != ToolId.Skimmer && (tool.IsWorking || prog > 0.02f);
            reticleProgress.Value = showProgress ? prog : 0f;

            // a bin that is showing its result card needs no name tag on top of it
            if (f == null || diver == null || diver.ViewCamera == null || (f is WasteBin focusedBin && HasPopupFor(focusedBin)))
            {
                focusLabel.RemoveFromClassList("is-in");
                return;
            }

            Camera cam = diver.ViewCamera;
            Vector3 anchor = f.LabelAnchor;
            Vector3 vp = cam.WorldToViewportPoint(anchor);
            if (vp.z <= 0.05f)
            {
                focusLabel.RemoveFromClassList("is-in");
                return;
            }
            // Viewport (0..1, origin bottom-left) scaled by the panel size: exact for a full-screen overlay panel and
            // independent of how the screen and the camera's target happen to differ (editor, build, XR, test captures).
            Vector2 panelSize = root.layout.size;
            focusLabel.style.left = Mathf.Clamp(vp.x * panelSize.x, 120f, Mathf.Max(120f, panelSize.x - 120f));
            focusLabel.style.top = Mathf.Clamp((1f - vp.y) * panelSize.y, 90f, Mathf.Max(90f, panelSize.y - 90f));
            focusName.text = f.DisplayName;
            focusStatus.text = f.StatusLine;
            focusChip.style.backgroundColor = ChipColor(f);
            focusLabel.AddToClassList("is-in");
        }

        static Color ChipColor(IFocusTarget f)
        {
            switch (f.Kind)
            {
                case FocusKind.Waste:
                    if (f is WasteItem w && w.Type != null && (w.Scanned || (CodexSystem.Instance != null && CodexSystem.Instance.IsUnlocked(w.Type.id)))) return w.Type.category.ColorValue();
                    return new Color(0.65f, 0.75f, 0.8f);
                case FocusKind.Leak: return Danger;
                case FocusKind.NetStrand: return Warn;
                case FocusKind.Animal: return Ok;
                case FocusKind.Bin: return f is WasteBin b ? b.Category.ColorValue() : Accent;
                default: return Accent;
            }
        }

        void UpdateGuidance()
        {
            if (missions == null || diver == null || diver.ViewCamera == null) { guide.RemoveFromClassList("is-in"); return; }
            bool carrying = held != null && held.Held != null;
            if (!missions.TryGetGuidance(carrying, out Vector3 world, out string label))
            {
                guide.RemoveFromClassList("is-in");
                return;
            }
            Camera cam = diver.ViewCamera;
            Vector3 vp = cam.WorldToViewportPoint(world);
            float dist = Vector3.Distance(cam.transform.position, world);
            if (dist < 6f) { guide.RemoveFromClassList("is-in"); return; }
            bool behind = vp.z <= 0f;
            // Anything near the screen edge counts as off-screen: the edges are occupied by the HUD panels and the tool bar.
            bool off = behind || vp.x < 0.2f || vp.x > 0.8f || vp.y < 0.2f || vp.y > 0.8f;
            if (behind) { vp.x = 1f - vp.x; vp.y = 1f - vp.y; }
            Vector2 c = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (off)
            {
                // pin to an ellipse around the view centre, which stays clear of the corner panels
                const float rx = 0.30f, ry = 0.29f;
                float m = Mathf.Max(Mathf.Sqrt(c.x * c.x / (rx * rx) + c.y * c.y / (ry * ry)), 0.0001f);
                c /= m;
            }
            Vector2 size = root.layout.size;
            guide.style.left = (c.x + 0.5f) * size.x;
            guide.style.top = (0.5f - c.y) * size.y;
            guideLabel.text = off ? string.Empty : label.ToUpperInvariant() + "  ·  " + Mathf.RoundToInt(dist) + " m";
            guideDiamond.style.backgroundColor = off ? new StyleColor(Accent) : new StyleColor(StyleKeyword.Null);
            guide.AddToClassList("is-in");
        }

        // ------------------------------------------------------------------ markers

        static bool IsKnown(WasteItem w) =>
            w.Scanned || (CodexSystem.Instance != null && w.Type != null && CodexSystem.Instance.IsUnlocked(w.Type.id));

        /// <summary>Insertion sort, nearest first: the list is short and this allocates nothing (List.Sort allocates a comparer every frame).</summary>
        static void SortByDistance(List<EdgeCandidate> list)
        {
            for (int i = 1; i < list.Count; i++)
            {
                EdgeCandidate key = list[i];
                int j = i - 1;
                while (j >= 0 && list[j].distance > key.distance)
                {
                    list[j + 1] = list[j];
                    j--;
                }
                list[j + 1] = key;
            }
        }

        static string DistanceLabel(float distance)
        {
            int m = Mathf.Clamp(Mathf.RoundToInt(distance), 0, DistanceText.Length - 1);
            return DistanceText[m] ?? (DistanceText[m] = m + " m");
        }

        /// <summary>
        /// Projects a world point into panel pixels. Points inside the view are returned as they are; everything else (outside the
        /// frustum or behind the diver) is pinned to an ellipse around the view centre, the same one the objective guide uses, which
        /// keeps clear of the corner panels, with the direction the arrow has to point in.
        /// </summary>
        static void Project(Camera cam, Vector2 size, Vector3 world, out Vector2 position, out bool onScreen, out float angle)
        {
            Vector3 vp = cam.WorldToViewportPoint(world);
            bool behind = vp.z <= 0f;
            onScreen = !behind && vp.x > 0.03f && vp.x < 0.97f && vp.y > 0.06f && vp.y < 0.95f;
            if (onScreen)
            {
                position = new Vector2(vp.x * size.x, (1f - vp.y) * size.y);
                angle = Mathf.PI * 0.5f;
                return;
            }
            if (behind) { vp.x = 1f - vp.x; vp.y = 1f - vp.y; }
            Vector2 c = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (c.sqrMagnitude < 1e-6f) c = new Vector2(0f, -0.01f);
            const float rx = 0.30f, ry = 0.29f;
            float k = Mathf.Max(Mathf.Sqrt(c.x * c.x / (rx * rx) + c.y * c.y / (ry * ry)), 0.0001f);
            c /= k;
            position = new Vector2((c.x + 0.5f) * size.x, (0.5f - c.y) * size.y);
            angle = Mathf.Atan2(-c.y * size.y, c.x * size.x);       // panel y points down
        }

        void ClearMarkers()
        {
            markerBuffer.Clear();
            markerLayer.SetMarkers(markerBuffer);
        }

        /// <summary>
        /// Arrows for the player: one above every free piece of debris that is in view, one pinned toward each direction that has
        /// debris out of view, and, while a scanned item is in hand, a highlighted arrow over the bin it belongs in.
        /// </summary>
        void UpdateMarkers()
        {
            Camera cam = diver != null ? diver.ViewCamera : null;
            Vector2 size = root.layout.size;
            // the debris arrows are for the dive: on the boat (walking, jumping) they would only clutter the sea. The one yellow arrow
            // for the turtle stays, because the dive starts on the boat and that is where the player first looks for it.
            bool onBoat = diver != null && diver.Mode != DiverMode.Swim;
            if (!markersVisible || cam == null || float.IsNaN(size.x) || size.x < 64f || size.y < 64f)
            {
                ClearMarkers();
                return;
            }

            markerBuffer.Clear();
            markerDistance.Clear();
            edgeCandidates.Clear();
            Vector3 camPos = cam.transform.position;
            WasteItem carried = held != null ? held.Held : null;
            IFocusTarget focused = focus != null ? focus.Current : null;

            // ---- debris
            List<WasteItem> items = WasteItem.Active;
            int itemCount = onBoat ? 0 : items.Count;
            for (int i = 0; i < itemCount; i++)
            {
                WasteItem w = items[i];
                if (w == null || w.Type == null || w.IsHeld || !w.IsAvailable || ReferenceEquals(w, focused)) continue;
                Vector3 anchor = w.LabelAnchor + Vector3.up * 0.08f;
                float dist = Vector3.Distance(camPos, anchor);
                Color color = w.Locked ? Warn : (IsKnown(w) ? w.Type.category.ColorValue() : Unknown);
                Project(cam, size, anchor, out Vector2 pos, out bool onScreen, out float angle);
                if (onScreen)
                {
                    markerBuffer.Add(new MarkerLayer.Marker
                    {
                        position = pos,
                        color = color,
                        scale = Mathf.Lerp(1.15f, 0.7f, Mathf.InverseLerp(3f, 45f, dist)),
                        alpha = Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(5f, 55f, dist)) * Mathf.Clamp01((dist - 0.9f) / 1.4f),
                    });
                    markerDistance.Add(dist);
                }
                else
                {
                    edgeCandidates.Add(new EdgeCandidate
                    {
                        distance = dist,
                        marker = new MarkerLayer.Marker
                        {
                            position = pos, angle = angle, offscreen = true, color = color, scale = 1f,
                            alpha = Mathf.Lerp(0.95f, 0.55f, Mathf.InverseLerp(8f, 70f, dist)),
                        },
                    });
                }
            }

            // the three nearest arrows in view carry their distance
            int itemMarkers = markerBuffer.Count;
            for (int pass = 0; pass < 3; pass++)
            {
                int best = -1;
                float bestDistance = 45f;
                for (int i = 0; i < itemMarkers; i++)
                {
                    if (!string.IsNullOrEmpty(markerBuffer[i].text) || markerDistance[i] < 3f || markerDistance[i] >= bestDistance) continue;
                    best = i;
                    bestDistance = markerDistance[i];
                }
                if (best < 0) break;
                MarkerLayer.Marker m = markerBuffer[best];
                m.text = DistanceLabel(bestDistance);
                markerBuffer[best] = m;
            }

            // out-of-view debris: nearest first, and no two arrows closer than EdgeSeparation, so a cluster reads as one direction
            SortByDistance(edgeCandidates);
            int edgeStart = markerBuffer.Count;
            for (int i = 0; i < edgeCandidates.Count && markerBuffer.Count - edgeStart < MaxEdgeMarkers; i++)
            {
                MarkerLayer.Marker m = edgeCandidates[i].marker;
                bool crowded = false;
                for (int k = edgeStart; k < markerBuffer.Count; k++)
                {
                    if ((markerBuffer[k].position - m.position).sqrMagnitude < EdgeSeparation * EdgeSeparation) { crowded = true; break; }
                }
                if (crowded) continue;
                markerBuffer.Add(m);
                markerDistance.Add(edgeCandidates[i].distance);
            }

            // ---- the bin that takes the item in hand (only once the item is identified, so the arrow never gives away what scanning is for)
            if (!onBoat && carried != null && carried.Type != null && IsKnown(carried))
            {
                BinCategory want = carried.Type.category;
                for (int i = 0; i < WasteBin.All.Count; i++)
                {
                    WasteBin b = WasteBin.All[i];
                    if (b == null || b.Category != want) continue;
                    Vector3 anchor = b.MouthPosition + Vector3.up * 0.6f;
                    Project(cam, size, anchor, out Vector2 pos, out bool onScreen, out float angle);
                    var m = new MarkerLayer.Marker { position = pos, angle = angle, offscreen = !onScreen, color = want.ColorValue(), scale = onScreen ? 1.9f : 1.3f, alpha = 1f };
                    if (onScreen)
                    {
                        m.position.y -= 3f + 3f * Mathf.Sin(Time.unscaledTime * 4f);    // a slow bob: this is the thing to do next
                        m.text = want.Label().ToUpperInvariant();
                    }
                    markerBuffer.Add(m);
                    markerDistance.Add(Vector3.Distance(camPos, anchor));
                }
            }

            // ---- the turtle that is still caught in the net: a yellow arrow, always on, until it is free. It is added last so it is never
            // dropped by the debris arrow cap and is drawn on top.
            if (turtle != null && !turtle.IsFree)
            {
                Vector3 anchor = turtle.LabelAnchor + Vector3.up * 0.15f;
                float dist = Vector3.Distance(camPos, anchor);
                Project(cam, size, anchor, out Vector2 pos, out bool onScreen, out float angle);
                var m = new MarkerLayer.Marker { position = pos, angle = angle, offscreen = !onScreen, color = TurtleColor, scale = onScreen ? 2.0f : 1.8f, alpha = 1f };
                if (onScreen) m.position.y -= 3f + 3f * Mathf.Sin(Time.unscaledTime * 4f);    // the same slow bob as the bin arrow: go here
                m.text = TurtleLabel(dist);     // named in view and at the edge, so the yellow arrow needs no explaining
                markerBuffer.Add(m);
                markerDistance.Add(dist);
            }

            markerLayer.SetMarkers(markerBuffer);
        }

        static string TurtleLabel(float distance)
        {
            int m = Mathf.Clamp(Mathf.RoundToInt(distance), 0, TurtleText.Length - 1);
            return TurtleText[m] ?? (TurtleText[m] = "TURTLE  ·  " + m + " m");
        }

        void UpdateCarry()
        {
            WasteItem w = held != null ? held.Held : null;
            if (w == null || w.Type == null) { carry.RemoveFromClassList("is-in"); return; }
            bool known = w.Scanned || (CodexSystem.Instance != null && CodexSystem.Instance.IsUnlocked(w.Type.id));
            carryName.text = known ? w.Type.displayName : "Unidentified debris";
            carryTarget.text = known ? "Belongs in the " + w.Type.category.Label() + " bin" : "Scan it to learn which bin it belongs in";
            carryChip.style.backgroundColor = known ? w.Type.category.ColorValue() : new Color(0.65f, 0.75f, 0.8f);
            carry.AddToClassList("is-in");
        }

        /// <summary>
        /// The line at the bottom of the screen stays empty during the dive (no tool bar, no tips). It only speaks once the site is
        /// recovered, because that is the one place that says how to finish the dive.
        /// </summary>
        void UpdateHint()
        {
            if (toolbelt != null && director != null && director.FinishReady)
            {
                hint.style.color = Accent;
                hint.text = "Site recovered. Press " + toolbelt.Input.BindingLabel("Confirm") + " to finish the dive and take the knowledge check, or keep cleaning for a higher score.";
            }
            else if (hint.text.Length > 0) hint.text = string.Empty;
        }

        void UpdateBoundary()
        {
            float w = diver != null ? diver.BoundaryWarning01 : 0f;
            float a = w > 0.2f ? 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f) * Mathf.Sin(Time.unscaledTime * 6f) : 0f;
            boundary.style.opacity = a;
        }

        // ------------------------------------------------------------------ map

        /// <summary>Paints the pollution picture (toxins, oil, debris, leaks, station) into <paramref name="tex"/>, <paramref name="n"/> texels a side.</summary>
        void UpdateMap(Texture2D tex, Color32[] pix, int n)
        {
            PollutionField pf = PollutionField.Instance;
            if (pf == null || tex == null) return;
            float size = pf.DomainSize;
            Vector2 min = pf.DomainMin;
            Color32 bg = new Color32(7, 22, 30, 255);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    Vector3 p = new Vector3(min.x + (x + 0.5f) / n * size, 0f, min.y + (y + 0.5f) / n * size);
                    float tox = Mathf.Clamp01(pf.SampleToxin(p) / pf.ToxinMax);
                    float oil = Mathf.Clamp01(pf.SampleOil(p));
                    float r = bg.r, g = bg.g, b = bg.b;
                    // dissolved toxins: dark teal -> amber -> red
                    float t = Mathf.SmoothStep(0f, 1f, tox);
                    r = Mathf.Lerp(r, 235f, t * 0.9f);
                    g = Mathf.Lerp(g, Mathf.Lerp(150f, 90f, tox), t * 0.9f);
                    b = Mathf.Lerp(b, 60f, t * 0.9f);
                    // oil film: purple-black overlay
                    float o = Mathf.SmoothStep(0f, 1f, oil) * 0.85f;
                    r = Mathf.Lerp(r, 70f, o); g = Mathf.Lerp(g, 40f, o); b = Mathf.Lerp(b, 95f, o);
                    pix[y * n + x] = new Color32((byte)r, (byte)g, (byte)b, 255);
                }
            }
            var items = WasteItem.Active;
            for (int i = 0; i < items.Count; i++) Dot(pix, n, items[i].transform.position, min, size, new Color32(214, 232, 238, 255), 1);
            var leaks = LeakSource.All;
            for (int i = 0; i < leaks.Count; i++) Dot(pix, n, leaks[i].transform.position, min, size, leaks[i].IsSealed ? new Color32(95, 211, 141, 255) : new Color32(255, 96, 77, 255), 2);
            foreach (var kv in GuidanceMarker.Registry)
                if (kv.Key == "station") Dot(pix, n, kv.Value.Position, min, size, new Color32(72, 209, 192, 255), 2);
            tex.SetPixels32(pix);
            tex.Apply(false);
        }

        static void Dot(Color32[] pix, int n, Vector3 world, Vector2 min, float size, Color32 c, int radius)
        {
            int x = Mathf.FloorToInt((world.x - min.x) / size * n);
            int y = Mathf.FloorToInt((world.z - min.y) / size * n);
            for (int dy = -radius + 1; dy < radius; dy++)
                for (int dx = -radius + 1; dx < radius; dx++)
                {
                    int xx = x + dx, yy = y + dy;
                    if (xx < 0 || yy < 0 || xx >= n || yy >= n) continue;
                    pix[yy * n + xx] = c;
                }
        }

        /// <summary>Places the diver, the chapter's objective and the sea turtle on a map view (the corner map or the full-screen one).</summary>
        void UpdateMapMarkers(MiniMapView view)
        {
            PollutionField pf = PollutionField.Instance;
            if (pf == null || diver == null || view == null) return;
            view.SetPlayer(MapUv(pf, diver.Head.position), diver.Yaw);
            if (missions != null && missions.TryGetGuidance(false, out Vector3 gp, out _))
                view.SetTarget(MapUv(pf, gp));
            else view.SetTarget(null);
            if (turtle != null) view.SetTurtle(MapUv(pf, turtle.transform.position), turtle.transform.eulerAngles.y, turtle.IsFree);
            else view.SetTurtle(null, 0f, false);
        }
    }
}
