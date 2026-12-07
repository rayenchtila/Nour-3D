using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// Test helper: queues the virtual-device events and processes them at the very start of every frame, before the XR Interaction
    /// Manager runs. A real headset delivers its button presses that way, and the toolkit only starts a grab on the frame a press
    /// arrives ("was performed this frame"). Events queued from a test coroutine would be consumed by the before-render update of the
    /// same frame (XR devices ask for it) and look one frame old to the toolkit, so nothing would ever be selected.
    /// It also redraws the ray and teleport-arc lines every frame: the toolkit does that in <c>Application.onBeforeRender</c>, which
    /// the windowless test runner never raises, so without this the lines would be empty in the screenshots (in the Editor and in a
    /// headset the toolkit does it itself).
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class XRInputPump : MonoBehaviour
    {
        /// <summary>Called right before the update so the test can queue its events at the very moment they are processed.</summary>
        public static Action BeforeUpdate;

        static readonly MethodInfo DrawLine = typeof(XRInteractorLineVisual).GetMethod("OnBeforeRenderLineVisual",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        void Update()
        {
            BeforeUpdate?.Invoke();
            InputSystem.Update();
        }

        void LateUpdate()
        {
            if (DrawLine == null) return;
            foreach (var visual in FindObjectsByType<XRInteractorLineVisual>())
                if (visual.isActiveAndEnabled) DrawLine.Invoke(visual, null);
        }

        void OnDestroy() => BeforeUpdate = null;
    }
}
