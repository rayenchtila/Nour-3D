#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>
    /// Small procedural-mesh toolkit (lathe, tube, sphere, box, grid) used to author every non-scanned prop
    /// deterministically. Winding follows Unity's convention (clockwise = front face).
    /// </summary>
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<Color> C = new List<Color>();
        public readonly List<List<int>> Sub = new List<List<int>> { new List<int>() };
        int cur;
        public Color VertexColor = Color.white;

        public int VertexCount => V.Count;

        public MeshBuilder Submesh(int i)
        {
            while (Sub.Count <= i) Sub.Add(new List<int>());
            cur = i;
            return this;
        }

        public int Add(Vector3 p, Vector3 n, Vector2 uv)
        {
            V.Add(p); N.Add(n); UV.Add(uv); C.Add(VertexColor);
            return V.Count - 1;
        }

        public void Tri(int a, int b, int c)
        {
            var s = Sub[cur];
            s.Add(a); s.Add(b); s.Add(c);
        }

        public void Quad(int a, int b, int c, int d)
        {
            Tri(a, b, c);
            Tri(a, c, d);
        }

        // ------------------------------------------------------------------ lathe

        /// <summary>
        /// Revolves a profile (x = radius, y = height) around +Y. Profile order defines which side is "outside":
        /// walking upwards with increasing radius gives outward-facing normals. Sharp corners are split automatically.
        /// <paramref name="radial"/> optionally modulates the radius by (angle, y).
        /// </summary>
        public void Lathe(IList<Vector2> profile, int segments, float creaseDegrees = 55f, Func<float, float, float> radial = null,
            float uMin = 0f, float uMax = 1f, bool flipV = false, float vScale = 1f)
        {
            int n = profile.Count;
            if (n < 2) return;
            // segment normals (outward = (dy, -dr))
            var segN = new Vector2[n - 1];
            float[] cum = new float[n];
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 t = profile[i + 1] - profile[i];
                float len = t.magnitude;
                cum[i + 1] = cum[i] + len;
                segN[i] = len > 1e-7f ? new Vector2(t.y, -t.x) / len : Vector2.right;
            }
            float total = Mathf.Max(cum[n - 1], 1e-6f);

            // emit rings; a corner may produce two rings (split) with different normals
            var ringStart = new List<int>();
            var ringSegIndex = new List<int>(); // index of the profile segment that follows this ring
            var ringProfile = new List<int>();
            var ringNormal = new List<Vector2>();
            var ringV = new List<float>();
            for (int i = 0; i < n; i++)
            {
                if (i == 0 || i == n - 1)
                {
                    ringProfile.Add(i);
                    ringNormal.Add(i == 0 ? segN[0] : segN[n - 2]);
                    ringV.Add(cum[i] / total);
                    ringSegIndex.Add(i == 0 ? 0 : n - 2);
                }
                else
                {
                    float ang = Vector2.Angle(segN[i - 1], segN[i]);
                    if (ang > creaseDegrees)
                    {
                        ringProfile.Add(i); ringNormal.Add(segN[i - 1]); ringV.Add(cum[i] / total); ringSegIndex.Add(i - 1);
                        ringProfile.Add(i); ringNormal.Add(segN[i]); ringV.Add(cum[i] / total); ringSegIndex.Add(i);
                    }
                    else
                    {
                        ringProfile.Add(i); ringNormal.Add((segN[i - 1] + segN[i]).normalized); ringV.Add(cum[i] / total); ringSegIndex.Add(i);
                    }
                }
            }

            int baseIndex = V.Count;
            for (int r = 0; r < ringProfile.Count; r++)
            {
                ringStart.Add(V.Count);
                Vector2 p = profile[ringProfile[r]];
                Vector2 nn = ringNormal[r];
                for (int j = 0; j <= segments; j++)
                {
                    float u = j / (float)segments;
                    float a = u * Mathf.PI * 2f;
                    float rad = p.x * (radial != null ? radial(a, p.y) : 1f);
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    Vector3 pos = new Vector3(rad * ca, p.y, rad * sa);
                    Vector3 nrm = new Vector3(nn.x * ca, nn.y, nn.x * sa).normalized;
                    float v = (flipV ? 1f - ringV[r] : ringV[r]) * vScale;
                    Add(pos, nrm, new Vector2(Mathf.Lerp(uMin, uMax, u), v));
                }
            }
            // connect consecutive rings that belong to the same profile segment
            for (int r = 0; r < ringProfile.Count - 1; r++)
            {
                if (ringProfile[r] == ringProfile[r + 1]) continue; // split pair – no surface between
                int s0 = ringStart[r], s1 = ringStart[r + 1];
                for (int j = 0; j < segments; j++)
                {
                    int A = s0 + j, D = s0 + j + 1, B = s1 + j, Cc = s1 + j + 1;
                    Tri(A, B, Cc);
                    Tri(A, Cc, D);
                }
            }
        }

        // ------------------------------------------------------------------ tube

        /// <summary>Round tube along a path using parallel-transport frames.</summary>
        public void Tube(IList<Vector3> path, Func<float, float> radius, int sides, bool capStart = true, bool capEnd = true, float uvTiling = 1f)
        {
            int n = path.Count;
            if (n < 2) return;
            Vector3 t0 = (path[1] - path[0]).normalized;
            Vector3 up = Mathf.Abs(Vector3.Dot(t0, Vector3.up)) > 0.95f ? Vector3.right : Vector3.up;
            Vector3 normal = Vector3.Cross(t0, up).normalized;
            Vector3 binormal = Vector3.Cross(t0, normal).normalized;
            int first = V.Count;
            float len = 0f;
            Vector3 prevT = t0;
            for (int i = 0; i < n; i++)
            {
                Vector3 t = i == 0 ? (path[1] - path[0]) : i == n - 1 ? (path[n - 1] - path[n - 2]) : (path[i + 1] - path[i - 1]);
                t.Normalize();
                if (i > 0)
                {
                    // parallel transport
                    Quaternion q = Quaternion.FromToRotation(prevT, t);
                    normal = q * normal;
                    binormal = q * binormal;
                    len += (path[i] - path[i - 1]).magnitude;
                }
                prevT = t;
                float r = radius(n == 1 ? 0f : i / (float)(n - 1));
                for (int j = 0; j <= sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    Add(path[i] + dir * r, dir, new Vector2(j / (float)sides, len * uvTiling));
                }
            }
            int stride = sides + 1;
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int A = first + i * stride + j, B = first + (i + 1) * stride + j, Cc = first + (i + 1) * stride + j + 1, D = first + i * stride + j + 1;
                    // outward = (binormal x normal) orientation; flip to keep clockwise from outside
                    Tri(A, Cc, B);
                    Tri(A, D, Cc);
                }
            if (capStart) Cap(path[0], -t0, normal, binormal, radius(0f), sides);
            if (capEnd)
            {
                Vector3 te = (path[n - 1] - path[n - 2]).normalized;
                Cap(path[n - 1], te, normal, binormal, radius(1f), sides);
            }
        }

        void Cap(Vector3 center, Vector3 dir, Vector3 normal, Vector3 binormal, float r, int sides)
        {
            int c = Add(center, dir, new Vector2(0.5f, 0.5f));
            int first = V.Count;
            for (int j = 0; j <= sides; j++)
            {
                float a = j / (float)sides * Mathf.PI * 2f;
                Vector3 d = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                Add(center + d * r, dir, new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int j = 0; j < sides; j++)
            {
                // orient so the face looks along dir
                Vector3 pa = V[first + j], pb = V[first + j + 1];
                Vector3 fn = Vector3.Cross(pa - center, pb - center);
                if (Vector3.Dot(fn, dir) > 0f) Tri(c, first + j, first + j + 1); else Tri(c, first + j + 1, first + j);
            }
        }

        // ------------------------------------------------------------------ primitives

        public void Sphere(Vector3 center, Vector3 radii, int rings, int segments, Quaternion? rotation = null)
        {
            var pts = new List<Vector2>(rings + 1);
            for (int i = 0; i <= rings; i++)
            {
                float a = -Mathf.PI / 2f + i / (float)rings * Mathf.PI;
                pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
            int start = V.Count;
            Lathe(pts, segments, 180f);
            Quaternion q = rotation ?? Quaternion.identity;
            for (int i = start; i < V.Count; i++)
            {
                Vector3 p = V[i];
                Vector3 n = N[i];
                V[i] = center + q * Vector3.Scale(p, radii);
                Vector3 nn = new Vector3(n.x / radii.x, n.y / radii.y, n.z / radii.z);
                N[i] = (q * nn).normalized;
            }
        }

        public void Box(Vector3 center, Vector3 size, float uvScale = 1f)
        {
            Vector3 h = size * 0.5f;
            void Face(Vector3 n, Vector3 u, Vector3 v, float su, float sv)
            {
                int a = Add(center + n * Vector3.Dot(n, h) * 1f + (-u - v) * 0f, n, Vector2.zero);
                V.RemoveAt(V.Count - 1); N.RemoveAt(N.Count - 1); UV.RemoveAt(UV.Count - 1); C.RemoveAt(C.Count - 1);
                Vector3 c = center + Vector3.Scale(n, h);
                Vector3 ue = Vector3.Scale(u, h), ve = Vector3.Scale(v, h);
                int i0 = Add(c - ue - ve, n, new Vector2(0, 0));
                int i1 = Add(c - ue + ve, n, new Vector2(0, sv * uvScale));
                int i2 = Add(c + ue + ve, n, new Vector2(su * uvScale, sv * uvScale));
                int i3 = Add(c + ue - ve, n, new Vector2(su * uvScale, 0));
                // check winding against n
                Vector3 fn = Vector3.Cross(V[i1] - V[i0], V[i2] - V[i0]);
                if (Vector3.Dot(fn, n) > 0f) Quad(i0, i1, i2, i3);
                else Quad(i0, i3, i2, i1);
            }
            Face(Vector3.right, Vector3.forward, Vector3.up, size.z, size.y);
            Face(Vector3.left, Vector3.forward, Vector3.up, size.z, size.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, size.x, size.z);
            Face(Vector3.down, Vector3.right, Vector3.forward, size.x, size.z);
            Face(Vector3.forward, Vector3.right, Vector3.up, size.x, size.y);
            Face(Vector3.back, Vector3.right, Vector3.up, size.x, size.y);
        }

        /// <summary>A single front-facing quad (UV 0..1) centred at <paramref name="center"/> facing <paramref name="normal"/>.</summary>
        public void Panel(Vector3 center, Vector3 normal, Vector3 up, float w, float h)
        {
            // A viewer in front of the panel looks along -normal, so their right-hand side is Cross(normal, up) (Unity is
            // left-handed). The opposite choice draws every texture on the panel mirrored.
            Vector3 r = Vector3.Cross(normal, up).normalized * (w * 0.5f);
            Vector3 u = up.normalized * (h * 0.5f);
            int i0 = Add(center - r - u, normal, new Vector2(0, 0));
            int i1 = Add(center - r + u, normal, new Vector2(0, 1));
            int i2 = Add(center + r + u, normal, new Vector2(1, 1));
            int i3 = Add(center + r - u, normal, new Vector2(1, 0));
            Vector3 fn = Vector3.Cross(V[i1] - V[i0], V[i2] - V[i0]);
            if (Vector3.Dot(fn, normal) > 0f) Quad(i0, i1, i2, i3); else Quad(i0, i3, i2, i1);
        }

        /// <summary>Open or closed cylinder along +Y between y0 and y1.</summary>
        public void Cylinder(Vector3 baseCenter, float radius, float height, int segments, bool caps = true, bool inward = false)
        {
            var p = new List<Vector2>();
            if (caps) p.Add(new Vector2(0f, 0f));
            p.Add(new Vector2(radius, 0f));
            p.Add(new Vector2(radius, height));
            if (caps) p.Add(new Vector2(0f, height));
            int start = V.Count;
            Lathe(p, segments, 50f);
            for (int i = start; i < V.Count; i++) V[i] += baseCenter;
            if (inward) FlipRange(start, V.Count);
        }

        /// <summary>Flat grid in the XZ plane (normal +Y), centred at the origin.</summary>
        public void Grid(int nx, int nz, Vector2 size, Func<float, float, float> height = null)
        {
            int first = V.Count;
            for (int z = 0; z <= nz; z++)
                for (int x = 0; x <= nx; x++)
                {
                    float fx = x / (float)nx, fz = z / (float)nz;
                    float px = (fx - 0.5f) * size.x, pz = (fz - 0.5f) * size.y;
                    Add(new Vector3(px, height != null ? height(px, pz) : 0f, pz), Vector3.up, new Vector2(fx, fz));
                }
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    int a = first + z * (nx + 1) + x, b = a + 1, c = a + nx + 1, d = c + 1;
                    Tri(a, c, d);
                    Tri(a, d, b);
                }
        }

        // ------------------------------------------------------------------ edit helpers

        public void FlipRange(int from, int to)
        {
            for (int i = from; i < to; i++) N[i] = -N[i];
            foreach (var s in Sub)
                for (int i = 0; i + 2 < s.Count; i += 3)
                {
                    if (s[i] >= from && s[i] < to) { int t = s[i + 1]; s[i + 1] = s[i + 2]; s[i + 2] = t; }
                }
        }

        public void Transform(Matrix4x4 m, int from = 0, int to = -1)
        {
            if (to < 0) to = V.Count;
            Matrix4x4 it = m.inverse.transpose;
            for (int i = from; i < to; i++)
            {
                V[i] = m.MultiplyPoint3x4(V[i]);
                N[i] = it.MultiplyVector(N[i]).normalized;
            }
        }

        public void Append(MeshBuilder o, Matrix4x4 m, int submeshOffset = 0)
        {
            int baseIdx = V.Count;
            Matrix4x4 it = m.inverse.transpose;
            for (int i = 0; i < o.V.Count; i++)
            {
                V.Add(m.MultiplyPoint3x4(o.V[i]));
                N.Add(it.MultiplyVector(o.N[i]).normalized);
                UV.Add(o.UV[i]);
                C.Add(o.C[i]);
            }
            for (int s = 0; s < o.Sub.Count; s++)
            {
                int target = s + submeshOffset;
                while (Sub.Count <= target) Sub.Add(new List<int>());
                var tl = Sub[target];
                var sl = o.Sub[s];
                for (int i = 0; i < sl.Count; i++) tl.Add(sl[i] + baseIdx);
            }
            if (m.determinant < 0f)
            {
                // mirrored transform – restore winding for the appended triangles
                for (int s = 0; s < o.Sub.Count; s++)
                {
                    var tl = Sub[s + submeshOffset];
                    int count = o.Sub[s].Count;
                    for (int i = tl.Count - count; i + 2 < tl.Count; i += 3) { int t = tl[i + 1]; tl[i + 1] = tl[i + 2]; tl[i + 2] = t; }
                }
            }
        }

        public void Offset(Vector3 d, int from = 0, int to = -1)
        {
            if (to < 0) to = V.Count;
            for (int i = from; i < to; i++) V[i] += d;
        }

        public void SetColorRange(int from, int to, Color c)
        {
            for (int i = from; i < to; i++) C[i] = c;
        }

        // ------------------------------------------------------------------ output

        public Mesh ToMesh(string name, bool recalcNormals = false, bool tangents = true, bool optimize = true)
        {
            var m = new Mesh { name = name, indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(V);
            m.SetNormals(N);
            m.SetUVs(0, UV);
            m.SetColors(C);
            int subCount = 0;
            foreach (var s in Sub) if (s.Count > 0) subCount++;
            m.subMeshCount = Mathf.Max(1, Sub.Count);
            for (int i = 0; i < Sub.Count; i++) m.SetTriangles(Sub[i], i, false);
            if (recalcNormals) m.RecalculateNormals();
            m.RecalculateBounds();
            if (tangents) m.RecalculateTangents();
            if (optimize) m.Optimize();
            return m;
        }

        /// <summary>Applies value-noise displacement along the normals (bumps, crumples) and re-smooths normals.</summary>
        public void Displace(float amplitude, float frequency, int seed, float bias = 0f)
        {
            for (int i = 0; i < V.Count; i++)
            {
                Vector3 p = V[i] * frequency;
                float n = Noise.Fbm(p.x + seed * 13.7f, p.y * 1.3f + p.z * 0.7f + seed * 7.1f, 4) - 0.5f + bias;
                n += (Noise.Perlin(p.z * 1.7f + seed, p.x * 1.9f) - 0.5f) * 0.5f;
                V[i] += N[i] * (n * 2f * amplitude);
            }
        }

        public void RecalcNormalsSimple()
        {
            var acc = new Vector3[V.Count];
            foreach (var s in Sub)
                for (int i = 0; i + 2 < s.Count; i += 3)
                {
                    Vector3 fn = Vector3.Cross(V[s[i + 1]] - V[s[i]], V[s[i + 2]] - V[s[i]]);
                    acc[s[i]] += fn; acc[s[i + 1]] += fn; acc[s[i + 2]] += fn;
                }
            for (int i = 0; i < V.Count; i++) N[i] = acc[i].sqrMagnitude > 1e-12f ? acc[i].normalized : N[i];
        }
    }
}
#endif
