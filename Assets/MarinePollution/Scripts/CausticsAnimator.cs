using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OceanDiscovery.Pollution
{
    /// <summary>Animates the sunlight cookie as a looping caustics flip-book projected on everything the sun hits.</summary>
    public sealed class CausticsAnimator : MonoBehaviour
    {
        [SerializeField] Light sun;
        [SerializeField] Texture2D[] frames;
        [SerializeField, Min(1f)] float framesPerSecond = 15f;
        [SerializeField, Min(1f)] float tileSize = 12f;
        [SerializeField] Vector2 drift = new Vector2(0.018f, 0.011f);

        UniversalAdditionalLightData lightData;
        int lastFrame = -1;

        public void Configure(Light l, Texture2D[] f, float tile)
        {
            sun = l;
            frames = f;
            tileSize = tile;
        }

        void OnEnable()
        {
            if (sun != null) lightData = sun.GetUniversalAdditionalLightData();
            Apply(true);
        }

        void OnDisable()
        {
            if (sun != null) sun.cookie = null;
        }

        void Update() => Apply(false);

        void Apply(bool force)
        {
            if (sun == null || frames == null || frames.Length == 0) return;
            int f = Mathf.FloorToInt(Time.time * framesPerSecond) % frames.Length;
            if (f != lastFrame || force)
            {
                lastFrame = f;
                sun.cookie = frames[f];
            }
            if (lightData != null)
            {
                lightData.lightCookieSize = new Vector2(tileSize, tileSize);
                lightData.lightCookieOffset = drift * Time.time;
            }
        }
    }
}
