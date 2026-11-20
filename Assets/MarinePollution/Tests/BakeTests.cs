#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>
    /// Bakes the station signage with UI Toolkit (same typography as the HUD) into the label textures used by the 3D bins.
    /// Run via the menu tool "Tools/Ocean Discovery/Bake Station Signage" or the test runner.
    /// </summary>
    public sealed class BakeTests
    {
        const string UiRoot = "Assets/MarinePollution/UI";
        const string TexRoot = "Assets/MarinePollution/Generated/Textures";

        [UnityTest, Timeout(300000)]
        public IEnumerator BakeStationSignage()
        {
            const int W = 1024, H = 800;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default); // depth+stencil for UITK clipping
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(UiRoot + "/Theme/MarinePollution.tss");
            ps.scaleMode = PanelScaleMode.ConstantPixelSize;
            ps.scale = 1f;
            ps.targetTexture = rt;
            ps.clearColor = true;
            ps.colorClearValue = Color.black;

            var go = new GameObject("LabelBaker");
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = ps;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UiRoot + "/Views/Labels.uxml");
            for (int i = 0; i < 8; i++) yield return null;
            yield return null; // WaitForEndOfFrame is never evoked in batch mode

            var sheet = new Texture2D(W, H, TextureFormat.RGBA32, false, false);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            sheet.Apply(false);
            RenderTexture.active = prev;

            void Crop(string path, int uiX, int uiY, int w, int h)
            {
                int y = H - uiY - h; // UI origin is top-left, texture origin is bottom-left
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                t.SetPixels(sheet.GetPixels(uiX, y, w, h));
                t.Apply(false);
                string abs = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", path));
                Directory.CreateDirectory(Path.GetDirectoryName(abs));
                File.WriteAllBytes(abs, t.EncodeToPNG());
                Object.Destroy(t);
            }
            string dir = TexRoot + "/BinLabels/";
            Crop(dir + "sign_station.png", 0, 0, 1024, 160);
            string[] cats = { "Plastic", "Metal", "Glass", "Hazardous", "GearRubber" };
            for (int i = 0; i < cats.Length; i++) Crop(dir + "label_" + cats[i] + ".png", 0, 160 + i * 128, 512, 128);
            File.WriteAllBytes(Path.Combine(TestHelpers.ShotDir, "labels_sheet.png"), sheet.EncodeToPNG());

            Object.Destroy(go);
            Object.Destroy(ps);
            rt.Release();
            Debug.Log("[MP-TEST] baked station signage");
            Assert.Pass();
        }
    }
}
#endif
