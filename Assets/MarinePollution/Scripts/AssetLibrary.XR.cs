#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>
    /// The VR hands: black dive gloves with a glowing blue trim, built from code like the rest of the project's props. Each hand is a palm,
    /// a cuff and four fingers + a thumb of three bones each, so <see cref="XRHandPose"/> can close them from the grip and trigger.
    /// Model space: fingers along +Z, the back of the hand along +Y, the palm faces -Y. The "Model" child turns that into controller space
    /// (palm facing the other hand, thumb up), where +Z is the way the controller points.
    /// </summary>
    public sealed partial class AssetLibrary
    {
        public const string HandPrefabLeft = "xr_hand_left";
        public const string HandPrefabRight = "xr_hand_right";
        public const string TeleportReticleKey = "xr_teleport_reticle";
        public const string LineMaterialKey = "xr_line";

        // finger layout, index → little finger: x offset from the thumb side, radius, bone lengths
        static readonly float[] FingerX = { 0.0315f, 0.0105f, -0.0105f, -0.0315f };
        static readonly float[] FingerRadius = { 0.0094f, 0.0098f, 0.0092f, 0.0082f };
        static readonly float[][] FingerLen =
        {
            new[] { 0.040f, 0.025f, 0.021f },
            new[] { 0.044f, 0.028f, 0.022f },
            new[] { 0.041f, 0.026f, 0.021f },
            new[] { 0.032f, 0.020f, 0.019f },
        };
        static readonly string[] FingerNames = { "Index", "Middle", "Ring", "Pinky" };
        static readonly float[] ThumbLen = { 0.036f, 0.028f, 0.023f };
        static readonly float[] ThumbRadius = { 0.0105f, 0.0096f, 0.0088f };

        /// <summary>Unlit HDR colour (blooms); URP/Unlit keeps the trim glowing in the dark water without needing the emission keyword.</summary>
        static Material UnlitGlow(string name, Color hdr)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
            m.SetColor("_BaseColor", hdr);
            return Mats.Save(m);
        }

        public void BuildXRHands()
        {
            AssetUtil.Log("Building the VR gloves…");
            Material glove = Mats.LitOpaque("M_XRGlove", new Color(0.02f, 0.023f, 0.028f), 0.05f, 0.42f);
            Material trim = UnlitGlow("M_XRGloveTrim", new Color(0.12f, 0.72f, 2.6f, 1f));
            P[HandPrefabLeft] = BuildHand(false, glove, trim);
            P[HandPrefabRight] = BuildHand(true, glove, trim);
            BuildLineMaterial();
            BuildTeleportReticle();
        }

        /// <summary>
        /// The material of the ray and the teleport arc: a bright additive line, solid from the hand to the target and soft only across
        /// its width (the tool beam's sprite fades out at both ends, which made the arc vanish halfway). The toolkit tints it per state.
        /// </summary>
        void BuildLineMaterial()
        {
            Texture2D tex = AssetUtil.SavePng(ProceduralTextures.Make(4, 32, (u, v) =>
                new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v - 0.5f) * 2f), 0.55f))),
                Paths.Textures + "/Sprites/xr_line.png", TexSettings.Sprite(32));
            M[LineMaterialKey] = Mats.ParticleMat("M_XRLine", tex, new Color(1.5f, 1.5f, 1.5f, 1f), true, 0.05f, 0f);
        }

        // ------------------------------------------------------------------ segments

        static void FingerSegment(MeshBuilder mb, float len, float r0, float r1, bool strip)
        {
            mb.Submesh(0);
            var path = new List<Vector3> { Vector3.zero, new Vector3(0f, 0f, len * 0.5f), new Vector3(0f, 0f, len) };
            mb.Tube(path, t => Mathf.Lerp(r0, r1, t), 10, false, false);
            mb.Sphere(new Vector3(0f, 0f, len), new Vector3(r1, r1, r1), 6, 10);
            mb.Sphere(Vector3.zero, new Vector3(r0, r0, r0) * 0.985f, 6, 10);
            if (strip)
            {
                mb.Submesh(1);
                float rm = (r0 + r1) * 0.5f;
                mb.Box(new Vector3(0f, rm * 0.97f, len * 0.5f), new Vector3(0.0034f, 0.0016f, len * 0.84f));
            }
        }

        Mesh SaveSegment(string key, float len, float r0, float r1, bool strip)
        {
            var mb = new MeshBuilder();
            FingerSegment(mb, len, r0, r1, strip);
            return SaveMesh("XR/" + key, mb);
        }

        Mesh SavePalm(string key, float side)
        {
            var mb = new MeshBuilder();
            mb.Submesh(0);
            mb.Sphere(new Vector3(0f, 0f, 0.046f), new Vector3(0.047f, 0.0158f, 0.052f), 10, 20);       // palm
            mb.Sphere(new Vector3(side * 0.030f, -0.002f, 0.020f), new Vector3(0.020f, 0.013f, 0.026f), 7, 14); // thumb ball
            CylAlong(mb, new Vector3(0f, 0f, -0.060f), new Vector3(0f, 0f, 0.004f), 0.0335f, 22, true);          // cuff
            mb.Submesh(1);
            CylAlong(mb, new Vector3(0f, 0f, -0.050f), new Vector3(0f, 0f, -0.041f), 0.0350f, 22, false);        // cuff ring
            mb.Box(new Vector3(0.0165f, 0.0163f, 0.044f), new Vector3(0.0026f, 0.0016f, 0.074f));                // back rails
            mb.Box(new Vector3(-0.0165f, 0.0163f, 0.044f), new Vector3(0.0026f, 0.0016f, 0.074f));
            mb.Box(new Vector3(0f, 0.0156f, 0.0885f), new Vector3(0.071f, 0.0016f, 0.0036f));                    // knuckle bar
            return SaveMesh("XR/" + key, mb);
        }

        // ------------------------------------------------------------------ one hand

        GameObject BuildHand(bool right, Material glove, Material trim)
        {
            string tag = right ? "R" : "L";
            float thumbSide = right ? -1f : 1f;         // palm down, fingers forward: the left thumb is on +X, the right thumb on -X
            var root = new GameObject(right ? "Right Hand" : "Left Hand");

            // controller space: palm toward the other hand, thumb up. Rotating the model about Z does that.
            var model = PrefabKit.New("Model", root.transform, new Vector3(0f, 0f, -0.045f), Quaternion.Euler(0f, 0f, right ? -90f : 90f));

            var palm = PrefabKit.New("Palm", model.transform);
            PrefabKit.AddMesh(palm, SavePalm("hand_palm_" + tag, thumbSide), glove, trim);

            var chains = new Transform[5][];
            for (int f = 0; f < 4; f++)
            {
                chains[f] = new Transform[3];
                Transform parent = model.transform;
                for (int j = 0; j < 3; j++)
                {
                    Vector3 pos = j == 0 ? new Vector3(thumbSide * FingerX[f], 0.0015f, 0.0925f) : new Vector3(0f, 0f, FingerLen[f][j - 1]);
                    var bone = PrefabKit.New(FingerNames[f] + "_" + (j + 1), parent, pos);
                    float r0 = FingerRadius[f] * (j == 0 ? 1f : j == 1 ? 0.93f : 0.86f);
                    float r1 = FingerRadius[f] * (j == 0 ? 0.93f : j == 1 ? 0.86f : 0.78f);
                    var seg = PrefabKit.New("Segment", bone.transform);
                    PrefabKit.AddMesh(seg, SaveSegment($"hand_{FingerNames[f]}_{j + 1}_{tag}", FingerLen[f][j], r0, r1, true), glove, trim);
                    chains[f][j] = bone.transform;
                    parent = bone.transform;
                }
            }

            // thumb: leaves the thumb ball pointing forward and outward, bones share one local frame (X = flex axis, Y = swing axis)
            chains[4] = new Transform[3];
            Vector3 dir = new Vector3(thumbSide * 0.62f, -0.12f, 0.78f).normalized;
            Transform tp = model.transform;
            for (int j = 0; j < 3; j++)
            {
                Vector3 pos = j == 0 ? new Vector3(thumbSide * 0.034f, -0.002f, 0.022f) : new Vector3(0f, 0f, ThumbLen[j - 1]);
                Quaternion rot = j == 0 ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
                var bone = PrefabKit.New("Thumb_" + (j + 1), tp, pos, rot);
                float r0 = ThumbRadius[j];
                float r1 = j < 2 ? ThumbRadius[j + 1] : ThumbRadius[2] * 0.88f;
                var seg = PrefabKit.New("Segment", bone.transform);
                PrefabKit.AddMesh(seg, SaveSegment($"hand_Thumb_{j + 1}_{tag}", ThumbLen[j], r0, r1, true), glove, trim);
                chains[4][j] = bone.transform;
                tp = bone.transform;
            }

            var pose = root.AddComponent<XRHandPose>();
            pose.SetBones(chains[0], chains[1], chains[2], chains[3], chains[4], right ? 1f : -1f);

            string path = Paths.Prefabs + "/XR/" + root.name.Replace(' ', '_') + ".prefab";
            return AssetUtil.SavePrefab(root, path);
        }

        // ------------------------------------------------------------------ teleport target marker

        void BuildTeleportReticle()
        {
            // The green landing area, flat on the ground (normal +Y; the toolkit turns the object so +Y follows the surface normal, so it lies
            // flat on sand and on the deck alike): a bright ring, a soft translucent disc inside it and a centre dot. It is real geometry,
            // not a picture, because a texture blurs to a flat patch when it is seen from far away at a low angle. The strength of each part
            // rides in the vertex colours of an additive, HDR-green material (so it blooms). The soft distance is tiny so the marker is not
            // faded away where it touches the ground.
            Material marker = Mats.ParticleMat("M_XRTeleportReticle", null, new Color(0.3f, 1.9f, 0.6f, 1f), true, 0.01f, 0f);

            var mb = new MeshBuilder();
            mb.Submesh(0);
            const int n = 64;
            // 7 cm above the surface: the rendered sand differs a little from the collider surface the marker is placed on, and from
            // a low viewing angle a marker that hugs the ground would be half buried
            const float h = 0.07f;
            Vector2 Radial(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f + new Vector2(0.5f, 0.5f);

            // soft disc: strongest in the middle, faint at the rim
            mb.VertexColor = new Color(1f, 1f, 1f, 0.5f);
            int centre = mb.Add(new Vector3(0f, h, 0f), Vector3.up, new Vector2(0.5f, 0.5f));
            mb.VertexColor = new Color(1f, 1f, 1f, 0.16f);
            int rim = mb.VertexCount;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                mb.Add(new Vector3(Mathf.Cos(a) * 0.47f, h, Mathf.Sin(a) * 0.47f), Vector3.up, Radial(a));
            }
            for (int i = 0; i < n; i++) mb.Tri(centre, rim + (i + 1) % n, rim + i);

            // bright ring around it (8 cm wide)
            mb.VertexColor = Color.white;
            int ring = mb.VertexCount;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f, c = Mathf.Cos(a), s = Mathf.Sin(a);
                mb.Add(new Vector3(c * 0.47f, h + 0.001f, s * 0.47f), Vector3.up, Radial(a));
                mb.Add(new Vector3(c * 0.56f, h + 0.001f, s * 0.56f), Vector3.up, Radial(a));
            }
            for (int i = 0; i < n; i++)
            {
                int a0 = ring + i * 2, a1 = ring + (i + 1) % n * 2;
                mb.Quad(a0, a0 + 1, a1 + 1, a1);
            }

            // centre dot
            mb.VertexColor = new Color(1f, 1f, 1f, 0.95f);
            int dot = mb.Add(new Vector3(0f, h + 0.001f, 0f), Vector3.up, new Vector2(0.5f, 0.5f));
            int dotRim = mb.VertexCount;
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2f;
                mb.Add(new Vector3(Mathf.Cos(a) * 0.07f, h + 0.001f, Mathf.Sin(a) * 0.07f), Vector3.up, Radial(a));
            }
            for (int i = 0; i < 24; i++) mb.Tri(dot, dotRim + (i + 1) % 24, dotRim + i);

            Mesh mesh = SaveMesh("XR/teleport_reticle", mb);
            var go = new GameObject("Teleport Reticle");
            PrefabKit.AddMesh(go, mesh, marker);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            P[TeleportReticleKey] = AssetUtil.SavePrefab(go, Paths.Prefabs + "/XR/Teleport_Reticle.prefab");
        }
    }
}
#endif
