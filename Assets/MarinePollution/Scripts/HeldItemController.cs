using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Carries one piece of debris on a soft "tractor" hold in front of the diver, with physics still active.</summary>
    [DefaultExecutionOrder(-10)]
    public sealed class HeldItemController : MonoBehaviour
    {
        [SerializeField] DiverController diver;
        [SerializeField] Transform holdPoint;
        [SerializeField, Min(1f)] float followStrength = 12f;
        [SerializeField, Min(0.5f)] float maxSpeed = 8f;
        [SerializeField, Min(0.5f)] float maxSeparation = 2.6f;

        Collider[] heldColliders;
        Collider[] diverColliders;
        Quaternion relativeRotation;
        float releaseGrace;

        public WasteItem Held { get; private set; }
        /// <summary>True when a VR hand (XR Grab Interactable) carries the item: it is not pulled to the hold point, the hand moves it.</summary>
        public bool IsExternalCarry { get; private set; }

        public void Configure(DiverController d, Transform hold)
        {
            diver = d;
            holdPoint = hold;
        }

        /// <summary>The colliders that belong to the diver's body (the VR rig's trigger spheres and hands never count).</summary>
        Collider[] CollectDiverColliders()
        {
            var all = diver.GetComponentsInChildren<Collider>();
            var list = new System.Collections.Generic.List<Collider>(all.Length);
            foreach (Collider c in all)
                if (c != null && !c.isTrigger && c.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() == null) list.Add(c);
            return list.ToArray();
        }

        /// <summary>A hand grabbed the item. Same game rules as the tractor grab (carry weight, held state, ignore the body), different mover.</summary>
        public bool BeginExternalCarry(WasteItem item)
        {
            if (Held != null || item == null || !item.IsAvailable || diver == null) return false;
            Held = item;
            IsExternalCarry = true;
            heldColliders = item.GetComponentsInChildren<Collider>();
            if (diverColliders == null) diverColliders = CollectDiverColliders();
            SetIgnore(true);
            item.SetHeld(true);
            diver.CarryFactor = item.Type != null && item.Type.heavy ? 0.5f : 0.88f;
            PollutionEvents.RaiseSfxAt(item.transform.position, "grab");
            return true;
        }

        /// <summary>
        /// The hand let go. The piece is dropped like on the desktop (it keeps a share of the diver's speed), never thrown: the hand's own speed on top
        /// of the swimming would send it flying past a bin that is half a metre wide.
        /// </summary>
        public void EndExternalCarry(WasteItem item)
        {
            if (Held != item || !IsExternalCarry) return;
            Held = null;
            IsExternalCarry = false;
            if (diver != null) diver.CarryFactor = 1f;
            if (item != null)
            {
                item.SetHeld(false);
                Rigidbody body = item.Body;
                if (diver != null && body != null && !body.isKinematic) body.linearVelocity = diver.Velocity * 0.6f;
                PollutionEvents.RaiseSfxAt(item.transform.position, "drop");
            }
            releaseGrace = 0.4f;
            SetIgnore(false, 0.4f);
        }

        /// <summary>Raised when game code wants a hand-held item let go (it cannot reach into the hand itself).</summary>
        public event System.Action<WasteItem> ExternalReleaseRequested;

        /// <summary>Moves the carry position (the third-person avatar holds debris in front of its chest instead of in front of the camera).</summary>
        public void SetHoldPoint(Transform hold)
        {
            if (hold != null) holdPoint = hold;
        }

        void Awake()
        {
            if (diver != null) diverColliders = CollectDiverColliders();
        }

        public bool TryGrab(WasteItem item)
        {
            if (Held != null || item == null || !item.IsAvailable || diver == null) return false;
            Held = item;
            Quaternion yawOnly = Quaternion.Euler(0f, diver.Head.eulerAngles.y, 0f);
            relativeRotation = Quaternion.Inverse(yawOnly) * item.transform.rotation;
            heldColliders = item.GetComponentsInChildren<Collider>();
            if (diverColliders == null) diverColliders = CollectDiverColliders();
            SetIgnore(true);
            item.SetHeld(true);
            diver.CarryFactor = item.Type != null && item.Type.heavy ? 0.5f : 0.88f;
            PollutionEvents.RaiseSfxAt(item.transform.position, "grab");
            return true;
        }

        public void Release()
        {
            WasteItem item = Held;
            if (item == null) return;
            if (IsExternalCarry)
            {
                ExternalReleaseRequested?.Invoke(item);   // the hand's grab interactable lets go, then EndExternalCarry runs
                return;
            }
            Held = null;
            if (diver != null) diver.CarryFactor = 1f;
            if (item != null)
            {
                item.SetHeld(false);
                Vector3 inherit = diver != null ? diver.Velocity * 0.6f : Vector3.zero;
                item.Body.linearVelocity = inherit;
                PollutionEvents.RaiseSfxAt(item.transform.position, "drop");
            }
            releaseGrace = 0.4f;
            SetIgnore(false, 0.4f);
        }

        void SetIgnore(bool ignore, float delay = 0f)
        {
            if (heldColliders == null || diverColliders == null) return;
            if (ignore)
            {
                foreach (Collider a in heldColliders)
                    foreach (Collider b in diverColliders)
                        if (a != null && b != null) Physics.IgnoreCollision(a, b, true);
            }
            else
            {
                var hc = heldColliders;
                var dc = diverColliders;
                StartCoroutine(RestoreCollisions(hc, dc, delay));
            }
        }

        System.Collections.IEnumerator RestoreCollisions(Collider[] hc, Collider[] dc, float delay)
        {
            yield return new WaitForSeconds(delay);
            foreach (Collider a in hc)
                foreach (Collider b in dc)
                    if (a != null && b != null) Physics.IgnoreCollision(a, b, false);
        }

        void FixedUpdate()
        {
            WasteItem item = Held;
            if (item == null) return;
            if (item.State == WasteItem.ItemState.Sorted) { Held = null; IsExternalCarry = false; if (diver != null) diver.CarryFactor = 1f; return; }
            if (IsExternalCarry) return;                  // the hand moves it

            Rigidbody rb = item.Body;
            bool heavy = item.Type != null && item.Type.heavy;
            Vector3 target = holdPoint.position + (heavy ? Vector3.down * 0.15f : Vector3.zero);
            Vector3 to = target - rb.position;
            rb.linearVelocity = Vector3.ClampMagnitude(to * followStrength, heavy ? maxSpeed * 0.55f : maxSpeed);

            Quaternion yawOnly = Quaternion.Euler(0f, diver.Head.eulerAngles.y, 0f);
            Quaternion want = yawOnly * relativeRotation;
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, want, 1f - Mathf.Exp(-9f * Time.fixedDeltaTime)));
            rb.angularVelocity = Vector3.zero;

            if (to.magnitude > maxSeparation) Release(); // snagged on scenery
        }

        void Update()
        {
            if (releaseGrace > 0f) releaseGrace -= Time.deltaTime;
        }
    }
}
