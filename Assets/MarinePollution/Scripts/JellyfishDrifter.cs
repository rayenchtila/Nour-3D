using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Moon-jelly style drifter, used to show how plastic bags are mistaken for jellyfish by turtles.</summary>
    public sealed class JellyfishDrifter : MonoBehaviour
    {
        [SerializeField] Vector3 home;
        [SerializeField, Min(1f)] float range = 6f;
        [SerializeField, Min(0.1f)] float speed = 0.25f;
        [SerializeField] Vector2 depthRange = new Vector2(-9f, -2.5f);

        Vector3 target;
        float seed;
        float retarget;

        public void Configure(Vector3 homePos, float r, Vector2 depth)
        {
            home = homePos;
            range = r;
            depthRange = depth;
        }

        void Awake()
        {
            seed = Random.value * 50f;
            if (home == Vector3.zero) home = transform.position;
        }

        void Update()
        {
            retarget -= Time.deltaTime;
            if (retarget <= 0f || (target - transform.position).sqrMagnitude < 0.5f)
            {
                retarget = Random.Range(8f, 16f);
                Vector2 o = Random.insideUnitCircle * range;
                target = new Vector3(home.x + o.x, Random.Range(depthRange.x, depthRange.y), home.z + o.y);
            }
            Vector3 dir = (target - transform.position);
            Vector3 cur = OceanCurrentField.Instance != null ? OceanCurrentField.Instance.Sample(transform.position) : Vector3.zero;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.6f + seed);
            Vector3 v = dir.normalized * (speed * (0.35f + 0.65f * pulse)) + cur * 0.6f;
            transform.position += v * Time.deltaTime;
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            Quaternion tilt = Quaternion.Euler(Mathf.Sin(Time.time * 0.5f + seed) * 6f, transform.eulerAngles.y + (flat.sqrMagnitude > 0.0001f ? 0f : 0f), Mathf.Cos(Time.time * 0.4f + seed) * 6f);
            transform.rotation = Quaternion.Slerp(transform.rotation, tilt, Time.deltaTime * 0.8f);
            transform.Rotate(0f, 6f * Time.deltaTime, 0f, Space.World);
        }
    }
}
