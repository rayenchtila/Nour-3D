using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>Nothing waits for a chapter: every tool is in hand from the start and the chapters count in any order.</summary>
    public sealed class FreeOrderTests
    {
        static WasteBin BinFor(WasteItem item) => WasteBin.All.First(b => b.Category == item.Type.category);

        static VisualElement HudRoot()
        {
            foreach (var d in Object.FindObjectsByType<UIDocument>())
                if (d.rootVisualElement?.Q("mission-title") != null) return d.rootVisualElement;
            return null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryToolIsInHandAndChaptersCountInAnyOrder()
        {
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(1.0f);

            // ---- every tool works from the first second
            var belt = director.Toolbelt;
            foreach (ToolId id in System.Enum.GetValues(typeof(ToolId)))
            {
                Assert.IsTrue(belt.IsUnlocked(id), id + " is available from the start");
                belt.Select(id);
                Assert.AreEqual(id, belt.Active.Id, id + " can be taken in hand at once");
            }
            belt.Select(ToolId.Grabber);

            var missions = MissionManager.Instance;
            var root = HudRoot();
            Assert.IsNotNull(root, "the HUD exists");
            Assert.AreEqual(1, missions.Current.number);

            // ---- chapter 3 first: seal the leaks while chapter 1 is on the card
            int before = ScoreSystem.Instance.Score;
            foreach (var l in LeakSource.All.ToList()) l.Seal();
            yield return TestHelpers.WaitUntil(() => missions.Missions[2].completed, 5f, "chapter 3 finished while chapter 1 is on the card");
            Assert.AreEqual(1, missions.Current.number, "the card stays on the first chapter that is not done");
            Assert.IsFalse(missions.Missions[0].completed);
            Assert.GreaterOrEqual(ScoreSystem.Instance.Score - before, missions.Missions[2].def.completionBonus, "the chapter bonus is paid at once");
            yield return TestHelpers.WaitSeconds(0.4f);
            Assert.AreEqual(missions.Missions[0].def.title, root.Q<Label>("mission-title").text, "the card still shows chapter 1");
            var values = root.Query<Label>(className: "obj__value").ToList();
            Assert.AreEqual(missions.Missions[0].objectives.Length, values.Count);
            for (int i = 0; i < values.Count; i++)
                Assert.AreEqual(missions.Missions[0].objectives[i].ProgressLabel, values[i].text, "the card's numbers belong to chapter 1, not to the chapter that just finished");

            // ---- chapter 5 next: cut the net and free the turtle
            foreach (var s in Object.FindObjectsByType<NetStrand>()) Assert.IsTrue(s.ApplyCutter(10f));
            yield return TestHelpers.WaitUntil(() => missions.Missions[4].completed, 5f, "chapter 5 finished out of order");
            Assert.AreEqual(1, missions.Current.number);

            // ---- chapter 1: the card moves on to chapter 2 (3 and 5 are already done)
            var all = WasteItem.Active.Where(w => !w.Locked).ToList();
            foreach (var w in all.Take(3)) w.CompleteScan();
            foreach (var w in all.Where(x => x.Type.category == BinCategory.Plastic).Take(2)) Assert.IsTrue(BinFor(w).Deposit(w));
            yield return TestHelpers.WaitUntil(() => missions.Missions[0].completed, 5f, "chapter 1");
            yield return TestHelpers.WaitUntil(() => missions.Current.number == 2, 15f, "the card moves to chapter 2");

            // ---- chapter 2 done: the card skips the finished chapter 3 and shows chapter 4
            foreach (var w in WasteItem.Active.Where(x => !x.Locked && x.CanBeSorted).ToList())
            {
                if (ScoreSystem.Instance.Stats.sortedCorrect >= 24) break;
                BinFor(w).Deposit(w);
            }
            yield return TestHelpers.WaitUntil(() => missions.Missions[1].completed, 5f, "chapter 2");
            yield return TestHelpers.WaitUntil(() => missions.Current.number == 4, 15f, "the card skips chapter 3 and shows chapter 4");

            // ---- chapter 4 done: only chapter 6 is left
            var spill = OilSpill.Instance;
            int guard = 0;
            while (spill.Removed01 < 0.9f && guard++ < 400)
            {
                for (int k = 0; k < 6; k++)
                    spill.Skim(spill.Center + new Vector3(Random.Range(-14f, 14f), 0f, Random.Range(-14f, 14f)), 1.2f);
                yield return TestHelpers.WaitSeconds(0.25f);
            }
            yield return TestHelpers.WaitUntil(() => missions.Missions[3].completed, 5f, "chapter 4");
            yield return TestHelpers.WaitUntil(() => missions.Current.number == 6, 15f, "the card skips chapter 5 and shows chapter 6");
            Assert.IsFalse(director.FinishReady, "the dive is not over until the last chapter is done");
        }
    }
}
