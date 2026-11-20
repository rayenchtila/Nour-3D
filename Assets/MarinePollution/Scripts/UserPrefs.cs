using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Persistent player preferences (volume, look sensitivity…), shared by the pause menu and the systems that consume them.</summary>
    public static class UserPrefs
    {
        const string KeyVolume = "od_pollution_volume";
        const string KeySensitivity = "od_pollution_sensitivity";
        const string KeyInvertY = "od_pollution_invertY";
        const string KeyMiniMap = "od_pollution_minimap";
        const string KeyMarkers = "od_pollution_markers";

        public static event System.Action Changed;

        public static float MasterVolume
        {
            get => Get(KeyVolume, 0.85f);
            set { Set(KeyVolume, Mathf.Clamp01(value)); }
        }

        public static float LookSensitivity
        {
            get => Get(KeySensitivity, 1f);
            set { Set(KeySensitivity, Mathf.Clamp(value, 0.2f, 3f)); }
        }

        public static bool InvertY
        {
            get => Get(KeyInvertY, 0f) > 0.5f;
            set { Set(KeyInvertY, value ? 1f : 0f); }
        }

        public static bool ShowMiniMap
        {
            get => Get(KeyMiniMap, 1f) > 0.5f;
            set { Set(KeyMiniMap, value ? 1f : 0f); }
        }

        /// <summary>On-screen arrows that point at every piece of debris (and at the right bin while carrying).</summary>
        public static bool ShowMarkers
        {
            get => Get(KeyMarkers, 1f) > 0.5f;
            set { Set(KeyMarkers, value ? 1f : 0f); }
        }

        static float Get(string key, float def)
        {
            try { return PlayerPrefs.GetFloat(key, def); }
            catch { return def; }
        }

        static void Set(string key, float v)
        {
            try { PlayerPrefs.SetFloat(key, v); }
            catch { /* storage unavailable – keep running */ }
            Changed?.Invoke();
        }
    }
}
