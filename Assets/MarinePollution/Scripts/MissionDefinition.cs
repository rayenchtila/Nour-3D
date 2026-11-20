using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    [Serializable]
    public sealed class ObjectiveDefinition
    {
        public string id;
        public ObjectiveType type;
        [Tooltip("Player facing text, e.g. 'Scan unidentified debris'.")] public string description;
        [Min(0.01f)] public float target = 1f;
        [Tooltip("How progress is displayed: count 'n / N' or percentage.")] public bool asPercent;
    }

    [CreateAssetMenu(fileName = "Mission", menuName = "Ocean Discovery/Mission")]
    public sealed class MissionDefinition : ScriptableObject
    {
        public string id;
        public string title;
        [TextArea(2, 5)] public string briefing;
        [TextArea(2, 4)] public string completionNote;
        [TextArea(2, 4)] public string lesson;
        public ObjectiveDefinition[] objectives = Array.Empty<ObjectiveDefinition>();
        public bool unlocksTool;
        public ToolId toolToUnlock;
        public int completionBonus = 200;
        [Tooltip("Codex entries unlocked automatically when this chapter starts.")] public string[] codexUnlocksOnStart = Array.Empty<string>();
        [Tooltip("Id of a GuidanceMarker in the scene that the HUD points at while this mission is active.")] public string guidanceMarkerId;
    }
}
