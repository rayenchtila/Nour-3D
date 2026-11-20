using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    public sealed class GameplayTests
    {
        static WasteBin BinFor(WasteItem item) => WasteBin.All.First(b => b.Category == item.Type.category);

        /// <summary>
        /// Regression guard: an empty Informations screen ("0 / 32", every row "Not done yet") must not look broken. Its right-hand
        /// pane shows an entry's information in big white text, not a lock message.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator EmptyInformationsShowsTheEntryText()
        {
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.AreEqual(0, CodexSystem.Instance.UnlockedCount, "nothing should be discovered at the start");
            director.OpenCodex();
            yield return TestHelpers.WaitSeconds(0.6f);
            string lead = null;
            foreach (var d in Object.FindObjectsByType<UIDocument>())
            {
                var l = d.rootVisualElement?.Q<Label>("cx-locked-lead");
                if (l != null) lead = l.text;
            }
            Assert.IsNotNull(lead, "the information label should exist");
            Assert.IsFalse(string.IsNullOrWhiteSpace(lead), "the empty screen shows an entry's information");
            Assert.IsTrue(CodexSystem.Instance.Entries.Any(e => e.summary == lead), "the text is the description of one of the entries: " + lead);
            Debug.Log("[MP-TEST] informations pane: " + lead);
            director.Resume();
        }

        static IEnumerator WaitMission(int number)
        {
            yield return TestHelpers.WaitUntil(() => MissionManager.Instance.Current != null && MissionManager.Instance.Current.number >= number, 40f, "chapter " + number);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator SceneIsComplete()
        {
            yield return TestHelpers.LoadScene();
            Assert.GreaterOrEqual(WasteItem.Active.Count, 55, "expected plenty of debris");
            Assert.AreEqual(5, WasteBin.All.Count, "five sorting bins");
            Assert.AreEqual(3, LeakSource.All.Count, "three leaking drums");
            Assert.IsNotNull(OilSpill.Instance);
            Assert.IsNotNull(PollutionField.Instance);
            Assert.GreaterOrEqual(EcosystemMember.All.Count, 100, "reef life");
            Assert.IsTrue(GuidanceMarker.Registry.ContainsKey("station"));
            foreach (var w in WasteItem.Active) Assert.IsNotNull(w.Type, "item without type: " + w.name);
            foreach (BinCategory c in System.Enum.GetValues(typeof(BinCategory)))
                Assert.IsTrue(WasteBin.All.Any(b => b.Category == c), "missing bin " + c);
            Assert.Greater(ExperienceDirector.Instance.Diver.Head.GetComponentInChildren<Camera>().farClipPlane, 100f);
            Assert.GreaterOrEqual(CodexSystem.Instance.TotalCount, 28);
            // health starts low so there is something to recover
            Assert.Less(EcosystemManager.Instance.InitialOceanHealth, 55f);
            Debug.Log($"[MP-TEST] items={WasteItem.Active.Count} members={EcosystemMember.All.Count} initialHealth={EcosystemManager.Instance.InitialOceanHealth:0.0}");
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator FullPlaythroughCompletesAllChapters()
        {
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(1.0f);
            Assert.AreEqual(GameState.Diving, director.State);
            Assert.AreEqual(1, MissionManager.Instance.Current.number);
            float startHealth = EcosystemManager.Instance.OceanHealth;

            // ---- chapter 1: scan 3, sort 2
            var all = WasteItem.Active.Where(w => !w.Locked).ToList();
            foreach (var w in all.Take(3)) w.CompleteScan();
            int sorted = 0;
            foreach (var w in all.Where(x => x.Type.category == BinCategory.Plastic).Take(2)) { Assert.IsTrue(BinFor(w).Deposit(w)); sorted++; }
            yield return WaitMission(2);
            Assert.AreEqual(3, ScoreSystem.Instance.Stats.wasteScans);

            // wrong bin is rejected and penalised
            var glass = WasteItem.Active.First(w => w.Type.category == BinCategory.Glass);
            int before = ScoreSystem.Instance.Score;
            Assert.IsFalse(WasteBin.All.First(b => b.Category == BinCategory.Metal).Deposit(glass), "glass must not be accepted by the metal bin");
            Assert.AreEqual(1, ScoreSystem.Instance.Stats.sortedWrong);
            Assert.Less(ScoreSystem.Instance.Score, before);
            yield return TestHelpers.WaitSeconds(2f);   // rejection cooldown

            // ---- chapter 2: sort until 24 correct
            foreach (var w in WasteItem.Active.Where(x => !x.Locked && x.CanBeSorted).ToList())
            {
                if (ScoreSystem.Instance.Stats.sortedCorrect >= 24) break;
                BinFor(w).Deposit(w);
            }
            yield return WaitMission(3);

            // ---- chapter 3: seal the leaks (drums unlock afterwards)
            var drum = LeakSource.All[0].GetComponent<WasteItem>();
            Assert.IsTrue(drum.Locked, "leaking drum must be locked until sealed");
            foreach (var l in LeakSource.All.ToList()) l.Seal();
            Assert.IsFalse(drum.Locked);
            yield return WaitMission(4);
            Assert.AreEqual(3, ScoreSystem.Instance.Stats.leaksSealed);

            // ---- chapter 4: skim the oil
            var spill = OilSpill.Instance;
            int guard = 0;
            while (spill.Removed01 < 0.9f && guard++ < 400)
            {
                for (int k = 0; k < 6; k++)
                {
                    Vector3 p = spill.Center + new Vector3(Random.Range(-14f, 14f), 0f, Random.Range(-14f, 14f));
                    spill.Skim(p, 1.2f);
                }
                yield return TestHelpers.WaitSeconds(0.25f);
            }
            Assert.GreaterOrEqual(spill.Removed01, 0.85f, "oil should be removable");
            yield return WaitMission(5);

            // ---- chapter 5: cut the net
            var net = Object.FindAnyObjectByType<GhostNet>();
            var strands = Object.FindObjectsByType<NetStrand>();
            Assert.AreEqual(3, strands.Length);
            foreach (var s in strands) Assert.IsTrue(s.ApplyCutter(10f));
            Assert.IsTrue(net.IsReleased);
            var turtle = Object.FindAnyObjectByType<SeaTurtle>();
            Assert.IsTrue(turtle.IsFree);
            yield return WaitMission(6);

            // ---- chapter 6: clean the rest and let the reef recover (time lapse)
            Time.timeScale = 5f;
            foreach (var w in WasteItem.Active.Where(x => !x.Locked && x.CanBeSorted).ToList()) BinFor(w).Deposit(w);
            yield return TestHelpers.WaitUntil(() => director.FinishReady, 120f, "mission 6 (ocean health target)");
            Time.timeScale = 1f;
            float endHealth = EcosystemManager.Instance.OceanHealth;
            Debug.Log($"[MP-TEST] ocean health {startHealth:0.0} -> {endHealth:0.0}, score {ScoreSystem.Instance.Score}");
            Assert.Greater(endHealth, startHealth + 15f, "reef should visibly recover");
            Assert.GreaterOrEqual(endHealth, 70f);

            // the bottom line is empty during the dive, but once the site is recovered it must still say how to finish
            yield return TestHelpers.WaitSeconds(0.4f);
            Label finishHint = null;
            foreach (var d in Object.FindObjectsByType<UIDocument>())
            {
                var l = d.rootVisualElement?.Q<Label>("hint");
                if (l != null) finishHint = l;
            }
            Assert.IsNotNull(finishHint, "the bottom line exists");
            StringAssert.Contains("finish the dive", finishHint.text, "the site-recovered message still says how to finish the dive");

            // ---- knowledge check and results
            director.BeginQuiz();
            yield return TestHelpers.WaitSeconds(0.8f);
            Assert.AreEqual(GameState.Quiz, director.State);
            var quiz = QuizSystem.Instance;
            yield return TestHelpers.Shot("20_quiz");
            while (!quiz.IsFinished)
            {
                Assert.IsTrue(quiz.Answer(quiz.Current.correctIndex));
                quiz.Next();
            }
            director.ShowResults();
            yield return TestHelpers.WaitSeconds(1.2f);
            Assert.AreEqual(GameState.Results, director.State);
            Assert.AreEqual(quiz.Count, ScoreSystem.Instance.Stats.quizCorrect);
            yield return TestHelpers.Shot("21_results");
            Assert.Greater(ScoreSystem.Instance.Score, 2000);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator BuoyantLitterFloatsSinksAndRests()
        {
            yield return TestHelpers.LoadScene();
            // a surface bottle stays at the surface, a seabed tyre stays on the bed
            var bottle = WasteItem.Active.First(w => w.Type.id == "pet_bottle" && w.transform.position.y > -0.5f);
            var tyre = WasteItem.Active.First(w => w.Type.id == "tyre");
            yield return TestHelpers.WaitGameSeconds(4f);
            Assert.Greater(bottle.transform.position.y, -0.6f, "floating bottle should stay at the surface");
            float ground = TestHelpers.Ground(tyre.transform.position.x, tyre.transform.position.z);
            Assert.Less(tyre.transform.position.y - ground, 1.2f, "tyre should rest on the seabed");
            // a flooded bottle sinks
            bottle.Buoyancy.SetState(1f, 1f);
            yield return TestHelpers.WaitGameSeconds(6f);
            Assert.Less(bottle.transform.position.y, -1.5f, "waterlogged bottle should sink");
        }

        /// <summary>Regression guard: the station sign and bin labels were drawn mirrored (texture U ran right-to-left from the front).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator StationSignageReadsLeftToRightFromTheFront()
        {
            yield return TestHelpers.LoadScene();
            int checkedPanels = 0;
            foreach (var mf in Object.FindObjectsByType<MeshFilter>())
            {
                Mesh mesh = mf.sharedMesh;
                if (mesh == null) continue;
                string n = mesh.name.ToLowerInvariant();
                if (!n.EndsWith("sign") && !n.EndsWith("bin_label")) continue;
                Vector2[] uv = mesh.uv;
                Vector3[] verts = mesh.vertices;
                int lo = 0, hi = 0;
                for (int i = 1; i < uv.Length; i++)
                {
                    if (uv[i].x < uv[lo].x) lo = i;
                    if (uv[i].x > uv[hi].x) hi = i;
                }
                Vector3 a = mf.transform.TransformPoint(verts[lo]);
                Vector3 b = mf.transform.TransformPoint(verts[hi]);
                Vector3 normal = mf.transform.TransformDirection(mesh.normals[0]);
                // A viewer in front looks along -normal; in Unity's left-handed space their right is Cross(up, forward).
                Vector3 viewerRight = Vector3.Cross(Vector3.up, -normal);
                Assert.Greater(Vector3.Dot(b - a, viewerRight), 0f, $"{mf.name} ({mesh.name}) is mirrored when seen from the front");
                checkedPanels++;
            }
            Assert.GreaterOrEqual(checkedPanels, 6, "the station sign and five bin labels should have been checked");
        }

        /// <summary>Regression guard: the prewarm used to upload the field texture after every one of 240 steps in a single frame.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator StartupDoesNotFloodGpuUploads()
        {
            yield return TestHelpers.LoadScene();
            Assert.LessOrEqual(PollutionField.Instance.TextureUploads, 10, "the pollution field texture must not be uploaded per prewarm step");
        }

        /// <summary>Regression guard: a wide assist sphere used to treat the seabed next to a small item as an occluder.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator SmallLitterOnTheSeabedIsTargetableWithSloppyAim()
        {
            yield return TestHelpers.LoadScene();
            ExperienceDirector.Instance.BeginDive();
            var detector = Object.FindAnyObjectByType<FocusDetector>();
            var diver = ExperienceDirector.Instance.Diver;
            yield return TestHelpers.WaitSeconds(0.5f);
            string[] small = { "pet_bottle", "alu_can", "plastic_cup", "glass_bottle", "rusty_can", "plastic_bag", "cigarette_butts", "six_pack_ring" };
            var items = WasteItem.Active.Where(w => !w.Locked && w.transform.position.y < -3f && small.Contains(w.Type.id)).Take(40).ToList();
            Assert.GreaterOrEqual(items.Count, 6, "expected small litter on the seabed");
            int found = 0;
            foreach (var item in items)
            {
                Vector3 ip = item.transform.position;
                bool targeted = false;
                // Items rest wherever the physics settled them, a few centimetres either way from run to run, and a rock or coral
                // can hide one from a single side. A diver whose view is blocked swims around it, so try three bearings, 120 degrees
                // apart (the first one is the plain approach); the item only counts as missed if none of them works.
                for (int bearing = 0; bearing < 3 && !targeted; bearing++)
                {
                    Quaternion around = Quaternion.Euler(0f, bearing * 120f, 0f);
                    Vector3 cp = ip + around * new Vector3(0.4f, 1.3f, -2.2f);
                    cp.y = Mathf.Max(cp.y, TestHelpers.Ground(cp.x, cp.z) + 1.0f); // never put the eye inside a slope
                    TestHelpers.Place(cp, 0f, 0f);
                    yield return null;
                    // a player is never pixel-exact: aim about 15 cm off the item
                    diver.Head.LookAt(ip + around * new Vector3(0.12f, 0.08f, 0f));
                    Vector3 e = diver.Head.eulerAngles;
                    diver.SetLook(e.y, e.x > 180f ? e.x - 360f : e.x);
                    yield return TestHelpers.WaitSeconds(0.35f);
                    if (detector.Current is WasteItem w && Vector3.Distance(w.transform.position, ip) < 0.8f) { targeted = true; break; }
                    Vector3 eyePos = diver.Head.position;
                    Vector3 now = item.transform.position;
                    string blocker = "none";
                    if (Physics.Linecast(eyePos, now, out RaycastHit hit, ~(1 << 2), QueryTriggerInteraction.Ignore))
                        blocker = $"{hit.collider.name} ({hit.collider.GetType().Name}) at {hit.distance:0.00} of {Vector3.Distance(eyePos, now):0.00} m";
                    Debug.Log($"[MP-TEST] not targeted from bearing {bearing * 120}: {item.Type.id} now at {now} (was {ip}) eye {eyePos}; line to item blocked by: {blocker}; focus: {(detector.Current != null ? detector.Current.DisplayName : "none")}");
                }
                if (targeted) found++;
            }
            Debug.Log($"[MP-TEST] targeted {found}/{items.Count} small seabed items with sloppy aim");
            Assert.GreaterOrEqual(found, Mathf.CeilToInt(items.Count * 0.95f), "small litter on the bed must be easy to target");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator HealthBaselineHoldsUntilThePlayerActs()
        {
            yield return TestHelpers.LoadScene();
            var em = EcosystemManager.Instance;
            var pf = PollutionField.Instance;
            ExperienceDirector.Instance.BeginDive();
            void Log(string tag) => Debug.Log($"[MP-TEST] {tag}: health {em.OceanHealth:0.0} (initial {em.InitialOceanHealth:0.0}) coral {em.CoralHealth01:0.00} fish {em.FishHealth01:0.00} " +
                $"veg {em.VegetationHealth01:0.00} water {em.WaterQuality01:0.00} ambient {em.AmbientStress:0.00} debris {em.DebrisRemaining01:0.00} ({WasteItem.Active.Count}/{WasteItem.InitialCount}) " +
                $"oil {pf.OilRemaining01:0.00} total {pf.TotalOil:0.0}/{pf.InitialOil:0.0} atCenter {pf.SampleOil(OilSpill.Instance.Center):0.00} meanTox {pf.MeanToxin:0.0000}");
            yield return TestHelpers.WaitSeconds(1f);
            float h0 = em.OceanHealth;
            Log("t=1");
            for (int i = 1; i <= 4; i++)
            {
                yield return TestHelpers.WaitGameSeconds(10f);
                Log("t=" + (1 + i * 10));
            }
            Assert.Less(em.InitialOceanHealth, 55f, "the cove should start visibly unhealthy");
            Assert.AreEqual(h0, em.OceanHealth, 5f, "ocean health should hold steady until the player acts");
            Assert.Greater(pf.OilRemaining01, 0.8f, "the slick should not vanish on its own");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator PollutionSpreadsAndRecovers()
        {
            yield return TestHelpers.LoadScene();
            var pf = PollutionField.Instance;
            yield return TestHelpers.WaitGameSeconds(20f);
            Vector3 leak = LeakSource.All[0].transform.position;
            float near = pf.SampleToxin(leak + Vector3.up);
            Debug.Log($"[MP-TEST] toxin at leak after 20s: {near:0.000}, mean {pf.MeanToxin:0.0000}");
            Assert.Greater(near, 0.05f, "leak should pollute the water");
            Assert.Greater(pf.TotalOil, 10f, "oil slick exists");
            float oilBefore = pf.TotalOil;
            foreach (var l in LeakSource.All.ToList()) l.Seal();
            yield return TestHelpers.WaitGameSeconds(1f);
            Time.timeScale = 6f;
            yield return TestHelpers.WaitGameSeconds(60f);
            Time.timeScale = 1f;
            float after = pf.SampleToxin(leak + Vector3.up);
            Debug.Log($"[MP-TEST] toxin at leak after sealing + 60s: {after:0.000}");
            Assert.Less(after, near, "toxins should decay once the source is sealed");
        }
    }
}
