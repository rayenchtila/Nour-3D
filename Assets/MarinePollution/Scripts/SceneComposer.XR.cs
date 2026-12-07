#if UNITY_EDITOR
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>
    /// The VR player, built into the Diver: XR Origin (VR Rig) → Camera Offset → XR Camera (head tracking), Left / Right Controller with the
    /// visible gloves, XR Direct Interactor (grab with the hands), XR Ray Interactor (grab at a distance) and the teleport interactor,
    /// plus Locomotion (snap turn, teleport). Teleportation areas are added on the seabed and on the boat deck.
    /// </summary>
    public sealed partial class SceneComposer
    {
        XRPlayerRig xrRig;
        DiverTeleportProvider teleportProvider;
        GameObject xrOriginGo;
        GameObject xrManagerGo;

        static InputActionProperty Prop(string map, string action) => new InputActionProperty(XRInputBuilder.Ref(map, action));

        void ConfigureReader(XRInputButtonReader reader, string map, string select, string value)
        {
            reader.inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference;
            reader.inputActionReferencePerformed = XRInputBuilder.Ref(map, select);
            reader.inputActionReferenceValue = XRInputBuilder.Ref(map, value);
        }

        // ------------------------------------------------------------------ rig

        /// <summary>Everything XR except the boat deck pad (the boat does not exist yet when the player is built).</summary>
        void BuildXRRig(GameObject player, GameObject xrRoot, GameObject camOffset, GameObject camGo, GameObject head,
            GameObject torchGo, GameObject beamOriginGo, ThirdPersonCamera tpc)
        {
            AssetUtil.Log("Building the XR rig…");
            xrOriginGo = xrRoot;

            // the scene's single XR Interaction Manager (interactors, grab interactables and teleportation areas all register with it)
            xrManagerGo = Child("XR Interaction Manager", sysRoot);
            var manager = Add<XRInteractionManager>(xrManagerGo);

            // XR Origin
            var origin = Add<XROrigin>(xrRoot);
            origin.Origin = xrRoot;
            origin.CameraFloorOffsetObject = camOffset;
            origin.Camera = cam;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            origin.CameraYOffset = 0f;

            // The XR input actions are switched on only while the VR rig is active (XRPlayerRig activates this object with the hands), so the
            // desktop game never touches them.
            var inputActionsGo = Child("XR Input Actions", xrRoot.transform);
            var actionManager = Add<InputActionManager>(inputActionsGo);
            actionManager.actionAssets = new List<InputActionAsset> { XRInputBuilder.Asset };

            // head tracking: the camera follows the headset
            var camPose = Add<TrackedPoseDriver>(camGo);
            camPose.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            camPose.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            camPose.positionInput = Prop("XRI Head", "Position");
            camPose.rotationInput = Prop("XRI Head", "Rotation");
            camPose.trackingStateInput = Prop("XRI Head", "Tracking State");
            camPose.enabled = false;

            // hands
            Transform leftAim, rightAim, rightTeleport = null;
            GameObject left = BuildController(camOffset.transform, true, manager, out leftAim, out _, out _);
            GameObject right = BuildController(camOffset.transform, false, manager, out rightAim, out var teleportGo, out var teleportMode);
            rightTeleport = teleportGo != null ? teleportGo.transform : null;

            var torchMount = Child("Torch Mount", left.transform, new Vector3(0f, 0.045f, 0.10f));
            var beamMount = Child("Tool Muzzle", right.transform, new Vector3(0f, 0.0f, 0.12f));

            // locomotion: snap turn (XRI) + diver teleport
            var loco = Child("Locomotion", xrRoot.transform);
            var mediator = Add<LocomotionMediator>(loco);
            var bodyTransformer = Add<XRBodyTransformer>(loco);
            bodyTransformer.xrOrigin = origin;

            var snap = Add<SnapTurnProvider>(loco);
            snap.mediator = mediator;
            snap.turnAmount = 45f;
            snap.debounceTime = 0.45f;
            snap.enableTurnLeftRight = true;
            snap.enableTurnAround = false;
            snap.leftHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
            snap.rightHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputActionReference;
            snap.rightHandTurnInput.inputActionReference = XRInputBuilder.Ref("XRI Right Locomotion", "Snap Turn");

            teleportProvider = Add<DiverTeleportProvider>(loco);
            teleportProvider.mediator = mediator;

            // the rig component that switches between the desktop camera and VR
            xrRig = Add<XRPlayerRig>(xrRoot);
            PrefabKit.SetRef(xrRig, "diver", diver);
            PrefabKit.SetRef(xrRig, "input", input);
            PrefabKit.SetRef(xrRig, "head", head.transform);
            PrefabKit.SetRef(xrRig, "origin", origin);
            PrefabKit.SetRef(xrRig, "cameraOffset", camOffset.transform);
            PrefabKit.SetRef(xrRig, "xrCamera", cam);
            PrefabKit.SetRef(xrRig, "cameraPose", camPose);
            PrefabKit.SetRef(xrRig, "thirdPerson", tpc);
            PrefabKit.SetRef(xrRig, "toolbelt", toolbelt);
            PrefabKit.SetRefs(xrRig, "vrObjects", new UnityEngine.Object[] { inputActionsGo, left, right, loco });
            PrefabKit.SetRef(xrRig, "leftHand", left.transform);
            PrefabKit.SetRef(xrRig, "rightHand", right.transform);
            PrefabKit.SetRef(xrRig, "aimSource", rightAim);
            PrefabKit.SetRef(xrRig, "torchMount", torchMount.transform);
            PrefabKit.SetRef(xrRig, "beamMount", beamMount.transform);
            PrefabKit.SetRef(xrRig, "torch", torchGo.transform);
            PrefabKit.SetRef(xrRig, "beamOrigin", beamOriginGo.transform);

            // the VR objects start switched off: the scene is a normal desktop scene until a headset (or the simulator) shows up
            inputActionsGo.SetActive(false);
            left.SetActive(false);
            right.SetActive(false);
            loco.SetActive(false);

            // seabed: teleport anywhere on the sand
            var seabed = world.Terrain != null ? world.Terrain.gameObject : null;
            if (seabed != null) AddTeleportArea(seabed, teleportProvider);
        }

        static void AddTeleportArea(GameObject target, DiverTeleportProvider provider)
        {
            var area = target.GetComponent<TeleportationArea>() ?? target.AddComponent<TeleportationArea>();
            area.interactionLayers = InteractionLayerMask.GetMask("Teleport");
            area.teleportationProvider = provider;
            area.matchOrientation = MatchOrientation.None;
            area.teleportTrigger = BaseTeleportationInteractable.TeleportTrigger.OnSelectExited;
        }

        // ------------------------------------------------------------------ controllers

        GameObject BuildController(Transform parent, bool leftHand, XRInteractionManager manager,
            out Transform aim, out GameObject teleportInteractor, out XRTeleportMode teleportMode)
        {
            string side = leftHand ? "Left" : "Right";
            string poseMap = "XRI " + side;
            string interMap = $"XRI {side} Interaction";
            teleportInteractor = null;
            teleportMode = null;

            var controller = Child(side + " Controller", parent);
            var tpd = Add<TrackedPoseDriver>(controller);
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            tpd.positionInput = Prop(poseMap, "Position");
            tpd.rotationInput = Prop(poseMap, "Rotation");
            tpd.trackingStateInput = Prop(poseMap, "Tracking State");

            // direct interactor: a small sphere in the palm, grabs what the hand touches (grip)
            var directGo = Child("Direct Interactor", controller.transform, new Vector3(0f, 0f, 0.04f));
            var directCol = Add<SphereCollider>(directGo);
            directCol.isTrigger = true;
            directCol.radius = 0.11f;
            var attach = Child("Attach", directGo.transform);
            var direct = Add<XRDirectInteractor>(directGo);
            direct.interactionManager = manager;
            direct.attachTransform = attach.transform;
            // one sphere and no Rigidbody: the hand asks the physics engine what is inside it every frame instead of waiting for trigger
            // events, so it also finds pieces that are asleep, kinematic or moved into the palm
            direct.improveAccuracyWithSphereCollider = true;
            direct.physicsLayerMask = RayMask();
            direct.physicsTriggerInteraction = QueryTriggerInteraction.Ignore;
            ConfigureReader(direct.selectInput, interMap, "Select", "Select Value");
            ConfigureReader(direct.activateInput, interMap, "Activate", "Activate Value");

            // ray interactor: a thin line that grabs debris at a distance (force grab pulls the piece to the hand)
            var rayGo = Child("Ray Interactor", controller.transform);
            var lr = Add<LineRenderer>(rayGo);
            lr.sharedMaterial = lib.M[AssetLibrary.LineMaterialKey];
            lr.widthMultiplier = 0.008f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.textureMode = LineTextureMode.Stretch;
            var ray = Add<XRRayInteractor>(rayGo);
            ray.interactionManager = manager;
            ray.lineType = XRRayInteractor.LineType.StraightLine;
            ray.maxRaycastDistance = 4f;
            ray.hitDetectionType = XRRayInteractor.HitDetectionType.SphereCast;
            ray.sphereCastRadius = 0.07f;
            ray.raycastMask = RayMask();
            ray.raycastTriggerInteraction = QueryTriggerInteraction.Ignore;
            ray.useForceGrab = true;
            ray.enableUIInteraction = false;
            ray.interactionLayers = InteractionLayerMask.GetMask("Default");
            ConfigureReader(ray.selectInput, interMap, "Select", "Select Value");
            ConfigureReader(ray.activateInput, interMap, "Activate", "Activate Value");
            var line = Add<XRInteractorLineVisual>(rayGo);
            line.lineWidth = 0.008f;
            line.validColorGradient = Gradient(new Color(0.35f, 0.95f, 1f, 0.95f), new Color(0.35f, 0.95f, 1f, 0.35f));
            line.invalidColorGradient = Gradient(new Color(0.6f, 0.85f, 0.95f, 0.30f), new Color(0.6f, 0.85f, 0.95f, 0.04f));
            line.blockedColorGradient = Gradient(new Color(0.6f, 0.85f, 0.95f, 0.30f), new Color(0.6f, 0.85f, 0.95f, 0.04f));
            aim = rayGo.transform;

            // the visible glove; its fingers follow grip and trigger
            var handPrefab = lib.P[leftHand ? AssetLibrary.HandPrefabLeft : AssetLibrary.HandPrefabRight];
            var hand = (GameObject)PrefabUtility.InstantiatePrefab(handPrefab, controller.transform);
            hand.transform.localPosition = Vector3.zero;
            hand.transform.localRotation = Quaternion.identity;
            var pose = hand.GetComponent<XRHandPose>();
            pose.SetInputs(XRInputBuilder.Ref(interMap, "Select Value"), XRInputBuilder.Ref(interMap, "Activate Value"), direct, ray);

            // one hand, one interaction at a time: what the palm touches wins over what the ray points at
            var group = Add<XRInteractionGroup>(controller);
            group.interactionManager = manager;
            group.startingGroupMembers.Add(direct);
            group.startingGroupMembers.Add(ray);

            if (!leftHand)
            {
                // teleport interactor: a curved arc (green = valid, red = invalid), only alive while the stick is held down
                var tele = Child("Teleport Interactor", controller.transform);
                var tlr = Add<LineRenderer>(tele);
                tlr.sharedMaterial = lib.M[AssetLibrary.LineMaterialKey];
                tlr.widthMultiplier = 0.02f;
                tlr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tlr.textureMode = LineTextureMode.Stretch;
                var tray = Add<XRRayInteractor>(tele);
                tray.interactionManager = manager;
                tray.lineType = XRRayInteractor.LineType.ProjectileCurve;
                // the arc keeps falling well below the hand (the sand is up to ~14 m under the boat) and lands up to ~12 m away
                tray.velocity = 11f;
                tray.acceleration = 9.8f;
                tray.additionalGroundHeight = 14f;
                tray.additionalFlightTime = 0.5f;
                tray.sampleFrequency = 40;
                tray.raycastMask = RayMask();
                tray.raycastTriggerInteraction = QueryTriggerInteraction.Ignore;
                tray.enableUIInteraction = false;
                tray.interactionLayers = InteractionLayerMask.GetMask("Teleport");
                tray.selectActionTrigger = XRBaseInputInteractor.InputTriggerType.State;
                tray.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference;
                tray.selectInput.inputActionReferencePerformed = XRInputBuilder.Ref("XRI Right Locomotion", "Teleport Mode");
                tray.selectInput.inputActionReferenceValue = XRInputBuilder.Ref("XRI Right Locomotion", "Teleport Mode");
                var tline = Add<XRInteractorLineVisual>(tele);
                tline.lineWidth = 0.02f;
                tline.overrideInteractorLineLength = false;   // the toolkit's default cuts the line at 10 m, short of a far landing spot
                tline.validColorGradient = Gradient(new Color(0.12f, 1f, 0.28f, 1f), new Color(0.12f, 1f, 0.28f, 0.8f));
                tline.invalidColorGradient = Gradient(new Color(1f, 0.25f, 0.2f, 0.9f), new Color(1f, 0.25f, 0.2f, 0.5f));
                tline.blockedColorGradient = Gradient(new Color(1f, 0.25f, 0.2f, 0.9f), new Color(1f, 0.25f, 0.2f, 0.5f));
                var reticle = (GameObject)PrefabUtility.InstantiatePrefab(lib.P[AssetLibrary.TeleportReticleKey], tele.transform);
                reticle.SetActive(false);
                tline.reticle = reticle;
                tele.SetActive(false);

                teleportMode = Add<XRTeleportMode>(controller);
                teleportMode.SetEditorReferences(tele, new[] { rayGo });
                ConfigureTeleportButton(teleportMode);
                teleportInteractor = tele;
            }
            return controller;
        }

        static void ConfigureTeleportButton(XRTeleportMode mode)
        {
            mode.SetEditorButton(XRInputBuilder.Ref("XRI Right Locomotion", "Teleport Mode"));
        }

        static LayerMask RayMask()
        {
            int exclude = (1 << LayerMask.NameToLayer("Water")) | (1 << LayerMask.NameToLayer("UI"));
            return ~exclude;
        }

        static Gradient Gradient(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) }, new[] { new GradientAlphaKey(a.a, 0f), new GradientAlphaKey(b.a, 1f) });
            return g;
        }

        // ------------------------------------------------------------------ boat deck

        /// <summary>An invisible pad on the open deck that the teleport arc can land on (layer "Ignore Raycast": no game query ever sees it).</summary>
        void BuildXRDeckPad(GameObject boatGo)
        {
            const float deckY = 0.42f;
            var pad = PrefabKit.New("VR Deck Teleport Pad", boatGo.transform, new Vector3(0f, deckY + 0.01f, -1.575f));
            pad.layer = XRPlayerRig.TeleportPadLayer;
            var box = Add<BoxCollider>(pad);
            box.size = new Vector3(1.2f, 0.02f, 3.4f);
            AddTeleportArea(pad, teleportProvider);
            teleportProvider.Configure(diver, xrRig, boat, box);
        }
    }
}
#endif
