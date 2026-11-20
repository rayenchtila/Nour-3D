using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OceanDiscovery.Pollution.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// The Informations screen (the Codex in the code):
    ///  - every row of its list has a status icon (green check = found, red cross = still to do) instead of a coloured dot, and
    ///    rows still to do read "Not done yet";
    ///  - there is no green label above its title, and the right-hand pane carries only the selected entry's information in big
    ///    white text, for EVERY entry, found or not (no lock message);
    ///  - the word "Codex" is gone from everything the player can read.
    /// </summary>
    public sealed class InformationsTests
    {
        static VisualElement FindRoot(string elementName)
        {
            foreach (UIDocument d in Object.FindObjectsByType<UIDocument>())
            {
                VisualElement root = d.rootVisualElement;
                if (root != null && root.Q(elementName) != null) return root;
            }
            return null;
        }

        static List<VisualElement> Rows(VisualElement root) =>
            root.Query<VisualElement>(className: "cx-row").ToList();

        /// <summary>The entries in the order the list shows them: grouped by section, sections in order of first appearance.</summary>
        static List<CodexEntryView> ListOrder(CodexSystem codex)
        {
            var order = new List<string>();
            var bySection = new Dictionary<string, List<CodexEntryView>>();
            foreach (CodexEntryView e in codex.Entries)
            {
                if (!bySection.TryGetValue(e.section, out List<CodexEntryView> l)) { l = new List<CodexEntryView>(); bySection[e.section] = l; order.Add(e.section); }
                l.Add(e);
            }
            return order.SelectMany(s => bySection[s]).ToList();
        }

        /// <summary>Selects a row the way a player's keyboard focus or click does, and waits until the pane has followed.</summary>
        static IEnumerator Select(VisualElement row, System.Func<bool> paneShowsIt)
        {
            row.Focus();
            yield return null;
            yield return null;
            if (paneShowsIt()) yield break;
            using (ClickEvent click = ClickEvent.GetPooled())
            {
                click.target = row;
                row.SendEvent(click);
            }
            yield return null;
            yield return null;
        }

        static void AssertBigAndWhite(Label label, float minSize, string what)
        {
            Assert.GreaterOrEqual(label.resolvedStyle.fontSize, minSize, what + " is in big text");
            Color c = label.resolvedStyle.color;
            Assert.GreaterOrEqual(Mathf.Min(c.r, c.g, c.b), 0.85f, what + " is white");
        }

        [UnityTest, Timeout(480000)]
        public IEnumerator InformationsScreenShowsStatusIconsAndBigWhiteInformationForEveryEntry()
        {
            yield return TestHelpers.LoadScene();
            ExperienceDirector director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(0.5f);
            CodexSystem codex = CodexSystem.Instance;
            Assert.AreEqual(0, codex.UnlockedCount, "nothing is found at the start");

            // ---- nothing found yet: a red cross and "Not done yet" on every row, no dots
            director.OpenCodex();
            yield return TestHelpers.WaitSeconds(0.6f);
            VisualElement root = FindRoot("cx-list");
            Assert.IsNotNull(root, "the Informations screen exists");
            List<VisualElement> rows = Rows(root);
            Assert.AreEqual(codex.TotalCount, rows.Count, "one row per entry");
            Assert.AreEqual(0, root.Query<VisualElement>(className: "cx-row__dot").ToList().Count, "the coloured dots are gone");
            foreach (VisualElement row in rows)
            {
                StatusGlyph glyph = row.Q<StatusGlyph>();
                Assert.IsNotNull(glyph, "every row has a status icon");
                Assert.AreEqual(StatusGlyph.GlyphKind.Error, glyph.Kind, "nothing found yet: a cross on every row");
                Assert.AreEqual("Not done yet", row.Q<Label>(className: "cx-row__name").text, "rows still to do say so");
            }

            // no green label above the title, and none of the old lock texts in the right-hand pane
            List<string> texts = root.Query<TextElement>().ToList().Select(t => t.text ?? string.Empty).ToList();
            CollectionAssert.DoesNotContain(texts, "INFORMATIONS", "the green label above the title is gone");
            CollectionAssert.DoesNotContain(texts, "NOT DONE YET", "the lock heading is gone from the right-hand pane");
            foreach (string t in texts)
            {
                StringAssert.DoesNotContain("Scan it in the field", t);
                StringAssert.DoesNotContain("Find this kind of debris", t);
                StringAssert.DoesNotContain("Aim at it", t);
            }
            // no footer note; the CLOSE button is red and stays at the right-hand edge
            foreach (string t in texts) StringAssert.DoesNotContain("Persistence figures", t, "the footer note is gone");
            VisualElement panel = root.Q(className: "codex__panel");
            VisualElement footer = root.Q(className: "cx-footer");
            Button close = root.Q<Button>("btn-close");
            Assert.AreEqual("CLOSE", close.text);
            Color bg = close.resolvedStyle.backgroundColor;
            Assert.Greater(bg.r, 0.6f, "the CLOSE button is red");
            Assert.Less(bg.g, 0.4f, "the CLOSE button is red");
            Assert.Less(bg.b, 0.35f, "the CLOSE button is red");
            Assert.Less(panel.worldBound.xMax - close.worldBound.xMax, 90f, "the CLOSE button is at the right-hand edge");
            Assert.Greater(panel.worldBound.xMax - close.worldBound.xMax, 0f, "the CLOSE button is inside the panel");
            yield return TestHelpers.Shot("36_informations_empty");

            // ---- every entry shows its information in big white text, found or not
            Label lead = root.Q<Label>("cx-locked-lead");
            Label body = root.Q<Label>("cx-locked-body");
            List<CodexEntryView> order = ListOrder(codex);
            Assert.AreEqual(rows.Count, order.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                CodexEntryView e = order[i];
                yield return Select(rows[i], () => lead.text == e.summary);
                Assert.AreEqual(e.summary, lead.text, "row " + i + " shows its entry's description");
                Assert.IsFalse(string.IsNullOrWhiteSpace(lead.text), "row " + i + " has information to show");
                AssertBigAndWhite(lead, 28f, "the description of row " + i);
                float bottom = lead.worldBound.yMax;
                if (string.IsNullOrEmpty(e.body)) Assert.AreEqual(DisplayStyle.None, body.resolvedStyle.display, "no empty text block under the description");
                else
                {
                    Assert.AreEqual(e.body, body.text, "row " + i + " shows its entry's second paragraph");
                    AssertBigAndWhite(body, 22f, "the text under the description of row " + i);
                    bottom = body.worldBound.yMax;
                }
                Assert.LessOrEqual(bottom, footer.worldBound.yMin, "row " + i + ": the text runs into the footer");
                Assert.GreaterOrEqual(lead.worldBound.yMin, panel.worldBound.yMin, "row " + i + ": the text starts above the panel");
            }
            director.Resume();
            yield return TestHelpers.WaitSeconds(0.3f);

            // ---- two entries found: their rows turn into a green check with the entry's name
            codex.Unlock("pet_bottle");
            codex.Unlock("topic_leak");
            string bottle = codex.Find("pet_bottle").title;
            string leak = codex.Find("topic_leak").title;
            director.OpenCodex();
            yield return TestHelpers.WaitSeconds(0.6f);
            root = FindRoot("cx-list");
            rows = Rows(root);
            int done = rows.Count(r => r.Q<StatusGlyph>().Kind == StatusGlyph.GlyphKind.Success);
            int todo = rows.Count(r => r.Q<StatusGlyph>().Kind == StatusGlyph.GlyphKind.Error);
            Assert.AreEqual(2, done, "two rows are done");
            Assert.AreEqual(codex.TotalCount - 2, todo, "every other row is still to do");
            foreach (string title in new[] { bottle, leak })
            {
                VisualElement row = rows.FirstOrDefault(r => r.Q<Label>(className: "cx-row__name").text == title);
                Assert.IsNotNull(row, "the row of '" + title + "' shows its name");
                Assert.AreEqual(StatusGlyph.GlyphKind.Success, row.Q<StatusGlyph>().Kind, "'" + title + "' has a green check");
            }
            Assert.AreEqual(codex.TotalCount - 2, rows.Count(r => r.Q<Label>(className: "cx-row__name").text == "Not done yet"), "the other rows still read Not done yet");
            yield return TestHelpers.Shot("37_informations_found");
            director.Resume();
            yield return TestHelpers.WaitSeconds(0.3f);

            // ---- everything found: every entry's full card has its information in big white text and fits the panel
            foreach (CodexEntryView e in codex.Entries.ToList()) codex.Unlock(e.id);
            Assert.AreEqual(codex.TotalCount, codex.UnlockedCount, "everything is found");
            director.OpenCodex();
            yield return TestHelpers.WaitSeconds(0.6f);
            root = FindRoot("cx-list");
            rows = Rows(root);
            order = ListOrder(codex);
            footer = root.Q(className: "cx-footer");
            Label title2 = root.Q<Label>("cx-title");
            Label summary = root.Q<Label>("cx-summary");
            Label text = root.Q<Label>("cx-body");
            Label tip = root.Q<Label>("cx-tip");
            Assert.AreEqual(codex.TotalCount, rows.Count(r => r.Q<StatusGlyph>().Kind == StatusGlyph.GlyphKind.Success), "a green check on every row");
            for (int i = 0; i < rows.Count; i++)
            {
                CodexEntryView e = order[i];
                yield return Select(rows[i], () => title2.text == e.title);
                Assert.AreEqual(e.title, title2.text, "row " + i + " shows its entry");
                Assert.AreEqual(e.summary, summary.text, e.title + ": the description");
                AssertBigAndWhite(summary, 20f, e.title + ": the description");
                Assert.AreEqual(e.body, text.text, e.title + ": the second paragraph");
                AssertBigAndWhite(text, 20f, e.title + ": the second paragraph");
                Assert.LessOrEqual(tip.worldBound.yMax, footer.worldBound.yMin + 1f, e.title + ": the text runs into the footer");
            }
            // show a long one in the picture
            VisualElement rowForShot = rows[rows.Count / 2];
            yield return Select(rowForShot, () => false);
            yield return TestHelpers.Shot("38_informations_all_done");
            director.Resume();
            yield return TestHelpers.WaitSeconds(0.3f);

            // ---- the old names are gone from every screen the scene has built (HUD, start screen, pause, Informations, ...)
            List<string> every = Object.FindObjectsByType<UIDocument>()
                .Where(d => d.rootVisualElement != null)
                .SelectMany(d => d.rootVisualElement.Query<TextElement>().ToList())
                .Select(t => t.text ?? string.Empty)
                .ToList();
            Assert.Greater(every.Count, 25, "the scan covers the whole UI");
            foreach (string t in every)
            {
                string lower = t.ToLowerInvariant();
                Assert.IsFalse(lower.Contains("codex"), "a screen still says Codex: '" + t + "'");
                Assert.AreNotEqual("undiscovered", lower, "a label still says Undiscovered");
                Assert.AreNotEqual("not yet discovered", lower, "a label still says NOT YET DISCOVERED");
            }
            Assert.IsTrue(every.Contains("NEW INFORMATION"), "the HUD card announces NEW INFORMATION");
            Assert.IsTrue(every.Contains("INFORMATIONS"), "the pause menu has its INFORMATIONS button");
        }
    }
}
