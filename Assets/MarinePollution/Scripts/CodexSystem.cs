using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>One displayable Codex entry, merged from a <see cref="WasteType"/> or a <see cref="CodexTopic"/>.</summary>
    public sealed class CodexEntryView
    {
        public string id;
        public string title;
        public string section;
        public string summary;
        public string body;
        public string keyFact;
        public Texture2D image;
        public bool unlocked;
        public WasteType waste;
    }

    /// <summary>Tracks what the diver has learned (scanned) and serves the Codex UI.</summary>
    public sealed class CodexSystem : MonoBehaviour
    {
        public static CodexSystem Instance { get; private set; }

        [SerializeField] CodexDatabase database;
        readonly HashSet<string> unlocked = new HashSet<string>();
        readonly List<CodexEntryView> entries = new List<CodexEntryView>();

        public CodexDatabase Database => database;
        public int UnlockedCount => unlocked.Count;
        public int TotalCount => entries.Count;
        public IReadOnlyList<CodexEntryView> Entries => entries;

        public void Configure(CodexDatabase db)
        {
            database = db;
            Rebuild();
        }

        void Awake()
        {
            Instance = this;
            Rebuild();
        }

        void OnEnable() => PollutionEvents.Scanned += OnScanned;
        void OnDisable() => PollutionEvents.Scanned -= OnScanned;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Rebuild()
        {
            entries.Clear();
            if (database == null) return;
            foreach (WasteType w in database.wasteTypes)
            {
                if (w == null) continue;
                entries.Add(new CodexEntryView
                {
                    id = w.id,
                    title = w.displayName,
                    section = "Debris · " + w.category.Label(),
                    summary = w.description,
                    body = w.impact,
                    keyFact = w.disposalTip,
                    image = w.thumbnail,
                    waste = w,
                    unlocked = unlocked.Contains(w.id),
                });
            }
            foreach (CodexTopic t in database.topics)
            {
                if (t == null) continue;
                entries.Add(new CodexEntryView
                {
                    id = t.id,
                    title = t.title,
                    section = t.section,
                    summary = t.summary,
                    body = t.body,
                    keyFact = t.keyFact,
                    image = t.image,
                    unlocked = unlocked.Contains(t.id),
                });
            }
        }

        public bool IsUnlocked(string id) => !string.IsNullOrEmpty(id) && unlocked.Contains(id);

        public CodexEntryView Find(string id)
        {
            for (int i = 0; i < entries.Count; i++) if (entries[i].id == id) return entries[i];
            return null;
        }

        public bool Unlock(string id)
        {
            if (string.IsNullOrEmpty(id) || !unlocked.Add(id)) return false;
            CodexEntryView e = Find(id);
            if (e != null) e.unlocked = true;
            PollutionEvents.RaiseCodexUnlocked(id);
            return true;
        }

        public void ResetProgress()
        {
            unlocked.Clear();
            Rebuild();
        }

        void OnScanned(IScannable target, string codexId) => Unlock(codexId);
    }
}
