#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>
    /// One-click, deterministic build of the whole experience: imports, textures, materials, prefabs, data,
    /// audio, input, UI assets and the playable scene. Safe to re-run – assets are rewritten in place.
    /// </summary>
    public static class BuildPipeline
    {
        [MenuItem("Tools/Ocean Discovery/Build Marine Pollution Experience", priority = 10)]
        public static void BuildFromMenu()
        {
            try { Run(); }
            catch (Exception e) { Debug.LogError("[MP-BUILD] FAILED: " + e); throw; }
        }

        [MenuItem("Tools/Ocean Discovery/Open Marine Pollution Scene", priority = 11)]
        public static void OpenScene()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(Paths.ScenePath);
        }

        [MenuItem("Tools/Ocean Discovery/Add Scene To Build Settings", priority = 12)]
        public static void AddSceneToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Any(sc => sc.path == Paths.ScenePath)) { Debug.Log("[MP-BUILD] Scene already in Build Settings."); return; }
            scenes.Add(new EditorBuildSettingsScene(Paths.ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[MP-BUILD] Added " + Paths.ScenePath + " to Build Settings.");
        }

        /// <summary>Batch-mode entry point: <c>Unity -batchmode -executeMethod OceanDiscovery.Pollution.EditorTools.BuildPipeline.BuildAll</c>.</summary>
        public static void BuildAll()
        {
            int code = 0;
            try { Run(); }
            catch (Exception e)
            {
                Debug.LogError("[MP-BUILD] FAILED: " + e);
                code = 1;
            }
            EditorApplication.Exit(code);
        }

        static void Run()
        {
            var sw = Stopwatch.StartNew();
            Application.logMessageReceived += OnLog;
            try
            {
                var lib = new AssetLibrary();
                lib.ConfigureImports();
                lib.BuildSettingsAndData();
                lib.BuildGeneratedTextures();
                lib.BuildMaterials();
                lib.BuildWastePrefabs();
                lib.BuildLifePrefabs();
                lib.BuildRockPrefabs();
                lib.BuildStationPrefab();
                lib.BuildSurfaceProps();
                lib.BuildDiver();
                lib.BuildBoat();
                lib.BuildXRHands();
                AudioBuilder.Build(lib);
                InputBuilder.Build(lib);
                XRInputBuilder.Build(lib);
                UiAssets.Build();
                // Creating a scene unloads unreferenced assets: persist everything first so no reference is lost.
                AssetDatabase.SaveAssets();
                FinalizeContent(lib);
                AssetDatabase.SaveAssets();
                new SceneComposer(lib).Compose();
                TuneScoring(lib);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                AssetUtil.Log($"BUILD COMPLETE in {sw.Elapsed.TotalSeconds:0.0}s");
            }
            finally { Application.logMessageReceived -= OnLog; }
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception) Console.Error.WriteLine("[MP-ERROR] " + condition);
        }

        static void FinalizeContent(AssetLibrary lib)
        {
            AssetUtil.Log("Rendering codex thumbnails…");
            var order = ContentData.WasteTypes().Select(t => t.id).ToList();
            // 1) render everything first (each render replaces the scene, which unloads script assets)
            var thumbs = new Dictionary<string, Texture2D>();
            foreach (string id in order)
                thumbs[id] = ThumbnailRenderer.Render(lib.P[id], Paths.Textures + "/Thumbs/" + id + ".png", 512, ShowAsFound);

            Texture2D Topic(string file, string prefabKey, Action<GameObject> prep = null) =>
                ThumbnailRenderer.Render(lib.P[prefabKey], Paths.Textures + "/Thumbs/" + file + ".png", 512, inst => { ShowAsFound(inst); prep?.Invoke(inst); });
            void Bleach(GameObject go)
            {
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    var m = new Material(r.sharedMaterial);
                    m.SetFloat("_Health", 0.08f);
                    r.sharedMaterial = m;
                }
            }
            var images = new Dictionary<string, Texture2D>
            {
                ["topic_leak"] = Topic("topic_leak", "leaking_drum"),
                ["topic_oil"] = Topic("topic_oil", "oil_tin"),
                ["topic_ghostnet"] = Topic("topic_ghostnet", "net_remnant"),
                ["topic_microplastics"] = Topic("topic_microplastics", "pet_bottle"),
                ["topic_bleaching"] = Topic("topic_bleaching", "coral_branch_a", Bleach),
                ["topic_turtle"] = Topic("topic_turtle", "sea_turtle"),
                ["topic_bioaccumulation"] = Topic("topic_bioaccumulation", "fish_barramundi"),
            };

            // 2) reload data assets and wire the results in
            lib.RestoreReferences();
            foreach (string id in order)
            {
                WasteType wt = lib.Waste[id];
                wt.prefab = lib.P[id];
                wt.thumbnail = thumbs[id];
                EditorUtility.SetDirty(wt);
            }
            lib.Codex.wasteTypes = order.Select(id => lib.Waste[id]).ToArray();
            foreach (CodexTopic t in lib.Codex.topics)
                if (images.TryGetValue(t.id, out Texture2D img)) t.image = img;
            EditorUtility.SetDirty(lib.Codex);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Prepares a prefab instance for a Codex picture so it shows the item as the diver finds it. Parts that only exist after
        /// something happens in play stay hidden: <see cref="LeakSource"/> hides the leaking drum's sealant clamp in Start and shows it
        /// once the leak is sealed, but a static render never runs that code. The clamp is read from LeakSource's own serialized
        /// reference, so this stays correct if the object is renamed.
        /// </summary>
        static void ShowAsFound(GameObject instance)
        {
            foreach (LeakSource leak in instance.GetComponentsInChildren<LeakSource>(true))
            {
                var clamp = new SerializedObject(leak).FindProperty("clamp")?.objectReferenceValue as GameObject;
                if (clamp != null) clamp.SetActive(false);
            }
        }

        /// <summary>
        /// Re-renders only the Codex pictures baked from the leaking drum (its debris thumbnail and the "leak" topic image), in place:
        /// no data, prefab or scene is rebuilt, and the PNGs keep their GUIDs so every reference stays valid. Rendering replaces the
        /// open scene, so unsaved changes are offered for saving first and the scene is reopened afterwards.
        /// Batch: <c>Unity -batchmode -executeMethod OceanDiscovery.Pollution.EditorTools.BuildPipeline.RerenderDrumThumbnails</c>.
        /// </summary>
        [MenuItem("Tools/Ocean Discovery/Re-render Leaking Drum Thumbnails", priority = 13)]
        public static void RerenderDrumThumbnails()
        {
            bool batch = Application.isBatchMode;
            if (!batch && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string openScene = EditorSceneManager.GetActiveScene().path;
            int code = 0;
            try
            {
                foreach (string picture in new[] { "leaking_drum", "topic_leak" })
                {
                    // every render replaces the scene and unloads unreferenced assets, so the drum is loaded again each time
                    var type = AssetDatabase.LoadAssetAtPath<WasteType>(Paths.Data + "/WasteTypes/leaking_drum.asset");
                    if (type == null || type.prefab == null) throw new InvalidOperationException("Leaking drum data or prefab missing: run the full build once.");
                    ThumbnailRenderer.Render(type.prefab, Paths.Textures + "/Thumbs/" + picture + ".png", 512, ShowAsFound);
                }
                AssetDatabase.SaveAssets();
                AssetUtil.Log("Re-rendered the leaking drum thumbnails (leaking_drum.png, topic_leak.png).");
            }
            catch (Exception e)
            {
                Debug.LogError("[MP-BUILD] Thumbnail re-render FAILED: " + e);
                code = 1;
            }
            if (!string.IsNullOrEmpty(openScene)) EditorSceneManager.OpenScene(openScene);
            if (batch) EditorApplication.Exit(code);
        }

        /// <summary>Sets the rank thresholds from the content that actually exists in the scene.</summary>
        static void TuneScoring(AssetLibrary lib)
        {
            var scene = EditorSceneManager.GetActiveScene();
            int items = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
                items += root.GetComponentsInChildren<WasteItem>(true).Length;
            ExperienceSettings s = lib.Settings;
            int types = lib.Waste.Count;
            int missionBonus = lib.Missions.Sum(m => m.completionBonus);
            int max = items * (s.sortCorrectPoints + 25)
                + types * s.scanPoints
                + 3 * s.leakSealedPoints
                + 20 * 25 + s.oilFullyRemovedPoints
                + 3 * 60 + s.animalFreedPoints
                + missionBonus
                + 5 * s.quizCorrectPoints;
            s.maxPossibleScore = max;
            s.silverRankFraction = 0.45f;
            s.goldRankFraction = 0.70f;
            EditorUtility.SetDirty(s);
            AssetUtil.Log($"Scoring tuned: {items} items, max score {max}");
        }
    }
}
#endif
