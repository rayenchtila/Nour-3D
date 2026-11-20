using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Static description of one kind of marine debris: what it is, how it behaves in water and what it teaches.</summary>
    [CreateAssetMenu(fileName = "WasteType", menuName = "Ocean Discovery/Waste Type")]
    public sealed class WasteType : ScriptableObject
    {
        [Header("Identity")]
        public string id;
        public string displayName;
        public BinCategory category;
        public string materialName;
        public HazardLevel hazard;

        [Header("Education")]
        [TextArea(2, 5)] public string description;
        [TextArea(2, 5)] public string impact;
        [TextArea(2, 4)] public string disposalTip;
        [Tooltip("Widely published persistence estimate (years). Real values vary with conditions.")]
        public int persistenceYears;
        [Tooltip("Optional text that replaces the numeric label, for items without a reliable single estimate.")] public string persistenceLabelOverride;

        [Header("Physics")]
        [Min(0.001f)] public float massKg = 0.1f;
        [Min(0.001f)] public float volumeLiters = 1f;
        [Range(0f, 1f), Tooltip("Share of the volume that is trapped air (floats until it floods).")] public float airFraction;
        [Min(0f), Tooltip("Share of the air that floods per game minute.")] public float waterIngressPerMinute;
        [Min(0.05f)] public float dragCoefficient = 1f;
        [Min(0.001f)] public float dragArea = 0.02f;
        [Range(0f, 1f)] public float uprightTorque;
        public bool heavy;

        [Header("Pollution")]
        [Min(0f), Tooltip("Toxin released per second once fouled (field units).")] public float leachPerSecond;
        [Min(0f)] public float foulingPerMinute = 0.08f;
        [Range(0f, 2f), Tooltip("Extra mass (relative to dry mass) once fully fouled – makes bags and nets sink with age.")] public float foulingMassGain = 0.25f;

        [Header("Scoring")]
        public int scanPoints = 25;
        public int sortPoints = 100;

        [Header("Presentation")]
        public Texture2D thumbnail;
        public GameObject prefab;

        public string PersistenceLabel
        {
            get
            {
                if (!string.IsNullOrEmpty(persistenceLabelOverride)) return persistenceLabelOverride;
                if (persistenceYears <= 0) return "Unknown";
                if (persistenceYears >= 1000) return "1,000+ years";
                if (persistenceYears == 1) return "About 1 year";
                return "About " + persistenceYears.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " years";
            }
        }
    }
}
