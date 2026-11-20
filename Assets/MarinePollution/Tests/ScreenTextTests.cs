using System.Collections;
using System.Linq;
using NUnit.Framework;
using OceanDiscovery.Pollution.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// Short, calm text: the HUD's water quality shows an arrow instead of a dot, and the Informations pane has no green kicker line and
    /// says everything in one short white line.
    /// </summary>
    public sealed class ScreenTextTests : InputTestFixture
    {
        static VisualElement RootWith(string elementName)
        {
            foreach (UIDocument d in Object.FindObjectsByType<UIDocument>())
            {
                VisualElement root = d.rootVisualElement;
                if (root != null && root.Q(elementName) != null) return root;
            }
            return null;
        }

        static int Words(string s) => (s ?? string.Empty).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Length;

        static void OneShortLine(string what, string text, int maxWords)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(text), what + " is empty");
            Assert.IsFalse(text.Contains("\n"), what + " has more than one line: \"" + text + "\"");
            Assert.LessOrEqual(Words(text), maxWords, what + " is too long: \"" + text + "\"");
            Assert.LessOrEqual(text.Length, 50, what + " is too long: \"" + text + "\"");
        }

        static bool IsGreenish(Color c) => c.g > c.r + 0.25f && c.g >= c.b - 0.1f;

        /// <summary>Every text the Informations pane can show is one short line (checked on the data, so all entries are covered).</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator EveryInformationsTextIsOneShortLine()
        {
            yield return TestHelpers.LoadScene();
            CodexDatabase db = CodexSystem.Instance.Database;
            Assert.GreaterOrEqual(db.wasteTypes.Length, 20, "the debris entries are there");
            Assert.GreaterOrEqual(db.topics.Length, 7, "the topic entries are there");
            foreach (WasteType w in db.wasteTypes)
            {
                OneShortLine(w.displayName + ": description", w.description, 6);
                OneShortLine(w.displayName + ": why it matters", w.impact, 8);
                OneShortLine(w.displayName + ": what to do", w.disposalTip, 8);
                OneShortLine(w.displayName + ": material", w.materialName, 4);
                OneShortLine(w.displayName + ": persistence", w.PersistenceLabel, 4);
                OneShortLine(w.displayName + ": persistence note", CodexController.PersistenceNote(w), 6);
            }
            foreach (CodexTopic t in db.topics)
            {
                OneShortLine(t.title + ": summary", t.summary, 7);
                OneShortLine(t.title + ": what is happening", t.body, 8);
                OneShortLine(t.title + ": key fact", t.keyFact, 8);
            }
        }

        /// <summary>Opens every Informations entry: no green kicker, no dot, white one-line texts.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator InformationsPaneHasNoGreenLineAndEveryTextIsOneLine()
        {
            InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(0.5f);
            CodexSystem codex = CodexSystem.Instance;
            foreach (CodexEntryView e in codex.Entries.ToList()) codex.Unlock(e.id);
            director.OpenCodex();
            yield return TestHelpers.WaitSeconds(0.8f);

            VisualElement root = RootWith("cx-list");
            Assert.IsNotNull(root, "the Informations screen is open");
            Assert.IsNull(root.Q("cx-section"), "the green kicker line above the title is gone");
            Assert.AreEqual(0, root.Query(className: "dot").ToList().Count, "no dots on the Informations screen");

            var rows = root.Q<ScrollView>("cx-list").Query<VisualElement>(className: "cx-row").ToList();
            Assert.AreEqual(codex.TotalCount, rows.Count, "a row for every entry");
            Label title = root.Q<Label>("cx-title");
            VisualElement content = root.Q("cx-content");
            foreach (VisualElement row in rows)
            {
                string name = row.Q<Label>(className: "cx-row__name").text;
                row.Focus();
                yield return null;
                yield return null;
                if (title.text != name)
                {
                    using (ClickEvent click = ClickEvent.GetPooled())
                    {
                        click.target = row;
                        row.SendEvent(click);
                    }
                    yield return null;
                    yield return null;
                }
                Assert.AreEqual(name, title.text, "selecting the row shows its entry");

                foreach (string labelName in new[] { "cx-summary", "cx-body", "cx-tip", "cx-persist-note" })
                {
                    Label l = root.Q<Label>(labelName);
                    if (float.IsNaN(l.layout.height) || l.layout.height <= 0f) continue;      // the persistence block is hidden for topics
                    Assert.AreEqual(WhiteSpace.NoWrap, l.resolvedStyle.whiteSpace, name + ": " + labelName + " never wraps");
                    Assert.Less(l.layout.height, l.resolvedStyle.fontSize * 1.9f, name + ": " + labelName + " is one line (\"" + l.text + "\")");
                }
                foreach (TextElement t in content.Query<TextElement>().ToList())
                {
                    if (float.IsNaN(t.layout.height) || t.layout.height <= 0f) continue;
                    Assert.IsFalse(IsGreenish(t.resolvedStyle.color), name + ": green text \"" + t.text + "\"");
                }
                foreach (Label v in content.Query<Label>(className: "cx-fact__value").ToList())
                {
                    Color c = v.resolvedStyle.color;
                    Assert.IsTrue(c.r > 0.8f && c.g > 0.8f && c.b > 0.8f, name + ": the value \"" + v.text + "\" is white");
                }
            }
            yield return TestHelpers.Shot("informations_one_line");
            director.Resume();
        }

        /// <summary>The water-quality readout shows an arrow, not a dot: green and pointing up for good water, a down arrow when it is not good.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator WaterQualityShowsAnArrowInsteadOfADot()
        {
            InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(1.0f);

            VisualElement hud = RootWith("hud");
            Assert.IsNotNull(hud, "the HUD is there");
            Assert.IsNull(hud.Q("readout-quality-dot"), "the dot is gone");
            var arrow = hud.Q<TrendArrow>("readout-quality-arrow");
            Assert.IsNotNull(arrow, "the water quality has an arrow");
            Label quality = hud.Q<Label>("readout-quality");

            // clean water at the start of the dive: a green arrow pointing up
            Assert.AreEqual("Good", quality.text, "the dive starts in good water");
            Assert.IsTrue(arrow.Up, "good water points up");
            Assert.IsTrue(arrow.Tint.g > arrow.Tint.r + 0.25f, "the arrow is green");
            Assert.AreEqual(quality.resolvedStyle.color.g, arrow.Tint.g, 0.02f, "the arrow has the colour of the word");
            yield return TestHelpers.Shot("water_quality_good");

            // beside a leaking drum the water is not good: a down arrow
            LeakSource leak = LeakSource.All.First();
            PollutionField pf = PollutionField.Instance;
            Time.timeScale = 6f;
            float guard = 0f;
            while (guard < 60f)
            {
                Vector3 p = leak.transform.position + Vector3.up * 1.1f + Vector3.right * 0.9f;
                TestHelpers.Place(p, 0f, 0f);
                director.Diver.Body.linearVelocity = Vector3.zero;
                yield return TestHelpers.WaitSeconds(0.25f);
                guard += 0.25f;
                if (pf.Stress01(director.Diver.Head.position) >= 0.14f && quality.text != "Good") break;
            }
            Time.timeScale = 1f;
            Debug.Log("[MP-TEST] water quality beside the drum: " + quality.text + ", stress " + pf.Stress01(director.Diver.Head.position).ToString("0.00"));
            Assert.AreNotEqual("Good", quality.text, "the water beside a leaking drum is not good");
            Assert.IsFalse(arrow.Up, "water that is not good points down");
            Assert.IsFalse(arrow.Tint.g > arrow.Tint.r + 0.25f, "a down arrow is not green");
            yield return TestHelpers.Shot("water_quality_not_good");
        }
    }
}
