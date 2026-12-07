#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Composites;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>
    /// The input actions the XR Interaction Toolkit reads: head and hand poses, grip (select) and trigger (activate) per hand,
    /// snap turn and the teleport button. Same names and control paths as the toolkit's own "XRI Default Input Actions", so the
    /// rig behaves like any standard XRI rig. The game's own actions (swim, tools, torch…) stay in <c>MarinePollution.inputactions</c>.
    /// </summary>
    public static class XRInputBuilder
    {
        public const string AssetPath = Paths.Input + "/MarinePollutionXR.inputactions";

        public static InputActionAsset Asset { get; private set; }

        public static void Build(AssetLibrary lib)
        {
            AssetUtil.Log("Creating XR input actions…");
            // make sure the toolkit's fallback composites are registered before the asset is written
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Vector3FallbackComposite).TypeHandle);
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(QuaternionFallbackComposite).TypeHandle);

            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "MarinePollutionXR";

            InputActionMap head = asset.AddActionMap("XRI Head");
            head.AddAction("Position", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlLayout: "Vector3");
            head.AddAction("Rotation", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlLayout: "Quaternion");
            head.AddAction("Tracking State", InputActionType.Value, "<XRHMD>/trackingState", expectedControlLayout: "Integer");

            foreach (string hand in new[] { "Left", "Right" })
            {
                string usage = hand + "Hand";
                InputActionMap pose = asset.AddActionMap("XRI " + hand);
                var pos = pose.AddAction("Position", InputActionType.Value, expectedControlLayout: "Vector3");
                pos.AddCompositeBinding("Vector3Fallback")
                    .With("first", $"<XRController>{{{usage}}}/pointerPosition")
                    .With("second", $"<XRController>{{{usage}}}/devicePosition");
                var rot = pose.AddAction("Rotation", InputActionType.Value, expectedControlLayout: "Quaternion");
                rot.AddCompositeBinding("QuaternionFallback")
                    .With("first", $"<XRController>{{{usage}}}/pointerRotation")
                    .With("second", $"<XRController>{{{usage}}}/deviceRotation");
                pose.AddAction("Tracking State", InputActionType.Value, $"<XRController>{{{usage}}}/trackingState", expectedControlLayout: "Integer");
                pose.AddAction("Haptic Device", InputActionType.PassThrough, $"<XRController>{{{usage}}}", expectedControlLayout: "");

                InputActionMap inter = asset.AddActionMap($"XRI {hand} Interaction");
                inter.AddAction("Select", InputActionType.Button, $"<XRController>{{{usage}}}/{{GripButton}}");
                inter.AddAction("Select Value", InputActionType.Value, $"<XRController>{{{usage}}}/{{Grip}}", expectedControlLayout: "Axis");
                inter.AddAction("Activate", InputActionType.Button, $"<XRController>{{{usage}}}/{{TriggerButton}}");
                inter.AddAction("Activate Value", InputActionType.Value, $"<XRController>{{{usage}}}/{{Trigger}}", expectedControlLayout: "Axis");
            }

            InputActionMap loco = asset.AddActionMap("XRI Right Locomotion");
            loco.AddAction("Snap Turn", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}", expectedControlLayout: "Vector2");
            loco.AddAction("Teleport Mode", InputActionType.Button, "<XRController>{RightHand}/{Primary2DAxisClick}");

            AssetUtil.WriteText(AssetPath, asset.ToJson());
            UnityEngine.Object.DestroyImmediate(asset);
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceSynchronousImport);
            Asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            if (Asset == null) throw new InvalidOperationException("XR input actions asset failed to import");
        }

        /// <summary>The InputActionReference sub-asset of one action ("XRI Left Interaction", "Select Value").</summary>
        public static InputActionReference Ref(string map, string action)
        {
            if (Asset == null) Asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            InputActionReference r = AssetDatabase.LoadAllAssetsAtPath(AssetPath).OfType<InputActionReference>()
                .FirstOrDefault(x => x.action != null && x.action.actionMap != null && x.action.actionMap.name == map && x.action.name == action);
            if (r == null) throw new InvalidOperationException($"XR action reference not found: {map}/{action}");
            return r;
        }
    }
}
#endif
