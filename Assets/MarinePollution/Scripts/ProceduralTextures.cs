#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>All textures that are generated rather than downloaded.</summary>
    public static class ProceduralTextures
    {
        // ------------------------------------------------------------------ helpers

        public static Texture2D Make(int w, int h, Func<float, float, Color> f, bool linear = false)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, linear);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            t.SetPixels32(px);
            t.Apply(false);
            return t;
        }

        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        static Vector2 Gradient(int ix, int iy, int seed)
        {
            float a = Noise.Hash01(ix * 73856093 ^ iy * 19349663 ^ seed * 83492791) * Mathf.PI * 2f;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        /// <summary>Periodic gradient noise in roughly [-1,1]; tiles every <paramref name="period"/> cells.</summary>
        public static float PerlinPeriodic(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            int xa = ((x0 % period) + period) % period, xb = (xa + 1) % period;
            int ya = ((y0 % period) + period) % period, yb = (ya + 1) % period;
            float n00 = Vector2.Dot(Gradient(xa, ya, seed), new Vector2(fx, fy));
            float n10 = Vector2.Dot(Gradient(xb, ya, seed), new Vector2(fx - 1f, fy));
            float n01 = Vector2.Dot(Gradient(xa, yb, seed), new Vector2(fx, fy - 1f));
            float n11 = Vector2.Dot(Gradient(xb, yb, seed), new Vector2(fx - 1f, fy - 1f));
            float u = Fade(fx), v = Fade(fy);
            return Mathf.Lerp(Mathf.Lerp(n00, n10, u), Mathf.Lerp(n01, n11, u), v) * 1.41f;
        }

        public static float FbmPeriodic(float u, float v, int baseCells, int octaves, int seed)
        {
            float amp = 0.5f, sum = 0f, norm = 0f;
            int cells = baseCells;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * PerlinPeriodic(u * cells, v * cells, cells, seed + o * 17);
                norm += amp;
                amp *= 0.5f;
                cells *= 2;
            }
            return sum / norm; // -1..1
        }

        // ------------------------------------------------------------------ caustics

        static readonly float[] CausticSpeeds = { -2f, -1f, 1f, 1f, 2f };

        static float Caustic(float u, float v, float t)
        {
            const float TAU = 6.28318530718f;
            float px = Mathf.Repeat(u * TAU, TAU) - 250f, py = Mathf.Repeat(v * TAU, TAU) - 250f;
            float ix = px, iy = py;
            float c = 1f;
            const float inten = 0.005f;
            for (int n = 0; n < 5; n++)
            {
                float tt = t * CausticSpeeds[n];
                float nx = px + Mathf.Cos(tt - ix) + Mathf.Sin(tt + iy);
                float ny = py + Mathf.Sin(tt - iy) + Mathf.Cos(tt + ix);
                ix = nx; iy = ny;
                float ax = px / (Mathf.Sin(ix + tt) / inten);
                float ay = py / (Mathf.Cos(iy + tt) / inten);
                c += 1f / Mathf.Max(1e-4f, Mathf.Sqrt(ax * ax + ay * ay));
            }
            c /= 5f;
            c = 1.17f - Mathf.Pow(c, 1.4f);
            return Mathf.Pow(Mathf.Abs(c), 8f);
        }

        /// <summary>Seamlessly looping caustic cookie frames (tileable in space and time).</summary>
        public static List<Texture2D> CausticFrames(int count, int size)
        {
            var raw = new float[count][];
            double sum = 0; long n = 0;
            for (int k = 0; k < count; k++)
            {
                float t = k / (float)count * Mathf.PI * 2f;
                raw[k] = new float[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float c = Caustic((x + 0.5f) / size, (y + 0.5f) / size, t);
                        raw[k][y * size + x] = c;
                        sum += c; n++;
                    }
            }
            float mean = (float)(sum / n);
            var list = new List<Texture2D>();
            for (int k = 0; k < count; k++)
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
                var px = new Color32[size * size];
                for (int i = 0; i < px.Length; i++)
                {
                    float c = Mathf.Clamp01(raw[k][i] / (mean * 2.6f));
                    float v = Mathf.Lerp(0.36f, 1f, Mathf.Sqrt(c));
                    byte g = (byte)(v * 255f);
                    px[i] = new Color32(g, g, g, g);
                }
                tex.SetPixels32(px);
                tex.Apply(false);
                list.Add(tex);
            }
            return list;
        }

        // ------------------------------------------------------------------ water & noise

        public static Texture2D WaterNormal(int size)
        {
            var h = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    h[y * size + x] = FbmPeriodic((x + 0.5f) / size, (y + 0.5f) / size, 6, 5, 11);
            return Make(size, size, (u, v) =>
            {
                int x = Mathf.Clamp(Mathf.FloorToInt(u * size), 0, size - 1), y = Mathf.Clamp(Mathf.FloorToInt(v * size), 0, size - 1);
                float hx = h[y * size + (x + 1) % size] - h[y * size + (x - 1 + size) % size];
                float hy = h[((y + 1) % size) * size + x] - h[((y - 1 + size) % size) * size + x];
                Vector3 n = new Vector3(-hx * 5.5f, -hy * 5.5f, 1f).normalized;
                return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }, true);
        }

        public static Texture2D NoiseTile(int size, int cells, int seed)
        {
            return Make(size, size, (u, v) =>
            {
                float n = FbmPeriodic(u, v, cells, 4, seed) * 0.5f + 0.5f;
                n = Mathf.Clamp01((n - 0.18f) * 1.55f);
                return new Color(n, n, n, 1f);
            }, true);
        }

        // ------------------------------------------------------------------ sprites

        public static Texture2D SoftSprite(int size = 128)
        {
            return Make(size, size, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.7f);
                return new Color(1f, 1f, 1f, a);
            }, false);
        }

        public static Texture2D BubbleSprite(int size = 128)
        {
            return Make(size, size, (u, v) =>
            {
                Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
                float d = p.magnitude;
                float ring = Mathf.SmoothStep(0.62f, 0.9f, d) * (1f - Mathf.SmoothStep(0.9f, 1f, d));
                float fill = (1f - Mathf.SmoothStep(0.6f, 1f, d)) * 0.08f;
                float hl = Mathf.Clamp01(1f - Vector2.Distance(p, new Vector2(-0.35f, 0.4f)) * 4.2f);
                float a = Mathf.Clamp01(ring * 0.75f + fill + hl * hl * 0.95f);
                return new Color(0.9f, 0.97f, 1f, a);
            }, false);
        }

        public static Texture2D PuffSprite(int size = 128, int seed = 3)
        {
            return Make(size, size, (u, v) =>
            {
                Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
                float d = p.magnitude;
                float n = FbmPeriodic(u, v, 4, 4, seed) * 0.5f + 0.5f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.2f) * Mathf.Clamp01(0.35f + n * 1.0f);
                return new Color(1f, 1f, 1f, a);
            }, false);
        }

        public static Texture2D BeamSprite(int w = 8, int h = 64)
        {
            return Make(w, h, (u, v) =>
            {
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 2f), 1.2f) * Mathf.Lerp(1f, 0.6f, v);
                return new Color(1f, 1f, 1f, a);
            }, false);
        }

        // ------------------------------------------------------------------ creature skins

        /// <summary>Skin sheet: u goes around the body (0 = right flank, 0.25 = belly, 0.5 = left flank, 0.75 = back), v from tail (0) to snout (1). v &lt; 0.06 is the fin row.</summary>
        public static Texture2D FishSkin(Color back, Color flank, Color belly, Color fin, Color? stripe = null, float stripeV = 0.6f, bool lateralLine = false)
        {
            return Make(128, 256, (u, v) =>
            {
                if (v < 0.065f) return fin;
                float around = Mathf.Cos((u - 0.75f) * Mathf.PI * 2f) * 0.5f + 0.5f; // 1 on the back, 0 on the belly
                Color c = around > 0.5f ? Color.Lerp(flank, back, (around - 0.5f) * 2f) : Color.Lerp(belly, flank, around * 2f);
                float scales = 0.94f + 0.06f * Mathf.Sin(u * 160f + v * 70f) * Mathf.Sin(v * 90f);
                c *= scales;
                if (stripe.HasValue)
                {
                    float s = Mathf.SmoothStep(0.04f, 0f, Mathf.Abs(v - stripeV));
                    c = Color.Lerp(c, stripe.Value, s * 0.85f);
                }
                if (lateralLine)
                {
                    float l = Mathf.SmoothStep(0.012f, 0f, Mathf.Abs(Mathf.Repeat(u + 0.25f, 0.5f) - 0.25f));
                    c = Color.Lerp(c, flank * 0.7f, l * 0.35f);
                }
                // eye spots on both flanks near the snout
                foreach (float eu in new[] { 0.02f, 0.48f })
                {
                    float du = Mathf.Min(Mathf.Abs(u - eu), 1f - Mathf.Abs(u - eu)) * 2.2f;
                    float d = Mathf.Sqrt(du * du + (v - 0.865f) * (v - 0.865f) * 1.2f);
                    c = Color.Lerp(c, new Color(0.03f, 0.03f, 0.04f), Mathf.SmoothStep(0.045f, 0.03f, d));
                    c = Color.Lerp(c, new Color(0.95f, 0.85f, 0.4f), Mathf.SmoothStep(0.062f, 0.048f, d) * 0.55f);
                }
                c.a = 1f;
                return c;
            });
        }

        public static Texture2D TurtleShell(int size = 512)
        {
            return Make(size, size, (u, v) =>
            {
                // cellular scutes on a stretched grid
                float x = u * 9f, y = v * 7f;
                int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
                float best = 9f, second = 9f; Vector2 bestId = Vector2.zero;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector2 id = new Vector2(cx + i, cy + j);
                        Vector2 pt = id + new Vector2(Noise.Hash01((int)id.x * 31 + (int)id.y * 57), Noise.Hash01((int)id.x * 71 + (int)id.y * 13)) * 0.8f + Vector2.one * 0.1f;
                        float d = Vector2.Distance(new Vector2(x, y), pt);
                        if (d < best) { second = best; best = d; bestId = id; } else if (d < second) second = d;
                    }
                float edge = Mathf.SmoothStep(0.0f, 0.12f, second - best);
                float tone = Noise.Hash01((int)bestId.x * 91 + (int)bestId.y * 17);
                Color baseC = Color.Lerp(new Color(0.46f, 0.34f, 0.15f), new Color(0.68f, 0.53f, 0.24f), tone);
                float streak = Mathf.Abs(Mathf.Sin((x + y * 0.4f) * 5f + tone * 6f)) * 0.5f;
                baseC = Color.Lerp(baseC, new Color(0.84f, 0.68f, 0.32f), streak * 0.45f);
                baseC *= Mathf.Lerp(0.55f, 1f, edge);
                float algae = Noise.Fbm(u * 8f, v * 8f, 3);
                baseC = Color.Lerp(baseC, new Color(0.18f, 0.28f, 0.12f), Mathf.Clamp01((algae - 0.55f) * 2f) * 0.5f);
                baseC.a = 1f;
                return baseC;
            });
        }

        public static Texture2D TurtleSkin(int size = 256)
        {
            return Make(size, size, (u, v) =>
            {
                float n = Noise.Fbm(u * 18f, v * 18f, 3);
                float scale = Mathf.Abs(Mathf.Sin(u * 90f) * Mathf.Sin(v * 90f));
                Color c = Color.Lerp(new Color(0.48f, 0.54f, 0.36f), new Color(0.74f, 0.70f, 0.46f), n);
                c *= Mathf.Lerp(0.82f, 1.05f, scale);
                c.a = 1f;
                return c;
            });
        }

        public static Texture2D CoralDetail(int size = 256)
        {
            return Make(size, size, (u, v) =>
            {
                float poly = Mathf.Abs(Mathf.Sin(u * 70f) * Mathf.Sin(v * 70f));
                float n = FbmPeriodic(u, v, 6, 4, 29) * 0.5f + 0.5f;
                float g = Mathf.Clamp01(0.62f + 0.3f * n - 0.18f * poly);
                return new Color(g, g, g, 1f);
            });
        }

        public static Texture2D BladeTexture()
        {
            return Make(64, 128, (u, v) =>
            {
                float vein = 1f - 0.22f * Mathf.SmoothStep(0.12f, 0f, Mathf.Abs(u - 0.5f));
                float fine = 0.92f + 0.08f * Mathf.Sin(v * 90f + u * 9f);
                float g = vein * fine;
                return new Color(g, g, g, 1f);
            });
        }

        // ------------------------------------------------------------------ item skins

        public static Texture2D PetLabel(Color a, Color b)
        {
            return Make(256, 64, (u, v) =>
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 6f);
                float band = Mathf.SmoothStep(0.34f, 0.36f, v + 0.1f * Mathf.Sin(u * Mathf.PI * 4f));
                Color c = Color.Lerp(a, b, Mathf.Clamp01(band));
                float stripe = Mathf.SmoothStep(0.03f, 0f, Mathf.Abs(v - 0.88f)) + Mathf.SmoothStep(0.03f, 0f, Mathf.Abs(v - 0.12f));
                c = Color.Lerp(c, Color.white, stripe * 0.9f);
                float drop = Mathf.SmoothStep(0.18f, 0.16f, Vector2.Distance(new Vector2(Mathf.Repeat(u * 3f, 1f), v), new Vector2(0.5f, 0.52f)) * 1.1f);
                c = Color.Lerp(c, Color.white, drop * 0.85f);
                c = Color.Lerp(c, c * (0.9f + 0.1f * wave), 0.5f);
                c.a = 1f;
                return c;
            });
        }

        public static Texture2D CanSkin(Color main, Color accent)
        {
            return Make(256, 256, (u, v) =>
            {
                Color c = main;
                float band = Mathf.SmoothStep(0.0f, 0.02f, v - 0.30f) * (1f - Mathf.SmoothStep(0.0f, 0.02f, v - 0.62f));
                c = Color.Lerp(c, accent, band);
                float swirl = Mathf.SmoothStep(0.03f, 0f, Mathf.Abs(v - (0.46f + 0.07f * Mathf.Sin(u * Mathf.PI * 6f))));
                c = Color.Lerp(c, Color.white, swirl * band * 0.9f);
                float top = Mathf.SmoothStep(0.88f, 0.9f, v) + (1f - Mathf.SmoothStep(0.06f, 0.08f, v));
                c = Color.Lerp(c, new Color(0.78f, 0.8f, 0.82f), Mathf.Clamp01(top));
                float scuff = Noise.Fbm(u * 24f, v * 12f, 3);
                c = Color.Lerp(c, c * 0.75f, Mathf.Clamp01((scuff - 0.55f) * 3f) * 0.5f);
                c.a = 1f;
                return c;
            });
        }

        public static Texture2D BeerLabel()
        {
            return Make(128, 128, (u, v) =>
            {
                Color cream = new Color(0.93f, 0.88f, 0.72f);
                Color c = cream;
                float band = Mathf.SmoothStep(0.12f, 0.14f, v) * (1f - Mathf.SmoothStep(0.86f, 0.88f, v));
                c = Color.Lerp(new Color(0.55f, 0.3f, 0.12f), cream, band);
                float stripe = Mathf.SmoothStep(0.025f, 0f, Mathf.Abs(v - 0.2f)) + Mathf.SmoothStep(0.025f, 0f, Mathf.Abs(v - 0.8f));
                c = Color.Lerp(c, new Color(0.7f, 0.15f, 0.12f), stripe);
                float emblem = Mathf.SmoothStep(0.17f, 0.15f, Vector2.Distance(new Vector2(Mathf.Repeat(u * 1f, 1f), v), new Vector2(0.5f, 0.5f)));
                c = Color.Lerp(c, new Color(0.7f, 0.15f, 0.12f), emblem);
                c.a = 1f;
                return c;
            });
        }

        public static Texture2D RopeTexture()
        {
            return Make(64, 64, (u, v) =>
            {
                float s = Mathf.Repeat(u * 3f + v * 2f, 1f);
                float g = Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0.2f, 0.5f, s) * (1f - Mathf.SmoothStep(0.5f, 0.85f, s)));
                return new Color(0.72f * g, 0.62f * g, 0.42f * g, 1f);
            });
        }

        public static Texture2D FoamGrain()
        {
            return Make(256, 256, (u, v) =>
            {
                float n = FbmPeriodic(u, v, 32, 3, 5) * 0.5f + 0.5f;
                float g = Mathf.Lerp(0.86f, 1f, n);
                return new Color(g, g, g * 0.98f, 1f);
            });
        }

        public static Texture2D Grating()
        {
            return Make(256, 256, (u, v) =>
            {
                float fu = Mathf.Repeat(u * 8f, 1f), fv = Mathf.Repeat(v * 8f, 1f);
                float bar = (fu < 0.16f || fv < 0.16f) ? 1f : 0f;
                float g = Mathf.Lerp(0.07f, 0.52f, bar);
                float n = Noise.Fbm(u * 20f, v * 20f, 3);
                g *= Mathf.Lerp(0.75f, 1.1f, n);
                return new Color(g, g * 1.04f, g * 1.08f, 1f);
            });
        }

        public static Texture2D RockTint(int size = 256)
        {
            return Make(size, size, (u, v) =>
            {
                float n = FbmPeriodic(u, v, 5, 4, 41) * 0.5f + 0.5f;
                float g = Mathf.Lerp(0.55f, 1f, n);
                return new Color(g, g * 0.98f, g * 0.94f, 1f);
            });
        }

        public static Texture2D SolidColor(Color c, int size = 4) => Make(size, size, (u, v) => c);

        // ------------------------------------------------------------------ reflection probe substitute

        public static Cubemap UnderwaterCubemap(int size = 64)
        {
            var cube = new Cubemap(size, TextureFormat.RGBAHalf, true);
            Color deep = new Color(0.006f, 0.05f, 0.11f);
            Color mid = new Color(0.03f, 0.22f, 0.30f);
            Color top = new Color(0.45f, 0.85f, 0.95f);
            foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
            {
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        Vector3 d = FaceDir(face, (x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f).normalized;
                        float t = Mathf.Clamp01(d.y * 0.5f + 0.5f);
                        Color c = t < 0.55f ? Color.Lerp(deep, mid, t / 0.55f) : Color.Lerp(mid, top, Mathf.Pow((t - 0.55f) / 0.45f, 1.6f));
                        float sun = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, new Vector3(0.3f, 0.92f, 0.2f).normalized)), 40f);
                        c += new Color(1f, 0.95f, 0.8f) * sun * 3.0f;
                        c.a = 1f;
                        px[y * size + x] = c;
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply(true);
            return cube;
        }

        static Vector3 FaceDir(CubemapFace f, float u, float v)
        {
            switch (f)
            {
                case CubemapFace.PositiveX: return new Vector3(1f, -v, -u);
                case CubemapFace.NegativeX: return new Vector3(-1f, -v, u);
                case CubemapFace.PositiveY: return new Vector3(u, 1f, v);
                case CubemapFace.NegativeY: return new Vector3(u, -1f, -v);
                case CubemapFace.PositiveZ: return new Vector3(u, -v, 1f);
                default: return new Vector3(-u, -v, -1f);
            }
        }
    }
}
#endif
