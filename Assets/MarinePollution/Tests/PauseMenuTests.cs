using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OceanDiscovery.Pollution.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>The pause menu opens with one big white word, PAUSED, and a pause icon in front of it. The old small line and heading are gone.</summary>
    public sealed class PauseMenuTests : InputTestFixture
    {
        static VisualElement PauseScreen()
        {
            foreach (UIDocument d in Object.FindObjectsByType<UIDocument>())
            {
                VisualElement root = d.rootVisualElement;
                VisualElement screen = root != null ? root.Q("pause") : null;
                if (screen != null) return screen;
            }
            return null;
        }

        static bool IsWhite(Color c) => c.r > 0.85f && c.g > 0.85f && c.b > 0.85f && c.a > 0.99f;

        [UnityTest, Timeout(180000)]
        public IEnumerator PauseMenuTitleIsAWhitePausedWithAnIcon()
        {
            InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            yield return TestHelpers.LoadScene();
            ExperienceDirector director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(0.5f);
            director.Pause();
            yield return TestHelpers.WaitSeconds(0.6f);

            VisualElement screen = PauseScreen();
            Assert.IsNotNull(screen, "the pause menu exists");
            Assert.AreEqual(DisplayStyle.Flex, screen.resolvedStyle.display, "the pause menu is showing");

            // the old small line and heading are gone
            var texts = screen.Query<TextElement>().ToList();
            foreach (TextElement t in texts)
            {
                string upper = (t.text ?? string.Empty).ToUpperInvariant();
                Assert.IsFalse(upper.Contains("DIVE PAUSED"), "the small line \"DIVE PAUSED\" is gone");
                Assert.IsFalse(upper.Contains("TAKE A BREATH"), "the heading \"Take a breath\" is gone");
            }

            // the title: the word PAUSED, big and white, and the biggest text in the menu
            Label title = screen.Q<Label>("pause-title");
            Assert.IsNotNull(title, "the menu has a title");
            Assert.AreEqual("PAUSED", title.text);
            Assert.GreaterOrEqual(title.resolvedStyle.fontSize, 48f, "the title is big");
            Assert.IsTrue(IsWhite(title.resolvedStyle.color), "the title is white");
            foreach (TextElement t in texts.Where(t => t != title && !string.IsNullOrEmpty(t.text)))
                Assert.Less(t.resolvedStyle.fontSize, title.resolvedStyle.fontSize, "\"" + t.text + "\" is smaller than the title");

            // the pause icon: white, sitting in front of the word on the same line
            var icon = screen.Q<PauseIcon>("pause-icon");
            Assert.IsNotNull(icon, "the title has a pause icon");
            Assert.IsTrue(IsWhite(icon.Tint), "the icon is white");
            Assert.Greater(icon.layout.width, 40f, "the icon has a size");
            Assert.Greater(icon.layout.height, 40f, "the icon has a size");
            Assert.LessOrEqual(icon.worldBound.xMax, title.worldBound.xMin + 1f, "the icon comes before the word");
            Assert.AreEqual(title.worldBound.center.y, icon.worldBound.center.y, 8f, "the icon and the word are on one line");

            // icon and word are centred above the buttons
            VisualElement dialog = screen.Q(className: "dialog");
            Assert.IsNotNull(dialog, "the dialog exists");
            float middle = (icon.worldBound.xMin + title.worldBound.xMax) * 0.5f;
            Assert.AreEqual(dialog.worldBound.center.x, middle, 10f, "the title is centred");

            // the menu keeps its buttons
            CollectionAssert.IsSubsetOf(new[] { "btn-resume", "btn-codex", "btn-restart", "btn-quit" }, screen.Query<Button>().ToList().Select(b => b.name).ToArray());
            yield return TestHelpers.Shot("pause_menu");

            // the icon is really drawn: a white ring around two white bars with a dark gap between them (read back from the picture just written)
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(ImageConversion.LoadImage(picture, File.ReadAllBytes(Path.Combine(TestHelpers.ShotDir, "pause_menu.png"))), "the picture can be read back");
                float scale = picture.width / screen.panel.visualTree.worldBound.width;      // panel units to picture pixels
                Rect box = icon.worldBound;
                float size = Mathf.Min(box.width, box.height);
                Vector2 c = box.center;
                Color PixelAt(float panelX, float panelY) =>
                    picture.GetPixel(Mathf.Clamp(Mathf.RoundToInt(panelX * scale), 0, picture.width - 1), Mathf.Clamp(picture.height - 1 - Mathf.RoundToInt(panelY * scale), 0, picture.height - 1));

                Assert.IsTrue(IsWhite(PixelAt(c.x, box.yMin + size * 0.05f)), "the ring is drawn (white at its top)");
                Assert.IsTrue(IsWhite(PixelAt(c.x - size * 0.15f, c.y)), "the left bar is drawn");
                Assert.IsTrue(IsWhite(PixelAt(c.x + size * 0.15f, c.y)), "the right bar is drawn");
                Assert.Less(PixelAt(c.x, c.y).r, 0.5f, "there is a gap between the two bars");
                Assert.Less(PixelAt(c.x, box.yMin - size * 0.1f).r, 0.5f, "nothing is drawn outside the ring");
            }
            finally
            {
                Object.Destroy(picture);
            }
            director.Resume();
        }
    }
}
