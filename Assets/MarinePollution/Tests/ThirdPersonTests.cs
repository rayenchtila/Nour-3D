using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// The third-person diver: the boat start, walking, running, jumping and diving in, the Animator following every action,
    /// the over-the-shoulder camera and aiming. Everything is driven through real Input System devices.
    /// </summary>
    public sealed class ThirdPersonTests : InputTestFixture
    {
        internal static Animator AvatarAnimator() => Object.FindAnyObjectByType<DiverAvatar>().GetComponent<Animator>();

        /// <summary>True when the layer is in, or blending into, the named state.</summary>
        internal static bool InState(Animator a, int layer, string state) =>
            a.GetCurrentAnimatorStateInfo(layer).IsName(state) || (a.IsInTransition(layer) && a.GetNextAnimatorStateInfo(layer).IsName(state));

        internal static string StateOf(Animator a, int layer)
        {
            // report the state names that matter for failure messages
            foreach (string n in new[] { "DeckLocomotion", "JumpStart", "JumpAir", "Land", "DiveStart", "DiveAir", "WaterEntry", "Swim", "SwimTurnLeft", "SwimTurnRight",
                                         "None", "Carry", "Grab", "Release", "Scan", "ReadyTool", "ReadySkimmer", "Seal", "Cut", "Skim" })
                if (a.GetCurrentAnimatorStateInfo(layer).IsName(n)) return n;
            return "?";
        }

        /// <summary>
        /// Test-only close-up of the diver's hands at work: parks the camera beside and in front of the carry position (no HUD), shoots, then
        /// hands the camera back to the over-the-shoulder rig.
        /// </summary>
        internal static IEnumerator CloseUp(string name, float distance = 2.0f)
        {
            var tpc = Object.FindAnyObjectByType<ThirdPersonCamera>();
            var avatar = Object.FindAnyObjectByType<DiverAvatar>();
            var diver = ExperienceDirector.Instance.Diver;
            Transform cam = diver.ViewCamera.transform;
            Vector3 focus = avatar.CarryAnchor.position;
            Vector3 dir = (diver.Head.right * 0.75f + diver.Head.forward * 0.55f + Vector3.up * 0.25f).normalized;
            // keep aiming from where the camera was, so the tool in use does not lose its target during the shot
            var proxy = new GameObject("AimProxy").transform;
            proxy.SetPositionAndRotation(cam.position, cam.rotation);
            diver.AimSource = proxy;
            tpc.enabled = false;
            cam.position = focus + dir * distance;
            cam.LookAt(focus);
            yield return TestHelpers.Shot(name, false, 900, 650);
            tpc.enabled = true;
            yield return null;
            Object.Destroy(proxy.gameObject);
        }

        /// <summary>Turns the view until the camera's centre ray passes through <paramref name="target"/> (the camera sits beside and behind the head).</summary>
        internal static IEnumerator AimCameraAt(DiverController diver, Vector3 target)
        {
            Transform cam = diver.ViewCamera.transform;
            for (int i = 0; i < 12; i++)
            {
                Vector3 to = target - cam.position;
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float pitch = -Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                diver.SetLook(yaw, pitch);
                yield return null;
                yield return null;
                yield return null;
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator BoatStartWalkRunJumpAndDiveIn()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            TestHelpers.ThirdPersonViewForNextLoad = true;
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            Assert.IsTrue(director.HasBoat, "the scene should contain the dive boat");
            director.BeginExperience();
            yield return TestHelpers.WaitSeconds(1.2f);

            var diver = director.Diver;
            var anim = AvatarAnimator();
            var camera = Object.FindAnyObjectByType<ThirdPersonCamera>();
            BoatPlatform boat = director.Boat;
            Assert.AreEqual(GameState.Diving, director.State);
            Assert.AreEqual(DiverMode.Deck, diver.Mode, "the diver should start standing on the boat");
            Assert.IsNotNull(diver.Platform, "the diver should be standing on the boat platform");
            Assert.IsTrue(camera.IsThirdPerson, "the camera should be over the shoulder");
            Assert.Greater(camera.CurrentDistance, 1.5f, "the camera should sit behind the diver");
            Assert.IsTrue(Object.FindAnyObjectByType<DiverAvatar>().IsVisible, "the diver should be visible");
            Assert.IsTrue(InState(anim, 0, "DeckLocomotion"), "idling on deck, got " + StateOf(anim, 0));
            yield return TestHelpers.Shot("tp_01_boat_start");

            // walk
            Vector3 start = boat.transform.InverseTransformPoint(diver.Body.position);
            Press(keyboard.wKey);
            yield return TestHelpers.WaitUntil(() => (boat.transform.InverseTransformPoint(diver.Body.position) - start).magnitude > 0.3f, 3f, "W walking the diver along the deck");
            yield return TestHelpers.WaitSeconds(0.15f);   // the blend tree settles on the walk clip
            Assert.Greater(anim.GetFloat(DiverAnim.Speed), 0.2f, "walking should blend towards the walk clip");
            Assert.Less(anim.GetFloat(DiverAnim.Speed), 0.6f);
            yield return TestHelpers.Shot("tp_02_walking");

            // run
            Press(keyboard.leftShiftKey);
            float peak = 0f;
            for (int k = 0; k < 6 && diver.Mode == DiverMode.Deck; k++)
            {
                yield return TestHelpers.WaitSeconds(0.07f);
                peak = Mathf.Max(peak, anim.GetFloat(DiverAnim.Speed));
                if (peak > 0.6f) break;   // enough to prove the run blend; the stern is open and close
            }
            Assert.Greater(peak, 0.6f, "running should blend towards the run clip");
            yield return TestHelpers.Shot("tp_03_running");
            Release(keyboard.leftShiftKey);
            Release(keyboard.wKey);
            Assert.AreEqual(DiverMode.Deck, diver.Mode, "the stern is open: a short run must stop on the deck");
            Vector3 moved = boat.transform.InverseTransformPoint(diver.Body.position) - start;
            Debug.Log($"[MP-TEST] moved on deck (boat space): {moved}");
            Assert.Greater(moved.magnitude, 0.6f, "walking and then running should carry the diver along the deck");

            // an ordinary jump on the spot
            yield return TestHelpers.WaitSeconds(0.6f);
            if (boat.InDiveZone(diver.Body.position)) { Press(keyboard.sKey); yield return TestHelpers.WaitSeconds(0.9f); Release(keyboard.sKey); yield return TestHelpers.WaitSeconds(0.4f); }
            Assert.IsFalse(boat.InDiveZone(diver.Body.position), "the ordinary jump is tested away from the dive zone");
            Press(keyboard.spaceKey);
            yield return null;
            Release(keyboard.spaceKey);
            yield return TestHelpers.WaitSeconds(0.35f);
            Assert.AreEqual(DiverMode.Air, diver.Mode, "Space should jump");
            Assert.IsFalse(diver.DiveLeapActive, "a jump away from the stern is not a dive leap");
            Assert.IsTrue(InState(anim, 0, "JumpStart") || InState(anim, 0, "JumpAir"), "jump animation, got " + StateOf(anim, 0));
            yield return TestHelpers.Shot("tp_04_jump");
            yield return TestHelpers.WaitUntil(() => diver.Mode == DiverMode.Deck, 3f, "landing back on the deck");
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsTrue(InState(anim, 0, "DeckLocomotion") || InState(anim, 0, "Land"), "after landing, got " + StateOf(anim, 0));

            // walk to the stern: the dive zone
            Press(keyboard.wKey);
            float guard = 0f;
            while (!boat.InDiveZone(diver.Body.position) && guard < 6f) { guard += Time.unscaledDeltaTime; yield return null; }
            Release(keyboard.wKey);
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsTrue(boat.InDiveZone(diver.Body.position), "the diver should reach the stern dive zone");
            Assert.AreEqual(DiverMode.Deck, diver.Mode);
            yield return TestHelpers.Shot("tp_05_at_the_stern");

            // the dive: a leap into the water
            bool entered = false;
            Vector3 entryPoint = Vector3.zero, entryVelocity = Vector3.zero;
            diver.WaterEntered += (p, v) => { entered = true; entryPoint = p; entryVelocity = v; };
            Press(keyboard.spaceKey);
            yield return null;
            Release(keyboard.spaceKey);
            yield return TestHelpers.WaitSeconds(0.3f);
            Assert.AreEqual(DiverMode.Air, diver.Mode);
            Assert.IsTrue(diver.DiveLeapActive, "Space in the dive zone should be a dive leap");
            Assert.IsTrue(InState(anim, 0, "DiveStart") || InState(anim, 0, "DiveAir"), "dive animation, got " + StateOf(anim, 0));
            yield return TestHelpers.Shot("tp_06_dive_leap");
            yield return TestHelpers.WaitUntil(() => entered, 4f, "entering the water");
            Assert.AreEqual(DiverMode.Swim, diver.Mode, "after the splash the diver swims");
            Debug.Log($"[MP-TEST] water entry at {entryPoint} speed {entryVelocity.magnitude:0.0}");
            Assert.Greater(entryVelocity.magnitude, 1.5f, "the dive should hit the water with some speed");
            yield return TestHelpers.WaitSeconds(0.25f);
            yield return TestHelpers.Shot("tp_07_splash");
            yield return TestHelpers.WaitSeconds(1.6f);
            Assert.IsTrue(InState(anim, 0, "WaterEntry") || InState(anim, 0, "Swim"), "after entering the water, got " + StateOf(anim, 0));
            Assert.Greater(diver.Depth, 0.3f, "the diver should be below the surface");
            yield return TestHelpers.Shot("tp_08_underwater");
        }

        /// <summary>The dive leap frame by frame: the body tips along the arc, the dive clips play, and the splash follows.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator DiveLeapArcIsAnimated()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            TestHelpers.ThirdPersonViewForNextLoad = true;
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginExperience();
            yield return TestHelpers.WaitSeconds(1.0f);
            var diver = director.Diver;
            var avatar = Object.FindAnyObjectByType<DiverAvatar>();
            var anim = avatar.GetComponent<Animator>();
            BoatPlatform boat = director.Boat;

            Press(keyboard.wKey);
            float guard = 0f;
            while (!boat.InDiveZone(diver.Body.position) && guard < 6f) { guard += Time.unscaledDeltaTime; yield return null; }
            Release(keyboard.wKey);
            yield return TestHelpers.WaitSeconds(0.4f);

            bool entered = false;
            diver.WaterEntered += (p, v) => entered = true;
            Press(keyboard.spaceKey);
            yield return null;
            Release(keyboard.spaceKey);
            float lowestAxisY = 1f;
            bool sawDiveClip = false;
            for (int k = 0; k < 14; k++)
            {
                yield return TestHelpers.WaitSeconds(0.1f);
                Vector3 axis = avatar.BodyAxis;
                if (diver.Mode == DiverMode.Air) lowestAxisY = Mathf.Min(lowestAxisY, axis.y);
                sawDiveClip |= InState(anim, 0, "DiveStart") || InState(anim, 0, "DiveAir");
                var info = anim.GetCurrentAnimatorStateInfo(0);
                Debug.Log($"[MP-TEST] dive t={(k + 1) * 0.1f:0.0}s mode={diver.Mode} state={StateOf(anim, 0)} nt={info.normalizedTime:0.00} pos={diver.Body.position} vel={diver.Velocity} bodyAxis={axis} entered={entered}");
                if (k == 0 || k == 2 || k == 4 || k == 6 || k == 9) yield return TestHelpers.Shot("tp_dive_" + k);
                if (entered && k > 9) break;
            }
            Assert.IsTrue(sawDiveClip, "the dive wind-up and flight clips should play");
            Assert.IsTrue(entered, "the leap should clear the open stern and reach the water");
            Assert.Less(lowestAxisY, 0.8f, "in flight the body should tip over along the leap instead of staying upright");
        }

        /// <summary>The Animator controller on the diver is complete: humanoid avatar, both layers, every parameter and state, every clip a humanoid clip.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator AnimatorControllerIsComplete()
        {
            InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            yield return TestHelpers.LoadScene();
            Animator anim = AvatarAnimator();

            Assert.IsTrue(anim.isHuman && anim.avatar != null && anim.avatar.isValid, "the diver should use a valid humanoid avatar");
            Assert.AreEqual(2, anim.layerCount, "a base layer and an action layer");
            Assert.AreEqual("Base", anim.GetLayerName(0));
            Assert.AreEqual("Actions", anim.GetLayerName(1));
            Assert.AreEqual(1f, anim.GetLayerWeight(1), 1e-3f, "the masked action layer should be on");

            var parameters = anim.parameters.Select(p => p.name).ToList();
            foreach (string p in new[]
            {
                DiverAnim.pSpeed, DiverAnim.pMoveX, DiverAnim.pMoveY, DiverAnim.pMoveZ, DiverAnim.pSwimSpeed, DiverAnim.pTurn,
                DiverAnim.pSwimming, DiverAnim.pGrounded, DiverAnim.pCarrying, DiverAnim.pScanning, DiverAnim.pToolWorking, DiverAnim.pTool,
                DiverAnim.tJump, DiverAnim.tDive, DiverAnim.tEntry, DiverAnim.tGrab, DiverAnim.tRelease,
            })
                CollectionAssert.Contains(parameters, p, "missing Animator parameter " + p);

            foreach (string s in new[] { "DeckLocomotion", "JumpStart", "JumpAir", "Land", "DiveStart", "DiveAir", "WaterEntry", "Swim", "SwimTurnLeft", "SwimTurnRight" })
                Assert.IsTrue(anim.HasState(0, Animator.StringToHash(s)), "missing state in the base layer: " + s);
            foreach (string s in new[] { "None", "Carry", "Grab", "Release", "Scan", "ReadyTool", "ReadySkimmer", "Seal", "Cut", "Skim" })
                Assert.IsTrue(anim.HasState(1, Animator.StringToHash(s)), "missing state in the action layer: " + s);

            AnimationClip[] clips = anim.runtimeAnimatorController.animationClips;
            Assert.GreaterOrEqual(clips.Length, 27, "every authored clip should be in the controller");
            foreach (AnimationClip c in clips)
            {
                Assert.IsTrue(c.isHumanMotion, c.name + " should be a humanoid clip");
                Assert.Greater(c.length, 0.3f, c.name + " is too short");
                bool oneShot = c.name == "Deck_JumpStart" || c.name == "Deck_Land" || c.name == "Deck_DiveStart" || c.name == "Swim_Entry" || c.name == "Act_Grab" || c.name == "Act_Release";
                Assert.AreEqual(!oneShot, c.isLooping, c.name + (oneShot ? " should play once" : " should loop"));
            }
        }

        /// <summary>V switches between the over-the-shoulder camera and the head camera (the reticle ray follows), and the third-person camera never ends up inside the boat.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator ViewSwitchAndCameraClearance()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            TestHelpers.ThirdPersonViewForNextLoad = true;
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginExperience();
            yield return TestHelpers.WaitSeconds(1.0f);
            DiverController diver = director.Diver;
            var camera = Object.FindAnyObjectByType<ThirdPersonCamera>();
            var avatar = Object.FindAnyObjectByType<DiverAvatar>();
            Transform camT = diver.ViewCamera.transform;

            Assert.IsTrue(camera.IsThirdPerson);
            Assert.AreSame(camT, diver.AimSource, "in third person the reticle ray is the camera ray");

            // whichever way the player looks, the camera stays out of the hull and clear of the head
            foreach (float pitch in new[] { -55f, 0f, 55f })
                foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                {
                    diver.SetLook(yaw, pitch);
                    yield return TestHelpers.WaitSeconds(0.45f);
                    Assert.IsFalse(InsideScenery(camT.position, diver), $"the camera is inside scenery at yaw {yaw}, pitch {pitch}: {camT.position}");
                    Assert.Greater(Vector3.Distance(camT.position, diver.Head.position), 0.5f, $"the camera is too close to the head at yaw {yaw}, pitch {pitch}");
                }

            // V: the classic view from the head
            diver.SetLook(0f, 0f);
            yield return TestHelpers.WaitSeconds(0.3f);
            Press(keyboard.vKey);
            yield return null;
            Release(keyboard.vKey);
            yield return TestHelpers.WaitSeconds(0.3f);
            Assert.IsFalse(camera.IsThirdPerson, "V should switch to the first-person view");
            Assert.Less(Vector3.Distance(camT.position, diver.Head.position), 0.02f, "the first-person camera sits on the head");
            Assert.IsNull(diver.AimSource, "in first person the reticle ray starts at the head");
            Assert.IsFalse(avatar.IsVisible, "the body is hidden when the camera is inside the head");

            // and back over the shoulder
            Press(keyboard.vKey);
            yield return null;
            Release(keyboard.vKey);
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsTrue(camera.IsThirdPerson, "V again should return to the third-person view");
            Assert.AreSame(camT, diver.AimSource);
            Assert.IsTrue(avatar.IsVisible);
            Assert.Greater(camera.CurrentDistance, 1.5f);
        }

        /// <summary>True when the point lies inside scenery. The diver and loose bodies (litter, fish) never push the camera, so they do not count.</summary>
        static bool InsideScenery(Vector3 point, DiverController diver)
        {
            foreach (Collider c in Physics.OverlapSphere(point, 0.12f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                Rigidbody rb = c.attachedRigidbody;
                if (rb != null && (rb == diver.Body || !rb.isKinematic)) continue;
                return true;
            }
            return false;
        }
    }
}
