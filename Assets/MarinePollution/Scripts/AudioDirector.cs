using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Plays all sound: pooled one-shots requested through <see cref="PollutionEvents"/>, depth-aware ambience,
    /// tool loops and the muffled "underwater" low-pass on the listener.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        [SerializeField] AudioBank bank;
        [SerializeField] DiverToolbelt toolbelt;
        [SerializeField] AudioLowPassFilter listenerFilter;
        [SerializeField, Range(4, 24)] int poolSize = 12;

        AudioSource[] pool;
        int poolIndex;
        AudioSource ambience, surface, breath, scanLoop, skimLoop, sealLoop, cutLoop;
        float underSmoothed = 1f;

        public void Configure(AudioBank b, DiverToolbelt belt, AudioLowPassFilter filter)
        {
            bank = b;
            toolbelt = belt;
            listenerFilter = filter;
        }

        void Awake()
        {
            pool = new AudioSource[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject("Sfx_" + i);
                go.transform.SetParent(transform, false);
                AudioSource s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.minDistance = 1.2f;
                s.maxDistance = 40f;
                s.dopplerLevel = 0f;
                pool[i] = s;
            }
            ambience = MakeLoop("Ambience", bank != null ? bank.ambientLoop : null, 0f);
            surface = MakeLoop("SurfaceAmbience", bank != null ? bank.surfaceLoop : null, 0f);
            breath = MakeLoop("Breath", bank != null ? bank.breathLoop : null, 0f);
            scanLoop = MakeLoop("ScanLoop", bank != null ? bank.scanLoop : null, 0f);
            skimLoop = MakeLoop("SkimLoop", bank != null ? bank.skimLoop : null, 0f);
            sealLoop = MakeLoop("SealLoop", bank != null ? bank.sealLoop : null, 0f);
            cutLoop = MakeLoop("CutLoop", bank != null ? bank.cutLoop : null, 0f);
            ApplyVolume();
        }

        AudioSource MakeLoop(string name, AudioClip clip, float volume)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.spatialBlend = 0f;
            s.volume = volume;
            s.playOnAwake = false;
            s.ignoreListenerPause = true;
            if (clip != null) s.Play();
            return s;
        }

        void OnEnable()
        {
            PollutionEvents.SfxRequested += PlayUi;
            PollutionEvents.SfxRequestedAt += PlayAt;
            UserPrefs.Changed += ApplyVolume;
        }

        void OnDisable()
        {
            PollutionEvents.SfxRequested -= PlayUi;
            PollutionEvents.SfxRequestedAt -= PlayAt;
            UserPrefs.Changed -= ApplyVolume;
        }

        void ApplyVolume() => AudioListener.volume = UserPrefs.MasterVolume;

        void PlayUi(string key) => Play(key, null);
        void PlayAt(Vector3 pos, string key) => Play(key, pos);

        void Play(string key, Vector3? position)
        {
            if (bank == null || !bank.TryGet(key, out SfxEntry e) || e.clips == null || e.clips.Length == 0) return;
            AudioClip clip = e.clips[Random.Range(0, e.clips.Length)];
            if (clip == null) return;
            AudioSource s = pool[poolIndex];
            poolIndex = (poolIndex + 1) % pool.Length;
            s.Stop();
            s.clip = clip;
            s.volume = e.volume <= 0f ? 1f : e.volume;
            s.pitch = 1f + Random.Range(-e.pitchVariation, e.pitchVariation);
            bool positional = position.HasValue && e.spatialBlend > 0.01f;
            s.spatialBlend = positional ? e.spatialBlend : 0f;
            s.ignoreListenerPause = !positional;
            if (positional) s.transform.position = position.Value;
            s.Play();
        }

        void Update()
        {
            UnderwaterAtmosphere atm = UnderwaterAtmosphere.Instance;
            float under = atm != null ? Mathf.Clamp01(atm.Depth / 0.6f + 0.5f) : 1f;
            underSmoothed = Mathf.MoveTowards(underSmoothed, under, Time.unscaledDeltaTime * 3f);
            float depth = atm != null ? Mathf.Max(0f, atm.Depth) : 5f;

            if (ambience != null) ambience.volume = Mathf.Lerp(0f, 0.55f, underSmoothed) * Mathf.Lerp(1f, 0.7f, Mathf.Clamp01(depth / 25f));
            if (surface != null) surface.volume = Mathf.Lerp(0.45f, 0f, underSmoothed);
            if (listenerFilter != null)
            {
                listenerFilter.enabled = true;
                float murk = atm != null ? atm.Murk : 0f;
                listenerFilter.cutoffFrequency = Mathf.Lerp(22000f, Mathf.Lerp(3200f, 1800f, murk), underSmoothed);
            }

            // exhaled breath: gentle looping bed, louder with effort
            if (breath != null)
            {
                float effort = toolbelt != null && toolbelt.Diver != null ? toolbelt.Diver.Effort : 0f;
                float target = underSmoothed * (0.18f + 0.2f * effort);
                breath.volume = Mathf.MoveTowards(breath.volume, target, Time.unscaledDeltaTime * 0.6f);
                breath.pitch = 1f + effort * 0.12f;
            }

            if (toolbelt != null)
            {
                DiverTool t = toolbelt.Active;
                bool work = t != null && t.IsWorking && toolbelt.ControlEnabled;
                FadeLoop(scanLoop, work && t.Id == ToolId.Grabber, 0.45f);
                FadeLoop(skimLoop, work && t.Id == ToolId.Skimmer, 0.55f);
                FadeLoop(sealLoop, work && t.Id == ToolId.Sealant, 0.5f);
                FadeLoop(cutLoop, work && t.Id == ToolId.Cutter, 0.55f);
            }
        }

        static void FadeLoop(AudioSource s, bool on, float volume)
        {
            if (s == null || s.clip == null) return;
            s.volume = Mathf.MoveTowards(s.volume, on ? volume : 0f, Time.unscaledDeltaTime * 4f);
        }
    }
}
