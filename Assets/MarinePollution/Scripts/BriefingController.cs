using UnityEngine;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.UI
{
    /// <summary>The start screen: one centred menu with START, SOUND (on / off) and QUIT.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BriefingController : ScreenController
    {
        const float DefaultVolume = 0.85f;

        Button sound;
        float volumeBeforeMute = DefaultVolume;

        protected override string ScreenName => "briefing";

        protected override void OnBind()
        {
            screen.AddToClassList("is-live");   // from here on (Play) the menu sits over the running underwater scene
            screen.Q<Button>("btn-begin").clicked += () => director.BeginExperience();
            screen.Q<Button>("btn-quit").clicked += () => director.Quit();
            sound = screen.Q<Button>("btn-sound");
            sound.clicked += ToggleSound;
            UserPrefs.Changed += RefreshSound;
            RefreshSound();
        }

        void OnDestroy() => UserPrefs.Changed -= RefreshSound;

        protected override bool ShouldShow(GameState state, OverlayKind overlay) => state == GameState.Briefing;

        protected override void OnShown()
        {
            RefreshSound();
            UiUtil.FocusLater(screen.Q<Button>("btn-begin"));
        }

        static bool SoundOn => UserPrefs.MasterVolume > 0.001f;

        /// <summary>Mutes the game, or brings back the volume it had before (the pause menu's volume steps stay in charge of the level).</summary>
        void ToggleSound()
        {
            if (SoundOn)
            {
                volumeBeforeMute = UserPrefs.MasterVolume;
                UserPrefs.MasterVolume = 0f;
            }
            else UserPrefs.MasterVolume = volumeBeforeMute > 0.001f ? volumeBeforeMute : DefaultVolume;
        }

        void RefreshSound()
        {
            if (sound == null) return;
            sound.text = SoundOn ? "SOUND: ON" : "SOUND: OFF";
            sound.EnableInClassList("is-off", !SoundOn);
        }
    }
}
