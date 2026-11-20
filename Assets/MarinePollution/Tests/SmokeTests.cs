using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace OceanDiscovery.Pollution.Tests
{
    public sealed class SmokeTests
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator SceneRendersFrames()
        {
            yield return TestHelpers.LoadScene();
            Debug.Log("[MP-TEST] frame " + Time.frameCount + " state=" + ExperienceDirector.Instance.State);
            int f0 = Time.frameCount;
            yield return TestHelpers.WaitSeconds(4f);
            Debug.Log("[MP-TEST] rendered frames in 4s: " + (Time.frameCount - f0));
            Assert.Greater(Time.frameCount - f0, 3);
        }
    }
}
