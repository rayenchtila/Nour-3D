using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    [Serializable]
    public struct SfxEntry
    {
        public string key;
        public AudioClip[] clips;
        [Range(0f, 1.5f)] public float volume;
        [Range(0f, 0.5f)] public float pitchVariation;
        [Range(0f, 1f)] public float spatialBlend;
    }

    [CreateAssetMenu(fileName = "AudioBank", menuName = "Ocean Discovery/Audio Bank")]
    public sealed class AudioBank : ScriptableObject
    {
        public SfxEntry[] sfx = Array.Empty<SfxEntry>();
        public AudioClip ambientLoop;
        public AudioClip surfaceLoop;
        public AudioClip breathLoop;
        public AudioClip scanLoop;
        public AudioClip skimLoop;
        public AudioClip sealLoop;
        public AudioClip cutLoop;

        Dictionary<string, SfxEntry> lookup;

        public bool TryGet(string key, out SfxEntry entry)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, SfxEntry>(sfx.Length);
                for (int i = 0; i < sfx.Length; i++) lookup[sfx[i].key] = sfx[i];
            }
            return lookup.TryGetValue(key, out entry);
        }
    }
}
