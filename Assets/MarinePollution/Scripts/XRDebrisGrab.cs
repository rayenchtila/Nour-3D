using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Makes one piece of debris grabbable with the VR hands. The <see cref="XRGrabInteractable"/> is dormant on the desktop and wakes up when the
    /// VR rig is active; this bridge keeps the game rules identical to the tractor grab: leaking drums refuse to be picked up, one item at a time,
    /// carrying slows the diver, the item counts as "held" for scanning and the sorting bins.
    /// </summary>
    [RequireComponent(typeof(WasteItem))]
    [DisallowMultipleComponent]
    public sealed class XRDebrisGrab : MonoBehaviour, IXRSelectFilter
    {
        [SerializeField] XRGrabInteractable interactable;

        WasteItem item;
        HeldItemController held;
        bool carrying;
        bool pendingRelease;
        int letGoFrame = -1;
        float lastToast = -10f;

        public XRGrabInteractable Interactable => interactable;
        public bool IsCarried => carrying;

        public bool canProcess => isActiveAndEnabled;

        void Awake()
        {
            item = GetComponent<WasteItem>();
            if (interactable == null) interactable = GetComponent<XRGrabInteractable>();
        }

        void OnEnable()
        {
            XRPlayerRig.ActiveChanged += OnRigChanged;
            if (interactable != null)
            {
                interactable.selectEntered.AddListener(OnSelectEntered);
                interactable.selectExited.AddListener(OnSelectExited);
                interactable.hoverEntered.AddListener(OnHoverEntered);
                interactable.selectFilters.Add(this);
                interactable.throwOnDetach = false;          // a piece is dropped (HeldItemController.EndExternalCarry), never thrown
                interactable.enabled = XRPlayerRig.Active;
            }
        }

        void OnDisable()
        {
            XRPlayerRig.ActiveChanged -= OnRigChanged;
            if (interactable != null)
            {
                interactable.selectEntered.RemoveListener(OnSelectEntered);
                interactable.selectExited.RemoveListener(OnSelectExited);
                interactable.hoverEntered.RemoveListener(OnHoverEntered);
                interactable.selectFilters.Remove(this);
            }
            if (held != null) held.ExternalReleaseRequested -= OnReleaseRequested;
            if (carrying && held != null) held.EndExternalCarry(item);
            carrying = false;
        }

        void OnRigChanged(bool vr)
        {
            if (interactable != null) interactable.enabled = vr;
        }

        HeldItemController Held
        {
            get
            {
                if (held == null)
                {
                    ExperienceDirector dir = ExperienceDirector.Instance;
                    held = dir != null && dir.Diver != null ? dir.Diver.GetComponent<HeldItemController>() : FindAnyObjectByType<HeldItemController>();
                    if (held != null) held.ExternalReleaseRequested += OnReleaseRequested;
                }
                return held;
            }
        }

        // ------------------------------------------------------------------ the game's say in who may pick this up

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable selectable)
        {
            if (item == null || !item.IsAvailable) return false;
            if (GivenBackBySamePress(interactor)) return false;
            if (item.Locked)
            {
                Toast("This drum is still leaking. Seal it with the sealant tool first.");
                return false;
            }
            HeldItemController h = Held;
            if (h != null && h.Held != null && h.Held != item)
            {
                Toast("Your hands are full. Drop the piece you are carrying in its bin first.");
                return false;
            }
            return true;
        }

        /// <summary>
        /// With the simulator the grip of a hand is a switch (<see cref="XRPlayerRig.GripIsASwitch"/>) and the palm and the ray of a hand each keep their own
        /// switch. The press that lets go of this piece must not hand it straight to the other interactor of the same hand (it would pass from the ray to
        /// the palm, then back, and never be dropped).
        /// </summary>
        bool GivenBackBySamePress(IXRSelectInteractor interactor)
        {
            if (!(interactor is XRBaseInputInteractor candidate) || !candidate.logicalSelectState.wasPerformedThisFrame) return false;
            var selecting = interactable.interactorsSelecting;
            for (int i = 0; i < selecting.Count; i++)
                if (ReferenceEquals(selecting[i], interactor)) return false;      // it already holds the piece: not a new grab
            if (Time.frameCount == letGoFrame) return true;                         // the other one has just let go, earlier in this very update
            for (int i = 0; i < selecting.Count; i++)
                if (selecting[i] is XRBaseInputInteractor other && !other.isSelectActive && SameHand(other, candidate)) return true;   // or is about to
            return false;
        }

        static bool SameHand(IXRGroupMember a, IXRGroupMember b)
        {
            return a.containingGroup != null && ReferenceEquals(a.containingGroup, b.containingGroup);
        }

        void Toast(string text)
        {
            if (Time.unscaledTime - lastToast < 2.5f) return;
            lastToast = Time.unscaledTime;
            PollutionEvents.RaiseToast(text, ToastKind.Warning);
        }

        // ------------------------------------------------------------------ grab / let go

        void OnHoverEntered(HoverEnterEventArgs args)
        {
            if (args.interactorObject is XRBaseInputInteractor input && !interactable.isSelected) input.SendHapticImpulse(0.25f, 0.06f);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            pendingRelease = false;
            if (carrying) return;                       // handed from one hand to the other
            HeldItemController h = Held;
            if (h == null || !h.BeginExternalCarry(item)) return;
            carrying = true;
            // XR Grab Interactable tracks the hand with velocities; water-damping on top would make the item lag behind the hand
            item.Body.linearDamping = 0f;
            item.Body.angularDamping = 0f;
            if (args.interactorObject is XRBaseInputInteractor input) input.SendHapticImpulse(0.5f, 0.1f);
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            letGoFrame = Time.frameCount;
            if (!interactable.isSelected) pendingRelease = true;   // evaluated next frame: a hand-to-hand transfer re-selects at once
        }

        void LateUpdate()
        {
            if (!pendingRelease || interactable == null || interactable.isSelected) return;
            pendingRelease = false;
            if (carrying && held != null) held.EndExternalCarry(item);
            carrying = false;
        }

        void OnReleaseRequested(WasteItem w)
        {
            if (w != item || !carrying || interactable == null) return;
            var manager = interactable.interactionManager;
            if (manager == null) return;
            var selecting = interactable.interactorsSelecting;
            for (int i = selecting.Count - 1; i >= 0; i--)
                if (selecting[i] is IXRSelectInteractor s) manager.SelectExit(s, interactable);
        }
    }
}
