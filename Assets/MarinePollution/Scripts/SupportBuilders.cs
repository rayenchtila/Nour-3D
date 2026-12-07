#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>Generates the sound files and the <see cref="AudioBank"/> that references them.</summary>
    public static class AudioBuilder
    {
        public static void Build(AssetLibrary lib)
        {
            AssetUtil.Log("Synthesising audio…");
            var clips = new Dictionary<string, AudioClip>();
            AssetDatabase.StartAssetEditing();
            void W(string key, float[] data) => ProceduralAudio.WriteWav(Paths.Audio + "/" + key + ".wav", data);
            W("ambience", ProceduralAudio.Ambience());
            W("surface", ProceduralAudio.SurfaceLoop());
            W("breath", ProceduralAudio.BreathLoop());
            W("scan_loop", ProceduralAudio.ScanLoop());
            W("skim_loop", ProceduralAudio.SkimLoop());
            W("seal_loop", ProceduralAudio.SealLoop());
            W("cut_loop", ProceduralAudio.CutLoop());
            W("grab", ProceduralAudio.Grab());
            W("drop", ProceduralAudio.Drop());
            W("sort_ok", ProceduralAudio.SortOk());
            W("sort_bad", ProceduralAudio.SortBad());
            W("scan_done", ProceduralAudio.ScanDone());
            W("seal_done", ProceduralAudio.SealDone());
            W("net_cut", ProceduralAudio.NetCut());
            W("turtle_free", ProceduralAudio.TurtleFree());
            W("mission_start", ProceduralAudio.MissionStart());
            W("mission_done", ProceduralAudio.MissionDone());
            W("dive_start", ProceduralAudio.DiveStart());
            W("splash", ProceduralAudio.Splash());
            W("tool_switch", ProceduralAudio.ToolSwitch());
            W("ui_click", ProceduralAudio.UiClick());
            W("ui_hover", ProceduralAudio.UiHover());
            W("quiz_right", ProceduralAudio.QuizRight());
            W("quiz_wrong", ProceduralAudio.QuizWrong());
            AssetDatabase.StopAssetEditing();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string[] loops = { "ambience", "surface", "breath", "scan_loop", "skim_loop", "seal_loop", "cut_loop" };
            foreach (string key in new[] { "ambience", "surface", "breath", "scan_loop", "skim_loop", "seal_loop", "cut_loop", "grab", "drop", "sort_ok", "sort_bad", "scan_done", "seal_done", "net_cut", "turtle_free", "mission_start", "mission_done", "dive_start", "splash", "tool_switch", "ui_click", "ui_hover", "quiz_right", "quiz_wrong" })
            {
                string path = Paths.Audio + "/" + key + ".wav";
                var imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp != null)
                {
                    bool isLoop = Array.IndexOf(loops, key) >= 0;
                    var s = imp.defaultSampleSettings;
                    s.loadType = isLoop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                    s.compressionFormat = isLoop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                    s.quality = 0.7f;
                    imp.defaultSampleSettings = s;
                    imp.forceToMono = true;
                    imp.loadInBackground = false;
                    imp.SaveAndReimport();
                }
                clips[key] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }

            SfxEntry E(string key, float vol, float pitch, float spatial) => new SfxEntry { key = key, clips = new[] { clips[key] }, volume = vol, pitchVariation = pitch, spatialBlend = spatial };
            var bank = ScriptableObject.CreateInstance<AudioBank>();
            bank.name = "AudioBank";
            bank.sfx = new[]
            {
                E("grab", 0.9f, 0.08f, 0.85f), E("drop", 0.9f, 0.1f, 0.85f), E("sort_ok", 0.8f, 0.03f, 0.6f), E("sort_bad", 0.8f, 0.03f, 0.6f),
                E("scan_done", 0.7f, 0f, 0f), E("seal_done", 0.9f, 0.03f, 0.7f), E("net_cut", 0.9f, 0.06f, 0.8f), E("turtle_free", 0.8f, 0f, 0.4f),
                E("mission_start", 0.65f, 0f, 0f), E("mission_done", 0.75f, 0f, 0f), E("dive_start", 0.8f, 0f, 0f), E("splash", 1f, 0.07f, 0.85f), E("tool_switch", 0.6f, 0.05f, 0f),
                E("ui_click", 0.6f, 0.02f, 0f), E("ui_hover", 0.35f, 0.02f, 0f), E("quiz_right", 0.7f, 0f, 0f), E("quiz_wrong", 0.7f, 0f, 0f),
            };
            bank.ambientLoop = clips["ambience"]; bank.surfaceLoop = clips["surface"]; bank.breathLoop = clips["breath"];
            bank.scanLoop = clips["scan_loop"]; bank.skimLoop = clips["skim_loop"]; bank.sealLoop = clips["seal_loop"]; bank.cutLoop = clips["cut_loop"];
            lib.Audio = AssetUtil.Save(bank, Paths.Data + "/AudioBank.asset");
        }
    }

    /// <summary>Builds the project-local Input Actions asset (keyboard + mouse, gamepad and XR controllers).</summary>
    public static class InputBuilder
    {
        public static void Build(AssetLibrary lib)
        {
            AssetUtil.Log("Creating input actions…");
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "MarinePollutionInput";
            InputActionMap map = asset.AddActionMap("Diver");
            const string kb = "Keyboard&Mouse", gp = "Gamepad", xr = "XR";

            InputAction Btn(string name) => map.AddAction(name, InputActionType.Button);

            var move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w", kb).With("Down", "<Keyboard>/s", kb).With("Left", "<Keyboard>/a", kb).With("Right", "<Keyboard>/d", kb);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow", kb).With("Down", "<Keyboard>/downArrow", kb).With("Left", "<Keyboard>/leftArrow", kb).With("Right", "<Keyboard>/rightArrow", kb);
            move.AddBinding("<Gamepad>/leftStick", groups: gp);
            move.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}", groups: xr);

            var lookMouse = map.AddAction("LookMouse", InputActionType.Value, expectedControlLayout: "Vector2");
            lookMouse.AddBinding("<Mouse>/delta", groups: kb);
            var lookStick = map.AddAction("LookStick", InputActionType.Value, expectedControlLayout: "Vector2");
            lookStick.AddBinding("<Gamepad>/rightStick", groups: gp);

            var vertical = map.AddAction("Vertical", InputActionType.Value, expectedControlLayout: "Axis");
            vertical.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftCtrl", kb).With("Positive", "<Keyboard>/space", kb);
            vertical.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/c", kb).With("Positive", "<Keyboard>/e", kb);
            vertical.AddCompositeBinding("1DAxis").With("Negative", "<Gamepad>/leftShoulder", gp).With("Positive", "<Gamepad>/rightShoulder", gp);
            vertical.AddBinding("<XRController>{RightHand}/{Primary2DAxis}/y", groups: xr);

            Btn("Boost").AddBinding("<Keyboard>/leftShift", groups: kb);
            map.FindAction("Boost").AddBinding("<Gamepad>/leftStickPress", groups: gp);
            map.FindAction("Boost").AddBinding("<XRController>{LeftHand}/{Primary2DAxisClick}", groups: xr);   // VR: grips grab, so boost is the left stick click

            var use = Btn("Use");
            use.AddBinding("<Mouse>/leftButton", groups: kb); use.AddBinding("<Gamepad>/rightTrigger", groups: gp); use.AddBinding("<XRController>{RightHand}/{TriggerButton}", groups: xr);
            var scan = Btn("Scan");
            scan.AddBinding("<Mouse>/rightButton", groups: kb); scan.AddBinding("<Gamepad>/leftTrigger", groups: gp); scan.AddBinding("<XRController>{LeftHand}/{TriggerButton}", groups: xr);
            var release = Btn("Release");   // VR: no binding, a hand lets go when the grip is released
            release.AddBinding("<Keyboard>/g", groups: kb); release.AddBinding("<Gamepad>/buttonWest", groups: gp);

            var next = Btn("ToolNext");
            next.AddBinding("<Mouse>/scroll/up", groups: kb); next.AddBinding("<Keyboard>/rightBracket", groups: kb); next.AddBinding("<Gamepad>/dpad/right", groups: gp);
            next.AddBinding("<XRController>{RightHand}/{SecondaryButton}", groups: xr);   // VR: B
            var prev = Btn("ToolPrev");
            prev.AddBinding("<Mouse>/scroll/down", groups: kb); prev.AddBinding("<Keyboard>/leftBracket", groups: kb); prev.AddBinding("<Gamepad>/dpad/left", groups: gp);
            for (int i = 1; i <= 4; i++) Btn("Tool" + i).AddBinding("<Keyboard>/" + i, groups: kb);

            var torch = Btn("Torch"); torch.AddBinding("<Keyboard>/f", groups: kb); torch.AddBinding("<Gamepad>/dpad/up", groups: gp);
            torch.AddBinding("<XRController>{LeftHand}/{PrimaryButton}", groups: xr);   // VR: X
            var codex = Btn("Codex"); codex.AddBinding("<Keyboard>/tab", groups: kb); codex.AddBinding("<Gamepad>/select", groups: gp); codex.AddBinding("<XRController>{LeftHand}/{SecondaryButton}", groups: xr);
            var minimap = Btn("Map"); minimap.AddBinding("<Keyboard>/m", groups: kb); minimap.AddBinding("<Gamepad>/dpad/down", groups: gp);
            var pause = Btn("Pause"); pause.AddBinding("<Keyboard>/escape", groups: kb); pause.AddBinding("<Gamepad>/start", groups: gp); pause.AddBinding("<XRController>{LeftHand}/{MenuButton}", groups: xr);
            var confirm = Btn("Confirm"); confirm.AddBinding("<Keyboard>/enter", groups: kb); confirm.AddBinding("<Gamepad>/buttonNorth", groups: gp); confirm.AddBinding("<XRController>{RightHand}/{PrimaryButton}", groups: xr);

            string path = Paths.Input + "/MarinePollution.inputactions";
            AssetUtil.WriteText(path, asset.ToJson());
            UnityEngine.Object.DestroyImmediate(asset);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            lib.InputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
            if (lib.InputActions == null) throw new InvalidOperationException("Input actions asset failed to import");
        }
    }

    /// <summary>PanelSettings and the runtime theme for the UI Toolkit screens.</summary>
    public static class UiAssets
    {
        public static PanelSettings Panel;

        public static void Build()
        {
            AssetUtil.Log("Creating UI Toolkit panel settings…");
            string tss = Paths.UI + "/Theme/MarinePollution.tss";
            if (!File.Exists(AssetUtil.AbsolutePath(tss)))
            {
                AssetUtil.WriteText(tss, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(tss, ImportAssetOptions.ForceSynchronousImport);
            }
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(tss);
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.name = "PanelSettings_Main";
            ps.themeStyleSheet = theme;
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            ps.clearColor = false;
            ps.targetDisplay = 0;
            Panel = AssetUtil.Save(ps, Paths.UI + "/PanelSettings_Main.asset");
        }

        public static VisualTreeAsset View(string name) => AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Paths.UI + "/Views/" + name + ".uxml");
    }

    /// <summary>Renders transparent product-shot thumbnails of the prefabs for the Codex.</summary>
    public static class ThumbnailRenderer
    {
        public static Texture2D Render(GameObject prefab, string outPath, int size = 512, Action<GameObject> prepare = null)
        {
            // a throw-away empty scene; the composer creates its own afterwards
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.42f, 0.48f, 0.54f);
                RenderSettings.fog = false;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;
                foreach (var rb in inst.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
                prepare?.Invoke(inst);
                Bounds b = PrefabKit.RendererBounds(inst, r => r.gameObject.name != "Highlight");

                var lightGo = new GameObject("Key");
                lightGo.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
                var l = lightGo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 2.4f; l.shadows = LightShadows.None; l.color = new Color(1f, 0.97f, 0.92f);
                var fillGo = new GameObject("Fill");
                fillGo.transform.rotation = Quaternion.Euler(-20f, 140f, 0f);
                var f = fillGo.AddComponent<Light>(); f.type = LightType.Directional; f.intensity = 0.8f; f.shadows = LightShadows.None; f.color = new Color(0.7f, 0.85f, 1f);

                var camGo = new GameObject("Cam");
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 26f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 50f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.allowHDR = false; cam.allowMSAA = false;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;
                data.requiresDepthTexture = false; data.requiresColorTexture = false;
                float radius = b.extents.magnitude;
                float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
                camGo.transform.position = b.center - Quaternion.Euler(20f, -32f, 0f) * Vector3.forward * dist;
                camGo.transform.LookAt(b.center);

                var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                cam.targetTexture = rt;
                Texture2D Grab(Color bg)
                {
                    cam.backgroundColor = bg;
                    cam.Render();
                    var t = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
                    RenderTexture old = RenderTexture.active;
                    RenderTexture.active = rt;
                    t.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                    t.Apply(false);
                    RenderTexture.active = old;
                    return t;
                }
                Texture2D onBlack = Grab(Color.black), onWhite = Grab(Color.white);
                var outTex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
                Color32[] pb = onBlack.GetPixels32(), pw = onWhite.GetPixels32();
                var o = new Color32[pb.Length];
                for (int i = 0; i < o.Length; i++)
                {
                    float diff = ((pw[i].r - pb[i].r) + (pw[i].g - pb[i].g) + (pw[i].b - pb[i].b)) / (3f * 255f);
                    float a = Mathf.Clamp01(1f - diff);
                    if (a < 0.01f) { o[i] = new Color32(0, 0, 0, 0); continue; }
                    o[i] = new Color32((byte)Mathf.Clamp(pb[i].r / a, 0, 255), (byte)Mathf.Clamp(pb[i].g / a, 0, 255), (byte)Mathf.Clamp(pb[i].b / a, 0, 255), (byte)(a * 255f));
                }
                outTex.SetPixels32(o);
                outTex.Apply(false);
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(onBlack);
                UnityEngine.Object.DestroyImmediate(onWhite);
                var s = TexSettings.Color(512); s.alphaIsTransparency = true; s.wrap = TextureWrapMode.Clamp;
                return AssetUtil.SavePng(outTex, outPath, s);
            }
        }
    }
}
#endif
