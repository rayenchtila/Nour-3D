using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Animates the visible glove from the controller: squeezing the grip closes the middle, ring and little fingers and the thumb, pulling the
    /// trigger closes the index finger. Grip held with the trigger released leaves the index finger out, so the hand points. A hand that holds
    /// something wraps around it.
    /// </summary>
    public sealed class XRHandPose : MonoBehaviour
    {
        [Header("Input")]
        [SerializeField] XRInputValueReader<float> gripValue = new XRInputValueReader<float>("Select Value");
        [SerializeField] XRInputValueReader<float> triggerValue = new XRInputValueReader<float>("Activate Value");
        [Tooltip("The interactors on this hand (direct and ray): the glove wraps around whatever any of them holds.")]
        [SerializeField] XRBaseInteractor[] holders;

        [Header("Bones (proximal, middle, distal)")]
        [SerializeField] Transform[] index = new Transform[3];
        [SerializeField] Transform[] middle = new Transform[3];
        [SerializeField] Transform[] ring = new Transform[3];
        [SerializeField] Transform[] pinky = new Transform[3];
        [SerializeField] Transform[] thumb = new Transform[3];

        [Header("Curl angles at full squeeze (degrees)")]
        [SerializeField] Vector3 fingerCurl = new Vector3(78f, 95f, 62f);
        [SerializeField] Vector3 thumbFlex = new Vector3(8f, 38f, 55f);
        [SerializeField] Vector3 thumbOppose = new Vector3(34f, 10f, 0f);
        [Tooltip("+1 right hand, -1 left hand: which way the thumb swings across the palm.")]
        [SerializeField] float thumbSign = 1f;
        [SerializeField, Min(1f)] float speed = 14f;

        Quaternion[][] rest;
        Transform[][] bones;
        readonly float[] curl = new float[5];
        float manualGrip = -1f, manualTrigger = -1f;
        bool ready;

        /// <summary>0 = open, 1 = fully closed for index, middle, ring, pinky, thumb.</summary>
        public float Curl(int finger) => curl[Mathf.Clamp(finger, 0, 4)];
        public bool HasBones => index != null && index.Length > 0 && index[0] != null;

#if UNITY_EDITOR
        /// <summary>Editor builder hook: assigns the glove bones.</summary>
        public void SetBones(Transform[] i, Transform[] m, Transform[] r, Transform[] p, Transform[] t, float thumbDirection)
        {
            index = i; middle = m; ring = r; pinky = p; thumb = t; thumbSign = thumbDirection;
        }

        /// <summary>Editor builder hook: grip / trigger actions and the interactor that tells when the hand holds something.</summary>
        public void SetInputs(UnityEngine.InputSystem.InputActionReference grip, UnityEngine.InputSystem.InputActionReference trigger, params XRBaseInteractor[] holding)
        {
            gripValue.inputSourceMode = XRInputValueReader.InputSourceMode.InputActionReference;
            gripValue.inputActionReference = grip;
            triggerValue.inputSourceMode = XRInputValueReader.InputSourceMode.InputActionReference;
            triggerValue.inputActionReference = trigger;
            holders = holding;
        }
#endif

        void Awake() => Capture();

        void Capture()
        {
            bones = new[] { index, middle, ring, pinky, thumb };
            rest = new Quaternion[5][];
            for (int f = 0; f < 5; f++)
            {
                rest[f] = new Quaternion[3];
                for (int j = 0; j < 3; j++)
                    rest[f][j] = bones[f] != null && j < bones[f].Length && bones[f][j] != null ? bones[f][j].localRotation : Quaternion.identity;
            }
            ready = true;
        }

        void OnEnable()
        {
            gripValue?.EnableDirectActionIfModeUsed();
            triggerValue?.EnableDirectActionIfModeUsed();
        }

        void OnDisable()
        {
            gripValue?.DisableDirectActionIfModeUsed();
            triggerValue?.DisableDirectActionIfModeUsed();
        }

        /// <summary>Overrides the controller input (tests, cutscenes). Pass a negative value to hand control back to the controller.</summary>
        public void SetManual(float grip, float trigger)
        {
            manualGrip = grip;
            manualTrigger = trigger;
        }

        void Update()
        {
            if (!ready) Capture();
            float grip = manualGrip >= 0f ? manualGrip : (gripValue != null ? gripValue.ReadValue() : 0f);
            float trig = manualTrigger >= 0f ? manualTrigger : (triggerValue != null ? triggerValue.ReadValue() : 0f);
            bool holding = false;
            if (holders != null)
                for (int i = 0; i < holders.Length && !holding; i++)
                    holding = holders[i] != null && holders[i].hasSelection;

            float idle = 0.12f;                                     // a relaxed glove is never flat
            float closed = Mathf.Max(grip, holding ? 0.85f : 0f);
            float t = Time.unscaledDeltaTime * speed;
            curl[0] = Mathf.MoveTowards(curl[0], Mathf.Max(idle * 0.6f, holding ? Mathf.Max(trig, 0.8f) : trig), t);
            curl[1] = Mathf.MoveTowards(curl[1], Mathf.Max(idle, closed), t);
            curl[2] = Mathf.MoveTowards(curl[2], Mathf.Max(idle * 1.1f, closed), t);
            curl[3] = Mathf.MoveTowards(curl[3], Mathf.Max(idle * 1.25f, closed), t);
            curl[4] = Mathf.MoveTowards(curl[4], Mathf.Max(idle * 0.5f, Mathf.Max(closed, trig * 0.55f)), t);
            Apply();
        }

        void Apply()
        {
            for (int f = 0; f < 5; f++)
            {
                Transform[] chain = bones[f];
                if (chain == null) continue;
                for (int j = 0; j < 3 && j < chain.Length; j++)
                {
                    Transform b = chain[j];
                    if (b == null) continue;
                    Quaternion q = f == 4
                        ? Quaternion.AngleAxis(thumbOppose[j] * curl[f] * thumbSign, Vector3.up) * Quaternion.AngleAxis(thumbFlex[j] * curl[f], Vector3.right)
                        : Quaternion.AngleAxis(fingerCurl[j] * curl[f], Vector3.right);
                    b.localRotation = rest[f][j] * q;
                }
            }
        }
    }
}
