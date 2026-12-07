using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace OceanDiscovery.Pollution
{
    /// <summary>How the player is presented. <c>Auto</c> = VR as soon as a headset (or the XR Interaction Simulator) provides an HMD.</summary>
    public enum XRPlayMode
    {
        Auto,
        Desktop,
        VR,
    }

    /// <summary>
    /// The VR player rig that lives inside the <see cref="DiverController"/> object: <c>XR Origin (VR Rig)</c> → <c>Camera Offset</c> → <c>XR Camera</c>
    /// (head tracking), the two controller objects (visible gloves, Direct + Ray interactors, teleport interactor) and the locomotion providers.
    /// The diver keeps its body, tools and rules; the headset only drives the <see cref="DiverController.Head"/> proxy, so swimming, aiming,
    /// the torch and the bubbles all follow the real head. Without an HMD the same rig falls back to the desktop camera.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class XRPlayerRig : MonoBehaviour
    {
        /// <summary>Tests and tools can force a mode; the shipped default is Auto.</summary>
        public static XRPlayMode DefaultMode = XRPlayMode.Auto;
        public static XRPlayerRig Instance { get; private set; }
        /// <summary>True while the headset (or the simulator) drives the player.</summary>
        public static bool Active => Instance != null && Instance.isVR;
        public static event Action<bool> ActiveChanged;

        /// <summary>The "Ignore Raycast" layer carries the invisible deck teleport pad; nothing may collide with it.</summary>
        public const int TeleportPadLayer = 2;

        /// <summary>
        /// Where the grab ray starts in front of the glove (m), where the palm's Direct Interactor ends. A hand held near the chest (the XR Interaction
        /// Simulator's hands are 0.3 m ahead of the head) is inside the diver's own 0.32 m body capsule, and a sphere cast that starts inside a collider
        /// reports it at distance 0: the body would block the ray and nothing could be grabbed from afar.
        /// </summary>
        public const float GrabRayStart = 0.2f;
        const float GrabRayRadius = 0.05f;

        [Header("Rig")]
        [SerializeField] DiverController diver;
        [SerializeField] DiverInput input;
        [SerializeField] Transform head;
        [SerializeField] XROrigin origin;
        [SerializeField] Transform cameraOffset;
        [SerializeField] Camera xrCamera;
        [SerializeField] TrackedPoseDriver cameraPose;
        [SerializeField] ThirdPersonCamera thirdPerson;
        [SerializeField] DiverToolbelt toolbelt;

        [Header("VR only")]
        [SerializeField] GameObject[] vrObjects;
        [SerializeField] Transform leftHand;
        [SerializeField] Transform rightHand;
        [SerializeField] Transform aimSource;
        [SerializeField] Transform torchMount;
        [SerializeField] Transform beamMount;

        [Header("Parts that ride on the head on the desktop")]
        [SerializeField] Transform torch;
        [SerializeField] Transform beamOrigin;

        bool isVR;
        bool applied;
        bool hmdPresent;
        bool partsMounted;
        bool calibrated;
        int vrFrames;
        float eyeLocalY;
        float calibratedHeadY;
        Transform torchHome, beamHome;
        Vector3 torchHomePos, beamHomePos;
        Quaternion torchHomeRot, beamHomeRot;

        public Transform LeftHand => leftHand;
        public Transform RightHand => rightHand;
        public Transform CameraTransform => xrCamera != null ? xrCamera.transform : null;
        public XROrigin Origin => origin;
        public bool IsCalibrated => calibrated;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            DefaultMode = XRPlayMode.Auto;
            ForcePrompt = false;
            Instance = null;
        }

        // ------------------------------------------------------------------ headset detection

        static bool IsHmd(InputDevice d)
        {
            if (d == null || !d.added) return false;
            return d.layout == "XRHMD" || InputSystem.IsFirstLayoutBasedOnSecond(d.layout, "XRHMD");
        }

        static bool AnyHmd()
        {
            var devices = InputSystem.devices;
            for (int i = 0; i < devices.Count; i++) if (IsHmd(devices[i])) return true;
            return false;
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added || change == InputDeviceChange.Removed || change == InputDeviceChange.Reconnected || change == InputDeviceChange.Disconnected)
                hmdPresent = AnyHmd();
        }

        // ------------------------------------------------------------------ lifecycle

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(TeleportPadLayer, i, true);
            if (diver == null) diver = GetComponentInParent<DiverController>();
            if (torch != null) { torchHome = torch.parent; torchHomePos = torch.localPosition; torchHomeRot = torch.localRotation; }
            if (beamOrigin != null) { beamHome = beamOrigin.parent; beamHomePos = beamOrigin.localPosition; beamHomeRot = beamOrigin.localRotation; }
            hmdPresent = AnyHmd();
            StartTheGrabRaysAheadOfTheBody();
            SetVR(WantVR());
        }

        /// <summary>The straight (grab) rays of both hands start <see cref="GrabRayStart"/> ahead of the glove; the teleport arc is made of thin rays and is not affected.</summary>
        void StartTheGrabRaysAheadOfTheBody()
        {
            Transform[] hands = { leftHand, rightHand };
            for (int h = 0; h < hands.Length; h++)
            {
                if (hands[h] == null) continue;
                var rays = hands[h].GetComponentsInChildren<XRRayInteractor>(true);
                for (int i = 0; i < rays.Length; i++)
                {
                    var ray = rays[i];
                    if (ray.lineType != XRRayInteractor.LineType.StraightLine) continue;
                    Transform origin = ray.rayOriginTransform;
                    if (origin == null || origin == ray.transform)
                    {
                        origin = new GameObject("Grab Ray Start").transform;
                        origin.SetParent(ray.transform, false);
                        ray.rayOriginTransform = origin;
                    }
                    origin.localPosition = new Vector3(0f, 0f, GrabRayStart);
                    origin.localRotation = Quaternion.identity;
                    ray.sphereCastRadius = GrabRayRadius;
                }
            }
        }

        void OnEnable()
        {
            InputSystem.onDeviceChange += OnDeviceChange;
            hmdPresent = AnyHmd();
        }

        void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (diver != null) diver.FaceYawRequested -= OnFaceYaw;
            if (isVR) ActiveChanged?.Invoke(false);
        }

        bool WantVR()
        {
            switch (DefaultMode)
            {
                case XRPlayMode.Desktop: return false;
                case XRPlayMode.VR: return true;
                default: return hmdPresent;
            }
        }

        void Update()
        {
            bool want = WantVR();
            if (want != isVR) SetVR(want);
            KeepTheGripWithTheSimulator();
        }

        // ------------------------------------------------------------------ the grip of a player with a keyboard and a mouse

        bool gripIsASwitch;

        /// <summary>
        /// With the XR Interaction Simulator (a keyboard and a mouse instead of controllers) a hand cannot hold its grip down while the player does
        /// anything else: a click is over in a moment, <c>Left Shift</c> (the left controller's keys) lets go of the right grip, and swimming needs
        /// the other hand's stick. So there the grip is a switch: one press (<c>G</c> or a click) takes the piece and keeps it in the hand while the
        /// player moves, the next press lets it go. Real controllers keep the usual rule: the piece stays while the grip is held.
        /// The teleport arc is not a grab and keeps its own rule (the stick click is held).
        /// </summary>
        void KeepTheGripWithTheSimulator()
        {
            bool want = isVR && XRInteractionSimulator.instance != null;
            if (want == gripIsASwitch) return;
            gripIsASwitch = want;

            var trigger = want ? XRBaseInputInteractor.InputTriggerType.Toggle : XRBaseInputInteractor.InputTriggerType.StateChange;
            Transform[] hands = { leftHand, rightHand };
            for (int h = 0; h < hands.Length; h++)
            {
                if (hands[h] == null) continue;
                var interactors = hands[h].GetComponentsInChildren<XRBaseInputInteractor>(true);
                for (int i = 0; i < interactors.Length; i++)
                {
                    var interactor = interactors[i];
                    bool grabs = interactor is XRDirectInteractor || (interactor is XRRayInteractor ray && ray.lineType == XRRayInteractor.LineType.StraightLine);
                    if (grabs) interactor.selectActionTrigger = trigger;
                }
            }
        }

        /// <summary>True while a keyboard-and-mouse player's grip is a switch (see <see cref="KeepTheGripWithTheSimulator"/>).</summary>
        public bool GripIsASwitch => gripIsASwitch;

        /// <summary>Switches the whole player between the desktop camera and the VR rig.</summary>
        void SetVR(bool on)
        {
            if (applied && isVR == on) return;
            applied = true;
            isVR = on;
            calibrated = false;
            vrFrames = 0;
            partsMounted = false;

            if (vrObjects != null)
                for (int i = 0; i < vrObjects.Length; i++) if (vrObjects[i] != null) vrObjects[i].SetActive(on);
            if (cameraPose != null) cameraPose.enabled = on;
            if (thirdPerson != null) thirdPerson.Suspended = on;
            if (input != null) input.SetXRBindings(on);

            if (diver != null)
            {
                diver.FaceYawRequested -= OnFaceYaw;
                diver.ExternalHead = on;
                if (on)
                {
                    diver.FaceYawRequested += OnFaceYaw;
                    if (aimSource != null) diver.AimSource = aimSource;
                }
                else if (diver.AimSource == aimSource) diver.AimSource = null;
            }

            if (!on)
            {
                Unmount();
                if (xrCamera != null && cameraOffset != null) { xrCamera.transform.localPosition = Vector3.zero; xrCamera.transform.localRotation = Quaternion.identity; }
                if (origin != null && origin.transform.parent != null) { origin.transform.localPosition = Vector3.zero; origin.transform.localRotation = Quaternion.identity; }
            }
            ActiveChanged?.Invoke(on);
        }

        // ------------------------------------------------------------------ per frame

        void LateUpdate()
        {
            if (diver == null || head == null || cameraOffset == null || xrCamera == null) return;

            if (!isVR)
            {
                // desktop: the camera object follows the head proxy exactly like it did when it was a child of it
                cameraOffset.SetPositionAndRotation(head.position, head.rotation);
                return;
            }

            vrFrames++;
            if (!calibrated && vrFrames >= 3) Calibrate();

            // eye height: the real head height (relative to where it was at calibration) on top of the diver's design eye height
            float want = diver.EyeHeight - calibratedHeadY;
            eyeLocalY = calibrated ? Mathf.Lerp(eyeLocalY, want, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime)) : want;
            Vector3 p = cameraOffset.localPosition;
            p.x = 0f; p.z = 0f; p.y = eyeLocalY;
            cameraOffset.localPosition = p;

            Transform cam = xrCamera.transform;
            head.SetPositionAndRotation(cam.position, cam.rotation);
            Mount();
            UpdateBriefingPrompt();
        }

        /// <summary>Captures the head height the tracking reports now and centres the play space on the diver.</summary>
        public void Calibrate()
        {
            if (origin == null || xrCamera == null || cameraOffset == null) return;
            calibratedHeadY = xrCamera.transform.localPosition.y;
            Vector3 inOrigin = origin.transform.InverseTransformPoint(xrCamera.transform.position);
            Vector3 shift = new Vector3(inOrigin.x, 0f, inOrigin.z);
            if (shift.sqrMagnitude > 1e-6f) origin.transform.localPosition -= origin.transform.localRotation * shift;
            eyeLocalY = diver.EyeHeight - calibratedHeadY;
            calibrated = true;
        }

        // ------------------------------------------------------------------ head placement and turning

        /// <summary>Horizontal offset (world) from the diver's body to the real head, so a teleport can land the head on the target.</summary>
        public Vector3 HeadOffsetFromBody()
        {
            if (xrCamera == null || diver == null) return Vector3.zero;
            Vector3 d = xrCamera.transform.position - diver.transform.position;
            d.y = 0f;
            return d;
        }

        /// <summary>Yaw of the real head in degrees (the direction the player looks, ignoring tilt).</summary>
        public float HeadYaw()
        {
            if (xrCamera == null) return 0f;
            Transform c = xrCamera.transform;
            Vector3 f = c.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) { f = c.up; f.y = 0f; }
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        void OnFaceYaw(float yawDegrees)
        {
            if (!isVR || origin == null || xrCamera == null) return;
            float delta = Mathf.DeltaAngle(HeadYaw(), yawDegrees);
            if (Mathf.Abs(delta) > 0.01f) origin.transform.RotateAround(xrCamera.transform.position, Vector3.up, delta);
        }

        // ------------------------------------------------------------------ torch and tool beam ride on the hands in VR

        void Mount()
        {
            MountOne(torch, torchMount);
            MountOne(beamOrigin, beamMount);
            partsMounted = true;
        }

        static void MountOne(Transform part, Transform mount)
        {
            if (part == null || mount == null || part.parent == mount) return;
            part.SetParent(mount, false);
            part.localPosition = Vector3.zero;
            part.localRotation = Quaternion.identity;
        }

        void Unmount()
        {
            if (!partsMounted) return;
            Restore(torch, torchHome, torchHomePos, torchHomeRot);
            Restore(beamOrigin, beamHome, beamHomePos, beamHomeRot);
            if (toolbelt != null && beamOrigin != null) toolbelt.SetBeamOrigin(beamOrigin);
            partsMounted = false;
        }

        static void Restore(Transform part, Transform home, Vector3 pos, Quaternion rot)
        {
            if (part == null || home == null) return;
            part.SetParent(home, false);
            part.localPosition = pos;
            part.localRotation = rot;
        }

        /// <summary>The ray the tools aim along in VR: the right hand.</summary>
        public Transform AimSource => aimSource;

        // ------------------------------------------------------------------ the briefing, for someone wearing a headset

        /// <summary>The menus are flat screen overlays, which a headset does not show: show a floating prompt instead (also forced by tests).</summary>
        public static bool ForcePrompt;
        public bool PromptVisible => promptText != null && promptText.gameObject.activeSelf;
        TextMesh promptText;

        void UpdateBriefingPrompt()
        {
            var dir = ExperienceDirector.Instance;
            bool show = dir != null && dir.State == GameState.Briefing && (ForcePrompt || UnityEngine.XR.XRSettings.isDeviceActive);
            if (!show)
            {
                if (promptText != null && promptText.gameObject.activeSelf) promptText.gameObject.SetActive(false);
                return;
            }
            if (promptText == null)
            {
                var go = new GameObject("XR Start Prompt");
                go.transform.SetParent(transform, false);
                promptText = go.AddComponent<TextMesh>();
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                promptText.font = font;
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                promptText.anchor = TextAnchor.MiddleCenter;
                promptText.alignment = TextAlignment.Center;
                promptText.fontSize = 96;
                promptText.characterSize = 0.012f;
                promptText.color = new Color(0.82f, 0.97f, 1f, 1f);
                promptText.text = "OCEAN DISCOVERY\n\nPress  A  on the right controller\nto start the dive";
            }
            if (!promptText.gameObject.activeSelf) promptText.gameObject.SetActive(true);
            Transform cam = xrCamera.transform;
            Vector3 flat = cam.forward; flat.y = 0f;
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            flat.Normalize();
            promptText.transform.SetPositionAndRotation(cam.position + flat * 1.8f + Vector3.up * 0.1f, Quaternion.LookRotation(flat, Vector3.up));
        }
    }
}
