using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// Before Play (and for the first frame of Play) no screen controller has run, so every view shows with the style it has in its
    /// UXML and USS. Only the start screen may be visible then; the others wait until a controller shows them. The Game view in the
    /// Editor shows exactly this state while the scene is open and Play has not been pressed. The start screen's backdrop is solid in
    /// that state (the underwater scene only exists while playing) and translucent over the live scene once Play runs.
    /// </summary>
    public sealed class UiDefaultsTests
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator OnlyTheStartScreenIsVisibleUntilAControllerShowsAnother()
        {
            yield return TestHelpers.LoadScene();
            var originals = Object.FindObjectsByType<UIDocument>().Where(d => d.visualTreeAsset != null && d.panelSettings != null).ToList();
            Assert.GreaterOrEqual(originals.Count, 6, "the scene has the six views (HUD, Codex, Pause, Quiz, Results, start screen)");

            // while playing, the start screen sits over the live underwater scene
            VisualElement liveStart = originals.Select(d => d.rootVisualElement != null ? d.rootVisualElement.Q("briefing") : null).FirstOrDefault(e => e != null);
            Assert.IsNotNull(liveStart, "the running start screen exists");
            Assert.IsTrue(liveStart.ClassListContains("is-live"), "the running start screen is marked live");
            float liveAlpha = liveStart.resolvedStyle.backgroundColor.a;

            // fresh documents on the same UXML and panel: no controller has touched them
            var copies = new List<UIDocument>();
            foreach (UIDocument d in originals)
            {
                var go = new GameObject("DefaultsOf_" + d.visualTreeAsset.name);
                go.SetActive(false);
                UIDocument copy = go.AddComponent<UIDocument>();
                copy.panelSettings = d.panelSettings;
                copy.visualTreeAsset = d.visualTreeAsset;
                copy.sortingOrder = d.sortingOrder;
                go.SetActive(true);
                copies.Add(copy);
            }
            foreach (UIDocument d in originals) d.gameObject.SetActive(false);   // the picture below then shows only the untouched copies
            yield return null;
            yield return null;
            yield return null;
            yield return TestHelpers.Shot("ui_defaults_before_play");

            var display = new Dictionary<string, DisplayStyle>();
            float untouchedAlpha = -1f;
            foreach (UIDocument c in copies)
            {
                VisualElement screen = c.rootVisualElement != null ? c.rootVisualElement.Q(className: "screen") : null;
                Assert.IsNotNull(screen, "a view without a screen element: " + c.visualTreeAsset.name);
                display[screen.name] = screen.resolvedStyle.display;
                if (screen.name == "briefing") untouchedAlpha = screen.resolvedStyle.backgroundColor.a;
            }
            foreach (UIDocument c in copies) Object.Destroy(c.gameObject);

            CollectionAssert.IsSubsetOf(new[] { "briefing", "pause", "codex", "quiz", "results", "hud" }, display.Keys.ToArray(), "every view was found");
            Assert.AreEqual(DisplayStyle.Flex, display["briefing"], "the start screen is what shows before Play");
            string[] shown = display.Where(kv => kv.Key != "briefing" && kv.Value != DisplayStyle.None).Select(kv => kv.Key).OrderBy(n => n).ToArray();
            Assert.IsEmpty(shown, "these views would be on screen before Play: " + string.Join(", ", shown));
            Assert.AreEqual(1f, untouchedAlpha, 0.01f, "before Play the start screen's backdrop is solid (no running scene behind it)");
            Assert.Less(liveAlpha, 0.9f, "while playing the start screen is translucent over the live scene");
        }
    }
}
