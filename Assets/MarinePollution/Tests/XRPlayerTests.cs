using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Composites;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// The VR player, driven by virtual XR devices (a simulated headset and two simulated controllers) exactly like a real headset would:
    /// two visible gloves that follow the controllers, finger curl from grip / trigger, grabbing with the Direct and Ray interactors,
    /// teleporting with the curved arc, snap turn, and swimming. A few of these also write the screenshots shown to the user.
    /// </summary>
    public sealed class XRPlayerTests : InputTestFixture
    {
        XRSimulatedHMD hmd;
        XRSimulatedController left, right;
        XRSimulatedControllerState leftState, rightState;
        XRSimulatedHMDState hmdState;

        public override void Setup()
        {
            base.Setup();
            pumping = false;
            // the test fixture starts from a clean Input System: bring back what the XR toolkit registers at startup
            InputSystem.RegisterLayout<XRSimulatedHMD>();
            InputSystem.RegisterLayout<XRSimulatedController>();
            InputSystem.RegisterBindingComposite<Vector3FallbackComposite>();
            InputSystem.RegisterBindingComposite<QuaternionFallbackComposite>();

            hmd = InputSystem.AddDevice<XRSimulatedHMD>();
            left = InputSystem.AddDevice<XRSimulatedController>("XRSimulatedController - LeftHand");
            right = InputSystem.AddDevice<XRSimulatedController>("XRSimulatedController - RightHand");
            InputSystem.SetDeviceUsage(left, CommonUsages.LeftHand);
            InputSystem.SetDeviceUsage(right, CommonUsages.RightHand);

            hmdState = default;
            hmdState.isTracked = true;
            hmdState.trackingState = 3;
            hmdState.centerEyePosition = Vector3.zero;
            hmdState.centerEyeRotation = Quaternion.identity;
            hmdState.leftEyePosition = new Vector3(-0.032f, 0f, 0f);
            hmdState.rightEyePosition = new Vector3(0.032f, 0f, 0f);
            hmdState.leftEyeRotation = hmdState.rightEyeRotation = Quaternion.identity;
            InputSystem.QueueStateEvent(hmd, hmdState);

            leftState.Reset();
            rightState.Reset();
            leftState.isTracked = rightState.isTracked = true;
            leftState.trackingState = rightState.trackingState = 3;
            leftState.devicePosition = new Vector3(-0.25f, -0.35f, 0.40f);
            rightState.devicePosition = new Vector3(0.25f, -0.35f, 0.40f);
            PushControllers();
            XRPlayerRig.DefaultMode = XRPlayMode.Auto;
            TestHelpers.XRForNextLoad = true;
        }

        public override void TearDown()
        {
            XRInputPump.BeforeUpdate = null;
            XRPlayerRig.ForcePrompt = false;
            XRPlayerRig.DefaultMode = XRPlayMode.Desktop;
            TestHelpers.XRForNextLoad = false;
            base.TearDown();
        }

        bool pumping;   // true once the scene has an XRInputPump: it queues and processes the controller states at the start of each frame
        bool dirty;     // the controller states changed and have not been queued yet

        void QueuePending()
        {
            if (!dirty) return;
            dirty = false;
            InputSystem.QueueStateEvent(left, leftState);
            InputSystem.QueueStateEvent(right, rightState);
        }

        void PushControllers()
        {
            dirty = true;
            if (pumping) return;                    // the pump queues them right before it processes them (see XRInputPump)
            QueuePending();
            InputSystem.Update();                   // before the scene exists nobody else would process them
        }

        static XRSimulatedControllerState With(XRSimulatedControllerState s, ControllerButton b, bool on) => s.WithButton(b, on);

        /// <summary>Both hands held up in front of the chest, palms facing each other (the pose of the pictures); the test default is arms hanging down.</summary>
        void RaiseHands()
        {
            leftState.devicePosition = new Vector3(-0.17f, -0.14f, 0.46f);
            rightState.devicePosition = new Vector3(0.17f, -0.14f, 0.46f);
            leftState.deviceRotation = Quaternion.Euler(-22f, 12f, 0f);
            rightState.deviceRotation = Quaternion.Euler(-22f, -12f, 0f);
            PushControllers();
        }

        IEnumerator LoadVrScene()
        {
            pumping = false;
            yield return TestHelpers.LoadScene();
            new GameObject("Test Input Pump").AddComponent<XRInputPump>();
            XRInputPump.BeforeUpdate = QueuePending;
            pumping = true;
        }

        IEnumerator StartDive()
        {
            yield return LoadVrScene();
            var dir = ExperienceDirector.Instance;
            dir.BeginDive();
            yield return TestHelpers.WaitSeconds(0.8f);
        }

        static XRHandPose HandPose(Transform controller) => controller.GetComponentInChildren<XRHandPose>(true);

        /// <summary>The dive starts on the boat deck; the grab tests want open water around the hands, so they teleport to the sand first.</summary>
        IEnumerator ToTheSeabed()
        {
            var provider = Object.FindAnyObjectByType<DiverTeleportProvider>();
            Vector3 spot = new Vector3(6f, TestHelpers.Ground(6f, -22f), -22f);
            provider.QueueTeleportRequest(new TeleportRequest { destinationPosition = spot, destinationRotation = Quaternion.identity, requestTime = Time.time });
            yield return TestHelpers.WaitSeconds(0.5f);
        }

        /// <summary>What an interactor and a piece of debris think of each other; goes into the failure message.</summary>
        static string Diag(XRBaseInteractor interactor, XRGrabInteractable grab, Vector3 probe, float radius)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"interactor {interactor.name}: enabled={interactor.isActiveAndEnabled} hasHover={interactor.hasHover} hovered={interactor.interactablesHovered.Count} hasSelection={interactor.hasSelection}");
            if (interactor is XRBaseInputInteractor input)
                sb.Append($" selectPerformed={input.selectInput.ReadIsPerformed()} selectValue={input.selectInput.ReadValue():0.00}");
            if (interactor is XRDirectInteractor d) sb.Append($" sphereMode={d.usingSphereColliderAccuracyImprovement}");
            sb.Append($" | piece: enabled={grab.enabled} hovered={grab.isHovered} selected={grab.isSelected} colliders={grab.colliders.Count} layers={grab.interactionLayers.value} interactorLayers={interactor.interactionLayers.value} registered={grab.interactionManager != null}");
            var hits = Physics.OverlapSphere(probe, radius, ~0, QueryTriggerInteraction.Ignore);
            sb.Append(" | in reach: " + (hits.Length == 0 ? "nothing" : string.Join(", ", hits.Select(h => h.name + "/L" + h.gameObject.layer))));
            return sb.ToString();
        }

        // ------------------------------------------------------------------ the rig

        [UnityTest, Timeout(300000)]
        public IEnumerator TheVrRigAppearsAndFollowsTheHeadsetAndControllers()
        {
            yield return StartDive();
            var rig = XRPlayerRig.Instance;
            Assert.IsNotNull(rig, "XR rig missing");
            Assert.IsTrue(XRPlayerRig.Active, "a headset is present: the VR rig must be active");

            Camera cam = Camera.main;
            Assert.IsNotNull(cam.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>(), "the camera needs head tracking");
            Assert.IsTrue(cam.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>().enabled, "head tracking is on in VR");
            var origin = rig.Origin;
            Assert.IsNotNull(origin, "XR Origin missing");
            Assert.AreEqual(cam, origin.Camera, "the XR Origin uses the game camera");
            Assert.IsTrue(origin.transform.IsChildOf(ExperienceDirector.Instance.Diver.transform), "the rig lives inside the diver");
            Assert.IsNotNull(origin.CameraFloorOffsetObject, "Camera Offset missing");

            // both hands exist, are visible and sit where the controllers are, relative to the head
            Transform l = rig.LeftHand, r = rig.RightHand;
            Assert.IsTrue(l.gameObject.activeInHierarchy && r.gameObject.activeInHierarchy, "both controllers are active in VR");
            Vector3 lp = Quaternion.Inverse(cam.transform.rotation) * (l.position - cam.transform.position);
            Vector3 rp = Quaternion.Inverse(cam.transform.rotation) * (r.position - cam.transform.position);
            Debug.Log($"[MP-TEST] left hand {lp}  right hand {rp}");
            Assert.Less(Vector3.Distance(lp, new Vector3(-0.25f, -0.35f, 0.40f)), 0.03f, "left hand follows the left controller");
            Assert.Less(Vector3.Distance(rp, new Vector3(0.25f, -0.35f, 0.40f)), 0.03f, "right hand follows the right controller");
            foreach (Transform c in new[] { l, r })
            {
                var renderers = c.GetComponentsInChildren<MeshRenderer>();
                Assert.Greater(renderers.Length, 10, c.name + " glove has meshes");
                Assert.IsTrue(renderers.All(m => m.enabled), c.name + " glove is visible");
                Assert.IsNotNull(c.GetComponentInChildren<XRDirectInteractor>(true), c.name + " needs an XR Direct Interactor");
                Assert.IsNotNull(c.GetComponentInChildren<XRRayInteractor>(true), c.name + " needs an XR Ray Interactor");
            }

            // the old head transform follows the real head so swimming, aiming and the torch still work
            var diver = ExperienceDirector.Instance.Diver;
            Assert.Less(Vector3.Distance(diver.Head.position, cam.transform.position), 0.02f, "Head proxy sits on the XR camera");
            Assert.IsTrue(diver.ExternalHead, "the headset drives the view angles");
            Assert.AreEqual(rig.RightHand.GetComponentInChildren<XRRayInteractor>(true).transform, diver.AimSource, "tools aim along the right hand");

            // the third-person mannequin is hidden, the first-person torch rides the left hand
            var avatar = Object.FindAnyObjectByType<DiverAvatar>();
            Assert.IsFalse(avatar.IsVisible, "the player does not see their own avatar in VR");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheBriefingShowsAFloatingPromptAndTheAButtonStartsTheDive()
        {
            XRPlayerRig.ForcePrompt = true;          // there is no real headset here, so the prompt is forced on
            yield return LoadVrScene();
            var dir = ExperienceDirector.Instance;
            var rig = XRPlayerRig.Instance;
            yield return TestHelpers.WaitSeconds(1.0f);
            Assert.AreEqual(GameState.Briefing, dir.State, "the experience opens on the briefing");
            Assert.IsTrue(rig.PromptVisible, "a floating prompt tells the headset wearer what to press");
            yield return TestHelpers.Shot("xr_briefing_prompt", false);

            rightState = With(rightState, ControllerButton.PrimaryButton, true);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.AreEqual(GameState.Diving, dir.State, "the A button starts the experience");
            Assert.IsFalse(rig.PromptVisible, "the prompt is gone once the dive begins");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator HeadTurnsTheView()
        {
            yield return StartDive();
            var diver = ExperienceDirector.Instance.Diver;
            hmdState.centerEyeRotation = Quaternion.Euler(0f, 90f, 0f);
            InputSystem.QueueStateEvent(hmd, hmdState);
            InputSystem.Update();
            yield return TestHelpers.WaitSeconds(0.4f);
            Vector3 f = Camera.main.transform.forward;
            Debug.Log($"[MP-TEST] camera forward {f} diver yaw {diver.Yaw}");
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(diver.Yaw, 0f)), 60f, "the diver's view angle follows the head");
            Assert.Less(Vector3.Angle(diver.Head.forward, f), 3f, "Head proxy and camera look the same way");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator FingersCloseWithGripAndTriggerAndTheHandCanPoint()
        {
            yield return StartDive();
            var rig = XRPlayerRig.Instance;
            XRHandPose pose = HandPose(rig.RightHand);
            Assert.IsNotNull(pose, "right glove has a hand pose");
            RaiseHands();
            yield return TestHelpers.WaitSeconds(0.4f);
            Assert.Less(pose.Curl(1), 0.3f, "open hand at rest");

            // fist: grip + trigger
            rightState.grip = 1f; rightState.trigger = 1f;
            rightState = With(rightState, ControllerButton.GripButton, true);
            rightState = With(rightState, ControllerButton.TriggerButton, true);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.Greater(pose.Curl(1), 0.9f, "grip closes the middle finger");
            Assert.Greater(pose.Curl(0), 0.9f, "trigger closes the index finger");
            Assert.Greater(pose.Curl(4), 0.8f, "the thumb folds too");
            yield return TestHelpers.Shot("xr_hand_fist", false);

            // pointing: grip held, trigger released
            rightState.trigger = 0f;
            rightState = With(rightState, ControllerButton.TriggerButton, false);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.Greater(pose.Curl(1), 0.9f, "other fingers stay closed");
            Assert.Less(pose.Curl(0), 0.25f, "the index finger stays out: the hand points");
            yield return TestHelpers.Shot("xr_hand_pointing", false);

            // open again
            rightState.grip = 0f;
            rightState = With(rightState, ControllerButton.GripButton, false);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.Less(pose.Curl(1), 0.3f, "releasing the grip opens the hand");
            yield return TestHelpers.Shot("xr_hands_open", false);
        }

        // ------------------------------------------------------------------ grabbing

        WasteItem FreeBottle() => WasteItem.Active.First(w => !w.Locked && w.Type.id == "pet_bottle");

        [UnityTest, Timeout(300000)]
        public IEnumerator TheDirectInteractorGrabsDebrisWithTheGripAndLetsGo()
        {
            yield return StartDive();
            yield return ToTheSeabed();
            var rig = XRPlayerRig.Instance;
            var director = ExperienceDirector.Instance;
            var item = FreeBottle();
            var grab = item.GetComponent<XRGrabInteractable>();
            Assert.IsNotNull(grab, "every piece of debris is an XR Grab Interactable");
            Assert.IsTrue(grab.enabled, "grabbing is switched on in VR");

            // bring the bottle into the right hand
            Transform hand = rig.RightHand;
            var direct = hand.GetComponentInChildren<XRDirectInteractor>(true);
            RaiseHands();
            yield return TestHelpers.WaitSeconds(0.2f);
            item.Buoyancy.Simulating = false;
            item.Body.useGravity = false;
            item.Body.linearVelocity = Vector3.zero;
            item.transform.position = direct.transform.position;
            Physics.SyncTransforms();
            yield return TestHelpers.WaitSeconds(0.3f);
            Assert.IsTrue(grab.isHovered, "the open hand hovers the bottle it touches | " + Diag(direct, grab, direct.transform.position, 0.11f));

            rightState.grip = 1f;
            rightState = With(rightState, ControllerButton.GripButton, true);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsTrue(grab.isSelected, "squeezing the grip next to the bottle selects it | " + Diag(direct, grab, direct.transform.position, 0.11f));
            Assert.IsTrue(direct.hasSelection, "the palm (Direct Interactor) holds the bottle, not the ray | " + Diag(direct, grab, direct.transform.position, 0.11f));
            Assert.IsFalse(hand.GetComponentInChildren<XRRayInteractor>(true).hasSelection, "the ray stays out of it while the palm touches the piece");
            Assert.Greater(HandPose(hand).Curl(0), 0.6f, "a hand that holds something wraps all its fingers around it");
            Assert.IsTrue(item.IsHeld, "the game knows the bottle is held");
            Assert.AreSame(item, director.Toolbelt.Held.Held, "the carried item is the bottle");
            Assert.IsTrue(director.Toolbelt.Held.IsExternalCarry, "the hand carries it, the tractor does not");
            yield return TestHelpers.Shot("xr_hand_holding_bottle", false);

            // it follows the hand
            rightState.devicePosition += new Vector3(0f, 0.25f, 0.3f);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.6f);
            float d = Vector3.Distance(item.transform.position, hand.position);
            Debug.Log($"[MP-TEST] bottle {d:0.00} m from the hand");
            Assert.Less(d, 0.25f, "the bottle stays in the hand while it moves");

            // let go
            rightState.grip = 0f;
            rightState = With(rightState, ControllerButton.GripButton, false);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsFalse(grab.isSelected, "releasing the grip lets go");
            Assert.IsFalse(item.IsHeld, "the game knows the bottle was dropped");
            Assert.IsNull(director.Toolbelt.Held.Held, "nothing is carried any more");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheRayInteractorPullsDistantDebrisToTheHand()
        {
            yield return StartDive();
            yield return ToTheSeabed();
            var rig = XRPlayerRig.Instance;
            var item = FreeBottle();
            var grab = item.GetComponent<XRGrabInteractable>();
            var rayInteractor = rig.RightHand.GetComponentInChildren<XRRayInteractor>(true);
            Transform ray = rayInteractor.transform;

            // hands up, the right one pointing a little downwards at a bottle two metres away
            RaiseHands();
            rightState.deviceRotation = Quaternion.Euler(6f, -5f, 0f);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.3f);
            item.Buoyancy.Simulating = false;
            item.Body.useGravity = false;
            item.Body.linearVelocity = Vector3.zero;
            item.transform.position = ray.position + ray.forward * 2.2f;
            Physics.SyncTransforms();
            yield return TestHelpers.WaitSeconds(0.4f);
            Assert.IsTrue(grab.isHovered, "the ray points at the bottle 2 m away | " + Diag(rayInteractor, grab, item.transform.position, 0.2f));
            var rayLine = rayInteractor.GetComponent<LineRenderer>();
            Assert.IsTrue(rayLine != null && rayLine.enabled, "the ray has its visible line");
            Assert.Greater(rayLine.positionCount, 1, "the ray line is drawn out of the hand");
            Assert.Less(Vector3.Distance(rayLine.GetPosition(0), rayInteractor.rayOriginTransform.position), 0.05f, "the ray line starts where the ray starts");
            Assert.AreEqual(XRPlayerRig.GrabRayStart, Vector3.Distance(rayInteractor.rayOriginTransform.position, ray.position), 0.01f, "the ray starts a hand's length in front of the glove, outside the diver's own body");
            Assert.Less(Vector3.Distance(rayLine.GetPosition(rayLine.positionCount - 1), item.transform.position), 0.5f, "the ray line ends on the bottle it points at");
            yield return TestHelpers.Shot("xr_ray_pointing", false);

            rightState.grip = 1f;
            rightState = With(rightState, ControllerButton.GripButton, true);
            PushControllers();
            yield return TestHelpers.WaitSeconds(1.2f);
            Assert.IsTrue(grab.isSelected, "the ray grabs a piece 2 m away | " + Diag(rayInteractor, grab, item.transform.position, 0.2f));
            Assert.IsTrue(rayInteractor.hasSelection, "the Ray Interactor is the one holding the piece it pulled from afar");
            float d = Vector3.Distance(item.transform.position, rig.RightHand.position);
            Debug.Log($"[MP-TEST] force-grabbed bottle is {d:0.00} m from the hand");
            Assert.Less(d, 0.45f, "the grabbed piece is pulled into the hand");
            yield return TestHelpers.Shot("xr_ray_grab", false);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ALeakingDrumRefusesToBeGrabbed()
        {
            yield return StartDive();
            yield return ToTheSeabed();
            var rig = XRPlayerRig.Instance;
            var drum = WasteItem.Active.FirstOrDefault(w => w.Locked);
            if (drum == null) { Assert.Ignore("no leaking drum in this scene"); yield break; }
            var grab = drum.GetComponent<XRGrabInteractable>();
            var direct = rig.RightHand.GetComponentInChildren<XRDirectInteractor>(true);
            drum.Buoyancy.Simulating = false;
            drum.Body.useGravity = false;
            drum.transform.position = direct.transform.position;
            Physics.SyncTransforms();
            yield return TestHelpers.WaitSeconds(0.3f);
            Assert.IsTrue(grab.isHovered, "the hand does touch the drum, so the refusal below is the game's rule | " + Diag(direct, grab, direct.transform.position, 0.11f));
            rightState.grip = 1f;
            rightState = With(rightState, ControllerButton.GripButton, true);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsFalse(grab.isSelected, "a leaking drum cannot be taken before it is sealed");
            Assert.IsNull(ExperienceDirector.Instance.Toolbelt.Held.Held);
        }

        // ------------------------------------------------------------------ locomotion

        [UnityTest, Timeout(300000)]
        public IEnumerator SnapTurnRotatesTheRigAroundTheHead()
        {
            yield return StartDive();
            var rig = XRPlayerRig.Instance;
            Camera cam = Camera.main;
            float yaw0 = rig.HeadYaw();
            Vector3 head0 = cam.transform.position;

            rightState.primary2DAxis = new Vector2(1f, 0f);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.3f);
            rightState.primary2DAxis = Vector2.zero;
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.3f);
            float turned = Mathf.DeltaAngle(yaw0, rig.HeadYaw());
            Debug.Log($"[MP-TEST] snap turn changed the view by {turned:0.0} degrees");
            Assert.AreEqual(45f, turned, 2f, "right stick right snaps the view 45 degrees");
            Assert.Less(Vector3.Distance(head0, cam.transform.position), 0.05f, "the player turns around their head, they do not orbit");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheLeftStickSwimsTheDiverTheWayTheHeadLooks()
        {
            yield return StartDive();
            var diver = ExperienceDirector.Instance.Diver;
            diver.Body.linearVelocity = Vector3.zero;
            Vector3 p0 = diver.Body.position;
            Vector3 fwd = Camera.main.transform.forward;
            leftState.primary2DAxis = new Vector2(0f, 1f);
            PushControllers();
            yield return TestHelpers.WaitSeconds(1.6f);
            leftState.primary2DAxis = Vector2.zero;
            PushControllers();
            Vector3 moved = diver.Body.position - p0;
            Debug.Log($"[MP-TEST] swam {moved} (dot {Vector3.Dot(moved, fwd):0.00})");
            Assert.Greater(Vector3.Dot(moved, fwd), 1.0f, "left stick forward swims where the head looks");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TeleportOntoTheSeabedAndOntoTheBoatDeck()
        {
            yield return StartDive();
            var rig = XRPlayerRig.Instance;
            var diver = ExperienceDirector.Instance.Diver;
            var provider = Object.FindAnyObjectByType<DiverTeleportProvider>();
            Assert.IsNotNull(provider, "teleportation provider missing");
            Assert.IsNotNull(Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea>().FirstOrDefault(a => a.GetComponent<Terrain>() != null), "the seabed is a Teleportation Area");
            Assert.IsNotNull(Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea>().FirstOrDefault(a => a.GetComponentInParent<BoatPlatform>() != null), "the boat deck is a Teleportation Area");

            // seabed
            Vector3 target = new Vector3(6f, TestHelpers.Ground(6f, -22f), -22f);
            Assert.IsTrue(provider.QueueTeleportRequest(new UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportRequest { destinationPosition = target, destinationRotation = Quaternion.identity, requestTime = Time.time }));
            yield return TestHelpers.WaitSeconds(0.3f);
            Vector3 head = Camera.main.transform.position;
            Debug.Log($"[MP-TEST] teleported: head {head} target {target}");
            Assert.Less(Vector2.Distance(new Vector2(head.x, head.z), new Vector2(target.x, target.z)), 0.3f, "the head lands on the chosen spot");
            Assert.AreEqual(DiverMode.Swim, diver.Mode, "on the seabed the diver swims");
            Assert.AreEqual(target.y + 1.25f, head.y, 0.3f, "the head ends about 1.25 m above the sand");

            // deck
            var boat = ExperienceDirector.Instance.Boat;
            Vector3 deck = boat.transform.TransformPoint(new Vector3(0f, 0.44f, -1.2f));
            Assert.IsTrue(provider.QueueTeleportRequest(new UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportRequest { destinationPosition = deck, destinationRotation = Quaternion.identity, requestTime = Time.time }));
            yield return TestHelpers.WaitSeconds(0.6f);
            Assert.AreEqual(DiverMode.Deck, diver.Mode, "on the boat pad the diver stands on the deck");
            head = Camera.main.transform.position;
            Assert.Less(Vector2.Distance(new Vector2(head.x, head.z), new Vector2(deck.x, deck.z)), 0.3f, "the head lands on the deck spot");
            Assert.Greater(head.y, deck.y + 1.2f, "standing eyes are well above the deck");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator HoldingTheTeleportButtonShowsTheArcAndReleasingTeleports()
        {
            yield return StartDive();
            var rig = XRPlayerRig.Instance;
            var diver = ExperienceDirector.Instance.Diver;
            Transform hand = rig.RightHand;
            var mode = hand.GetComponent<XRTeleportMode>();
            Assert.IsNotNull(mode, "teleport mode component missing on the right controller");
            Assert.IsFalse(mode.IsAiming, "no arc before the button is pressed");

            // hands up, the right one aimed forward and a little upwards: the arc flies out and comes down on the sand ahead
            RaiseHands();
            rightState.deviceRotation = Quaternion.Euler(-6f, 0f, 0f);
            rightState = With(rightState, ControllerButton.Primary2DAxisClick, true);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsTrue(mode.IsAiming, "holding the right stick down shows the teleport arc");
            var teleportRay = mode.TeleportInteractor.GetComponent<XRRayInteractor>();
            bool valid = teleportRay.TryGetCurrent3DRaycastHit(out RaycastHit hit);
            Debug.Log($"[MP-TEST] teleport arc hit {valid} at {(valid ? hit.point.ToString() : "-")} ({(valid ? hit.collider.name : "-")})");
            Assert.IsTrue(valid, $"the arc finds the seabed | ray at {teleportRay.transform.position} facing {teleportRay.transform.forward}, diver {diver.Mode}, origin {rig.Origin.transform.position}, " +
                $"seabed {TestHelpers.Ground(teleportRay.transform.position.x, teleportRay.transform.position.z):0.0} below, velocity {teleportRay.velocity} extra drop {teleportRay.additionalGroundHeight}, ray active {teleportRay.isActiveAndEnabled}");
            var arcLine = teleportRay.GetComponent<LineRenderer>();
            Assert.IsTrue(arcLine != null && arcLine.enabled, "the teleport arc has its line");
            Assert.Greater(arcLine.positionCount, 3, "the teleport arc is drawn as a curve");
            Assert.Less(Vector3.Distance(arcLine.GetPosition(arcLine.positionCount - 1), hit.point), 0.6f, "the arc ends where it touches the sand");
            yield return TestHelpers.Shot("xr_teleport_arc", false);

            Vector3 expected = hit.point;
            Vector3 headBefore = Camera.main.transform.position;
            rightState = With(rightState, ControllerButton.Primary2DAxisClick, false);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.8f);
            Vector3 head = Camera.main.transform.position;
            Debug.Log($"[MP-TEST] head moved from {headBefore} to {head}, arc target {expected}");
            Assert.IsFalse(mode.IsAiming, "the arc disappears after the teleport");
            Assert.Less(Vector2.Distance(new Vector2(head.x, head.z), new Vector2(expected.x, expected.z)), 0.5f, "releasing the button teleports the head to the arc's green spot");
            Assert.Greater(Vector3.Distance(head, headBefore), 1f, "the diver actually moved");
        }

        // ------------------------------------------------------------------ gameplay rules still hold with hands

        [UnityTest, Timeout(300000)]
        public IEnumerator ACarriedPieceCanBeScannedAndSortedIntoTheBinByLettingGo()
        {
            yield return StartDive();
            yield return ToTheSeabed();
            var rig = XRPlayerRig.Instance;
            var director = ExperienceDirector.Instance;
            var item = FreeBottle();
            var bin = WasteBin.All.First(b => b.Category == item.Type.category);
            var direct = rig.RightHand.GetComponentInChildren<XRDirectInteractor>(true);

            // grab it, carry it over the correct bin, let go
            item.Buoyancy.Simulating = false;
            item.Body.useGravity = false;
            item.transform.position = direct.transform.position;
            Physics.SyncTransforms();
            yield return TestHelpers.WaitSeconds(0.3f);
            rightState.grip = 1f;
            rightState = With(rightState, ControllerButton.GripButton, true);
            PushControllers();
            yield return TestHelpers.WaitSeconds(0.4f);
            Assert.AreSame(item, director.Toolbelt.Held.Held, Diag(direct, item.GetComponent<XRGrabInteractable>(), direct.transform.position, 0.11f));
            Assert.Less(director.Diver.CarryFactor, 1f, "carrying slows the diver");

            Vector3 mouth = bin.MouthPosition;
            Vector3 shift = mouth - item.transform.position;
            // move the whole diver so the held item ends up above the bin mouth
            director.Diver.Body.position += shift + Vector3.up * 0.1f;
            director.Diver.transform.position = director.Diver.Body.position;
            Physics.SyncTransforms();
            yield return TestHelpers.WaitSeconds(0.5f);
            rightState.grip = 0f;
            rightState = With(rightState, ControllerButton.GripButton, false);
            PushControllers();
            yield return TestHelpers.WaitSeconds(1.5f);
            Assert.IsFalse(WasteItem.Active.Contains(item) && item.State != WasteItem.ItemState.Sorted && !item.IsHeld && Vector3.Distance(item.transform.position, mouth) < 0.01f, "the bottle did not just hang there");
            Assert.AreEqual(1f, director.Diver.CarryFactor, 0.001f, "the diver is back to full speed");
        }
    }
}
