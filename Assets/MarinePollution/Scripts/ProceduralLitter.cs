#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>Procedural meshes for litter that has no suitable CC0 model (all dimensions in metres, pivot at the centre).</summary>
    public static class ProceduralLitter
    {
        static Vector2 P(float r, float y) => new Vector2(r, y);

        /// <summary>500 ml PET bottle. Submeshes: 0 body (translucent), 1 cap, 2 label.</summary>
        public static MeshBuilder PetBottle()
        {
            var b = new MeshBuilder();
            var body = new List<Vector2>
            {
                P(0.000f, 0.000f), P(0.019f, 0.000f), P(0.027f, 0.004f), P(0.0325f, 0.012f), P(0.0335f, 0.026f),
                P(0.0335f, 0.040f), P(0.0310f, 0.047f), P(0.0335f, 0.054f), P(0.0335f, 0.130f), P(0.0328f, 0.142f),
                P(0.0300f, 0.154f), P(0.0245f, 0.168f), P(0.0180f, 0.178f), P(0.0150f, 0.185f), P(0.0147f, 0.199f),
            };
            b.Submesh(0);
            b.Lathe(body, 30, 40f, (a, y) => y < 0.026f ? 1f - 0.2f * (1f - y / 0.026f) * (0.5f - 0.5f * Mathf.Cos(5f * a)) : 1f);
            var cap = new List<Vector2> { P(0.0149f, 0.1985f), P(0.0162f, 0.1990f), P(0.0162f, 0.2130f), P(0.0152f, 0.2152f), P(0f, 0.2152f) };
            b.Submesh(1);
            b.Lathe(cap, 24, 40f, (a, y) => 1f + 0.035f * Mathf.Sign(Mathf.Cos(24f * a)));
            var label = new List<Vector2> { P(0.0338f, 0.060f), P(0.0338f, 0.126f) };
            b.Submesh(2);
            b.Lathe(label, 30, 40f);
            b.Transform(Matrix4x4.Translate(new Vector3(0f, -0.1076f, 0f)));
            return b;
        }

        /// <summary>330 ml aluminium drinks can with ring-pull tab.</summary>
        public static MeshBuilder AluCan()
        {
            var b = new MeshBuilder();
            var prof = new List<Vector2>
            {
                P(0.000f, 0.0038f), P(0.018f, 0.0038f), P(0.0235f, 0.0006f), P(0.0290f, 0.0000f), P(0.0312f, 0.0035f), P(0.0330f, 0.0100f),
                P(0.0330f, 0.1080f), P(0.0314f, 0.1130f), P(0.0282f, 0.1170f), P(0.0268f, 0.1190f), P(0.0286f, 0.1202f),
                P(0.0286f, 0.1222f), P(0.0270f, 0.1222f), P(0.0262f, 0.1196f), P(0.0200f, 0.1190f), P(0.0000f, 0.1190f),
            };
            b.Lathe(prof, 32, 38f);
            // pull tab
            var tab = new MeshBuilder();
            tab.Box(new Vector3(0f, 0.1205f, 0.002f), new Vector3(0.016f, 0.0012f, 0.026f));
            b.Append(tab, Matrix4x4.identity);
            b.Transform(Matrix4x4.Translate(new Vector3(0f, -0.0611f, 0f)));
            return b;
        }

        /// <summary>330 ml glass bottle. Submeshes: 0 glass, 1 label.</summary>
        public static MeshBuilder GlassBottle()
        {
            var b = new MeshBuilder();
            var glass = new List<Vector2>
            {
                P(0.000f, 0.000f), P(0.026f, 0.000f), P(0.0305f, 0.004f), P(0.0325f, 0.012f), P(0.0325f, 0.105f), P(0.0315f, 0.125f),
                P(0.0270f, 0.150f), P(0.0205f, 0.172f), P(0.0148f, 0.190f), P(0.0125f, 0.200f), P(0.0120f, 0.212f), P(0.0135f, 0.2155f),
                P(0.0156f, 0.2185f), P(0.0156f, 0.2230f), P(0.0128f, 0.2240f), P(0.0000f, 0.2240f),
            };
            b.Submesh(0);
            b.Lathe(glass, 30, 35f);
            var label = new List<Vector2> { P(0.0328f, 0.030f), P(0.0328f, 0.098f) };
            b.Submesh(1);
            b.Lathe(label, 30, 40f);
            b.Transform(Matrix4x4.Translate(new Vector3(0f, -0.112f, 0f)));
            return b;
        }

        /// <summary>Disposable cup (open top). Outside, rim and inside are one continuous profile.</summary>
        public static MeshBuilder Cup()
        {
            var b = new MeshBuilder();
            var prof = new List<Vector2>
            {
                P(0.000f, 0.000f), P(0.0255f, 0.000f), P(0.0275f, 0.003f), P(0.0385f, 0.092f), P(0.0400f, 0.0965f), P(0.0400f, 0.1000f),
                P(0.0385f, 0.1000f), P(0.0382f, 0.0955f), P(0.0262f, 0.0070f), P(0.0000f, 0.0070f),
            };
            b.Lathe(prof, 30, 40f);
            b.Transform(Matrix4x4.Translate(new Vector3(0f, -0.05f, 0f)));
            return b;
        }

        /// <summary>Plastic bucket with a swing handle.</summary>
        public static MeshBuilder Bucket()
        {
            var b = new MeshBuilder();
            var prof = new List<Vector2>
            {
                P(0.000f, 0.000f), P(0.100f, 0.000f), P(0.108f, 0.012f), P(0.150f, 0.250f), P(0.158f, 0.262f), P(0.158f, 0.272f),
                P(0.150f, 0.272f), P(0.147f, 0.258f), P(0.103f, 0.022f), P(0.000f, 0.020f),
            };
            b.Lathe(prof, 36, 40f);
            var handle = new List<Vector3>();
            for (int i = 0; i <= 14; i++)
            {
                float a = Mathf.PI * i / 14f;
                handle.Add(new Vector3(Mathf.Cos(a) * 0.15f, 0.262f + Mathf.Sin(a) * 0.12f, 0f));
            }
            b.Tube(handle, _ => 0.007f, 8, true, true);
            b.Transform(Matrix4x4.Translate(new Vector3(0f, -0.14f, 0f)));
            return b;
        }

        /// <summary>Plastic shopping bag (<paramref name="pillow"/> = snack-packet shape without handles).</summary>
        public static MeshBuilder Bag(float height, float width, float depth, int seed, bool pillow = false)
        {
            var b = new MeshBuilder();
            int nu = 44, nv = 26;
            int first = b.VertexCount;
            for (int j = 0; j <= nv; j++)
            {
                float v = j / (float)nv;
                float wv, dv;
                if (pillow)
                {
                    float crimp = Mathf.SmoothStep(0f, 0.12f, Mathf.Min(v, 1f - v));
                    wv = width * 0.5f * Mathf.Lerp(0.97f, 1f, crimp);
                    dv = depth * 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(v)), 0.6f) * crimp;
                }
                else
                {
                    float wp = v < 0.8f ? Mathf.Lerp(0.88f, 1f, Mathf.SmoothStep(0f, 0.3f, v)) : Mathf.Lerp(1f, 0.58f, Mathf.SmoothStep(0.8f, 1f, v));
                    wv = width * 0.5f * wp;
                    float bulge = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(v / 0.96f)), 0.7f) * Mathf.Lerp(0.3f, 1f, Mathf.SmoothStep(0f, 0.55f, v));
                    dv = depth * 0.5f * Mathf.Max(0.04f, bulge);
                }
                for (int i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu;
                    float a = u * Mathf.PI * 2f;
                    var pos = new Vector3(wv * Mathf.Cos(a), v * height - height * 0.5f, dv * Mathf.Sin(a));
                    b.Add(pos, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), new Vector2(u, v));
                }
            }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = first + j * (nu + 1) + i, bb = a + nu + 1, c = bb + 1, d = a + 1;
                    b.Tri(a, bb, c);
                    b.Tri(a, c, d);
                }
            // crumple + creases
            for (int i = 0; i < b.V.Count; i++)
            {
                Vector3 p = b.V[i];
                float n = Noise.Fbm(p.x * 14f + seed * 3.1f, p.y * 14f + p.z * 9f + seed * 1.7f, 3) - 0.5f;
                float crease = (Noise.Ridged(p.x * 9f + seed, p.y * 9f, 2) - 0.4f) * 0.5f;
                b.V[i] = p + b.N[i] * (n * 0.03f * Mathf.Sqrt(width / 0.3f) + crease * 0.012f);
            }
            if (!pillow)
            {
                float topY = height * 0.5f;
                float dTop = depth * 0.5f * 0.34f;
                float wTop = width * 0.5f * 0.55f;
                foreach (float zSign in new[] { 1f, -1f })
                {
                    var path = new List<Vector3>();
                    for (int i = 0; i <= 16; i++)
                    {
                        float t = i / 16f;
                        float x = Mathf.Lerp(-wTop * 0.85f, wTop * 0.85f, t);
                        float y = topY - 0.01f + Mathf.Sin(t * Mathf.PI) * height * 0.28f;
                        path.Add(new Vector3(x, y, zSign * dTop * (1f - 0.35f * Mathf.Sin(t * Mathf.PI))));
                    }
                    b.Tube(path, t => 0.0065f * (0.7f + 0.3f * Mathf.Sin(t * Mathf.PI)), 6, false, false);
                }
            }
            b.RecalcNormalsSimple();
            return b;
        }

        /// <summary>Six-pack ring carrier: six loops joined by thin bridges.</summary>
        public static MeshBuilder SixPackRing()
        {
            var b = new MeshBuilder();
            const float spacing = 0.056f;
            const float ringR = 0.0245f;
            for (int ix = 0; ix < 3; ix++)
                for (int iz = 0; iz < 2; iz++)
                {
                    Vector3 c = new Vector3((ix - 1) * spacing, 0f, (iz - 0.5f) * spacing);
                    var path = new List<Vector3>();
                    for (int i = 0; i <= 24; i++)
                    {
                        float a = i / 24f * Mathf.PI * 2f;
                        path.Add(c + new Vector3(Mathf.Cos(a) * ringR, 0f, Mathf.Sin(a) * ringR));
                    }
                    b.Tube(path, _ => 0.0027f, 6, false, false);
                }
            for (int ix = 0; ix < 3; ix++)
            {
                Vector3 a = new Vector3((ix - 1) * spacing, 0f, -0.5f * spacing + ringR);
                Vector3 c = new Vector3((ix - 1) * spacing, 0f, 0.5f * spacing - ringR);
                b.Tube(new[] { a, (a + c) * 0.5f, c }, _ => 0.0024f, 5, true, true);
            }
            for (int iz = 0; iz < 2; iz++)
                for (int ix = 0; ix < 2; ix++)
                {
                    float z = (iz - 0.5f) * spacing;
                    Vector3 a = new Vector3((ix - 1) * spacing + ringR, 0f, z);
                    Vector3 c = new Vector3((ix) * spacing - ringR, 0f, z);
                    b.Tube(new[] { a, (a + c) * 0.5f, c }, _ => 0.0024f, 5, true, true);
                }
            return b;
        }

        /// <summary>Lumpy polystyrene foam block.</summary>
        public static MeshBuilder FoamChunk(int seed)
        {
            var b = new MeshBuilder();
            // rounded box via subdivided cube projected onto a super-ellipsoid
            int res = 14;
            Vector3 half = new Vector3(0.09f, 0.05f, 0.07f);
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 n in normals)
            {
                Vector3 u = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 w = Vector3.Cross(n, u).normalized;
                int first = b.VertexCount;
                for (int j = 0; j <= res; j++)
                    for (int i = 0; i <= res; i++)
                    {
                        Vector3 c = n + u * (i / (float)res * 2f - 1f) + w * (j / (float)res * 2f - 1f);
                        Vector3 s = c.normalized;
                        // blend cube <-> sphere for rounded corners
                        Vector3 cube = new Vector3(Mathf.Clamp(c.x, -1f, 1f), Mathf.Clamp(c.y, -1f, 1f), Mathf.Clamp(c.z, -1f, 1f));
                        Vector3 p = Vector3.Lerp(cube, s * 1.12f, 0.35f);
                        b.Add(Vector3.Scale(p, half), p.normalized, new Vector2(i / (float)res, j / (float)res));
                    }
                for (int j = 0; j < res; j++)
                    for (int i = 0; i < res; i++)
                    {
                        int a = first + j * (res + 1) + i, bb = a + 1, cc = a + res + 2, d = a + res + 1;
                        Vector3 fn = Vector3.Cross(b.V[bb] - b.V[a], b.V[cc] - b.V[a]);
                        if (Vector3.Dot(fn, n) > 0f) { b.Tri(a, bb, cc); b.Tri(a, cc, d); }
                        else { b.Tri(a, cc, bb); b.Tri(a, d, cc); }
                    }
            }
            for (int i = 0; i < b.V.Count; i++)
            {
                Vector3 p = b.V[i];
                float n = Noise.Fbm(p.x * 40f + seed, p.y * 40f + p.z * 31f, 4) - 0.5f;
                b.V[i] = p + b.N[i] * n * 0.014f;
            }
            b.RecalcNormalsSimple();
            return b;
        }

        /// <summary>A loose coil of rope / fishing line.</summary>
        public static MeshBuilder RopeCoil(int seed, float radius = 0.011f, int turns = 4)
        {
            var b = new MeshBuilder();
            var path = new List<Vector3>();
            int n = 90;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float a = t * turns * Mathf.PI * 2f;
                float r = Mathf.Lerp(0.05f, 0.11f, t) + (Noise.Perlin(t * 6f + seed, 3.3f) - 0.5f) * 0.03f;
                float y = (Noise.Perlin(t * 9f, seed * 0.7f) - 0.5f) * 0.035f + t * 0.02f;
                path.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
            }
            // loose tail
            for (int i = 1; i <= 8; i++)
            {
                Vector3 last = path[path.Count - 1];
                path.Add(last + new Vector3(0.025f * i, -0.002f * i + (Noise.Perlin(i * 0.8f, seed) - 0.5f) * 0.02f, (Noise.Perlin(seed, i * 0.9f) - 0.5f) * 0.03f));
            }
            b.Tube(path, t => radius, 7, true, true, 6f);
            return b;
        }

        /// <summary>Rectangular net lattice draped by a surface function. Used for net remnants and the big ghost net.</summary>
        public static MeshBuilder NetSheet(int nx, int nz, float cell, Func<float, float, Vector3> surface, float strandRadius, int seed, float jitter = 0.06f)
        {
            var b = new MeshBuilder();
            var knots = new Vector3[nx + 1, nz + 1];
            for (int z = 0; z <= nz; z++)
                for (int x = 0; x <= nx; x++)
                {
                    float jx = (Noise.Hash01(x * 31 + z * 17 + seed) - 0.5f) * cell * jitter * 2f;
                    float jz = (Noise.Hash01(x * 13 + z * 29 + seed * 3) - 0.5f) * cell * jitter * 2f;
                    knots[x, z] = surface(x * cell + jx, z * cell + jz);
                }
            for (int z = 0; z <= nz; z++)
                for (int x = 0; x <= nx; x++)
                {
                    if (x < nx) Strand(b, knots[x, z], knots[x + 1, z], strandRadius, seed + x * 7 + z);
                    if (z < nz) Strand(b, knots[x, z], knots[x, z + 1], strandRadius, seed + x * 5 + z * 3);
                }
            return b;
        }

        static void Strand(MeshBuilder b, Vector3 a, Vector3 c, float r, int s)
        {
            Vector3 mid = (a + c) * 0.5f;
            mid += Vector3.down * ((a - c).magnitude * 0.06f) + new Vector3(Noise.Hash01(s) - 0.5f, Noise.Hash01(s + 11) - 0.5f, Noise.Hash01(s + 23) - 0.5f) * r * 3f;
            b.Tube(new[] { a, mid, c }, _ => r, 4, false, false, 2f);
        }

        /// <summary>A small scrunched net remnant lying on the seabed.</summary>
        public static MeshBuilder NetRemnant(int seed)
        {
            return NetSheet(9, 6, 0.07f, (x, z) =>
            {
                float cx = x - 0.315f, cz = z - 0.21f;
                float h = 0.05f * Mathf.Sin(cx * 17f + seed) * Mathf.Cos(cz * 13f + seed * 0.5f) + 0.03f * Noise.Perlin(x * 8f + seed, z * 8f);
                return new Vector3(cx, h, cz);
            }, 0.0035f, seed, 0.25f);
        }

        /// <summary>A small cluster of cigarette butts.</summary>
        public static MeshBuilder CigaretteButts(int seed)
        {
            var b = new MeshBuilder();
            for (int i = 0; i < 9; i++)
            {
                float a = Noise.Hash01(seed + i) * Mathf.PI * 2f;
                float d = Noise.Hash01(seed + i * 5) * 0.045f;
                var one = new MeshBuilder();
                var prof = new List<Vector2> { P(0f, 0f), P(0.0042f, 0f), P(0.0042f, 0.018f), P(0.0042f, 0.0300f), P(0f, 0.0300f) };
                one.Lathe(prof, 8, 40f);
                one.SetColorRange(0, one.VertexCount, Color.white);
                Matrix4x4 m = Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * d, 0.004f, Mathf.Sin(a) * d), Quaternion.Euler(90f, Noise.Hash01(seed + i * 9) * 360f, 0f), Vector3.one);
                b.Append(one, m);
            }
            return b;
        }
    }
}
#endif
