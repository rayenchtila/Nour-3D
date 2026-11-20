#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>The dive boat: a 7.4 m fibreglass dive launch lofted from hull sections, with deck, console, benches, tanks, outboard and stern ladder.</summary>
    public sealed partial class AssetLibrary
    {
        public const string BoatPrefabKey = "dive_boat";

        // hull dimensions (boat space: +Z bow, +X starboard, +Y up, origin on the waterline amidships)
        const float BoatZStern = -3.45f, BoatZBow = 3.95f, BoatHalfBeam = 1.35f, BoatDeckY = 0.42f, BoatWall = 0.075f;

        static float BoatZ(float s) => Mathf.Lerp(BoatZStern, BoatZBow, s);

        static float HalfBeam(float s)
        {
            float w;
            if (s < 0.38f) w = 0.88f + 0.12f * (s / 0.38f);
            else if (s < 0.60f) w = 1f;
            else { float x = (s - 0.60f) / 0.40f; w = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(x, 1.7f)), 0.8f); }
            return BoatHalfBeam * w;
        }

        static float KeelY(float s)
        {
            float k = -0.42f;
            if (s < 0.2f) k += 0.06f * (1f - s / 0.2f);
            if (s > 0.55f) { float x = (s - 0.55f) / 0.45f; k += 0.62f * x * x; }
            return k;
        }

        static float GunwaleY(float s) => 0.98f + 0.34f * Mathf.Pow(Mathf.Max(0f, (s - 0.35f) / 0.65f), 1.6f);

        /// <summary>Hull cross-section point at normalised height u (0 = keel, 1 = gunwale) on the starboard side; <paramref name="inset"/> shrinks it for the inner wall.</summary>
        static Vector2 HullSection(float s, float u, float inset = 0f)
        {
            float hb = Mathf.Max(0f, HalfBeam(s) - inset);
            float k = KeelY(s) + inset * 0.25f, g = GunwaleY(s) - inset * 0.3f;
            return new Vector2(hb * Mathf.Pow(u, 0.75f), k + (g - k) * Mathf.Pow(u, 1.9f));
        }

        /// <summary>Smooth surface from a grid of points; normals come from the grid and are turned away from <paramref name="inside"/>.</summary>
        static void GridSurface(MeshBuilder mb, Vector3[,] p, Func<Vector3, Vector3> inside, bool awayFromInside = true)
        {
            int ni = p.GetLength(0), nj = p.GetLength(1);
            var idx = new int[ni, nj];
            for (int i = 0; i < ni; i++)
                for (int j = 0; j < nj; j++)
                {
                    Vector3 di = (p[Mathf.Min(i + 1, ni - 1), j] - p[Mathf.Max(i - 1, 0), j]);
                    Vector3 dj = (p[i, Mathf.Min(j + 1, nj - 1)] - p[i, Mathf.Max(j - 1, 0)]);
                    Vector3 n = Vector3.Cross(dj, di).normalized;
                    if (n.sqrMagnitude < 0.5f) n = Vector3.up;
                    float side = Vector3.Dot(n, p[i, j] - inside(p[i, j]));
                    if (awayFromInside ? side < 0f : side > 0f) n = -n;
                    idx[i, j] = mb.Add(p[i, j], n, new Vector2(j / (float)(nj - 1), i / (float)(ni - 1) * 4f));
                }
            for (int i = 0; i < ni - 1; i++)
                for (int j = 0; j < nj - 1; j++)
                {
                    int a = idx[i, j], b = idx[i + 1, j], c = idx[i + 1, j + 1], d = idx[i, j + 1];
                    Vector3 gn = Vector3.Cross(mb.V[b] - mb.V[a], mb.V[c] - mb.V[a]);
                    Vector3 avg = (mb.N[a] + mb.N[b] + mb.N[c] + mb.N[d]);
                    if (Vector3.Dot(gn, avg) > 0f) mb.Quad(a, b, c, d); else mb.Quad(a, d, c, b);
                }
        }

        public void BuildBoat()
        {
            AssetUtil.Log("Building the dive boat…");
            Material white = Mats.LitOpaque("M_BoatHull", new Color(0.93f, 0.95f, 0.97f), 0f, 0.82f);
            Material blue = Mats.LitOpaque("M_BoatStripe", new Color(0.05f, 0.27f, 0.55f), 0f, 0.8f);
            Material rail = Mats.LitOpaque("M_BoatRubrail", new Color(0.03f, 0.035f, 0.04f), 0f, 0.35f);
            Material inner = Mats.LitOpaque("M_BoatInterior", new Color(0.72f, 0.76f, 0.8f), 0f, 0.55f);
            Material deck = Mats.LitOpaque("M_BoatDeck", new Color(0.30f, 0.33f, 0.35f), 0f, 0.3f);
            Material steel = Mats.LitOpaque("M_BoatSteel", new Color(0.78f, 0.8f, 0.83f), 1f, 0.7f);
            Material glass = Mats.LitOpaque("M_BoatGlass", new Color(0.12f, 0.28f, 0.34f), 0.2f, 0.95f);
            Material engineM = Mats.LitOpaque("M_BoatEngine", new Color(0.82f, 0.84f, 0.86f), 0.1f, 0.6f);
            Material redM = Mats.LitOpaque("M_BoatFlagRed", new Color(0.85f, 0.08f, 0.07f), 0f, 0.5f);
            Material whiteFlag = Mats.LitOpaque("M_BoatFlagWhite", new Color(0.96f, 0.96f, 0.96f), 0f, 0.5f);
            Material tankM = Mats.LitOpaque("M_BoatTank", new Color(0.70f, 0.73f, 0.76f), 0.85f, 0.5f);
            Material tankBand = Mats.LitOpaque("M_BoatTankBand", new Color(1f, 0.70f, 0.04f), 0f, 0.55f);

            var root = PrefabKit.New(BoatPrefabKey);
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;

            // ---------------------------------------------------------------- hull
            const int NS = 28, NU = 14;
            var hull = new MeshBuilder();
            var col = new MeshBuilder();
            Vector3 Inside(Vector3 p) => new Vector3(0f, 0.2f, p.z);
            foreach (float side in new[] { 1f, -1f })
            {
                // outer skin in three bands: lower hull, blue stripe, upper hull
                int jStripeA = Mathf.RoundToInt(NU * 0.66f), jStripeB = Mathf.RoundToInt(NU * 0.80f);
                for (int band = 0; band < 3; band++)
                {
                    int j0 = band == 0 ? 0 : band == 1 ? jStripeA : jStripeB;
                    int j1 = band == 0 ? jStripeA : band == 1 ? jStripeB : NU;
                    var g = new Vector3[NS + 1, j1 - j0 + 1];
                    for (int i = 0; i <= NS; i++)
                        for (int j = j0; j <= j1; j++)
                        {
                            float s = i / (float)NS;
                            Vector2 sec = HullSection(s, j / (float)NU);
                            g[i, j - j0] = new Vector3(side * sec.x, sec.y, BoatZ(s));
                        }
                    hull.Submesh(band == 1 ? 1 : 0);
                    GridSurface(hull, g, Inside);
                }
                // collision skin (whole outer hull in one grid)
                var cg = new Vector3[NS + 1, NU + 1];
                for (int i = 0; i <= NS; i++)
                    for (int j = 0; j <= NU; j++)
                    {
                        float s = i / (float)NS;
                        Vector2 sec = HullSection(s, j / (float)NU);
                        cg[i, j] = new Vector3(side * sec.x, sec.y, BoatZ(s));
                    }
                GridSurface(col, cg, Inside);

                // inner wall
                var ig = new Vector3[NS + 1, NU + 1];
                for (int i = 0; i <= NS; i++)
                    for (int j = 0; j <= NU; j++)
                    {
                        float s = i / (float)NS;
                        Vector2 sec = HullSection(s, j / (float)NU, BoatWall);
                        ig[i, j] = new Vector3(side * sec.x, sec.y, BoatZ(s));
                    }
                hull.Submesh(3);
                GridSurface(hull, ig, Inside, false);
                GridSurface(col, ig, Inside, false);

                // gunwale cap (rubber rail): outer top edge to inner top edge
                var cap = new Vector3[NS + 1, 2];
                for (int i = 0; i <= NS; i++)
                {
                    float s = i / (float)NS;
                    Vector2 o = HullSection(s, 1f), n = HullSection(s, 1f, BoatWall);
                    cap[i, 0] = new Vector3(side * o.x, o.y + 0.012f, BoatZ(s));
                    cap[i, 1] = new Vector3(side * n.x, n.y + 0.012f, BoatZ(s));
                }
                hull.Submesh(2);
                GridSurface(hull, cap, p => new Vector3(p.x, -5f, p.z));
                GridSurface(col, cap, p => new Vector3(p.x, -5f, p.z));
            }

            // deck floor: between the inner walls at deck height
            {
                var floor = new Vector3[NS + 1, 2];
                for (int i = 0; i <= NS; i++)
                {
                    float s = i / (float)NS;
                    float xin = InnerWidthAt(s, BoatDeckY);
                    floor[i, 0] = new Vector3(-xin, BoatDeckY, BoatZ(s));
                    floor[i, 1] = new Vector3(xin, BoatDeckY, BoatZ(s));
                }
                hull.Submesh(4);
                GridSurface(hull, floor, p => new Vector3(p.x, -5f, p.z));
                GridSurface(col, floor, p => new Vector3(p.x, -5f, p.z));
            }

            // transom: only up to deck level, so the stern is open and the diver can walk or leap straight into the sea
            {
                float xTop = OuterWidthAt(0f, BoatDeckY);
                var pts = new List<Vector3> { new Vector3(-xTop, BoatDeckY, BoatZStern) };
                for (int j = NU; j >= 0; j--) { Vector2 s0 = HullSection(0f, j / (float)NU); if (s0.y <= BoatDeckY) pts.Add(new Vector3(-s0.x, s0.y, BoatZStern)); }
                for (int j = 1; j <= NU; j++) { Vector2 s0 = HullSection(0f, j / (float)NU); if (s0.y <= BoatDeckY) pts.Add(new Vector3(s0.x, s0.y, BoatZStern)); }
                pts.Add(new Vector3(xTop, BoatDeckY, BoatZStern));
                pts.Add(pts[0]);
                Vector3 centre = new Vector3(0f, (KeelY(0f) + BoatDeckY) * 0.5f, BoatZStern);
                hull.Submesh(0);
                Fan(hull, pts, centre, Vector3.back);
                Fan(col, pts, centre, Vector3.back);
            }

            var hullGo = PrefabKit.New("Hull", root.transform);
            Mesh hullMesh = SaveMesh("Boat/hull", hull);
            PrefabKit.AddMesh(hullGo, hullMesh, white, blue, rail, inner, deck);
            var colMesh = SaveMesh("Boat/hull_collision", col);
            var mc = hullGo.AddComponent<MeshCollider>();
            mc.sharedMesh = colMesh;
            mc.convex = false;

            // ---------------------------------------------------------------- superstructure and fittings (one mesh per material group)
            float dy = BoatDeckY;
            var fit = new MeshBuilder();    // submeshes: 0 white, 1 steel, 2 rubber, 3 glass, 4 engine, 5 deck-grey
            fit.Submesh(0);
            // console
            fit.Box(new Vector3(0f, dy + 0.44f, 0.55f), new Vector3(1.10f, 0.88f, 0.52f));
            fit.Box(new Vector3(0f, dy + 0.90f, 0.50f), new Vector3(1.18f, 0.05f, 0.62f));
            // benches (stern half, both sides) and a seat behind the console
            foreach (float side in new[] { -1f, 1f })
            {
                fit.Box(new Vector3(side * 0.96f, dy + 0.21f, -1.55f), new Vector3(0.50f, 0.42f, 2.2f));
            }
            fit.Box(new Vector3(0f, dy + 0.25f, -0.20f), new Vector3(0.95f, 0.10f, 0.42f));
            fit.Submesh(5);
            foreach (float side in new[] { -1f, 1f }) fit.Box(new Vector3(side * 0.96f, dy + 0.425f, -1.55f), new Vector3(0.52f, 0.03f, 2.22f));
            fit.Submesh(1);
            // windshield frame, wheel, flag mast, bow rail
            fit.Tube(new List<Vector3> { new Vector3(-0.56f, dy + 0.93f, 0.52f), new Vector3(-0.56f, dy + 1.38f, 0.40f) }, _ => 0.014f, 8);
            fit.Tube(new List<Vector3> { new Vector3(0.56f, dy + 0.93f, 0.52f), new Vector3(0.56f, dy + 1.38f, 0.40f) }, _ => 0.014f, 8);
            fit.Tube(new List<Vector3> { new Vector3(-0.56f, dy + 1.38f, 0.40f), new Vector3(0.56f, dy + 1.38f, 0.40f) }, _ => 0.014f, 8);
            fit.Tube(Ring(new Vector3(0f, dy + 1.02f, 0.30f), new Vector3(0f, 0.55f, -0.83f).normalized, 0.15f, 26), _ => 0.012f, 6, false, false);
            fit.Tube(new List<Vector3> { new Vector3(0.45f, dy + 0.93f, 0.55f), new Vector3(0.45f, dy + 2.35f, 0.55f) }, _ => 0.016f, 8);
            var railPath = new List<Vector3>();
            for (int i = 0; i <= 18; i++) { float s = Mathf.Lerp(0.58f, 0.995f, i / 18f); Vector2 q = HullSection(s, 1f, 0.02f); railPath.Add(new Vector3(-q.x, q.y + 0.40f, BoatZ(s))); }
            for (int i = 18; i >= 0; i--) { float s = Mathf.Lerp(0.58f, 0.995f, i / 18f); Vector2 q = HullSection(s, 1f, 0.02f); railPath.Add(new Vector3(q.x, q.y + 0.40f, BoatZ(s))); }
            fit.Tube(railPath, _ => 0.017f, 8);
            for (int i = 0; i <= 18; i += 3)
                foreach (float side in new[] { -1f, 1f })
                {
                    float s = Mathf.Lerp(0.58f, 0.995f, i / 18f); Vector2 q = HullSection(s, 1f, 0.02f);
                    CylAlong(fit, new Vector3(side * q.x, q.y, BoatZ(s)), new Vector3(side * q.x, q.y + 0.40f, BoatZ(s)), 0.016f, 8, false);
                }
            // stern ladder and swim step
            Vector3 lad = new Vector3(0.62f, 0f, BoatZStern);
            foreach (float lx in new[] { -0.17f, 0.17f })
                fit.Tube(new List<Vector3> { new Vector3(lad.x + lx, 0.98f, BoatZStern + 0.02f), new Vector3(lad.x + lx, 0.98f, BoatZStern - 0.17f), new Vector3(lad.x + lx, 0.12f, BoatZStern - 0.17f), new Vector3(lad.x + lx, -0.45f, BoatZStern - 0.05f) }, _ => 0.016f, 8);
            foreach (float ry in new[] { 0.62f, 0.34f, 0.06f, -0.22f })
                CylAlong(fit, new Vector3(lad.x - 0.17f, ry, BoatZStern - 0.17f), new Vector3(lad.x + 0.17f, ry, BoatZStern - 0.17f), 0.011f, 8, true);
            fit.Submesh(5);
            fit.Box(new Vector3(-0.1f, 0.10f, BoatZStern - 0.28f), new Vector3(1.45f, 0.05f, 0.50f));
            fit.Submesh(2);
            // fenders
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                {
                    float s = 0.22f + i * 0.18f; Vector2 q = HullSection(s, 1f);
                    CylAlong(fit, new Vector3(side * (q.x + 0.075f), q.y - 0.52f, BoatZ(s)), new Vector3(side * (q.x + 0.075f), q.y - 0.02f, BoatZ(s)), 0.07f, 12, true);
                }
            // steering wheel hub, seat cushions
            fit.Box(new Vector3(0f, dy + 0.30f, -0.20f), new Vector3(0.9f, 0.04f, 0.38f));
            fit.Submesh(3);
            // windshield glass (leans back)
            int gs = fit.VertexCount;
            fit.Box(Vector3.zero, new Vector3(1.06f, 0.44f, 0.014f));
            fit.Transform(Matrix4x4.TRS(new Vector3(0f, dy + 1.16f, 0.47f), Quaternion.Euler(-16f, 0f, 0f), Vector3.one), gs);
            fit.Submesh(4);
            // outboard engine (port side of the transom) with its lower unit and propeller
            float ex = -0.62f, ez = BoatZStern - 0.30f;
            fit.Box(new Vector3(ex, 0.78f, ez), new Vector3(0.40f, 0.64f, 0.40f));
            fit.Box(new Vector3(ex, 0.40f, BoatZStern - 0.10f), new Vector3(0.30f, 0.08f, 0.22f));
            CylAlong(fit, new Vector3(ex, 0.50f, ez), new Vector3(ex, -0.42f, ez), 0.07f, 14, true);
            fit.Box(new Vector3(ex, -0.42f, ez - 0.07f), new Vector3(0.10f, 0.20f, 0.30f));
            for (int b = 0; b < 3; b++)
            {
                float a = b * 120f;
                int bs = fit.VertexCount;
                fit.Box(Vector3.zero, new Vector3(0.012f, 0.22f, 0.07f));
                fit.Transform(Matrix4x4.TRS(new Vector3(ex, -0.42f, ez - 0.22f), Quaternion.Euler(0f, 0f, a) * Quaternion.Euler(0f, 18f, 0f), Vector3.one) * Matrix4x4.TRS(new Vector3(0f, 0.11f, 0f), Quaternion.identity, Vector3.one), bs);
            }
            var fitGo = PrefabKit.New("Fittings", root.transform);
            PrefabKit.AddMesh(fitGo, SaveMesh("Boat/fittings", fit), white, steel, rail, glass, engineM, deck);

            // scuba tanks in a rack on the port bench
            var tanks = new MeshBuilder();
            tanks.Submesh(0);
            for (int t = 0; t < 4; t++)
            {
                float tz = -2.35f + t * 0.42f;
                CylAlong(tanks, new Vector3(-0.96f, dy + 0.46f, tz), new Vector3(-0.96f, dy + 1.0f, tz), 0.088f, 20, false);
                tanks.Sphere(new Vector3(-0.96f, dy + 1.0f, tz), new Vector3(0.088f, 0.07f, 0.088f), 7, 20);
            }
            tanks.Submesh(1);
            for (int t = 0; t < 4; t++)
            {
                float tz = -2.35f + t * 0.42f;
                CylAlong(tanks, new Vector3(-0.96f, dy + 0.68f, tz), new Vector3(-0.96f, dy + 0.82f, tz), 0.0895f, 20, false);
            }
            tanks.Submesh(1);
            var tankGo = PrefabKit.New("TankRack", root.transform);
            PrefabKit.AddMesh(tankGo, SaveMesh("Boat/tanks", tanks), tankM, tankBand);

            // dive flag
            var flag = new MeshBuilder();
            flag.Submesh(0);
            flag.Box(new Vector3(0.45f, dy + 2.18f, 0.55f + 0.19f), new Vector3(0.012f, 0.34f, 0.38f));
            flag.Submesh(1);
            int fs = flag.VertexCount;
            flag.Box(Vector3.zero, new Vector3(0.016f, 0.05f, 0.5f));
            flag.Transform(Matrix4x4.TRS(new Vector3(0.45f, dy + 2.18f, 0.55f + 0.19f), Quaternion.Euler(52f, 0f, 0f), Vector3.one), fs);
            PrefabKit.AddMesh(PrefabKit.New("DiveFlag", root.transform), SaveMesh("Boat/flag", flag), redM, whiteFlag);

            // console and bench colliders
            AddBox(root.transform, "ConsoleCollider", new Vector3(0f, dy + 0.55f, 0.55f), new Vector3(1.10f, 1.1f, 0.52f));
            AddBox(root.transform, "SeatCollider", new Vector3(0f, dy + 0.25f, -0.20f), new Vector3(0.95f, 0.5f, 0.42f));
            foreach (float side in new[] { -1f, 1f }) AddBox(root.transform, "BenchCollider", new Vector3(side * 0.96f, dy + 0.22f, -1.55f), new Vector3(0.50f, 0.44f, 2.2f));

            // lifebuoy on the console side (the Poly Haven ring already used on the recovery station)
            if (P.TryGetValue("lifebuoy_deco", out GameObject buoy) && buoy != null)
            {
                var lb = (GameObject)PrefabUtility.InstantiatePrefab(buoy, root.transform);
                lb.transform.localPosition = new Vector3(-0.575f, dy + 0.62f, 0.55f);
                lb.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                lb.transform.localScale = Vector3.one * 0.85f;
                foreach (Collider c in lb.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            }

            // ---------------------------------------------------------------- reference points and the component
            Transform Point(string name, Vector3 pos) => PrefabKit.New(name, root.transform, pos).transform;
            Transform bow = Point("WaveBow", new Vector3(0f, 0f, 3.2f));
            Transform stern = Point("WaveStern", new Vector3(0f, 0f, -3.0f));
            Transform port = Point("WavePort", new Vector3(-1.2f, 0f, 0f));
            Transform stbd = Point("WaveStarboard", new Vector3(1.2f, 0f, 0f));
            Transform spawn = Point("DeckSpawn", new Vector3(0f, BoatDeckY, -0.55f));
            spawn.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var zone = PrefabKit.New("DiveZone", root.transform, new Vector3(0f, BoatDeckY + 0.6f, BoatZStern + 0.55f), null, new Vector3(2.0f, 1f, 1.15f)).transform;

            var plat = root.AddComponent<BoatPlatform>();
            PrefabKit.SetRef(plat, "bow", bow); PrefabKit.SetRef(plat, "stern", stern); PrefabKit.SetRef(plat, "port", port); PrefabKit.SetRef(plat, "starboard", stbd);
            PrefabKit.SetRef(plat, "deckSpawn", spawn); PrefabKit.SetRef(plat, "diveZone", zone);
            PrefabKit.SetFloat(plat, "floatHeight", 0f);

            P[BoatPrefabKey] = AssetUtil.SavePrefab(root, Paths.Prefabs + "/Boat/" + BoatPrefabKey + ".prefab");
        }

        static void AddBox(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = PrefabKit.New(name, parent, center);
            var b = go.AddComponent<BoxCollider>();
            b.size = size;
        }

        /// <summary>Half-width of the outer hull at height <paramref name="y"/>.</summary>
        static float OuterWidthAt(float s, float y)
        {
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 24; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (HullSection(s, mid).y < y) lo = mid; else hi = mid;
            }
            return HullSection(s, (lo + hi) * 0.5f).x;
        }

        /// <summary>Half-width of the interior of the hull at height <paramref name="y"/> (where the deck meets the inner wall).</summary>
        static float InnerWidthAt(float s, float y)
        {
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 24; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (HullSection(s, mid, BoatWall).y < y) lo = mid; else hi = mid;
            }
            return HullSection(s, (lo + hi) * 0.5f, BoatWall).x;
        }

        /// <summary>Flat fan polygon facing <paramref name="outward"/>.</summary>
        static void Fan(MeshBuilder mb, IList<Vector3> pts, Vector3 centre, Vector3 outward)
        {
            int c = mb.Add(centre, outward, new Vector2(0.5f, 0.5f));
            int first = mb.VertexCount;
            foreach (Vector3 p in pts) mb.Add(p, outward, new Vector2(p.x * 0.4f + 0.5f, p.y * 0.4f));
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 gn = Vector3.Cross(pts[i] - centre, pts[i + 1] - centre);
                if (Vector3.Dot(gn, outward) > 0f) mb.Tri(c, first + i, first + i + 1); else mb.Tri(c, first + i + 1, first + i);
            }
        }
    }
}
#endif
