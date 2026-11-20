#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    public enum DiverSide { L, R }

    /// <summary>
    /// Forward-kinematics rig over the T-posed humanoid diver body. A pose is a set of rotation deltas, one per bone, expressed in the
    /// rest-aligned axes of the bone's parent (x right, y up, z forward at rest), so joints behave like real joints: the elbow hinges
    /// in the plane of the upper arm wherever the upper arm points. Poses are converted to Unity humanoid muscle curves, so the
    /// generated clips are ordinary humanoid .anim assets that work with Animator blend trees, avatar masks and IK.
    /// </summary>
    public sealed class DiverPoseRig
    {
        public readonly GameObject Root;
        public readonly Animator Anim;
        readonly Dictionary<Transform, Quaternion> restLocalRot = new Dictionary<Transform, Quaternion>();
        readonly Dictionary<Transform, Quaternion> restWorldRot = new Dictionary<Transform, Quaternion>();
        readonly Dictionary<Transform, Vector3> restLocalPos = new Dictionary<Transform, Vector3>();
        readonly Dictionary<HumanBodyBones, Vector3> restWorldPos = new Dictionary<HumanBodyBones, Vector3>();
        readonly HumanPoseHandler handler;

        public DiverPoseRig(GameObject instance)
        {
            Root = instance;
            Anim = instance.GetComponent<Animator>();
            if (Anim == null || Anim.avatar == null || !Anim.avatar.isHuman) throw new InvalidOperationException("The diver body needs a humanoid avatar");
            Anim.enabled = false;
            foreach (Transform t in instance.GetComponentsInChildren<Transform>(true))
            {
                restLocalRot[t] = t.localRotation;
                restWorldRot[t] = t.rotation;
                restLocalPos[t] = t.localPosition;
            }
            foreach (HumanBodyBones b in Enum.GetValues(typeof(HumanBodyBones)))
            {
                if (b == HumanBodyBones.LastBone) continue;
                Transform t = Anim.GetBoneTransform(b);
                if (t != null) restWorldPos[b] = t.position;
            }
            handler = new HumanPoseHandler(Anim.avatar, Anim.transform);
        }

        public Transform Bone(HumanBodyBones b) => Anim.GetBoneTransform(b);
        public Vector3 RestPos(HumanBodyBones b) => restWorldPos[b];
        public Vector3 RestDir(HumanBodyBones from, HumanBodyBones to) => (restWorldPos[to] - restWorldPos[from]).normalized;
        public float RestLength(HumanBodyBones from, HumanBodyBones to) => (restWorldPos[to] - restWorldPos[from]).magnitude;

        public void ResetPose()
        {
            foreach (var kv in restLocalRot) { kv.Key.localRotation = kv.Value; kv.Key.localPosition = restLocalPos[kv.Key]; }
        }

        /// <summary>Applies a rotation delta (rest-aligned character axes, relative to the parent's pose) to one bone.</summary>
        void SetDelta(Transform t, Quaternion delta)
        {
            Transform parent = t.parent;
            Quaternion p0 = parent != null && restWorldRot.TryGetValue(parent, out var q) ? q : Quaternion.identity;
            t.localRotation = Quaternion.Inverse(p0) * delta * restWorldRot[t];
        }

        public void Apply(DiverPose pose)
        {
            ResetPose();
            Transform hips = Bone(HumanBodyBones.Hips);
            hips.localPosition = restLocalPos[hips] + pose.hipsPos;
            SetDelta(hips, pose.hipsRot);
            foreach (var kv in pose.D)
            {
                Transform t = Bone(kv.Key);
                if (t != null) SetDelta(t, kv.Value);
            }
        }

        public HumanPose Capture()
        {
            var hp = new HumanPose();
            handler.GetHumanPose(ref hp);
            return hp;
        }

        public void Dispose() => handler.Dispose();
    }

    /// <summary>One authored pose. Methods use intuitive parameters; angles are in degrees.</summary>
    public sealed class DiverPose
    {
        public readonly DiverPoseRig Rig;
        public Vector3 hipsPos;
        public Quaternion hipsRot = Quaternion.identity;
        public readonly Dictionary<HumanBodyBones, Quaternion> D = new Dictionary<HumanBodyBones, Quaternion>();

        public DiverPose(DiverPoseRig rig) { Rig = rig; }

        public static Quaternion Mirror(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);
        static Quaternion Ax(float deg) => Quaternion.AngleAxis(deg, Vector3.right);
        static Quaternion Ay(float deg) => Quaternion.AngleAxis(deg, Vector3.up);
        static Quaternion Az(float deg) => Quaternion.AngleAxis(deg, Vector3.forward);

        void Add(HumanBodyBones b, Quaternion q) => D[b] = q; // replace semantics: a later call overrides an earlier one for the same bone
        static HumanBodyBones B(DiverSide s, HumanBodyBones left, HumanBodyBones right) => s == DiverSide.L ? left : right;

        public DiverPose Clone()
        {
            var p = new DiverPose(Rig) { hipsPos = hipsPos, hipsRot = hipsRot };
            foreach (var kv in D) p.D[kv.Key] = kv.Value;
            return p;
        }

        /// <summary>Hips offset (metres) and rotation (pitch forward, yaw right, roll to the right).</summary>
        public DiverPose Hips(Vector3 pos, float pitch = 0f, float yaw = 0f, float roll = 0f)
        {
            hipsPos = pos;
            hipsRot = Ay(yaw) * Az(-roll) * Ax(pitch);
            return this;
        }

        /// <summary>Torso: lean forward, bend to the right, twist right. Split between spine and chest.</summary>
        public DiverPose Torso(float lean, float side = 0f, float twist = 0f)
        {
            Quaternion q(float k) => Ay(twist * k) * Az(-side * k) * Ax(lean * k);
            Add(HumanBodyBones.Spine, q(0.45f));
            Add(HumanBodyBones.Chest, q(0.55f));
            return this;
        }

        /// <summary>Head: nod (positive = chin down), turn right, tilt right. Split between neck and head.</summary>
        public DiverPose Head(float nod, float turn = 0f, float tilt = 0f)
        {
            Quaternion q(float k) => Ay(turn * k) * Az(-tilt * k) * Ax(nod * k);
            Add(HumanBodyBones.Neck, q(0.4f));
            Add(HumanBodyBones.Head, q(0.6f));
            return this;
        }

        /// <summary>
        /// Arm. <paramref name="dir"/> is the upper-arm direction as seen for the LEFT arm (the right arm is mirrored automatically),
        /// elbow bends forward (positive), forearm twist rolls the palm, wrist is an Euler delta.
        /// </summary>
        public DiverPose Arm(DiverSide s, Vector3 dir, float twist = 0f, float elbow = 0f, float forearmTwist = 0f, Vector3? wrist = null)
        {
            bool left = s == DiverSide.L;
            Vector3 d = (left ? dir : new Vector3(-dir.x, dir.y, dir.z)).normalized;
            HumanBodyBones upper = B(s, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm);
            HumanBodyBones lower = B(s, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm);
            HumanBodyBones hand = B(s, HumanBodyBones.LeftHand, HumanBodyBones.RightHand);
            Vector3 rest = Rig.RestDir(upper, lower);
            Add(upper, Quaternion.AngleAxis(left ? twist : -twist, d) * Quaternion.FromToRotation(rest, d));
            Quaternion elbowQ = Quaternion.AngleAxis(elbow, left ? Vector3.up : Vector3.down);
            Vector3 foreRest = Rig.RestDir(lower, hand);
            Quaternion foreTwist = Quaternion.AngleAxis(left ? forearmTwist : -forearmTwist, foreRest);
            Add(lower, elbowQ * foreTwist);
            Quaternion w = wrist.HasValue ? Quaternion.Euler(wrist.Value) : Quaternion.identity;
            Add(hand, left ? w : Mirror(w));
            return this;
        }

        /// <summary>
        /// Leg. <paramref name="dir"/> is the thigh direction as seen for the LEFT leg (the right leg is mirrored), knee flexes the shin
        /// backward (positive), ankle positive = toes down (plantar flexion).
        /// </summary>
        public DiverPose Leg(DiverSide s, Vector3 dir, float twist = 0f, float knee = 0f, float ankle = 0f)
        {
            bool left = s == DiverSide.L;
            Vector3 d = (left ? dir : new Vector3(-dir.x, dir.y, dir.z)).normalized;
            HumanBodyBones upper = B(s, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg);
            HumanBodyBones lower = B(s, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg);
            HumanBodyBones foot = B(s, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot);
            Vector3 rest = Rig.RestDir(upper, lower);
            Add(upper, Quaternion.AngleAxis(left ? twist : -twist, d) * Quaternion.FromToRotation(rest, d));
            Add(lower, Ax(knee));
            Add(foot, Ax(ankle));
            return this;
        }

        /// <summary>Hand grip: fingers curl (0..1) and thumb (0..1).</summary>
        public DiverPose Grip(DiverSide s, float curl, float thumb = 0f)
        {
            float sign = s == DiverSide.L ? 1f : -1f;
            string side = s == DiverSide.L ? "Left" : "Right";
            foreach (string finger in new[] { "Index", "Middle", "Ring", "Little" })
            {
                Add(Finger(side, finger, "Proximal"), Az(sign * 70f * curl));
                Add(Finger(side, finger, "Intermediate"), Az(sign * 85f * curl));
                Add(Finger(side, finger, "Distal"), Az(sign * 55f * curl));
            }
            Add(Finger(side, "Thumb", "Proximal"), Ax(40f * thumb) * Ay(-sign * 25f * thumb));
            Add(Finger(side, "Thumb", "Intermediate"), Ax(35f * thumb));
            Add(Finger(side, "Thumb", "Distal"), Ax(30f * thumb));
            return this;
        }

        static HumanBodyBones Finger(string side, string finger, string joint) =>
            (HumanBodyBones)Enum.Parse(typeof(HumanBodyBones), side + finger + joint);

        /// <summary>Same pose seen in a mirror: left and right swap.</summary>
        public DiverPose Mirrored()
        {
            var p = new DiverPose(Rig) { hipsPos = new Vector3(-hipsPos.x, hipsPos.y, hipsPos.z), hipsRot = Mirror(hipsRot) };
            foreach (var kv in D)
            {
                string n = kv.Key.ToString();
                HumanBodyBones target = kv.Key;
                if (n.StartsWith("Left")) target = (HumanBodyBones)Enum.Parse(typeof(HumanBodyBones), "Right" + n.Substring(4));
                else if (n.StartsWith("Right")) target = (HumanBodyBones)Enum.Parse(typeof(HumanBodyBones), "Left" + n.Substring(5));
                p.D[target] = Mirror(kv.Value);
            }
            return p;
        }

        /// <summary>Blend of two poses (hips linear, rotations slerp).</summary>
        public static DiverPose Lerp(DiverPose a, DiverPose b, float t)
        {
            var p = new DiverPose(a.Rig) { hipsPos = Vector3.Lerp(a.hipsPos, b.hipsPos, t), hipsRot = Quaternion.Slerp(a.hipsRot, b.hipsRot, t) };
            foreach (HumanBodyBones k in a.D.Keys.Union(b.D.Keys))
            {
                Quaternion qa = a.D.TryGetValue(k, out var x) ? x : Quaternion.identity;
                Quaternion qb = b.D.TryGetValue(k, out var y) ? y : Quaternion.identity;
                p.D[k] = Quaternion.Slerp(qa, qb, t);
            }
            return p;
        }
    }

    /// <summary>Turns pose functions into humanoid AnimationClips (muscle curves) and checks that they play back as authored.</summary>
    public static class DiverClipFactory
    {
        static string[] muscleProps;

        /// <summary>The animation property name of each humanoid muscle (read from Unity itself, so it always matches).</summary>
        static string[] MuscleProps(GameObject rigRoot)
        {
            if (muscleProps != null) return muscleProps;
            var map = new Dictionary<string, string>();
            foreach (EditorCurveBinding b in AnimationUtility.GetAnimatableBindings(rigRoot, rigRoot))
                if (b.type == typeof(Animator)) map[Normalize(b.propertyName)] = b.propertyName;
            var names = new string[HumanTrait.MuscleCount];
            for (int i = 0; i < names.Length; i++)
            {
                string n = HumanTrait.MuscleName[i];
                if (!map.TryGetValue(Normalize(n), out names[i])) names[i] = n; // fall back to Unity's own muscle name
            }
            muscleProps = names;
            return names;
        }

        static string Normalize(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

        /// <param name="poseAt">Pose for time t (0..duration). For loops the function must be periodic so t=duration equals t=0.</param>
        public static AnimationClip Make(DiverPoseRig rig, string name, float duration, bool loop, Func<float, DiverPose> poseAt, int fps = 30)
        {
            string[] props = MuscleProps(rig.Root);
            int muscles = HumanTrait.MuscleCount;
            var curves = new AnimationCurve[muscles];
            for (int i = 0; i < muscles; i++) curves[i] = new AnimationCurve();
            string[] rootNames = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
            var rootCurves = rootNames.Select(_ => new AnimationCurve()).ToArray();

            int frames = Mathf.Max(2, Mathf.RoundToInt(duration * fps));
            for (int f = 0; f <= frames; f++)
            {
                float t = Mathf.Min(duration, f / (float)fps);
                if (f == frames) t = duration;
                rig.Apply(poseAt(t));
                HumanPose hp = rig.Capture();
                for (int i = 0; i < muscles; i++) curves[i].AddKey(new Keyframe(t, hp.muscles[i]));
                Vector3 bp = hp.bodyPosition; Quaternion bq = hp.bodyRotation;
                float[] rv = { bp.x, bp.y, bp.z, bq.x, bq.y, bq.z, bq.w };
                for (int i = 0; i < rv.Length; i++) rootCurves[i].AddKey(new Keyframe(t, rv[i]));
            }
            var clip = new AnimationClip { name = name, frameRate = fps };
            for (int i = 0; i < muscles; i++)
            {
                SmoothAll(curves[i]);
                clip.SetCurve("", typeof(Animator), props[i], curves[i]);
            }
            for (int i = 0; i < rootNames.Length; i++)
            {
                SmoothAll(rootCurves[i]);
                clip.SetCurve("", typeof(Animator), rootNames[i], rootCurves[i]);
            }
            AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(clip);
            s.loopTime = loop;
            s.loopBlend = false;
            s.loopBlendOrientation = true;
            s.loopBlendPositionY = true;
            s.loopBlendPositionXZ = true;
            s.keepOriginalOrientation = true;
            s.keepOriginalPositionY = true;
            s.keepOriginalPositionXZ = true;
            s.heightFromFeet = false;
            s.startTime = 0f;
            s.stopTime = duration;
            AnimationUtility.SetAnimationClipSettings(clip, s);
            clip.EnsureQuaternionContinuity();
            return clip;
        }

        static void SmoothAll(AnimationCurve c)
        {
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
        }
    }
}
#endif
