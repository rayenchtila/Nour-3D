using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OceanDiscovery.Pollution.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// Regression guards for two Codex content bugs: the microplastics sentence was shown under every item's persistence bar
    /// (including steel drums), and the corroded drum's pictures showed the sealant clamp, which must only appear in play once
    /// the leak has been sealed.
    /// </summary>
    public sealed class CodexContentTests
    {
        static Label FindLabel(string name)
        {
            foreach (var d in Object.FindObjectsByType<UIDocument>())
            {
                var l = d.rootVisualElement?.Q<Label>(name);
                if (l != null) return l;
            }
            return null;
        }

        /// <summary>Selects the Codex row with this title the way a player's focus or click does.</summary>
        static IEnumerator SelectRow(string title)
        {
            VisualElement row = null;
            foreach (var d in Object.FindObjectsByType<UIDocument>())
            {
                var list = d.rootVisualElement?.Q<ScrollView>("cx-list");
                if (list == null) continue;
                row = list.Query<VisualElement>(className: "cx-row").ToList().FirstOrDefault(r => r.Q<Label>(className: "cx-row__name")?.text == title);
            }
            Assert.IsNotNull(row, "Codex row '" + title + "' not found (is the entry unlocked?)");
            row.Focus();
            yield return null;
            yield return null;
            if (FindLabel("cx-title")?.text != title)
            {
                using (var click = ClickEvent.GetPooled())
                {
                    click.target = row;
                    row.SendEvent(click);
                }
                yield return null;
                yield return null;
            }
            Assert.AreEqual(title, FindLabel("cx-title")?.text, "selecting the row should show its entry");
        }

        /// <summary>The note text, for every kind of debris in the Codex: microplastics for plastics only.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator PersistenceNoteMentionsMicroplasticsOnlyForPlastics()
        {
            yield return TestHelpers.LoadScene();
            WasteType[] all = CodexSystem.Instance.Database.wasteTypes;
            foreach (BinCategory c in new[] { BinCategory.Plastic, BinCategory.Metal, BinCategory.Glass, BinCategory.Hazardous })
                Assert.IsTrue(all.Any(w => w.category == c), "this check would be vacuous without a " + c + " item");
            foreach (WasteType w in all)
            {
                string note = CodexController.PersistenceNote(w);
                StringAssert.StartsWith("An estimate.", note, w.id + ": the note says it is an estimate");
                if (w.category == BinCategory.Plastic) StringAssert.Contains("microplastics", note, w.id + " is plastic");
                else StringAssert.DoesNotContain("microplastic", note.ToLowerInvariant(), w.id + " (" + w.category + ") is not plastic");
            }
        }

        /// <summary>The same rule as the player sees it: open the Codex and look at plastic, hazardous, metal and glass entries.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator CodexShowsTheMicroplasticsNoteOnlyUnderPlastics()
        {
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(0.5f);
            foreach (string id in new[] { "pet_bottle", "leaking_drum", "wheel_rim", "glass_bottle" }) CodexSystem.Instance.Unlock(id);
            director.OpenCodex();
            yield return TestHelpers.WaitSeconds(0.8f);

            yield return SelectRow("Plastic bottle");
            string bottle = FindLabel("cx-persist-note").text;
            Debug.Log("[MP-TEST] persistence note, plastic bottle: " + bottle);
            StringAssert.Contains("microplastics", bottle, "plastic items keep the microplastics explanation");
            yield return TestHelpers.Shot("codex_fix_plastic_bottle");

            yield return SelectRow("Corroded drum");
            string drum = FindLabel("cx-persist-note").text;
            Debug.Log("[MP-TEST] persistence note, corroded drum: " + drum);
            Assert.AreEqual("An estimate.", drum, "the drum note only says it is an estimate");
            StringAssert.DoesNotContain("microplastic", drum.ToLowerInvariant(), "a steel drum is not a plastic");
            yield return TestHelpers.Shot("codex_fix_corroded_drum");

            foreach (string title in new[] { "Wheel rim", "Glass bottle" })
            {
                yield return SelectRow(title);
                string note = FindLabel("cx-persist-note").text;
                Debug.Log("[MP-TEST] persistence note, " + title + ": " + note);
                StringAssert.DoesNotContain("microplastic", note.ToLowerInvariant(), title + " is not a plastic");
            }
            director.Resume();
        }

        static GameObject ClampOf(LeakSource leak)
        {
            FieldInfo field = typeof(LeakSource).GetField("clamp", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "LeakSource.clamp was renamed: the thumbnail baker reads the same serialized field");
            var clamp = field.GetValue(leak) as GameObject;
            Assert.IsNotNull(clamp, "every leaking drum should have a sealant clamp object");
            return clamp;
        }

        /// <summary>Gameplay contract that the baked pictures must respect: no clamp while the drum leaks, a clamp once it is sealed.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator SealClampStaysHiddenUntilTheLeakIsSealed()
        {
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(0.5f);
            var leaks = LeakSource.All.ToList();
            Assert.Greater(leaks.Count, 0, "the cove should contain leaking drums");
            foreach (LeakSource leak in leaks) Assert.IsFalse(ClampOf(leak).activeSelf, "the clamp must stay hidden while the drum still leaks");

            LeakSource first = leaks[0];
            Assert.IsTrue(first.ApplySealant(100f), "enough sealant should seal the leak");
            yield return null;
            Assert.IsTrue(first.IsSealed);
            Assert.IsTrue(ClampOf(first).activeSelf, "the clamp must appear once the leak is sealed");
            foreach (LeakSource other in leaks.Skip(1)) Assert.IsFalse(ClampOf(other).activeSelf, "drums that still leak must stay unclamped");
            Debug.Log("[MP-TEST] clamp hidden on " + leaks.Count + " leaking drums, shown after sealing one");
        }

#if UNITY_EDITOR
        /// <summary>The Codex pictures are baked in the Editor with no game running, so the baker itself has to hide the clamp.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator BakedDrumPicturesDoNotShowTheSealClamp()
        {
            yield return TestHelpers.LoadScene();
            CodexDatabase db = CodexSystem.Instance.Database;
            Texture2D waste = db.FindWaste("leaking_drum").thumbnail;
            Texture2D topic = db.FindTopic("topic_leak").image;
            Assert.IsNotNull(waste, "leaking_drum thumbnail");
            Assert.IsNotNull(topic, "topic_leak image");
            int inWaste = SealClampPixels(waste), inTopic = SealClampPixels(topic);
            Debug.Log("[MP-TEST] sealant-clamp green pixels: leaking_drum.png=" + inWaste + " topic_leak.png=" + inTopic);
            Assert.Less(inWaste, 25, "the leaking_drum thumbnail shows the sealant clamp (re-render it)");
            Assert.Less(inTopic, 25, "the topic_leak image shows the sealant clamp (re-render it)");
        }

        /// <summary>Counts the bright green of the clamp material; the red drum, its yellow hazard sign and the background never match.</summary>
        static int SealClampPixels(Texture2D asset)
        {
            string file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", UnityEditor.AssetDatabase.GetAssetPath(asset)));
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(file)), "could not decode " + file);
            int n = 0;
            foreach (Color32 c in tex.GetPixels32())
                if (c.a > 200 && c.g > 190 && c.r < 120 && c.b < 150) n++;
            Object.Destroy(tex);
            return n;
        }
#endif
    }
}
