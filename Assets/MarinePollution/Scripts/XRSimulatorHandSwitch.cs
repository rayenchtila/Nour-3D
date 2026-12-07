using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Helper for the XR Interaction Simulator (the keyboard-and-mouse stand-in for a headset): two letter keys.
    /// <b>F</b> hands the mouse and keyboard over to the other hand - left, right, left, right... <b>B</b> moves <b>B</b>oth hands at the
    /// same time. The simulator's own keys are the square brackets (both at once for two hands), which are hard to reach on many keyboards.
    /// It presses the simulator's own bracket keys on the player's behalf, so the simulator, its on-screen help and the hands behave exactly
    /// as if the brackets had been typed. The simulator takes the camera away from the keys whenever a bracket is used (the keys then move the
    /// hands alone and the view stays still), so when the camera was moving with the hands before F or B it presses the simulator's Tab key
    /// as well, which gives the camera back: the view keeps moving with the hands. If the player had switched the camera off (Tab) it stays off.
    /// It starts by itself when a scene loads and does nothing unless the simulator is running (so it is inert with a real headset,
    /// on the desktop and in a build).
    /// </summary>
    public sealed class XRSimulatorHandSwitch : MonoBehaviour
    {
        const string SwitchKeyPath = "<Keyboard>/f";
        const string BothKeyPath = "<Keyboard>/b";
        const int MaxSettleFrames = 30;   // how long to wait for the simulator to act on the bracket keys before giving up on the camera

        InputAction switchKey;
        InputAction bothKey;
        bool switchRequested;
        bool bothRequested;
        bool keysDown;         // heldA / heldB are down on the player's behalf, released on the next frame
        Key heldA = Key.None;
        Key heldB = Key.None;
        bool settling;         // the camera was moving with the hands: wait for the simulator to act on the brackets, then give it back
        bool expectLeft;       // the hands the simulator will be on when it has acted on the brackets
        bool expectRight;
        int waited;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create() => EnsureExists();

        /// <summary>The one switch of the session (created on first use, it survives scene loads).</summary>
        public static XRSimulatorHandSwitch EnsureExists()
        {
            var existing = FindAnyObjectByType<XRSimulatorHandSwitch>();
            if (existing != null) return existing;
            var go = new GameObject("XR Simulator Hand Switch (F, B)");
            DontDestroyOnLoad(go);
            return go.AddComponent<XRSimulatorHandSwitch>();
        }

        void OnEnable()
        {
            switchKey = new InputAction("Switch hand", InputActionType.Button, SwitchKeyPath);
            switchKey.performed += OnSwitchKey;
            switchKey.Enable();
            bothKey = new InputAction("Both hands", InputActionType.Button, BothKeyPath);
            bothKey.performed += OnBothKey;
            bothKey.Enable();
        }

        void OnDisable()
        {
            if (keysDown && Keyboard.current != null) SetKeys(Keyboard.current, heldA, heldB, false);   // never leave a key pressed behind
            Forget();
            if (switchKey != null)
            {
                switchKey.performed -= OnSwitchKey;
                switchKey.Disable();
                switchKey.Dispose();
                switchKey = null;
            }
            if (bothKey != null)
            {
                bothKey.performed -= OnBothKey;
                bothKey.Disable();
                bothKey.Dispose();
                bothKey = null;
            }
        }

        void OnSwitchKey(InputAction.CallbackContext context) => switchRequested = true;
        void OnBothKey(InputAction.CallbackContext context) => bothRequested = true;

        void Forget()
        {
            switchRequested = bothRequested = keysDown = settling = false;
            heldA = heldB = Key.None;
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) { Forget(); return; }

            if (keysDown)
            {
                SetKeys(keyboard, heldA, heldB, false);
                keysDown = false;
                heldA = heldB = Key.None;
                return;
            }

            if (settling)
            {
                GiveTheCameraBack(keyboard);
                return;
            }

            if (!switchRequested && !bothRequested) return;

            XRInteractionSimulator simulator = XRInteractionSimulator.instance;
            bool both = bothRequested;
            switchRequested = bothRequested = false;
            if (simulator == null) return;

            bool left = simulator.currentState.manipulatingLeftDevice;
            bool right = simulator.currentState.manipulatingRightDevice;
            if (both)
            {
                // both brackets in the same frame = both hands. Pressed again while both already move, the simulator would switch to its hand-tracking
                // mode (the gloves would stop), so a second B does nothing.
                if (left && right) return;
                heldA = Key.LeftBracket;
                heldB = Key.RightBracket;
                expectLeft = true;
                expectRight = true;
            }
            else
            {
                // left now (or both): hand it to the right one; anything else (right, the headset): hand it to the left one
                heldA = left ? Key.RightBracket : Key.LeftBracket;
                heldB = Key.None;
                expectLeft = !left;
                expectRight = left;
            }
            settling = simulator.currentState.manipulatingFPS;   // the camera moves with the hands now: it has to keep doing so
            waited = 0;
            SetKeys(keyboard, heldA, heldB, true);
            keysDown = true;
        }

        /// <summary>
        /// Once the simulator has acted on the bracket keys (it is on the hand(s) asked for) and it has dropped the camera, presses its Tab key
        /// ("cycle devices": a hand without the camera gets the camera back). Gives up quietly if the simulator never acts.
        /// </summary>
        void GiveTheCameraBack(Keyboard keyboard)
        {
            XRInteractionSimulator simulator = XRInteractionSimulator.instance;
            if (simulator == null) { settling = false; return; }

            var state = simulator.currentState;
            bool switched = state.manipulatingLeftDevice == expectLeft && state.manipulatingRightDevice == expectRight;
            if (!switched && ++waited < MaxSettleFrames) return;   // the simulator has not acted on the bracket keys yet

            settling = false;
            if (!switched || state.manipulatingFPS) return;        // it never acted, or it kept the camera: nothing to give back

            heldA = Key.Tab;
            heldB = Key.None;
            SetKeys(keyboard, heldA, heldB, true);
            keysDown = true;
        }

        /// <summary>Presses or releases one or two keys in a single event, without disturbing the others (keys are single bits of one state block).</summary>
        static void SetKeys(Keyboard keyboard, Key a, Key b, bool down)
        {
            using (StateEvent.From(keyboard, out InputEventPtr eventPtr))
            {
                if (a != Key.None) keyboard[a].WriteValueIntoEvent(down ? 1f : 0f, eventPtr);
                if (b != Key.None) keyboard[b].WriteValueIntoEvent(down ? 1f : 0f, eventPtr);
                InputSystem.QueueEvent(eventPtr);
            }
        }
    }
}
