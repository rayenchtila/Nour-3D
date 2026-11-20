using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>The start screen is one centred menu: the title and three buttons (START, SOUND, QUIT), nothing else.</summary>
    public sealed class MainMenuTests : InputTestFixture
    {
        static VisualElement StartScreen()
        {
            foreach (UIDocument d in Object.FindObjectsByType<UIDocument>())
            {
                VisualElement root = d.rootVisualElement;
                VisualElement screen = root != null ? root.Q("briefing") : null;
                if (screen != null) return screen;
            }
            return null;
        }

        /// <summary>Activates a button the way the keyboard or a gamepad does (Submit), which runs the button's click handler.</summary>
        static void Submit(Button b)
        {
            using (NavigationSubmitEvent e = NavigationSubmitEvent.GetPooled())
            {
                e.target = b;
                b.SendEvent(e);
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator StartScreenIsOneCentredMenuWithStartSoundAndQuit()
        {
            InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            float volume = UserPrefs.MasterVolume;
            try
            {
                UserPrefs.MasterVolume = 0.85f;
                yield return TestHelpers.LoadScene();
                yield return TestHelpers.WaitSeconds(0.6f);
                ExperienceDirector director = ExperienceDirector.Instance;
                Assert.AreEqual(GameState.Briefing, director.State, "the game opens on the start screen");

                VisualElement screen = StartScreen();
                Assert.IsNotNull(screen, "the start screen exists");
                Assert.AreEqual(DisplayStyle.Flex, screen.resolvedStyle.display, "the start screen is showing");

                // nothing but the title and three buttons
                var buttons = screen.Query<Button>().ToList();
                CollectionAssert.AreEqual(new[] { "btn-begin", "btn-sound", "btn-quit" }, buttons.Select(b => b.name).ToArray());
                CollectionAssert.AreEqual(new[] { "START", "SOUND: ON", "QUIT" }, buttons.Select(b => b.text).ToArray());
                var labels = screen.Query<Label>().ToList();
                Assert.AreEqual(1, labels.Count, "only the title is written on the start screen");
                Assert.AreEqual("Click START to play", labels[0].text, "the title tells the player what to do");
                Assert.IsNull(screen.Q(className: "mainmenu__rule"), "no line under the title");
                Assert.LessOrEqual(labels[0].resolvedStyle.fontSize, 72f, "the sentence is not shouted at the player");

                // centred on the screen, horizontally and vertically
                VisualElement menu = screen.Q(className: "mainmenu");
                Assert.IsNotNull(menu, "the menu column exists");
                Assert.AreEqual(screen.worldBound.center.x, menu.worldBound.center.x, 2f, "centred horizontally");
                Assert.AreEqual(screen.worldBound.center.y, menu.worldBound.center.y, 2f, "centred vertically");
                Assert.LessOrEqual(menu.worldBound.width, screen.worldBound.width * 0.8f, "the menu fits comfortably on the screen");
                Assert.GreaterOrEqual(menu.worldBound.xMin, 0f, "and the sentence is not cut off on the left");
                Assert.LessOrEqual(menu.worldBound.xMax, screen.worldBound.width, "or on the right");
                Assert.LessOrEqual(labels[0].worldBound.width, menu.worldBound.width, "the title stays inside the menu, on one line");
                Assert.Less(labels[0].worldBound.height, labels[0].resolvedStyle.fontSize * 1.8f, "one line, not wrapped");
                yield return TestHelpers.Shot("main_menu");

                // SOUND switches the game's volume off and back on
                Button sound = screen.Q<Button>("btn-sound");
                Submit(sound);
                yield return null;
                Assert.AreEqual(0f, UserPrefs.MasterVolume, 1e-4f, "SOUND turns the volume off");
                Assert.AreEqual("SOUND: OFF", sound.text);
                Assert.AreEqual(0f, AudioListener.volume, 1e-4f, "the audio really is off");
                Submit(sound);
                yield return null;
                Assert.AreEqual(0.85f, UserPrefs.MasterVolume, 1e-4f, "SOUND brings the old volume back");
                Assert.AreEqual("SOUND: ON", sound.text);
                Assert.AreEqual(0.85f, AudioListener.volume, 1e-4f);

                // START begins the dive and the menu goes away
                Submit(screen.Q<Button>("btn-begin"));
                yield return TestHelpers.WaitSeconds(1.0f);
                Assert.AreEqual(GameState.Diving, director.State, "START begins the dive");
                Assert.AreEqual(DisplayStyle.None, screen.resolvedStyle.display, "the menu is hidden once the dive has started");
            }
            finally
            {
                UserPrefs.MasterVolume = volume;
            }
        }
    }
}
