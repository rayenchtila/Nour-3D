using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>An abandoned ("ghost") net draped over the rocks. Cutting all strands frees the entangled turtle.</summary>
    public sealed class GhostNet : MonoBehaviour
    {
        [SerializeField] NetStrand[] strands;
        [SerializeField] SeaTurtle turtle;
        [SerializeField] Transform netBody;
        [SerializeField] WasteItem[] leftovers;

        int cut;
        float sag;
        float sagTarget;
        Vector3 bodyStartPos;
        Vector3 bodyStartScale;

        public int StrandCount => strands != null ? strands.Length : 0;
        public int StrandsCut => cut;
        public bool IsReleased { get; private set; }

        public void Configure(NetStrand[] s, SeaTurtle t, Transform body, WasteItem[] rest)
        {
            strands = s;
            turtle = t;
            netBody = body;
            leftovers = rest;
        }

        void Awake()
        {
            // Hidden before any Start() runs, so the director's initial debris count never includes the remnants.
            if (leftovers != null)
                foreach (WasteItem w in leftovers)
                    if (w != null) w.gameObject.SetActive(false);
        }

        void Start()
        {
            if (netBody != null)
            {
                bodyStartPos = netBody.localPosition;
                bodyStartScale = netBody.localScale;
            }
        }

        public void NotifyCut(NetStrand s)
        {
            cut++;
            sagTarget = Mathf.Clamp01(cut / (float)Mathf.Max(1, StrandCount)) * 0.8f;
            if (cut >= StrandCount) Release();
        }

        void Release()
        {
            if (IsReleased) return;
            IsReleased = true;
            sagTarget = 1f;
            if (turtle != null) turtle.Free();
            if (leftovers != null)
                foreach (WasteItem w in leftovers)
                {
                    if (w == null || w.gameObject.activeSelf) continue;
                    w.gameObject.SetActive(true);
                    WasteItem.AddToInitialCount(1);
                }
        }

        void Update()
        {
            if (netBody == null) return;
            sag = Mathf.MoveTowards(sag, sagTarget, Time.deltaTime * 0.35f);
            netBody.localPosition = bodyStartPos + Vector3.down * (0.9f * sag);
            netBody.localScale = new Vector3(bodyStartScale.x, bodyStartScale.y * (1f - 0.5f * sag), bodyStartScale.z);
        }
    }
}
