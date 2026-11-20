#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>Deterministic DSP-synthesised sound effects and ambience, written as 16-bit mono WAV files.</summary>
    public static class ProceduralAudio
    {
        const int SR = 44100;

        sealed class Rng
        {
            uint s;
            public Rng(uint seed) { s = seed * 2654435761u + 12345u; }
            public float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 16777216f; }
            public float Signed() => Next() * 2f - 1f;
        }

        sealed class LowPass
        {
            float y; readonly float a;
            public LowPass(float fc) { a = 1f - Mathf.Exp(-2f * Mathf.PI * fc / SR); }
            public float Process(float x) { y += a * (x - y); return y; }
        }

        static float[] Buf(float seconds) => new float[Mathf.CeilToInt(seconds * SR)];
        static float Smooth(float t) => t * t * (3f - 2f * t);
        static float Env(float t, float attack, float decay) => Mathf.Clamp01(t / attack) * Mathf.Exp(-t / decay);

        static void Add(float[] dst, float[] src, float gain = 1f, int offset = 0)
        {
            for (int i = 0; i < src.Length && i + offset < dst.Length; i++) if (i + offset >= 0) dst[i + offset] += src[i] * gain;
        }

        static void Tone(float[] dst, float start, float dur, float f0, float f1, float gain, float attack = 0.004f, float decay = 0.12f, float harmonics = 0.25f)
        {
            int s0 = Mathf.RoundToInt(start * SR), n = Mathf.RoundToInt(dur * SR);
            double phase = 0;
            for (int i = 0; i < n && s0 + i < dst.Length; i++)
            {
                float t = i / (float)SR;
                float f = Mathf.Lerp(f0, f1, i / (float)n);
                phase += f / SR;
                float e = Env(t, attack, decay) * (1f - Smooth(Mathf.Clamp01((t - (dur - 0.03f)) / 0.03f)));
                float v = Mathf.Sin((float)(phase * 2 * Math.PI)) + harmonics * Mathf.Sin((float)(phase * 4 * Math.PI)) * 0.5f;
                dst[s0 + i] += v * e * gain;
            }
        }

        static void Bubble(float[] dst, float start, float freq, float gain)
        {
            int s0 = Mathf.RoundToInt(start * SR);
            int n = Mathf.RoundToInt(0.07f * SR);
            double phase = 0;
            for (int i = 0; i < n && s0 + i < dst.Length; i++)
            {
                float t = i / (float)SR;
                float f = freq * (1f + 5f * t * 6f);
                phase += f / SR;
                dst[s0 + i] += Mathf.Sin((float)(phase * 2 * Math.PI)) * Mathf.Exp(-t * 52f) * gain;
            }
        }

        static void Normalize(float[] b, float peak = 0.85f)
        {
            float m = 1e-5f;
            for (int i = 0; i < b.Length; i++) m = Mathf.Max(m, Mathf.Abs(b[i]));
            float k = peak / m;
            for (int i = 0; i < b.Length; i++) b[i] *= k;
        }

        /// <summary>Makes a buffer loop seamlessly by cross-fading its tail into its head.</summary>
        static float[] MakeLoop(float[] b, float fadeSeconds)
        {
            int f = Mathf.Min(b.Length / 3, Mathf.RoundToInt(fadeSeconds * SR));
            int n = b.Length - f;
            var o = new float[n];
            Array.Copy(b, 0, o, 0, n);
            for (int i = 0; i < f; i++)
            {
                float t = i / (float)f;
                o[i] = Mathf.Lerp(b[n + i], b[i], Smooth(t));
            }
            return o;
        }

        public static void WriteWav(string assetPath, float[] samples)
        {
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms))
            {
                int dataLen = samples.Length * 2;
                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataLen);
                bw.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                bw.Write(16); bw.Write((short)1); bw.Write((short)1);
                bw.Write(SR); bw.Write(SR * 2); bw.Write((short)2); bw.Write((short)16);
                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataLen);
                foreach (float f in samples) bw.Write((short)(Mathf.Clamp(f, -1f, 1f) * 32767f));
            }
            AssetUtil.WriteBytes(assetPath, ms.ToArray());
        }

        // ------------------------------------------------------------------ loops

        public static float[] Ambience()
        {
            var rng = new Rng(11);
            float dur = 16f;
            var o = Buf(dur + 2f);
            var lp = new LowPass(150f); var lp2 = new LowPass(60f); var lp3 = new LowPass(900f); var lp4 = new LowPass(300f);
            float brown = 0f;
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)SR;
                brown = brown * 0.998f + rng.Signed() * 0.03f;
                float rumble = lp.Process(brown * 6f) + lp2.Process(rng.Signed()) * 0.8f;
                float hiss = (lp3.Process(rng.Signed()) - lp4.Process(rng.Signed())) * 0.22f;
                float swell = 0.65f + 0.35f * Mathf.Sin(t * 2f * Mathf.PI * 0.07f) * Mathf.Sin(t * 2f * Mathf.PI * 0.113f + 1f);
                o[i] = (rumble * 0.9f + hiss * swell);
            }
            for (int k = 0; k < 40; k++) Bubble(o, rng.Next() * dur, 500f + rng.Next() * 900f, 0.06f + rng.Next() * 0.05f);
            Normalize(o, 0.55f);
            return MakeLoop(o, 2f);
        }

        public static float[] SurfaceLoop()
        {
            var rng = new Rng(21);
            float dur = 12f;
            var o = Buf(dur + 2f);
            var a = new LowPass(1400f); var b = new LowPass(250f); var c = new LowPass(3500f); var d = new LowPass(1200f);
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)SR;
                float wave = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / 5.3f), 2f);
                float lap = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / 2.9f + 1.2f), 3f);
                float body = a.Process(rng.Signed()) - b.Process(rng.Signed());
                float splash = (c.Process(rng.Signed()) - d.Process(rng.Signed())) * lap;
                o[i] = body * (0.25f + 0.75f * wave) + splash * 0.4f;
            }
            Normalize(o, 0.5f);
            return MakeLoop(o, 2f);
        }

        public static float[] BreathLoop()
        {
            var rng = new Rng(31);
            float dur = 4.8f;
            var o = Buf(dur);
            var lp = new LowPass(2600f); var hp = new LowPass(600f); var lp2 = new LowPass(900f); var hp2 = new LowPass(150f);
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)SR;
                // inhale 0.1–1.2 s
                float inh = t > 0.1f && t < 1.3f ? Mathf.Sin((t - 0.1f) / 1.2f * Mathf.PI) : 0f;
                float exh = t > 2.0f && t < 4.0f ? Mathf.Sin((t - 2.0f) / 2.0f * Mathf.PI) : 0f;
                float w = rng.Signed();
                float inhale = (lp.Process(w) - hp.Process(w)) * Mathf.Pow(inh, 1.4f) * 1.1f;
                float w2 = rng.Signed();
                float exhale = (lp2.Process(w2) - hp2.Process(w2)) * Mathf.Pow(exh, 1.2f) * 0.8f;
                o[i] = inhale + exhale;
            }
            for (int k = 0; k < 34; k++)
            {
                float st = 2.1f + Mathf.Pow(rng.Next(), 1.6f) * 1.9f;
                Bubble(o, st, 380f + rng.Next() * 900f, 0.2f * (1f - (st - 2.1f) / 2.4f));
            }
            Normalize(o, 0.6f);
            return MakeLoop(o, 0.25f);
        }

        public static float[] ScanLoop()
        {
            var o = Buf(1.4f);
            float[] seq = { 520f, 780f, 650f, 910f };
            for (int i = 0; i < seq.Length; i++) Tone(o, i * 0.34f, 0.3f, seq[i], seq[i] * 1.01f, 0.35f, 0.01f, 0.15f, 0.1f);
            for (int i = 0; i < o.Length; i++) o[i] *= 0.7f + 0.3f * Mathf.Sin(i / (float)SR * 2f * Mathf.PI * 11f);
            Normalize(o, 0.5f);
            return MakeLoop(o, 0.08f);
        }

        public static float[] SkimLoop()
        {
            var rng = new Rng(41);
            var o = Buf(2.2f);
            var lp = new LowPass(900f); var hp = new LowPass(120f);
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)SR;
                float w = rng.Signed();
                float flutter = 0.6f + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * 7f) * Mathf.Sin(t * 2f * Mathf.PI * 1.3f);
                o[i] = (lp.Process(w) - hp.Process(w)) * flutter;
            }
            for (int k = 0; k < 22; k++) Bubble(o, rng.Next() * 2f, 300f + rng.Next() * 400f, 0.12f);
            Normalize(o, 0.5f);
            return MakeLoop(o, 0.2f);
        }

        public static float[] SealLoop()
        {
            var rng = new Rng(51);
            var o = Buf(2.0f);
            var lp = new LowPass(1800f); var hp = new LowPass(400f);
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)SR;
                float w = rng.Signed();
                o[i] = (lp.Process(w) - hp.Process(w)) * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 3f)) * 0.8f;
            }
            Tone(o, 0f, 2.0f, 180f, 230f, 0.12f, 0.2f, 5f, 0.0f);
            for (int k = 0; k < 40; k++) Bubble(o, rng.Next() * 1.9f, 600f + rng.Next() * 1000f, 0.1f);
            Normalize(o, 0.5f);
            return MakeLoop(o, 0.15f);
        }

        public static float[] CutLoop()
        {
            var rng = new Rng(61);
            var o = Buf(0.5f);
            for (int k = 0; k < 8; k++)
            {
                int s0 = Mathf.RoundToInt(k * 0.0625f * SR);
                var lp = new LowPass(3500f);
                for (int i = 0; i < 0.03f * SR && s0 + i < o.Length; i++)
                    o[s0 + i] += lp.Process(rng.Signed()) * Mathf.Exp(-i / (0.008f * SR)) * 0.9f;
            }
            Tone(o, 0f, 0.5f, 160f, 160f, 0.08f, 0.01f, 3f, 0.6f);
            Normalize(o, 0.5f);
            return MakeLoop(o, 0.02f);
        }

        // ------------------------------------------------------------------ one-shots

        public static float[] Grab()
        {
            var rng = new Rng(2);
            var o = Buf(0.22f);
            var lp = new LowPass(1500f);
            for (int i = 0; i < 0.05f * SR; i++) o[i] += lp.Process(rng.Signed()) * Mathf.Exp(-i / (0.012f * SR)) * 0.8f;
            Tone(o, 0f, 0.2f, 220f, 150f, 0.55f, 0.002f, 0.06f, 0.2f);
            Normalize(o, 0.6f);
            return o;
        }

        public static float[] Drop()
        {
            var rng = new Rng(3);
            var o = Buf(0.5f);
            var lp = new LowPass(900f); var hp = new LowPass(120f);
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)SR;
                float w = rng.Signed();
                o[i] += (lp.Process(w) - hp.Process(w)) * Mathf.Exp(-t / 0.09f) * 0.9f;
            }
            Tone(o, 0f, 0.3f, 130f, 70f, 0.5f, 0.002f, 0.1f, 0.1f);
            for (int k = 0; k < 6; k++) Bubble(o, 0.02f + rng.Next() * 0.15f, 500f + rng.Next() * 700f, 0.12f);
            Normalize(o, 0.65f);
            return o;
        }

        public static float[] SortOk()
        {
            var o = Buf(0.7f);
            Tone(o, 0f, 0.5f, 659.25f, 659.25f, 0.5f, 0.004f, 0.18f, 0.35f);
            Tone(o, 0.11f, 0.55f, 987.77f, 987.77f, 0.45f, 0.004f, 0.22f, 0.35f);
            Normalize(o, 0.55f);
            return o;
        }

        public static float[] SortBad()
        {
            var o = Buf(0.5f);
            Tone(o, 0f, 0.4f, 196f, 140f, 0.55f, 0.006f, 0.16f, 0.9f);
            Tone(o, 0.0f, 0.4f, 207f, 148f, 0.4f, 0.006f, 0.16f, 0.9f);
            Normalize(o, 0.5f);
            return o;
        }

        public static float[] ScanDone()
        {
            var o = Buf(0.8f);
            float[] f = { 523.25f, 659.25f, 783.99f };
            for (int i = 0; i < f.Length; i++) Tone(o, i * 0.08f, 0.45f, f[i], f[i], 0.4f, 0.004f, 0.2f, 0.3f);
            Normalize(o, 0.55f);
            return o;
        }

        public static float[] SealDone()
        {
            var rng = new Rng(7);
            var o = Buf(0.9f);
            Tone(o, 0f, 0.25f, 110f, 70f, 0.6f, 0.002f, 0.08f, 0.5f);
            var lp = new LowPass(2500f);
            for (int i = 0; i < 0.04f * SR; i++) o[i] += lp.Process(rng.Signed()) * Mathf.Exp(-i / (0.01f * SR)) * 0.8f;
            Tone(o, 0.18f, 0.6f, 523.25f, 523.25f, 0.35f, 0.004f, 0.25f, 0.3f);
            Tone(o, 0.30f, 0.6f, 783.99f, 783.99f, 0.3f, 0.004f, 0.25f, 0.3f);
            Normalize(o, 0.6f);
            return o;
        }

        public static float[] NetCut()
        {
            var rng = new Rng(8);
            var o = Buf(0.35f);
            var lp = new LowPass(4000f);
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)SR;
                o[i] += lp.Process(rng.Signed()) * Mathf.Exp(-t / 0.02f);
            }
            Tone(o, 0f, 0.25f, 900f, 300f, 0.35f, 0.001f, 0.05f, 0.8f);
            Normalize(o, 0.65f);
            return o;
        }

        public static float[] TurtleFree()
        {
            var o = Buf(2.2f);
            float[] chord = { 261.63f, 329.63f, 392f, 523.25f };
            for (int i = 0; i < chord.Length; i++) Tone(o, i * 0.12f, 2.0f, chord[i], chord[i], 0.25f, 0.25f, 0.9f, 0.2f);
            Normalize(o, 0.5f);
            return o;
        }

        public static float[] MissionStart()
        {
            var o = Buf(1.2f);
            Tone(o, 0f, 1.0f, 220f, 220f, 0.3f, 0.12f, 0.5f, 0.3f);
            Tone(o, 0.12f, 1.0f, 330f, 330f, 0.25f, 0.12f, 0.5f, 0.3f);
            Tone(o, 0.24f, 0.9f, 440f, 440f, 0.2f, 0.12f, 0.5f, 0.3f);
            Normalize(o, 0.45f);
            return o;
        }

        public static float[] MissionDone()
        {
            var o = Buf(1.6f);
            float[] f = { 392f, 493.88f, 587.33f, 783.99f };
            for (int i = 0; i < f.Length; i++) Tone(o, i * 0.1f, 1.2f, f[i], f[i], 0.3f, 0.01f, 0.45f, 0.3f);
            Normalize(o, 0.55f);
            return o;
        }

        /// <summary>A body hitting the sea: a crack of broadband noise whose brightness collapses as the water closes, a low thump, and a bubbly tail.</summary>
        public static float[] Splash()
        {
            var rng = new Rng(21);
            var o = Buf(1.6f);
            var air = new LowPass(7000f); var mid = new LowPass(1800f); var low = new LowPass(380f); var hp = new LowPass(160f);
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)SR;
                float w = rng.Signed();
                float bright = air.Process(w) - mid.Process(w);              // the slap
                float body = mid.Process(w) - hp.Process(w);                  // the rush of water
                float thump = low.Process(w);
                float attack = Smooth(Mathf.Clamp01(t / 0.006f));
                o[i] += (bright * Mathf.Exp(-t / 0.07f) * 1.2f + body * Mathf.Exp(-t / 0.35f) * 0.9f + thump * Mathf.Exp(-t / 0.2f) * 1.1f) * attack;
            }
            Tone(o, 0f, 0.35f, 95f, 45f, 0.6f, 0.002f, 0.2f, 0.1f);
            for (int k = 0; k < 70; k++) Bubble(o, 0.04f + rng.Next() * 1.1f, 300f + rng.Next() * 1300f, 0.2f * (1f - k / 80f));
            Normalize(o, 0.7f);
            return o;
        }

        public static float[] DiveStart()
        {
            var rng = new Rng(9);
            var o = Buf(1.4f);
            var lp = new LowPass(1200f); var hp = new LowPass(200f);
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)SR;
                float w = rng.Signed();
                o[i] += (lp.Process(w) - hp.Process(w)) * Mathf.Exp(-t / 0.4f) * Smooth(Mathf.Clamp01(t / 0.05f));
            }
            for (int k = 0; k < 50; k++) Bubble(o, rng.Next() * 0.9f, 350f + rng.Next() * 1100f, 0.18f * (1f - k / 60f));
            Normalize(o, 0.6f);
            return o;
        }

        public static float[] ToolSwitch()
        {
            var o = Buf(0.12f);
            Tone(o, 0f, 0.08f, 1200f, 900f, 0.4f, 0.001f, 0.02f, 0.5f);
            Normalize(o, 0.45f);
            return o;
        }

        public static float[] UiClick()
        {
            var o = Buf(0.1f);
            Tone(o, 0f, 0.07f, 900f, 700f, 0.4f, 0.001f, 0.025f, 0.4f);
            Normalize(o, 0.4f);
            return o;
        }

        public static float[] UiHover()
        {
            var o = Buf(0.06f);
            Tone(o, 0f, 0.05f, 1500f, 1500f, 0.25f, 0.002f, 0.015f, 0.1f);
            Normalize(o, 0.2f);
            return o;
        }

        public static float[] QuizRight()
        {
            var o = Buf(0.6f);
            Tone(o, 0f, 0.4f, 587.33f, 587.33f, 0.4f, 0.004f, 0.2f, 0.3f);
            Tone(o, 0.09f, 0.45f, 880f, 880f, 0.4f, 0.004f, 0.25f, 0.3f);
            Normalize(o, 0.5f);
            return o;
        }

        public static float[] QuizWrong()
        {
            var o = Buf(0.5f);
            Tone(o, 0f, 0.35f, 311f, 233f, 0.45f, 0.006f, 0.18f, 0.4f);
            Normalize(o, 0.45f);
            return o;
        }
    }
}
#endif
