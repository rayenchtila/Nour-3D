using System;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Finds the interactable under the diver's reticle with a two-stage sphere cast (precise, then a wider assist
    /// radius for small litter). Solid scenery in front of a target correctly occludes it.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class FocusDetector : MonoBehaviour
    {
        [SerializeField] DiverController diver;
        [SerializeField] HeldItemController held;
        [SerializeField] ExperienceSettings settings;
        [SerializeField, Min(0.02f)] float tightRadius = 0.1f;
        [SerializeField, Min(0.05f)] float assistRadius = 0.42f;

        readonly RaycastHit[] hits = new RaycastHit[24];
        bool offsetAim;
        Vector3 reachOrigin;
        float maxReach;
        IFocusTarget current;

        public IFocusTarget Current => current;
        public float CurrentDistance { get; private set; }
        public bool AimHit { get; private set; }
        public Vector3 AimPoint { get; private set; }
        public float MaxRange { get; set; }
        public Func<IFocusTarget, bool> HighlightFilter { get; set; }

        public void Configure(DiverController d, HeldItemController h, ExperienceSettings s)
        {
            diver = d;
            held = h;
            settings = s;
        }

        void LateUpdate()
        {
            if (diver == null || diver.Head == null) return;
            Transform head = diver.Head;
            diver.GetAim(out Vector3 aimOrigin, out Vector3 dir);
            Vector3 origin = aimOrigin + dir * 0.12f;
            float reach = MaxRange > 0f ? MaxRange : (settings != null ? settings.interactRange : 3.4f);
            // Third person: the ray starts at the camera behind the diver, so it is cast further and reach is measured from the diver's head.
            offsetAim = diver.AimIsOffset;
            reachOrigin = head.position;
            maxReach = reach;
            float range = offsetAim ? reach + Vector3.Distance(origin, reachOrigin) : reach;

            IFocusTarget found = Cast(origin, dir, tightRadius, range, false, false, out float dist, out bool blocked, out Vector3 aim, out bool aimHit);
            if (found == null)
            {
                // Assist pass. A thin ray that just misses a small item lands on the seabed behind it and reports
                // "blocked", so the assist pass must run regardless. Scenery grazed by the fat sphere is not an
                // occluder either; instead the candidate needs a clear line of sight from the eye, which also
                // rejects items that really are hidden behind rocks.
                IFocusTarget assisted = Cast(origin, dir, assistRadius, range, true, false, out float assistDist, out _, out _, out _);
                if (assisted != null) { found = assisted; dist = assistDist; }
            }
            else if (found is CoralColony)
            {
                // Litter is what the player works on: a coral colony behind or beside a piece of debris must not steal
                // the focus. Only litter close to the reticle, in front of (or just behind) the coral, takes over.
                IFocusTarget litter = Cast(origin, dir, assistRadius, range, true, true, out float litterDist, out _, out _, out _);
                if (litter != null && litterDist <= dist + 0.6f && LateralOffset(origin, dir, litter.LabelAnchor) <= 0.3f)
                {
                    found = litter;
                    dist = litterDist;
                }
            }

            AimHit = aimHit;
            AimPoint = aimHit ? aim : origin + dir * range;
            CurrentDistance = found != null ? dist : 0f;

            if (!ReferenceEquals(found, current))
            {
                if (current != null && !(current is UnityEngine.Object o && o == null)) current.SetFocused(false);
                current = found;
            }
            if (current != null)
            {
                bool show = HighlightFilter == null || HighlightFilter(current);
                current.SetFocused(show);
            }
        }

        /// <summary>Distance of a point from the aim ray.</summary>
        static float LateralOffset(Vector3 origin, Vector3 dir, Vector3 point)
        {
            Vector3 v = point - origin;
            return (v - dir * Vector3.Dot(v, dir)).magnitude;
        }

        bool HasLineOfSight(Vector3 origin, Collider target, IFocusTarget owner, Rigidbody heldBody)
        {
            Vector3 p = target.bounds.ClosestPoint(origin);
            Vector3 to = p - origin;
            float d = to.magnitude;
            if (d < 0.05f) return true;
            if (!Physics.Raycast(origin, to / d, out RaycastHit hit, d, ~(1 << 2), QueryTriggerInteraction.Ignore)) return true;
            Rigidbody rb = hit.collider.attachedRigidbody;
            if (rb != null && (rb == diver.Body || rb == heldBody)) return true;
            return ReferenceEquals(hit.collider.GetComponentInParent<IFocusTarget>(), owner);
        }

        IFocusTarget Cast(Vector3 origin, Vector3 dir, float radius, float range, bool assist, bool litterOnly, out float distance, out bool blocked, out Vector3 aimPoint, out bool aimHit)
        {
            distance = 0f;
            blocked = false;
            aimPoint = default;
            aimHit = false;
            int n = Physics.SphereCastNonAlloc(origin, radius, dir, hits, range, ~(1 << 2), QueryTriggerInteraction.Ignore);
            // Insertion sort by distance (n is tiny).
            for (int i = 1; i < n; i++)
            {
                RaycastHit key = hits[i];
                int j = i - 1;
                while (j >= 0 && hits[j].distance > key.distance) { hits[j + 1] = hits[j]; j--; }
                hits[j + 1] = key;
            }
            Rigidbody heldBody = held != null && held.Held != null ? held.Held.Body : null;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = hits[i];
                if (h.distance <= 0f && h.point == Vector3.zero) continue; // started inside the collider
                Rigidbody rb = h.collider.attachedRigidbody;
                if (rb != null && (rb == diver.Body || rb == heldBody)) continue;
                IFocusTarget t = h.collider.GetComponentInParent<IFocusTarget>();
                bool available = t != null && t.IsAvailable;
                if (assist && !available) continue; // scenery grazed by the wide sphere: judged by line of sight instead
                if (litterOnly && !(t is WasteItem)) continue;
                if (!aimHit) { aimHit = true; aimPoint = h.point; }
                if (available)
                {
                    if (assist && !HasLineOfSight(origin, h.collider, t, heldBody)) continue;
                    distance = h.distance;
                    if (offsetAim)
                    {
                        distance = Mathf.Max(0f, Vector3.Distance(h.point, reachOrigin) - radius);
                        if (distance > maxReach) continue; // beyond the diver's reach, even though the camera sees it
                    }
                    return t;
                }
                blocked = true; // solid scenery (or an inert prop) is in the way
                return null;
            }
            return null;
        }
    }
}
