using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>Drives the real Input System actions with virtual devices, exactly as a player's keyboard and mouse would.</summary>
    public sealed class InputTests : InputTestFixture
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator KeyboardAndMouseControlTheDiver()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(0.6f);
            var diver = director.Diver;
            diver.Body.linearVelocity = Vector3.zero;

            // swim forward
            Vector3 p0 = diver.Body.position;
            float yaw = diver.Yaw;
            Press(keyboard.wKey);
            yield return TestHelpers.WaitSeconds(1.6f);
            Release(keyboard.wKey);
            Vector3 moved = diver.Body.position - p0;
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Debug.Log($"[MP-TEST] moved {moved} (forward dot {Vector3.Dot(moved, fwd):0.00})");
            Assert.Greater(Vector3.Dot(moved, fwd), 1.2f, "W should swim the diver forward");

            // look with the mouse
            float y0 = diver.Yaw;
            Set(mouse.delta, new Vector2(120f, 0f));
            yield return null;
            yield return null;
            Set(mouse.delta, Vector2.zero);
            yield return null;
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(y0, diver.Yaw)), 3f, "mouse movement should turn the view");

            // ascend / descend
            float h0 = diver.Body.position.y;
            Press(keyboard.spaceKey);
            yield return TestHelpers.WaitSeconds(1.0f);
            Release(keyboard.spaceKey);
            Assert.Greater(diver.Body.position.y, h0 + 0.5f, "Space should ascend");

            // pick up an item in front of the diver with the left mouse button, then release it
            var item = WasteItem.Active.First(w => !w.Locked && w.Type.id == "pet_bottle" && w.transform.position.y < -3f);
            Vector3 ip = item.transform.position;
            TestHelpers.Place(ip + new Vector3(0f, 0.9f, -1.6f), 0f, 0f);
            diver.Head.LookAt(ip);
            Vector3 e = diver.Head.eulerAngles;
            diver.SetLook(e.y, e.x > 180f ? e.x - 360f : e.x);
            yield return TestHelpers.WaitSeconds(0.6f);
            Assert.IsTrue(director.Toolbelt.Focus.Current is WasteItem, "the bottle should be under the reticle");
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsTrue(director.Toolbelt.Held.Held == item, "left click should grab the item");
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
            yield return TestHelpers.WaitSeconds(0.3f);
            Assert.IsNull(director.Toolbelt.Held.Held, "second click should release it");

            // scanner: the dropped (flooded) bottle sinks, so let it settle on the bed, then hold the right button on it
            yield return TestHelpers.WaitUntil(() => item.Body.linearVelocity.sqrMagnitude < 0.0004f, 12f, "dropped bottle to settle");
            yield return TestHelpers.WaitSeconds(0.3f);
            diver.Head.LookAt(item.transform.position);
            e = diver.Head.eulerAngles;
            diver.SetLook(e.y, e.x > 180f ? e.x - 360f : e.x);
            yield return TestHelpers.WaitSeconds(0.4f);
            Press(mouse.rightButton);
            yield return TestHelpers.WaitSeconds(1.6f);
            Release(mouse.rightButton);
            Assert.IsTrue(item.Scanned, "holding the right button should scan the item");
            Assert.IsTrue(CodexSystem.Instance.IsUnlocked("pet_bottle"));

            // pause
            Press(keyboard.escapeKey);
            yield return null;
            Release(keyboard.escapeKey);
            yield return TestHelpers.WaitSeconds(0.3f);
            Assert.AreEqual(GameState.Paused, director.State);
            Press(keyboard.escapeKey);
            yield return null;
            Release(keyboard.escapeKey);
            yield return TestHelpers.WaitSeconds(0.3f);
            Assert.AreEqual(GameState.Diving, director.State);
        }
    }
}
