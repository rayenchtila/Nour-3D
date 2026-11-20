using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>World marker the HUD can point at (station, dump site, spill, net…).</summary>
    public sealed class GuidanceMarker : MonoBehaviour
    {
        public static readonly Dictionary<string, GuidanceMarker> Registry = new Dictionary<string, GuidanceMarker>();

        [SerializeField] string markerId;
        [SerializeField] string displayName;
        [SerializeField] Vector3 offset;

        public string Id => markerId;
        public string DisplayName => displayName;
        public Vector3 Position => transform.position + offset;

        public void Configure(string id, string label, Vector3 o)
        {
            markerId = id;
            displayName = label;
            offset = o;
        }

        void OnEnable()
        {
            if (!string.IsNullOrEmpty(markerId)) Registry[markerId] = this;
        }

        void OnDisable()
        {
            if (!string.IsNullOrEmpty(markerId) && Registry.TryGetValue(markerId, out var m) && m == this) Registry.Remove(markerId);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Registry.Clear();
    }
}
