#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>Authors the diver's humanoid clips and wires them into the Animator controller (state machine, blend trees, masked action layer).</summary>
    public sealed partial class AssetLibrary
    {
        const string DiverControllerPath = DiverAnimFolder + "/DiverAnimator.controller";
        const string DiverMaskPath = DiverAnimFolder + "/DiverUpperBody.mask";

        // ------------------------------------------------------------------ clips

        Dictionary<string, AnimationClip> BuildDiverClips()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(DiverFbxPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            var clips = new Dictionary<string, AnimationClip>();
            DiverPoseRig rig = null;
            try
            {
                rig = new DiverPoseRig(instance);
                foreach (DiverClipDef def in DiverClipLibrary.Build(rig))
                {
                    AnimationClip clip = DiverClipFactory.Make(rig, def.name, def.duration, def.loop, def.poseAt);
                    clips[def.name] = AssetUtil.Save(clip, DiverAnimFolder + "/Diver/" + def.name + ".anim");
                }
            }
            finally
            {
                rig?.Dispose();
                UnityEngine.Object.DestroyImmediate(instance);
            }
            AssetUtil.Log("Diver clips: " + clips.Count);
            return clips;
        }

        // ------------------------------------------------------------------ avatar mask + controller

        AvatarMask UpperBodyMask()
        {
            var mask = new AvatarMask { name = "DiverUpperBody" };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            foreach (AvatarMaskBodyPart p in new[] { AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers })
                mask.SetHumanoidBodyPartActive(p, true);
            return AssetUtil.Save(mask, DiverMaskPath);
        }

        static BlendTree NewTree(AnimatorController c, string name, BlendTreeType type, string parameter, string parameterY = null)
        {
            var t = new BlendTree { name = name, blendType = type, blendParameter = parameter, useAutomaticThresholds = false };
            if (parameterY != null) t.blendParameterY = parameterY;
            AssetDatabase.AddObjectToAsset(t, c);
            t.hideFlags = HideFlags.HideInHierarchy;
            return t;
        }

        static AnimatorStateTransition Go(AnimatorState from, AnimatorState to, float duration, float exitTime = -1f)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.duration = duration;
            t.hasExitTime = exitTime >= 0f;
            if (exitTime >= 0f) t.exitTime = exitTime;
            t.hasFixedDuration = true;
            return t;
        }

        static AnimatorStateTransition GoAny(AnimatorStateMachine sm, AnimatorState to, float duration)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(to);
            t.duration = duration;
            t.hasExitTime = false;
            t.hasFixedDuration = true;
            t.canTransitionToSelf = false;
            return t;
        }

        void AnimatorControllerAndMask(Dictionary<string, AnimationClip> clips, out RuntimeAnimatorController result)
        {
            AvatarMask mask = UpperBodyMask();
            AnimatorController c = ResetController();

            // parameters
            foreach (string f in new[] { DiverAnim.pSpeed, DiverAnim.pMoveX, DiverAnim.pMoveY, DiverAnim.pMoveZ, DiverAnim.pSwimSpeed, DiverAnim.pTurn })
                c.AddParameter(f, AnimatorControllerParameterType.Float);
            foreach (string b in new[] { DiverAnim.pSwimming, DiverAnim.pGrounded, DiverAnim.pCarrying, DiverAnim.pScanning, DiverAnim.pToolWorking })
                c.AddParameter(b, AnimatorControllerParameterType.Bool);
            c.AddParameter(DiverAnim.pTool, AnimatorControllerParameterType.Int);
            foreach (string t in new[] { DiverAnim.tJump, DiverAnim.tDive, DiverAnim.tEntry, DiverAnim.tGrab, DiverAnim.tRelease })
                c.AddParameter(t, AnimatorControllerParameterType.Trigger);

            BuildBaseLayer(c, clips);
            BuildActionLayer(c, clips, mask);

            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            result = c;
        }

        /// <summary>
        /// The diver controller with no parameters and no layers, ready to be filled. An existing asset is reused (its GUID stays); a new
        /// one is created empty on purpose: <c>CreateAnimatorControllerAtPath</c> adds a default "Base Layer", which would shift the layers
        /// built below by one.
        /// </summary>
        AnimatorController ResetController()
        {
            AssetUtil.EnsureFolder(DiverAnimFolder);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(DiverControllerPath);
            if (controller != null)
            {
                try
                {
                    ClearController(controller);
                    return controller;
                }
                catch (Exception e)
                {
                    AssetUtil.Warn("Could not reuse the diver controller, recreating it: " + e.Message);
                    AssetDatabase.DeleteAsset(DiverControllerPath);
                }
            }
            controller = AnimatorController.CreateAnimatorControllerAtPath(DiverControllerPath);
            ClearController(controller);
            return controller;
        }

        static void ClearController(AnimatorController controller)
        {
            foreach (UnityEngine.Object sub in AssetDatabase.LoadAllAssetsAtPath(DiverControllerPath))
                if (!(sub is AnimatorController)) UnityEngine.Object.DestroyImmediate(sub, true);
            controller.parameters = new AnimatorControllerParameter[0];
            controller.layers = new AnimatorControllerLayer[0];
        }

        // ------------------------------------------------------------------ base layer: boat deck + water

        void BuildBaseLayer(AnimatorController c, Dictionary<string, AnimationClip> clips)
        {
            c.AddLayer("Base");
            AnimatorControllerLayer[] layers = c.layers;
            layers[0].iKPass = true;
            c.layers = layers;
            AnimatorStateMachine sm = c.layers[0].stateMachine;

            // ---- deck locomotion: idle / walk / run on one parameter
            AnimatorState deck = sm.AddState(DiverAnim.StateDeck, new Vector3(260, 40));
            BlendTree deckTree = NewTree(c, "Deck", BlendTreeType.Simple1D, DiverAnim.pSpeed);
            deckTree.AddChild(clips["Deck_Idle"], 0f);
            deckTree.AddChild(clips["Deck_Walk"], 0.36f);
            deckTree.AddChild(clips["Deck_Run"], 1f);
            deck.motion = deckTree;
            sm.defaultState = deck;

            AnimatorState jumpStart = sm.AddState("JumpStart", new Vector3(260, 140)); jumpStart.motion = clips["Deck_JumpStart"];
            AnimatorState jumpAir = sm.AddState("JumpAir", new Vector3(260, 220)); jumpAir.motion = clips["Deck_JumpAir"];
            AnimatorState land = sm.AddState("Land", new Vector3(260, 300)); land.motion = clips["Deck_Land"];
            AnimatorState diveStart = sm.AddState("DiveStart", new Vector3(520, 140)); diveStart.motion = clips["Deck_DiveStart"];
            AnimatorState diveAir = sm.AddState("DiveAir", new Vector3(520, 220)); diveAir.motion = clips["Deck_DiveAir"];

            // ---- water: vertical blend wrapping the horizontal 2D blend
            AnimatorState entry = sm.AddState("WaterEntry", new Vector3(780, 220)); entry.motion = clips["Swim_Entry"];
            AnimatorState swim = sm.AddState(DiverAnim.StateSwim, new Vector3(780, 40));
            BlendTree vertical = NewTree(c, "SwimVertical", BlendTreeType.Simple1D, DiverAnim.pMoveY);
            BlendTree horizontal = NewTree(c, "SwimHorizontal", BlendTreeType.FreeformDirectional2D, DiverAnim.pMoveX, DiverAnim.pMoveZ);
            horizontal.AddChild(clips["Swim_Idle"], new Vector2(0f, 0f));
            horizontal.AddChild(clips["Swim_Forward"], new Vector2(0f, 1f));
            horizontal.AddChild(clips["Swim_Back"], new Vector2(0f, -1f));
            horizontal.AddChild(clips["Swim_StrafeLeft"], new Vector2(-1f, 0f));
            horizontal.AddChild(clips["Swim_StrafeRight"], new Vector2(1f, 0f));
            vertical.AddChild(clips["Swim_Descend"], -1f);
            vertical.AddChild(horizontal, 0f);
            vertical.AddChild(clips["Swim_Ascend"], 1f);
            swim.motion = vertical;
            AnimatorState turnL = sm.AddState("SwimTurnLeft", new Vector3(1040, 0)); turnL.motion = clips["Swim_TurnLeft"];
            AnimatorState turnR = sm.AddState("SwimTurnRight", new Vector3(1040, 80)); turnR.motion = clips["Swim_TurnRight"];

            // ---- transitions on the deck
            AnimatorStateTransition t;
            t = Go(deck, jumpStart, 0.05f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.tJump);
            t = Go(deck, diveStart, 0.05f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.tDive);
            Go(jumpStart, jumpAir, 0.05f, 0.9f);
            t = Go(jumpAir, land, 0.06f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.pGrounded);
            Go(land, deck, 0.1f, 0.85f);
            t = Go(land, jumpStart, 0.05f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.tJump);
            Go(diveStart, diveAir, 0.05f, 0.92f);
            // falling off the deck without jumping
            t = Go(deck, jumpAir, 0.12f); t.AddCondition(AnimatorConditionMode.IfNot, 0, DiverAnim.pGrounded); t.AddCondition(AnimatorConditionMode.IfNot, 0, DiverAnim.pSwimming);

            // ---- into the water: any state plays the entry, which settles into swimming
            t = GoAny(sm, entry, 0.05f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.tEntry);
            Go(entry, swim, 0.35f, 0.82f);
            // leaving the water for the deck again (respawn on the boat)
            t = Go(swim, deck, 0.2f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.pGrounded);

            // ---- turning in place
            t = Go(swim, turnR, 0.25f); t.AddCondition(AnimatorConditionMode.Greater, 0.55f, DiverAnim.pTurn); t.AddCondition(AnimatorConditionMode.Less, 0.12f, DiverAnim.pSwimSpeed);
            t = Go(swim, turnL, 0.25f); t.AddCondition(AnimatorConditionMode.Less, -0.55f, DiverAnim.pTurn); t.AddCondition(AnimatorConditionMode.Less, 0.12f, DiverAnim.pSwimSpeed);
            t = Go(turnR, swim, 0.3f); t.AddCondition(AnimatorConditionMode.Less, 0.22f, DiverAnim.pTurn);
            t = Go(turnR, swim, 0.2f); t.AddCondition(AnimatorConditionMode.Greater, 0.25f, DiverAnim.pSwimSpeed);
            t = Go(turnL, swim, 0.3f); t.AddCondition(AnimatorConditionMode.Greater, -0.22f, DiverAnim.pTurn);
            t = Go(turnL, swim, 0.2f); t.AddCondition(AnimatorConditionMode.Greater, 0.25f, DiverAnim.pSwimSpeed);
        }

        // ------------------------------------------------------------------ action layer: arms and hands only

        void BuildActionLayer(AnimatorController c, Dictionary<string, AnimationClip> clips, AvatarMask mask)
        {
            c.AddLayer("Actions");
            AnimatorControllerLayer[] layers = c.layers;
            layers[1].avatarMask = mask;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            layers[1].defaultWeight = 1f;
            c.layers = layers;
            AnimatorStateMachine sm = c.layers[1].stateMachine;

            AnimatorState empty = sm.AddState("None", new Vector3(260, 40));
            sm.defaultState = empty;
            AnimatorState Add(string name, string clip, float x, float y) { var s = sm.AddState(name, new Vector3(x, y)); s.motion = clips[clip]; return s; }
            AnimatorState carry = Add("Carry", "Act_Carry", 520, 0);
            AnimatorState grab = Add("Grab", "Act_Grab", 520, 100);
            AnimatorState release = Add("Release", "Act_Release", 780, 0);
            AnimatorState scan = Add("Scan", "Act_Scan", 260, 160);
            AnimatorState readyTool = Add("ReadyTool", "Act_ReadyTool", 260, 260);
            AnimatorState readySkim = Add("ReadySkimmer", "Act_ReadySkimmer", 520, 260);
            AnimatorState seal = Add("Seal", "Act_Seal", 780, 160);
            AnimatorState cut = Add("Cut", "Act_Cut", 780, 260);
            AnimatorState skim = Add("Skim", "Act_Skim", 780, 360);

            AnimatorStateTransition t;
            // picking up and putting down
            t = GoAny(sm, grab, 0.1f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.tGrab);
            t = Go(grab, carry, 0.08f, 0.9f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.pCarrying);
            t = Go(grab, empty, 0.15f, 0.9f); t.AddCondition(AnimatorConditionMode.IfNot, 0, DiverAnim.pCarrying);
            t = Go(empty, carry, 0.15f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.pCarrying);
            t = GoAny(sm, release, 0.1f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.tRelease);
            Go(release, empty, 0.25f, 0.88f);

            // scanning with the hand scanner
            t = Go(empty, scan, 0.15f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.pScanning); t.AddCondition(AnimatorConditionMode.IfNot, 0, DiverAnim.pCarrying);
            t = Go(scan, empty, 0.2f); t.AddCondition(AnimatorConditionMode.IfNot, 0, DiverAnim.pScanning);

            // tools in hand: cutter (1), sealant (2), skimmer (3)
            t = Go(empty, readyTool, 0.2f); t.AddCondition(AnimatorConditionMode.Equals, 1, DiverAnim.pTool); t.AddCondition(AnimatorConditionMode.IfNot, 0, DiverAnim.pCarrying);
            t = Go(empty, readyTool, 0.2f); t.AddCondition(AnimatorConditionMode.Equals, 2, DiverAnim.pTool); t.AddCondition(AnimatorConditionMode.IfNot, 0, DiverAnim.pCarrying);
            t = Go(empty, readySkim, 0.2f); t.AddCondition(AnimatorConditionMode.Equals, 3, DiverAnim.pTool); t.AddCondition(AnimatorConditionMode.IfNot, 0, DiverAnim.pCarrying);
            t = Go(readyTool, empty, 0.2f); t.AddCondition(AnimatorConditionMode.Equals, 0, DiverAnim.pTool);
            t = Go(readySkim, empty, 0.2f); t.AddCondition(AnimatorConditionMode.Equals, 0, DiverAnim.pTool);
            t = Go(readyTool, readySkim, 0.2f); t.AddCondition(AnimatorConditionMode.Equals, 3, DiverAnim.pTool);
            t = Go(readySkim, readyTool, 0.2f); t.AddCondition(AnimatorConditionMode.Less, 3, DiverAnim.pTool); t.AddCondition(AnimatorConditionMode.Greater, 0, DiverAnim.pTool);
            t = Go(readyTool, seal, 0.12f); t.AddCondition(AnimatorConditionMode.Equals, 2, DiverAnim.pTool); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.pToolWorking);
            t = Go(readyTool, cut, 0.12f); t.AddCondition(AnimatorConditionMode.Equals, 1, DiverAnim.pTool); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.pToolWorking);
            t = Go(readySkim, skim, 0.12f); t.AddCondition(AnimatorConditionMode.If, 0, DiverAnim.pToolWorking);
            foreach (AnimatorState working in new[] { seal, cut })
            {
                t = Go(working, readyTool, 0.15f); t.AddCondition(AnimatorConditionMode.IfNot, 0, DiverAnim.pToolWorking);
                t = Go(working, readyTool, 0.15f); t.AddCondition(AnimatorConditionMode.NotEqual, working == seal ? 2 : 1, DiverAnim.pTool);
            }
            t = Go(skim, readySkim, 0.15f); t.AddCondition(AnimatorConditionMode.IfNot, 0, DiverAnim.pToolWorking);
            t = Go(skim, readySkim, 0.15f); t.AddCondition(AnimatorConditionMode.NotEqual, 3, DiverAnim.pTool);
            // grabbing a tool while another is out
            t = Go(carry, empty, 0.2f); t.AddCondition(AnimatorConditionMode.IfNot, 0, DiverAnim.pCarrying);
        }
    }
}
#endif
