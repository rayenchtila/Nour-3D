#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanDiscovery.Pollution.EditorTools
{
    public static class Paths
    {
        public const string Root = "Assets/MarinePollution";
        public const string Generated = Root + "/Generated";
        public const string Meshes = Generated + "/Meshes";
        public const string Materials = Generated + "/Materials";
        public const string Textures = Generated + "/Textures";
        public const string Prefabs = Generated + "/Prefabs";
        public const string Audio = Generated + "/Audio";
        public const string Terrain = Generated + "/Terrain";
        public const string Data = Root + "/Data";
        public const string ThirdParty = Root + "/ThirdParty";
        public const string Scenes = Root + "/Scenes";
        public const string UI = Root + "/UI";
        public const string Input = Root + "/Input";
        public const string Shaders = Root + "/Shaders";
        public const string ScenePath = Scenes + "/MarinePollution_CoralCove.unity";
    }

    public struct TexSettings
    {
        public bool sRGB;
        public TextureImporterType type;
        public bool mipmaps;
        public int maxSize;
        public TextureWrapMode wrap;
        public FilterMode filter;
        public bool alphaIsTransparency;
        public TextureImporterCompression compression;
        public int aniso;
        public bool readable;

        public static TexSettings Color(int max = 1024) => new TexSettings { sRGB = true, type = TextureImporterType.Default, mipmaps = true, maxSize = max, wrap = TextureWrapMode.Repeat, filter = FilterMode.Bilinear, compression = TextureImporterCompression.Compressed, aniso = 4 };
        public static TexSettings Linear(int max = 1024) { var t = Color(max); t.sRGB = false; return t; }
        public static TexSettings Normal(int max = 1024) { var t = Color(max); t.sRGB = false; t.type = TextureImporterType.NormalMap; return t; }
        public static TexSettings Sprite(int max = 256) { var t = Color(max); t.wrap = TextureWrapMode.Clamp; t.alphaIsTransparency = true; t.aniso = 1; return t; }
        public static TexSettings Cookie(int max = 256) { var t = Linear(max); t.type = TextureImporterType.Cookie; t.aniso = 1; return t; }
    }

    /// <summary>Asset database helpers that keep GUIDs stable across rebuilds and avoid per-asset import storms.</summary>
    public static class AssetUtil
    {
        public static void Log(string msg) => Debug.Log("[MP-BUILD] " + msg);
        public static void Warn(string msg) => Debug.LogWarning("[MP-BUILD] " + msg);

        public static void EnsureFolder(string assetFolder)
        {
            assetFolder = assetFolder.TrimEnd('/');
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            if (Directory.Exists(AbsolutePath(assetFolder))) return; // created earlier in an asset-editing batch; Unity registers it on the next refresh
            string parent = Path.GetDirectoryName(assetFolder).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetFolder));
        }

        public static string AbsolutePath(string assetPath) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath)).Replace('\\', '/');

        /// <summary>Creates the asset or overwrites the existing one in place (GUID and references stay valid).</summary>
        public static T Save<T>(T obj, string path) where T : UnityEngine.Object
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null && existing != obj)
            {
                EditorUtility.CopySerialized(obj, existing);
                EditorUtility.SetDirty(existing);
                if (obj != null && !EditorUtility.IsPersistent(obj)) UnityEngine.Object.DestroyImmediate(obj);
                return existing;
            }
            if (existing == obj && existing != null) { EditorUtility.SetDirty(existing); return existing; }
            AssetDatabase.CreateAsset(obj, path);
            return obj;
        }

        public static void WriteBytes(string assetPath, byte[] bytes)
        {
            EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            File.WriteAllBytes(AbsolutePath(assetPath), bytes);
        }

        public static void WriteText(string assetPath, string text)
        {
            EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            File.WriteAllText(AbsolutePath(assetPath), text);
        }

        /// <summary>Writes a PNG, imports it with the given settings and returns the imported texture.</summary>
        public static Texture2D SavePng(Texture2D tex, string assetPath, TexSettings settings)
        {
            WriteBytes(assetPath, tex.EncodeToPNG());
            return ImportTexture(assetPath, settings);
        }

        public static Texture2D ImportTexture(string assetPath, TexSettings s)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            ConfigureTexture(assetPath, s);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        public static void ConfigureTexture(string assetPath, TexSettings s)
        {
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) return;
            bool changed = false;
            void Set<T>(T current, T wanted, Action apply) { if (!EqualityComparer<T>.Default.Equals(current, wanted)) { apply(); changed = true; } }
            Set(imp.textureType, s.type, () => imp.textureType = s.type);
            if (s.type != TextureImporterType.NormalMap) Set(imp.sRGBTexture, s.sRGB, () => imp.sRGBTexture = s.sRGB);
            Set(imp.mipmapEnabled, s.mipmaps, () => imp.mipmapEnabled = s.mipmaps);
            Set(imp.maxTextureSize, s.maxSize, () => imp.maxTextureSize = s.maxSize);
            Set(imp.wrapMode, s.wrap, () => imp.wrapMode = s.wrap);
            Set(imp.filterMode, s.filter, () => imp.filterMode = s.filter);
            Set(imp.alphaIsTransparency, s.alphaIsTransparency, () => imp.alphaIsTransparency = s.alphaIsTransparency);
            Set(imp.textureCompression, s.compression, () => imp.textureCompression = s.compression);
            Set(imp.anisoLevel, s.aniso, () => imp.anisoLevel = s.aniso);
            Set(imp.isReadable, s.readable, () => imp.isReadable = s.readable);
            if (s.type == TextureImporterType.Cookie) { imp.textureShape = TextureImporterShape.Texture2D; }
            if (changed) imp.SaveAndReimport();
        }

        /// <summary>Decodes a PNG/JPG file from disk into a readable texture (no importer involved).</summary>
        public static Texture2D Decode(string assetPath, bool linear = true)
        {
            string abs = AbsolutePath(assetPath);
            if (!File.Exists(abs)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear);
            if (!t.LoadImage(File.ReadAllBytes(abs))) { UnityEngine.Object.DestroyImmediate(t); return null; }
            return t;
        }

        public static T[] LoadAll<T>(string assetPath) where T : UnityEngine.Object
        {
            var list = new List<T>();
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(assetPath)) if (o is T t) list.Add(t);
            return list.ToArray();
        }

        public static GameObject SavePrefab(GameObject root, string path)
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }
    }

    /// <summary>Creates materials for the project's shaders with sensible, deterministic defaults.</summary>
    public static class Mats
    {
        static Shader lit, organic, translucent;
        public static Shader Lit => lit != null ? lit : (lit = Shader.Find("Universal Render Pipeline/Lit"));
        public static Shader Organic => organic != null ? organic : (organic = Shader.Find("OceanDiscovery/Organic"));
        public static Shader Translucent => translucent != null ? translucent : (translucent = Shader.Find("OceanDiscovery/Translucent"));

        static Material Make(string name, Shader shader)
        {
            if (shader == null) throw new InvalidOperationException("Shader missing for material " + name);
            var m = new Material(shader) { name = name };
            return m;
        }

        public static Material Save(Material m) => AssetUtil.Save(m, Paths.Materials + "/" + m.name + ".mat");

        /// <summary>URP/Lit opaque material.</summary>
        public static Material LitOpaque(string name, Color color, float metallic, float smoothness,
            Texture albedo = null, Texture normal = null, Texture mohs = null, Color? emission = null, float normalScale = 1f, Vector2? tiling = null)
        {
            Material m = Make(name, Lit);
            m.SetFloat("_Surface", 0f);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (albedo != null) { m.SetTexture("_BaseMap", albedo); if (tiling.HasValue) m.SetTextureScale("_BaseMap", tiling.Value); }
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", normalScale);
                m.EnableKeyword("_NORMALMAP");
                if (tiling.HasValue) m.SetTextureScale("_BumpMap", tiling.Value);
            }
            if (mohs != null)
            {
                m.SetTexture("_MetallicGlossMap", mohs);
                m.SetTexture("_OcclusionMap", mohs);
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_Metallic", 1f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            if (emission.HasValue)
            {
                m.SetColor("_EmissionColor", emission.Value);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return Save(m);
        }

        public static Material LitCutout(string name, Texture albedoWithAlpha, Texture normal, Texture mohs, float cutoff = 0.5f)
        {
            Material m = Make(name, Lit);
            m.SetTexture("_BaseMap", albedoWithAlpha);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", cutoff);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            if (mohs != null)
            {
                m.SetTexture("_MetallicGlossMap", mohs);
                m.SetTexture("_OcclusionMap", mohs);
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_Metallic", 1f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            return Save(m);
        }

        /// <summary>OceanDiscovery/Organic: living things and fouled litter with vertex animation.</summary>
        public static Material OrganicMat(string name, Color color, Texture albedo = null, float smoothness = 0.35f, float metallic = 0f,
            string anim = "None", float amplitude = 0.1f, float speed = 1.2f, float length = 1f, float frequency = 3f,
            Color? deadColor = null, float deadKeep = 0.45f, float translucency = 0f, Color? translucencyColor = null,
            Texture normal = null, Texture mask = null, bool alphaClip = false, bool doubleSided = false, Color? emission = null)
        {
            Material m = Make(name, Organic);
            m.SetColor("_BaseColor", color);
            if (albedo != null) m.SetTexture("_BaseMap", albedo);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_UseNormal", 1f); m.EnableKeyword("_NORMALMAP"); }
            if (mask != null) { m.SetTexture("_MaskMap", mask); m.SetFloat("_UseMask", 1f); m.EnableKeyword("_MASKMAP"); m.SetFloat("_Smoothness", 1f); m.SetFloat("_Metallic", 1f); }
            if (alphaClip) { m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)RenderQueue.AlphaTest; }
            m.SetFloat("_Cull", doubleSided ? 0f : 2f);
            m.SetFloat("_Health", 1f);
            m.SetColor("_DeadColor", deadColor ?? new Color(0.93f, 0.9f, 0.85f));
            m.SetFloat("_DeadKeep", deadKeep);
            m.SetFloat("_Translucency", translucency);
            m.SetColor("_TranslucencyColor", translucencyColor ?? new Color(0.35f, 0.75f, 0.55f));
            if (emission.HasValue) m.SetColor("_EmissionColor", emission.Value);
            SetAnim(m, anim, amplitude, speed, length, frequency);
            return Save(m);
        }

        public static Material TranslucentMat(string name, Color color, float smoothness = 0.92f, float fresnelPower = 3f, float edgeAlpha = 0.8f,
            string anim = "None", float amplitude = 0.02f, float speed = 1.4f, float frequency = 6f, Texture albedo = null,
            Color? translucencyColor = null, float translucency = 0.6f, float metallic = 0f, Texture normal = null, Color? emission = null, float cull = 0f)
        {
            Material m = Make(name, Translucent);
            m.SetColor("_BaseColor", color);
            if (albedo != null) m.SetTexture("_BaseMap", albedo);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_FresnelPower", fresnelPower);
            m.SetFloat("_EdgeAlpha", edgeAlpha);
            m.SetFloat("_Translucency", translucency);
            m.SetColor("_TranslucencyColor", translucencyColor ?? new Color(0.5f, 0.8f, 1f));
            m.SetFloat("_Cull", cull);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_UseNormal", 1f); }
            if (emission.HasValue) m.SetColor("_EmissionColor", emission.Value);
            SetAnim(m, anim, amplitude, speed, 1f, frequency);
            return Save(m);
        }

        public static void SetAnim(Material m, string anim, float amplitude, float speed, float length, float frequency)
        {
            foreach (string k in new[] { "_ANIM_NONE", "_ANIM_SWAY", "_ANIM_SWIM", "_ANIM_FLUTTER" }) m.DisableKeyword(k);
            string[] names = { "None", "Sway", "Swim", "Flutter" };
            int idx = Mathf.Max(0, Array.IndexOf(names, anim));
            m.SetFloat("_Anim", idx);
            m.EnableKeyword("_ANIM_" + names[idx].ToUpperInvariant());
            m.SetFloat("_AnimAmplitude", amplitude);
            m.SetFloat("_AnimSpeed", speed);
            m.SetFloat("_AnimLength", length);
            m.SetFloat("_AnimFrequency", frequency);
        }

        /// <summary>Particle material with the project's soft particle shader.</summary>
        public static Material ParticleMat(string name, Texture sprite, Color tint, bool additive, float softDistance = 0.8f, float lightInfluence = 0.6f)
        {
            Shader s = Shader.Find("OceanDiscovery/Particle");
            Material m = Make(name, s);
            m.SetTexture("_BaseMap", sprite);
            m.SetColor("_Tint", tint);
            m.SetFloat("_Mode", additive ? 1f : 0f);
            m.SetFloat("_SrcBlend", additive ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SoftDistance", softDistance);
            m.SetFloat("_LightInfluence", lightInfluence);
            m.renderQueue = (int)RenderQueue.Transparent;
            return Save(m);
        }
    }
}
#endif
