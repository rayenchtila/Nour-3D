using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Composites;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// The XR Interaction Simulator's hand keys: with the real simulator (the sample prefab) running, the letter F hands the keyboard and
    /// mouse over from one hand to the other, the letter B moves both hands at the same time, the camera keeps moving with the hands, and the
    /// simulator's own bracket keys still work.
    /// </summary>
    public sealed class XRHandSwitchTests : InputTestFixture
    {
        const string SimulatorPrefab = "Assets/Samples/XR Interaction Toolkit/3.6.1/XR Interaction Simulator/XR Interaction Simulator.prefab";

        Keyboard keyboard;
        GameObject simulatorObject;
        GameObject cameraObject;
        XRInteractionSimulator sim;

        public override void Setup()
        {
            base.Setup();
            // the fixture starts from a clean Input System: bring back what the XR toolkit registers at startup
            // (with the product matchers the simulator's device manager looks its devices up by)
            InputSystem.RegisterLayout<XRSimulatedHMD>(matches: new InputDeviceMatcher().WithProduct(nameof(XRSimulatedHMD)));
            InputSystem.RegisterLayout<XRSimulatedController>(matches: new InputDeviceMatcher().WithProduct(nameof(XRSimulatedController)));
            InputSystem.RegisterBindingComposite<Vector3FallbackComposite>();
            InputSystem.RegisterBindingComposite<QuaternionFallbackComposite>();
        }

        // The key is only queued, like the events of a real keyboard: the player loop's own input update processes it, the test never forces an
        // extra input update in between (a real session has none). It is held for 12 frames: a test key event is a copy of the WHOLE keyboard,
        // so releasing the key while one of the helper's own keys is still on its way would bring back a stale copy of that key (the helper
        // needs about 5 frames for its bracket keys and its Tab).
        IEnumerator Tap(ButtonControl key)
        {
            Press(key, queueEventOnly: true);
            for (int i = 0; i < 12; i++) yield return null;
            Release(key, queueEventOnly: true);
            for (int i = 0; i < 10; i++) yield return null;
        }

        /// <summary>The real simulator plus a fresh hand switch, running on the right hand like in the Editor.</summary>
        IEnumerator StartTheSimulator()
        {
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefab);
            Assert.IsNotNull(prefab, "the XR Interaction Simulator sample is missing: " + SimulatorPrefab);
            // the simulator only moves the head and the hands when it finds a main camera (the game's XR camera is one)
            cameraObject = new GameObject("Test Main Camera") { tag = "MainCamera" };
            cameraObject.AddComponent<Camera>();
            simulatorObject = Object.Instantiate(prefab);

            // a switch created when the Play session started belongs to the input state before this test's sandbox: start a fresh one
            foreach (var old in Object.FindObjectsByType<XRSimulatorHandSwitch>(FindObjectsSortMode.None)) Object.Destroy(old.gameObject);
            yield return null;
            XRSimulatorHandSwitch.EnsureExists();
            for (int i = 0; i < 10; i++) yield return null;

            sim = XRInteractionSimulator.instance;
            Assert.IsNotNull(sim, "the simulator is running");
            Assert.IsTrue(sim.currentState.manipulatingRightDevice, "the simulator starts on the right hand");
            Assert.IsTrue(sim.currentState.manipulatingFPS, "the simulator starts with the camera moving with the hand");

            // the simulator ignores movement keys during the first second of a Play session (to skip a huge first mouse delta)
            yield return new WaitUntil(() => Time.time > 2f);
        }

        void DestroyTheSimulator()
        {
            if (simulatorObject != null) Object.Destroy(simulatorObject);
            if (cameraObject != null) Object.Destroy(cameraObject);
        }

        /// <summary>A simulator destroyed at the end of a test needs two frames to be gone before the next test starts.</summary>
        IEnumerator TwoFramesAfterTheSimulatorIsGone()
        {
            yield return null;
            yield return null;
        }

        /// <summary>Where the simulated headset (the camera) is.</summary>
        Vector3 HeadPosition()
        {
            var head = InputSystem.GetDevice<XRSimulatedHMD>();
            Assert.IsNotNull(head, "the simulated headset exists");
            return head.devicePosition.ReadValue();
        }

        /// <summary>Holds a key down for half a second and returns how far the head moved meanwhile (the simulator moves by seconds, not by frames).</summary>
        IEnumerator HoldAndMeasureTheHead(ButtonControl key, System.Action<float> result)
        {
            Vector3 before = HeadPosition();
            Press(key, queueEventOnly: true);
            yield return new WaitForSeconds(0.5f);
            Release(key, queueEventOnly: true);
            for (int i = 0; i < 3; i++) yield return null;
            result(Vector3.Distance(before, HeadPosition()));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheLetterFSwitchesTheSimulatorFromOneHandToTheOther()
        {
            try
            {
                yield return StartTheSimulator();

                yield return Tap(keyboard.fKey);
                Assert.IsTrue(sim.currentState.manipulatingLeftDevice && !sim.currentState.manipulatingRightDevice, "F hands the mouse and keyboard to the left hand");
                yield return Tap(keyboard.fKey);
                Assert.IsTrue(sim.currentState.manipulatingRightDevice && !sim.currentState.manipulatingLeftDevice, "F again hands them back to the right hand");
                yield return Tap(keyboard.fKey);
                Assert.IsTrue(sim.currentState.manipulatingLeftDevice && !sim.currentState.manipulatingRightDevice, "and once more to the left hand");

                // the simulator's own keys keep working
                yield return Tap(keyboard.rightBracketKey);
                Assert.IsTrue(sim.currentState.manipulatingRightDevice && !sim.currentState.manipulatingLeftDevice, "] still picks the right hand");
                yield return Tap(keyboard.leftBracketKey);
                Assert.IsTrue(sim.currentState.manipulatingLeftDevice && !sim.currentState.manipulatingRightDevice, "[ still picks the left hand");
            }
            finally
            {
                DestroyTheSimulator();
            }
            yield return TwoFramesAfterTheSimulatorIsGone();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheLetterBMovesBothHandsAtTheSameTime()
        {
            try
            {
                yield return StartTheSimulator();

                yield return Tap(keyboard.bKey);
                Assert.IsTrue(sim.manipulatingLeftController && sim.manipulatingRightController, "B moves both hands");

                // a second B must not do what the simulator's own two-bracket gesture does the second time (switch to hand tracking: the gloves would stop)
                yield return Tap(keyboard.bKey);
                Assert.IsTrue(sim.manipulatingLeftController && sim.manipulatingRightController, "B again leaves both hands moving");
                Assert.AreEqual(SimulatedDeviceLifecycleManager.DeviceMode.Controller, sim.currentState.deviceMode, "the simulator is still on controllers, not on hand tracking");

                // F from both hands: back to one hand, then the other
                yield return Tap(keyboard.fKey);
                Assert.IsTrue(sim.currentState.manipulatingRightDevice && !sim.currentState.manipulatingLeftDevice, "F after B leaves the right hand");
                yield return Tap(keyboard.fKey);
                Assert.IsTrue(sim.currentState.manipulatingLeftDevice && !sim.currentState.manipulatingRightDevice, "and the next F the left hand");

                // B from one hand: both again; the simulator's own keys still work afterwards
                yield return Tap(keyboard.bKey);
                Assert.IsTrue(sim.manipulatingLeftController && sim.manipulatingRightController, "B from the left hand: both hands again");
                yield return Tap(keyboard.rightBracketKey);
                Assert.IsTrue(sim.currentState.manipulatingRightDevice && !sim.currentState.manipulatingLeftDevice, "] picks the right hand again");
            }
            finally
            {
                DestroyTheSimulator();
            }
            yield return TwoFramesAfterTheSimulatorIsGone();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheCameraKeepsMovingWithTheHandsAfterFAndB()
        {
            try
            {
                yield return StartTheSimulator();
                float moved = 0f;

                yield return HoldAndMeasureTheHead(keyboard.wKey, d => moved = d);
                Assert.Greater(moved, 0.05f, "on the right hand W moves the camera (the starting behaviour)");

                // F: the left hand, and the camera still moves with it
                yield return Tap(keyboard.fKey);
                Assert.IsTrue(sim.currentState.manipulatingLeftDevice && !sim.currentState.manipulatingRightDevice, "F: the left hand");
                Assert.IsTrue(sim.currentState.manipulatingFPS, "F keeps the camera moving with the hand");
                yield return HoldAndMeasureTheHead(keyboard.wKey, d => moved = d);
                Assert.Greater(moved, 0.05f, "after F, W still moves the camera");

                // F again: the right hand
                yield return Tap(keyboard.fKey);
                Assert.IsTrue(sim.currentState.manipulatingRightDevice && !sim.currentState.manipulatingLeftDevice, "F again: the right hand");
                Assert.IsTrue(sim.currentState.manipulatingFPS, "the camera still moves with the hand");
                yield return HoldAndMeasureTheHead(keyboard.wKey, d => moved = d);
                Assert.Greater(moved, 0.05f, "after F again, W still moves the camera");

                // B: both hands, and the camera moves with them
                yield return Tap(keyboard.bKey);
                Assert.IsTrue(sim.currentState.manipulatingLeftDevice && sim.currentState.manipulatingRightDevice, "B: both hands");
                Assert.IsTrue(sim.currentState.manipulatingFPS, "B keeps the camera moving with the hands");
                yield return HoldAndMeasureTheHead(keyboard.wKey, d => moved = d);
                Assert.Greater(moved, 0.05f, "after B, W moves the camera together with both hands");
                Assert.AreEqual(SimulatedDeviceLifecycleManager.DeviceMode.Controller, sim.currentState.deviceMode, "still on controllers, not on hand tracking");
            }
            finally
            {
                DestroyTheSimulator();
            }
            yield return TwoFramesAfterTheSimulatorIsGone();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ACameraThePlayerSwitchedOffWithTabStaysOffAfterFAndB()
        {
            try
            {
                yield return StartTheSimulator();
                float moved = 0f;

                // Tab takes the camera away from the hand (the simulator's own key): W moves the hand, not the camera
                yield return Tap(keyboard.tabKey);
                Assert.IsFalse(sim.currentState.manipulatingFPS, "Tab switches the camera off");
                yield return HoldAndMeasureTheHead(keyboard.wKey, d => moved = d);
                Assert.Less(moved, 0.001f, "with the camera off W does not move it");

                // F and B must not force it back on
                yield return Tap(keyboard.fKey);
                Assert.IsTrue(sim.currentState.manipulatingLeftDevice && !sim.currentState.manipulatingRightDevice, "F: the left hand");
                Assert.IsFalse(sim.currentState.manipulatingFPS, "F leaves the camera off, as the player chose");
                yield return Tap(keyboard.bKey);
                Assert.IsTrue(sim.currentState.manipulatingLeftDevice && sim.currentState.manipulatingRightDevice, "B: both hands");
                Assert.IsFalse(sim.currentState.manipulatingFPS, "B leaves the camera off, as the player chose");

                // Tab again: the camera is back with both hands
                yield return Tap(keyboard.tabKey);
                Assert.IsTrue(sim.currentState.manipulatingFPS, "Tab brings the camera back");
                Assert.IsTrue(sim.currentState.manipulatingLeftDevice && sim.currentState.manipulatingRightDevice, "and both hands are still the ones moving");
                yield return HoldAndMeasureTheHead(keyboard.wKey, d => moved = d);
                Assert.Greater(moved, 0.05f, "with the camera back W moves it with both hands");
            }
            finally
            {
                DestroyTheSimulator();
            }
            yield return TwoFramesAfterTheSimulatorIsGone();
        }
    }
}
