using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// The diver's hands at work: scanning, grabbing, carrying and sorting debris, sealing leaks, cutting nets and skimming oil.
    /// The tools are used through real mouse input; the Animator's action layer, the props in hand and the carried item are checked,
    /// and every action leaves a screenshot.
    /// </summary>
    public sealed class ThirdPersonActionTests : InputTestFixture
    {
        static readonly Vector3 Up = Vector3.up;

        static IEnumerator Start()
        {
            TestHelpers.ThirdPersonViewForNextLoad = true;
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();                 // straight into the water: these tests are about the hands, not the boat
            yield return TestHelpers.WaitSeconds(0.8f);
        }

        static bool PropShown(string name)
        {
            var t = Object.FindAnyObjectByType<DiverAvatar>().GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
            Assert.IsNotNull(t, name + " should exist on the diver");
            return t.gameObject.activeSelf;
        }

        /// <summary>Puts the diver in front of a target and turns the camera so its centre ray is on it.</summary>
        static IEnumerator FaceTarget(DiverController diver, Vector3 target, Vector3 offset)
        {
            Vector3 p = target + offset;
            float ground = TestHelpers.Ground(p.x, p.z) + 1.0f;
            p.y = Mathf.Max(p.y, ground);
            TestHelpers.Place(p, 0f, 0f);
            diver.Body.linearVelocity = Vector3.zero;
            yield return TestHelpers.WaitSeconds(0.3f);
            yield return ThirdPersonTests.AimCameraAt(diver, target);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ScanGrabCarryAndSortAnimations()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            yield return Start();
            var director = ExperienceDirector.Instance;
            var diver = director.Diver;
            var anim = ThirdPersonTests.AvatarAnimator();
            var avatar = Object.FindAnyObjectByType<DiverAvatar>();
            var focus = Object.FindAnyObjectByType<FocusDetector>();
            var held = Object.FindAnyObjectByType<HeldItemController>();

            // pick a plastic bottle lying on the seabed
            WasteItem item = WasteItem.Active.First(w => !w.Locked && w.Type.id == "pet_bottle" && w.transform.position.y < -3f);
            yield return FaceTarget(diver, item.transform.position, new Vector3(0f, 0.9f, -1.7f));
            yield return TestHelpers.WaitUntil(() => focus.Current is WasteItem, 5f, "the reticle on the bottle");
            Assert.IsTrue(focus.Current == (IFocusTarget)item, "the camera's centre ray should be on the bottle");

            // scan: the hand scanner comes out and the arm reaches
            Press(mouse.rightButton);
            yield return TestHelpers.WaitSeconds(0.55f);
            Assert.IsTrue(anim.GetBool(DiverAnim.Scanning), "holding the scan button sets Scanning");
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "Scan"), "action layer should be scanning, got " + ThirdPersonTests.StateOf(anim, 1));
            Assert.IsTrue(PropShown("Prop_Scanner"), "the scanner should be in the diver's hand while scanning");
            yield return TestHelpers.Shot("tp_scan");
            yield return ThirdPersonTests.CloseUp("tp_scan_closeup");
            yield return TestHelpers.WaitSeconds(1.0f);
            Release(mouse.rightButton);
            Assert.IsTrue(item.Scanned, "the scan should finish");
            yield return TestHelpers.WaitSeconds(0.6f);
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "None"), "back to empty hands, got " + ThirdPersonTests.StateOf(anim, 1));
            Assert.IsFalse(PropShown("Prop_Scanner"), "the scanner goes away when the scan is over");

            // grab: both hands go to the bottle and carry it in front of the chest
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
            yield return TestHelpers.WaitSeconds(0.35f);
            Assert.AreEqual(item, held.Held, "left click should grab the bottle");
            Assert.IsTrue(anim.GetBool(DiverAnim.Carrying));
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "Grab") || ThirdPersonTests.InState(anim, 1, "Carry"), "grab animation, got " + ThirdPersonTests.StateOf(anim, 1));
            yield return TestHelpers.WaitSeconds(1.2f);
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "Carry"), "carrying pose, got " + ThirdPersonTests.StateOf(anim, 1));
            float gap = Vector3.Distance(item.transform.position, avatar.CarryAnchor.position);
            Debug.Log("[MP-TEST] carried item to carry anchor: " + gap.ToString("0.00") + " m");
            Assert.Less(gap, 0.5f, "the carried item should ride in front of the diver's chest");
            yield return TestHelpers.Shot("tp_carry");
            yield return ThirdPersonTests.CloseUp("tp_carry_closeup");

            // sort: carry it to the plastic bin and let go over the mouth
            WasteBin bin = WasteBin.All.First(b => b.Category == item.Type.category);
            for (int i = 0; i < 3; i++)
            {
                // carry the diver and the item together: a jump that leaves the item behind would snap the tractor hold
                Vector3 delta = bin.MouthPosition + Up * 0.25f - avatar.CarryAnchor.position;
                TestHelpers.Place(diver.Body.position + delta, diver.Yaw, diver.Pitch);
                item.Body.position += delta;
                item.transform.position += delta;
                item.Body.linearVelocity = Vector3.zero;
                yield return TestHelpers.WaitSeconds(0.45f);
            }
            yield return TestHelpers.Shot("tp_at_the_bin");
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
            yield return TestHelpers.WaitSeconds(0.3f);
            Assert.IsNull(held.Held, "a second click lets go");
            for (int k = 0; k < 6; k++) { Debug.Log("[MP-TEST] after release +" + (k * 0.1f).ToString("0.0") + "s layer1=" + ThirdPersonTests.StateOf(anim, 1) + " carrying=" + anim.GetBool(DiverAnim.Carrying) + " itemState=" + (item == null ? "gone" : item.State.ToString())); yield return TestHelpers.WaitSeconds(0.1f); }
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "Release"), "release gesture, got " + ThirdPersonTests.StateOf(anim, 1));
            yield return TestHelpers.Shot("tp_release");
            yield return ThirdPersonTests.CloseUp("tp_release_closeup");
            yield return TestHelpers.WaitSeconds(1.8f);
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "None"), "hands relax after the gesture, got " + ThirdPersonTests.StateOf(anim, 1));
            Assert.IsTrue(item == null || item.State == WasteItem.ItemState.Sorted, "the bottle should have gone into the bin");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator SealCutAndSkimAnimations()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            yield return Start();
            var director = ExperienceDirector.Instance;
            var diver = director.Diver;
            var belt = director.Toolbelt;
            var anim = ThirdPersonTests.AvatarAnimator();
            var focus = Object.FindAnyObjectByType<FocusDetector>();
            belt.UnlockAll();

            // ---- sealant gun on a leaking drum
            belt.Select(ToolId.Sealant);
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "ReadyTool"), "sealant held ready, got " + ThirdPersonTests.StateOf(anim, 1));
            Assert.IsTrue(PropShown("Prop_Sealant"), "the sealant gun should be in hand");
            LeakSource leak = LeakSource.All.First();
            yield return FaceTarget(diver, leak.transform.position + Up * 0.3f, new Vector3(0f, 0.8f, -1.9f));
            Debug.Log("[MP-TEST] focus on the drum: " + (focus.Current == null ? "nothing" : focus.Current.GetType().Name) + " dist " + focus.CurrentDistance.ToString("0.00") + " camera " + diver.ViewCamera.transform.position + " drum " + leak.transform.position);
            yield return TestHelpers.WaitUntil(() => focus.Current is Component fc && fc.GetComponent<LeakSource>() == leak, 5f, "the reticle on the leaking drum");
            Press(mouse.leftButton);
            yield return TestHelpers.WaitSeconds(0.6f);
            Assert.IsTrue(anim.GetBool(DiverAnim.ToolWorking), "using the sealant sets ToolWorking");
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "Seal"), "sealing pose, got " + ThirdPersonTests.StateOf(anim, 1));
            Assert.Greater(leak.SealProgress, 0f, "the sealant should be working on the drum");
            yield return TestHelpers.Shot("tp_seal");
            yield return ThirdPersonTests.CloseUp("tp_seal_closeup");
            Release(mouse.leftButton);
            yield return TestHelpers.WaitSeconds(0.6f);
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "ReadyTool"), "back to holding the gun, got " + ThirdPersonTests.StateOf(anim, 1));

            // ---- line cutter on a tight net line
            belt.Select(ToolId.Cutter);
            yield return TestHelpers.WaitSeconds(0.4f);
            Assert.IsTrue(PropShown("Prop_Cutter") && !PropShown("Prop_Sealant"), "the cutter replaces the gun in hand");
            NetStrand strand = Object.FindObjectsByType<NetStrand>().First(s => !s.IsCut);
            yield return FaceTarget(diver, strand.transform.position, new Vector3(0f, 0.7f, -1.7f));
            yield return TestHelpers.WaitUntil(() => focus.Current is NetStrand, 6f, "the reticle on a net line");
            Press(mouse.leftButton);
            yield return TestHelpers.WaitSeconds(0.55f);
            Assert.IsTrue(anim.GetBool(DiverAnim.ToolWorking));
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "Cut"), "cutting motion, got " + ThirdPersonTests.StateOf(anim, 1));
            yield return TestHelpers.Shot("tp_cut");
            yield return ThirdPersonTests.CloseUp("tp_cut_closeup");
            Release(mouse.leftButton);

            // ---- sorbent skimmer: two hands on the wand, aimed at the slick on the surface
            belt.Select(ToolId.Skimmer);
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "ReadySkimmer"), "two-handed hold, got " + ThirdPersonTests.StateOf(anim, 1));
            Assert.IsTrue(PropShown("Prop_Skimmer"));
            Vector3 oil = OilSpill.Instance.Center;
            TestHelpers.Place(new Vector3(oil.x - 3.2f, -2.2f, oil.z - 3.2f), 45f, -35f);
            diver.Body.linearVelocity = Vector3.zero;
            yield return TestHelpers.WaitSeconds(0.3f);
            yield return ThirdPersonTests.AimCameraAt(diver, new Vector3(oil.x, 0f, oil.z));
            Press(mouse.leftButton);
            yield return TestHelpers.WaitSeconds(0.7f);
            Assert.IsTrue(anim.GetBool(DiverAnim.ToolWorking), "skimming sets ToolWorking");
            Assert.IsTrue(ThirdPersonTests.InState(anim, 1, "Skim"), "skimming sweep, got " + ThirdPersonTests.StateOf(anim, 1));
            yield return TestHelpers.Shot("tp_skim");
            yield return ThirdPersonTests.CloseUp("tp_skim_closeup");
            Release(mouse.leftButton);
        }
    }
}
