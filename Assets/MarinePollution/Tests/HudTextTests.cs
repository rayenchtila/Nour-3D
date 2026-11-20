using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>The chapter card and the chapter banner stay short: no "CHAPTER n OF m" counter, and every chapter's one-line brief is five words at most.</summary>
    public sealed class HudTextTests : InputTestFixture
    {
        static VisualElement HudRoot()
        {
            foreach (UIDocument d in Object.FindObjectsByType<UIDocument>())
            {
                VisualElement root = d.rootVisualElement;
                if (root != null && root.Q("hud") != null) return root;
            }
            return null;
        }

        static int Words(string s) => (s ?? string.Empty).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Length;

        [UnityTest, Timeout(120000)]
        public IEnumerator ChapterTextHasNoCounterAndEveryBriefIsShort()
        {
            InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            yield return TestHelpers.LoadScene();
            ExperienceDirector.Instance.BeginDive();
            yield return TestHelpers.WaitSeconds(1.0f);

            VisualElement root = HudRoot();
            Assert.IsNotNull(root, "the HUD is on screen");
            Assert.IsNull(root.Q("mission-chapter"), "the mission card has no chapter counter");
            Assert.IsNull(root.Q("banner-kicker"), "the chapter banner has no chapter counter");
            foreach (Label l in root.Query<Label>().ToList())
                Assert.IsFalse(Regex.IsMatch(l.text ?? string.Empty, @"CHAPTER\s+\d+\s+OF\s+\d+", RegexOptions.IgnoreCase), "a label still reads '" + l.text + "'");

            string card = root.Q<Label>("mission-brief").text;
            string banner = root.Q<Label>("banner-text").text;
            Assert.IsFalse(string.IsNullOrEmpty(card), "the card shows the chapter's brief");
            Assert.AreEqual(card, banner, "card and banner show the same brief");

            var missions = Object.FindAnyObjectByType<MissionManager>();
            Assert.GreaterOrEqual(missions.Missions.Count, 6);
            foreach (var m in missions.Missions)
                Assert.LessOrEqual(Words(m.def.briefing), 5, "chapter " + m.number + " (" + m.def.title + "): \"" + m.def.briefing + "\"");
        }

        /// <summary>
        /// No tool bar ("1 Grab &amp; Scan / 2 Locked ...") and no tip line ("Look at debris and hold RMB to scan it") anywhere in the game.
        /// The bottom line only speaks once the site is recovered, to say how to finish the dive (see GameplayTests).
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator HudHasNoToolBarAndNoTipLine()
        {
            InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            yield return TestHelpers.LoadScene();
            ExperienceDirector.Instance.BeginDive();
            yield return TestHelpers.WaitSeconds(1.0f);

            VisualElement root = HudRoot();
            Assert.IsNotNull(root, "the HUD is on screen");
            Assert.IsNull(root.Q("toolbar"), "no tool bar");
            Assert.AreEqual(0, root.Query<VisualElement>(className: "tool").ToList().Count, "no tool slots");
            string[] banned = { "Locked", "Grab & Scan", "Line cutter", "Leak sealant", "Skimmer", "Grabber", "Cutter", "Sealant" };
            foreach (Label l in root.Query<Label>().ToList())
                CollectionAssert.DoesNotContain(banned, l.text, "a label still reads '" + l.text + "'");

            Label hint = root.Q<Label>("hint");
            Assert.IsNotNull(hint, "the bottom line exists (it carries the finish message)");
            Assert.IsEmpty(hint.text, "no tip line at the start of the dive");
            yield return TestHelpers.WaitSeconds(1.5f);
            Assert.IsEmpty(hint.text, "no tip line while diving");
        }
    }
}
