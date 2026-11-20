using UnityEngine;
using UnityEngine.Rendering;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Drives everything that makes the water look like water: depth-dependent fog colour and density,
    /// sunlight absorption, ambient light and the above-water transition. It also makes pollution visible:
    /// dissolved toxins turn the water murky olive and a surface oil slick blocks the sunlight above the diver.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class UnderwaterAtmosphere : MonoBehaviour
    {
        public static UnderwaterAtmosphere Instance { get; private set; }

        [Header("References")]
        [SerializeField] Camera viewCamera;
        [SerializeField] Light sun;
        [SerializeField] ExperienceSettings settings;

        [Header("Clean water")]
        public Color shallowColor = new Color(0.05f, 0.45f, 0.52f);
        public Color deepColor = new Color(0.005f, 0.075f, 0.17f);
        [Min(0f)] public float shallowDensity = 0.028f;
        [Min(0f)] public float deepDensity = 0.046f;
        [Min(1f)] public float colorDepth = 30f;

        [Header("Polluted water")]
        public Color toxicColor = new Color(0.22f, 0.27f, 0.07f);
        [Min(0f)] public float toxicDensityBoost = 0.085f;

        [Header("Sun")]
        public Color sunSurfaceColor = new Color(1f, 0.96f, 0.88f);
        public Color sunDeepColor = new Color(0.50f, 0.82f, 0.95f);
        [Min(0f)] public float sunIntensityAtSurface = 2.6f;
        [Min(0f)] public float sunAttenuation = 0.045f;
        [Range(0f, 1f)] public float oilSunBlock = 0.78f;

        [Header("Above the surface")]
        public Color skyHorizon = new Color(0.66f, 0.80f, 0.90f);
        [Min(0f)] public float aboveWaterSunIntensity = 2.8f;
        public Color aboveWaterAmbient = new Color(0.55f, 0.68f, 0.80f);

        static readonly int idFogColor = Shader.PropertyToID("_MP_FogColor");
        static readonly int idDeepColor = Shader.PropertyToID("_MP_DeepColor");
        static readonly int idSunDir = Shader.PropertyToID("_MP_SunDir");
        static readonly int idSunColor = Shader.PropertyToID("_MP_SunColor");
        static readonly int idMurk = Shader.PropertyToID("_MP_Murk");
        static readonly int idShaft = Shader.PropertyToID("_MP_ShaftIntensity");
        static readonly int idWaterLevel = Shader.PropertyToID("_MP_WaterLevel");
        static readonly int idOilCover = Shader.PropertyToID("_MP_OilCover");
        static readonly int idCamUnder = Shader.PropertyToID("_MP_CameraUnder");

        float underBlend = 1f;

        /// <summary>Camera depth below the (wavy) surface in metres; negative when above water.</summary>
        public float Depth { get; private set; }
        /// <summary>0..1 toxic turbidity at the camera.</summary>
        public float Murk { get; private set; }
        /// <summary>0..1 how much oil floats above the camera.</summary>
        public float OilCover { get; private set; }
        public bool IsUnderwater => Depth > 0f;
        public Color CurrentFogColor { get; private set; }

        public void Configure(Camera cam, Light sunLight, ExperienceSettings s)
        {
            viewCamera = cam;
            sun = sunLight;
            settings = s;
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void LateUpdate()
        {
            Camera cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam == null) return;
            float dt = Time.unscaledDeltaTime;
            Vector3 cp = cam.transform.position;
            float waterY = settings != null ? settings.waterLevel : 0f;
            float surfaceY = waterY + OceanWaves.Height(cp.x, cp.z, Time.time);
            Depth = surfaceY - cp.y;

            float targetUnder = MathX.SmoothStep(-0.10f, 0.10f, Depth);
            underBlend = Mathf.MoveTowards(underBlend, targetUnder, dt * 12f);

            PollutionField pf = PollutionField.Instance;
            float tox01 = pf != null ? Mathf.Clamp01(pf.SampleToxin(cp) / pf.ToxinMax) : 0f;
            float oil01 = pf != null ? Mathf.Clamp01(pf.SampleOil(cp)) : 0f;
            Murk = MathX.Damp(Murk, Mathf.Clamp01(tox01 * 1.35f), 1.4f, dt);
            OilCover = MathX.Damp(OilCover, Mathf.Clamp01(oil01 * 1.2f), 1.4f, dt);

            float depthPos = Mathf.Max(0f, Depth);
            float t = Mathf.Clamp01(depthPos / colorDepth);
            t = t * t * (3f - 2f * t);

            Color clean = Color.Lerp(shallowColor, deepColor, t);
            float dens = Mathf.Lerp(shallowDensity, deepDensity, t);
            Color fog = Color.Lerp(clean, toxicColor * Mathf.Lerp(1f, 0.35f, t), Murk * 0.85f);
            fog = Color.Lerp(fog, fog * 0.55f, OilCover * 0.6f);
            dens += toxicDensityBoost * Murk;
            dens += 0.012f * OilCover;

            // Blend to the above-water look when the camera leaves the water.
            Color above = skyHorizon;
            Color finalFog = Color.Lerp(above, fog, underBlend);
            float finalDensity = Mathf.Lerp(0.0012f, dens, underBlend);

            CurrentFogColor = finalFog;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = finalFog;
            RenderSettings.fogDensity = finalDensity;

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = finalFog;

            // Ambient light follows the water colour so unlit pockets of the reef never go black.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Color ambSky = Color.Lerp(aboveWaterAmbient, fog * 1.55f + new Color(0.01f, 0.03f, 0.04f), underBlend);
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambSky * 0.62f;
            RenderSettings.ambientGroundColor = ambSky * 0.28f;

            if (sun != null)
            {
                float oilFactor = 1f - OilCover * oilSunBlock;
                float underI = sunIntensityAtSurface * Mathf.Exp(-sunAttenuation * depthPos) * oilFactor;
                sun.intensity = Mathf.Lerp(aboveWaterSunIntensity, underI, underBlend);
                sun.color = Color.Lerp(sunSurfaceColor, Color.Lerp(sunSurfaceColor, sunDeepColor, Mathf.Clamp01(depthPos / 16f)), underBlend);
                Shader.SetGlobalVector(idSunDir, -sun.transform.forward);
                Shader.SetGlobalVector(idSunColor, ((Vector4)sun.color.linear) * sun.intensity);
            }

            float shaft = Mathf.Exp(-0.035f * depthPos) * (1f - OilCover * 0.9f) * (1f - Murk * 0.55f) * underBlend;
            Shader.SetGlobalVector(idFogColor, (Vector4)fog.linear);
            Shader.SetGlobalVector(idDeepColor, (Vector4)deepColor.linear);
            Shader.SetGlobalFloat(idMurk, Murk);
            Shader.SetGlobalFloat(idOilCover, OilCover);
            Shader.SetGlobalFloat(idShaft, shaft);
            Shader.SetGlobalFloat(idWaterLevel, waterY);
            Shader.SetGlobalFloat(idCamUnder, underBlend);
        }
    }
}
