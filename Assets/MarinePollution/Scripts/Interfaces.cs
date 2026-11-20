using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Anything the diver can look at and (depending on the equipped tool) act upon.</summary>
    public interface IFocusTarget
    {
        FocusKind Kind { get; }
        string DisplayName { get; }
        /// <summary>Second line shown under the name, e.g. "Hold [RMB] to scan".</summary>
        string StatusLine { get; }
        /// <summary>World position the HUD label is anchored to.</summary>
        Vector3 LabelAnchor { get; }
        /// <summary>False once consumed / sealed / freed – such targets are skipped by the detector.</summary>
        bool IsAvailable { get; }
        void SetFocused(bool focused);
    }

    /// <summary>Targets that can be identified with the scanner to unlock Codex knowledge.</summary>
    public interface IScannable
    {
        bool CanScan { get; }
        string CodexId { get; }
        void CompleteScan();
    }

    /// <summary>Ecosystem health groups used to weigh the Ocean Health index.</summary>
    public enum EcosystemGroup
    {
        Coral,
        Vegetation,
        Fish,
    }
}
