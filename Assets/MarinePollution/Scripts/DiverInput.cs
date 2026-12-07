using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Thin wrapper over the "Diver" input action map. Gameplay code only talks to this class, so desktop,
    /// gamepad and XR-controller bindings (all declared in the .inputactions asset) are interchangeable.
    /// </summary>
    [DefaultExecutionOrder(-300)]
    public sealed class DiverInput : MonoBehaviour
    {
        public const string MapName = "Diver";

        [SerializeField] InputActionAsset actions;

        // Private copy of the asset: enable state and resolved bindings never leak between scene loads (e.g. "Restart dive").
        InputActionAsset runtimeActions;
        InputActionMap map;
        InputAction move, lookMouse, lookStick, vertical, boost, use, scan, release;
        InputAction toolNext, toolPrev, tool1, tool2, tool3, tool4;
        InputAction torch, codex, minimap, pause, confirm;
        bool bound;

        /// <summary>When false, all gameplay actions read as idle (menus, results…). Pause / codex stay live.</summary>
        public bool GameplayEnabled { get; set; } = true;
        public bool UsingGamepad { get; private set; }

        public void Configure(InputActionAsset asset) => actions = asset;

        /// <summary>True while the XR controller bindings (and only those) drive the gameplay actions.</summary>
        public bool XRBindingsActive { get; private set; }

        /// <summary>
        /// Switches the gameplay actions between the desktop schemes (keyboard + mouse, gamepad) and the XR controllers. In VR the keyboard and
        /// mouse belong to the headset simulator, so only bindings in the "XR" control group stay live.
        /// </summary>
        public void SetXRBindings(bool xr)
        {
            XRBindingsActive = xr;
            Bind();
            if (runtimeActions == null) return;
            if (xr) runtimeActions.bindingMask = InputBinding.MaskByGroup("XR");
            else runtimeActions.bindingMask = null;
        }

        void Awake() => Bind();

        void OnEnable()
        {
            Bind();
            map?.Enable();
        }

        void OnDisable() => map?.Disable();

        void OnDestroy()
        {
            if (runtimeActions != null) Destroy(runtimeActions);
        }

        void Bind()
        {
            if (bound || actions == null) return;
            runtimeActions = Instantiate(actions);
            map = runtimeActions.FindActionMap(MapName, true);
            move = map.FindAction("Move", true);
            lookMouse = map.FindAction("LookMouse", true);
            lookStick = map.FindAction("LookStick", true);
            vertical = map.FindAction("Vertical", true);
            boost = map.FindAction("Boost", true);
            use = map.FindAction("Use", true);
            scan = map.FindAction("Scan", true);
            release = map.FindAction("Release", true);
            toolNext = map.FindAction("ToolNext", true);
            toolPrev = map.FindAction("ToolPrev", true);
            tool1 = map.FindAction("Tool1", true);
            tool2 = map.FindAction("Tool2", true);
            tool3 = map.FindAction("Tool3", true);
            tool4 = map.FindAction("Tool4", true);
            torch = map.FindAction("Torch", true);
            codex = map.FindAction("Codex", true);
            minimap = map.FindAction("Map", true);
            pause = map.FindAction("Pause", true);
            confirm = map.FindAction("Confirm", true);
            bound = true;
        }

        float prevVertical;
        bool jumpEdge;

        void Update()
        {
            if (!bound) return;
            // "Jump" is the rising edge of the upward half of the Vertical axis (Space / E): on the boat it jumps, in the water it ascends.
            float vert = vertical.ReadValue<float>();
            jumpEdge = vert > 0.5f && prevVertical <= 0.5f;
            prevVertical = vert;
            var c = use.activeControl ?? move.activeControl ?? lookStick.activeControl;
            if (c != null) UsingGamepad = c.device is Gamepad;
            else if (lookMouse.activeControl != null) UsingGamepad = false;
        }

        T G<T>(T value, T idle) => GameplayEnabled ? value : idle;

        public Vector2 Move => bound ? G(move.ReadValue<Vector2>(), Vector2.zero) : Vector2.zero;
        public Vector2 LookDelta => bound ? G(lookMouse.ReadValue<Vector2>(), Vector2.zero) : Vector2.zero;
        public Vector2 LookStick => bound ? G(lookStick.ReadValue<Vector2>(), Vector2.zero) : Vector2.zero;
        public float Vertical => bound ? G(vertical.ReadValue<float>(), 0f) : 0f;
        public bool Boost => bound && GameplayEnabled && boost.IsPressed();
        public bool JumpPressed => bound && GameplayEnabled && jumpEdge;

        public bool UseHeld => bound && GameplayEnabled && use.IsPressed();
        public bool UsePressed => bound && GameplayEnabled && use.WasPressedThisFrame();
        public bool UseReleased => bound && GameplayEnabled && use.WasReleasedThisFrame();
        public bool ScanHeld => bound && GameplayEnabled && scan.IsPressed();
        public bool ScanPressed => bound && GameplayEnabled && scan.WasPressedThisFrame();
        public bool ReleasePressed => bound && GameplayEnabled && release.WasPressedThisFrame();
        public bool ToolNextPressed => bound && GameplayEnabled && toolNext.WasPressedThisFrame();
        public bool ToolPrevPressed => bound && GameplayEnabled && toolPrev.WasPressedThisFrame();
        public bool TorchPressed => bound && GameplayEnabled && torch.WasPressedThisFrame();
        public bool MapPressed => bound && minimap.WasPressedThisFrame();
        public bool CodexPressed => bound && codex.WasPressedThisFrame();
        public bool PausePressed => bound && pause.WasPressedThisFrame();
        public bool ConfirmPressed => bound && confirm.WasPressedThisFrame();

        /// <summary>Index 0..3 of a tool hot-key pressed this frame, or -1.</summary>
        public int ToolHotkey
        {
            get
            {
                if (!bound || !GameplayEnabled) return -1;
                if (tool1.WasPressedThisFrame()) return 0;
                if (tool2.WasPressedThisFrame()) return 1;
                if (tool3.WasPressedThisFrame()) return 2;
                if (tool4.WasPressedThisFrame()) return 3;
                return -1;
            }
        }

        /// <summary>Human readable name of the primary binding for an action (used by HUD prompts).</summary>
        public string BindingLabel(string action)
        {
            if (!bound) return string.Empty;
            InputAction a = map.FindAction(action, false);
            if (a == null) return string.Empty;
            int group = UsingGamepad ? FindBindingIndex(a, "Gamepad") : FindBindingIndex(a, "Keyboard&Mouse");
            if (group < 0) group = 0;
            return a.GetBindingDisplayString(group, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        }

        static int FindBindingIndex(InputAction a, string groupName)
        {
            for (int i = 0; i < a.bindings.Count; i++)
            {
                var b = a.bindings[i];
                if (b.isPartOfComposite) continue;
                if (!string.IsNullOrEmpty(b.groups) && b.groups.Contains(groupName)) return i;
            }
            return -1;
        }
    }
}
