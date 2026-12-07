using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.Tests
{
    /// <summary>Shared utilities for the play-mode tests: scene loading, waiting and offscreen screenshots.</summary>
    public static class TestHelpers
    {
        public const string ScenePath = "Assets/MarinePollution/Scenes/MarinePollution_CoralCove.unity";
        /// <summary>Where screenshots go: the MP_SHOTS environment variable, or the project's Temp folder.</summary>
        public static string ShotDir => Environment.GetEnvironmentVariable("MP_SHOTS")
            ?? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "MarinePollutionShots"));

        /// <summary>Optional hook invoked in the frame a screenshot is read back (for diagnostics).</summary>
        public static Action OnShotFrame;

        /// <summary>Set to true before <see cref="LoadScene"/> to start the scene in the over-the-shoulder view (reset after every load).</summary>
        public static bool ThirdPersonViewForNextLoad;

        /// <summary>Set to true before <see cref="LoadScene"/> to let the scene start in VR (needs virtual XR devices); every other test runs on the desktop rig.</summary>
        public static bool XRForNextLoad;

        public static IEnumerator LoadScene()
        {
            // the classic first-person view keeps the head-aimed tests exact; third-person tests ask for it explicitly
            ThirdPersonCamera.DefaultMode = ThirdPersonViewForNextLoad ? CameraViewMode.ThirdPerson : CameraViewMode.FirstPerson;
            // a headset that happens to be plugged into the test machine must not turn the desktop tests into VR tests
            XRPlayerRig.DefaultMode = XRForNextLoad ? XRPlayMode.Auto : XRPlayMode.Desktop;
#if UNITY_EDITOR
            var op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            var op = SceneManager.LoadSceneAsync("MarinePollution_CoralCove", LoadSceneMode.Single);
#endif
            Debug.Log("[MP-TEST] loading scene…");
            while (!op.isDone) yield return null;
            Debug.Log("[MP-TEST] scene loaded");
            ThirdPersonViewForNextLoad = false;
            // let Awake/Start and the first frames run
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsNotNull(ExperienceDirector.Instance, "ExperienceDirector missing from scene");
        }

        public static IEnumerator WaitSeconds(float seconds)
        {
            float t = 0f, log = 0f;
            int f0 = Time.frameCount;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                log += Time.unscaledDeltaTime;
                if (log >= 1f) { log = 0f; Debug.Log($"[MP-TEST] waiting… t={t:0.0}/{seconds:0.0}s frames={Time.frameCount - f0} dt={Time.unscaledDeltaTime * 1000f:0}ms"); }
                yield return null;
            }
        }

        public static IEnumerator WaitGameSeconds(float seconds)
        {
            float t = 0f;
            while (t < seconds) { t += Time.deltaTime; yield return null; }
        }

        public static IEnumerator WaitUntil(Func<bool> cond, float timeoutSeconds, string what)
        {
            float t = 0f;
            while (!cond())
            {
                t += Time.unscaledDeltaTime;
                if (t > timeoutSeconds) Assert.Fail("Timed out waiting for: " + what);
                yield return null;
            }
        }

        public static void Place(Vector3 position, float yaw, float pitch)
        {
            DiverController d = ExperienceDirector.Instance.Diver;
            d.Teleport(position, yaw, pitch);
        }

        public static float Ground(float x, float z)
        {
            Terrain t = Terrain.activeTerrain;
            return t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y;
        }

        // ------------------------------------------------------------------ screenshots

        static Texture2D Read(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply(false);
            RenderTexture.active = prev;
            return t;
        }

        /// <summary>Renders the main camera (and optionally the UI Toolkit panel) into textures and writes a PNG.</summary>
        public static IEnumerator Shot(string name, bool withUi = true, int w = 1600, int h = 900)
        {
            Debug.Log("[MP-TEST] shot begin " + name);
            Directory.CreateDirectory(ShotDir);
            Camera cam = Camera.main;
            Assert.IsNotNull(cam, "No main camera");
            var rtScene = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture rtUi = null;
            PanelSettings ps = null;
            if (withUi)
            {
                var doc = UnityEngine.Object.FindAnyObjectByType<UIDocument>();
                ps = doc != null ? doc.panelSettings : null;
                if (ps != null)
                {
                    // 24-bit depth also gives the target a stencil buffer, which UI Toolkit needs for rounded overflow clipping
                    rtUi = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                    ps.targetTexture = rtUi;
                    ps.clearColor = true;
                    ps.colorClearValue = new Color(0, 0, 0, 0);
                }
            }
            cam.targetTexture = rtScene;
            yield return null;
            yield return null;
            yield return null; // WaitForEndOfFrame is never evoked in batch mode

            OnShotFrame?.Invoke();
            Texture2D scene = Read(rtScene);
            Texture2D ui = rtUi != null ? Read(rtUi) : null;
            cam.targetTexture = null;
            if (ps != null) { ps.targetTexture = null; ps.clearColor = false; }

            Color32[] sp = scene.GetPixels32();
            if (ui != null)
            {
                Color32[] up = ui.GetPixels32();
                for (int i = 0; i < sp.Length; i++)
                {
                    // UI Toolkit writes premultiplied colour into the target texture
                    float a = up[i].a / 255f;
                    sp[i].r = (byte)Mathf.Clamp(up[i].r + sp[i].r * (1f - a), 0, 255);
                    sp[i].g = (byte)Mathf.Clamp(up[i].g + sp[i].g * (1f - a), 0, 255);
                    sp[i].b = (byte)Mathf.Clamp(up[i].b + sp[i].b * (1f - a), 0, 255);
                }
                UnityEngine.Object.Destroy(ui);
            }
            scene.SetPixels32(sp);
            scene.Apply(false);
            File.WriteAllBytes(Path.Combine(ShotDir, name + ".png"), scene.EncodeToPNG());
            UnityEngine.Object.Destroy(scene);
            rtScene.Release(); UnityEngine.Object.Destroy(rtScene);
            if (rtUi != null) { rtUi.Release(); UnityEngine.Object.Destroy(rtUi); }
            Debug.Log("[MP-TEST] shot " + name);
        }
    }
}
