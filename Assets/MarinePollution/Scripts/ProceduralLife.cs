#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>Procedural meshes for creatures, flora, rocks and water/light geometry.</summary>
    public static class ProceduralLife
    {
        static Vector2 P(float r, float y) => new Vector2(r, y);

        // ------------------------------------------------------------------ fish

        /// <summary>Reef / bait fish of unit length along +Z (head at +Z), compressed laterally, with fins.</summary>
        public static MeshBuilder SmallFish(float heightRatio, float widthRatio, float tailSpread = 0.17f, float dorsal = 0.14f)
        {
            var b = new MeshBuilder();
            var prof = new List<Vector2>();
            const int n = 16;
            prof.Add(P(0f, -0.38f));
            for (int i = 1; i <= n; i++)
            {
                float s = i / (float)n;
                float body = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(s, 0.78f)), 0.82f);
                float r = Mathf.Max(0.012f, heightRatio * 0.5f * body);
                if (i == n) r = 0f;
                prof.Add(P(r, Mathf.Lerp(-0.38f, 0.5f, s)));
            }
            var body0 = new MeshBuilder();
            body0.Lathe(prof, 18, 70f, null, 0f, 1f, false, 0.92f);
            // fix v so the tail/fin region maps to the first rows of the skin
            for (int i = 0; i < body0.UV.Count; i++) body0.UV[i] = new Vector2(body0.UV[i].x, 0.06f + body0.UV[i].y * 0.94f / 0.92f);
            float sx = widthRatio / heightRatio;
            Matrix4x4 m = Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f)) * Matrix4x4.Scale(new Vector3(sx, 1f, 1f));
            b.Append(body0, m);

            float topY = heightRatio * 0.5f * 0.92f;
            // dorsal fin
            Fin(b, new[] { new Vector3(0, topY * 0.92f, -0.05f), new Vector3(0, topY * 0.98f, 0.30f), new Vector3(0, topY + dorsal, 0.12f), new Vector3(0, topY + dorsal * 0.8f, -0.12f) });
            // anal fin
            Fin(b, new[] { new Vector3(0, -topY * 0.9f, -0.12f), new Vector3(0, -topY * 0.9f, 0.08f), new Vector3(0, -topY - dorsal * 0.55f, -0.02f), new Vector3(0, -topY - dorsal * 0.4f, -0.2f) });
            // forked tail
            Fin(b, new[] { new Vector3(0, 0.015f, -0.33f), new Vector3(0, tailSpread, -0.5f), new Vector3(0, 0.0f, -0.435f), new Vector3(0, -tailSpread, -0.5f), new Vector3(0, -0.015f, -0.33f) });
            // pectoral fins
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * widthRatio * 0.5f;
                Fin(b, new[] { new Vector3(x, -0.02f, 0.2f), new Vector3(x + side * 0.05f, -0.07f, 0.12f), new Vector3(x + side * 0.02f, -0.075f, 0.21f) });
            }
            return b;
        }

        static void Fin(MeshBuilder b, Vector3[] poly)
        {
            // triangle fan, UVs pinned to the "fin" row of the skin texture
            Vector3 c = Vector3.zero;
            foreach (Vector3 p in poly) c += p;
            c /= poly.Length;
            int ci = b.Add(c, Vector3.right, new Vector2(0.5f, 0.02f));
            int first = b.VertexCount;
            foreach (Vector3 p in poly) b.Add(p, Vector3.right, new Vector2(0.5f, 0.02f));
            for (int i = 0; i < poly.Length - 1; i++) b.Tri(ci, first + i, first + i + 1);
            b.Tri(ci, first + poly.Length - 1, first);
        }

        /// <summary>Loads the converted Barramundi scan (glTF right-handed → Unity), normalised to unit length with the head at +Z.</summary>
        public static MeshBuilder BarramundiFromBytes(string assetPath)
        {
            byte[] data = File.ReadAllBytes(AssetUtil.AbsolutePath(assetPath));
            using (var ms = new MemoryStream(data))
            using (var br = new BinaryReader(ms))
            {
                string magic = new string(br.ReadChars(4));
                if (magic != "MPMH") throw new InvalidDataException("Bad mesh file " + assetPath);
                int n = (int)br.ReadUInt32();
                int idx = (int)br.ReadUInt32();
                var pos = new Vector3[n]; var nor = new Vector3[n]; var tan = new Vector4[n]; var uv = new Vector2[n];
                for (int i = 0; i < n; i++) pos[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                for (int i = 0; i < n; i++) nor[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                for (int i = 0; i < n; i++) tan[i] = new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                for (int i = 0; i < n; i++) uv[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
                var tris = new int[idx];
                for (int i = 0; i < idx; i++) tris[i] = (int)br.ReadUInt32();

                // glTF (right handed, +Z front after the node's 180° Y rotation) -> Unity: rotate 180° about Y, mirror X.
                Vector3 Conv(Vector3 v) => new Vector3(v.x, v.y, -v.z); // (x,y,z) --Ry180--> (-x,y,-z) --mirrorX--> (x,y,-z)
                Bounds bb = new Bounds(Conv(pos[0]), Vector3.zero);
                for (int i = 0; i < n; i++) bb.Encapsulate(Conv(pos[i]));
                float scale = 1f / bb.size.z;
                Vector3 center = new Vector3(bb.center.x, bb.min.y, bb.center.z);
                var b = new MeshBuilder();
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = (Conv(pos[i]) - center) * scale;
                    b.Add(p, Conv(nor[i]).normalized, new Vector2(uv[i].x, 1f - uv[i].y));
                }
                // mirroring flips winding
                for (int i = 0; i + 2 < idx; i += 3) b.Tri(tris[i], tris[i + 2], tris[i + 1]);
                return b;
            }
        }

        // ------------------------------------------------------------------ jellyfish

        public static MeshBuilder Jellyfish(int seed)
        {
            var b = new MeshBuilder();
            var prof = new List<Vector2>();
            const int n = 14;
            for (int k = 0; k <= n; k++) { float a = k / (float)n * Mathf.PI * 0.5f; prof.Add(P(0.5f * Mathf.Cos(a), 0.36f * Mathf.Sin(a))); }
            for (int k = n; k >= 0; k--) { float a = k / (float)n * Mathf.PI * 0.5f; prof.Add(P(0.455f * Mathf.Cos(a), 0.325f * Mathf.Sin(a) - 0.012f)); }
            prof.Add(P(0.485f, -0.02f));
            b.Lathe(prof, 40, 70f, (a, y) => 1f + 0.045f * Mathf.Cos(8f * a) * Mathf.Clamp01(1f - y / 0.2f));
            // fine tentacles
            for (int i = 0; i < 22; i++)
            {
                float a = i / 22f * Mathf.PI * 2f + Noise.Hash01(seed + i) * 0.2f;
                var path = new List<Vector3>();
                float len = 0.9f + Noise.Hash01(seed + i * 3) * 0.7f;
                for (int s = 0; s <= 10; s++)
                {
                    float t = s / 10f;
                    path.Add(new Vector3(Mathf.Cos(a) * 0.46f * (1f - 0.15f * t) + Mathf.Sin(t * 5f + i) * 0.03f * t,
                        -0.02f - t * len, Mathf.Sin(a) * 0.46f * (1f - 0.15f * t) + Mathf.Cos(t * 4f + i) * 0.03f * t));
                }
                b.Tube(path, t => 0.006f * (1f - 0.7f * t) + 0.0015f, 4, false, true, 2f);
            }
            // oral arms
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + 0.4f;
                var path = new List<Vector3>();
                for (int s = 0; s <= 8; s++)
                {
                    float t = s / 8f;
                    path.Add(new Vector3(Mathf.Cos(a) * 0.12f + Mathf.Sin(t * 6f + i) * 0.05f * t, -0.03f - t * 0.6f, Mathf.Sin(a) * 0.12f + Mathf.Cos(t * 5f) * 0.05f * t));
                }
                b.Tube(path, t => Mathf.Lerp(0.032f, 0.01f, t), 6, false, true, 2f);
            }
            return b;
        }

        // ------------------------------------------------------------------ sea turtle

        public static MeshBuilder TurtleShell()
        {
            var b = new MeshBuilder();
            b.Sphere(new Vector3(0f, 0.08f, 0f), new Vector3(0.36f, 0.15f, 0.46f), 16, 36);
            // flatten the underside and add a pronounced rim
            for (int i = 0; i < b.V.Count; i++)
            {
                Vector3 p = b.V[i];
                if (p.y < 0.06f) p.y = Mathf.Lerp(p.y, 0.05f, 0.85f);
                // tapered rear
                float z01 = Mathf.InverseLerp(-0.46f, 0.46f, p.z);
                p.x *= Mathf.Lerp(0.78f, 1f, Mathf.SmoothStep(0f, 0.6f, z01));
                b.V[i] = p;
            }
            // central ridge
            for (int i = 0; i < b.V.Count; i++)
            {
                Vector3 p = b.V[i];
                if (p.y > 0.1f) p.y += 0.012f * Mathf.Exp(-p.x * p.x * 120f);
                b.V[i] = p;
            }
            b.RecalcNormalsSimple();
            return b;
        }

        public static MeshBuilder TurtleBody()
        {
            var b = new MeshBuilder();
            b.Sphere(new Vector3(0f, 0.045f, 0.08f), new Vector3(0.22f, 0.07f, 0.34f), 10, 24);   // chest
            b.Sphere(new Vector3(0f, 0.05f, -0.46f), new Vector3(0.028f, 0.024f, 0.09f), 8, 12);  // tail
            b.RecalcNormalsSimple();
            return b;
        }

        /// <summary>Neck, head and beak; pivot at the base of the neck.</summary>
        public static MeshBuilder TurtleHead()
        {
            var b = new MeshBuilder();
            b.Sphere(new Vector3(0f, 0f, 0.05f), new Vector3(0.07f, 0.065f, 0.12f), 10, 16);          // neck
            b.Sphere(new Vector3(0f, 0.008f, 0.17f), new Vector3(0.075f, 0.065f, 0.095f), 12, 20);    // head
            b.Sphere(new Vector3(0f, -0.018f, 0.25f), new Vector3(0.04f, 0.028f, 0.05f), 8, 14);      // beak
            b.RecalcNormalsSimple();
            return b;
        }

        /// <summary>Flipper extending along +X (or -X when <paramref name="left"/>), pivot at the shoulder.</summary>
        public static MeshBuilder Flipper(float length, float chord, bool left)
        {
            var b = new MeshBuilder();
            float sign = left ? -1f : 1f;
            b.Sphere(new Vector3(sign * length * 0.5f, 0f, 0f), new Vector3(length * 0.5f, 0.014f, chord * 0.5f), 8, 20);
            for (int i = 0; i < b.V.Count; i++)
            {
                Vector3 p = b.V[i];
                float t = Mathf.Abs(p.x) / length;
                p.y -= 0.06f * t * t * length / 0.3f;
                p.z -= 0.35f * t * length * 0.5f;
                float taper = Mathf.Lerp(1f, 0.55f, t);
                p.z = Mathf.Lerp(0f, p.z, 1f) * 1f; // keep sweep
                b.V[i] = new Vector3(p.x, p.y, p.z * taper);
            }
            b.RecalcNormalsSimple();
            return b;
        }

        // ------------------------------------------------------------------ rocks

        public static MeshBuilder Rock(int seed, float flatten = 0.62f, int res = 28, float roughness = 1f)
        {
            var b = new MeshBuilder();
            b.Sphere(Vector3.zero, Vector3.one * 0.5f, res / 2, res);
            for (int i = 0; i < b.V.Count; i++)
            {
                Vector3 d = b.V[i].normalized;
                float big = Noise.Fbm(d.x * 1.9f + seed * 3.3f, d.y * 1.9f + d.z * 1.1f + seed * 1.9f, 3);
                float med = Noise.Ridged(d.x * 4.7f + seed, d.z * 4.7f + d.y * 3.1f + seed * 2f, 3);
                float r = 0.5f * (0.70f + 0.50f * big + 0.17f * med * roughness);
                Vector3 p = d * r;
                if (p.y < 0f) p.y *= 0.45f;
                p.y *= flatten;
                b.V[i] = p;
            }
            b.RecalcNormalsSimple();
            // box-projected UVs
            for (int i = 0; i < b.V.Count; i++)
            {
                Vector3 p = b.V[i], n = b.N[i];
                Vector3 an = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                Vector2 uv = an.y >= an.x && an.y >= an.z ? new Vector2(p.x, p.z) : an.x >= an.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                b.UV[i] = uv * 1.6f;
            }
            return b;
        }

        // ------------------------------------------------------------------ coral

        static void ColorByHeight(MeshBuilder b, int from, Color baseTint, Color tipTint)
        {
            float maxY = 0.0001f;
            for (int i = from; i < b.V.Count; i++) maxY = Mathf.Max(maxY, b.V[i].y);
            for (int i = from; i < b.V.Count; i++)
            {
                float t = Mathf.Clamp01(b.V[i].y / maxY);
                Color c = Color.Lerp(baseTint, tipTint, t);
                c.a = t;
                b.C[i] = c;
            }
        }

        public static MeshBuilder BranchingCoral(int seed)
        {
            var b = new MeshBuilder();
            var rng = new System.Random(seed);
            float F(float lo, float hi) => (float)(lo + rng.NextDouble() * (hi - lo));
            void Branch(Vector3 pos, Vector3 dir, float len, float rad, int depth)
            {
                Vector3 bend = new Vector3(F(-1f, 1f), 0.1f, F(-1f, 1f)) * len * 0.22f;
                Vector3 p1 = pos + dir * len * 0.5f + bend * 0.5f;
                Vector3 p2 = pos + dir * len + bend;
                b.Tube(new[] { pos, p1, p2 }, t => Mathf.Lerp(rad, rad * 0.66f, t), 7, false, depth == 0, 3f);
                if (depth == 0) return;
                int kids = depth == 3 ? 4 : (rng.Next(0, 3) == 0 ? 3 : 2);
                for (int k = 0; k < kids; k++)
                {
                    Vector3 nd = (dir + new Vector3(F(-0.75f, 0.75f), F(0.1f, 0.5f), F(-0.75f, 0.75f))).normalized;
                    Branch(p2, nd, len * 0.74f, rad * 0.66f, depth - 1);
                }
            }
            int stems = 3;
            for (int s = 0; s < stems; s++)
            {
                float a = s / (float)stems * Mathf.PI * 2f + F(0f, 1f);
                Vector3 dir = (new Vector3(Mathf.Cos(a) * 0.35f, 1f, Mathf.Sin(a) * 0.35f)).normalized;
                Branch(new Vector3(Mathf.Cos(a) * 0.05f, 0f, Mathf.Sin(a) * 0.05f), dir, F(0.26f, 0.34f), 0.05f, 3);
            }
            // base mound
            b.Sphere(new Vector3(0f, 0f, 0f), new Vector3(0.13f, 0.05f, 0.13f), 6, 12);
            ColorByHeight(b, 0, new Color(0.8f, 0.8f, 0.8f), Color.white);
            return b;
        }

        public static MeshBuilder BrainCoral(int seed)
        {
            var b = new MeshBuilder();
            b.Sphere(new Vector3(0f, 0f, 0f), new Vector3(0.5f, 0.34f, 0.5f), 22, 32);
            for (int i = 0; i < b.V.Count; i++)
            {
                Vector3 p = b.V[i];
                if (p.y < -0.02f) p.y = -0.02f + (p.y + 0.02f) * 0.1f;
                float g = Noise.Fbm(p.x * 5f + seed, p.z * 5f + p.y * 3f, 3);
                float groove = Mathf.Abs(Mathf.Sin(g * 24f));
                groove = Mathf.Pow(groove, 0.35f);
                b.V[i] = p + b.N[i] * (groove - 0.5f) * 0.045f;
            }
            b.RecalcNormalsSimple();
            for (int i = 0; i < b.V.Count; i++) b.C[i] = new Color(1f, 1f, 1f, 0f);
            return b;
        }

        public static MeshBuilder TableCoral(int seed)
        {
            var b = new MeshBuilder();
            var stem = new List<Vector2> { P(0.16f, 0f), P(0.07f, 0.12f), P(0.05f, 0.30f) };
            b.Lathe(stem, 14, 60f);
            // layered wavy plates
            for (int layer = 0; layer < 3; layer++)
            {
                float y = 0.30f + layer * 0.07f;
                float r = Mathf.Lerp(0.62f, 0.38f, layer / 2f);
                var plate = new List<Vector2> { P(0f, y + 0.012f), P(r * 0.55f, y + 0.02f), P(r, y + 0.012f), P(r * 1.02f, y), P(r * 0.98f, y - 0.018f), P(r * 0.5f, y - 0.025f), P(0.05f, y - 0.02f) };
                b.Lathe(plate, 36, 60f, (a, yy) => 1f + 0.12f * Mathf.Sin(a * 5f + layer * 2f + seed) * Mathf.Clamp01((yy - (y - 0.02f)) * 60f + 0.2f) + 0.05f * Mathf.Sin(a * 11f + seed));
            }
            ColorByHeight(b, 0, new Color(0.85f, 0.85f, 0.9f), Color.white);
            return b;
        }

        // ------------------------------------------------------------------ vegetation

        /// <summary>A tuft of seagrass blades; vertex alpha is the height weight used by the sway animation.</summary>
        public static MeshBuilder SeagrassPatch(int seed, int blades = 36, float radius = 0.4f)
        {
            var b = new MeshBuilder();
            var rng = new System.Random(seed);
            float F(float lo, float hi) => (float)(lo + rng.NextDouble() * (hi - lo));
            for (int i = 0; i < blades; i++)
            {
                float a = F(0f, Mathf.PI * 2f), d = Mathf.Sqrt(F(0f, 1f)) * radius;
                Vector3 root = new Vector3(Mathf.Cos(a) * d, -0.02f, Mathf.Sin(a) * d);
                float h = F(0.35f, 0.85f), w = F(0.016f, 0.03f);
                float leanA = F(0f, Mathf.PI * 2f), lean = F(0.05f, 0.35f);
                float ca = Mathf.Cos(leanA), sa = Mathf.Sin(leanA);
                Vector3 face = new Vector3(-sa, 0f, ca); // blade width direction
                int segs = 6;
                int first = b.VertexCount;
                float tint = F(0.8f, 1.15f);
                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    Vector3 c = root + new Vector3(ca * lean * t * t * h, t * h, sa * lean * t * t * h);
                    float ww = w * (1f - 0.75f * t * t);
                    b.VertexColor = new Color(tint * Mathf.Lerp(0.8f, 1.05f, t), tint, tint * Mathf.Lerp(0.85f, 0.95f, t), t);
                    b.Add(c - face * ww, face.normalized.Equals(Vector3.zero) ? Vector3.right : Vector3.Cross(Vector3.up, face).normalized, new Vector2(0f, t));
                    b.Add(c + face * ww, Vector3.Cross(Vector3.up, face).normalized, new Vector2(1f, t));
                }
                for (int s = 0; s < segs; s++)
                {
                    int A = first + s * 2, B = A + 1, C = A + 3, D = A + 2;
                    b.Tri(A, D, C);
                    b.Tri(A, C, B);
                }
            }
            b.VertexColor = Color.white;
            return b;
        }

        /// <summary>A kelp clump: tall ribbons with wavy edges.</summary>
        public static MeshBuilder KelpClump(int seed, int stalks = 5, float height = 6.5f)
        {
            var b = new MeshBuilder();
            var rng = new System.Random(seed);
            float F(float lo, float hi) => (float)(lo + rng.NextDouble() * (hi - lo));
            for (int i = 0; i < stalks; i++)
            {
                float a = F(0f, Mathf.PI * 2f), d = F(0f, 0.6f);
                Vector3 root = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                float h = height * F(0.75f, 1.15f);
                float leanA = F(0f, Mathf.PI * 2f);
                int segs = 16;
                int first = b.VertexCount;
                float tint = F(0.85f, 1.1f);
                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    float sway = Mathf.Sin(t * 5f + i * 1.7f) * 0.18f * t;
                    Vector3 c = root + new Vector3(Mathf.Cos(leanA) * (t * t * 0.9f + sway), t * h, Mathf.Sin(leanA) * (t * t * 0.9f + sway * 0.6f));
                    float w = Mathf.Lerp(0.07f, 0.16f, Mathf.Sin(Mathf.Clamp01(t * 1.4f) * Mathf.PI * 0.5f)) * (1f - 0.55f * t * t);
                    float wave = 1f + 0.25f * Mathf.Sin(t * 38f + i);
                    Vector3 face = new Vector3(-Mathf.Sin(leanA + t * 1.3f), 0f, Mathf.Cos(leanA + t * 1.3f));
                    b.VertexColor = new Color(tint * Mathf.Lerp(0.75f, 1.05f, t), tint * Mathf.Lerp(0.8f, 1f, t), tint * 0.8f, t);
                    Vector3 nrm = Vector3.Cross(Vector3.up, face).normalized;
                    b.Add(c - face * w * wave, nrm, new Vector2(0f, t * 4f));
                    b.Add(c + face * w * wave, nrm, new Vector2(1f, t * 4f));
                }
                for (int s = 0; s < segs; s++)
                {
                    int A = first + s * 2, B = A + 1, C = A + 3, D = A + 2;
                    b.Tri(A, D, C);
                    b.Tri(A, C, B);
                }
            }
            b.VertexColor = Color.white;
            return b;
        }

        // ------------------------------------------------------------------ water / light geometry

        public static MeshBuilder WaterDisc(float radius, int rings, int segments)
        {
            var b = new MeshBuilder();
            int c = b.Add(Vector3.zero, Vector3.up, new Vector2(0.5f, 0.5f));
            for (int k = 1; k <= rings; k++)
            {
                float r = radius * Mathf.Pow(k / (float)rings, 2.2f);
                for (int j = 0; j <= segments; j++)
                {
                    float a = j / (float)segments * Mathf.PI * 2f;
                    b.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), Vector3.up, new Vector2(0.5f + Mathf.Cos(a) * 0.5f * k / rings, 0.5f + Mathf.Sin(a) * 0.5f * k / rings));
                }
            }
            int stride = segments + 1;
            for (int j = 0; j < segments; j++) b.Tri(c, 1 + j + 1, 1 + j);
            for (int k = 0; k < rings - 1; k++)
                for (int j = 0; j < segments; j++)
                {
                    int A = 1 + k * stride + j, D = A + 1, B = A + stride, C = B + 1;
                    b.Tri(A, D, C);
                    b.Tri(A, C, B);
                }
            return b;
        }

        public static MeshBuilder ShaftCylinder(int sides = 10)
        {
            var b = new MeshBuilder();
            b.Lathe(new List<Vector2> { P(1f, 0f), P(1f, 1f) }, sides, 180f);
            return b;
        }

        public static MeshBuilder OilGrid(int n, float size)
        {
            var b = new MeshBuilder();
            b.Grid(n, n, new Vector2(size, size));
            return b;
        }
    }
}
#endif
