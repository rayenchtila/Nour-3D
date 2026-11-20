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

        public void Configure(DiverController d, Transform hold)
        {
            diver = d;
            holdPoint = hold;
        }

        /// <summary>Moves the carry position (the third-person avatar holds debris in front of its chest instead of in front of the camera).</summary>
        public void SetHoldPoint(Transform hold)
        {
            if (hold != null) holdPoint = hold;
        }

        void Awake()
        {
            if (diver != null) diverColliders = diver.GetComponentsInChildren<Collider>();
        }

        public bool TryGrab(WasteItem item)
        {
            if (Held != null || item == null || !item.IsAvailable || diver == null) return false;
            Held = item;
            Quaternion yawOnly = Quaternion.Euler(0f, diver.Head.eulerAngles.y, 0f);
            relativeRotation = Quaternion.Inverse(yawOnly) * item.transform.rotation;
            heldColliders = item.GetComponentsInChildren<Collider>();
            if (diverColliders == null) diverColliders = diver.GetComponentsInChildren<Collider>();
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
            if (item.State == WasteItem.ItemState.Sorted) { Held = null; if (diver != null) diver.CarryFactor = 1f; return; }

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
