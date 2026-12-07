#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using OceanDiscovery.Pollution.UI;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>Assembles the playable scene: environment, systems, diver rig, litter, hazards, wildlife and UI.</summary>
    public sealed partial class SceneComposer
    {
        readonly AssetLibrary lib;
        readonly WorldBuilder world = new WorldBuilder();
        readonly System.Random rng = new System.Random(20260501);

        Transform sysRoot, envRoot, stationRoot, debrisRoot, hazardRoot, lifeRoot, uiRoot, markerRoot;

        // references collected while composing
        Light sun;
        Camera cam;
        Transform headT, diveStart, vantage;
        DiverInput input;
        DiverController diver;
        FocusDetector focus;
        HeldItemController held;
        DiverToolbelt toolbelt;
        BoatPlatform boat;
        AudioLowPassFilter lowPass;
        OceanCurrentField currents;
        PollutionField field;
        UnderwaterAtmosphere atmosphere;
        EcosystemManager ecosystem;
        MissionManager missions;
        ScoreSystem score;
        CodexSystem codex;
        QuizSystem quiz;
        ExperienceDirector director;
        AudioDirector audio;

        public SceneComposer(AssetLibrary l) { lib = l; }

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int RI(int a, int b) => rng.Next(a, b);
        float Ground(float x, float z) => world.GroundY(x, z);
        static T Add<T>(GameObject go) where T : Component => go.AddComponent<T>();

        GameObject Child(string name, Transform parent, Vector3? pos = null) => PrefabKit.New(name, parent, pos);

        GameObject Inst(string key, Transform parent, Vector3 pos, Quaternion rot, float scale = 1f)
        {
            if (!lib.P.TryGetValue(key, out GameObject prefab)) throw new InvalidOperationException("Missing prefab " + key);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        // ------------------------------------------------------------------ compose

        public void Compose()
        {
            AssetUtil.Log("Composing scene…");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            lib.RestoreReferences();
            ConfigureLighting();

            sysRoot = Child("Systems", null).transform;
            envRoot = Child("Environment", null).transform;
            stationRoot = Child("RecoveryStation", null).transform;
            debrisRoot = Child("Debris", null).transform;
            hazardRoot = Child("Hazards", null).transform;
            lifeRoot = Child("MarineLife", null).transform;
            markerRoot = Child("GuidanceMarkers", null).transform;
            uiRoot = Child("UI", null).transform;

            world.Build(lib, envRoot);
            BuildPlayer();
            BuildEnvironment();
            BuildStation();
            BuildDebris();
            BuildHazards();
            BuildLife();
            BuildSystems();
            BuildUi();
            WireDirector();

            AssetUtil.EnsureFolder(Paths.Scenes);
            if (!EditorSceneManager.SaveScene(scene, Paths.ScenePath)) throw new Exception("Failed to save scene");
            AssetUtil.Log("Scene saved: " + Paths.ScenePath);
        }

        void ConfigureLighting()
        {
            var ls = new LightingSettings { name = "CoralCoveLighting", bakedGI = false, realtimeGI = false };
            LightingSettings saved = AssetUtil.Save(ls, Paths.Scenes + "/CoralCove_Lighting.lighting");
            Lightmapping.lightingSettings = saved;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.05f, 0.45f, 0.52f);
            RenderSettings.fogDensity = 0.03f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.12f, 0.55f, 0.65f);
            RenderSettings.ambientEquatorColor = new Color(0.07f, 0.34f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.14f, 0.18f);
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = lib.Reflection;
            RenderSettings.reflectionIntensity = 0.9f;
        }

        // ------------------------------------------------------------------ environment

        void BuildEnvironment()
        {
            // sun + caustics
            var sunGo = Child("Sun", envRoot);
            sunGo.transform.rotation = Quaternion.Euler(58f, -32f, 0f);
            sun = Add<Light>(sunGo);
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.96f, 0.88f); sun.intensity = 2.6f;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.92f;
            sun.GetUniversalAdditionalLightData();
            RenderSettings.sun = sun;
            var caustics = Add<CausticsAnimator>(sunGo);
            PrefabKit.SetRef(caustics, "sun", sun);
            PrefabKit.SetRefs(caustics, "frames", lib.CausticFrames);
            PrefabKit.SetFloat(caustics, "tileSize", 14f);

            // post processing
            var volGo = Child("Global Volume", envRoot);
            var vol = Add<Volume>(volGo);
            vol.isGlobal = true;
            vol.sharedProfile = BuildVolumeProfile();

            // water surface
            Mesh disc = lib.SaveMesh("FX/water_disc", ProceduralLife.WaterDisc(600f, 96, 160));
            var water = Child("WaterSurface", envRoot);
            water.layer = LayerMask.NameToLayer("Water");
            var wr = PrefabKit.AddMesh(water, disc, lib.M["water"]);
            wr.shadowCastingMode = ShadowCastingMode.Off; wr.receiveShadows = false;
            var ws = Add<WaterSurface>(water);
            PrefabKit.SetRef(ws, "settings", lib.Settings);
            PrefabKit.SetRef(ws, "follow", cam.transform);

            // sun shafts
            Mesh shaft = lib.SaveMesh("FX/shaft", ProceduralLife.ShaftCylinder(10));
            var shafts = Child("LightShafts", envRoot);
            Vector3 lightDir = sunGo.transform.forward;
            float up = -lightDir.y;
            for (int i = 0; i < 46; i++)
            {
                float x = R(-120f, 120f), z = R(-120f, 120f);
                float radius = R(1.3f, 3.4f);
                float depth = R(22f, 34f);
                float length = depth / up;
                var s = Child("Shaft_" + i, shafts.transform);
                s.transform.position = new Vector3(x, 0f, z) + lightDir * length;
                s.transform.rotation = Quaternion.FromToRotation(Vector3.up, -lightDir);
                s.transform.localScale = new Vector3(radius, length, radius);
                var r = PrefabKit.AddMesh(s, shaft, lib.M["shaft"]);
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }

            // marine snow around the diver
            var snow = PrefabKit.MakePs("MarineSnow", envRoot, new PrefabKit.PsSpec
            {
                material = lib.M["ps_snow"], rate = 70f, lifetime = new Vector2(10f, 16f), speed = new Vector2(0.01f, 0.06f), size = new Vector2(0.012f, 0.04f),
                start = new Color(1f, 1f, 1f, 0.8f), gravity = 0.004f, maxParticles = 900, world = true, noiseStrength = 0.09f, noiseFrequency = 0.25f, growth = 1f,
                shape = ParticleSystemShapeType.Box, shapeRadius = 1f, shapeScale = new Vector3(34f, 16f, 34f), loop = true, playOnAwake = true,
            });
            var snowMain = snow.main; snowMain.prewarm = true;
            var follow = Add<FollowViewer>(snow.gameObject);
            PrefabKit.SetRef(follow, "target", cam.transform);

            ScatterRocks();
        }

        VolumeProfile BuildVolumeProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "CoralCove_Volume";
            AssetDatabase.CreateAsset(profile, Paths.Scenes + "/CoralCove_Volume.asset");
            T Comp<T>() where T : VolumeComponent
            {
                T c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }
            var tone = Comp<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
            var bloom = Comp<Bloom>(); bloom.intensity.Override(0.32f); bloom.threshold.Override(1.05f); bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(0.8f, 0.95f, 1f));
            var ca = Comp<ColorAdjustments>(); ca.postExposure.Override(0.25f); ca.contrast.Override(10f); ca.saturation.Override(8f);
            var vig = Comp<Vignette>(); vig.intensity.Override(0.26f); vig.smoothness.Override(0.65f); vig.color.Override(new Color(0.01f, 0.05f, 0.08f));
            var wb = Comp<WhiteBalance>(); wb.temperature.Override(-5f); wb.tint.Override(-3f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        void ScatterRocks()
        {
            var rocks = Child("Rocks", envRoot).transform;
            int placed = 0;
            void Place(string key, float x, float z, float size, float sink = 0.25f, bool algae = false)
            {
                float y = Ground(x, z);
                var go = Inst(key, rocks, new Vector3(x, y, z), Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f)), size);
                Bounds b = PrefabKit.RendererBounds(go);
                go.transform.position += Vector3.up * (y - b.min.y - b.size.y * sink);
                placed++;
            }
            string[] procedural = { "rock_p0", "rock_p1", "rock_p2", "rock_p3", "rock_p4", "rock_p5" };
            // reef rocks
            for (int i = 0; i < 20; i++)
            {
                float a = R(0f, 6.28f), d = R(6f, 36f);
                Place(procedural[RI(0, 6)], Site.Reef.x + Mathf.Cos(a) * d, Site.Reef.y + Mathf.Sin(a) * d, R(1.2f, 3.6f));
            }
            // boulders around the dive area
            for (int i = 0; i < 26; i++)
            {
                float a = R(0f, 6.28f), d = R(30f, 84f);
                float x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d;
                if (Site.Dist(x, z, Site.Station) < 14f || Site.Dist(x, z, Site.Dump) < 12f || Site.Dist(x, z, Site.Leak) < 8f || Site.Dist(x, z, Site.Net) < 12f) continue;
                Place(procedural[RI(0, 6)], x, z, R(0.9f, 4.2f));
            }
            // a few large scanned rocks as landmarks
            Place("rock_ph_07", 14f, 30f, 1.2f); Place("rock_ph_09", -28f, 22f, 1.3f); Place("rock_ph_07", 62f, -14f, 1.5f); Place("rock_ph_09", -62f, -22f, 1.6f);
            Place("rock_ph_09", 8f, -58f, 1.3f); Place("rock_ph_07", -20f, -50f, 1.2f);
            for (int i = 0; i < 10; i++)
                Place("shell_lambis", R(-40f, 40f), R(-40f, 40f), R(0.7f, 1.2f), 0.2f);
            AssetUtil.Log("Rocks placed: " + placed);
        }

        // ------------------------------------------------------------------ player rig

        void BuildPlayer()
        {
            Vector3 start = new Vector3(-4f, -4.5f, -26f);
            var player = Child("Diver", null, start);
            var rb = Add<Rigidbody>(player);
            rb.mass = 80f; rb.useGravity = false;
            var cap = Add<CapsuleCollider>(player);
            cap.radius = 0.32f; cap.height = 1.1f; cap.center = new Vector3(0f, 0.1f, 0f);
            var mat = new PhysicsMaterial("Diver") { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum };
            cap.sharedMaterial = AssetUtil.Save(mat, Paths.Data + "/DiverPhysics.asset");

            var head = Child("Head", player.transform, new Vector3(0f, 0.35f, 0f));
            headT = head.transform;
            // XR Origin (VR Rig) → Camera Offset → Main Camera. On the desktop the camera offset simply follows the Head; with a headset the
            // tracked camera drives the Head instead (see XRPlayerRig).
            var xrRoot = Child("XR Origin (VR Rig)", player.transform);
            var camOffset = Child("Camera Offset", xrRoot.transform);
            var camGo = Child("Main Camera", camOffset.transform);
            camGo.tag = "MainCamera";
            cam = Add<Camera>(camGo);
            cam.nearClipPlane = 0.06f; cam.farClipPlane = 400f; cam.fieldOfView = 76f; cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.45f, 0.52f);
            var cd = cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = true;
            cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cd.antialiasingQuality = AntialiasingQuality.High;
            cd.requiresDepthTexture = true;
            cd.requiresColorTexture = true;
            Add<AudioListener>(camGo);
            lowPass = Add<AudioLowPassFilter>(camGo);
            lowPass.cutoffFrequency = 22000f;

            var hold = Child("HoldPoint", head.transform, new Vector3(0f, -0.12f, 1.4f));
            var beamOrigin = Child("BeamOrigin", head.transform, new Vector3(0.22f, -0.2f, 0.5f));
            var beamGo = Child("ToolBeam", beamOrigin.transform);
            var lr = Add<LineRenderer>(beamGo);
            lr.positionCount = 14; lr.useWorldSpace = true; lr.widthMultiplier = 0.035f;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.35f));
            lr.sharedMaterial = lib.M["beam"]; lr.textureMode = LineTextureMode.Stretch; lr.alignment = LineAlignment.View;
            lr.shadowCastingMode = ShadowCastingMode.Off; lr.enabled = false;

            var torchGo = Child("Torch", head.transform, new Vector3(0.1f, -0.1f, 0.3f));
            var torch = Add<Light>(torchGo);
            torch.type = LightType.Spot; torch.range = 28f; torch.spotAngle = 62f; torch.innerSpotAngle = 25f; torch.intensity = 18f; torch.color = new Color(0.85f, 0.97f, 1f); torch.shadows = LightShadows.None;
            torch.GetUniversalAdditionalLightData();
            torch.enabled = false;

            var bubbles = PrefabKit.MakePs("Bubbles", head.transform, new PrefabKit.PsSpec
            {
                material = lib.M["ps_bubble"], rate = 0f, lifetime = new Vector2(3f, 5.5f), speed = new Vector2(0.5f, 0.9f), size = new Vector2(0.012f, 0.04f),
                start = Color.white, gravity = -0.2f, maxParticles = 80, world = true, noiseStrength = 0.15f, noiseFrequency = 0.9f, growth = 1.2f,
                shape = ParticleSystemShapeType.Cone, shapeRadius = 0.03f, shapeAngle = 14f, loop = false, playOnAwake = false,
            });
            bubbles.transform.localPosition = new Vector3(0f, -0.14f, 0.2f);
            bubbles.transform.localRotation = Quaternion.Euler(-80f, 0f, 0f);

            input = Add<DiverInput>(player);
            PrefabKit.SetRef(input, "actions", lib.InputActions);
            diver = Add<DiverController>(player);
            PrefabKit.SetRef(diver, "input", input);
            PrefabKit.SetRef(diver, "head", head.transform);
            PrefabKit.SetRef(diver, "viewCamera", cam);
            PrefabKit.SetRef(diver, "settings", lib.Settings);
            held = Add<HeldItemController>(player);
            PrefabKit.SetRef(held, "diver", diver);
            PrefabKit.SetRef(held, "holdPoint", hold.transform);
            focus = Add<FocusDetector>(player);
            PrefabKit.SetRef(focus, "diver", diver);
            PrefabKit.SetRef(focus, "held", held);
            PrefabKit.SetRef(focus, "settings", lib.Settings);
            toolbelt = Add<DiverToolbelt>(player);
            PrefabKit.SetRef(toolbelt, "input", input);
            PrefabKit.SetRef(toolbelt, "diver", diver);
            PrefabKit.SetRef(toolbelt, "focus", focus);
            PrefabKit.SetRef(toolbelt, "held", held);
            PrefabKit.SetRef(toolbelt, "settings", lib.Settings);
            PrefabKit.SetRef(toolbelt, "beam", lr);
            PrefabKit.SetRef(toolbelt, "beamOrigin", beamOrigin.transform);
            var dt = Add<DiveTorch>(player);
            PrefabKit.SetRef(dt, "spot", torch);
            PrefabKit.SetRef(dt, "input", input);
            var db = Add<DiverBubbles>(player);
            PrefabKit.SetRef(db, "bubbles", bubbles);
            PrefabKit.SetRef(db, "diver", diver);

            diveStart = Child("DiveStart", markerRoot, start).transform;
            diveStart.rotation = Quaternion.Euler(0f, 8f, 0f);
            vantage = Child("BriefingVantage", markerRoot, new Vector3(-30f, -6.5f, -36f)).transform;
            vantage.rotation = Quaternion.Euler(0f, 36f, 0f);

            BuildAvatarAndBoat(player, camGo, head, hold, beamOrigin, torchGo, bubbles);
            BuildXRRig(player, xrRoot, camOffset, camGo, head, torchGo, beamOrigin, camGo.GetComponent<ThirdPersonCamera>());
            BuildXRDeckPad(boat.gameObject);
        }

        /// <summary>The visible diver (third person), its over-the-shoulder camera, the dive boat it starts on and the splash effects.</summary>
        void BuildAvatarAndBoat(GameObject player, GameObject camGo, GameObject head, GameObject hold, GameObject beamOrigin, GameObject torchGo, ParticleSystem bubbles)
        {
            var tpc = Add<ThirdPersonCamera>(camGo);
            PrefabKit.SetRef(tpc, "diver", diver); PrefabKit.SetRef(tpc, "viewCamera", cam); PrefabKit.SetRef(tpc, "settings", lib.Settings);

            var avatarGo = (GameObject)PrefabUtility.InstantiatePrefab(lib.P[AssetLibrary.DiverPrefabKey], player.transform);
            avatarGo.name = "DiverAvatar";
            avatarGo.transform.localPosition = Vector3.zero;
            var avatar = avatarGo.GetComponentInChildren<DiverAvatar>(true);
            PrefabKit.SetRef(avatar, "diver", diver); PrefabKit.SetRef(avatar, "toolbelt", toolbelt); PrefabKit.SetRef(avatar, "held", held);
            PrefabKit.SetRef(avatar, "focus", focus); PrefabKit.SetRef(avatar, "tpCamera", tpc);
            PrefabKit.SetRef(avatar, "holdPoint", hold.transform); PrefabKit.SetRef(avatar, "beamOrigin", beamOrigin.transform);
            PrefabKit.SetRef(avatar, "torchLight", torchGo.transform); PrefabKit.SetRef(avatar, "bubbleEmitter", bubbles.transform);

            // the dive boat floats above the dive start; its stern points at the recovery station
            var boatGo = Inst(AssetLibrary.BoatPrefabKey, null, new Vector3(diveStart.position.x, lib.Settings.waterLevel, diveStart.position.z), Quaternion.Euler(0f, 180f, 0f));
            boat = boatGo.GetComponent<BoatPlatform>();
            PrefabKit.SetRef(boat, "settings", lib.Settings);

            // water entry: droplets, foam and bubbles
            var fx = Child("WaterEntryEffects", sysRoot);
            var drops = PrefabKit.MakePs("Droplets", fx.transform, new PrefabKit.PsSpec
            {
                material = lib.M["ps_bubble"], rate = 0f, lifetime = new Vector2(0.7f, 1.3f), speed = new Vector2(2.4f, 5.2f), size = new Vector2(0.03f, 0.085f),
                start = new Color(1f, 1f, 1f, 0.85f), gravity = 1f, maxParticles = 400, world = true, noiseStrength = 0.1f, noiseFrequency = 0.6f, growth = 0.6f,
                shape = ParticleSystemShapeType.Cone, shapeRadius = 0.3f, shapeAngle = 30f, loop = false, playOnAwake = false,
            });
            drops.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var foam = PrefabKit.MakePs("Foam", fx.transform, new PrefabKit.PsSpec
            {
                material = lib.M["ps_puff"], rate = 0f, lifetime = new Vector2(1.4f, 2.6f), speed = new Vector2(0.4f, 1.1f), size = new Vector2(0.45f, 0.9f),
                start = new Color(1f, 1f, 1f, 0.75f), gravity = 0f, maxParticles = 120, world = true, noiseStrength = 0.15f, noiseFrequency = 0.5f, growth = 2.6f,
                shape = ParticleSystemShapeType.Circle, shapeRadius = 0.4f, shapeAngle = 25f, loop = false, playOnAwake = false,
            });
            foam.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var burst = PrefabKit.MakePs("BubbleBurst", fx.transform, new PrefabKit.PsSpec
            {
                material = lib.M["ps_bubble"], rate = 0f, lifetime = new Vector2(2.5f, 4.8f), speed = new Vector2(0.4f, 1.6f), size = new Vector2(0.025f, 0.08f),
                start = Color.white, gravity = -0.25f, maxParticles = 400, world = true, noiseStrength = 0.3f, noiseFrequency = 0.8f, growth = 1.3f,
                shape = ParticleSystemShapeType.Sphere, shapeRadius = 0.55f, shapeAngle = 25f, loop = false, playOnAwake = false,
            });
            var trail = PrefabKit.MakePs("BubbleTrail", fx.transform, new PrefabKit.PsSpec
            {
                material = lib.M["ps_bubble"], rate = 0f, lifetime = new Vector2(2f, 4f), speed = new Vector2(0.1f, 0.5f), size = new Vector2(0.015f, 0.055f),
                start = Color.white, gravity = -0.2f, maxParticles = 300, world = true, noiseStrength = 0.25f, noiseFrequency = 0.9f, growth = 1.2f,
                shape = ParticleSystemShapeType.Sphere, shapeRadius = 0.4f, shapeAngle = 25f, loop = true, playOnAwake = true,
            });
            var wfx = Add<WaterEntryEffects>(fx);
            PrefabKit.SetRef(wfx, "diver", diver); PrefabKit.SetRef(wfx, "droplets", drops); PrefabKit.SetRef(wfx, "foam", foam);
            PrefabKit.SetRef(wfx, "bubbleBurst", burst); PrefabKit.SetRef(wfx, "bubbleTrail", trail);
        }

        // ------------------------------------------------------------------ station

        void BuildStation()
        {
            float gy = Ground(0f, 0f);
            Inst("recovery_station", stationRoot, new Vector3(0f, gy + 0.02f, 0f), Quaternion.identity);

            // surface buoy + rope to the lift bag
            float bagTopY = gy + 0.02f + 3.75f;
            Inst("surface_buoy", stationRoot, new Vector3(0f, 0f, 0f), Quaternion.identity);
            Inst("lifebuoy_deco", stationRoot, new Vector3(2.4f, 0.0f, 1.2f), Quaternion.Euler(8f, 20f, 0f));
            var ropeMb = new MeshBuilder();
            var path = new List<Vector3>();
            float top = -0.7f;
            for (int i = 0; i <= 24; i++)
            {
                float t = i / 24f;
                path.Add(new Vector3(Mathf.Sin(t * 6f) * 0.06f, Mathf.Lerp(bagTopY, top, t), Mathf.Cos(t * 5f) * 0.05f));
            }
            ropeMb.Tube(path, _ => 0.03f, 6, false, false, 4f);
            PrefabKit.AddMesh(Child("SurfaceLine", stationRoot), lib.SaveMesh("Station/surface_line", ropeMb), lib.M["rope_line"]);

            Marker("dump", "Dump site", new Vector3(Site.Dump.x, Ground(Site.Dump.x, Site.Dump.y) + 1.5f, Site.Dump.y));
            Marker("leak", "Leaking drums", new Vector3(Site.Leak.x, Ground(Site.Leak.x, Site.Leak.y) + 1.5f, Site.Leak.y));
            Marker("oil", "Oil slick", new Vector3(Site.OilCenter.x, -2.5f, Site.OilCenter.y));
            Marker("net", "Entangled turtle", new Vector3(Site.Net.x - 2.3f, Ground(Site.Net.x, Site.Net.y) + 1.4f, Site.Net.y - 0.3f));
            Marker("reef", "Coral reef", new Vector3(Site.Reef.x, Ground(Site.Reef.x, Site.Reef.y) + 3f, Site.Reef.y));
        }

        void Marker(string id, string label, Vector3 pos)
        {
            var go = Child("Marker_" + id, markerRoot, pos);
            var m = Add<GuidanceMarker>(go);
            PrefabKit.SetString(m, "markerId", id);
            PrefabKit.SetString(m, "displayName", label);
        }

        // ------------------------------------------------------------------ litter

        GameObject PlaceLitter(string key, float x, float z, Transform parent, float waterlog, float fouling, bool upright = false, float lift = 0f, float? y = null)
        {
            float gy = Ground(x, z);
            Quaternion rot = upright ? Quaternion.Euler(0f, R(0f, 360f), 0f) : Quaternion.Euler(R(-180f, 180f), R(0f, 360f), R(-180f, 180f));
            var go = Inst(key, parent, new Vector3(x, y ?? gy, z), rot);
            if (!y.HasValue)
            {
                Bounds b = PrefabKit.RendererBounds(go, r => r.gameObject.name != "Highlight");
                go.transform.position += Vector3.up * (gy - b.min.y + 0.02f + lift);
            }
            var bb = go.GetComponent<BuoyantBody>();
            if (bb != null)
            {
                PrefabKit.SetFloat(bb, "waterlog01", waterlog);
                PrefabKit.SetFloat(bb, "fouling01", fouling);
            }
            return go;
        }

        Vector2 InDisc(Vector2 c, float r) { float a = R(0f, 6.283f), d = Mathf.Sqrt(R(0f, 1f)) * r; return new Vector2(c.x + Mathf.Cos(a) * d, c.y + Mathf.Sin(a) * d); }

        void BuildDebris()
        {
            AssetUtil.Log("Placing debris…");
            var dump = Child("DumpSite", debrisRoot).transform;
            (string key, int n, bool upright)[] mix =
            {
                ("tyre", 2, false), ("plastic_drum", 1, true), ("plastic_crate", 1, false), ("fuel_jerrycan", 1, false), ("scrap_jerrycan", 1, false),
                ("wheel_rim", 1, false), ("pet_bottle", 4, false), ("alu_can", 3, false), ("rusty_can", 2, false), ("glass_bottle", 3, false),
                ("plastic_bag", 2, false), ("plastic_bag_blue", 1, false), ("refuse_bag", 2, false), ("plastic_cup", 2, false), ("six_pack_ring", 1, false),
                ("rope_coil", 1, false), ("net_remnant", 1, false), ("rubber_duck", 1, false), ("plastic_bucket", 2, false),
                ("spray_cleaner", 1, false), ("bleach_bottle", 1, false), ("cigarette_butts", 1, false),
            };
            var used = new List<Vector2>();
            foreach (var (key, n, upright) in mix)
                for (int i = 0; i < n; i++)
                {
                    Vector2 p;
                    int tries = 0;
                    do { p = InDisc(Site.Dump, 19f); tries++; } while (tries < 20 && used.Any(u => Vector2.Distance(u, p) < 1.6f));
                    used.Add(p);
                    PlaceLitter(key, p.x, p.y, dump, 1f, R(0.5f, 1f), upright);
                }

            // introductory litter on the way to the station
            var intro = Child("StartLitter", debrisRoot).transform;
            (string, float, float)[] introItems = { ("pet_bottle", -2f, -17f), ("alu_can", 6f, -14f), ("plastic_bag", -9f, -10f), ("glass_bottle", 9f, -8f), ("plastic_cup", -5f, -6f) };
            foreach (var (key, x, z) in introItems) PlaceLitter(key, x, z, intro, 1f, R(0.3f, 0.7f));

            // litter smothering the reef
            var reef = Child("ReefLitter", debrisRoot).transform;
            (string, float, float)[] reefItems = { ("plastic_bag_blue", 40f, 2f), ("pet_bottle", 48f, 10f), ("rusty_can", 36f, 14f), ("six_pack_ring", 52f, -2f), ("plastic_bag", 44f, -6f), ("alu_can", 30f, 8f) };
            foreach (var (key, x, z) in reefItems) PlaceLitter(key, x, z, reef, 1f, R(0.4f, 0.8f), false, 0.3f);

            // litter around the leaking drums
            var leakLit = Child("LeakSiteLitter", debrisRoot).transform;
            (string, float, float)[] leakItems = { ("bleach_bottle", -17.5f, 43f), ("bleach_bottle", -10.5f, 49f), ("solvent_tin", -13f, 41f), ("solvent_tin", -19f, 49.5f), ("oil_tin", -8f, 45f), ("spray_cleaner", -15f, 51f) };
            foreach (var (key, x, z) in leakItems) PlaceLitter(key, x, z, leakLit, 1f, R(0.5f, 0.9f), false);

            // floating at the surface (above the slick and the middle of the cove)
            var floaters = Child("SurfaceDebris", debrisRoot).transform;
            (string, float, float)[] surfaceItems =
            {
                ("pet_bottle", -22f, 48f), ("pet_bottle", -12f, 56f), ("foam_chunk", -26f, 55f), ("plastic_cup", -16f, 44f),
                ("rubber_duck", -6f, 52f), ("foam_chunk", 6f, 30f), ("plastic_bag", -2f, 22f), ("pet_bottle", 14f, 14f),
            };
            foreach (var (key, x, z) in surfaceItems) PlaceLitter(key, x, z, floaters, 0f, 0f, false, 0f, 0.05f);

            // bags and cups hanging in the water column
            var mid = Child("DriftingDebris", debrisRoot).transform;
            (string, float, float, float)[] midItems =
            {
                ("plastic_bag", 10f, 20f, -4.5f), ("plastic_bag_blue", -8f, 30f, -6f), ("plastic_bag", 22f, 6f, -3.5f), ("plastic_cup", 4f, 12f, -5.5f), ("plastic_bag", -24f, 12f, -5f),
            };
            // flooded enough to be close to neutral, so they hang and sink only very slowly
            foreach (var (key, x, z, y) in midItems) PlaceLitter(key, x, z, mid, 0.9f, 0.45f, false, 0f, y);
        }

        // ------------------------------------------------------------------ hazards

        void BuildHazards()
        {
            AssetUtil.Log("Placing hazards…");
            float lx = Site.Leak.x, lz = Site.Leak.y;
            var leaks = Child("LeakingDrums", hazardRoot).transform;
            (float dx, float dz, float yaw)[] drums = { (-3.2f, -1.2f, 20f), (2.6f, 1.6f, 140f), (0.2f, -4.5f, 80f) };
            foreach (var (dx, dz, yaw) in drums)
            {
                var d = PlaceLitter("leaking_drum", lx + dx, lz + dz, leaks, 1f, 1f, false);
                // lean the drum on its side so the leak is visible
                d.transform.rotation = Quaternion.Euler(R(65f, 80f), yaw, 0f);
                Bounds b = PrefabKit.RendererBounds(d, r => r.gameObject.name != "Highlight");
                d.transform.position += Vector3.up * (Ground(lx + dx, lz + dz) - b.min.y + 0.03f);
            }
            var decor = Child("RustedDrums", hazardRoot).transform;
            foreach (var (dx, dz) in new[] { (5.2f, -1.4f), (-5.5f, 3.2f) })
                PlaceLitter("drum_hazard", lx + dx, lz + dz, decor, 1f, 1f, true);

            // dead fish where the water is poisoned
            var dead = Child("DeadFish", hazardRoot).transform;
            for (int i = 0; i < 7; i++)
            {
                Vector2 p = InDisc(new Vector2(lx, lz), 8f);
                bool surface = i % 3 == 0;
                float y = surface ? -0.08f : Ground(p.x, p.y) + 0.12f;
                var f = Inst("fish_dead", dead, new Vector3(p.x, y, p.y), Quaternion.Euler(0f, R(0f, 360f), 0f), R(0.18f, 0.3f));
                var df = f.GetComponent<DeadFish>();
                PrefabKit.SetFloat(df, "threshold", R(0.12f, 0.5f));
            }

            BuildOilSpill();
            BuildGhostNet();
        }

        void BuildOilSpill()
        {
            var oilGo = Child("OilSlick", hazardRoot);
            var oilMb = ProceduralLife.OilGrid(96, 192f);
            Mesh oilMesh = lib.SaveMesh("FX/oil_grid", oilMb);
            var r = PrefabKit.AddMesh(oilGo, oilMesh, lib.M["oil"]);
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            // second layer just under the surface so the slick is also seen (and blocks the light) from underwater
            var oilUnder = Child("OilSlickUnder", oilGo.transform);
            var ru = PrefabKit.AddMesh(oilUnder, oilMesh, lib.M["oil_under"]);
            ru.shadowCastingMode = ShadowCastingMode.Off; ru.receiveShadows = false;

            var spillGo = Child("OilSpill", hazardRoot);
            var tar = PrefabKit.MakePs("TarDrops", spillGo.transform, new PrefabKit.PsSpec
            {
                material = lib.M["ps_drop"], rate = 0f, lifetime = new Vector2(18f, 30f), speed = new Vector2(0f, 0.05f), size = new Vector2(0.05f, 0.12f),
                start = Color.white, gravity = 0.012f, maxParticles = 300, world = true, noiseStrength = 0.08f, noiseFrequency = 0.4f, growth = 1f,
                shape = ParticleSystemShapeType.Sphere, shapeRadius = 0.6f, loop = true, playOnAwake = true,
            });
            var absorb = PrefabKit.MakePs("Absorb", spillGo.transform, new PrefabKit.PsSpec
            {
                material = lib.M["ps_absorb"], rate = 36f, lifetime = new Vector2(0.9f, 1.5f), speed = new Vector2(0.2f, 0.7f), size = new Vector2(0.25f, 0.6f),
                start = new Color(1f, 0.75f, 0.3f, 0.7f), gravity = 0f, maxParticles = 120, world = true, noiseStrength = 0.4f, noiseFrequency = 0.8f, growth = 0.5f,
                shape = ParticleSystemShapeType.Sphere, shapeRadius = 1.6f, loop = true, playOnAwake = false,
            });
            var spill = Add<OilSpill>(spillGo);
            PrefabKit.SetRef(spill, "settings", lib.Settings);
            PrefabKit.SetVector3(spill, "center", new Vector3(Site.OilCenter.x, 0f, Site.OilCenter.y));
            PrefabKit.SetFloat(spill, "radius", 24f);
            PrefabKit.SetFloat(spill, "mass", 150f);
            PrefabKit.SetRef(spill, "tarDrops", tar);
            PrefabKit.SetRef(spill, "absorbEffect", absorb);
        }

        void BuildGhostNet()
        {
            float cx = Site.Net.x, cz = Site.Net.y;
            float cy = Ground(cx, cz);
            var netRoot = Child("GhostNetSite", hazardRoot, new Vector3(cx, cy, cz));

            // Supporting rocks. They sit on the far (south-east) side of the turtle so that a diver arriving from the
            // station (north-west) has a clear view of the animal with the rocks as a backdrop.
            PlaceRock("rock_ph_09", new Vector3(cx + 0.5f, cy, cz + 0.1f), 1.35f, 15f);
            PlaceRock("rock_ph_07", new Vector3(cx + 1.9f, cy, cz - 0.9f), 1.15f, 200f);
            PlaceRock("rock_p2", new Vector3(cx + 1.0f, cy, cz + 1.8f), 0.9f, 10f);

            // draped net
            const int nx = 26, nz = 20;
            const float cell = 0.3f;
            Func<float, float, Vector3> surface = (x, z) =>
            {
                float lx = x - nx * cell * 0.5f, lz = z - nz * cell * 0.5f;
                float hump = 1.55f * Mathf.Exp(-(lx * lx / (2f * 1.7f * 1.7f) + lz * lz / (2f * 1.3f * 1.3f)));
                float ripple = 0.08f * Mathf.Sin(x * 2.3f) * Mathf.Cos(z * 1.9f);
                float gx = cx + lx, gz = cz + lz;
                float ground = Ground(gx, gz) - cy;
                return new Vector3(lx, ground + 0.06f + hump + ripple, lz);
            };
            MeshBuilder netMb = ProceduralLitter.NetSheet(nx, nz, cell, surface, 0.0075f, 77, 0.07f);
            var netBody = Child("NetBody", netRoot.transform);
            PrefabKit.AddMesh(netBody, lib.SaveMesh("Hazard/ghost_net", netMb), lib.M["net"]);
            var floatsMb = new MeshBuilder();
            for (int i = 0; i <= nx; i += 3) floatsMb.Sphere(surface(i * cell, 0f) + Vector3.up * 0.04f, new Vector3(0.07f, 0.045f, 0.045f), 6, 10);
            PrefabKit.AddMesh(Child("NetFloats", netBody.transform), lib.SaveMesh("Hazard/ghost_net_floats", floatsMb, true), lib.M["net_float"]);

            // the turtle
            Vector3 turtlePos = new Vector3(cx - 2.2f, Ground(cx - 2.2f, cz - 0.3f) + 0.42f, cz - 0.3f);
            var turtleGo = Inst("sea_turtle", lifeRoot, turtlePos, Quaternion.Euler(0f, -35f, 6f), 1.0f); // facing the approach
            var turtle = turtleGo.GetComponent<SeaTurtle>();

            // a pool of filtered sunlight on the trapped animal so this story beat reads from a distance
            var lightGo = Child("TurtleLight", lifeRoot);
            lightGo.transform.position = turtlePos + new Vector3(0.8f, 3.6f, 1.0f);
            lightGo.transform.rotation = Quaternion.LookRotation(turtlePos - lightGo.transform.position);
            var tl = Add<Light>(lightGo);
            tl.type = LightType.Spot; tl.range = 9.5f; tl.spotAngle = 80f; tl.innerSpotAngle = 40f;
            tl.intensity = 34f; tl.color = new Color(0.78f, 0.95f, 1f); tl.shadows = LightShadows.None;
            var route = Child("TurtleRoute", lifeRoot).transform;
            var wps = new List<UnityEngine.Object>();
            Vector3[] wp = { new Vector3(cx - 14f, -9f, cz + 8f), new Vector3(-6f, -8f, -20f), new Vector3(Site.Reef.x - 14f, -6.5f, Site.Reef.y - 18f), new Vector3(Site.Reef.x + 6f, -6f, Site.Reef.y - 4f), new Vector3(Site.Reef.x + 14f, -7f, Site.Reef.y - 22f), new Vector3(cx + 4f, -10f, cz + 6f) };
            for (int i = 0; i < wp.Length; i++) wps.Add(Child("WP" + i, route, wp[i]).transform);
            PrefabKit.SetRefs(turtle, "route", wps);

            // strands
            var strandObjs = new List<UnityEngine.Object>();
            var ropeMat = lib.M["net_rope"];
            var ga = netRoot.AddComponent<GhostNet>();
            Vector3[] fromTurtle =
            {
                turtleGo.transform.TransformPoint(new Vector3(-0.42f, 0.07f, 0.26f)),
                turtleGo.transform.TransformPoint(new Vector3(0.42f, 0.07f, 0.26f)),
                turtleGo.transform.TransformPoint(new Vector3(0.22f, 0.06f, -0.4f)),
            };
            Vector3[] toNet =
            {
                new Vector3(cx - 0.9f, cy + 1.25f, cz - 0.6f), new Vector3(cx - 1.2f, cy + 1.05f, cz - 1.5f), new Vector3(cx - 0.6f, cy + 1.2f, cz + 0.5f),
            };
            for (int i = 0; i < 3; i++)
            {
                var strandGo = Child("Strand_" + (i + 1), netRoot.transform);
                strandGo.transform.position = (fromTurtle[i] + toNet[i]) * 0.5f;
                var mb = new MeshBuilder();
                var path = new List<Vector3>();
                for (int k = 0; k <= 10; k++)
                {
                    float t = k / 10f;
                    Vector3 p = Vector3.Lerp(fromTurtle[i], toNet[i], t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * 0.1f);
                    path.Add(strandGo.transform.InverseTransformPoint(p));
                }
                mb.Tube(path, _ => 0.032f, 6, true, true, 5f);
                var vis = Child("Visual", strandGo.transform);
                PrefabKit.AddMesh(vis, lib.SaveMesh("Hazard/strand_" + (i + 1), mb), ropeMat);
                var colGo = Child("Hit", strandGo.transform);
                Vector3 axis = (toNet[i] - fromTurtle[i]);
                colGo.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);
                var cc = Add<CapsuleCollider>(colGo);
                cc.direction = 1; cc.radius = 0.2f; cc.height = axis.magnitude;
                var burst = PrefabKit.MakePs("Snap", strandGo.transform, new PrefabKit.PsSpec
                {
                    material = lib.M["ps_puff"], rate = 0f, lifetime = new Vector2(0.6f, 1.2f), speed = new Vector2(0.2f, 0.8f), size = new Vector2(0.05f, 0.12f),
                    start = new Color(1f, 1f, 1f, 0.8f), gravity = -0.05f, maxParticles = 30, world = true, growth = 2f,
                    shape = ParticleSystemShapeType.Sphere, shapeRadius = 0.1f, loop = false, playOnAwake = false,
                });
                var em = burst.emission; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
                var ns = Add<NetStrand>(strandGo);
                PrefabKit.SetRef(ns, "net", ga);
                PrefabKit.SetRef(ns, "settings", lib.Settings);
                PrefabKit.SetRef(ns, "visual", vis.transform);
                PrefabKit.SetRef(ns, "snapBurst", burst);
                strandObjs.Add(ns);
            }

            // net remnants that appear once the turtle is free
            var rest = new List<UnityEngine.Object>();
            for (int i = 0; i < 3; i++)
            {
                float x = cx + R(-2.5f, 2.5f), z = cz + R(-2.5f, 2.5f);
                var rem = PlaceLitter("net_remnant", x, z, netRoot.transform, 1f, 1f, false);
                rest.Add(rem.GetComponent<WasteItem>());
            }
            PrefabKit.SetRefs(ga, "strands", strandObjs);
            PrefabKit.SetRef(ga, "turtle", turtle);
            PrefabKit.SetRef(ga, "netBody", netBody.transform);
            PrefabKit.SetRefs(ga, "leftovers", rest);
        }

        void PlaceRock(string key, Vector3 pos, float height, float yaw)
        {
            var go = Inst(key, hazardRoot, pos, Quaternion.Euler(0f, yaw, 0f));
            Bounds b = PrefabKit.RendererBounds(go);
            float k = height / Mathf.Max(0.01f, b.size.y);
            go.transform.localScale = Vector3.one * k;
            b = PrefabKit.RendererBounds(go);
            go.transform.position += Vector3.up * (Ground(pos.x, pos.z) - b.min.y - b.size.y * 0.12f);
        }

        // ------------------------------------------------------------------ life

        void BuildLife()
        {
            AssetUtil.Log("Populating marine life…");
            var corals = Child("Coral", lifeRoot).transform;
            (string key, float w, float smin, float smax)[] types =
            {
                ("coral_branch_a", 30f, 0.8f, 1.7f), ("coral_branch_b", 20f, 0.8f, 1.6f), ("coral_branch_c", 10f, 0.7f, 1.4f),
                ("coral_brain", 22f, 0.55f, 1.1f), ("coral_table", 18f, 0.8f, 1.5f),
            };
            float totalW = types.Sum(t => t.w);
            var spots = new List<Vector2>();
            int made = 0, guard = 0;
            while (made < 170 && guard++ < 4000)
            {
                Vector2 p = InDisc(Site.Reef, 30f);
                if (Site.ReefMask(p.x, p.y) < 0.22f) continue;
                if (spots.Any(s => Vector2.Distance(s, p) < 1.5f)) continue;
                if (Site.Dist(p.x, p.y, Site.Station) < 10f) continue;
                spots.Add(p);
                float pick = R(0f, totalW), acc = 0f;
                var t = types[0];
                foreach (var ty in types) { acc += ty.w; if (pick <= acc) { t = ty; break; } }
                SpawnCoral(t.key, p, R(t.smin, t.smax), corals);
                made++;
            }
            // coral beside the leaking drums (shows bleaching close to the source)
            for (int i = 0; i < 12; i++)
            {
                Vector2 p = InDisc(new Vector2(Site.Leak.x + 2f, Site.Leak.y - 2f), 10f);
                if (spots.Any(s => Vector2.Distance(s, p) < 1.8f)) continue;
                spots.Add(p);
                var t = types[RI(0, types.Length)];
                SpawnCoral(t.key, p, R(t.smin, t.smax), corals);
            }
            AssetUtil.Log("Coral colonies: " + corals.childCount);

            // seagrass + kelp
            var veg = Child("Vegetation", lifeRoot).transform;
            for (int i = 0; i < 70; i++)
            {
                Vector2 c = i < 38 ? Site.Meadow : (i < 54 ? Site.Station + new Vector2(R(-40f, 40f), R(-26f, 40f)) : Site.Leak + new Vector2(R(-20f, 20f), R(-14f, 14f)));
                Vector2 p = InDisc(c, i < 38 ? 22f : 14f);
                if (Site.ReefMask(p.x, p.y) > 0.5f || Site.Dist(p.x, p.y, Site.Station) < 8f) continue;
                float gy = Ground(p.x, p.y);
                var g = Inst(RI(0, 2) == 0 ? "seagrass_a" : "seagrass_b", veg, new Vector3(p.x, gy, p.y), Quaternion.Euler(0f, R(0f, 360f), 0f), R(0.8f, 1.5f));
                var vp = g.GetComponent<VegetationPatch>();
                PrefabKit.SetFloat(vp, "weight", 0.6f);
            }
            for (int i = 0; i < 24; i++)
            {
                Vector2 p = InDisc(Site.Kelp, 17f);
                float gy = Ground(p.x, p.y);
                var k = Inst(RI(0, 2) == 0 ? "kelp_a" : "kelp_b", veg, new Vector3(p.x, gy - 0.05f, p.y), Quaternion.Euler(0f, R(0f, 360f), 0f), R(0.8f, 1.3f));
                PrefabKit.SetFloat(k.GetComponent<VegetationPatch>(), "weight", 1f);
            }

            // fish schools
            var schools = Child("Schools", lifeRoot).transform;
            School(schools, "Chromis_ReefCrest", "fish_chromis", 22, Site.Reef + new Vector2(2f, 0f), 12f, 0.26f, 1.1f, 1.3f, 5.5f, true, 1.2f);
            School(schools, "Bait_ReefMid", "fish_bait", 26, Site.Reef + new Vector2(-16f, 14f), 13f, 0.2f, 1.4f, 1.0f, 6f, true, 1.0f);
            School(schools, "Barramundi_ReefBase", "fish_barramundi", 4, Site.Reef + new Vector2(18f, -10f), 12f, 0.55f, 1.2f, 0.7f, 3.5f, true, 0.8f);
            School(schools, "Chromis_Kelp", "fish_chromis", 14, Site.Kelp, 10f, 0.24f, 1.5f, 1.1f, 5f, true, 0.8f);
            School(schools, "Bait_Dump", "fish_bait", 18, Site.Dump + new Vector2(20f, -4f), 11f, 0.2f, 1.4f, 1.0f, 4.5f, true, 1.0f);
            School(schools, "Barramundi_Station", "fish_barramundi", 3, new Vector2(6f, 12f), 9f, 0.5f, 1.2f, 0.6f, 4f, true, 0.7f);
            School(schools, "Chromis_NetRocks", "fish_chromis", 12, Site.Net + new Vector2(-6f, 8f), 8f, 0.24f, 1.4f, 1.0f, 4f, true, 0.7f);

            // jellyfish
            var jellies = Child("Jellyfish", lifeRoot).transform;
            Vector3[] jh = { new Vector3(10f, 0f, 16f), new Vector3(-6f, 0f, 26f), new Vector3(20f, 0f, 30f), new Vector3(-24f, 0f, 14f), new Vector3(26f, 0f, -8f), new Vector3(2f, 0f, -4f) };
            foreach (Vector3 h in jh)
            {
                var j = Inst("jellyfish", jellies, new Vector3(h.x, R(-6f, -3f), h.z), Quaternion.identity, R(0.35f, 0.6f));
                var jd = j.GetComponent<JellyfishDrifter>();
                PrefabKit.SetVector3(jd, "home", new Vector3(h.x, 0f, h.z));
                PrefabKit.SetFloat(jd, "range", 8f);
                PrefabKit.SetVector2(jd, "depthRange", new Vector2(-7.5f, -2.5f));
            }
        }

        void SpawnCoral(string key, Vector2 p, float scale, Transform parent)
        {
            float gy = Ground(p.x, p.y);
            var go = Inst(key, parent, new Vector3(p.x, gy - 0.04f, p.y), Quaternion.Euler(0f, R(0f, 360f), 0f), scale);
            var cc = go.GetComponent<CoralColony>();
            PrefabKit.SetFloat(cc, "weight", 1f);
            PrefabKit.SetFloat(cc, "sensitivity", R(0.85f, 1.2f));
        }

        void School(Transform parent, string name, string fishKey, int count, Vector2 home, float radius, float length, float hoverLow, float speed, float hoverHigh, bool shy, float weight)
        {
            var go = Child(name, parent, new Vector3(home.x, 0f, home.y));
            var fs = Add<FishSchool>(go);
            float gy = Ground(home.x, home.y);
            PrefabKit.SetRef(fs, "fishPrefab", lib.P[fishKey]);
            PrefabKit.SetInt(fs, "maxFish", count);
            PrefabKit.SetVector3(fs, "home", new Vector3(home.x, gy + 2f, home.y));
            PrefabKit.SetFloat(fs, "homeRadius", radius);
            PrefabKit.SetVector2(fs, "depthBand", new Vector2(gy + hoverLow, gy + hoverHigh));
            PrefabKit.SetFloat(fs, "baseSpeed", speed);
            PrefabKit.SetFloat(fs, "fishLength", length);
            PrefabKit.SetBool(fs, "shy", shy);
            PrefabKit.SetFloat(fs, "weight", weight);
        }

        // ------------------------------------------------------------------ systems

        void BuildSystems()
        {
            var go = sysRoot.gameObject;
            currents = Add<OceanCurrentField>(go); PrefabKit.SetRef(currents, "settings", lib.Settings);
            field = Add<PollutionField>(go); PrefabKit.SetRef(field, "settings", lib.Settings);
            atmosphere = Add<UnderwaterAtmosphere>(go);
            PrefabKit.SetRef(atmosphere, "viewCamera", cam); PrefabKit.SetRef(atmosphere, "sun", sun); PrefabKit.SetRef(atmosphere, "settings", lib.Settings);
            ecosystem = Add<EcosystemManager>(go); PrefabKit.SetRef(ecosystem, "settings", lib.Settings);
            score = Add<ScoreSystem>(go); PrefabKit.SetRef(score, "settings", lib.Settings);
            codex = Add<CodexSystem>(go); PrefabKit.SetRef(codex, "database", lib.Codex);
            quiz = Add<QuizSystem>(go); PrefabKit.SetRef(quiz, "bank", lib.Quiz); PrefabKit.SetRef(quiz, "settings", lib.Settings);
            missions = Add<MissionManager>(go);
            PrefabKit.SetRefs(missions, "definitions", lib.Missions);
            PrefabKit.SetRef(missions, "settings", lib.Settings);
            PrefabKit.SetRef(missions, "toolbelt", toolbelt);
            audio = Add<AudioDirector>(go);
            PrefabKit.SetRef(audio, "bank", lib.Audio);
            PrefabKit.SetRef(audio, "toolbelt", toolbelt);
            PrefabKit.SetRef(audio, "listenerFilter", lowPass);
            director = Add<ExperienceDirector>(go);
        }

        void WireDirector()
        {
            PrefabKit.SetRef(director, "settings", lib.Settings);
            PrefabKit.SetRef(director, "diver", diver);
            PrefabKit.SetRef(director, "toolbelt", toolbelt);
            PrefabKit.SetRef(director, "input", input);
            PrefabKit.SetRef(director, "missions", missions);
            PrefabKit.SetRef(director, "score", score);
            PrefabKit.SetRef(director, "ecosystem", ecosystem);
            PrefabKit.SetRef(director, "quiz", quiz);
            PrefabKit.SetRef(director, "diveStart", diveStart);
            PrefabKit.SetRef(director, "briefingVantage", vantage);
            PrefabKit.SetRef(director, "boat", boat);
        }

        // ------------------------------------------------------------------ UI Toolkit documents

        void BuildUi()
        {
            AssetUtil.Log("Creating UI documents…");
            PanelSettings ps = UiAssets.Panel;
            UIDocument Doc(string name, string view, int order)
            {
                var go = Child(name, uiRoot);
                var doc = Add<UIDocument>(go);
                doc.panelSettings = ps;
                doc.visualTreeAsset = UiAssets.View(view);
                doc.sortingOrder = order;
                return doc;
            }

            var hud = Doc("HUD", "Hud", 0).gameObject;
            var hc = Add<HudController>(hud);
            PrefabKit.SetRef(hc, "director", director); PrefabKit.SetRef(hc, "diver", diver); PrefabKit.SetRef(hc, "toolbelt", toolbelt);
            PrefabKit.SetRef(hc, "focus", focus); PrefabKit.SetRef(hc, "held", held); PrefabKit.SetRef(hc, "missions", missions);
            PrefabKit.SetRef(hc, "ecosystem", ecosystem); PrefabKit.SetRef(hc, "score", score); PrefabKit.SetRef(hc, "settings", lib.Settings);

            var codexGo = Doc("Codex", "Codex", 10).gameObject;
            PrefabKit.SetRef(Add<CodexController>(codexGo), "director", director);
            var pauseGo = Doc("Pause", "Pause", 20).gameObject;
            PrefabKit.SetRef(Add<PauseController>(pauseGo), "director", director);
            var quizGo = Doc("Quiz", "Quiz", 30).gameObject;
            PrefabKit.SetRef(Add<QuizController>(quizGo), "director", director);
            var resGo = Doc("Results", "Results", 40).gameObject;
            var rc = Add<ResultsController>(resGo);
            PrefabKit.SetRef(rc, "director", director); PrefabKit.SetRef(rc, "settings", lib.Settings);
            PrefabKit.SetRef(rc, "score", score); PrefabKit.SetRef(rc, "ecosystem", ecosystem);
            var briefGo = Doc("Briefing", "Briefing", 50).gameObject;
            PrefabKit.SetRef(Add<BriefingController>(briefGo), "director", director);
        }
    }
}
#endif
