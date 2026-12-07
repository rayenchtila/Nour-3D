using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Teleportation for the diver. The standard <see cref="TeleportationArea"/> / curved ray / green-red arc do all the aiming; this provider
    /// decides what a teleport means for the body: on the boat pad the diver stands on the deck (walking, Deck mode), on the seabed the diver
    /// floats down above the sand (swimming). The head lands on the chosen spot, whatever the player's real position in the room is.
    /// </summary>
    public sealed class DiverTeleportProvider : TeleportationProvider
    {
        [SerializeField] DiverController diver;
        [SerializeField] XRPlayerRig rig;
        [SerializeField] BoatPlatform boat;
        [SerializeField] Collider deckPad;
        [Tooltip("How far above the seabed the head ends up after a teleport (metres).")]
        [SerializeField, Min(0.3f)] float seabedHeadHeight = 1.25f;

        /// <summary>Raised after the diver was moved: destination, true when the diver now stands on the boat deck.</summary>
        public event Action<Vector3, bool> Teleported;

        public void Configure(DiverController d, XRPlayerRig r, BoatPlatform b, Collider pad)
        {
            diver = d;
            rig = r;
            boat = b;
            deckPad = pad;
        }

        bool OnDeckPad(Vector3 p)
        {
            if (deckPad == null) return false;
            return (deckPad.ClosestPoint(p) - p).sqrMagnitude < 0.0036f;
        }

        public override bool QueueTeleportRequest(TeleportRequest teleportRequest)
        {
            if (diver == null || rig == null || !XRPlayerRig.Active || !diver.ControlEnabled) return false;

            Vector3 target = teleportRequest.destinationPosition;
            Vector3 headOffset = rig.HeadOffsetFromBody();
            float yaw = rig.HeadYaw();

            if (OnDeckPad(target))
            {
                Vector3 feet = new Vector3(target.x - headOffset.x, target.y, target.z - headOffset.z);
                diver.EnterDeck(feet, yaw, boat);
                Teleported?.Invoke(target, true);
                return true;
            }

            float headAboveBody = rig.CameraTransform != null ? rig.CameraTransform.position.y - diver.transform.position.y : diver.EyeHeight;
            Vector3 body = new Vector3(target.x - headOffset.x, target.y + seabedHeadHeight - headAboveBody, target.z - headOffset.z);
            diver.Teleport(body, yaw, diver.Pitch);
            Teleported?.Invoke(target, false);
            return true;
        }
    }
}
