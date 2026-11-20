using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>Renders reference views of the whole experience for visual inspection (written to MP_SHOTS).</summary>
    public sealed class ShowcaseTests
    {
        static string FindFocus()
        {
            var fd = Object.FindAnyObjectByType<FocusDetector>();
            return fd != null && fd.Current != null ? fd.Current.DisplayName + " anchor=" + fd.Current.LabelAnchor : "none";
        }

        /// <summary>Places the diver at <paramref name="from"/> looking at <paramref name="target"/>.</summary>
        static void LookFrom(Vector3 from, Vector3 target)
        {
            Vector3 d = target - from;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            TestHelpers.Place(from, yaw, pitch);
        }

        /// <summary>Places the diver and then aims the actual head transform (not the body) at the target.</summary>
        static IEnumerator AimAt(Vector3 from, Vector3 target)
        {
            TestHelpers.Place(from, 0f, 0f);
            yield return null;
            var diver = ExperienceDirector.Instance.Diver;
            diver.Head.LookAt(target);
            Vector3 e = diver.Head.eulerAngles;
            diver.SetLook(e.y, e.x > 180f ? e.x - 360f : e.x);
            yield return null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator CaptureTour()
        {
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            Assert.AreEqual(GameState.Briefing, director.State);
            yield return TestHelpers.WaitSeconds(2.5f);
            yield return TestHelpers.Shot("01_briefing");

            director.BeginDive();
            yield return TestHelpers.WaitSeconds(2.0f);
            yield return TestHelpers.Shot("02_dive_start");

            var tour = new (string name, Vector3 pos, float yaw, float pitch)[]
            {
                ("03_station", new Vector3(-7f, -7.5f, -13f), 26f, 6f),
                ("03b_signage_front", new Vector3(0f, TestHelpers.Ground(0f, -7f) + 2.3f, -7f), 0f, 3f),
                ("03c_signage_close", new Vector3(0f, TestHelpers.Ground(0f, -3.4f) + 1.3f, -3.4f), 0f, 6f),
                ("04_debris", new Vector3(-27f, TestHelpers.Ground(-27f, 2f) + 4.2f, 2f), -72f, 24f),
                ("05_leak_site", new Vector3(-14f, TestHelpers.Ground(-14f, 34f) + 2.4f, 34f), 0f, 12f),
                ("06_oil_from_below", new Vector3(-18f, -5.5f, 40f), 0f, -48f),
                ("07_surface_up", new Vector3(0f, -5f, -8f), 0f, -85f),
                ("08_net_turtle", new Vector3(26.5f, TestHelpers.Ground(26.5f, -36f) + 1.8f, -35f), 118f, 16f),
                ("09_reef", new Vector3(36f, -4.5f, -9f), 20f, 8f),
                ("10_kelp", new Vector3(50f, -6f, 22f), 38f, 4f),
                ("11_open_water", new Vector3(0f, -9f, -45f), 180f, 0f),
            };
            foreach (var t in tour)
            {
                TestHelpers.Place(t.pos, t.yaw, t.pitch);
                yield return TestHelpers.WaitSeconds(1.4f);
                yield return TestHelpers.Shot(t.name);
            }

            // the trapped turtle from two sides, then lit by the dive torch
            var turtle = Object.FindAnyObjectByType<SeaTurtle>();
            Assert.IsNotNull(turtle);
            Vector3 tp = turtle.transform.position;
            var turtleViews = new (string name, Vector3 offset)[]
            {
                ("08b_turtle_front", new Vector3(-2.2f, 1.0f, 2.8f)),   // the diver's usual approach (from the station)
                ("08c_turtle_top", new Vector3(1.2f, 3.2f, 2.2f)),
            };
            foreach (var v in turtleViews)
            {
                LookFrom(tp + v.offset, tp);
                yield return TestHelpers.WaitSeconds(1.2f);
                yield return TestHelpers.Shot(v.name);
            }
            var torch = Object.FindAnyObjectByType<DiveTorch>();
            if (torch != null)
            {
                if (!torch.IsOn) torch.Toggle();
                LookFrom(tp + turtleViews[0].offset, tp);
                yield return TestHelpers.WaitSeconds(1.0f);
                yield return TestHelpers.Shot("08d_turtle_torch");
                if (torch.IsOn) torch.Toggle();
            }

            // above the surface
            TestHelpers.Place(new Vector3(-18f, 0.2f, 30f), 0f, 4f);
            yield return TestHelpers.WaitSeconds(1.2f);
            yield return TestHelpers.Shot("12_above_water");

            // focus label + highlight on a seabed item near the start
            var item = WasteItem.Active.Where(w => !w.Locked).OrderBy(w => Vector3.Distance(w.transform.position, new Vector3(-2f, -12f, -17f))).First();
            Vector3 ip = item.transform.position;
            Vector3 eye = ip + new Vector3(0.6f, 1.1f, -2.0f);
            eye.y = Mathf.Max(eye.y, TestHelpers.Ground(eye.x, eye.z) + 1.0f); // never put the eye inside a slope
            yield return AimAt(eye, ip);
            var detector = Object.FindAnyObjectByType<FocusDetector>();
            float waited = 0f;
            while (detector.Current == null && waited < 4f) { waited += Time.unscaledDeltaTime; yield return null; }
            yield return TestHelpers.WaitSeconds(0.8f);
            Assert.IsNotNull(detector.Current, "the reticle should find the bottle lying on the seabed");
            TestHelpers.OnShotFrame = () =>
            {
                foreach (var d in Object.FindObjectsByType<UIDocument>())
                {
                    var fl = d.rootVisualElement?.Q("focus-label");
                    if (fl == null) continue;
                    var rs = fl.resolvedStyle;
                    var pl = d.rootVisualElement.panel.visualTree.layout;
                    Debug.Log($"[MP-TEST] focus label in capture frame: classes=[{string.Join(",", fl.GetClasses())}] opacity={rs.opacity} left={rs.left} top={rs.top} " +
                              $"size=({rs.width}x{rs.height}) world={fl.worldBound} panel=({pl.width}x{pl.height}) display={rs.display} focus={FindFocus()}");
                }
            };
            yield return TestHelpers.Shot("13_focus_item");
            TestHelpers.OnShotFrame = null;

            // the Codex before anything has been scanned: it must say how to scan
            director.OpenCodex();
            yield return TestHelpers.WaitSeconds(0.8f);
            yield return TestHelpers.Shot("14a_codex_empty");
            director.Resume();
            yield return TestHelpers.WaitSeconds(0.3f);

            // codex with a couple of entries
            foreach (var w in WasteItem.Active.Take(6)) w.CompleteScan();
            CodexSystem.Instance.Unlock("topic_leak");
            yield return TestHelpers.WaitSeconds(0.5f);
            director.OpenCodex();
            yield return TestHelpers.WaitSeconds(0.8f);
            yield return TestHelpers.Shot("14_codex");
            director.Resume();
            yield return TestHelpers.WaitSeconds(0.3f);
            director.Pause();
            yield return TestHelpers.WaitSeconds(0.6f);
            yield return TestHelpers.Shot("15_pause");
            director.Resume();
        }
    }
}
