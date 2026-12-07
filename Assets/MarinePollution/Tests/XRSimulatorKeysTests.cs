using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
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
    /// What a player without a headset really does: the real XR Interaction Simulator (the sample prefab) and the real keys, nothing else.
    /// </summary>
    public sealed class XRSimulatorKeysTests : InputTestFixture
    {
        const string SimulatorPrefab = "Assets/Samples/XR Interaction Toolkit/3.6.1/XR Interaction Simulator/XR Interaction Simulator.prefab";

        public override void Setup()
        {
            base.Setup();
            InputSystem.RegisterLayout<XRSimulatedHMD>(matches: new InputDeviceMatcher().WithProduct(nameof(XRSimulatedHMD)));
            InputSystem.RegisterLayout<XRSimulatedController>(matches: new InputDeviceMatcher().WithProduct(nameof(XRSimulatedController)));
            InputSystem.RegisterBindingComposite<Vector3FallbackComposite>();
            InputSystem.RegisterBindingComposite<QuaternionFallbackComposite>();
            XRPlayerRig.DefaultMode = XRPlayMode.Auto;
            TestHelpers.XRForNextLoad = true;
        }

        public override void TearDown()
        {
            XRPlayerRig.DefaultMode = XRPlayMode.Desktop;
            TestHelpers.XRForNextLoad = false;
            base.TearDown();
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        Mouse aimMouse;
        Camera aimCam;
        WasteItem aimItem;

        // what a dive on the sand with a bottle needs (filled by DiveOnTheSandWithABottle)
        Keyboard keyboard;
        Mouse mouse;
        GameObject simulatorObject;
        ExperienceDirector dir;
        DiverController diver;
        DiverTeleportProvider provider;
        XRPlayerRig rig;
        XRInteractionSimulator sim;
        Camera cam;
        WasteItem item;
        XRGrabInteractable grab;
        WasteBin bin;
        Vector3 spot;

        /// <summary>Waits while the pointer follows the piece on the screen, like a player who keeps the mouse on what they want to pick up (the head sways a little in the water).</summary>
        IEnumerator AimFor(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
            {
                HoldStill();
                PointAtTheItem();
                yield return null;
            }
        }

        /// <summary>Keeps the pointer on the piece until the hand has grabbed it (or the time is up).</summary>
        IEnumerator AimUntilGrabbed(XRGrabInteractable g, float maxSeconds)
        {
            float end = Time.unscaledTime + maxSeconds;
            while (Time.unscaledTime < end && !g.isSelected)
            {
                HoldStill();
                PointAtTheItem();
                yield return null;
            }
            yield return TestHelpers.WaitSeconds(0.3f);
        }

        void PointAtTheItem()
        {
            Vector3 p = aimCam.WorldToScreenPoint(aimItem.transform.position);
            Set(aimMouse.position, new Vector2(p.x, p.y));
        }

        /// <summary>The piece floats where it was put (the game's buoyancy and gravity would let it drift and sink between two frames of the test).</summary>
        void HoldStill()
        {
            if (aimItem == null || aimItem.IsHeld) return;
            aimItem.Buoyancy.Simulating = false;
            aimItem.Body.useGravity = false;
            aimItem.Body.linearVelocity = Vector3.zero;
            aimItem.Body.angularVelocity = Vector3.zero;
        }

        void PlaceBottleInFront(float ahead)
        {
            HoldStill();
            Vector3 ff = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            item.transform.position = cam.transform.position + ff * ahead + Vector3.down * 0.6f + Vector3.Cross(Vector3.up, ff) * -0.5f;   // a little to the left, lower than the head
            Physics.SyncTransforms();
            PointAtTheItem();
        }

        /// <summary>The scene with the real simulator, the dive started with key 1, the diver on flat sand, a bottle held still 2.2 m ahead and the pointer on it.</summary>
        IEnumerator DiveOnTheSandWithABottle()
        {
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            yield return TestHelpers.LoadScene();
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefab);
            Assert.IsNotNull(prefab, "the XR Interaction Simulator sample is missing");
            simulatorObject = Object.Instantiate(prefab);
            yield return TestHelpers.WaitUntil(() => XRPlayerRig.Active, 10f, "the VR rig switching on for the simulated headset");
            yield return Frames(20);
            dir = ExperienceDirector.Instance;
            diver = dir.Diver;

            // a hand switch made when the Play session started belongs to the input state before this test's sandbox: start a fresh one
            foreach (var old in Object.FindObjectsByType<XRSimulatorHandSwitch>(FindObjectsSortMode.None)) Object.Destroy(old.gameObject);
            yield return null;
            XRSimulatorHandSwitch.EnsureExists();
            yield return Frames(4);

            Press(keyboard.digit1Key);
            yield return Frames(6);
            Release(keyboard.digit1Key);
            yield return TestHelpers.WaitSeconds(1.0f);
            Assert.AreEqual(GameState.Diving, dir.State, "key 1 starts the dive");

            // to the sand (the arc itself is tested in the first test)
            provider = Object.FindAnyObjectByType<DiverTeleportProvider>();
            spot = new Vector3(0f, TestHelpers.Ground(0f, -6f), -6f);       // flat sand, the five bins are 6 m straight ahead
            provider.QueueTeleportRequest(new TeleportRequest { destinationPosition = spot, destinationRotation = Quaternion.identity, requestTime = Time.time });
            yield return TestHelpers.WaitSeconds(1.0f);
            Assert.AreEqual(DiverMode.Swim, diver.Mode, "the diver is in the water");

            rig = XRPlayerRig.Instance;
            sim = XRInteractionSimulator.instance;
            cam = Camera.main;
            item = System.Linq.Enumerable.First(WasteItem.Active, w => !w.Locked && w.Type.id == "pet_bottle");
            grab = item.GetComponent<XRGrabInteractable>();
            bin = System.Linq.Enumerable.First(WasteBin.All, b => b.Category == item.Type.category);
            aimMouse = mouse; aimCam = cam; aimItem = item;
            Debug.Log($"[MP-TEST] its bin {bin.name} mouth {bin.MouthPosition}; the hands' grip is a switch: {rig.GripIsASwitch}");

            // a bottle 2.2 m in front of the head, held still, and the pointer on it
            PlaceBottleInFront(2.2f);
            yield return AimFor(0.6f);
        }

        void DestroyTheSimulator()
        {
            if (simulatorObject != null) Object.Destroy(simulatorObject);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator WithTheSimulatorKeysYouStartTheDiveGetIntoTheWaterAndSwim()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            yield return TestHelpers.LoadScene();                      // no headset yet: the desktop scene
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefab);
            Assert.IsNotNull(prefab, "the XR Interaction Simulator sample is missing");
            var simulatorObject = Object.Instantiate(prefab);          // what the Editor does by itself on Play
            yield return TestHelpers.WaitUntil(() => XRPlayerRig.Active, 10f, "the VR rig switching on for the simulated headset");
            yield return Frames(20);

            var dir = ExperienceDirector.Instance;
            var diver = dir.Diver;
            Debug.Log($"[MP-TEST] state {dir.State}, diver {diver.Mode} at {diver.Body.position}");

            // 1 = the A button of the right hand: starts the dive
            Press(keyboard.digit1Key);
            yield return Frames(6);
            Release(keyboard.digit1Key);
            yield return TestHelpers.WaitSeconds(1.0f);
            Assert.AreEqual(GameState.Diving, dir.State, "key 1 (button A) starts the dive");
            Debug.Log($"[MP-TEST] after 1: {dir.State}, diver {diver.Mode} at {diver.Body.position}");

            // the mouse pointer aims the right hand (point and click); 3 = the right stick click: hold it to show the arc, release to go.
            // Find out how high the pointer must be for the arc to clear the boat and land on the sand.
            Debug.Log($"[MP-TEST] screen {Screen.width}x{Screen.height}");
            var arc = Object.FindAnyObjectByType<XRTeleportMode>();
            var rig = XRPlayerRig.Instance;
            foreach (float fraction in new[] { 0.5f, 0.45f, 0.4f, 0.35f })
            {
                Set(mouse.position, new Vector2(Screen.width * 0.5f, Screen.height * fraction));
                yield return Frames(10);
                Press(keyboard.digit3Key);
                yield return TestHelpers.WaitSeconds(0.7f);
                var tray = arc != null && arc.TeleportInteractor != null ? arc.TeleportInteractor.GetComponent<XRRayInteractor>() : null;
                string rayInfo = "no ray";
                if (tray != null)
                {
                    bool hit = tray.TryGetCurrent3DRaycastHit(out RaycastHit h);
                    rayInfo = $"hit={hit} {(hit ? h.collider.name + " at " + h.point : "")} hovering={tray.hasHover}";
                }
                Debug.Log($"[MP-TEST] pointer at {fraction:0.00} of the height, holding 3: aiming={(arc != null && arc.IsAiming)} rightHand forward {rig.RightHand.forward}; {rayInfo}");
                Release(keyboard.digit3Key);
                yield return TestHelpers.WaitSeconds(1.2f);
                Debug.Log($"[MP-TEST] after 3 at {fraction:0.00}: diver {diver.Mode} at {diver.Body.position}, head {diver.Head.position}");
                if (diver.Mode == DiverMode.Swim) break;
            }
            Assert.AreEqual(DiverMode.Swim, diver.Mode, "key 3 held then released teleports the diver into the water");

            // Left Shift + I = the left stick pushed forward: swim the way the head looks
            Vector3 before = diver.Body.position;
            Press(keyboard.leftShiftKey);
            Press(keyboard.iKey);
            yield return TestHelpers.WaitSeconds(2.0f);
            Release(keyboard.iKey);
            Release(keyboard.leftShiftKey);
            Vector3 moved = diver.Body.position - before;
            Debug.Log($"[MP-TEST] swam {moved} ({new Vector2(moved.x, moved.z).magnitude:0.0} m flat)");
            Assert.Greater(new Vector2(moved.x, moved.z).magnitude, 1.0f, "Left Shift + I (left stick forward) swims");

            // I (no Shift) = the right stick pushed up: rise (the diver is on the sand)
            float y0 = diver.Body.position.y;
            Press(keyboard.iKey);
            yield return TestHelpers.WaitSeconds(1.5f);
            Release(keyboard.iKey);
            Debug.Log($"[MP-TEST] I moved the diver {diver.Body.position.y - y0:0.00} m vertically");
            Assert.Greater(diver.Body.position.y - y0, 0.5f, "I (right stick up) rises");

            // the arrow keys turn the view (the head), and the diver swims the way it now looks
            Transform cam = Camera.main.transform;
            float yawBefore = cam.eulerAngles.y;
            Press(keyboard.rightArrowKey);
            yield return TestHelpers.WaitSeconds(1.0f);
            Release(keyboard.rightArrowKey);
            float turned = Mathf.Abs(Mathf.DeltaAngle(yawBefore, cam.eulerAngles.y));
            Debug.Log($"[MP-TEST] the right arrow turned the view {turned:0} degrees");
            Assert.Greater(turned, 10f, "the arrow keys turn the view");

            // after F (the other hand moves now) Shift + I still swims
            // (a hand switch made when the Play session started belongs to the input state before this test's sandbox: start a fresh one)
            foreach (var old in Object.FindObjectsByType<XRSimulatorHandSwitch>(FindObjectsSortMode.None)) Object.Destroy(old.gameObject);
            yield return null;
            XRSimulatorHandSwitch.EnsureExists();
            yield return Frames(4);
            Press(keyboard.fKey);
            yield return Frames(4);
            Release(keyboard.fKey);
            yield return Frames(8);
            var sim = XRInteractionSimulator.instance;
            Debug.Log($"[MP-TEST] after F: left hand moves={sim.currentState.manipulatingLeftDevice} right hand moves={sim.currentState.manipulatingRightDevice}");
            Vector3 before2 = diver.Body.position;
            Press(keyboard.leftShiftKey);
            Press(keyboard.iKey);
            yield return TestHelpers.WaitSeconds(1.5f);
            Release(keyboard.iKey);
            Release(keyboard.leftShiftKey);
            Vector3 moved2 = diver.Body.position - before2;
            Debug.Log($"[MP-TEST] after F, Shift + I swam {new Vector2(moved2.x, moved2.z).magnitude:0.0} m flat");
            Assert.IsTrue(sim.currentState.manipulatingLeftDevice && !sim.currentState.manipulatingRightDevice, "F hands the mouse and keyboard to the left hand");
            Assert.Greater(new Vector2(moved2.x, moved2.z).magnitude, 0.5f, "Shift + I still swims after F");

            Object.Destroy(simulatorObject);
            yield return null;      // the simulator switches itself off (and its key actions with it) before the next test's input sandbox starts
            yield return null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator WithTheSimulatorKeysYouScanGrabCarryAndSortAPieceOfDebris()
        {
            try
            {
                yield return DiveOnTheSandWithABottle();
                Debug.Log($"[MP-TEST] pointer on the bottle: hovered={grab.isHovered}, focus={(dir.Toolbelt.Focus.Current != null ? dir.Toolbelt.Focus.Current.GetType().Name : "none")} at {dir.Toolbelt.Focus.CurrentDistance:0.0} m");
                Assert.IsTrue(rig.GripIsASwitch, "with the simulator the grip of a hand is a switch");

                // Left Shift + T = the left trigger: scan what the hand points at (nothing is carried yet)
                Press(keyboard.leftShiftKey);
                Press(keyboard.tKey);
                yield return AimFor(2.5f);
                Release(keyboard.tKey);
                Release(keyboard.leftShiftKey);
                yield return AimFor(0.3f);
                Debug.Log($"[MP-TEST] after Left Shift + T on the pointed bottle: scanned={item.Scanned}");
                Assert.IsTrue(item.Scanned, "Left Shift + T (left trigger) scans the piece the pointer is on");

                // G = the grip of the right hand, tapped: the ray pulls the bottle into the hand, and the key is let go at once
                Press(keyboard.gKey);
                yield return AimUntilGrabbed(grab, 1.5f);
                Release(keyboard.gKey);
                yield return TestHelpers.WaitSeconds(0.8f);
                Debug.Log($"[MP-TEST] G tapped and let go: selected={grab.isSelected} carried={dir.Toolbelt.Held.Held == item}, {Vector3.Distance(item.transform.position, rig.RightHand.position):0.00} m from the hand");
                Assert.IsTrue(grab.isSelected, "one tap on G takes the bottle and the hand keeps it after the key is let go");
                Assert.AreSame(item, dir.Toolbelt.Held.Held, "the game counts the bottle as carried");

                // Left Shift (the left controller's keys) used to let go of the right grip: the piece stays now
                Press(keyboard.leftShiftKey);
                yield return TestHelpers.WaitSeconds(0.4f);
                bool shiftKeepsIt = grab.isSelected;
                Release(keyboard.leftShiftKey);

                // swim with it: Left Shift + I
                Vector3 carryStart = diver.Body.position;
                Press(keyboard.leftShiftKey);
                Press(keyboard.iKey);
                yield return TestHelpers.WaitSeconds(2.0f);
                Vector3 carried = diver.Body.position - carryStart;
                float gapWhileSwimming = Vector3.Distance(item.transform.position, rig.RightHand.position);
                bool swamWithIt = grab.isSelected;
                Debug.Log($"[MP-TEST] swam {new Vector2(carried.x, carried.z).magnitude:0.0} m with the bottle in the hand: selected={grab.isSelected} carried={dir.Toolbelt.Held.Held == item}, {gapWhileSwimming:0.00} m from the hand");

                // let go of the swim keys and drop the piece at once, while the diver still glides: it is dropped, not thrown
                Release(keyboard.iKey);
                Release(keyboard.leftShiftKey);
                yield return Frames(2);
                float glide = diver.Velocity.magnitude;
                Press(keyboard.gKey);
                yield return Frames(3);
                Release(keyboard.gKey);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                float itemSpeed = item.Body.linearVelocity.magnitude;
                Debug.Log($"[MP-TEST] G tapped again while gliding at {glide:0.00} m/s: selected={grab.isSelected} carried={dir.Toolbelt.Held.Held == item}, the piece moves at {itemSpeed:0.00} m/s");
                bool letGo = !grab.isSelected;

                Assert.IsTrue(shiftKeepsIt, "holding Left Shift no longer lets go of the piece");
                Assert.IsTrue(swamWithIt, "the piece stays in the hand while swimming with Left Shift + I");
                Assert.Less(gapWhileSwimming, 0.6f, "and it stays in the hand, it does not trail behind");
                Assert.Greater(glide, 0.3f, "(the diver was still gliding when the piece was dropped)");
                Assert.IsTrue(letGo, "G again lets the piece go");
                Assert.Less(itemSpeed, glide, "the piece is dropped, not thrown: it moves slower than the diver who let it go");
                // (that a piece let go over the right bin is sorted is tested with the controllers: ACarriedPieceCanBeScannedAndSortedIntoTheBinByLettingGo)
            }
            finally
            {
                DestroyTheSimulator();
            }
            yield return null;      // the simulator switches itself off (and its key actions with it) before the next test's input sandbox starts
            yield return null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator WithTheSimulatorMouseAClickTakesAPieceAndAnotherClickLetsGo()
        {
            try
            {
                yield return DiveOnTheSandWithABottle();
                Assert.IsTrue(grab.isHovered, "the pointer is on the bottle and the hand's ray hovers it");

                // a click is over in a moment: the left button is let go while the bottle is still on its way to the hand
                Press(mouse.leftButton);
                yield return Frames(4);
                Release(mouse.leftButton);
                yield return AimUntilGrabbed(grab, 1.5f);
                yield return TestHelpers.WaitSeconds(1.0f);
                float gap = Vector3.Distance(item.transform.position, rig.RightHand.position);
                Debug.Log($"[MP-TEST] one click on the bottle: selected={grab.isSelected} carried={dir.Toolbelt.Held.Held == item}, {gap:0.00} m from the hand");
                bool keptAfterTheClick = grab.isSelected;
                bool carried = dir.Toolbelt.Held.Held == item;

                // swim with it (Left Shift + I): still in the hand
                Press(keyboard.leftShiftKey);
                Press(keyboard.iKey);
                yield return TestHelpers.WaitSeconds(1.5f);
                bool swamWithIt = grab.isSelected;
                float gapSwimming = Vector3.Distance(item.transform.position, rig.RightHand.position);
                Release(keyboard.iKey);
                Release(keyboard.leftShiftKey);
                yield return TestHelpers.WaitSeconds(0.3f);
                Debug.Log($"[MP-TEST] swam with it: selected={grab.isSelected}, {gapSwimming:0.00} m from the hand");

                // another click lets it go
                Press(mouse.leftButton);
                yield return Frames(4);
                Release(mouse.leftButton);
                yield return TestHelpers.WaitSeconds(0.5f);
                Debug.Log($"[MP-TEST] second click: selected={grab.isSelected} carried={dir.Toolbelt.Held.Held == item}");
                bool letGo = !grab.isSelected;

                Assert.IsTrue(keptAfterTheClick, "one quick click takes the bottle and the hand keeps it");
                Assert.IsTrue(carried, "the game counts the bottle as carried");
                Assert.Less(gap, 0.6f, "the bottle came all the way to the hand");
                Assert.IsTrue(swamWithIt, "the bottle stays in the hand while swimming");
                Assert.Less(gapSwimming, 0.6f, "and it stays in the hand, it does not trail behind");
                Assert.IsTrue(letGo, "a second click lets the bottle go");
            }
            finally
            {
                DestroyTheSimulator();
            }
            yield return null;
            yield return null;
        }
    }
}
