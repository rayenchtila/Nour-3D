using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Coarse 2D advection-diffusion model of the two contaminants that visibly spread through the dive site:
    /// dissolved toxins (water column) and surface oil. Cells are advected by the <see cref="OceanCurrentField"/>,
    /// diffuse, weather/decay and are fed by <see cref="LeakSource"/>s and decaying litter.
    /// The result is exposed as a texture for shaders / the HUD map and as sampling queries for the ecosystem.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public sealed class PollutionField : MonoBehaviour
    {
        public const int Size = 64;
        public static PollutionField Instance { get; private set; }

        [SerializeField] ExperienceSettings settings;
        [SerializeField, Min(32f)] float domainSize = 192f;
        [SerializeField, Range(0.05f, 1f)] float stepInterval = 0.2f;
        [SerializeField, Min(0.5f)] float toxinMax = 2f;

        readonly float[] tox = new float[Size * Size];
        readonly float[] toxNext = new float[Size * Size];
        readonly float[] oil = new float[Size * Size];
        readonly float[] oilNext = new float[Size * Size];
        readonly Vector2[] toxVel = new Vector2[Size * Size];
        readonly Vector2[] oilVel = new Vector2[Size * Size];
        Color32[] pixels;
        Texture2D texture;
        float stepTimer;
        float velTimer = 999f;
        Vector2 origin;
        float cell;

        static readonly int idTex = Shader.PropertyToID("_MP_FieldTex");
        static readonly int idRect = Shader.PropertyToID("_MP_FieldRect");

        public Texture2D Texture => texture;
        public float DomainSize => domainSize;
        public Vector2 DomainMin => origin;
        public float ToxinMax => toxinMax;
        public float InitialOil { get; private set; }
        public float TotalOil { get; private set; }
        public float MeanToxin { get; private set; }
        public float OilRemaining01 => InitialOil > 0.0001f ? Mathf.Clamp01(TotalOil / InitialOil) : 0f;

        /// <summary>How many times the field texture was uploaded to the GPU (guards against per-step uploads in the prewarm).</summary>
        public int TextureUploads { get; private set; }

        public void Configure(ExperienceSettings s, float domain)
        {
            settings = s;
            domainSize = domain;
            Rebuild();
        }

        void Awake()
        {
            Instance = this;
            Rebuild();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (texture != null) Destroy(texture);
        }

        void Rebuild()
        {
            cell = domainSize / Size;
            Vector2 c = settings != null ? settings.areaCenter : Vector2.zero;
            origin = c - Vector2.one * (domainSize * 0.5f);
            if (texture == null)
            {
                texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true)
                {
                    name = "MP_PollutionField",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                pixels = new Color32[Size * Size];
            }
            PushShaderGlobals();
        }

        void PushShaderGlobals()
        {
            Shader.SetGlobalTexture(idTex, texture);
            Shader.SetGlobalVector(idRect, new Vector4(origin.x, origin.y, domainSize, 1f / domainSize));
        }

        // ------------------------------------------------------------------ queries

        Vector2 ToGrid(Vector3 p) => new Vector2((p.x - origin.x) / cell - 0.5f, (p.z - origin.y) / cell - 0.5f);

        static float Bilinear(float[] f, float gx, float gy)
        {
            gx = Mathf.Clamp(gx, 0f, Size - 1.001f);
            gy = Mathf.Clamp(gy, 0f, Size - 1.001f);
            int x0 = (int)gx, y0 = (int)gy;
            float fx = gx - x0, fy = gy - y0;
            int i = y0 * Size + x0;
            float a = Mathf.Lerp(f[i], f[i + 1], fx);
            float b = Mathf.Lerp(f[i + Size], f[i + Size + 1], fx);
            return Mathf.Lerp(a, b, fy);
        }

        /// <summary>Dissolved toxin concentration (0 .. ToxinMax) at a world position.</summary>
        public float SampleToxin(Vector3 p)
        {
            Vector2 g = ToGrid(p);
            return Bilinear(tox, g.x, g.y);
        }

        /// <summary>Surface oil thickness (0 .. ~1) at a world position.</summary>
        public float SampleOil(Vector3 p)
        {
            Vector2 g = ToGrid(p);
            return Bilinear(oil, g.x, g.y);
        }

        /// <summary>Normalised 0..1 stress value used by ecosystem members.</summary>
        public float Stress01(Vector3 p, float oilWeight = 0.6f)
        {
            float t = SampleToxin(p) / toxinMax;
            float o = SampleOil(p) * oilWeight;
            return Mathf.Clamp01(t + o);
        }

        public Vector3 CellCenterWorld(int ix, int iy) =>
            new Vector3(origin.x + (ix + 0.5f) * cell, 0f, origin.y + (iy + 0.5f) * cell);

        public float ToxinAtCell(int ix, int iy) => tox[iy * Size + ix];
        public float OilAtCell(int ix, int iy) => oil[iy * Size + ix];

        // ------------------------------------------------------------------ sources & sinks

        /// <summary>Adds toxin continuously: <paramref name="ratePerSecond"/> is integrated over the frame.</summary>
        public void AddToxin(Vector3 p, float ratePerSecond, float radius) =>
            Splat(tox, p, ratePerSecond * Time.deltaTime, radius, toxinMax);

        public void AddToxinMass(Vector3 p, float mass, float radius) => Splat(tox, p, mass, radius, toxinMax);

        public void AddOilMass(Vector3 p, float mass, float radius) => Splat(oil, p, mass, radius, 1.2f);

        /// <summary>Removes up to <paramref name="amount"/> oil around a point, proportionally to what is there. Returns removed mass.</summary>
        public float RemoveOil(Vector3 p, float radius, float amount)
        {
            Vector2 g = ToGrid(p);
            float rc = radius / cell;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(g.x - rc)), x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(g.x + rc));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(g.y - rc)), y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(g.y + rc));
            float available = 0f;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - g.x) * (x - g.x) + (y - g.y) * (y - g.y)) / Mathf.Max(0.01f, rc);
                    if (d > 1f) continue;
                    available += oil[y * Size + x] * (1f - d * d);
                }
            if (available < 1e-5f) return 0f;
            float take = Mathf.Min(amount, available);
            float k = take / available;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - g.x) * (x - g.x) + (y - g.y) * (y - g.y)) / Mathf.Max(0.01f, rc);
                    if (d > 1f) continue;
                    int i = y * Size + x;
                    oil[i] = Mathf.Max(0f, oil[i] - oil[i] * (1f - d * d) * k);
                }
            return take;
        }

        /// <summary>Removes toxin around a point (used when a leaking drum is finally sealed and the plume is dispersed).</summary>
        public void ScrubToxin(Vector3 p, float radius, float fraction)
        {
            Vector2 g = ToGrid(p);
            float rc = radius / cell;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(g.x - rc)), x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(g.x + rc));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(g.y - rc)), y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(g.y + rc));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - g.x) * (x - g.x) + (y - g.y) * (y - g.y)) / Mathf.Max(0.01f, rc);
                    if (d > 1f) continue;
                    tox[y * Size + x] *= 1f - fraction * (1f - d);
                }
        }

        void Splat(float[] field, Vector3 p, float mass, float radius, float clampMax)
        {
            if (mass <= 0f) return;
            Vector2 g = ToGrid(p);
            float rc = Mathf.Max(0.6f, radius / cell);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(g.x - rc)), x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(g.x + rc));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(g.y - rc)), y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(g.y + rc));
            float wsum = 0f;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - g.x) * (x - g.x) + (y - g.y) * (y - g.y)) / rc;
                    if (d <= 1f) wsum += 1f - d * d;
                }
            if (wsum < 1e-5f) return;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - g.x) * (x - g.x) + (y - g.y) * (y - g.y)) / rc;
                    if (d > 1f) continue;
                    int i = y * Size + x;
                    field[i] = Mathf.Min(clampMax, field[i] + mass * (1f - d * d) / wsum);
                }
        }

        /// <summary>Seeds an initial oil slick (a soft, slightly irregular blob) with a total mass.</summary>
        public void SeedOil(Vector3 center, float radius, float totalMass)
        {
            Vector2 g = ToGrid(center);
            float rc = radius / cell;
            float sum = 0f;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float dx = x - g.x, dy = y - g.y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / rc;
                    float n = Noise.Fbm(x * 0.17f, y * 0.17f, 3);
                    float v = Mathf.Clamp01(1.15f - d * (0.85f + n * 0.5f));
                    v = v * v * (3f - 2f * v);
                    oil[y * Size + x] += v;
                    sum += v;
                }
            if (sum > 1e-4f)
            {
                float k = totalMass / sum;
                for (int i = 0; i < oil.Length; i++) oil[i] = Mathf.Min(1.2f, oil[i] * k);
            }
            LockInitialOil();
        }

        public void LockInitialOil()
        {
            float s = 0f;
            for (int i = 0; i < oil.Length; i++) s += oil[i];
            InitialOil = s;
            TotalOil = s;
            UpdateTexture();
        }

        /// <summary>Runs the simulation ahead so the dive starts in a site that has already been polluted for a while.</summary>
        public void Prewarm(float realSeconds)
        {
            float dt = stepInterval;
            int n = Mathf.CeilToInt(realSeconds / dt);
            RefreshVelocities();
            velTimer = 0f;
            for (int i = 0; i < n; i++)
            {
                var leaks = LeakSource.All;
                for (int k = 0; k < leaks.Count; k++) leaks[k].EmitFor(dt);
                Step(dt, false); // no GPU upload per step: 240 uploads in one frame overflow the graphics ring buffer
            }
            UpdateTexture();
        }

        public void Clear()
        {
            System.Array.Clear(tox, 0, tox.Length);
            System.Array.Clear(oil, 0, oil.Length);
            InitialOil = TotalOil = MeanToxin = 0f;
            UpdateTexture();
        }

        // ------------------------------------------------------------------ simulation

        void Update()
        {
            stepTimer += Time.deltaTime;
            if (stepTimer < stepInterval) return;
            float dtReal = stepTimer;
            stepTimer = 0f;
            Step(dtReal);
        }

        void RefreshVelocities()
        {
            OceanCurrentField cur = OceanCurrentField.Instance;
            if (cur == null) return;
            float t = Time.time;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector3 c = CellCenterWorld(x, y);
                    Vector3 vm = cur.Sample(new Vector3(c.x, -6f, c.z), t);
                    Vector3 vs = cur.Sample(new Vector3(c.x, -0.15f, c.z), t);
                    toxVel[y * Size + x] = new Vector2(vm.x, vm.z);
                    oilVel[y * Size + x] = new Vector2(vs.x, vs.z);
                }
        }

        public void Step(float dtReal, bool upload = true)
        {
            ExperienceSettings s = settings;
            if (s == null) return;
            velTimer += dtReal;
            if (velTimer > 1.5f)
            {
                velTimer = 0f;
                RefreshVelocities();
            }

            float dtEff = dtReal * s.pollutionTimeScale;
            float dtOil = dtReal * s.oilTimeScale;
            Advect(tox, toxNext, toxVel, dtEff);
            Diffuse(toxNext, tox, s.toxinDiffusion, dtEff);
            Advect(oil, oilNext, oilVel, dtOil);
            Diffuse(oilNext, oil, s.oilDiffusion, dtOil);

            float toxDecay = Mathf.Exp(-s.toxinDecayPerSecond * dtEff);
            float oilDecay = Mathf.Exp(-s.oilWeatheringPerSecond * dtOil);
            float sumOil = 0f, sumTox = 0f;
            for (int i = 0; i < tox.Length; i++)
            {
                tox[i] *= toxDecay;
                oil[i] *= oilDecay;
                if (tox[i] < 1e-4f) tox[i] = 0f;
                if (oil[i] < 1e-4f) oil[i] = 0f;
                sumTox += tox[i];
                sumOil += oil[i];
            }
            TotalOil = sumOil;
            MeanToxin = sumTox / tox.Length;
            if (upload) UpdateTexture();
        }

        void Advect(float[] src, float[] dst, Vector2[] vel, float dt)
        {
            float k = dt / cell;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int i = y * Size + x;
                    dst[i] = Bilinear(src, x - vel[i].x * k, y - vel[i].y * k);
                }
        }

        void Diffuse(float[] src, float[] dst, float diffusion, float dt)
        {
            float kd = diffusion * dt / (cell * cell);
            int substeps = Mathf.Max(1, Mathf.CeilToInt(kd / 0.2f));
            float k = kd / substeps;
            if (substeps == 1)
            {
                DiffuseOnce(src, dst, k);
                return;
            }
            float[] a = src, b = dst;
            // Ping-pong; guarantee the final result lands in dst.
            for (int s = 0; s < substeps; s++)
            {
                DiffuseOnce(a, b, k);
                (a, b) = (b, a);
            }
            if (!ReferenceEquals(a, dst)) System.Array.Copy(a, dst, dst.Length);
        }

        static void DiffuseOnce(float[] src, float[] dst, float k)
        {
            for (int y = 0; y < Size; y++)
            {
                int ym = y > 0 ? y - 1 : y, yp = y < Size - 1 ? y + 1 : y;
                for (int x = 0; x < Size; x++)
                {
                    int xm = x > 0 ? x - 1 : x, xp = x < Size - 1 ? x + 1 : x;
                    float c = src[y * Size + x];
                    float lap = src[y * Size + xm] + src[y * Size + xp] + src[ym * Size + x] + src[yp * Size + x] - 4f * c;
                    dst[y * Size + x] = c + k * lap;
                }
            }
        }

        void UpdateTexture()
        {
            if (texture == null) return;
            TextureUploads++;
            float invTox = 1f / toxinMax;
            for (int i = 0; i < pixels.Length; i++)
            {
                byte r = (byte)(Mathf.Clamp01(tox[i] * invTox) * 255f);
                byte g = (byte)(Mathf.Clamp01(oil[i]) * 255f);
                pixels[i] = new Color32(r, g, 0, 255);
            }
            texture.SetPixelData(pixels, 0);
            texture.Apply(false);
        }
    }
}
