using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanDiscovery.Pollution
{
    public enum CameraViewMode
    {
        ThirdPerson,
        FirstPerson,
    }

    /// <summary>
    /// Over-the-shoulder camera for the diver. The camera hangs off the diver's head (the aim pivot): it rotates exactly with the mouse
    /// look, so the reticle in the middle of the screen is the aim ray; only its position is smoothed, pulled in by scenery, and swung
    /// wider for the dive. <c>V</c> switches to the classic first-person view, which is also used for the briefing.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        /// <summary>The view a new scene starts in (tests that aim from the head keep first person).</summary>
        public static CameraViewMode DefaultMode = CameraViewMode.ThirdPerson;

        [SerializeField] DiverController diver;
        [SerializeField] Camera viewCamera;
        [SerializeField] ExperienceSettings settings;

        [Header("Over the shoulder")]
        [SerializeField] float shoulder = 0.62f;
        [SerializeField] float height = 0.34f;
        [SerializeField, Min(0.5f)] float distance = 3.4f;
        [SerializeField, Min(0.5f)] float deckDistance = 3.7f;
        [SerializeField] float deckHeight = 0.42f;
        [SerializeField, Range(40f, 100f)] float thirdPersonFov = 68f;
        [SerializeField, Min(0.05f)] float collisionRadius = 0.22f;
        [SerializeField, Min(0.1f)] float minDistance = 0.55f;
        [SerializeField, Min(0f)] float followSmoothing = 0.07f;

        public CameraViewMode Mode { get; set; }
        public bool IsThirdPerson { get; private set; }
        /// <summary>True while a headset owns the camera (XR): the third-person view steps aside and the avatar hides.</summary>
        public bool Suspended { get; set; }
        /// <summary>Distance between the camera and the diver's head right now.</summary>
        public float CurrentDistance { get; private set; }

        readonly RaycastHit[] hits = new RaycastHit[16];
        float firstPersonFov;
        Vector3 smoothPivot, pivotVelocity;
        float distanceVelocity, deckBlend, cinematic, lastEntryTime = -10f;
        bool initialised;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => DefaultMode = CameraViewMode.ThirdPerson;

        void Awake()
        {
            if (viewCamera == null) viewCamera = GetComponent<Camera>();
            firstPersonFov = viewCamera != null ? viewCamera.fieldOfView : 76f;
            Mode = DefaultMode;
        }

        void OnEnable()
        {
            if (diver != null) diver.WaterEntered += OnWaterEntered;
        }

        void OnDisable()
        {
            if (diver != null) diver.WaterEntered -= OnWaterEntered;
            if (diver != null && diver.AimSource == transform) diver.AimSource = null;
        }

        void OnWaterEntered(Vector3 point, Vector3 velocity) => lastEntryTime = Time.time;

        void LateUpdate()
        {
            if (diver == null || diver.Head == null) return;
            if (Suspended)
            {
                // XR: the tracked camera is not ours to move. Report "first person" so the avatar hides and the head parts go back to the head.
                if (IsThirdPerson || CurrentDistance > 0f)
                {
                    IsThirdPerson = false;
                    CurrentDistance = 0f;
                    if (diver.AimSource == transform) diver.AimSource = null;
                }
                initialised = false;
                return;
            }
            ExperienceDirector dir = ExperienceDirector.Instance;
            GameState state = dir != null ? dir.State : GameState.Diving;

            if (state == GameState.Diving && Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
                Mode = Mode == CameraViewMode.ThirdPerson ? CameraViewMode.FirstPerson : CameraViewMode.ThirdPerson;

            bool want = Mode == CameraViewMode.ThirdPerson && state != GameState.Briefing;
            Transform head = diver.Head;
            if (!initialised || want != IsThirdPerson)
            {
                initialised = true;
                IsThirdPerson = want;
                diver.AimSource = want ? transform : null;
                if (viewCamera != null) viewCamera.fieldOfView = want ? thirdPersonFov : firstPersonFov;
                smoothPivot = head.position;
                pivotVelocity = Vector3.zero;
                CurrentDistance = distance;
                distanceVelocity = 0f;
            }

            if (IsThirdPerson && diver.AimSource != transform) diver.AimSource = transform; // re-claim the reticle if this component was switched off and on

            if (!IsThirdPerson)
            {
                // classic view: the camera sits exactly on the head
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
                CurrentDistance = 0f;
                return;
            }

            float dt = Time.unscaledDeltaTime;
            deckBlend = Mathf.MoveTowards(deckBlend, diver.Mode == DiverMode.Swim ? 0f : 1f, dt * 2.2f);
            float cineTarget = diver.DiveLeapActive || Time.time - lastEntryTime < 1.3f ? 1f : 0f;
            cinematic = Mathf.MoveTowards(cinematic, cineTarget, dt * 1.5f);

            Quaternion rot = head.rotation;
            smoothPivot = Vector3.SmoothDamp(smoothPivot, head.position, ref pivotVelocity, followSmoothing, Mathf.Infinity, dt);
            float wantDistance = Mathf.Lerp(distance, deckDistance, deckBlend) + cinematic * 0.9f;
            float wantHeight = Mathf.Lerp(height, deckHeight, deckBlend) - cinematic * 0.12f;
            Vector3 desired = smoothPivot + rot * new Vector3(shoulder, wantHeight, -wantDistance);

            // scenery pulls the camera in; moving bodies (litter, fish) and the diver never do
            Vector3 from = smoothPivot;
            Vector3 toDesired = desired - from;
            float length = toDesired.magnitude;
            Vector3 dirToCam = toDesired / Mathf.Max(length, 1e-4f);
            float allowed = length;
            int n = Physics.SphereCastNonAlloc(from, collisionRadius, dirToCam, hits, length, ~(1 << 2), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = hits[i];
                Rigidbody rb = h.collider.attachedRigidbody;
                if (rb != null && (rb == diver.Body || !rb.isKinematic)) continue;
                // once the diver is in the water the boat above must not crowd the camera (it would end up behind the diver's fins)
                if (diver.Mode == DiverMode.Swim && h.collider.GetComponentInParent<BoatPlatform>() != null) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(minDistance, h.distance - 0.04f));
            }
            allowed = Mathf.Max(minDistance, allowed);
            float smoothTime = allowed < CurrentDistance ? 0.04f : 0.3f;
            CurrentDistance = Mathf.SmoothDamp(CurrentDistance, allowed, ref distanceVelocity, smoothTime, Mathf.Infinity, dt);
            Vector3 pos = from + dirToCam * CurrentDistance;

            // an underwater diver is never filmed from above the surface (the view would flip between water and air)
            float waterY = settings != null ? settings.waterLevel : 0f;
            float surfaceY = waterY + OceanWaves.Height(pos.x, pos.z, Time.time);
            if (diver.Mode == DiverMode.Swim && head.position.y < surfaceY - 0.25f) pos.y = Mathf.Min(pos.y, surfaceY - 0.15f);

            transform.SetPositionAndRotation(pos, rot);
            if (viewCamera != null) viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, thirdPersonFov + cinematic * 7f, 1f - Mathf.Exp(-6f * dt));
        }
    }
}
