using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OceanDiscovery.Pollution.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>The sea turtle can be found: a yellow arrow points at it, its icon sits on the map, and M opens a map as big as the screen.</summary>
    public sealed class TurtleGuideTests : InputTestFixture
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

        static void LookAt(Vector3 point)
        {
            DiverController diver = ExperienceDirector.Instance.Diver;
            diver.Head.LookAt(point);
            Vector3 e = diver.Head.eulerAngles;
            diver.SetLook(e.y, e.x > 180f ? e.x - 360f : e.x);
        }

        static Vector2 MapUv(Vector3 world)
        {
            PollutionField pf = PollutionField.Instance;
            return new Vector2((world.x - pf.DomainMin.x) / pf.DomainSize, (world.z - pf.DomainMin.y) / pf.DomainSize);
        }

        static bool IsYellow(Color c) => c.r > 0.8f && c.g > 0.65f && c.b < 0.4f;

        [UnityTest, Timeout(300000)]
        public IEnumerator YellowArrowPointsAtTheTrappedTurtleUntilItIsFree()
        {
            yield return TestHelpers.LoadScene();
            ExperienceDirector director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(1.0f);
            VisualElement root = HudRoot();
            MarkerLayer layer = root.Q<MarkerLayer>("markers");
            SeaTurtle turtle = Object.FindAnyObjectByType<SeaTurtle>();
            Assert.IsNotNull(turtle, "the scene has the turtle");
            Assert.IsFalse(turtle.IsFree, "the turtle starts caught in the net");
            Color yellow = HudController.TurtleColor;
            Assert.IsTrue(IsYellow(yellow), "the arrow's colour is yellow: " + yellow);

            // standing at the station and looking north, far from the turtle (it lies behind, to the south-east): the arrow is pinned to the edge
            TestHelpers.Place(new Vector3(0f, TestHelpers.Ground(0f, 0f) + 2f, 0f), 0f, 0f);
            yield return TestHelpers.WaitSeconds(0.6f);
            var far = layer.Markers.Where(m => m.color == yellow).ToList();
            Assert.AreEqual(1, far.Count, "exactly one yellow arrow while the turtle is out of view");
            Assert.IsTrue(far[0].offscreen, "an out-of-view turtle is pointed at from the edge of the screen");
            StringAssert.StartsWith("TURTLE", far[0].text, "even at the edge the yellow arrow is named");
            StringAssert.EndsWith(" m", far[0].text, "and says how far the turtle is");
            Label edgeCaption = layer.Query<Label>(className: "hud-marker__caption").ToList().FirstOrDefault(l => l.text != null && l.text.StartsWith("TURTLE") && l.resolvedStyle.display == DisplayStyle.Flex);
            Assert.IsNotNull(edgeCaption, "the caption is drawn beside the edge arrow");
            Rect where = edgeCaption.worldBound;
            Vector2 screenSize = root.layout.size;
            Assert.GreaterOrEqual(where.xMin, 0f, "the caption is inside the screen (left)");
            Assert.LessOrEqual(where.xMax, screenSize.x, "the caption is inside the screen (right)");
            Assert.GreaterOrEqual(where.yMin, 0f, "the caption is inside the screen (top)");
            Assert.LessOrEqual(where.yMax, screenSize.y, "the caption is inside the screen (bottom)");
            yield return TestHelpers.Shot("tg_00_turtle_arrow_edge");

            // from the station side of the net, looking at the turtle: the arrow hangs over it and says how far it is
            Vector3 anchor = turtle.LabelAnchor + Vector3.up * 0.15f;
            Vector3 eye = turtle.transform.position + new Vector3(-8f, 2.5f, 8f);
            eye.y = Mathf.Max(eye.y, TestHelpers.Ground(eye.x, eye.z) + 1.5f);      // never put the eye inside a slope
            TestHelpers.Place(eye, 0f, 0f);
            yield return null;
            LookAt(anchor);
            yield return TestHelpers.WaitSeconds(0.6f);
            var near = layer.Markers.Where(m => m.color == yellow).ToList();
            Assert.AreEqual(1, near.Count, "exactly one yellow arrow while the turtle is in view");
            Assert.IsFalse(near[0].offscreen, "the turtle is in view, so the arrow is over it");
            StringAssert.StartsWith("TURTLE", near[0].text, "the arrow is named");
            StringAssert.EndsWith(" m", near[0].text, "the arrow says how far the turtle is");
            Vector2 size = root.layout.size;
            Vector3 vp = director.Diver.ViewCamera.WorldToViewportPoint(anchor);
            Vector2 expected = new Vector2(vp.x * size.x, (1f - vp.y) * size.y);
            Assert.Less(Vector2.Distance(near[0].position, expected), 12f, "the arrow hangs over the turtle (allowing for its bob)");
            yield return TestHelpers.Shot("tg_01_turtle_arrow");

            // the pause menu's switch for markers turns it off with the debris arrows
            try
            {
                UserPrefs.ShowMarkers = false;
                yield return TestHelpers.WaitSeconds(0.3f);
                Assert.IsFalse(layer.Markers.Any(m => m.color == yellow), "no turtle arrow when the player turned the arrows off");
            }
            finally
            {
                UserPrefs.ShowMarkers = true;
            }
            yield return TestHelpers.WaitSeconds(0.3f);
            Assert.IsTrue(layer.Markers.Any(m => m.color == yellow), "the arrow returns when the arrows are switched on again");

            // freed: nothing left to point at
            turtle.Free();
            yield return TestHelpers.WaitSeconds(0.6f);
            Assert.IsFalse(layer.Markers.Any(m => m.color == yellow), "no arrow once the turtle is free");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator MapKeyOpensAFullScreenMapWithTheTurtleIcon()
        {
            bool cornerWasOn = UserPrefs.ShowMiniMap;       // PlayerPrefs are shared with the Editor: put it back afterwards
            UserPrefs.ShowMiniMap = true;
            try
            {
                yield return MapScenario();
            }
            finally
            {
                UserPrefs.ShowMiniMap = cornerWasOn;
            }
        }

        IEnumerator MapScenario()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            yield return TestHelpers.LoadScene();
            ExperienceDirector director = ExperienceDirector.Instance;
            director.BeginDive();
            yield return TestHelpers.WaitSeconds(1.2f);
            VisualElement root = HudRoot();
            VisualElement bigmap = root.Q("bigmap");
            VisualElement frame = root.Q("bigmap-frame");
            MiniMapView corner = root.Q<MiniMapView>("minimap");
            MiniMapView big = root.Q<MiniMapView>("bigmap-view");
            Label tag = root.Q<Label>("bigmap-turtle-tag");
            SeaTurtle turtle = Object.FindAnyObjectByType<SeaTurtle>();
            Assert.IsNotNull(bigmap, "the HUD has the full-screen map");
            Vector2 turtleUv = MapUv(turtle.transform.position);

            // before M: the small map in the corner has the turtle's icon and the big one is closed
            Assert.IsFalse(bigmap.ClassListContains("is-open"), "the big map starts closed");
            Assert.AreEqual(DisplayStyle.None, bigmap.resolvedStyle.display, "a closed map takes no room");
            Assert.IsTrue(corner.HasTurtle, "the corner map shows the turtle");
            Assert.Less(Vector2.Distance(corner.TurtleUv, turtleUv), 0.01f, "the icon sits where the turtle is: " + corner.TurtleUv + " vs " + turtleUv);
            Assert.IsFalse(corner.TurtleIsFree, "a trapped turtle");
            Assert.IsTrue(director.Input.GameplayEnabled);

            // M: the map fills the screen
            Press(keyboard.mKey);
            yield return null;
            Release(keyboard.mKey);
            yield return TestHelpers.WaitSeconds(0.8f);
            Assert.IsTrue(bigmap.ClassListContains("is-open"), "M opens the map");
            Assert.AreEqual(DisplayStyle.Flex, bigmap.resolvedStyle.display);
            Vector2 screen = root.layout.size;
            Assert.AreEqual(screen.x, bigmap.layout.width, 1f, "the map covers the whole width of the screen");
            Assert.AreEqual(screen.y, bigmap.layout.height, 1f, "the map covers the whole height of the screen");
            Assert.AreEqual(frame.layout.width, frame.layout.height, 1f, "the map is square");
            Assert.GreaterOrEqual(frame.layout.height, screen.y * 0.85f, "the map is as tall as the screen allows: " + frame.layout.height + " of " + screen.y);
            Assert.LessOrEqual(frame.layout.height, screen.y, "and still fits");
            Assert.IsTrue(big.HasTurtle, "the big map shows the turtle");
            Assert.Less(Vector2.Distance(big.TurtleUv, turtleUv), 0.01f);
            Assert.AreEqual(DisplayStyle.Flex, tag.resolvedStyle.display, "the turtle is named on the big map");
            Assert.AreEqual("TURTLE", tag.text);
            Assert.IsFalse(director.Input.GameplayEnabled, "the diver holds still while the map is open");

            // frame cost with the map open (a 192 x 192 picture every 0.4 s)
            float total = 0f, worst = 0f;
            int frames = 0;
            while (total < 2f)
            {
                total += Time.unscaledDeltaTime;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                frames++;
                yield return null;
            }
            Debug.Log($"[MP-TEST] big map open: avg {total / frames * 1000f:0.0} ms over {frames} frames, worst {worst * 1000f:0.0} ms");
            Assert.Less(total / frames, 0.05f, "the open map does not slow the game down");

            yield return TestHelpers.Shot("tg_02_big_map");
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(ImageConversion.LoadImage(picture, File.ReadAllBytes(Path.Combine(TestHelpers.ShotDir, "tg_02_big_map.png"))), "the picture can be read back");
                float scale = picture.width / root.panel.visualTree.worldBound.width;      // panel units to picture pixels
                Rect view = big.worldBound;
                Vector2 icon = new Vector2(view.xMin + turtleUv.x * view.width, view.yMin + (1f - turtleUv.y) * view.height);
                float radius = 26f * scale;
                int yellowPixels = 0;
                for (int dy = -Mathf.RoundToInt(radius); dy <= Mathf.RoundToInt(radius); dy++)
                    for (int dx = -Mathf.RoundToInt(radius); dx <= Mathf.RoundToInt(radius); dx++)
                    {
                        int px = Mathf.RoundToInt(icon.x * scale) + dx;
                        int py = picture.height - 1 - (Mathf.RoundToInt(icon.y * scale) + dy);
                        if (px < 0 || py < 0 || px >= picture.width || py >= picture.height) continue;
                        if (IsYellow(picture.GetPixel(px, py))) yellowPixels++;
                    }
                Debug.Log("[MP-TEST] yellow pixels on the turtle's icon: " + yellowPixels);
                Assert.Greater(yellowPixels, 150, "the turtle's icon is really drawn in yellow on the big map");
            }
            finally
            {
                Object.Destroy(picture);
            }

            // M again puts the map back in the corner and gives the diver back
            Press(keyboard.mKey);
            yield return null;
            Release(keyboard.mKey);
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsFalse(bigmap.ClassListContains("is-open"), "M closes the map");
            Assert.IsTrue(director.Input.GameplayEnabled, "the diver can move again");
            Assert.AreEqual(DisplayStyle.None, bigmap.resolvedStyle.display);

            // a pause while the map is open closes it, and resuming gives the controls back
            Press(keyboard.mKey);
            yield return null;
            Release(keyboard.mKey);
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsTrue(bigmap.ClassListContains("is-open"));
            director.Pause();
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsFalse(bigmap.ClassListContains("is-open"), "the pause menu is not drawn under a full-screen map");
            Assert.IsFalse(director.Input.GameplayEnabled, "the pause keeps the controls locked");
            director.Resume();
            yield return TestHelpers.WaitSeconds(0.5f);
            Assert.IsTrue(director.Input.GameplayEnabled, "resuming gives the controls back");
            Assert.IsFalse(bigmap.ClassListContains("is-open"), "and the map stays closed");

            // once the turtle is free its icon turns green and follows it
            turtle.Free();
            yield return TestHelpers.WaitSeconds(0.6f);
            Assert.IsTrue(corner.TurtleIsFree, "a free turtle's icon changes");
        }
    }
}
