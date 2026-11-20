#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>One authored animation: a pose function over time plus how it is played.</summary>
    public sealed class DiverClipDef
    {
        public string name;
        public float duration;
        public bool loop;
        /// <summary>True for clips authored in the "swim frame": the body stays upright in the clip and +Y is the swim direction; the avatar tilts the whole model along the aim at run time.</summary>
        public bool water;
        public Func<float, DiverPose> poseAt;
        public DiverClipDef(string name, float duration, bool loop, bool water, Func<float, DiverPose> poseAt)
        { this.name = name; this.duration = duration; this.loop = loop; this.water = water; this.poseAt = poseAt; }
    }

    /// <summary>
    /// The diver's animation set, authored as parametric poses on the humanoid rig (see <see cref="DiverPoseRig"/>).
    /// Deck clips are authored upright. Water clips are authored in the "swim frame": the body stays upright in the clip with +Y
    /// pointing where the diver swims and +Z towards the belly; the avatar rotates the whole model along the aim direction at run time.
    /// Upper-body action clips (Act_*) are played on a masked layer, so only their arms and hands matter.
    /// </summary>
    public static class DiverClipLibrary
    {
        const float TwoPi = Mathf.PI * 2f;
        const DiverSide L = DiverSide.L;
        const DiverSide R = DiverSide.R;

        static float S(float t, float period, float phase = 0f) => Mathf.Sin((t / period + phase) * TwoPi);
        static float C(float t, float period, float phase = 0f) => Mathf.Cos((t / period + phase) * TwoPi);
        static float Smooth(float a, float b, float t) { float k = Mathf.Clamp01((t - a) / (b - a)); return k * k * (3f - 2f * k); }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Thigh direction for the left leg: forward angle (towards +Z) and outward angle (away from the body).</summary>
        static Vector3 Thigh(float forwardDeg, float outDeg = 4f)
        {
            float a = forwardDeg * Mathf.Deg2Rad, o = outDeg * Mathf.Deg2Rad;
            return new Vector3(-Mathf.Sin(o), -Mathf.Cos(a), Mathf.Sin(a));
        }

        /// <summary>Arm hanging from the shoulder and swung forward by <paramref name="forwardDeg"/> (left arm convention).</summary>
        static Vector3 ArmSwing(float forwardDeg, float outDeg = 7f)
        {
            float a = forwardDeg * Mathf.Deg2Rad, o = outDeg * Mathf.Deg2Rad;
            return new Vector3(-Mathf.Sin(o), -Mathf.Cos(a), Mathf.Sin(a));
        }

        public static List<DiverClipDef> Build(DiverPoseRig rig)
        {
            DiverPose P() => new DiverPose(rig);
            var defs = new List<DiverClipDef>();

            // ================================================================== poses reused by several clips
            DiverPose Stand() => P().Hips(V(0, -0.008f, 0)).Torso(2f).Head(2f)
                .Arm(L, ArmSwing(0), 0, 14f).Arm(R, ArmSwing(0), 0, 14f)
                .Leg(L, Thigh(2), 0, 3f, 0f).Leg(R, Thigh(-1), 0, 6f, 0f).Grip(L, 0.25f, 0.2f).Grip(R, 0.25f, 0.2f);

            DiverPose Crouch(float depth) => P().Hips(V(0, -0.34f * depth, 0.02f * depth), 18f * depth).Torso(28f * depth).Head(-22f * depth)
                .Arm(L, V(-0.10f, -0.5f, -0.85f), 0, 20f * depth).Arm(R, V(-0.10f, -0.5f, -0.85f), 0, 20f * depth)
                .Leg(L, Thigh(70f * depth, 5), 0, 105f * depth, 0f).Leg(R, Thigh(70f * depth, 5), 0, 105f * depth, 0f)
                .Grip(L, 0.3f).Grip(R, 0.3f);

            DiverPose Extend() => P().Hips(V(0, 0.02f, 0)).Torso(-4f).Head(-8f)
                .Arm(L, V(-0.20f, 0.95f, 0.30f), 0, 8f).Arm(R, V(-0.20f, 0.95f, 0.30f), 0, 8f)
                .Leg(L, Thigh(2, 4), 0, 3f, 38f).Leg(R, Thigh(-4, 4), 0, 6f, 38f).Grip(L, 0.2f).Grip(R, 0.2f);

            DiverPose Streamlined(float sway = 0f) => P().Torso(-6f + 0.8f * sway).Head(-12f + sway)
                .Arm(L, V(-0.07f, 1f, 0.12f), 0, 4f).Arm(R, V(-0.07f, 1f, 0.12f), 0, 4f)
                .Leg(L, Thigh(0, 1), 0, 0, 55f).Leg(R, Thigh(0, 1), 0, 0, 55f).Grip(L, 0.1f).Grip(R, 0.1f);

            // ================================================================== boat deck
            defs.Add(new DiverClipDef("Deck_Idle", 4f, true, false, t =>
            {
                float br = S(t, 4f), sh = S(t, 4f, 0.25f);
                return P().Hips(V(0.012f * sh, -0.008f + 0.004f * br, 0), 0, 1.5f * sh, 1.2f * sh)
                    .Torso(2f + 0.8f * br, 1.5f * sh, 1f * sh).Head(3f - br, 4f * S(t, 4f, 0.6f))
                    .Arm(L, ArmSwing(0), 0, 14f + 3f * br).Arm(R, ArmSwing(0), 0, 14f + 3f * br + 2f * sh)
                    .Leg(L, Thigh(2), 0, 3f, 0f).Leg(R, Thigh(-1), 0, 7f + 4f * sh, 0f)
                    .Grip(L, 0.25f, 0.2f).Grip(R, 0.25f, 0.2f);
            }));

            defs.Add(new DiverClipDef("Deck_Walk", 1f, true, false, t =>
            {
                float aL = 24f * S(t, 1f), aR = -aL;
                float kL = 8f + 40f * Mathf.Pow(Mathf.Max(0f, C(t, 1f)), 1.5f);
                float kR = 8f + 40f * Mathf.Pow(Mathf.Max(0f, -C(t, 1f)), 1.5f);
                float bob = 0.022f * C(t, 0.5f) - 0.03f;
                float bL = -20f * S(t, 1f), bR = 20f * S(t, 1f);
                float ankL = Mathf.Clamp(aL - kL, -20f, 30f) + 16f * Mathf.Clamp01(-aL / 24f);
                float ankR = Mathf.Clamp(aR - kR, -20f, 30f) + 16f * Mathf.Clamp01(-aR / 24f);
                return P().Hips(V(0.012f * S(t, 1f), bob, 0), 2f, 6f * S(t, 1f), 2.5f * C(t, 0.5f))
                    .Torso(3f, 2f * S(t, 1f), -8f * S(t, 1f)).Head(1f, 4f * S(t, 1f))
                    .Arm(L, ArmSwing(bL), 0, 22f + 8f * S(t, 1f)).Arm(R, ArmSwing(bR), 0, 22f - 8f * S(t, 1f))
                    .Leg(L, Thigh(aL), 0, kL, ankL).Leg(R, Thigh(aR), 0, kR, ankR)
                    .Grip(L, 0.3f, 0.2f).Grip(R, 0.3f, 0.2f);
            }));

            defs.Add(new DiverClipDef("Deck_Run", 0.68f, true, false, t =>
            {
                const float p = 0.68f;
                float aL = 40f * S(t, p), aR = -aL;
                float kL = 18f + 85f * Mathf.Pow(Mathf.Max(0f, C(t, p)), 1.2f);
                float kR = 18f + 85f * Mathf.Pow(Mathf.Max(0f, -C(t, p)), 1.2f);
                float bob = 0.035f * C(t, p / 2f) - 0.05f;
                float bL = -38f * S(t, p), bR = 38f * S(t, p);
                float ankL = Mathf.Clamp(aL - kL, -25f, 35f) + 14f * Mathf.Clamp01(-aL / 40f);
                float ankR = Mathf.Clamp(aR - kR, -25f, 35f) + 14f * Mathf.Clamp01(-aR / 40f);
                return P().Hips(V(0.01f * S(t, p), bob, 0.01f), 9f, 8f * S(t, p), 3f * C(t, p / 2f))
                    .Torso(10f, 2f * S(t, p), -12f * S(t, p)).Head(-6f, 5f * S(t, p))
                    .Arm(L, ArmSwing(bL, 9f), 0, 88f + 12f * S(t, p)).Arm(R, ArmSwing(bR, 9f), 0, 88f - 12f * S(t, p))
                    .Leg(L, Thigh(aL), 0, kL, ankL).Leg(R, Thigh(aR), 0, kR, ankR)
                    .Grip(L, 0.7f, 0.4f).Grip(R, 0.7f, 0.4f);
            }));

            defs.Add(new DiverClipDef("Deck_JumpStart", 0.4f, false, false, t =>
                t < 0.2f ? DiverPose.Lerp(Stand(), Crouch(0.9f), Smooth(0f, 0.2f, t)) : DiverPose.Lerp(Crouch(0.9f), Extend(), Smooth(0.2f, 0.4f, t))));

            DiverPose Air(float sw) => P().Hips(V(0, 0.015f, 0), 4f).Torso(2f).Head(-4f)
                .Arm(L, V(-0.35f, 0.7f, 0.4f + 0.1f * sw), 0, 18f).Arm(R, V(-0.35f, 0.7f, 0.4f - 0.1f * sw), 0, 18f)
                .Leg(L, Thigh(16f + 6f * sw), 0, 32f, 24f).Leg(R, Thigh(-8f - 4f * sw), 0, 42f, 28f)
                .Grip(L, 0.35f).Grip(R, 0.35f);
            defs.Add(new DiverClipDef("Deck_JumpAir", 1.2f, true, false, t => Air(S(t, 1.2f))));

            defs.Add(new DiverClipDef("Deck_Land", 0.35f, false, false, t =>
                t < 0.12f ? DiverPose.Lerp(Air(0f), Crouch(0.7f), Smooth(0f, 0.12f, t)) : DiverPose.Lerp(Crouch(0.7f), Stand(), Smooth(0.12f, 0.35f, t))));

            defs.Add(new DiverClipDef("Deck_DiveStart", 0.45f, false, false, t =>
            {
                DiverPose wind = Crouch(1.0f);
                wind.hipsPos += V(0, 0, -0.03f);
                return t < 0.2f ? DiverPose.Lerp(Stand(), wind, Smooth(0f, 0.2f, t)) : DiverPose.Lerp(wind, Streamlined(), Smooth(0.2f, 0.45f, t));
            }));

            defs.Add(new DiverClipDef("Deck_DiveAir", 1f, true, false, t => Streamlined(S(t, 1f))));

            // ================================================================== water (swim frame: +Y ahead, +Z belly)
            DiverPose Hover(float t, float calm)
            {
                float br = S(t, 4f), kick = S(t, 2f);
                return P().Hips(V(0, 0.012f * br * calm, 0), 0, 2f * kick * calm).Torso(-6f + 1.2f * br, 1.0f * kick * calm).Head(-46f + 1.5f * br)
                    .Arm(L, V(-0.20f, -0.95f, 0.22f), 0, 20f + 3f * br, 0f, V(0, 0, 8f * S(t, 2f))).Arm(R, V(-0.20f, -0.95f, 0.22f), 0, 20f + 3f * br, 0f, V(0, 0, 8f * S(t, 2f, 0.5f)))
                    .Leg(L, Thigh(6f * kick * calm - 4f, 5f), 0, 38f + 6f * S(t, 2f, 0.25f), 42f).Leg(R, Thigh(-6f * kick * calm - 2f, 7f), 0, 46f - 6f * S(t, 2f, 0.25f), 46f)
                    .Grip(L, 0.2f, 0.1f).Grip(R, 0.2f, 0.1f);
            }
            defs.Add(new DiverClipDef("Swim_Idle", 4f, true, true, t => Hover(t, 1f)));

            defs.Add(new DiverClipDef("Swim_Forward", 0.9f, true, true, t =>
            {
                const float p = 0.9f;
                float aL = 18f * S(t, p), aR = -aL;
                float kL = 22f - 18f * C(t, p), kR = 22f + 18f * C(t, p);
                return P().Hips(V(0, 0.008f * C(t, p / 2f), 0), 0, 3f * S(t, p), 2f * S(t, p)).Torso(-5f, 0f, -3f * S(t, p)).Head(-52f, 2f * S(t, p))
                    .Arm(L, V(-0.14f, -1f, 0.12f), 0, 6f, 0f, V(0, 0, 6f * S(t, p))).Arm(R, V(-0.14f, -1f, 0.12f), 0, 6f, 0f, V(0, 0, 6f * S(t, p, 0.5f)))
                    .Leg(L, Thigh(aL, 3), 0, kL, 48f + 6f * S(t, p, 0.2f)).Leg(R, Thigh(aR, 3), 0, kR, 48f + 6f * S(t, p, 0.7f))
                    .Grip(L, 0.15f).Grip(R, 0.15f);
            }));

            defs.Add(new DiverClipDef("Swim_Back", 1.6f, true, true, t =>
            {
                const float p = 1.6f;
                float sc = S(t, p);
                return P().Hips(V(0, 0.01f * C(t, p), 0), 0, 1.5f * sc).Torso(3f).Head(-40f)
                    .Arm(L, V(-0.85f, -0.32f, 0.26f), 0, 32f + 24f * sc, 18f * C(t, p)).Arm(R, V(-0.85f, -0.32f, 0.26f), 0, 32f - 24f * sc, -18f * C(t, p))
                    .Leg(L, Thigh(8f * S(t, p / 2f), 6), 0, 26f + 8f * C(t, p / 2f), 40f).Leg(R, Thigh(-8f * S(t, p / 2f), 6), 0, 26f - 8f * C(t, p / 2f), 40f)
                    .Grip(L, 0.1f).Grip(R, 0.1f);
            }));

            DiverPose StrafeRight(float t)
            {
                const float p = 1.2f;
                float sc = S(t, p);
                return P().Hips(V(0, 0.008f * C(t, p), 0), 0, -4f, 4f).Torso(-4f, 3f, 5f).Head(-44f, 8f)
                    .Arm(R, V(-0.92f, 0.18f, 0.30f), 0, 14f + 12f * sc, 24f * C(t, p)).Arm(L, V(-0.12f, -1f, 0.10f), 0, 10f)
                    .Leg(R, Thigh(6f, 22f + 8f * sc), 0, 30f, 44f).Leg(L, Thigh(-4f, 6f - 3f * sc), 0, 36f, 46f)
                    .Grip(L, 0.15f).Grip(R, 0.15f);
            }
            defs.Add(new DiverClipDef("Swim_StrafeRight", 1.2f, true, true, StrafeRight));
            defs.Add(new DiverClipDef("Swim_StrafeLeft", 1.2f, true, true, t => StrafeRight(t).Mirrored()));

            defs.Add(new DiverClipDef("Swim_Ascend", 0.7f, true, true, t =>
            {
                const float p = 0.7f;
                float aL = 26f * S(t, p), aR = -aL;
                return P().Hips(V(0, 0.01f * C(t, p / 2f), 0), 0, 2f * S(t, p)).Torso(-3f).Head(-44f)
                    .Arm(L, V(-0.45f, -0.82f, -0.18f), 0, 10f).Arm(R, V(-0.45f, -0.82f, -0.18f), 0, 10f)
                    .Leg(L, Thigh(aL, 4), 0, 28f - 24f * C(t, p), 52f).Leg(R, Thigh(aR, 4), 0, 28f + 24f * C(t, p), 52f)
                    .Grip(L, 0.1f).Grip(R, 0.1f);
            }));

            defs.Add(new DiverClipDef("Swim_Descend", 1.4f, true, true, t =>
            {
                const float p = 1.4f;
                float aL = 11f * S(t, p), aR = -aL;
                return P().Hips(V(0, 0.01f * C(t, p), 0), 0, 1.5f * S(t, p)).Torso(-2f).Head(-10f)
                    .Arm(L, V(-0.13f, 0.95f, 0.25f), 0, 8f).Arm(R, V(-0.13f, 0.95f, 0.25f), 0, 8f)
                    .Leg(L, Thigh(aL, 4), 0, 30f - 8f * C(t, p), 45f).Leg(R, Thigh(aR, 4), 0, 30f + 8f * C(t, p), 45f)
                    .Grip(L, 0.15f).Grip(R, 0.15f);
            }));

            DiverPose TurnRight(float t)
            {
                const float p = 1.3f;
                float sc = S(t, p);
                return P().Hips(V(0, 0.01f * C(t, p), 0), 0, 4f).Torso(-5f, 0f, 8f).Head(-44f, 24f)
                    .Arm(R, V(-0.70f, -0.55f, 0.25f), 0, 35f + 20f * sc, 14f * C(t, p)).Arm(L, V(-0.55f, 0.45f, 0.35f), 0, 40f - 15f * sc, -10f * C(t, p))
                    .Leg(R, Thigh(10f * sc, 16), 0, 34f, 44f).Leg(L, Thigh(-10f * sc, 5), 0, 42f, 46f)
                    .Grip(L, 0.15f).Grip(R, 0.15f);
            }
            defs.Add(new DiverClipDef("Swim_TurnRight", 1.3f, true, true, TurnRight));
            defs.Add(new DiverClipDef("Swim_TurnLeft", 1.3f, true, true, t => TurnRight(t).Mirrored()));

            defs.Add(new DiverClipDef("Swim_Entry", 0.85f, false, true, t => DiverPose.Lerp(Streamlined(), Hover(0f, 1f), Smooth(0.05f, 0.85f, t))));

            // ================================================================== upper-body actions (water frame; only arms and hands are used through the mask)
            DiverPose Upper(float t) => Hover(t, 0.4f);
            DiverPose CarryPose(float t) => Upper(0f)
                .Arm(L, V(-0.24f, 0.86f, 0.42f), -8f, 34f + 2f * S(t, 2f)).Arm(R, V(-0.24f, 0.86f, 0.42f), -8f, 34f + 2f * S(t, 2f, 0.3f))
                .Grip(L, 0.45f, 0.5f).Grip(R, 0.45f, 0.5f);
            DiverPose ReachOpen() => Upper(0f)
                .Arm(L, V(-0.12f, 0.98f, 0.18f), 0, 4f).Arm(R, V(-0.12f, 0.98f, 0.18f), 0, 4f).Grip(L, 0f, 0f).Grip(R, 0f, 0f);

            defs.Add(new DiverClipDef("Act_Carry", 2f, true, true, CarryPose));

            defs.Add(new DiverClipDef("Act_Grab", 0.55f, false, true, t =>
                t < 0.25f ? DiverPose.Lerp(Upper(0f), ReachOpen(), Smooth(0f, 0.25f, t)) : DiverPose.Lerp(ReachOpen(), CarryPose(0f), Smooth(0.25f, 0.55f, t))));

            defs.Add(new DiverClipDef("Act_Release", 0.6f, false, true, t =>
            {
                DiverPose push = Upper(0f).Arm(L, V(-0.14f, 0.97f, 0.20f), 0, 5f).Arm(R, V(-0.14f, 0.97f, 0.20f), 0, 5f).Grip(L, 0f, 0f).Grip(R, 0f, 0f);
                return t < 0.28f ? DiverPose.Lerp(CarryPose(0f), push, Smooth(0f, 0.28f, t)) : DiverPose.Lerp(push, Upper(0f), Smooth(0.28f, 0.6f, t));
            }));

            defs.Add(new DiverClipDef("Act_Scan", 1.6f, true, true, t =>
                Upper(0f)
                    .Arm(R, V(-0.18f, 0.93f, 0.33f), 0, 9f + 3f * S(t, 1.6f), 10f + 6f * S(t, 1.6f, 0.25f)).Grip(R, 0.6f, 0.4f)
                    .Arm(L, V(-0.50f, 0.25f, 0.78f), 0, 88f).Grip(L, 0.3f, 0.2f)));

            defs.Add(new DiverClipDef("Act_ReadyTool", 3f, true, true, t =>
                Upper(0f)
                    .Arm(R, V(-0.26f, 0.50f, 0.60f), 0, 60f + 2f * S(t, 3f)).Grip(R, 0.65f, 0.5f)));

            defs.Add(new DiverClipDef("Act_ReadySkimmer", 3f, true, true, t =>
                Upper(0f)
                    .Arm(R, V(-0.22f, 0.30f, 0.72f), 0, 70f + 2f * S(t, 3f)).Grip(R, 0.75f, 0.5f)
                    .Arm(L, V(-0.18f, 0.92f, 0.38f), 0, 22f).Grip(L, 0.75f, 0.5f)));

            defs.Add(new DiverClipDef("Act_Seal", 1.2f, true, true, t =>
                Upper(0f)
                    .Arm(R, V(-0.14f, 0.97f, 0.20f), 0, 7f + 1.2f * S(t, 0.3f), 8f).Grip(R, 0.85f, 0.5f)
                    .Arm(L, V(-0.30f, 0.78f, 0.52f), 0, 42f).Grip(L, 0.5f, 0.3f)));

            defs.Add(new DiverClipDef("Act_Skim", 2.4f, true, true, t =>
                Upper(0f)
                    .Arm(R, V(-0.22f + 0.10f * S(t, 2.4f), 0.30f, 0.72f + 0.08f * C(t, 2.4f)), 0, 70f).Grip(R, 0.75f, 0.5f)
                    .Arm(L, V(-0.18f + 0.18f * S(t, 2.4f), 0.92f, 0.38f), 0, 22f).Grip(L, 0.75f, 0.5f)));

            defs.Add(new DiverClipDef("Act_Cut", 0.9f, true, true, t =>
                Upper(0f)
                    .Arm(R, V(-0.16f, 0.95f, 0.28f), 0, 14f + 10f * S(t, 0.9f), 14f * S(t, 0.9f, 0.25f)).Grip(R, 0.5f + 0.4f * (0.5f + 0.5f * S(t, 0.9f)), 0.5f)));

            return defs;
        }

        /// <summary>Largest rotation difference (degrees) between the first and last pose of a looping clip, plus hips offset (cm).</summary>
        public static string LoopCheck(DiverClipDef d)
        {
            if (!d.loop) return "one-shot";
            DiverPose a = d.poseAt(0f), b = d.poseAt(d.duration);
            float worst = 0f;
            foreach (var k in a.D.Keys)
                if (b.D.TryGetValue(k, out var qb)) worst = Mathf.Max(worst, Quaternion.Angle(a.D[k], qb));
            float hips = (a.hipsPos - b.hipsPos).magnitude * 100f;
            return $"loop seam {worst:0.0} deg, hips {hips:0.0} cm";
        }
    }
}
#endif
