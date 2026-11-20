using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>Sealing a leaking drum the way a player does it: sealant tool in hand, reticle on the drum, left mouse button held.</summary>
    public sealed class SealRegressionTests : InputTestFixture
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator HoldingTheSealantOnALeakingDrumSealsIt()
        {
            InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            yield return TestHelpers.LoadScene();            // classic first-person view: head and reticle are the same line
            var director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(0.6f);
            var diver = director.Diver;
            var belt = director.Toolbelt;
            var focus = Object.FindAnyObjectByType<FocusDetector>();
            belt.UnlockAll();
            belt.Select(ToolId.Sealant);

            LeakSource leak = LeakSource.All.First();
            Vector3 target = leak.transform.position + Vector3.up * 0.3f;
            Vector3 p = target + new Vector3(0f, 0.8f, -1.8f);
            p.y = Mathf.Max(p.y, TestHelpers.Ground(p.x, p.z) + 1.0f);
            TestHelpers.Place(p, 0f, 0f);
            diver.Body.linearVelocity = Vector3.zero;
            for (int i = 0; i < 6; i++)
            {
                diver.Head.LookAt(target);
                Vector3 e = diver.Head.eulerAngles;
                diver.SetLook(e.y, e.x > 180f ? e.x - 360f : e.x);
                yield return TestHelpers.WaitSeconds(0.15f);
            }
            Debug.Log("[MP-TEST] reticle is on: " + (focus.Current == null ? "nothing" : focus.Current.GetType().Name) + ", distance " + focus.CurrentDistance.ToString("0.00"));
            Assert.IsNotNull(focus.Current, "the reticle should be on the leaking drum");

            Press(mouse.leftButton);
            yield return TestHelpers.WaitSeconds(5.0f);
            Release(mouse.leftButton);
            Assert.IsTrue(leak.IsSealed, "holding the sealant tool on the drum should seal the leak (progress " + leak.SealProgress.ToString("0.00") + ")");
        }
    }
}
