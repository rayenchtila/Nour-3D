using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Holding the teleport button (right thumbstick click) shows the curved teleport arc; letting go teleports when the arc is green.
    /// The teleport interactor is only switched on while the button is held, so the ordinary Ray Interactor and Direct Interactor never
    /// compete with it. The arc stays alive for a moment after release so the teleport request is processed.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed class XRTeleportMode : MonoBehaviour
    {
        [SerializeField] XRInputButtonReader teleportButton = new XRInputButtonReader("Teleport Mode");
        [SerializeField] GameObject teleportInteractor;
        [SerializeField] GameObject[] hiddenWhileAiming;
        [SerializeField, Min(0.02f)] float releaseDelay = 0.12f;

        bool aiming;
        float offAt = -1f;

        public bool IsAiming => aiming;
        public GameObject TeleportInteractor => teleportInteractor;

#if UNITY_EDITOR
        /// <summary>Editor builder hook.</summary>
        public void SetEditorReferences(GameObject teleport, GameObject[] hidden)
        {
            teleportInteractor = teleport;
            hiddenWhileAiming = hidden;
        }

        /// <summary>Editor builder hook: the action that is held to aim.</summary>
        public void SetEditorButton(UnityEngine.InputSystem.InputActionReference action)
        {
            teleportButton.inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference;
            teleportButton.inputActionReferencePerformed = action;
            teleportButton.inputActionReferenceValue = action;
        }
#endif

        void OnEnable()
        {
            teleportButton?.EnableDirectActionIfModeUsed();
            SetAiming(false);
        }

        void OnDisable()
        {
            teleportButton?.DisableDirectActionIfModeUsed();
            SetAiming(false);
        }

        void Update()
        {
            bool down = teleportButton != null && teleportButton.ReadIsPerformed();
            var diver = ExperienceDirector.Instance != null ? ExperienceDirector.Instance.Diver : null;
            if (diver != null && !diver.ControlEnabled) down = false;

            if (down)
            {
                offAt = -1f;
                if (!aiming) SetAiming(true);
            }
            else if (aiming)
            {
                if (offAt < 0f) offAt = Time.unscaledTime + releaseDelay;
                if (Time.unscaledTime >= offAt) SetAiming(false);
            }
        }

        void SetAiming(bool on)
        {
            aiming = on;
            offAt = -1f;
            if (teleportInteractor != null) teleportInteractor.SetActive(on);
            if (hiddenWhileAiming != null)
                for (int i = 0; i < hiddenWhileAiming.Length; i++) if (hiddenWhileAiming[i] != null) hiddenWhileAiming[i].SetActive(!on);
        }
    }
}
