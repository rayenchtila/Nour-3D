using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// The dive boat. It rides exactly the waves the water surface shows (same function, same clock): it bobs, pitches and rolls
    /// a little, and reports how fast any point of the deck moves so the diver standing on it is carried along without sliding.
    /// The hull is a kinematic body, so the diver and floating litter collide with it normally.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DefaultExecutionOrder(-200)]
    public sealed class BoatPlatform : MonoBehaviour
    {
        [SerializeField] ExperienceSettings settings;
        [Tooltip("Points on the hull used to sample the waves (world position is read every step).")]
        [SerializeField] Transform bow, stern, port, starboard;
        [SerializeField] Transform deckSpawn;
        [Tooltip("Unit-cube region (use the transform's scale as size) at the stern platform where a jump becomes a dive leap.")]
        [SerializeField] Transform diveZone;
        [SerializeField, Min(0f)] float floatHeight;
        [Tooltip("0 = a boat that does not move (useful for tests), 1 = full wave motion.")]
        [SerializeField, Range(0f, 1.5f)] float motion = 1f;
        [SerializeField, Min(0.1f)] float followRate = 3f;

        Rigidbody rb;
        Vector3 home;
        float homeYaw;
        Vector3 linearVelocity;
        Vector3 angularVelocity;
        float smoothedHeight;
        Quaternion smoothedTilt = Quaternion.identity;
        bool started;
        bool settled;

        public Vector3 DeckSpawnPoint => deckSpawn != null ? deckSpawn.position : transform.position + Vector3.up;
        public float DeckSpawnYaw => deckSpawn != null ? deckSpawn.eulerAngles.y : transform.eulerAngles.y;
        public Vector3 Velocity => linearVelocity;

        /// <summary>World velocity of the hull at a point (so something standing on the deck moves with it).</summary>
        public Vector3 VelocityAt(Vector3 worldPoint) => linearVelocity + Vector3.Cross(angularVelocity, worldPoint - transform.position);

        public bool InDiveZone(Vector3 worldPosition)
        {
            if (diveZone == null) return false;
            Vector3 l = diveZone.InverseTransformPoint(worldPosition);
            return Mathf.Abs(l.x) <= 0.5f && Mathf.Abs(l.y) <= 2.5f && Mathf.Abs(l.z) <= 0.5f;
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            home = transform.position;
            homeYaw = transform.eulerAngles.y;
        }

        float WaterY => settings != null ? settings.waterLevel : 0f;

        float Wave(Transform t, float time) => t == null ? 0f : OceanWaves.Height(t.position.x, t.position.z, time);

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float time = Time.time;
            float hBow = Wave(bow, time), hStern = Wave(stern, time), hPort = Wave(port, time), hStbd = Wave(starboard, time);
            float h = (hBow + hStern + hPort + hStbd) * 0.25f * motion;

            float length = bow != null && stern != null ? Mathf.Max(0.5f, Vector3.Distance(bow.position, stern.position)) : 6f;
            float beam = port != null && starboard != null ? Mathf.Max(0.5f, Vector3.Distance(port.position, starboard.position)) : 2.4f;
            float slopeZ = (hBow - hStern) / length * motion;
            float slopeX = (hStbd - hPort) / beam * motion;

            float yaw = homeYaw + 1.2f * motion * Mathf.Sin(time * 0.35f);
            Vector3 heading = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 up = new Vector3(-slopeX, 1f, -slopeZ).normalized;
            Quaternion tilt = Quaternion.LookRotation(Vector3.ProjectOnPlane(heading, up), up);

            if (!started) { smoothedHeight = h; smoothedTilt = tilt; started = true; }
            float k = 1f - Mathf.Exp(-followRate * dt);
            smoothedHeight = Mathf.Lerp(smoothedHeight, h, k);
            smoothedTilt = Quaternion.Slerp(smoothedTilt, tilt, k);

            Vector3 newPos = new Vector3(home.x, WaterY + floatHeight + smoothedHeight, home.z);
            Quaternion newRot = smoothedTilt;

            if (!settled)
            {
                // first step: snap onto the water without inventing a huge velocity
                settled = true;
                rb.position = newPos;
                rb.rotation = newRot;
                transform.SetPositionAndRotation(newPos, newRot);
                linearVelocity = Vector3.zero;
                angularVelocity = Vector3.zero;
                return;
            }

            linearVelocity = (newPos - rb.position) / dt;
            Quaternion delta = newRot * Quaternion.Inverse(rb.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            angularVelocity = float.IsNaN(axis.x) ? Vector3.zero : axis * (angle * Mathf.Deg2Rad / dt);

            rb.MovePosition(newPos);
            rb.MoveRotation(newRot);
        }
    }
}
