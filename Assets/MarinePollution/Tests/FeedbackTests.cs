using System.Collections;
using System.Linq;
using NUnit.Framework;
using OceanDiscovery.Pollution.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// What the player is told while playing: arrows to every piece of debris, the card over a bin that took (or refused)
    /// an item, and the "step complete" banner. Screenshots of each state go to MP_SHOTS.
    /// </summary>
    public sealed class FeedbackTests
    {
        static VisualElement HudRoot()
        {
            foreach (var d in Object.FindObjectsByType<UIDocument>())
            {
                var root = d.rootVisualElement;
                if (root != null && root.Q("hud") != null) return root;
            }
            return null;
        }

        static WasteBin BinOf(BinCategory c) => WasteBin.All.First(b => b.Category == c);
        static WasteBin BinFor(WasteItem item) => BinOf(item.Type.category);

        /// <summary>Emission colour of a bin's walls as rendered (the bin owns its material instance).</summary>
        static Color WallEmission(WasteBin bin) => bin.transform.Find("Walls").GetComponent<Renderer>().material.GetColor("_EmissionColor");

        /// <summary>Stands in front of the sorting station, looking at the row of bins.</summary>
        static void FaceStation()
        {
            TestHelpers.Place(new Vector3(0f, TestHelpers.Ground(0f, -6f) + 1.9f, -6f), 0f, 5f);
        }

        /// <summary>Puts <paramref name="item"/> in the diver's hands (the hold only works within a couple of metres).</summary>
        static void PutInHands(WasteItem item)
        {
            var diver = ExperienceDirector.Instance.Diver;
            Vector3 hold = diver.Head.position + diver.Head.forward * 1.3f;
            item.transform.position = hold;
            item.Body.position = hold;
            item.Body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            Assert.IsTrue(Object.FindAnyObjectByType<HeldItemController>().TryGrab(item), "the diver should be able to take " + item.name);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator EveryDebrisItemGetsAnArrow()
        {
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(1.0f);
            var root = HudRoot();
            var layer = root.Q<MarkerLayer>("markers");
            Assert.IsNotNull(layer, "the HUD must contain the marker layer");
            var cam = director.Diver.ViewCamera;

            // a stretch of seabed with plenty of litter, seen from a few metres up
            TestHelpers.Place(new Vector3(-27f, TestHelpers.Ground(-27f, 2f) + 4.2f, 2f), -72f, 24f);
            yield return TestHelpers.WaitSeconds(0.8f);

            Vector2 size = root.layout.size;
            var focused = Object.FindAnyObjectByType<FocusDetector>().Current;
            var inView = WasteItem.Active
                .Where(w => w.Type != null && w.IsAvailable && !w.IsHeld && !ReferenceEquals(w, focused))
                .Select(w => (item: w, vp: cam.WorldToViewportPoint(w.LabelAnchor + Vector3.up * 0.08f)))
                .Where(t => t.vp.z > 0.1f && t.vp.x > 0.06f && t.vp.x < 0.94f && t.vp.y > 0.1f && t.vp.y < 0.9f)
                .ToList();
            Debug.Log($"[MP-TEST] markers: {layer.OnScreenCount} in view, {layer.EdgeCount} at the edge; {inView.Count} items clearly inside the view of {WasteItem.Active.Count}");
            Assert.GreaterOrEqual(inView.Count, 4, "the chosen view should contain several pieces of debris");
            Assert.GreaterOrEqual(layer.OnScreenCount, inView.Count, "every piece of debris in view needs its own arrow");
            // the turtle's yellow arrow is not debris: it is always on and not part of the debris cap
            int debrisEdgeArrows = layer.Markers.Count(m => m.offscreen && m.color != HudController.TurtleColor);
            Assert.Greater(debrisEdgeArrows, 0, "debris outside the view should be pointed at from the edge");
            Assert.LessOrEqual(debrisEdgeArrows, 8, "edge arrows are capped so the view stays readable");

            // each of those arrows sits on top of its item (the tip touches the item's label anchor)
            int matched = 0;
            foreach (var t in inView)
            {
                Vector2 expected = new Vector2(t.vp.x * size.x, (1f - t.vp.y) * size.y);
                if (layer.Markers.Any(m => !m.offscreen && Vector2.Distance(m.position, expected) < 8f)) matched++;
            }
            Assert.AreEqual(inView.Count, matched, "every in-view item should have an arrow touching it");
            Assert.IsTrue(layer.Markers.Any(m => !m.offscreen && !string.IsNullOrEmpty(m.text) && m.text.EndsWith(" m")), "the nearest arrows carry their distance");
            yield return TestHelpers.Shot("30_markers");

            // the pause menu switch turns the arrows off and back on
            try
            {
                UserPrefs.ShowMarkers = false;
                yield return TestHelpers.WaitSeconds(0.3f);
                Assert.AreEqual(0, layer.Count, "no arrows when the player turned them off");
            }
            finally
            {
                UserPrefs.ShowMarkers = true;
            }
            yield return TestHelpers.WaitSeconds(0.3f);
            Assert.Greater(layer.Count, 0, "arrows return when switched on again");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator CarryingAScannedItemHighlightsItsBin()
        {
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(1.0f);
            var layer = HudRoot().Q<MarkerLayer>("markers");
            var held = Object.FindAnyObjectByType<HeldItemController>();
            FaceStation();
            yield return TestHelpers.WaitSeconds(0.4f);
            Assert.IsFalse(layer.Markers.Any(m => !string.IsNullOrEmpty(m.text) && m.text == "PLASTIC"), "no bin arrow while nothing is carried");

            // identified plastic: the plastic bin is picked out, with its name
            var plastic = WasteItem.Active.First(w => !w.Locked && w.Type.category == BinCategory.Plastic);
            plastic.CompleteScan();
            PutInHands(plastic);
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.AreSame(plastic, held.Held);
            var binMarker = layer.Markers.Where(m => !m.offscreen && m.text == "PLASTIC").ToList();
            Assert.AreEqual(1, binMarker.Count, "exactly one arrow, over the plastic bin");
            Vector2 size = HudRoot().layout.size;
            Vector3 vp = director.Diver.ViewCamera.WorldToViewportPoint(BinOf(BinCategory.Plastic).MouthPosition + Vector3.up * 0.6f);
            Vector2 expected = new Vector2(vp.x * size.x, (1f - vp.y) * size.y);
            Assert.Less(Vector2.Distance(binMarker[0].position, expected), 12f, "the arrow hangs over the plastic bin (allowing for its bob)");
            yield return TestHelpers.Shot("31_carry_bin_arrow");
            held.Release();
            yield return TestHelpers.WaitSeconds(0.6f);

            // unidentified debris: the arrow would give away what scanning is for, so none is shown
            var mystery = WasteItem.Active.First(w => !w.Locked && !w.Scanned && w.Type.category == BinCategory.Metal && !CodexSystem.Instance.IsUnlocked(w.Type.id));
            PutInHands(mystery);
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.AreSame(mystery, held.Held);
            Assert.IsFalse(layer.Markers.Any(m => m.text == "METAL" || m.text == "PLASTIC"), "no bin arrow for an unidentified item");
            held.Release();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator BinTellsThePlayerWhenTheyAreWrongAndWhenTheyAreRight()
        {
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(1.0f);
            var root = HudRoot();
            var feedback = root.Q("bin-feedback");
            Assert.IsNotNull(feedback);
            FaceStation();
            yield return TestHelpers.WaitSeconds(0.5f);

            var plastic = WasteItem.Active.First(w => !w.Locked && w.Type.category == BinCategory.Plastic);
            var metalBin = BinOf(BinCategory.Metal);
            var plasticBin = BinOf(BinCategory.Plastic);
            Assert.AreEqual(0, feedback.childCount, "no result cards before anything was sorted");
            // The first capture of a run compiles shader variants (seconds of real time with a clamped game clock), which would let
            // the result card expire before the picture is taken: take the idle picture first, it is also the "before" reference.
            yield return TestHelpers.Shot("32a_station_idle");

            // ---- wrong bin
            Assert.IsFalse(metalBin.Deposit(plastic));
            yield return TestHelpers.WaitSeconds(0.4f);
            Assert.AreEqual(1, feedback.childCount);
            VisualElement bad = feedback[0];
            Assert.IsTrue(bad.ClassListContains("hud-binfb--error"), "a wrong sort shows the error card");
            Assert.IsTrue(bad.ClassListContains("is-in"), "the card fades in");
            Assert.AreEqual("WRONG BIN", bad.Q<Label>(className: "hud-binfb__title").text);
            StringAssert.Contains("Metal", bad.Q<Label>(className: "hud-binfb__detail").text, "says which bin was wrong");
            StringAssert.Contains("Plastic", bad.Q<Label>(className: "hud-binfb__hint").text, "says which bin is right");
            Assert.AreEqual(StatusGlyph.GlyphKind.Error, bad.Q<StatusGlyph>().Kind);
            Assert.IsTrue(metalBin.LastFlashWasRejection);
            Assert.Greater(metalBin.FlashStrength, 0.5f, "the bin lights up red");
            Assert.IsTrue(metalBin.transform.Find("Walls").GetComponent<Renderer>().material.IsKeywordEnabled("_EMISSION"),
                "the baked bin material was saved without _EMISSION; the bin must switch it on or the glow never renders");
            Color wrongGlow = WallEmission(metalBin);
            Assert.Greater(wrongGlow.r, 0.45f, "the metal bin's walls glow red: " + wrongGlow);
            Assert.Greater(wrongGlow.r, wrongGlow.g * 1.8f, "the glow is red, not white: " + wrongGlow);
            Assert.Less(WallEmission(plasticBin).r, 0.5f, "the other bins do not light up");

            // the card hangs over the bin that refused the item
            Vector2 size = root.layout.size;
            Vector3 vp = director.Diver.ViewCamera.WorldToViewportPoint(metalBin.LabelAnchor);
            Assert.Greater(vp.z, 0f, "the bin is in front of the diver");
            Assert.AreEqual(vp.x * size.x, bad.resolvedStyle.left, 8f, "the card is centred over the wrong bin");
            yield return TestHelpers.Shot("32_bin_wrong");

            // ---- right bin (the refused item is flung out and cannot be re-sorted for a moment)
            yield return TestHelpers.WaitSeconds(2.0f);
            Assert.IsTrue(plasticBin.Deposit(plastic));
            yield return TestHelpers.WaitSeconds(0.4f);
            Assert.AreEqual(1, feedback.childCount, "only the newest result is shown, so two cards never overlap");
            var good = feedback.Children().Where(c => c.ClassListContains("hud-binfb--ok")).ToList();
            Assert.AreEqual(1, good.Count, "a correct sort shows the success card");
            Assert.AreEqual("CORRECT BIN", good[0].Q<Label>(className: "hud-binfb__title").text);
            StringAssert.Contains("Plastic", good[0].Q<Label>(className: "hud-binfb__detail").text);
            Assert.AreEqual(StatusGlyph.GlyphKind.Success, good[0].Q<StatusGlyph>().Kind);
            Assert.IsFalse(plasticBin.LastFlashWasRejection);
            Assert.Greater(plasticBin.FlashStrength, 0.5f, "the bin lights up green");
            Color rightGlow = WallEmission(plasticBin);
            Assert.Greater(rightGlow.g, 0.45f, "the plastic bin's walls glow green: " + rightGlow);
            Assert.Greater(rightGlow.g, rightGlow.r * 1.5f, "the glow is green: " + rightGlow);
            Vector3 vp2 = director.Diver.ViewCamera.WorldToViewportPoint(plasticBin.LabelAnchor);
            Assert.AreEqual(vp2.x * size.x, good[0].resolvedStyle.left, 8f, "the card is centred over the right bin");
            yield return TestHelpers.Shot("33_bin_right");

            // ---- the cards and the glow clear on their own
            yield return TestHelpers.WaitSeconds(4.8f);
            Assert.AreEqual(0, feedback.childCount, "the cards remove themselves");
            Assert.Less(metalBin.FlashStrength, 0.05f);
            Assert.Less(plasticBin.FlashStrength, 0.05f);
            Assert.Less(WallEmission(metalBin).r, 0.4f, "the glow fades back to the bin's own colour");
            Assert.Less(WallEmission(plasticBin).g, 0.5f, "the glow fades back to the bin's own colour");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator FinishingAStepShowsTheStepBanner()
        {
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(1.0f);
            var root = HudRoot();
            var step = root.Q("step");
            var kicker = root.Q<Label>("step-kicker");
            var title = root.Q<Label>("step-title");
            var sub = root.Q<Label>("step-sub");
            Assert.IsFalse(step.ClassListContains("is-in"), "nothing to celebrate at the start");
            Assert.AreEqual(1, MissionManager.Instance.Current.number);

            // chapter 1, step 1: scan three pieces of debris
            foreach (var w in WasteItem.Active.Where(x => !x.Locked).Take(3)) w.CompleteScan();
            yield return TestHelpers.WaitUntil(() => step.ClassListContains("is-in"), 5f, "the step banner after the scan objective");
            Assert.AreEqual("STEP COMPLETE", kicker.text);
            Assert.AreEqual("Scan unidentified debris", title.text);
            StringAssert.Contains("Sort debris", sub.text, "points at the next step");
            Assert.AreEqual(StatusGlyph.GlyphKind.Success, root.Q<StatusGlyph>("step-glyph").Kind);
            yield return TestHelpers.WaitSeconds(0.5f);
            yield return TestHelpers.Shot("34_step_complete");

            // the banner leaves by itself
            yield return TestHelpers.WaitUntil(() => !step.ClassListContains("is-in"), 8f, "the step banner to leave");

            // chapter 1, step 2 is the last one, so the whole chapter is announced
            foreach (var w in WasteItem.Active.Where(x => !x.Locked && x.Type.category == BinCategory.Plastic).Take(2)) Assert.IsTrue(BinFor(w).Deposit(w));
            yield return TestHelpers.WaitUntil(() => step.ClassListContains("is-in") && kicker.text.Contains("COMPLETE"), 5f, "the chapter banner");
            Assert.AreEqual("CHAPTER 1 COMPLETE", kicker.text);
            Assert.AreEqual(MissionManager.Instance.Missions[0].def.title, title.text);
            StringAssert.Contains(MissionManager.Instance.Missions[0].def.lesson, sub.text, "the banner teaches the chapter's lesson");
            yield return TestHelpers.WaitSeconds(0.5f);
            yield return TestHelpers.Shot("35_chapter_complete");
        }
    }
}
