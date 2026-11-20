using System.Collections;
using System.Linq;
using NUnit.Framework;
using OceanDiscovery.Pollution.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>The debris arrows belong to the dive: none while the diver stands on the boat (they would only clutter the sea), all of them once the diver is in the water.</summary>
    public sealed class HudBoatMarkersTests : InputTestFixture
    {
        static VisualElement HudRoot()
        {
            foreach (UIDocument d in Object.FindObjectsByType<UIDocument>())
            {
                VisualElement root = d.rootVisualElement;
                if (root != null && root.Q("hud") != null) return root;
            }
            return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator DebrisArrowsAppearOnlyInTheWater()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            TestHelpers.ThirdPersonViewForNextLoad = true;
            yield return TestHelpers.LoadScene();
            var director = ExperienceDirector.Instance;
            director.BeginExperience();
            yield return TestHelpers.WaitSeconds(1.5f);

            DiverController diver = director.Diver;
            BoatPlatform boat = director.Boat;
            Assert.AreEqual(DiverMode.Deck, diver.Mode, "the dive starts on the boat");
            MarkerLayer layer = HudRoot().Q<MarkerLayer>("markers");
            Assert.IsNotNull(layer, "the HUD has its arrow layer");
            Assert.AreEqual(0, layer.Markers.Count(m => m.color != HudController.TurtleColor), "no debris arrows while standing on the boat");
            Assert.AreEqual(1, layer.Markers.Count(m => m.color == HudController.TurtleColor), "but the turtle's yellow arrow is there from the very start");
            yield return TestHelpers.Shot("tp_00_boat_clean_sea");

            // walk to the stern and dive in
            Press(keyboard.wKey);
            float guard = 0f;
            while (!boat.InDiveZone(diver.Body.position) && guard < 6f) { guard += Time.unscaledDeltaTime; yield return null; }
            Release(keyboard.wKey);
            yield return TestHelpers.WaitSeconds(0.3f);
            Assert.AreEqual(0, layer.Markers.Count(m => m.color != HudController.TurtleColor), "still no debris arrows while walking about the deck");
            Press(keyboard.spaceKey);
            yield return null;
            Release(keyboard.spaceKey);
            yield return TestHelpers.WaitUntil(() => diver.Mode == DiverMode.Swim, 8f, "the diver entering the water");
            yield return TestHelpers.WaitSeconds(1.0f);
            Assert.Greater(layer.Markers.Count, 3, "the debris arrows come back once the diver is in the water");
        }
    }
}
