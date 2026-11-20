#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>Authoring-time description of the dive site: key locations and the analytic seabed.</summary>
    public static class Site
    {
        public static readonly Vector2 Station = new Vector2(0f, 0f);
        public static readonly Vector2 Dump = new Vector2(-46f, 8f);
        public static readonly Vector2 Reef = new Vector2(44f, 6f);
        public static readonly Vector2 Leak = new Vector2(-14f, 46f);
        public static readonly Vector2 Net = new Vector2(30f, -40f);
        public static readonly Vector2 Kelp = new Vector2(60f, 38f);
        public static readonly Vector2 Meadow = new Vector2(-34f, -16f);
        public static readonly Vector2 OilCenter = new Vector2(-18f, 52f);

        public static float Dist(float x, float z, Vector2 c) => Mathf.Sqrt((x - c.x) * (x - c.x) + (z - c.y) * (z - c.y));
        /// <summary>1 inside <paramref name="inner"/>, 0 beyond <paramref name="outer"/>, smooth in between.</summary>
        public static float Falloff(float d, float inner, float outer) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, outer, d));

        public static float ReefMask(float x, float z) => Falloff(Dist(x, z, Reef), 12f, 38f);

        public static float SeabedY(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float y = -12.2f + 0.018f * z;
            y += (Noise.Fbm(x * 0.016f + 12.3f, z * 0.016f + 4.1f, 4) - 0.5f) * 5.0f;
            y += (Noise.Fbm(x * 0.09f + 3.3f, z * 0.09f + 9.9f, 3) - 0.5f) * 0.9f;
            y += (Noise.Fbm(x * 0.35f, z * 0.35f, 2) - 0.5f) * 0.16f;

            y = Mathf.Lerp(y, -10.0f, Falloff(Dist(x, z, Station), 11f, 26f));
            y = Mathf.Lerp(y, -9.6f, Falloff(Dist(x, z, Leak), 11f, 27f));
            y = Mathf.Lerp(y, -14.2f, Falloff(Dist(x, z, Dump), 16f, 36f) * 0.85f);
            y = Mathf.Lerp(y, -15.2f, Falloff(Dist(x, z, Net), 9f, 24f));
            y = Mathf.Lerp(y, -12.4f, Falloff(Dist(x, z, Meadow), 12f, 28f) * 0.8f);

            float rm = ReefMask(x, z);
            float ridge = Noise.Ridged(x * 0.05f + 7f, z * 0.05f + 3f, 4);
            y += rm * (1.0f + 3.4f * ridge);

            float kelpSlope = Falloff(Dist(x, z, Kelp), 8f, 26f);
            y = Mathf.Lerp(y, -11.5f, kelpSlope * 0.6f);

            // Enclosing shelf (rises to just below the surface) with a deep drop-off to the south.
            float south = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.85f, -z / Mathf.Max(r, 1e-3f)));
            float edgeUp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(84f, 126f, r)) * (1f - south);
            y = Mathf.Lerp(y, -0.8f, edgeUp);
            float drop = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(78f, 122f, r)) * south;
            y -= drop * 27f;
            return Mathf.Clamp(y, -41f, -0.6f);
        }
    }

    public sealed class WorldBuilder
    {
        public const float Size = 320f;
        public const float MinY = -42f;
        public const float MaxY = 2f;
        public const int HeightRes = 513;
        public const int AlphaRes = 512;

        public Terrain Terrain { get; private set; }

        public float GroundY(float x, float z)
        {
            return Terrain.SampleHeight(new Vector3(x, 0f, z)) + Terrain.transform.position.y;
        }

        public Terrain Build(AssetLibrary lib, Transform parent)
        {
            AssetUtil.Log("Generating terrain…");
            var td = AssetUtil.Save(new TerrainData(), Paths.Terrain + "/CoralCoveTerrain.asset");
            td.heightmapResolution = HeightRes;
            td.size = new Vector3(Size, MaxY - MinY, Size);
            float[,] h = new float[HeightRes, HeightRes];
            for (int zi = 0; zi < HeightRes; zi++)
                for (int xi = 0; xi < HeightRes; xi++)
                {
                    float x = (xi / (float)(HeightRes - 1) - 0.5f) * Size;
                    float z = (zi / (float)(HeightRes - 1) - 0.5f) * Size;
                    h[zi, xi] = Mathf.InverseLerp(MinY, MaxY, Site.SeabedY(x, z));
                }
            td.SetHeights(0, 0, h);

            TerrainLayer[] layers =
            {
                MakeLayer("Sand", "coast_sand_01", 9f, 0.05f),
                MakeLayer("Pebbles", "clean_pebbles", 5f, 0.12f),
                MakeLayer("Rock", "aerial_rocks_02", 8f, 0.1f),
                MakeLayer("Silt", "brown_mud", 6f, 0.04f),
            };
            td.terrainLayers = layers;
            td.alphamapResolution = AlphaRes;
            td.baseMapResolution = 512;
            td.SetAlphamaps(0, 0, Splat(h));
            EditorUtility.SetDirty(td);

            GameObject go = Terrain.CreateTerrainGameObject(td);
            go.name = "Seabed";
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-Size * 0.5f, MinY, -Size * 0.5f);
            Terrain = go.GetComponent<Terrain>();
            Terrain.drawInstanced = true;
            Terrain.heightmapPixelError = 4f;
            Terrain.basemapDistance = 90f;
            Terrain.detailObjectDistance = 0f;
            Terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            Terrain.allowAutoConnect = false;
            return Terrain;
        }

        TerrainLayer MakeLayer(string name, string surface, float tile, float smoothness)
        {
            string dir = Paths.ThirdParty + "/PolyHaven/Surfaces/" + surface;
            var layer = new TerrainLayer
            {
                name = name,
                diffuseTexture = AssetUtil.ImportTexture(dir + "/Diffuse.jpg", TexSettings.Color(1024)),
                normalMapTexture = AssetUtil.ImportTexture(dir + "/nor_gl.png", TexSettings.Normal(1024)),
                tileSize = new Vector2(tile, tile),
                smoothness = smoothness,
                metallic = 0f,
                normalScale = 1f,
            };
            return AssetUtil.Save(layer, Paths.Terrain + "/Layer_" + name + ".terrainlayer");
        }

        float[,,] Splat(float[,] h)
        {
            var a = new float[AlphaRes, AlphaRes, 4];
            float cell = Size / (HeightRes - 1);
            for (int zi = 0; zi < AlphaRes; zi++)
                for (int xi = 0; xi < AlphaRes; xi++)
                {
                    float fx = xi / (float)(AlphaRes - 1), fz = zi / (float)(AlphaRes - 1);
                    float x = (fx - 0.5f) * Size, z = (fz - 0.5f) * Size;
                    int hx = Mathf.Clamp(Mathf.RoundToInt(fx * (HeightRes - 1)), 1, HeightRes - 2);
                    int hz = Mathf.Clamp(Mathf.RoundToInt(fz * (HeightRes - 1)), 1, HeightRes - 2);
                    float dx = (h[hz, hx + 1] - h[hz, hx - 1]) * (MaxY - MinY) / (2f * cell);
                    float dz = (h[hz + 1, hx] - h[hz - 1, hx]) * (MaxY - MinY) / (2f * cell);
                    float slope = Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;

                    float rm = Site.ReefMask(x, z);
                    float ridge = Noise.Ridged(x * 0.05f + 7f, z * 0.05f + 3f, 3);
                    float rockPatch = Mathf.Clamp01((Noise.Fbm(x * 0.045f + 20f, z * 0.045f + 5f, 3) - 0.58f) * 4f);
                    float rock = Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 34f, slope)) + rm * Mathf.Clamp01((ridge - 0.45f) * 2.2f) + rockPatch * 0.55f);
                    float pebble = Mathf.Clamp01((Noise.Fbm(x * 0.07f + 50f, z * 0.07f + 11f, 3) - 0.56f) * 3.5f) * (1f - rock) * 0.85f;
                    float silt = Mathf.Clamp01(Site.Falloff(Site.Dist(x, z, Site.Leak), 4f, 17f) * 0.95f
                        + Site.Falloff(Site.Dist(x, z, Site.Dump), 8f, 24f) * 0.5f * Mathf.Clamp01(Noise.Fbm(x * 0.1f, z * 0.1f, 2) * 1.7f))
                        * (1f - rock * 0.8f);
                    float sand = Mathf.Max(0.05f, 1f - rock - pebble - silt);
                    float sum = sand + pebble + rock + silt;
                    a[zi, xi, 0] = sand / sum; a[zi, xi, 1] = pebble / sum; a[zi, xi, 2] = rock / sum; a[zi, xi, 3] = silt / sum;
                }
            return a;
        }
    }
}
#endif
