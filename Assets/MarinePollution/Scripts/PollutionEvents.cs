using System;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Lightweight static event hub that decouples simulation, gameplay, missions, scoring, audio and UI.
    /// Subscriptions are cleared on subsystem registration so "Enter Play Mode without domain reload" stays safe.
    /// </summary>
    public static class PollutionEvents
    {
        public static event Action<IScannable, string> Scanned;                 // target, codexId
        public static event Action<WasteItem> ItemGrabbed;
        public static event Action<WasteItem> ItemReleased;
        public static event Action<WasteItem, WasteBin, bool> ItemSorted;       // item, bin, correct
        public static event Action<LeakSource> LeakSealed;
        public static event Action<float> OilRemainingChanged;                  // 0..1 remaining
        public static event Action<NetStrand> NetStrandCut;
        public static event Action<SeaTurtle> AnimalFreed;
        public static event Action<float> OceanHealthChanged;                   // 0..100
        public static event Action<ToolId> ToolChanged;
        public static event Action<ToolId> ToolUnlocked;
        public static event Action<GameState> StateChanged;
        public static event Action<string, ToastKind> Toast;
        public static event Action<string> CodexUnlocked;                       // codexId
        public static event Action<MissionRuntime> MissionStarted;
        public static event Action<MissionRuntime> MissionCompleted;
        public static event Action<MissionRuntime> MissionProgressed;
        public static event Action AllMissionsCompleted;
        public static event Action<int, int> ScoreChanged;                      // total, delta
        public static event Action<string> SfxRequested;                        // sfx key
        public static event Action<Vector3, string> SfxRequestedAt;             // position, sfx key

        public static void RaiseScanned(IScannable t, string codexId) => Scanned?.Invoke(t, codexId);
        public static void RaiseItemGrabbed(WasteItem i) => ItemGrabbed?.Invoke(i);
        public static void RaiseItemReleased(WasteItem i) => ItemReleased?.Invoke(i);
        public static void RaiseItemSorted(WasteItem i, WasteBin b, bool ok) => ItemSorted?.Invoke(i, b, ok);
        public static void RaiseLeakSealed(LeakSource l) => LeakSealed?.Invoke(l);
        public static void RaiseOilRemainingChanged(float r) => OilRemainingChanged?.Invoke(r);
        public static void RaiseNetStrandCut(NetStrand s) => NetStrandCut?.Invoke(s);
        public static void RaiseAnimalFreed(SeaTurtle a) => AnimalFreed?.Invoke(a);
        public static void RaiseOceanHealthChanged(float h) => OceanHealthChanged?.Invoke(h);
        public static void RaiseToolChanged(ToolId t) => ToolChanged?.Invoke(t);
        public static void RaiseToolUnlocked(ToolId t) => ToolUnlocked?.Invoke(t);
        public static void RaiseStateChanged(GameState s) => StateChanged?.Invoke(s);
        public static void RaiseToast(string message, ToastKind kind = ToastKind.Info) => Toast?.Invoke(message, kind);
        public static void RaiseCodexUnlocked(string id) => CodexUnlocked?.Invoke(id);
        public static void RaiseMissionStarted(MissionRuntime m) => MissionStarted?.Invoke(m);
        public static void RaiseMissionCompleted(MissionRuntime m) => MissionCompleted?.Invoke(m);
        public static void RaiseMissionProgressed(MissionRuntime m) => MissionProgressed?.Invoke(m);
        public static void RaiseAllMissionsCompleted() => AllMissionsCompleted?.Invoke();
        public static void RaiseScoreChanged(int total, int delta) => ScoreChanged?.Invoke(total, delta);
        public static void RaiseSfx(string key) => SfxRequested?.Invoke(key);
        public static void RaiseSfxAt(Vector3 position, string key) => SfxRequestedAt?.Invoke(position, key);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetAll()
        {
            Scanned = null; ItemGrabbed = null; ItemReleased = null; ItemSorted = null; LeakSealed = null;
            OilRemainingChanged = null; NetStrandCut = null; AnimalFreed = null; OceanHealthChanged = null;
            ToolChanged = null; ToolUnlocked = null; StateChanged = null; Toast = null; CodexUnlocked = null;
            MissionStarted = null; MissionCompleted = null; MissionProgressed = null; AllMissionsCompleted = null;
            ScoreChanged = null; SfxRequested = null; SfxRequestedAt = null;
        }
    }
}
