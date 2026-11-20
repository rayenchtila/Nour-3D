using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    [Serializable]
    public sealed class CodexTopic
    {
        public string id;
        public string title;
        [Tooltip("Section heading in the Codex, e.g. Hazards or Wildlife.")] public string section;
        [TextArea(2, 4)] public string summary;
        [TextArea(3, 8)] public string body;
        [TextArea(2, 3)] public string keyFact;
        public Texture2D image;
    }

    /// <summary>All Codex content: one entry per waste type plus free-standing topics (oil, ghost nets, bleaching…).</summary>
    [CreateAssetMenu(fileName = "CodexDatabase", menuName = "Ocean Discovery/Codex Database")]
    public sealed class CodexDatabase : ScriptableObject
    {
        public WasteType[] wasteTypes = Array.Empty<WasteType>();
        public CodexTopic[] topics = Array.Empty<CodexTopic>();

        public WasteType FindWaste(string id)
        {
            for (int i = 0; i < wasteTypes.Length; i++)
                if (wasteTypes[i] != null && wasteTypes[i].id == id) return wasteTypes[i];
            return null;
        }

        public CodexTopic FindTopic(string id)
        {
            for (int i = 0; i < topics.Length; i++)
                if (topics[i] != null && topics[i].id == id) return topics[i];
            return null;
        }
    }
}
