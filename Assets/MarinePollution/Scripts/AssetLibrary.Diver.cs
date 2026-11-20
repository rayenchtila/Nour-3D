#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>
    /// The playable diver: a humanoid body (Kevin Iglesias' free "Human Character Dummy") dressed in a wetsuit with procedural scuba
    /// gear and tool props, plus the Animator controller and the humanoid clips authored by <see cref="DiverClipLibrary"/>.
    /// Gear is modelled in the body's rest (T-pose) space and attached to the matching bones, so it follows every animation.
    /// </summary>
    public sealed partial class AssetLibrary
    {
        public const string DiverFbxPath = Paths.ThirdParty + "/KevinIglesias/HumanCharacterDummy/HumanCharacterDummy_M.fbx";
        public const string DiverPrefabKey = "diver_character";
        const string DiverAnimFolder = Paths.Generated + "/Animation";

        // ------------------------------------------------------------------ entry point

        public void BuildDiver()
        {
            AssetUtil.Log("Building the diver character and animations…");
            ConfigureDiverModel();
            Dictionary<string, AnimationClip> clips = BuildDiverClips();
            AnimatorControllerAndMask(clips, out RuntimeAnimatorController controller);
            BuildDiverPrefab(controller);
        }

        /// <summary>The body must import as a Humanoid so its animation can be authored, retargeted, masked and IK-driven.</summary>
        void ConfigureDiverModel()
        {
            var imp = AssetImporter.GetAtPath(DiverFbxPath) as ModelImporter;
            if (imp == null) throw new InvalidOperationException("Diver body not found: " + DiverFbxPath);
            bool dirty = imp.animationType != ModelImporterAnimationType.Human || imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                || imp.importAnimation || imp.materialImportMode != ModelImporterMaterialImportMode.None;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importCameras = false;
            imp.importLights = false;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            if (dirty) imp.SaveAndReimport();
        }

        // ------------------------------------------------------------------ materials

        sealed class DiverMats
        {
            public Material suit, accent, rubber, metal, tank, brass, glass, screen, green, orange, steel;
        }

        DiverMats MakeDiverMaterials()
        {
            var m = new DiverMats
            {
                suit = Mats.LitOpaque("M_DiverSuit", new Color(0.035f, 0.045f, 0.07f), 0f, 0.42f),
                accent = Mats.LitOpaque("M_DiverAccent", new Color(1f, 0.70f, 0.04f), 0f, 0.55f),
                rubber = Mats.LitOpaque("M_DiverRubber", new Color(0.02f, 0.022f, 0.026f), 0f, 0.25f),
                metal = Mats.LitOpaque("M_DiverMetal", new Color(0.62f, 0.65f, 0.68f), 0.9f, 0.55f),
                tank = Mats.LitOpaque("M_DiverTank", new Color(0.70f, 0.73f, 0.76f), 0.85f, 0.5f),
                brass = Mats.LitOpaque("M_DiverBrass", new Color(0.78f, 0.58f, 0.2f), 0.9f, 0.5f),
                glass = Mats.LitOpaque("M_DiverGlass", new Color(0.07f, 0.26f, 0.34f), 0.2f, 0.95f),
                screen = Mats.LitOpaque("M_DiverScreen", new Color(0.03f, 0.08f, 0.1f), 0f, 0.8f, emission: new Color(0.1f, 1.1f, 1.2f)),
                green = Mats.LitOpaque("M_DiverSealant", new Color(0.18f, 0.8f, 0.4f), 0f, 0.5f, emission: new Color(0.05f, 0.35f, 0.15f)),
                orange = Mats.LitOpaque("M_DiverSorbent", new Color(1f, 0.52f, 0.12f), 0f, 0.75f),
                steel = Mats.LitOpaque("M_DiverSteel", new Color(0.8f, 0.82f, 0.85f), 1f, 0.7f),
            };
            return m;
        }

        // ------------------------------------------------------------------ geometry helpers (character rest space: x right, y up, z forward)

        static List<Vector3> LoopXZ(Vector3 center, float rx, float rz, int steps)
        {
            var p = new List<Vector3>();
            for (int i = 0; i <= steps; i++)
            {
                float a = i / (float)steps * Mathf.PI * 2f;
                p.Add(center + new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz));
            }
            return p;
        }

        /// <summary>Closed circle around <paramref name="axis"/> (e.g. a strap around a limb).</summary>
        static List<Vector3> Ring(Vector3 center, Vector3 axis, float radius, int steps)
        {
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(axis, u).normalized;
            var p = new List<Vector3>();
            for (int i = 0; i <= steps; i++)
            {
                float a = i / (float)steps * Mathf.PI * 2f;
                p.Add(center + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius);
            }
            return p;
        }

        static List<Vector3> RoundedRect(Vector3 center, float hw, float hh, float r, float z, int cornerSteps)
        {
            var p = new List<Vector3>();
            Vector2[] corners = { new Vector2(hw - r, hh - r), new Vector2(-(hw - r), hh - r), new Vector2(-(hw - r), -(hh - r)), new Vector2(hw - r, -(hh - r)) };
            float[] start = { 0f, 90f, 180f, 270f };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= cornerSteps; i++)
                {
                    float a = (start[c] + 90f * i / cornerSteps) * Mathf.Deg2Rad;
                    p.Add(new Vector3(center.x + corners[c].x + Mathf.Cos(a) * r, center.y + corners[c].y + Mathf.Sin(a) * r, z));
                }
            p.Add(p[0]);
            return p;
        }

        /// <summary>Cylinder between two points (open or capped).</summary>
        static void CylAlong(MeshBuilder mb, Vector3 a, Vector3 b, float radius, int segments = 14, bool caps = true)
        {
            int s = mb.VertexCount;
            float h = Vector3.Distance(a, b);
            mb.Cylinder(Vector3.zero, radius, h, segments, caps);
            mb.Transform(Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, (b - a).normalized), Vector3.one), s);
        }

        /// <summary>Flat-shaded quad with an explicit outward normal.</summary>
        static void FlatQuad(MeshBuilder mb, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 outward)
        {
            Vector3 n = outward.normalized;
            int i0 = mb.Add(p0, n, new Vector2(0, 0)), i1 = mb.Add(p1, n, new Vector2(0, 1)), i2 = mb.Add(p2, n, new Vector2(1, 1)), i3 = mb.Add(p3, n, new Vector2(1, 0));
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) > 0f) mb.Quad(i0, i1, i2, i3); else mb.Quad(i0, i3, i2, i1);
        }

        /// <summary>Thin slab along a centre line (swim-fin blade).</summary>
        static void Slab(MeshBuilder mb, IList<Vector3> centres, IList<float> halfWidths, float thickness)
        {
            int n = centres.Count;
            Vector3 Up(int i) => Vector3.Cross(Vector3.right, (centres[Mathf.Min(i + 1, n - 1)] - centres[Mathf.Max(i - 1, 0)]).normalized).normalized * -1f;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 u0 = Up(i) * (thickness * 0.5f), u1 = Up(i + 1) * (thickness * 0.5f);
                Vector3 r0 = Vector3.right * halfWidths[i], r1 = Vector3.right * halfWidths[i + 1];
                Vector3 c0 = centres[i], c1 = centres[i + 1];
                FlatQuad(mb, c0 - r0 + u0, c1 - r1 + u1, c1 + r1 + u1, c0 + r0 + u0, Up(i));      // top
                FlatQuad(mb, c0 - r0 - u0, c0 + r0 - u0, c1 + r1 - u1, c1 - r1 - u1, -Up(i));     // bottom
                FlatQuad(mb, c0 - r0 - u0, c1 - r1 - u1, c1 - r1 + u1, c0 - r0 + u0, Vector3.left);  // left edge
                FlatQuad(mb, c0 + r0 - u0, c0 + r0 + u0, c1 + r1 + u1, c1 + r1 - u1, Vector3.right); // right edge
            }
            Vector3 ue = Up(n - 1) * (thickness * 0.5f);
            FlatQuad(mb, centres[n - 1] - Vector3.right * halfWidths[n - 1] - ue, centres[n - 1] - Vector3.right * halfWidths[n - 1] + ue,
                centres[n - 1] + Vector3.right * halfWidths[n - 1] + ue, centres[n - 1] + Vector3.right * halfWidths[n - 1] - ue, centres[n - 1] - centres[n - 2]);
        }

        GameObject DiverPart(string name, Transform parent, MeshBuilder mb, params Material[] mats)
        {
            Mesh mesh = SaveMesh("Diver/" + name, mb);
            var go = PrefabKit.New(name, parent);
            PrefabKit.AddMesh(go, mesh, mats);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        /// <summary>Creates a gear object at the world origin (rest space) and parents it to a bone without moving it.</summary>
        GameObject Gear(string name, Transform bone, MeshBuilder mb, params Material[] mats)
        {
            GameObject g = DiverPart(name, null, mb, mats);
            g.transform.SetParent(bone, true);
            return g;
        }

        // ------------------------------------------------------------------ the character prefab

        void BuildDiverPrefab(RuntimeAnimatorController controller)
        {
            DiverMats m = MakeDiverMaterials();
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(DiverFbxPath);
            var root = PrefabKit.New("diver_character");
            var pivot = PrefabKit.New("Pivot", root.transform);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "Model";
            model.transform.SetParent(pivot.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            var animator = model.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = controller;

            Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
            Vector3 hipsRest = Bone(HumanBodyBones.Hips).position;
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { smr.sharedMaterial = m.suit; smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; smr.updateWhenOffscreen = true; }

            // ---- head: mask, regulator, hose
            Transform head = Bone(HumanBodyBones.Head);
            {
                var mb = new MeshBuilder();
                mb.Submesh(0);
                mb.Tube(RoundedRect(new Vector3(0f, 1.700f, 0f), 0.094f, 0.043f, 0.024f, 0.172f, 5), _ => 0.011f, 8, false, false);
                mb.Tube(RoundedRect(new Vector3(0f, 1.700f, 0f), 0.088f, 0.039f, 0.022f, 0.150f, 5), _ => 0.008f, 8, false, false);
                mb.Tube(LoopXZ(new Vector3(0f, 1.704f, 0.035f), 0.106f, 0.129f, 28), _ => 0.0065f, 6, false, false);
                mb.Box(new Vector3(0f, 1.655f, 0.166f), new Vector3(0.05f, 0.03f, 0.03f));
                mb.Submesh(1);
                mb.Box(new Vector3(0f, 1.700f, 0.177f), new Vector3(0.178f, 0.078f, 0.007f));
                Gear("diver_mask", head, mb, m.rubber, m.glass);
            }
            {
                var mb = new MeshBuilder();
                mb.Submesh(0);
                CylAlong(mb, new Vector3(0f, 1.593f, 0.150f), new Vector3(0f, 1.593f, 0.185f), 0.016f, 10);
                CylAlong(mb, new Vector3(0f, 1.585f, 0.180f), new Vector3(0f, 1.585f, 0.213f), 0.034f, 14);
                mb.Tube(new List<Vector3> { new Vector3(0.015f, 1.665f, -0.207f), new Vector3(0.115f, 1.700f, -0.215f), new Vector3(0.168f, 1.660f, -0.070f), new Vector3(0.130f, 1.600f, 0.090f), new Vector3(0.050f, 1.585f, 0.165f) }, _ => 0.011f, 8);
                mb.Submesh(1);
                CylAlong(mb, new Vector3(0f, 1.585f, 0.213f), new Vector3(0f, 1.585f, 0.222f), 0.026f, 14);
                Gear("diver_regulator", head, mb, m.rubber, m.accent);
            }

            // ---- torso: tank, back plate, straps, cummerbund, first stage
            Transform chest = Bone(HumanBodyBones.Chest);
            {
                var mb = new MeshBuilder();
                mb.Submesh(0);
                CylAlong(mb, new Vector3(0f, 0.99f, -0.207f), new Vector3(0f, 1.53f, -0.207f), 0.085f, 24, false);
                mb.Sphere(new Vector3(0f, 1.53f, -0.207f), new Vector3(0.085f, 0.07f, 0.085f), 8, 24);
                mb.Sphere(new Vector3(0f, 0.99f, -0.207f), new Vector3(0.085f, 0.035f, 0.085f), 6, 24);
                mb.Submesh(1);
                CylAlong(mb, new Vector3(0f, 1.20f, -0.207f), new Vector3(0f, 1.36f, -0.207f), 0.0868f, 24, false);
                mb.Submesh(2);
                CylAlong(mb, new Vector3(0f, 0.955f, -0.207f), new Vector3(0f, 1.0f, -0.207f), 0.092f, 24);
                mb.Box(new Vector3(0f, 1.34f, -0.125f), new Vector3(0.32f, 0.46f, 0.04f));
                mb.Submesh(3);
                CylAlong(mb, new Vector3(0f, 1.595f, -0.207f), new Vector3(0f, 1.64f, -0.207f), 0.022f, 12);
                mb.Box(new Vector3(0f, 1.665f, -0.207f), new Vector3(0.07f, 0.055f, 0.06f));
                mb.Box(new Vector3(0f, 1.672f, -0.245f), new Vector3(0.06f, 0.018f, 0.018f));
                Gear("diver_tank", chest, mb, m.tank, m.accent, m.rubber, m.brass);
            }
            {
                var mb = new MeshBuilder();
                mb.Submesh(0);
                foreach (float y in new[] { 1.17f, 1.47f })
                {
                    mb.Tube(Ring(new Vector3(0f, y, -0.207f), Vector3.up, 0.0885f, 24), _ => 0.0085f, 6, false, false);
                    mb.Box(new Vector3(0f, y, -0.124f), new Vector3(0.04f, 0.025f, 0.012f));
                }
                mb.Submesh(1);
                foreach (float sx in new[] { -1f, 1f })
                    mb.Tube(new List<Vector3>
                    {
                        new Vector3(sx * 0.105f, 1.50f, -0.118f), new Vector3(sx * 0.115f, 1.57f, -0.040f), new Vector3(sx * 0.120f, 1.575f, 0.040f),
                        new Vector3(sx * 0.122f, 1.51f, 0.140f), new Vector3(sx * 0.130f, 1.33f, 0.168f), new Vector3(sx * 0.140f, 1.16f, 0.160f),
                    }, _ => 0.0155f, 8);
                Gear("diver_bcd_straps", chest, mb, m.metal, m.accent);
            }
            {
                var mb = new MeshBuilder();
                mb.Submesh(0);
                mb.Tube(LoopXZ(new Vector3(0f, 1.10f, 0.048f), 0.157f, 0.110f, 28), _ => 0.026f, 8, false, false);
                Gear("diver_cummerbund", Bone(HumanBodyBones.Spine), mb, m.accent);
            }

            // ---- feet: fins (only worn in the water)
            var finObjects = new List<GameObject>();
            foreach (bool left in new[] { true, false })
            {
                Transform foot = Bone(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                float sx = left ? -1f : 1f;
                float cx = sx * 0.126f;
                var mb = new MeshBuilder();
                mb.Submesh(0);
                mb.Box(new Vector3(cx, 0.052f, 0.185f), new Vector3(0.158f, 0.100f, 0.230f));
                mb.Box(new Vector3(cx, 0.095f, 0.055f), new Vector3(0.150f, 0.016f, 0.200f));
                mb.Submesh(1);
                var centres = new List<Vector3>(); var halfW = new List<float>();
                float[] zs = { 0.30f, 0.42f, 0.55f, 0.68f, 0.80f };
                float[] ys = { 0.040f, 0.028f, 0.008f, -0.020f, -0.055f };
                float[] ws = { 0.060f, 0.072f, 0.092f, 0.108f, 0.112f };
                for (int i = 0; i < zs.Length; i++) { centres.Add(new Vector3(cx, ys[i], zs[i])); halfW.Add(ws[i]); }
                // slab() assumes the blade is centred on x = 0, so build it there and move it
                int s = mb.VertexCount;
                var c0 = centres.Select(c => new Vector3(0f, c.y, c.z)).ToList();
                Slab(mb, c0, halfW, 0.014f);
                mb.Offset(new Vector3(cx, 0f, 0f), s);
                finObjects.Add(Gear(left ? "diver_fin_L" : "diver_fin_R", foot, mb, m.rubber, m.accent));
            }

            // ---- left wrist: dive computer
            {
                Transform arm = Bone(HumanBodyBones.LeftLowerArm);
                var mb = new MeshBuilder();
                mb.Submesh(0);
                mb.Box(new Vector3(-0.585f, 1.4885f, -0.012f), new Vector3(0.052f, 0.026f, 0.068f));
                mb.Tube(Ring(new Vector3(-0.585f, 1.43f, -0.014f), Vector3.right, 0.056f, 22), _ => 0.011f, 6, false, false);
                mb.Submesh(1);
                mb.Box(new Vector3(-0.585f, 1.5025f, -0.012f), new Vector3(0.038f, 0.004f, 0.050f));
                Gear("diver_computer", arm, mb, m.rubber, m.screen);
            }

            // ---- sockets and tool props
            Transform rightHand = Bone(HumanBodyBones.RightHand);
            Transform leftHand = Bone(HumanBodyBones.LeftHand);
            var rSocket = PrefabKit.New("Socket_RightHand", null, new Vector3(0.700f, 1.412f, 0f), Quaternion.LookRotation(Vector3.right, Vector3.up));
            rSocket.transform.SetParent(rightHand, true);
            var lSocket = PrefabKit.New("Socket_LeftHand", null, new Vector3(-0.700f, 1.412f, 0f), Quaternion.LookRotation(Vector3.left, Vector3.up));
            lSocket.transform.SetParent(leftHand, true);
            var mouth = PrefabKit.New("Socket_Mouth", null, new Vector3(0f, 1.590f, 0.190f));
            mouth.transform.SetParent(head, true);
            var torch = PrefabKit.New("Socket_Torch", null, new Vector3(0.085f, 1.790f, 0.075f));
            torch.transform.SetParent(head, true);

            var props = new GameObject[4];
            var muzzles = new Transform[4];
            Transform skimGrip;
            BuildDiverProps(rSocket.transform, m, props, muzzles, out skimGrip);

            var carry = PrefabKit.New("CarryAnchor", pivot.transform, new Vector3(0f, 0.93f, 0.12f));

            // ---- model placement: the hips sit on the pivot
            model.transform.localPosition = -hipsRest;

            var avatar = model.AddComponent<DiverAvatar>();
            PrefabKit.SetRef(avatar, "animator", animator);
            PrefabKit.SetRef(avatar, "pivot", pivot.transform);
            PrefabKit.SetRef(avatar, "carryAnchor", carry.transform);
            PrefabKit.SetRefs(avatar, "toolProps", props.Cast<UnityEngine.Object>().ToList());
            PrefabKit.SetRefs(avatar, "toolMuzzles", muzzles.Cast<UnityEngine.Object>().ToList());
            PrefabKit.SetRef(avatar, "skimmerFrontGrip", skimGrip);
            PrefabKit.SetRef(avatar, "mouthSocket", mouth.transform);
            PrefabKit.SetRef(avatar, "torchSocket", torch.transform);
            PrefabKit.SetRefs(avatar, "fins", finObjects.Cast<UnityEngine.Object>().ToList());

            P[DiverPrefabKey] = AssetUtil.SavePrefab(root, Paths.Prefabs + "/Diver/" + DiverPrefabKey + ".prefab");
        }

        // ------------------------------------------------------------------ tool props (local space: +Z forward / tip, +Y up, origin at the grip)

        static void CylZ(MeshBuilder mb, float z0, float z1, float r, Vector3? offset = null, int seg = 14)
        {
            Vector3 o = offset ?? Vector3.zero;
            CylAlong(mb, o + new Vector3(0f, 0f, z0), o + new Vector3(0f, 0f, z1), r, seg);
        }

        void BuildDiverProps(Transform socket, DiverMats m, GameObject[] props, Transform[] muzzles, out Transform skimmerGrip)
        {
            skimmerGrip = null;
            GameObject Prop(string name) { var g = PrefabKit.New(name, socket); g.SetActive(false); return g; }
            Transform Muzzle(GameObject prop, Vector3 at) => PrefabKit.New("Muzzle", prop.transform, at).transform;

            // 0 - hand scanner (Grabber & Scanner tool, shown while scanning)
            {
                var g = Prop("Prop_Scanner");
                var mb = new MeshBuilder();
                mb.Submesh(0);
                CylZ(mb, -0.05f, 0.14f, 0.030f);
                mb.Box(new Vector3(0f, -0.045f, 0.02f), new Vector3(0.03f, 0.07f, 0.035f));
                mb.Submesh(1);
                CylZ(mb, 0.14f, 0.165f, 0.036f);
                mb.Submesh(2);
                mb.Box(new Vector3(0f, 0.0315f, 0.035f), new Vector3(0.05f, 0.005f, 0.075f));
                mb.Tube(Ring(new Vector3(0f, 0f, 0.115f), Vector3.forward, 0.046f, 24), _ => 0.0035f, 6, false, false);
                DiverPart("diver_prop_scanner", g.transform, mb, m.rubber, m.accent, m.screen);
                props[0] = g; muzzles[0] = Muzzle(g, new Vector3(0f, 0f, 0.17f));
            }
            // 1 - line cutter
            {
                var g = Prop("Prop_Cutter");
                var mb = new MeshBuilder();
                mb.Submesh(0);
                CylZ(mb, -0.07f, 0.065f, 0.018f);
                mb.Submesh(1);
                mb.Box(new Vector3(0f, 0.012f, 0.085f), new Vector3(0.014f, 0.05f, 0.026f));
                var hook = new List<Vector3>();
                for (int i = 0; i <= 14; i++)
                {
                    float a = Mathf.Lerp(-100f, 150f, i / 14f) * Mathf.Deg2Rad;
                    hook.Add(new Vector3(0f, 0.045f + Mathf.Sin(a) * 0.038f, 0.115f + Mathf.Cos(a) * 0.038f));
                }
                mb.Tube(hook, t => Mathf.Lerp(0.0065f, 0.003f, t), 6);
                DiverPart("diver_prop_cutter", g.transform, mb, m.accent, m.steel);
                props[1] = g; muzzles[1] = Muzzle(g, hook[hook.Count - 1]);
            }
            // 2 - sealant gun
            {
                var g = Prop("Prop_Sealant");
                var mb = new MeshBuilder();
                mb.Submesh(0);
                CylZ(mb, -0.03f, 0.19f, 0.027f);
                mb.Box(new Vector3(0f, -0.05f, 0.005f), new Vector3(0.032f, 0.105f, 0.042f));
                mb.Submesh(1);
                CylZ(mb, 0.0f, 0.14f, 0.019f, new Vector3(0f, 0.037f, 0f));
                mb.Submesh(2);
                var cone = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.021f, 0f), new Vector2(0.009f, 0.055f), new Vector2(0f, 0.055f) };
                int s = mb.VertexCount;
                mb.Lathe(cone, 14, 40f);
                mb.Transform(Matrix4x4.TRS(new Vector3(0f, 0f, 0.19f), Quaternion.Euler(90f, 0f, 0f), Vector3.one), s);
                DiverPart("diver_prop_sealant", g.transform, mb, m.rubber, m.green, m.steel);
                props[2] = g; muzzles[2] = Muzzle(g, new Vector3(0f, 0f, 0.25f));
            }
            // 3 - sorbent skimmer (two-handed wand)
            {
                var g = Prop("Prop_Skimmer");
                var mb = new MeshBuilder();
                mb.Submesh(0);
                CylZ(mb, -0.16f, 0.86f, 0.012f);
                mb.Submesh(1);
                CylZ(mb, -0.12f, 0.06f, 0.0175f);
                CylZ(mb, 0.40f, 0.56f, 0.0175f);
                mb.Submesh(2);
                mb.Box(new Vector3(0f, 0f, 0.96f), new Vector3(0.32f, 0.04f, 0.22f));
                mb.Submesh(3);
                mb.Box(new Vector3(0f, 0f, 0.855f), new Vector3(0.335f, 0.024f, 0.018f));
                DiverPart("diver_prop_skimmer", g.transform, mb, m.accent, m.rubber, m.orange, m.metal);
                props[3] = g; muzzles[3] = Muzzle(g, new Vector3(0f, 0f, 1.07f));
                skimmerGrip = PrefabKit.New("FrontGrip", g.transform, new Vector3(0f, 0f, 0.48f)).transform;
            }
        }
    }
}
#endif
