using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OceanDiscovery.Pollution
{
    /// <summary>How the diver is moving: free swimming (default), walking on the boat deck, or airborne (jump / dive leap).</summary>
    public enum DiverMode
    {
        Swim,
        Deck,
        Air,
    }

    /// <summary>
    /// Rigidbody based free-swimming controller (6 degrees of freedom of intent, weighted by water drag).
    /// The camera "head" is a child transform; head pose comes from mouse/stick here and from the tracked HMD
    /// when an XR rig replaces <see cref="Head"/> – nothing else in the project depends on how it is driven.
    /// On the dive boat the same body walks, runs and jumps; entering the water switches it back to swimming.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DefaultExecutionOrder(-100)]
    public sealed class DiverController : MonoBehaviour
    {
        [SerializeField] DiverInput input;
        [SerializeField] Transform head;
        [SerializeField] Camera viewCamera;
        [SerializeField] ExperienceSettings settings;

        [Header("Swimming")]
        [SerializeField, Min(0.1f)] float swimSpeed = 2.1f;
        [SerializeField, Range(0.2f, 1f)] float backwardFactor = 0.7f;
        [SerializeField, Range(0.2f, 1f)] float strafeFactor = 0.8f;
        [SerializeField, Min(0.1f)] float verticalSpeed = 1.5f;
        [SerializeField, Min(1f)] float boostMultiplier = 1.8f;
        [SerializeField, Min(0.5f)] float responsiveness = 3.2f;
        [SerializeField, Range(0f, 1f)] float currentInfluence = 0.35f;

        [Header("Look")]
        [SerializeField, Min(0.01f)] float mouseDegreesPerPixel = 0.085f;
        [SerializeField, Min(10f)] float stickDegreesPerSecond = 150f;
        [SerializeField, Range(30f, 89f)] float pitchLimit = 86f;

        [Header("Boat deck")]
        [SerializeField, Min(0.5f)] float walkSpeed = 1.5f;
        [SerializeField, Min(1f)] float runSpeed = 3.9f;
        [SerializeField, Min(1f)] float jumpSpeed = 4.3f;
        [SerializeField, Min(1f)] float diveLeapSpeed = 3.4f;
        [SerializeField, Min(1f)] float groundAcceleration = 16f;
        [SerializeField, Min(0.1f)] float airAcceleration = 2.2f;

        // Capsule used while walking (tall) and while swimming (compact); the swimming values are read from the scene.
        const float DeckCapsuleRadius = 0.28f;
        const float DeckCapsuleHeight = 1.76f;
        const float DeckCapsuleCenterY = 0.43f;   // feet stay at -0.45 below the body origin in both shapes
        const float DeckHeadHeight = 1.05f;       // neck height above the body origin while standing

        Rigidbody body;
        CapsuleCollider capsule;
        float swimCapsuleRadius, swimCapsuleHeight, swimCapsuleCenterY, swimHeadHeight;
        float yaw;
        float pitch;
        Quaternion lastHeadRotation = Quaternion.identity;
        bool jumpQueued;
        float airTime;
        readonly RaycastHit[] groundHits = new RaycastHit[8];

        /// <summary>
        /// True while a headset drives <see cref="Head"/> (XR): look input and the neck animation are skipped and yaw / pitch are read back from
        /// the head, so swimming and walking still go where the player looks.
        /// </summary>
        public bool ExternalHead { get; set; }
        /// <summary>Height of the eyes above the body origin for the current mode (swimming low, standing high).</summary>
        public float EyeHeight => Mode == DiverMode.Swim ? swimHeadHeight : DeckHeadHeight;
        /// <summary>Raised when something asks the (tracked) head to face a direction: respawns, boat start. Argument = yaw in degrees.</summary>
        public event Action<float> FaceYawRequested;

        public Transform Head => head;
        public Camera ViewCamera => viewCamera;
        public Rigidbody Body => body != null ? body : (body = GetComponent<Rigidbody>());
        public DiverInput Input => input;

        /// <summary>Multiplier set by the item being carried (heavy debris slows the diver).</summary>
        public float CarryFactor { get; set; } = 1f;
        public bool ControlEnabled { get; set; } = true;
        public float LookSensitivityScale { get; set; } = 1f;
        public bool InvertY { get; set; }
        public float Depth => UnderwaterAtmosphere.Instance != null ? UnderwaterAtmosphere.Instance.Depth : -head.position.y;
        public float BoundaryWarning01 { get; private set; }
        public float Yaw => yaw;
        public float Pitch => pitch;
        public Vector3 Velocity => Body.linearVelocity;
        /// <summary>Normalised swim effort 0..1, used for bubble / flipper audio.</summary>
        public float Effort { get; private set; }

        // ------------------------------------------------------------------ deck / boat state

        public DiverMode Mode { get; private set; } = DiverMode.Swim;
        public bool IsSwimming => Mode == DiverMode.Swim;
        public bool IsGrounded => Mode == DiverMode.Deck;
        /// <summary>True from the moment a dive leap starts until the diver is in the water.</summary>
        public bool DiveLeapActive { get; private set; }
        /// <summary>The moving platform the diver stands on (the boat), if any.</summary>
        public BoatPlatform Platform { get; private set; }
        /// <summary>Planar speed on deck / in the air (m/s).</summary>
        public float PlanarSpeed => new Vector2(Body.linearVelocity.x, Body.linearVelocity.z).magnitude;
        public float RunSpeed => runSpeed;
        public float WalkSpeed => walkSpeed;

        /// <summary>Raised the moment the diver breaks the water surface coming from the deck or the air (surface point, velocity on entry).</summary>
        public event Action<Vector3, Vector3> WaterEntered;
        /// <summary>Raised when a jump or dive leap starts (true = dive leap).</summary>
        public event Action<bool> JumpStarted;

        // ------------------------------------------------------------------ aiming

        /// <summary>
        /// Where the reticle looks from. First person: the head. Third person: the camera set by <see cref="ThirdPersonCamera"/>,
        /// so the reticle in the middle of the screen is exactly what the tools aim at.
        /// </summary>
        public Transform AimSource { get; set; }
        /// <summary>True when the aim ray starts away from the diver (third-person camera), so reach must be measured from the head.</summary>
        public bool AimIsOffset => AimSource != null && AimSource != head;

        public void GetAim(out Vector3 origin, out Vector3 direction)
        {
            Transform t = AimSource != null ? AimSource : head;
            origin = t.position;
            direction = t.forward;
        }

        public void Configure(DiverInput i, Transform h, Camera c, ExperienceSettings s)
        {
            input = i;
            head = h;
            viewCamera = c;
            settings = s;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = 0.35f;
            body.angularDamping = 5f;
            body.mass = 80f;
            capsule = GetComponent<CapsuleCollider>();
            if (capsule != null)
            {
                swimCapsuleRadius = capsule.radius;
                swimCapsuleHeight = capsule.height;
                swimCapsuleCenterY = capsule.center.y;
            }
            if (head != null)
            {
                swimHeadHeight = head.localPosition.y;
                Vector3 e = head.eulerAngles;
                yaw = e.y;
                pitch = e.x > 180f ? e.x - 360f : e.x;
            }
        }

        public void Teleport(Vector3 position, float yawDegrees, float pitchDegrees = 0f)
        {
            Body.position = position;
            transform.position = position;
            Body.linearVelocity = Vector3.zero;
            yaw = yawDegrees;
            pitch = pitchDegrees;
            if (head != null) head.rotation = Quaternion.Euler(pitch, yaw, 0f);
            SetMode(DiverMode.Swim);
            Physics.SyncTransforms();
            if (ExternalHead) FaceYawRequested?.Invoke(yawDegrees);
        }

        /// <summary>Places the diver standing on the boat deck (feet at <paramref name="feetPosition"/>).</summary>
        public void EnterDeck(Vector3 feetPosition, float yawDegrees, BoatPlatform platform)
        {
            Platform = platform;
            Vector3 p = feetPosition + Vector3.up * 0.45f;
            Body.position = p;
            transform.position = p;
            Body.linearVelocity = platform != null ? platform.VelocityAt(p) : Vector3.zero;
            yaw = yawDegrees;
            pitch = 8f;
            if (head != null) head.rotation = Quaternion.Euler(pitch, yaw, 0f);
            DiveLeapActive = false;
            SetMode(DiverMode.Deck);
            if (head != null) { Vector3 hp = head.localPosition; hp.y = DeckHeadHeight; head.localPosition = hp; }
            Physics.SyncTransforms();
            if (ExternalHead) FaceYawRequested?.Invoke(yawDegrees);
        }

        /// <summary>Directly sets the view angles (cinematic pans, respawn). Ignored in XR: nobody turns a player's real head for them.</summary>
        public void SetLook(float yawDegrees, float pitchDegrees)
        {
            if (ExternalHead) return;
            yaw = yawDegrees;
            pitch = Mathf.Clamp(pitchDegrees, -pitchLimit, pitchLimit);
            if (head != null) head.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        void SetMode(DiverMode m)
        {
            if (Mode == m) return;
            bool wasSwim = Mode == DiverMode.Swim;
            Mode = m;
            if (m == DiverMode.Swim) { ApplyCapsule(false); DiveLeapActive = false; Platform = null; }
            else if (wasSwim) ApplyCapsule(true);
        }

        void ApplyCapsule(bool deck)
        {
            if (capsule == null) return;
            capsule.radius = deck ? DeckCapsuleRadius : swimCapsuleRadius;
            capsule.height = deck ? DeckCapsuleHeight : swimCapsuleHeight;
            capsule.center = new Vector3(0f, deck ? DeckCapsuleCenterY : swimCapsuleCenterY, 0f);
        }

        void Update()
        {
            if (head == null || input == null) return;

            if (ExternalHead)
            {
                // The headset owns the head pose; read the view angles back from it.
                Vector3 f = head.forward;
                Vector2 flat = new Vector2(f.x, f.z);
                if (flat.sqrMagnitude > 0.0025f) yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg, -pitchLimit, pitchLimit);
                if (ControlEnabled && Mode != DiverMode.Swim && input.JumpPressed) jumpQueued = true;
                lastHeadRotation = head.rotation;
                return;
            }

            if (ControlEnabled)
            {
                Vector2 md = input.LookDelta * (mouseDegreesPerPixel * LookSensitivityScale * UserPrefs.LookSensitivity);
                Vector2 ls = input.LookStick * (stickDegreesPerSecond * LookSensitivityScale * UserPrefs.LookSensitivity * Time.unscaledDeltaTime);
                yaw += md.x + ls.x;
                float dy = md.y + ls.y;
                pitch += (InvertY != UserPrefs.InvertY) ? dy : -dy;
                pitch = Mathf.Clamp(pitch, -pitchLimit, pitchLimit);
                if (Mode != DiverMode.Swim && input.JumpPressed) jumpQueued = true;
            }

            // The neck rises when the diver stands up and returns to its swimming height in the water.
            float wantHead = Mode == DiverMode.Swim ? swimHeadHeight : DeckHeadHeight;
            Vector3 hp = head.localPosition;
            if (Mathf.Abs(hp.y - wantHead) > 0.0005f)
            {
                hp.y = Mathf.Lerp(hp.y, wantHead, 1f - Mathf.Exp(-9f * Time.deltaTime));
                head.localPosition = hp;
            }

            // An XR rig drives the head transform itself; only override rotation when we own the pose.
            head.rotation = Quaternion.Euler(pitch, yaw, 0f);
            lastHeadRotation = head.rotation;
        }

        void FixedUpdate()
        {
            if (head == null || input == null) return;
            if (Mode != DiverMode.Swim)
            {
                DeckStep(Time.fixedDeltaTime);
                return;
            }
            Vector2 mv = ControlEnabled ? input.Move : Vector2.zero;
            float vy = ControlEnabled ? input.Vertical : 0f;
            bool boosting = ControlEnabled && input.Boost;

            Quaternion r = head.rotation;
            Vector3 fwd = r * Vector3.forward;
            Vector3 right = r * Vector3.right;
            float f = mv.y >= 0f ? 1f : backwardFactor;
            Vector3 desired = fwd * (mv.y * swimSpeed * f) + right * (mv.x * swimSpeed * strafeFactor) + Vector3.up * (vy * verticalSpeed);
            Effort = Mathf.Clamp01(new Vector3(mv.x, vy, mv.y).magnitude);
            if (boosting && desired.sqrMagnitude > 0.01f)
            {
                desired *= boostMultiplier;
                Effort = 1f;
            }
            desired *= CarryFactor;

            Vector3 pos = Body.position;
            OceanCurrentField cur = OceanCurrentField.Instance;
            if (cur != null) desired += cur.Sample(pos) * currentInfluence;

            // Stay in the water: gently refuse to rise far above the surface.
            float waterY = settings != null ? settings.waterLevel : 0f;
            float surfaceY = waterY + OceanWaves.Height(pos.x, pos.z, Time.time);
            float headY = head.position.y;
            float ceiling = surfaceY + 0.28f;
            if (headY > ceiling - 0.25f) desired.y = Mathf.Min(desired.y, (ceiling - headY) * 3f);

            Body.AddForce((desired - Body.linearVelocity) * responsiveness, ForceMode.Acceleration);

            // Soft boundary of the dive area.
            BoundaryWarning01 = 0f;
            if (settings != null)
            {
                Vector2 off = pos.XZ() - settings.areaCenter;
                float dist = off.magnitude;
                float soft = settings.areaRadius - settings.boundarySoftWidth;
                if (dist > soft)
                {
                    float over = dist - soft;
                    BoundaryWarning01 = Mathf.Clamp01(over / settings.boundarySoftWidth);
                    Vector3 inward = -new Vector3(off.x, 0f, off.y).normalized;
                    Body.AddForce(inward * (over * 1.6f), ForceMode.Acceleration);
                }
            }
        }

        // ------------------------------------------------------------------ boat deck: walk, run, jump, dive leap, fall into the water

        void DeckStep(float dt)
        {
            Vector2 mv = ControlEnabled ? input.Move : Vector2.zero;
            bool run = ControlEnabled && input.Boost;
            Vector3 pos = Body.position;
            Vector3 vel = Body.linearVelocity;

            bool grounded = ProbeGround(pos, out RaycastHit hit, out float gap) && vel.y - (Platform != null ? Platform.VelocityAt(pos).y : 0f) < 0.6f;
            Platform = grounded ? hit.collider.GetComponentInParent<BoatPlatform>() : Platform;
            Vector3 platVel = Platform != null ? Platform.VelocityAt(pos) : Vector3.zero;

            Vector3 wish = Quaternion.Euler(0f, yaw, 0f) * new Vector3(mv.x, 0f, mv.y);
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            Vector3 planar = new Vector3(vel.x, 0f, vel.z);

            if (grounded)
            {
                airTime = 0f;
                Vector3 target = wish * (run ? runSpeed : walkSpeed) + new Vector3(platVel.x, 0f, platVel.z);
                planar = Vector3.MoveTowards(planar, target, groundAcceleration * dt);
                float vy = platVel.y - Mathf.Clamp(gap * 8f, 0f, 2f); // stay glued to a bobbing deck
                if (jumpQueued)
                {
                    jumpQueued = false;
                    bool leap = Platform != null && Platform.InDiveZone(pos);
                    vy = platVel.y + jumpSpeed * (leap ? 0.9f : 1f);
                    if (leap)
                    {
                        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                        planar = fwd * diveLeapSpeed + new Vector3(platVel.x, 0f, platVel.z);
                        DiveLeapActive = true;
                    }
                    SetMode(DiverMode.Air);
                    JumpStarted?.Invoke(leap);
                    Body.linearVelocity = new Vector3(planar.x, vy, planar.z);
                    return;
                }
                SetMode(DiverMode.Deck);
                Body.linearVelocity = new Vector3(planar.x, vy, planar.z);
            }
            else
            {
                airTime += dt;
                jumpQueued = false;
                if (!DiveLeapActive) planar = Vector3.MoveTowards(planar, wish * runSpeed * 0.6f, airAcceleration * dt);
                SetMode(DiverMode.Air);
                float vy = Mathf.Max(-25f, vel.y + Physics.gravity.y * dt);
                Body.linearVelocity = new Vector3(planar.x, vy, planar.z);

                float waterY = settings != null ? settings.waterLevel : 0f;
                float surfaceY = waterY + OceanWaves.Height(pos.x, pos.z, Time.time);
                if (pos.y + DeckCapsuleCenterY < surfaceY - 0.05f)
                {
                    Vector3 entryVel = Body.linearVelocity;
                    SetMode(DiverMode.Swim);
                    Body.linearVelocity = entryVel * 0.85f;
                    WaterEntered?.Invoke(new Vector3(pos.x, surfaceY, pos.z), entryVel);
                }
            }
        }

        bool ProbeGround(Vector3 pos, out RaycastHit best, out float gap)
        {
            best = default;
            gap = 0f;
            const float startAbove = 0.25f;
            Vector3 origin = pos + Vector3.down * 0.45f + Vector3.up * startAbove;
            int n = Physics.SphereCastNonAlloc(origin, 0.18f, Vector3.down, groundHits, startAbove + 0.16f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = groundHits[i];
                if (h.rigidbody == Body || h.collider.attachedRigidbody == Body) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) continue;
                if (h.normal.y < 0.5f) continue;
                if (h.distance < bestDist) { bestDist = h.distance; best = h; }
            }
            if (bestDist == float.MaxValue) return false;
            gap = Mathf.Max(0f, bestDist - startAbove);
            return gap < 0.14f;
        }
    }
}
