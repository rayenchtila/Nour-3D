using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class PauseController : ScreenController
    {
        const int Segments = 10;
        readonly List<VisualElement> volSegs = new List<VisualElement>();
        readonly List<VisualElement> sensSegs = new List<VisualElement>();
        Button swInvert, swMap, swMarkers;

        protected override string ScreenName => "pause";

        protected override void OnBind()
        {
            screen.Q<Button>("btn-resume").clicked += () => director.Resume();
            screen.Q<Button>("btn-codex").clicked += () => director.OpenCodex();
            screen.Q<Button>("btn-restart").clicked += () => director.Restart();
            screen.Q<Button>("btn-quit").clicked += () => director.Quit();

            BuildSegments(screen.Q("vol-segs"), volSegs);
            BuildSegments(screen.Q("sens-segs"), sensSegs);
            screen.Q<Button>("vol-dec").clicked += () => UserPrefs.MasterVolume = UserPrefs.MasterVolume - 0.1f;
            screen.Q<Button>("vol-inc").clicked += () => UserPrefs.MasterVolume = UserPrefs.MasterVolume + 0.1f;
            screen.Q<Button>("sens-dec").clicked += () => UserPrefs.LookSensitivity = UserPrefs.LookSensitivity - 0.2f;
            screen.Q<Button>("sens-inc").clicked += () => UserPrefs.LookSensitivity = UserPrefs.LookSensitivity + 0.2f;
            swInvert = screen.Q<Button>("sw-invert");
            swMap = screen.Q<Button>("sw-map");
            swInvert.clicked += () => UserPrefs.InvertY = !UserPrefs.InvertY;
            swMap.clicked += () => UserPrefs.ShowMiniMap = !UserPrefs.ShowMiniMap;
            swMarkers = screen.Q<Button>("sw-markers");
            swMarkers.clicked += () => UserPrefs.ShowMarkers = !UserPrefs.ShowMarkers;
            UserPrefs.Changed += Refresh;
            Refresh();
        }

        void OnDestroy() => UserPrefs.Changed -= Refresh;

        static void BuildSegments(VisualElement container, List<VisualElement> list)
        {
            container.Clear();
            list.Clear();
            for (int i = 0; i < Segments; i++)
            {
                var seg = new VisualElement();
                seg.AddToClassList("stepper__seg");
                seg.pickingMode = PickingMode.Ignore;
                container.Add(seg);
                list.Add(seg);
            }
        }

        void Refresh()
        {
            if (screen == null) return;
            int vol = Mathf.RoundToInt(UserPrefs.MasterVolume * Segments);
            for (int i = 0; i < volSegs.Count; i++) volSegs[i].EnableInClassList("is-on", i < vol);
            int sens = Mathf.RoundToInt((UserPrefs.LookSensitivity - 0.2f) / 0.2f);
            for (int i = 0; i < sensSegs.Count; i++) sensSegs[i].EnableInClassList("is-on", i < sens);
            swInvert.text = UserPrefs.InvertY ? "ON" : "OFF";
            swInvert.EnableInClassList("is-on", UserPrefs.InvertY);
            swMap.text = UserPrefs.ShowMiniMap ? "ON" : "OFF";
            swMap.EnableInClassList("is-on", UserPrefs.ShowMiniMap);
            swMarkers.text = UserPrefs.ShowMarkers ? "ON" : "OFF";
            swMarkers.EnableInClassList("is-on", UserPrefs.ShowMarkers);
        }

        protected override bool ShouldShow(GameState state, OverlayKind overlay) => state == GameState.Paused && overlay == OverlayKind.Pause;

        protected override void OnShown()
        {
            Refresh();
            UiUtil.FocusLater(screen.Q<Button>("btn-resume"));
        }
    }
}
