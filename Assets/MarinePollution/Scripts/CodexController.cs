using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class CodexController : ScreenController
    {
        ScrollView list;
        Label count, title, summary, body, bodyTitle, tip, tipTitle, persistNote, lockedLead, lockedBody;
        VisualElement image, facts, content, locked, persistBlock, persistFill;
        readonly Dictionary<string, VisualElement> rows = new Dictionary<string, VisualElement>();
        string selectedId;

        protected override string ScreenName => "codex";

        protected override void OnBind()
        {
            list = screen.Q<ScrollView>("cx-list");
            count = screen.Q<Label>("cx-count");
            title = screen.Q<Label>("cx-title");
            summary = screen.Q<Label>("cx-summary");
            body = screen.Q<Label>("cx-body");
            bodyTitle = screen.Q<Label>("cx-body-title");
            tip = screen.Q<Label>("cx-tip");
            tipTitle = screen.Q<Label>("cx-tip-title");
            persistNote = screen.Q<Label>("cx-persist-note");
            lockedLead = screen.Q<Label>("cx-locked-lead");
            lockedBody = screen.Q<Label>("cx-locked-body");
            image = screen.Q("cx-image");
            facts = screen.Q("cx-facts");
            content = screen.Q("cx-content");
            locked = screen.Q("cx-locked");
            persistBlock = screen.Q("cx-persist-block");
            persistFill = screen.Q("cx-persist-fill");
            screen.Q<Button>("btn-close").clicked += () => director.Resume();
        }

        protected override bool ShouldShow(GameState state, OverlayKind overlay) => state == GameState.Paused && overlay == OverlayKind.Codex;

        protected override void OnShown()
        {
            Rebuild();
            UiUtil.FocusLater(screen.Q<Button>("btn-close"));
        }

        void Rebuild()
        {
            CodexSystem cs = CodexSystem.Instance;
            list.Clear();
            rows.Clear();
            if (cs == null) return;
            count.text = cs.UnlockedCount + " / " + cs.TotalCount;

            var order = new List<string>();
            var bySection = new Dictionary<string, List<CodexEntryView>>();
            foreach (CodexEntryView e in cs.Entries)
            {
                if (!bySection.TryGetValue(e.section, out var l)) { l = new List<CodexEntryView>(); bySection[e.section] = l; order.Add(e.section); }
                l.Add(e);
            }
            string first = null;
            foreach (string sec in order)
            {
                var header = new Label(sec.ToUpperInvariant());
                header.AddToClassList("t-micro");
                header.AddToClassList("cx-section");
                list.Add(header);
                foreach (CodexEntryView e in bySection[sec])
                {
                    VisualElement row = MakeRow(e);
                    list.Add(row);
                    rows[e.id] = row;
                    if (first == null && e.unlocked) first = e.id;
                }
            }
            if (selectedId == null || !rows.ContainsKey(selectedId)) selectedId = first ?? (cs.Entries.Count > 0 ? cs.Entries[0].id : null);
            Select(selectedId);
        }

        // Progress at a glance: a green check for what the player has done, a red cross for what is still to do.
        public const string NotDoneLabel = "Not done yet";
        static readonly Color DoneColor = new Color(0.373f, 0.827f, 0.553f);
        static readonly Color TodoColor = new Color(0.898f, 0.376f, 0.302f);

        VisualElement MakeRow(CodexEntryView e)
        {
            var row = new VisualElement();
            row.AddToClassList("cx-row");
            row.focusable = true;
            row.EnableInClassList("is-locked", !e.unlocked);
            var glyph = new StatusGlyph();
            glyph.AddToClassList("cx-row__glyph");
            glyph.Set(e.unlocked ? StatusGlyph.GlyphKind.Success : StatusGlyph.GlyphKind.Error, e.unlocked ? DoneColor : TodoColor);
            var name = new Label(e.unlocked ? e.title : NotDoneLabel);
            name.AddToClassList("cx-row__name");
            name.pickingMode = PickingMode.Ignore;
            row.Add(glyph);
            row.Add(name);
            string id = e.id;
            row.RegisterCallback<ClickEvent>(_ => { Select(id); PollutionEvents.RaiseSfx("ui_click"); });
            row.RegisterCallback<FocusInEvent>(_ => Select(id));
            return row;
        }

        void Select(string id)
        {
            CodexSystem cs = CodexSystem.Instance;
            if (cs == null || id == null) return;
            selectedId = id;
            foreach (var kv in rows) kv.Value.EnableInClassList("is-selected", kv.Key == id);
            CodexEntryView e = cs.Find(id);
            if (e == null) return;

            bool open = e.unlocked;
            content.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            locked.style.display = open ? DisplayStyle.None : DisplayStyle.Flex;
            if (!open)
            {
                // Not done yet: the pane carries only the entry's information, in big white text. The list already says
                // "Not done yet" with a red cross, so no lock message is needed.
                lockedLead.text = e.summary ?? string.Empty;
                lockedBody.text = e.body ?? string.Empty;
                lockedBody.style.display = string.IsNullOrEmpty(lockedBody.text) ? DisplayStyle.None : DisplayStyle.Flex;
                return;
            }

            title.text = e.title;
            summary.text = e.summary;
            image.style.backgroundImage = e.image != null ? new StyleBackground(e.image) : new StyleBackground(StyleKeyword.None);
            facts.Clear();
            if (e.waste != null)
            {
                WasteType w = e.waste;
                AddFact("Material", w.materialName);
                AddFact("Disposal", w.category.Label() + " bin");
                AddFact("Hazard", w.hazard.ToString());
                AddFact("Persistence", w.PersistenceLabel);
                persistBlock.style.display = DisplayStyle.Flex;
                float f = Mathf.Clamp01(Mathf.Log10(w.persistenceYears + 1f) / 3.2f);
                persistFill.style.width = Length.Percent(f * 100f);
                persistNote.text = PersistenceNote(w);
                bodyTitle.text = "WHY IT MATTERS";
                body.text = w.impact;
                tipTitle.text = "WHAT TO DO";
                tip.text = w.disposalTip;
            }
            else
            {
                persistBlock.style.display = DisplayStyle.None;
                bodyTitle.text = "WHAT IS HAPPENING";
                body.text = e.body;
                tipTitle.text = "KEY FACT";
                tip.text = e.keyFact;
            }
        }

        /// <summary>
        /// The note under the persistence bar. The microplastics explanation only describes plastics, so it is shown for plastic
        /// items only; every other material just says it is an estimate.
        /// </summary>
        public static string PersistenceNote(WasteType w)
        {
            return w.category == BinCategory.Plastic ? "An estimate. Breaks into microplastics." : "An estimate.";
        }

        void AddFact(string label, string value)
        {
            var row = new VisualElement();
            row.AddToClassList("cx-fact");
            var l = new Label(label.ToUpperInvariant());
            l.AddToClassList("t-micro");
            l.AddToClassList("cx-fact__label");
            var v = new Label(value);
            v.AddToClassList("cx-fact__value");
            row.Add(l);
            row.Add(v);
            facts.Add(row);
        }
    }
}
