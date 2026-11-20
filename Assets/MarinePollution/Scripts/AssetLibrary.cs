#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>
    /// Builds every reusable asset (textures, materials, meshes, prefabs, data) and keeps references for the scene composer.
    /// All outputs live under Assets/MarinePollution/Generated and are rewritten in place, so GUIDs stay stable.
    /// </summary>
    public sealed partial class AssetLibrary
    {
        public readonly Dictionary<string, Material> M = new Dictionary<string, Material>();
        public readonly Dictionary<string, Texture2D> T = new Dictionary<string, Texture2D>();
        public readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        public readonly Dictionary<string, GameObject> P = new Dictionary<string, GameObject>();
        public readonly Dictionary<string, WasteType> Waste = new Dictionary<string, WasteType>();
        public ExperienceSettings Settings;
        public CodexDatabase Codex;
        public QuizBank Quiz;
        public AudioBank Audio;
        public MissionDefinition[] Missions;
        public UnityEngine.InputSystem.InputActionAsset InputActions;
        public Texture2D[] CausticFrames;
        public Cubemap Reflection;

        const string PhModels = Paths.ThirdParty + "/PolyHaven/Models";
        const string PhSurfaces = Paths.ThirdParty + "/PolyHaven/Surfaces";

        // ------------------------------------------------------------------ import configuration

        public void ConfigureImports()
        {
            AssetUtil.Log("Configuring third-party imports…");
            string abs = AssetUtil.AbsolutePath(Paths.ThirdParty);
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string f in Directory.GetFiles(abs, "*.fbx", SearchOption.AllDirectories))
                {
                    string ap = ToAssetPath(f);
                    if (ap.Contains("/KevinIglesias/")) continue; // the humanoid diver body is configured by BuildDiver
                    var imp = AssetImporter.GetAtPath(ap) as ModelImporter;
                    if (imp == null) continue;
                    bool dirty = imp.materialImportMode != ModelImporterMaterialImportMode.None || !imp.isReadable || !imp.bakeAxisConversion;
                    imp.materialImportMode = ModelImporterMaterialImportMode.None;
                    imp.isReadable = true;
                    imp.importCameras = false;
                    imp.importLights = false;
                    imp.importVisibility = false;
                    imp.animationType = ModelImporterAnimationType.None;
                    imp.meshCompression = ModelImporterMeshCompression.Off;
                    imp.bakeAxisConversion = true;
                    imp.useFileScale = true;
                    if (dirty) imp.SaveAndReimport();
                }
                foreach (string f in Directory.GetFiles(abs, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".png" && ext != ".jpg") continue;
                    string ap = ToAssetPath(f);
                    string name = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                    if (ap.Contains("/Generated/")) continue;
                    if (ap.Contains("/Khronos/")) { AssetUtil.ConfigureTexture(ap, TexSettings.Linear(64)); continue; }
                    if (name.EndsWith("nor_gl")) AssetUtil.ConfigureTexture(ap, TexSettings.Normal(1024));
                    else if (name.EndsWith("arm")) { var s = TexSettings.Linear(64); s.compression = TextureImporterCompression.CompressedLQ; s.mipmaps = false; AssetUtil.ConfigureTexture(ap, s); }
                    else if (name.Contains("opacity") || name == "alpha") { var s = TexSettings.Linear(64); s.mipmaps = false; AssetUtil.ConfigureTexture(ap, s); }
                    else AssetUtil.ConfigureTexture(ap, TexSettings.Color(1024));
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        static string ToAssetPath(string abs)
        {
            abs = abs.Replace('\\', '/');
            string proj = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
            return abs.StartsWith(proj) ? abs.Substring(proj.Length + 1) : abs;
        }

        // ------------------------------------------------------------------ texture helpers

        static string FindFile(string folderAssetPath, Func<string, bool> pick)
        {
            string abs = AssetUtil.AbsolutePath(folderAssetPath);
            if (!Directory.Exists(abs)) return null;
            foreach (string f in Directory.GetFiles(abs))
            {
                if (f.EndsWith(".meta")) continue;
                string n = Path.GetFileName(f).ToLowerInvariant();
                if (pick(n)) return ToAssetPath(f);
            }
            return null;
        }

        /// <summary>Packs an AO/Roughness/Metallic texture into URP's layout: R metallic, G occlusion, A smoothness.</summary>
        Texture2D PackMohs(string armAssetPath, string outPath)
        {
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            if (existing != null) return existing;
            Texture2D arm = AssetUtil.Decode(armAssetPath, true);
            if (arm == null) { AssetUtil.Warn("ARM texture missing: " + armAssetPath); return null; }
            Color32[] px = arm.GetPixels32();
            var o = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++) o[i] = new Color32(px[i].b, px[i].r, 0, (byte)(255 - px[i].g));
            var t = new Texture2D(arm.width, arm.height, TextureFormat.RGBA32, false, true);
            t.SetPixels32(o);
            t.Apply(false);
            UnityEngine.Object.DestroyImmediate(arm);
            var s = TexSettings.Linear(1024);
            return AssetUtil.SavePng(t, outPath, s);
        }

        static Texture2D Resize(Texture2D src, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(src, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var o = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            o.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            o.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return o;
        }

        Texture2D Imported(string assetPath, TexSettings s)
        {
            AssetUtil.ConfigureTexture(assetPath, s);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        // ------------------------------------------------------------------ data + generated textures

        public void BuildSettingsAndData()
        {
            AssetUtil.Log("Creating data assets…");
            Settings = AssetUtil.Save(ScriptableObject.CreateInstance<ExperienceSettings>(), Paths.Data + "/ExperienceSettings.asset");
            Settings.name = "ExperienceSettings";

            foreach (WasteType t in ContentData.WasteTypes())
            {
                WasteType saved = AssetUtil.Save(t, Paths.Data + "/WasteTypes/" + t.id + ".asset");
                Waste[saved.id] = saved;
            }
            Missions = ContentData.Missions().Select(m => AssetUtil.Save(m, Paths.Data + "/Missions/" + m.id + ".asset")).ToArray();
            missionIds.Clear();
            foreach (MissionDefinition m in Missions) missionIds.Add(m.id);
            Quiz = AssetUtil.Save(ContentData.Quiz(), Paths.Data + "/QuizBank.asset");
            var cdb = ScriptableObject.CreateInstance<CodexDatabase>();
            cdb.name = "CodexDatabase";
            Codex = AssetUtil.Save(cdb, Paths.Data + "/CodexDatabase.asset");
            Codex.topics = ContentData.CodexTopics();
            EditorUtility.SetDirty(Codex);
        }

        readonly List<string> missionIds = new List<string>();

        /// <summary>Creating a scene unloads unreferenced ScriptableObjects; reload every data asset by path.</summary>
        public void RestoreReferences()
        {
            T Load<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path);
            Settings = Load<ExperienceSettings>(Paths.Data + "/ExperienceSettings.asset");
            Codex = Load<CodexDatabase>(Paths.Data + "/CodexDatabase.asset");
            Quiz = Load<QuizBank>(Paths.Data + "/QuizBank.asset");
            Audio = Load<AudioBank>(Paths.Data + "/AudioBank.asset");
            InputActions = Load<UnityEngine.InputSystem.InputActionAsset>(Paths.Input + "/MarinePollution.inputactions");
            foreach (string id in new List<string>(Waste.Keys)) Waste[id] = Load<WasteType>(Paths.Data + "/WasteTypes/" + id + ".asset");
            Missions = missionIds.ConvertAll(id => Load<MissionDefinition>(Paths.Data + "/Missions/" + id + ".asset")).ToArray();
        }

        public void BuildGeneratedTextures()
        {
            AssetUtil.Log("Generating procedural textures…");
            AssetDatabase.StartAssetEditing();
            var frames = ProceduralTextures.CausticFrames(32, 256);
            for (int i = 0; i < frames.Count; i++) AssetUtil.WriteBytes(Paths.Textures + "/Caustics/caustic_" + i.ToString("00") + ".png", frames[i].EncodeToPNG());
            AssetDatabase.StopAssetEditing();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var list = new List<Texture2D>();
            for (int i = 0; i < frames.Count; i++)
                list.Add(Imported(Paths.Textures + "/Caustics/caustic_" + i.ToString("00") + ".png", TexSettings.Cookie(256)));
            CausticFrames = list.ToArray();

            T["water_normal"] = AssetUtil.SavePng(ProceduralTextures.WaterNormal(512), Paths.Textures + "/water_normal.png", TexSettings.Normal(512));
            T["noise"] = AssetUtil.SavePng(ProceduralTextures.NoiseTile(256, 6, 3), Paths.Textures + "/noise_tile.png", TexSettings.Linear(256));
            T["soft"] = AssetUtil.SavePng(ProceduralTextures.SoftSprite(), Paths.Textures + "/Sprites/soft.png", TexSettings.Sprite(128));
            T["bubble"] = AssetUtil.SavePng(ProceduralTextures.BubbleSprite(), Paths.Textures + "/Sprites/bubble.png", TexSettings.Sprite(128));
            T["puff"] = AssetUtil.SavePng(ProceduralTextures.PuffSprite(128, 3), Paths.Textures + "/Sprites/puff.png", TexSettings.Sprite(128));
            T["plume"] = AssetUtil.SavePng(ProceduralTextures.PuffSprite(128, 9), Paths.Textures + "/Sprites/plume.png", TexSettings.Sprite(128));
            T["beam"] = AssetUtil.SavePng(ProceduralTextures.BeamSprite(), Paths.Textures + "/Sprites/beam.png", TexSettings.Sprite(64));

            var sc = TexSettings.Color(512);
            T["skin_chromis"] = AssetUtil.SavePng(ProceduralTextures.FishSkin(new Color(0.05f, 0.22f, 0.7f), new Color(0.15f, 0.55f, 0.9f), new Color(0.65f, 0.85f, 1f), new Color(1f, 0.82f, 0.18f), new Color(0.02f, 0.08f, 0.35f), 0.72f), Paths.Textures + "/Skins/chromis.png", sc);
            T["skin_bait"] = AssetUtil.SavePng(ProceduralTextures.FishSkin(new Color(0.22f, 0.32f, 0.42f), new Color(0.78f, 0.86f, 0.92f), new Color(0.97f, 0.98f, 1f), new Color(0.6f, 0.68f, 0.74f), null, 0.5f, true), Paths.Textures + "/Skins/baitfish.png", sc);
            T["turtle_shell"] = AssetUtil.SavePng(ProceduralTextures.TurtleShell(), Paths.Textures + "/Skins/turtle_shell.png", TexSettings.Color(512));
            T["turtle_skin"] = AssetUtil.SavePng(ProceduralTextures.TurtleSkin(), Paths.Textures + "/Skins/turtle_skin.png", TexSettings.Color(256));
            T["coral_detail"] = AssetUtil.SavePng(ProceduralTextures.CoralDetail(), Paths.Textures + "/Skins/coral_detail.png", TexSettings.Color(256));
            T["blade"] = AssetUtil.SavePng(ProceduralTextures.BladeTexture(), Paths.Textures + "/Skins/blade.png", TexSettings.Color(128));
            T["label_pet"] = AssetUtil.SavePng(ProceduralTextures.PetLabel(new Color(0.1f, 0.5f, 0.78f), new Color(0.92f, 0.96f, 0.98f)), Paths.Textures + "/Skins/label_pet.png", TexSettings.Color(256));
            T["can_skin"] = AssetUtil.SavePng(ProceduralTextures.CanSkin(new Color(0.78f, 0.1f, 0.12f), new Color(0.92f, 0.92f, 0.92f)), Paths.Textures + "/Skins/can.png", TexSettings.Color(256));
            T["label_beer"] = AssetUtil.SavePng(ProceduralTextures.BeerLabel(), Paths.Textures + "/Skins/label_beer.png", TexSettings.Color(128));
            T["rope"] = AssetUtil.SavePng(ProceduralTextures.RopeTexture(), Paths.Textures + "/Skins/rope.png", TexSettings.Color(64));
            T["foam"] = AssetUtil.SavePng(ProceduralTextures.FoamGrain(), Paths.Textures + "/Skins/foam.png", TexSettings.Color(256));
            T["grating"] = AssetUtil.SavePng(ProceduralTextures.Grating(), Paths.Textures + "/Skins/grating.png", TexSettings.Color(256));
            T["rock_tint"] = AssetUtil.SavePng(ProceduralTextures.RockTint(), Paths.Textures + "/Skins/rock_tint.png", TexSettings.Color(256));

            Reflection = AssetUtil.Save(ProceduralTextures.UnderwaterCubemap(64), Paths.Textures + "/underwater_reflection.cubemap");
        }

        /// <summary>Fish scan: downsample the 2k source textures and pack ORM into URP's mask layout.</summary>
        void BuildBarramundiTextures()
        {
            string dir = Paths.ThirdParty + "/Khronos/BarramundiFish";
            Texture2D albedo = AssetUtil.Decode(dir + "/barramundi_albedo.png", true);
            Texture2D orm = AssetUtil.Decode(dir + "/barramundi_orm.png", true);
            Texture2D normal = AssetUtil.Decode(dir + "/barramundi_normal.png", true);
            if (albedo == null || orm == null || normal == null) { AssetUtil.Warn("Barramundi textures missing"); return; }
            T["fish_barra_albedo"] = AssetUtil.SavePng(Resize(albedo, 1024, 1024), Paths.Textures + "/Skins/barramundi_albedo.png", TexSettings.Color(1024));
            T["fish_barra_normal"] = AssetUtil.SavePng(Resize(normal, 1024, 1024), Paths.Textures + "/Skins/barramundi_normal.png", TexSettings.Normal(1024));
            Texture2D small = Resize(orm, 512, 512);
            Color32[] px = small.GetPixels32();
            var o = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++) o[i] = new Color32(px[i].b, px[i].r, 0, (byte)(255 - px[i].g));
            small.SetPixels32(o);
            small.Apply(false);
            T["fish_barra_mask"] = AssetUtil.SavePng(small, Paths.Textures + "/Skins/barramundi_mask.png", TexSettings.Linear(512));
        }

        // ------------------------------------------------------------------ materials

        public void BuildMaterials()
        {
            AssetUtil.Log("Creating materials…");
            BuildBarramundiTextures();

            // Poly Haven props ------------------------------------------------
            string[] props = { "old_tyre", "Barrel_02", "can_rusted", "bleach_bottle", "multi_cleaner_bottle", "plastic_jerrycan", "metal_jerrycan_green",
                "trashbag", "rubber_duck_toy", "oil_tin", "cleaner_tin_01", "rusted_wheel_rim_01", "lifebuoy", "lambis_shell", "rock_09", "rock_07" };
            foreach (string id in props) PhMaterial(id, null);
            PhMaterial("Barrel_01", "explosive");
            PhMaterial("Barrel_01", "oxide_green");
            PhMaterial("ocean_buoy", null, true);
            PhCrateMaterial();

            // Litter (procedural) -------------------------------------------
            M["pet"] = Mats.TranslucentMat("M_PET", new Color(0.72f, 0.88f, 0.95f, 0.30f), 0.95f, 3f, 0.85f, translucency: 0.35f, translucencyColor: new Color(0.5f, 0.85f, 1f));
            M["pet_cap"] = Mats.LitOpaque("M_PET_Cap", new Color(0.08f, 0.42f, 0.85f), 0f, 0.6f);
            M["pet_label"] = Mats.LitOpaque("M_PET_Label", Color.white, 0f, 0.35f, T["label_pet"]);
            M["can"] = Mats.LitOpaque("M_Can", Color.white, 1f, 0.62f, T["can_skin"]);
            M["glass"] = Mats.TranslucentMat("M_Glass", new Color(0.5f, 0.3f, 0.09f, 0.5f), 0.97f, 4f, 0.9f, translucency: 0.8f, translucencyColor: new Color(1f, 0.7f, 0.25f));
            M["beer_label"] = Mats.LitOpaque("M_BeerLabel", Color.white, 0f, 0.3f, T["label_beer"]);
            M["bag_clear"] = Mats.TranslucentMat("M_Bag_Clear", new Color(0.92f, 0.96f, 1f, 0.22f), 0.9f, 2.5f, 0.7f, "Flutter", 0.012f, 1.6f, 7f);
            M["bag_blue"] = Mats.TranslucentMat("M_Bag_Blue", new Color(0.13f, 0.4f, 0.85f, 0.55f), 0.8f, 2.5f, 0.6f, "Flutter", 0.012f, 1.5f, 7f);
            M["sixpack"] = Mats.TranslucentMat("M_SixPack", new Color(0.82f, 0.92f, 1f, 0.45f), 0.9f, 2f, 0.7f);
            M["cup"] = Mats.LitOpaque("M_Cup", new Color(0.78f, 0.12f, 0.1f), 0f, 0.55f);
            M["bucket"] = Mats.LitOpaque("M_Bucket", new Color(0.95f, 0.5f, 0.1f), 0f, 0.45f);
            M["foam"] = Mats.LitOpaque("M_Foam", Color.white, 0f, 0.08f, T["foam"]);
            M["rope"] = Mats.LitOpaque("M_Rope", Color.white, 0f, 0.18f, T["rope"]);
            M["net_remnant"] = Mats.LitOpaque("M_NetRemnant", new Color(0.5f, 0.66f, 0.55f), 0f, 0.3f);
            M["butts"] = Mats.LitOpaque("M_Butts", new Color(0.92f, 0.86f, 0.7f), 0f, 0.2f);
            M["outline"] = SaveShaderMat("M_Outline", "OceanDiscovery/Outline", m =>
            {
                m.SetColor("_OutlineColor", new Color(0.35f, 1f, 0.9f, 0.95f));
                m.SetFloat("_Thickness", 0.004f);
                m.SetFloat("_ThicknessPerMeter", 0.0022f);
            });

            // Structures ------------------------------------------------------
            M["frame"] = Mats.LitOpaque("M_StationFrame", new Color(0.52f, 0.57f, 0.6f), 0.85f, 0.45f);
            M["grating"] = Mats.LitOpaque("M_StationGrate", Color.white, 0.6f, 0.4f, T["grating"], tiling: new Vector2(1f, 1f));
            foreach (BinCategory c in Enum.GetValues(typeof(BinCategory)))
            {
                Color col = c.ColorValue();
                M["bin_" + c] = Mats.LitOpaque("M_Bin_" + c, col * 0.85f, 0.2f, 0.45f, emission: col * 0.25f);
            }
            M["bin_fill"] = Mats.LitOpaque("M_BinFill", new Color(0.3f, 0.34f, 0.36f), 0f, 0.2f);
            M["balloon"] = Mats.LitOpaque("M_LiftBag", new Color(1f, 0.45f, 0.08f), 0f, 0.5f);
            M["rope_line"] = Mats.LitOpaque("M_LineWhite", new Color(0.85f, 0.85f, 0.8f), 0f, 0.2f);
            M["lamp"] = Mats.LitOpaque("M_StationLamp", new Color(0.9f, 1f, 1f), 0f, 0.6f, emission: new Color(0.9f, 1f, 1f) * 2f);

            // Terrain & rocks --------------------------------------------------
            Texture2D rockD = Imported(PhSurfaces + "/aerial_rocks_02/Diffuse.jpg", TexSettings.Color(1024));
            Texture2D rockN = Imported(PhSurfaces + "/aerial_rocks_02/nor_gl.png", TexSettings.Normal(1024));
            M["rock_proc"] = Mats.LitOpaque("M_Rock", new Color(0.62f, 0.66f, 0.68f), 0f, 0.16f, rockD, rockN, normalScale: 1.2f);
            M["rock_mossy"] = Mats.LitOpaque("M_RockAlgae", new Color(0.42f, 0.55f, 0.36f), 0f, 0.12f, rockD, rockN, normalScale: 1.2f);

            // Life ----------------------------------------------------------------
            Material coralBase(string name, Color c, Color dead, Color trans) =>
                Mats.OrganicMat(name, c, T["coral_detail"], 0.28f, 0f, "Sway", 0.05f, 0.9f, 1f, 2.5f, dead, 0.5f, 0.45f, trans);
            M["coral_branch"] = coralBase("M_Coral_Branch", new Color(0.96f, 0.5f, 0.38f), new Color(0.93f, 0.9f, 0.86f), new Color(1f, 0.6f, 0.45f));
            M["coral_branch2"] = coralBase("M_Coral_BranchViolet", new Color(0.72f, 0.42f, 0.88f), new Color(0.92f, 0.9f, 0.88f), new Color(0.8f, 0.5f, 1f));
            M["coral_brain"] = coralBase("M_Coral_Brain", new Color(0.78f, 0.74f, 0.3f), new Color(0.92f, 0.9f, 0.84f), new Color(0.9f, 0.85f, 0.4f));
            M["coral_table"] = coralBase("M_Coral_Table", new Color(0.5f, 0.52f, 0.9f), new Color(0.93f, 0.92f, 0.9f), new Color(0.6f, 0.65f, 1f));
            M["seagrass"] = Mats.OrganicMat("M_Seagrass", new Color(0.34f, 0.64f, 0.22f), T["blade"], 0.3f, 0f, "Sway", 0.14f, 1.2f, 1f, 3f,
                new Color(0.4f, 0.3f, 0.16f), 0.7f, 0.7f, new Color(0.6f, 0.95f, 0.3f), doubleSided: true);
            M["kelp"] = Mats.OrganicMat("M_Kelp", new Color(0.55f, 0.5f, 0.16f), T["blade"], 0.35f, 0f, "Sway", 0.55f, 0.7f, 1f, 0.45f,
                new Color(0.34f, 0.27f, 0.14f), 0.7f, 0.8f, new Color(0.9f, 0.85f, 0.25f), doubleSided: true);
            M["fish_chromis"] = Mats.OrganicMat("M_Fish_Chromis", Color.white, T["skin_chromis"], 0.6f, 0f, "Swim", 0.085f, 3.0f, 1f, 0.9f,
                new Color(0.55f, 0.55f, 0.58f), 0.5f, doubleSided: true);
            M["fish_bait"] = Mats.OrganicMat("M_Fish_Baitfish", Color.white, T["skin_bait"], 0.75f, 0.1f, "Swim", 0.09f, 3.6f, 1f, 1.0f,
                new Color(0.5f, 0.52f, 0.55f), 0.5f, doubleSided: true);
            M["fish_barra"] = Mats.OrganicMat("M_Fish_Barramundi", Color.white, T["fish_barra_albedo"], 0.5f, 0f, "Swim", 0.06f, 1.5f, 1f, 1.1f,
                new Color(0.5f, 0.5f, 0.5f), 0.55f, normal: T["fish_barra_normal"], mask: T["fish_barra_mask"], doubleSided: true);
            M["jelly"] = Mats.TranslucentMat("M_Jellyfish", new Color(0.78f, 0.62f, 1f, 0.38f), 0.9f, 2f, 0.7f, "Flutter", 0.035f, 1.3f, 3f,
                translucencyColor: new Color(0.7f, 0.5f, 1f), translucency: 1.2f, emission: new Color(0.16f, 0.07f, 0.28f));
            M["turtle_shell"] = Mats.LitOpaque("M_Turtle_Shell", Color.white, 0f, 0.38f, T["turtle_shell"]);
            M["turtle_skin"] = Mats.LitOpaque("M_Turtle_Skin", Color.white, 0f, 0.28f, T["turtle_skin"]);
            M["eye"] = Mats.LitOpaque("M_Eye", new Color(0.02f, 0.02f, 0.03f), 0f, 0.9f);
            M["net"] = Mats.LitOpaque("M_GhostNet", new Color(0.42f, 0.56f, 0.46f), 0f, 0.3f);
            M["net_rope"] = Mats.LitOpaque("M_NetRope", new Color(0.8f, 0.72f, 0.5f), 0f, 0.2f, T["rope"]);
            M["net_float"] = Mats.LitOpaque("M_NetFloat", new Color(0.9f, 0.35f, 0.1f), 0f, 0.4f);

            // Effects ----------------------------------------------------------
            M["water"] = SaveShaderMat("M_WaterSurface", "OceanDiscovery/WaterSurface", m => m.SetTexture("_DetailNormal", T["water_normal"]));
            M["shaft"] = SaveShaderMat("M_LightShaft", "OceanDiscovery/LightShaft", m =>
            {
                m.SetTexture("_NoiseTex", T["noise"]);
                m.SetColor("_Color", new Color(0.55f, 0.92f, 1f));
                m.SetFloat("_Intensity", 0.34f);
            });
            M["oil"] = SaveShaderMat("M_OilSlick", "OceanDiscovery/OilSlick", m =>
            {
                m.SetTexture("_NoiseTex", T["noise"]);
                m.SetFloat("_Cull", 2f);        // back faces culled: the film seen from the air
                m.SetFloat("_YOffset", 0.012f);
            });
            M["oil_under"] = SaveShaderMat("M_OilSlickUnder", "OceanDiscovery/OilSlick", m =>
            {
                m.SetTexture("_NoiseTex", T["noise"]);
                m.SetFloat("_Cull", 1f);        // front faces culled: the film seen from underwater, in front of the water's underside
                m.SetFloat("_YOffset", -0.07f);
            });
            M["ps_snow"] = Mats.ParticleMat("M_Snow", T["soft"], new Color(0.8f, 0.95f, 1f, 0.55f), true, 0.3f);
            M["ps_bubble"] = Mats.ParticleMat("M_Bubble", T["bubble"], new Color(1f, 1f, 1f, 0.9f), false, 0.15f, 0.2f);
            M["ps_puff"] = Mats.ParticleMat("M_Puff", T["puff"], new Color(0.85f, 0.95f, 1f, 0.5f), false, 0.8f, 0.7f);
            M["ps_plume"] = Mats.ParticleMat("M_ToxicPlume", T["plume"], new Color(0.52f, 0.62f, 0.2f, 0.34f), false, 1.2f, 0.4f);
            M["ps_drop"] = Mats.ParticleMat("M_OilDrop", T["soft"], new Color(0.05f, 0.04f, 0.03f, 0.95f), false, 0.1f, 0.2f);
            M["ps_absorb"] = Mats.ParticleMat("M_Absorb", T["puff"], new Color(1f, 0.7f, 0.25f, 0.5f), true, 0.3f);
            M["ps_spark"] = Mats.ParticleMat("M_Spark", T["soft"], new Color(0.5f, 1f, 0.9f, 0.9f), true, 0.1f);
            M["ps_red"] = Mats.ParticleMat("M_SparkRed", T["soft"], new Color(1f, 0.35f, 0.25f, 0.9f), true, 0.1f);
            M["beam"] = Mats.ParticleMat("M_Beam", T["beam"], new Color(1f, 1f, 1f, 0.9f), true, 0.05f);
        }

        Material SaveShaderMat(string name, string shader, Action<Material> setup)
        {
            var m = new Material(Shader.Find(shader)) { name = name };
            setup?.Invoke(m);
            return Mats.Save(m);
        }

        void PhMaterial(string id, string variant, bool emission = false)
        {
            string dir = PhModels + "/" + id + "/Textures";
            string pre = variant == null ? null : variant.ToLowerInvariant();
            bool Match(string n, string suffix, string ext) => n.EndsWith(suffix + ext) && (pre == null ? !n.StartsWith("dirty") && !n.StartsWith("diff_02") && !n.StartsWith("rusted_wheel_rim_02") : n.StartsWith(pre));
            string diff = FindFile(dir, n => (pre == null ? (n == "diffuse.jpg" || n.EndsWith("_diff.jpg") && !n.StartsWith("dirty")) : Match(n, "_diff", ".jpg")));
            string nor = FindFile(dir, n => pre == null ? (n.EndsWith("nor_gl.png") && !n.StartsWith("rusted_wheel_rim_02")) : Match(n, "_nor_gl", ".png"));
            string arm = FindFile(dir, n => pre == null ? (n.EndsWith("arm.jpg") && !n.StartsWith("dirty") && !n.StartsWith("rusted_wheel_rim_02")) : Match(n, "_arm", ".jpg"));
            string key = variant == null ? id : id + "_" + variant;
            if (diff == null) { AssetUtil.Warn("No diffuse for " + key); return; }
            Texture2D d = Imported(diff, TexSettings.Color(id == "rubber_duck_toy" || id == "can_rusted" || id == "oil_tin" ? 512 : 1024));
            Texture2D n2 = nor != null ? Imported(nor, TexSettings.Normal(1024)) : null;
            Texture2D mohs = arm != null ? PackMohs(arm, Paths.Textures + "/Props/" + key + "_mohs.png") : null;
            Color? em = null;
            Texture2D emTex = null;
            if (emission)
            {
                string e = FindFile(dir, n => n == "emission.png");
                if (e != null) emTex = Imported(e, TexSettings.Color(512));
                em = emTex != null ? Color.white : (Color?)null;
            }
            Material mat = Mats.LitOpaque("M_" + key, Color.white, 0f, 0.4f, d, n2, mohs);
            if (emTex != null)
            {
                mat.SetTexture("_EmissionMap", emTex);
                mat.SetColor("_EmissionColor", Color.white * 1.6f);
                mat.EnableKeyword("_EMISSION");
                EditorUtility.SetDirty(mat);
            }
            M[key] = mat;
        }

        void PhCrateMaterial()
        {
            string dir = PhModels + "/plastic_crate_02/Textures";
            string diff = FindFile(dir, n => n == "diffuse.jpg");
            string op = FindFile(dir, n => n == "opacity.png");
            string nor = FindFile(dir, n => n.EndsWith("nor_gl.png"));
            string arm = FindFile(dir, n => n.EndsWith("arm.jpg"));
            if (diff == null) return;
            Texture2D d = AssetUtil.Decode(diff, false);
            Texture2D o = op != null ? AssetUtil.Decode(op, true) : null;
            if (d != null && o != null)
            {
                if (o.width != d.width) o = Resize(o, d.width, d.height);
                Color32[] dp = d.GetPixels32(), opx = o.GetPixels32();
                for (int i = 0; i < dp.Length; i++) dp[i].a = opx[i].r;
                d.SetPixels32(dp);
                d.Apply(false);
            }
            var s = TexSettings.Color(1024); s.alphaIsTransparency = true;
            Texture2D albedo = AssetUtil.SavePng(d, Paths.Textures + "/Props/plastic_crate_02_albedo.png", s);
            Texture2D n2 = nor != null ? Imported(nor, TexSettings.Normal(1024)) : null;
            Texture2D mohs = arm != null ? PackMohs(arm, Paths.Textures + "/Props/plastic_crate_02_mohs.png") : null;
            M["plastic_crate_02"] = Mats.LitCutout("M_plastic_crate_02", albedo, n2, mohs);
        }

        // ------------------------------------------------------------------ meshes (assets)

        public Mesh SaveMesh(string key, MeshBuilder b, bool recalc = false)
        {
            Mesh m = AssetUtil.Save(b.ToMesh(key, recalc), Paths.Meshes + "/" + key + ".asset");
            Meshes[key] = m;
            return m;
        }
    }
}
#endif
