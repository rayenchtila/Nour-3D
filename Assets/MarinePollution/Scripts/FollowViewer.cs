using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OceanDiscovery.Pollution
{
    /// <summary>Keeps an object (suspended-particle emitter, light shafts…) glued to the viewer.</summary>
    [DefaultExecutionOrder(95)]
    public sealed class FollowViewer : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] Vector3 offset;
        [SerializeField] bool followRotationYaw;
        [SerializeField, Min(0f)] float snapGrid;

        public void Configure(Transform t, Vector3 o)
        {
            target = t;
            offset = o;
        }

        void LateUpdate()
        {
            Transform t = target != null ? target : (Camera.main != null ? Camera.main.transform : null);
            if (t == null) return;
            Vector3 p = t.position + offset;
            if (snapGrid > 0f)
            {
                p.x = Mathf.Round(p.x / snapGrid) * snapGrid;
                p.z = Mathf.Round(p.z / snapGrid) * snapGrid;
            }
            transform.position = p;
            if (followRotationYaw) transform.rotation = Quaternion.Euler(0f, t.eulerAngles.y, 0f);
        }
    }
}
