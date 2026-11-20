using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Animator parameter and state names shared by the animation builder (editor) and the avatar (run time).</summary>
    public static class DiverAnim
    {
        public const string pSpeed = "Speed";           // 0..1 planar speed on deck (idle / walk / run blend)
        public const string pMoveX = "MoveX";           // -1..1 strafe in the water
        public const string pMoveY = "MoveY";           // -1..1 vertical in the water
        public const string pMoveZ = "MoveZ";           // -1..1 forward / backward in the water
        public const string pSwimSpeed = "SwimSpeed";   // 0..1 overall swim effort
        public const string pTurn = "Turn";             // -1..1 turning rate (positive = right)
        public const string pSwimming = "Swimming";
        public const string pGrounded = "Grounded";
        public const string pCarrying = "Carrying";
        public const string pScanning = "Scanning";
        public const string pToolWorking = "ToolWorking";
        public const string pTool = "Tool";             // 0 grabber, 1 cutter, 2 sealant, 3 skimmer
        public const string tJump = "Jump";
        public const string tDive = "Dive";
        public const string tEntry = "Entry";
        public const string tGrab = "Grab";
        public const string tRelease = "Release";

        public const string StateSwim = "Swim";
        public const string StateDeck = "DeckLocomotion";

        public static readonly int Speed = Animator.StringToHash(pSpeed);
        public static readonly int MoveX = Animator.StringToHash(pMoveX);
        public static readonly int MoveY = Animator.StringToHash(pMoveY);
        public static readonly int MoveZ = Animator.StringToHash(pMoveZ);
        public static readonly int SwimSpeed = Animator.StringToHash(pSwimSpeed);
        public static readonly int Turn = Animator.StringToHash(pTurn);
        public static readonly int Swimming = Animator.StringToHash(pSwimming);
        public static readonly int Grounded = Animator.StringToHash(pGrounded);
        public static readonly int Carrying = Animator.StringToHash(pCarrying);
        public static readonly int Scanning = Animator.StringToHash(pScanning);
        public static readonly int ToolWorking = Animator.StringToHash(pToolWorking);
        public static readonly int Tool = Animator.StringToHash(pTool);
        public static readonly int Jump = Animator.StringToHash(tJump);
        public static readonly int Dive = Animator.StringToHash(tDive);
        public static readonly int Entry = Animator.StringToHash(tEntry);
        public static readonly int Grab = Animator.StringToHash(tGrab);
        public static readonly int Release = Animator.StringToHash(tRelease);
    }

    /// <summary>
    /// The visible diver. It reads the physics diver (<see cref="DiverController"/>), the toolbelt and the carried item and drives the
    /// Animator (state machine + blend trees), tilts the whole body along the swim direction, solves hand IK for carrying and tools,
    /// and moves the first-person rig's hold point, beam origin, torch and bubbles onto the character.
    /// It lives on the model that owns the Animator, so it receives <c>OnAnimatorIK</c>.
    /// </summary>
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(Animator))]
    public sealed class DiverAvatar : MonoBehaviour
    {
        [Header("Model")]
        [SerializeField] Animator animator;
        [Tooltip("Parent of the model. Positioned at the diver's hips and tilted along the swim direction every frame.")]
        [SerializeField] Transform pivot;
        [SerializeField] Transform carryAnchor;
        [SerializeField] GameObject[] toolProps = new GameObject[4];   // index = ToolId; 0 is the hand scanner
        [SerializeField] Transform[] toolMuzzles = new Transform[4];
        [SerializeField] Transform skimmerFrontGrip;
        [SerializeField] Transform mouthSocket;
        [SerializeField] Transform torchSocket;
        [SerializeField] GameObject[] fins;

        [Header("Diver systems")]
        [SerializeField] DiverController diver;
        [SerializeField] DiverToolbelt toolbelt;
        [SerializeField] HeldItemController held;
        [SerializeField] FocusDetector focus;
        [SerializeField] ThirdPersonCamera tpCamera;

        [Header("First-person rig parts moved onto the character")]
        [SerializeField] Transform holdPoint;
        [SerializeField] Transform beamOrigin;
        [SerializeField] Transform torchLight;
        [SerializeField] Transform bubbleEmitter;

        [Header("Tuning")]
        [SerializeField, Min(0.1f)] float hipsHeight = 0.98f;
        [SerializeField, Min(1f)] float swimTurnRate = 7f;
        [SerializeField, Min(1f)] float deckTurnRate = 12f;

        Renderer[] renderers;
        bool visible = true;
        bool thirdPersonRig;
        DiverMode lastMode = (DiverMode)(-1);
        bool wasCarrying;
        bool snapRotation = true;
        float swimBlend = 1f;
        float turn, prevYaw, speedParam;
        float mx, my, mz, swimSpeed;
        Quaternion bodyRotation = Quaternion.identity;
        Vector3 deckFacing = Vector3.forward;
        readonly float[] propScale = new float[4];

        // first-person local poses, restored when the camera goes back to the head
        Vector3 holdLocalPos, beamLocalPos, torchLocalPos, bubbleLocalPos;
        Quaternion holdLocalRot, beamLocalRot, torchLocalRot, bubbleLocalRot;
        Transform holdParent, beamParent, torchParent, bubbleParent;

        // IK state computed in Update, applied in OnAnimatorIK
        float ikCarry, ikTool, ikSkim, lookWeight;
        Vector3 ikLeft, ikRight, ikToolHand, lookTarget;

        public Transform CarryAnchor => carryAnchor;
        /// <summary>Direction the body is pointing (head end): up when standing, along the swim direction in the water.</summary>
        public Vector3 BodyAxis => pivot != null ? pivot.up : Vector3.up;
        public bool IsVisible => visible;

        void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.keepAnimatorStateOnDisable = true;
            renderers = (pivot != null ? pivot : transform).GetComponentsInChildren<Renderer>(true);
        }

        void OnEnable()
        {
            if (diver == null) return;
            diver.JumpStarted += OnJumpStarted;
            diver.WaterEntered += OnWaterEntered;
        }

        void OnDisable()
        {
            if (diver == null) return;
            diver.JumpStarted -= OnJumpStarted;
            diver.WaterEntered -= OnWaterEntered;
        }

        void Start()
        {
            Remember(holdPoint, out holdParent, out holdLocalPos, out holdLocalRot);
            Remember(beamOrigin, out beamParent, out beamLocalPos, out beamLocalRot);
            Remember(torchLight, out torchParent, out torchLocalPos, out torchLocalRot);
            Remember(bubbleEmitter, out bubbleParent, out bubbleLocalPos, out bubbleLocalRot);
            prevYaw = diver != null ? diver.Yaw : 0f;
            for (int i = 0; i < toolProps.Length; i++) if (toolProps[i] != null) toolProps[i].SetActive(false);
            SnapToMode();
        }

        static void Remember(Transform t, out Transform parent, out Vector3 pos, out Quaternion rot)
        {
            parent = t != null ? t.parent : null;
            pos = t != null ? t.localPosition : Vector3.zero;
            rot = t != null ? t.localRotation : Quaternion.identity;
        }

        void OnJumpStarted(bool leap) => animator.SetTrigger(leap ? DiverAnim.Dive : DiverAnim.Jump);
        void OnWaterEntered(Vector3 point, Vector3 velocity) => animator.SetTrigger(DiverAnim.Entry);

        /// <summary>Jumps straight to the animator state and body pose that match the diver's mode (start of play, respawn on the boat, teleport).</summary>
        void SnapToMode()
        {
            if (diver == null) return;
            DiverMode m = diver.Mode;
            lastMode = m;
            swimBlend = m == DiverMode.Swim ? 1f : 0f;
            snapRotation = true;
            animator.Play(m == DiverMode.Swim ? DiverAnim.StateSwim : DiverAnim.StateDeck, 0, 0f);
            animator.Update(0f);
        }

        void Update()
        {
            if (diver == null || animator == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-5f);

            bool show = tpCamera != null && tpCamera.IsThirdPerson && tpCamera.CurrentDistance > 0.8f;
            SetVisible(show);
            AttachFirstPersonRig(show && tpCamera.IsThirdPerson);

            if (diver.Mode != lastMode)
            {
                // Swim <-> Deck directly is a respawn / teleport; Deck -> Air -> Swim is a jump into the water, which plays through the Entry trigger
                bool placed = (diver.Mode == DiverMode.Deck && lastMode == DiverMode.Swim) || (diver.Mode == DiverMode.Swim && lastMode == DiverMode.Deck);
                if (placed) SnapToMode();
                else lastMode = diver.Mode;
            }

            DriveParameters(dt);
            DrivePivot(dt);
            UpdateProps(dt);
            UpdateIk(dt);
        }

        // ------------------------------------------------------------------ visibility and the first-person rig parts

        void SetVisible(bool v)
        {
            if (v == visible) return;
            visible = v;
            for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null) renderers[i].enabled = v;
        }

        void AttachFirstPersonRig(bool toAvatar)
        {
            if (toAvatar == thirdPersonRig) return;
            thirdPersonRig = toAvatar;
            if (held != null) held.SetHoldPoint(toAvatar ? carryAnchor : holdPoint);
            if (!toAvatar)
            {
                Restore(torchLight, torchParent, torchLocalPos, torchLocalRot);
                Restore(bubbleEmitter, bubbleParent, bubbleLocalPos, bubbleLocalRot);
                Restore(beamOrigin, beamParent, beamLocalPos, beamLocalRot);
                if (toolbelt != null) toolbelt.SetBeamOrigin(beamOrigin);
            }
        }

        static void Restore(Transform t, Transform parent, Vector3 pos, Quaternion rot)
        {
            if (t == null) return;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = rot;
        }

        // ------------------------------------------------------------------ animator parameters

        void DriveParameters(float dt)
        {
            DiverMode mode = diver.Mode;
            animator.SetBool(DiverAnim.Swimming, mode == DiverMode.Swim);
            animator.SetBool(DiverAnim.Grounded, mode == DiverMode.Deck);

            float spd = mode == DiverMode.Swim ? 0f : Mathf.Clamp01(diver.PlanarSpeed / Mathf.Max(0.1f, diver.RunSpeed));
            speedParam = Mathf.MoveTowards(speedParam, spd, dt * 4f);
            animator.SetFloat(DiverAnim.Speed, speedParam);

            // what the player is asking the diver to do in the water (zero when controls are locked)
            Vector2 mv = Vector2.zero;
            float vy = 0f;
            DiverInput input = diver.Input;
            if (input != null && diver.ControlEnabled) { mv = input.Move; vy = input.Vertical; }
            bool swim = mode == DiverMode.Swim;
            // do not animate a stroke when the diver is blocked
            float blocked = swim ? Mathf.Clamp01(diver.Velocity.magnitude / 0.35f) : 0f;
            mx = Mathf.MoveTowards(mx, swim ? mv.x * blocked : 0f, dt * 6f);
            mz = Mathf.MoveTowards(mz, swim ? mv.y * blocked : 0f, dt * 6f);
            my = Mathf.MoveTowards(my, swim ? vy * blocked : 0f, dt * 6f);
            swimSpeed = Mathf.Clamp01(new Vector3(mx, my, mz).magnitude);
            animator.SetFloat(DiverAnim.MoveX, mx);
            animator.SetFloat(DiverAnim.MoveY, my);
            animator.SetFloat(DiverAnim.MoveZ, mz);
            animator.SetFloat(DiverAnim.SwimSpeed, swimSpeed);

            float yawRate = Mathf.DeltaAngle(prevYaw, diver.Yaw) / dt;
            prevYaw = diver.Yaw;
            turn = Mathf.MoveTowards(turn, Mathf.Clamp(yawRate / 100f, -1f, 1f), dt * 5f);
            animator.SetFloat(DiverAnim.Turn, turn);

            bool carrying = held != null && held.Held != null;
            DiverTool tool = toolbelt != null ? toolbelt.Active : null;
            int id = tool != null ? (int)tool.Id : 0;
            animator.SetInteger(DiverAnim.Tool, id);
            animator.SetBool(DiverAnim.Carrying, carrying);
            animator.SetBool(DiverAnim.Scanning, tool != null && id == 0 && tool.IsWorking && !carrying);
            animator.SetBool(DiverAnim.ToolWorking, tool != null && id != 0 && tool.IsWorking);
            if (carrying && !wasCarrying) animator.SetTrigger(DiverAnim.Grab);
            if (!carrying && wasCarrying) animator.SetTrigger(DiverAnim.Release);
            wasCarrying = carrying;
        }

        // ------------------------------------------------------------------ body placement and orientation

        void DrivePivot(float dt)
        {
            if (pivot == null) return;
            DiverMode mode = diver.Mode;
            bool swim = mode == DiverMode.Swim;
            swimBlend = Mathf.MoveTowards(swimBlend, swim ? 1f : 0f, dt / 0.25f);
            float sb = swimBlend * swimBlend * (3f - 2f * swimBlend);

            Transform root = diver.transform;
            Vector3 deckPos = root.position + Vector3.up * (-0.45f + hipsHeight);
            Vector3 swimPos = root.position + Vector3.up * 0.1f;
            pivot.position = Vector3.Lerp(deckPos, swimPos, sb);

            Quaternion target;
            float rate;
            float yaw = diver.Yaw;
            if (swim)
            {
                float vy = diver.Velocity.y;
                float extra = Mathf.Clamp(-vy * 10f, -20f, 20f) * Mathf.Clamp01(swimSpeed * 1.4f + Mathf.Abs(vy));
                Vector3 axis = Quaternion.Euler(diver.Pitch + extra, yaw, 0f) * Vector3.forward;
                target = BodyRotation(axis, yaw);
                target *= Quaternion.AngleAxis(Mathf.Clamp(-mx * 14f - turn * 10f, -22f, 22f), Vector3.up);
                rate = swimTurnRate;
            }
            else if (diver.DiveLeapActive)
            {
                Vector3 v = diver.Velocity;
                Vector3 axis = v.sqrMagnitude > 1f ? v.normalized : Quaternion.Euler(-20f, yaw, 0f) * Vector3.forward;
                target = BodyRotation(axis, yaw);
                rate = 12f;
            }
            else
            {
                Vector3 planar = new Vector3(diver.Velocity.x, 0f, diver.Velocity.z);
                if (diver.Platform != null) planar -= new Vector3(diver.Platform.Velocity.x, 0f, diver.Platform.Velocity.z);
                if (planar.sqrMagnitude > 0.2f) deckFacing = planar.normalized;
                else
                {
                    // standing still: turn to face where the camera looks once it has moved well away
                    Vector3 cam = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    if (Vector3.Angle(deckFacing, cam) > 70f) deckFacing = Vector3.RotateTowards(deckFacing, cam, 2.2f * dt, 0f);
                }
                target = Quaternion.LookRotation(deckFacing, Vector3.up);
                rate = deckTurnRate;
            }
            bodyRotation = snapRotation ? target : Quaternion.Slerp(bodyRotation, target, 1f - Mathf.Exp(-rate * dt));
            snapRotation = false;
            pivot.rotation = bodyRotation;
        }

        /// <summary>Body rotation with the head along <paramref name="axis"/> and the belly towards the floor (or the heading when swimming straight up or down).</summary>
        static Quaternion BodyRotation(Vector3 axis, float yaw)
        {
            Vector3 belly = Vector3.ProjectOnPlane(Vector3.down, axis);
            if (belly.sqrMagnitude < 0.0004f) belly = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            return Quaternion.LookRotation(belly.normalized, axis);
        }

        // ------------------------------------------------------------------ props, fins and legacy attachments

        void UpdateProps(float dt)
        {
            DiverTool tool = toolbelt != null ? toolbelt.Active : null;
            int id = tool != null ? (int)tool.Id : 0;
            bool carrying = held != null && held.Held != null;
            bool swim = diver.Mode == DiverMode.Swim;
            for (int i = 0; i < toolProps.Length; i++)
            {
                GameObject p = toolProps[i];
                if (p == null) continue;
                bool want = visible && swim && !carrying && (i == 0 ? (tool != null && id == 0 && tool.IsWorking) : id == i);
                propScale[i] = Mathf.MoveTowards(propScale[i], want ? 1f : 0f, dt * 7f);
                bool active = propScale[i] > 0.01f;
                if (p.activeSelf != active) p.SetActive(active);
                if (active) p.transform.localScale = Vector3.one * propScale[i];
            }
            if (fins != null)
                for (int i = 0; i < fins.Length; i++)
                    if (fins[i] != null && fins[i].activeSelf != swim) fins[i].SetActive(swim);
        }

        void LateUpdate()
        {
            if (diver == null || !thirdPersonRig || !visible) return;
            Transform head = diver.Head;
            if (torchLight != null && torchSocket != null) torchLight.SetPositionAndRotation(torchSocket.position, head.rotation);
            if (bubbleEmitter != null && mouthSocket != null) bubbleEmitter.SetPositionAndRotation(mouthSocket.position, Quaternion.LookRotation(Vector3.up, head.forward));

            DiverTool tool = toolbelt != null ? toolbelt.Active : null;
            int id = tool != null ? (int)tool.Id : 0;
            Transform muzzle = id < toolMuzzles.Length ? toolMuzzles[id] : null;
            if (toolbelt != null && muzzle != null) toolbelt.SetBeamOrigin(muzzle);

            // point the tool in hand at what the reticle is on
            if (id >= 1 && id < toolProps.Length && toolProps[id] != null && toolProps[id].activeSelf)
                AimProp(toolProps[id].transform, tool);
            else if (id == 0 && toolProps[0] != null && toolProps[0].activeSelf)
                AimProp(toolProps[0].transform, tool);
        }

        void AimProp(Transform prop, DiverTool tool)
        {
            Vector3 aimPoint = tool != null && tool.IsWorking ? tool.WorkPoint : (focus != null ? focus.AimPoint : diver.Head.position + diver.Head.forward * 6f);
            Vector3 to = aimPoint - prop.position;
            if (to.sqrMagnitude < 0.01f) return;
            Quaternion want = Quaternion.LookRotation(to.normalized, pivot != null ? pivot.up : Vector3.up);
            prop.rotation = Quaternion.Slerp(prop.rotation, want, 0.85f);
        }

        // ------------------------------------------------------------------ IK targets

        void UpdateIk(float dt)
        {
            bool swim = diver.Mode == DiverMode.Swim;
            bool carrying = held != null && held.Held != null && swim;
            ikCarry = Mathf.MoveTowards(ikCarry, carrying ? 0.9f : 0f, dt * 4f);
            if (carrying)
            {
                WasteItem item = held.Held;
                Bounds b = new Bounds(item.transform.position, Vector3.zero);
                foreach (Renderer r in item.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Vector3 right = pivot != null ? pivot.right : transform.right;
                float half = Mathf.Abs(b.extents.x * right.x) + Mathf.Abs(b.extents.y * right.y) + Mathf.Abs(b.extents.z * right.z);
                half = Mathf.Clamp(half, 0.1f, 0.34f);
                ikLeft = b.center - right * (half + 0.02f);
                ikRight = b.center + right * (half + 0.02f);
            }

            DiverTool tool = toolbelt != null ? toolbelt.Active : null;
            int id = tool != null ? (int)tool.Id : 0;
            bool aiming = swim && !(held != null && held.Held != null) && tool != null && (id != 0 ? true : tool.IsWorking);
            ikTool = Mathf.MoveTowards(ikTool, aiming ? (tool.IsWorking ? 0.8f : 0.35f) : 0f, dt * 5f);
            Transform shoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Vector3 aimPoint = tool != null && tool.IsWorking ? tool.WorkPoint : (focus != null ? focus.AimPoint : diver.Head.position + diver.Head.forward * 6f);
            if (shoulder != null)
            {
                Vector3 dir = (aimPoint - shoulder.position).normalized;
                ikToolHand = shoulder.position + dir * 0.56f;
            }
            ikSkim = Mathf.MoveTowards(ikSkim, aiming && id == 3 && skimmerFrontGrip != null ? 0.9f : 0f, dt * 5f);

            lookTarget = aimPoint;
            lookWeight = Mathf.MoveTowards(lookWeight, visible ? (swim ? 0.7f : 0.45f) : 0f, dt * 3f);
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (!visible) return;
            animator.SetLookAtWeight(lookWeight, 0.25f, 0.8f, 0f, 0.5f);
            animator.SetLookAtPosition(lookTarget);

            if (ikCarry > 0.01f)
            {
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, ikCarry);
                animator.SetIKPosition(AvatarIKGoal.LeftHand, ikLeft);
                animator.SetIKPositionWeight(AvatarIKGoal.RightHand, ikCarry);
                animator.SetIKPosition(AvatarIKGoal.RightHand, ikRight);
            }
            else if (ikTool > 0.01f)
            {
                animator.SetIKPositionWeight(AvatarIKGoal.RightHand, ikTool);
                animator.SetIKPosition(AvatarIKGoal.RightHand, ikToolHand);
                if (ikSkim > 0.01f && skimmerFrontGrip != null)
                {
                    animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, ikSkim);
                    animator.SetIKPosition(AvatarIKGoal.LeftHand, skimmerFrontGrip.position);
                }
            }
        }
    }
}
