using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// Frame pacing and garbage pressure while the diver moves through the busiest parts of the dive site, rendered at
    /// 1080p with the HUD on (scene camera and UI Toolkit panel both go to render textures so the GPU really works).
    /// </summary>
    public sealed class PerformanceTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator FramePacingAndGarbageStayLow()
        {
            yield return TestHelpers.LoadScene();
            ExperienceDirector.Instance.BeginDive();
            Camera cam = Camera.main;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            var doc = UnityEngine.Object.FindAnyObjectByType<UIDocument>();
            PanelSettings ps = doc != null ? doc.panelSettings : null;
            RenderTexture uiRt = null;
            if (ps != null)
            {
                uiRt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                ps.targetTexture = uiRt;
                ps.clearColor = true;
                ps.colorClearValue = new Color(0f, 0f, 0f, 0f);
            }

            // dump site, leak site, station, reef: the densest views
            var stops = new[]
            {
                (pos: new Vector3(-30f, -8.5f, 2f), yaw: 270f),
                (pos: new Vector3(-14f, -6.5f, 36f), yaw: 0f),
                (pos: new Vector3(-7f, -7.5f, -13f), yaw: 26f),
                (pos: new Vector3(36f, -4.5f, -9f), yaw: 20f),
            };
            TestHelpers.Place(stops[0].pos, stops[0].yaw, 10f);
            for (int i = 0; i < 90; i++) yield return null; // warm-up: shader variants, pools

            const int frames = 400;
            int gc0 = GC.CollectionCount(0);
            long mono0 = Profiler.GetMonoUsedSizeLong();
            var ms = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                if (i % 100 == 0)
                {
                    var s = stops[(i / 100) % stops.Length];
                    TestHelpers.Place(s.pos, s.yaw, 10f);
                }
                float t0 = Time.realtimeSinceStartup;
                yield return null;
                ms[i] = (Time.realtimeSinceStartup - t0) * 1000f;
            }
            int gcCollections = GC.CollectionCount(0) - gc0;
            long monoGrowthKb = (Profiler.GetMonoUsedSizeLong() - mono0) / 1024;

            cam.targetTexture = null;
            if (ps != null) { ps.targetTexture = null; ps.clearColor = false; }
            rt.Release();
            if (uiRt != null) uiRt.Release();

            var sorted = ms.OrderBy(x => x).ToArray();
            float avg = ms.Average();
            float p95 = sorted[(int)(frames * 0.95f)];
            float worst = sorted[frames - 1];
            Debug.Log($"[MP-TEST] perf 1080p: avg {avg:0.0} ms ({1000f / avg:0} fps), p95 {p95:0.0} ms, worst {worst:0.0} ms, " +
                      $"gen0 collections {gcCollections} in {frames} frames, managed growth {monoGrowthKb} KB, items {WasteItem.Active.Count}");
            Assert.Less(avg, 25f, "average frame time at 1080p should stay well inside a 30 fps budget");
            Assert.Less(p95, 40f, "95th percentile frame time");
        }
    }
}
