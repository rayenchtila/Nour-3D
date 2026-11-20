using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Keeps the large water-surface disc centred on the viewer and publishes the shared wave parameters.
    /// Waves are evaluated in world space in the shader, so following the camera never makes them swim.
    /// </summary>
    [DefaultExecutionOrder(90)]
    public sealed class WaterSurface : MonoBehaviour
    {
        [SerializeField] ExperienceSettings settings;
        [SerializeField] Transform follow;

        public void Configure(ExperienceSettings s, Transform target)
        {
            settings = s;
            follow = target;
        }

        void OnEnable() => OceanWaves.PushGlobals(Time.time);

        void LateUpdate()
        {
            OceanWaves.PushGlobals(Time.time);
            Transform f = follow != null ? follow : (Camera.main != null ? Camera.main.transform : null);
            float y = settings != null ? settings.waterLevel : 0f;
            Vector3 p = f != null ? f.position : Vector3.zero;
            transform.position = new Vector3(p.x, y, p.z);
        }
    }
}
