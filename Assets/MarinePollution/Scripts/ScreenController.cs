using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.UI
{
    static class UiUtil
    {
        public static void HookSounds(VisualElement root)
        {
            root.Query<Button>().ForEach(HookButton);
        }

        public static void HookButton(Button b)
        {
            b.RegisterCallback<ClickEvent>(_ => PollutionEvents.RaiseSfx("ui_click"));
            b.RegisterCallback<PointerEnterEvent>(_ => PollutionEvents.RaiseSfx("ui_hover"));
        }

        public static void Show(VisualElement screen, bool visible) =>
            screen.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        public static void FocusLater(VisualElement el)
        {
            el.schedule.Execute(() => el.Focus()).StartingIn(60);
        }
    }

    /// <summary>Common plumbing for the full-screen views: bind once, react to director state, hide when not needed.</summary>
    public abstract class ScreenController : MonoBehaviour
    {
        [SerializeField] protected ExperienceDirector director;
        protected UIDocument doc;
        protected VisualElement root;
        protected VisualElement screen;
        bool bound;

        protected abstract string ScreenName { get; }
        protected abstract void OnBind();
        protected abstract bool ShouldShow(GameState state, OverlayKind overlay);
        protected virtual void OnShown() { }

        public void Configure(ExperienceDirector d) => director = d;

        void Awake() => doc = GetComponent<UIDocument>();
        void Start() => TryBind();

        void TryBind()
        {
            if (bound) return;
            root = doc.rootVisualElement;
            screen = root != null ? root.Q(ScreenName) : null;
            if (screen == null) return;
            UiUtil.HookSounds(screen);
            OnBind();
            bound = true;
            UiUtil.Show(screen, false);
        }

        bool visible;

        protected virtual void Update()
        {
            if (!bound) { TryBind(); if (!bound) return; }
            GameState st = director != null ? director.State : GameState.Briefing;
            OverlayKind ov = director != null ? director.Overlay : OverlayKind.None;
            bool want = ShouldShow(st, ov);
            if (want != visible)
            {
                visible = want;
                UiUtil.Show(screen, want);
                if (want) OnShown();
            }
        }
    }
}
