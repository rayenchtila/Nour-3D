#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    public sealed partial class AssetLibrary
    {
        GameObject SavePrefabAt(GameObject root, string sub, string key)
        {
            GameObject p = AssetUtil.SavePrefab(root, Paths.Prefabs + "/" + sub + "/" + key + ".prefab");
            P[key] = p;
            return p;
        }

        // ------------------------------------------------------------------ marine life

        public void BuildLifePrefabs()
        {
            AssetUtil.Log("Building marine life prefabs…");

            // fish ---------------------------------------------------------------
            Mesh chromis = SaveMesh("Life/fish_chromis", ProceduralLife.SmallFish(0.28f, 0.13f));
            Mesh bait = SaveMesh("Life/fish_bait", ProceduralLife.SmallFish(0.2f, 0.1f, 0.15f, 0.11f));
            Mesh barra = SaveMesh("Life/fish_barramundi", ProceduralLife.BarramundiFromBytes(Paths.ThirdParty + "/Khronos/BarramundiFish/barramundi.mesh.bytes"), true);
            foreach (var (key, mesh, mat) in new[] { ("fish_chromis", chromis, M["fish_chromis"]), ("fish_bait", bait, M["fish_bait"]), ("fish_barramundi", barra, M["fish_barra"]) })
            {
                var root = PrefabKit.New(key);
                PrefabKit.AddMesh(root, mesh, mat);
                SavePrefabAt(root, "Life", key);
            }
            // dead fish: belly-up, grey, only visible where the water is poisoned
            var deadMat = new Material(M["fish_bait"]) { name = "M_Fish_Dead" };
            deadMat.SetFloat("_Health", 0.0f);
            Mats.SetAnim(deadMat, "None", 0f, 0f, 1f, 1f);
            M["fish_dead"] = Mats.Save(deadMat);
            {
                var root = PrefabKit.New("fish_dead");
                var vis = PrefabKit.New("Visual", root.transform, Vector3.zero, Quaternion.Euler(0f, 0f, 168f), Vector3.one);
                PrefabKit.AddMesh(vis, bait, M["fish_dead"]);
                var dead = root.AddComponent<DeadFish>();
                PrefabKit.SetRefs(dead, "renderers", new UnityEngine.Object[] { vis.GetComponent<MeshRenderer>() });
                SavePrefabAt(root, "Life", "fish_dead");
            }

            // jellyfish ------------------------------------------------------------
            {
                Mesh jm = SaveMesh("Life/jellyfish", ProceduralLife.Jellyfish(2));
                var root = PrefabKit.New("jellyfish");
                var vis = PrefabKit.New("Visual", root.transform);
                var mr = PrefabKit.AddMesh(vis, jm, M["jelly"]);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                root.AddComponent<JellyfishDrifter>();
                SavePrefabAt(root, "Life", "jellyfish");
            }

            BuildTurtlePrefab();

            // coral ------------------------------------------------------------------
            foreach (var (key, mb, matKey, colKind) in new[]
            {
                ("coral_branch_a", ProceduralLife.BranchingCoral(11), "coral_branch", ColliderKind.CapsuleY),
                ("coral_branch_b", ProceduralLife.BranchingCoral(23), "coral_branch2", ColliderKind.CapsuleY),
                ("coral_branch_c", ProceduralLife.BranchingCoral(37), "coral_brain", ColliderKind.CapsuleY),
                ("coral_brain", ProceduralLife.BrainCoral(5), "coral_brain", ColliderKind.Sphere),
                ("coral_table", ProceduralLife.TableCoral(8), "coral_table", ColliderKind.CapsuleY),
            })
            {
                Mesh mesh = SaveMesh("Life/" + key, mb, key == "coral_brain");
                var root = PrefabKit.New(key);
                var vis = PrefabKit.New("Visual", root.transform);
                var mr = PrefabKit.AddMesh(vis, mesh, M[matKey]);
                var col = root.AddComponent<CoralColony>();
                PrefabKit.AddCollider(root, colKind, PrefabKit.RendererBounds(root), 0.7f);
                PrefabKit.SetRefs(col, "renderers", new UnityEngine.Object[] { mr });
                SavePrefabAt(root, "Life", key);
            }

            // vegetation ---------------------------------------------------------------
            foreach (var (key, mb, matKey) in new[]
            {
                ("seagrass_a", ProceduralLife.SeagrassPatch(3, 38, 0.38f), "seagrass"),
                ("seagrass_b", ProceduralLife.SeagrassPatch(9, 28, 0.3f), "seagrass"),
                ("kelp_a", ProceduralLife.KelpClump(4, 5, 7f), "kelp"),
                ("kelp_b", ProceduralLife.KelpClump(12, 4, 5.2f), "kelp"),
            })
            {
                Mesh mesh = SaveMesh("Life/" + key, mb);
                var root = PrefabKit.New(key);
                var vis = PrefabKit.New("Visual", root.transform);
                var mr = PrefabKit.AddMesh(vis, mesh, M[matKey]);
                mr.shadowCastingMode = key.StartsWith("kelp") ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                var veg = root.AddComponent<VegetationPatch>();
                PrefabKit.SetRefs(veg, "renderers", new UnityEngine.Object[] { mr });
                SavePrefabAt(root, "Life", key);
            }
        }

        void BuildTurtlePrefab()
        {
            var root = PrefabKit.New("sea_turtle");
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var body = PrefabKit.New("Body", root.transform);
            PrefabKit.AddMesh(PrefabKit.New("Shell", body.transform), SaveMesh("Life/turtle_shell", ProceduralLife.TurtleShell(), true), M["turtle_shell"]);
            PrefabKit.AddMesh(PrefabKit.New("Chest", body.transform), SaveMesh("Life/turtle_body", ProceduralLife.TurtleBody(), true), M["turtle_skin"]);

            var head = PrefabKit.New("Head", body.transform, new Vector3(0f, 0.07f, 0.42f));
            PrefabKit.AddMesh(head, SaveMesh("Life/turtle_head", ProceduralLife.TurtleHead(), true), M["turtle_skin"]);
            Mesh eye = SaveMesh("Life/turtle_eye", Eye());
            foreach (float side in new[] { -1f, 1f })
                PrefabKit.AddMesh(PrefabKit.New("Eye", head.transform, new Vector3(side * 0.062f, 0.02f, 0.2f)), eye, M["eye"]);

            Mesh ffl = SaveMesh("Life/turtle_flipper_f_left", ProceduralLife.Flipper(0.34f, 0.17f, true), true);
            Mesh ffr = SaveMesh("Life/turtle_flipper_f_right", ProceduralLife.Flipper(0.34f, 0.17f, false), true);
            Mesh rfl = SaveMesh("Life/turtle_flipper_r_left", ProceduralLife.Flipper(0.18f, 0.11f, true), true);
            Mesh rfr = SaveMesh("Life/turtle_flipper_r_right", ProceduralLife.Flipper(0.18f, 0.11f, false), true);
            var fl = PrefabKit.New("FlipperFrontL", body.transform, new Vector3(-0.2f, 0.06f, 0.26f));
            var fr = PrefabKit.New("FlipperFrontR", body.transform, new Vector3(0.2f, 0.06f, 0.26f));
            var rl = PrefabKit.New("FlipperRearL", body.transform, new Vector3(-0.16f, 0.05f, -0.30f));
            var rr = PrefabKit.New("FlipperRearR", body.transform, new Vector3(0.16f, 0.05f, -0.30f));
            PrefabKit.AddMesh(fl, ffl, M["turtle_skin"]); PrefabKit.AddMesh(fr, ffr, M["turtle_skin"]);
            PrefabKit.AddMesh(rl, rfl, M["turtle_skin"]); PrefabKit.AddMesh(rr, rfr, M["turtle_skin"]);

            var bubbles = PrefabKit.MakePs("Distress", head.transform, new PrefabKit.PsSpec
            {
                material = M["ps_bubble"], rate = 6f, lifetime = new Vector2(3f, 6f), speed = new Vector2(0.25f, 0.5f), size = new Vector2(0.015f, 0.04f),
                start = Color.white, gravity = -0.05f, maxParticles = 60, world = true, noiseStrength = 0.2f, noiseFrequency = 0.8f, growth = 1f,
                shape = UnityEngine.ParticleSystemShapeType.Sphere, shapeRadius = 0.05f, loop = true, playOnAwake = false,
            });
            bubbles.transform.localPosition = new Vector3(0f, 0.04f, 0.2f);

            var cc = root.AddComponent<CapsuleCollider>();
            cc.direction = 2; cc.center = new Vector3(0f, 0.09f, 0.05f); cc.radius = 0.3f; cc.height = 1.1f;
            var t = root.AddComponent<SeaTurtle>();
            PrefabKit.SetRef(t, "body", body.transform);
            PrefabKit.SetRef(t, "head", head.transform);
            PrefabKit.SetRefs(t, "frontFlippers", new UnityEngine.Object[] { fl.transform, fr.transform });
            PrefabKit.SetRefs(t, "rearFlippers", new UnityEngine.Object[] { rl.transform, rr.transform });
            PrefabKit.SetRef(t, "distressBubbles", bubbles);
            SavePrefabAt(root, "Life", "sea_turtle");
        }

        static MeshBuilder Eye()
        {
            var b = new MeshBuilder();
            b.Sphere(Vector3.zero, new Vector3(0.012f, 0.012f, 0.012f), 6, 10);
            return b;
        }

        // ------------------------------------------------------------------ rocks

        public void BuildRockPrefabs()
        {
            AssetUtil.Log("Building rock prefabs…");
            for (int i = 0; i < 6; i++)
            {
                string key = "rock_p" + i;
                Mesh mesh = SaveMesh("Rocks/" + key, ProceduralLife.Rock(i * 7 + 3, 0.5f + i * 0.07f, 30, 1f), true);
                var root = PrefabKit.New(key);
                var mr = PrefabKit.AddMesh(root, mesh, M["rock_proc"]);
                var mc = root.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                SavePrefabAt(root, "Rocks", key);
            }
            foreach (var (key, id, mat, size) in new[] { ("rock_ph_07", "rock_07", "rock_07", 2.4f), ("rock_ph_09", "rock_09", "rock_09", 2.2f) })
            {
                var root = PrefabKit.New(key);
                GameObject inst = InstantiateFbx(id, size);
                inst.transform.SetParent(root.transform, false);
                // sit the rock on its base
                Bounds b = PrefabKit.RendererBounds(root);
                inst.transform.localPosition += Vector3.up * (-b.min.y - b.size.y * 0.08f);
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
                {
                    var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int k = 0; k < mats.Length; k++) mats[k] = M[mat];
                    r.sharedMaterials = mats;
                }
                foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>())
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
                SavePrefabAt(root, "Rocks", key);
            }
            // decoration shells
            {
                var root = PrefabKit.New("shell_lambis");
                VisPh(root.transform, "lambis_shell", "lambis_shell", 0.2f);
                PrefabKit.AddCollider(root, ColliderKind.Sphere, PrefabKit.RendererBounds(root), 0.7f);
                SavePrefabAt(root, "Rocks", "shell_lambis");
            }
        }

        // ------------------------------------------------------------------ recovery station

        Texture2D BinLabelTexture(BinCategory c)
        {
            string path = Paths.Textures + "/BinLabels/label_" + c + ".png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            Color col = c.ColorValue();
            Texture2D tex = ProceduralTextures.Make(512, 128, (u, v) => Color.Lerp(col * 0.9f, Color.white, v > 0.9f || v < 0.1f ? 0.5f : 0f));
            return AssetUtil.SavePng(tex, path, TexSettings.Color(512));
        }

        Texture2D SignTexture()
        {
            string path = Paths.Textures + "/BinLabels/sign_station.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            Texture2D tex = ProceduralTextures.Make(1024, 160, (u, v) => new Color(0.04f, 0.13f, 0.18f, 1f));
            return AssetUtil.SavePng(tex, path, TexSettings.Color(1024));
        }

        public void BuildStationPrefab()
        {
            AssetUtil.Log("Building recovery station…");
            var root = PrefabKit.New("recovery_station");

            // structure
            var frame = new MeshBuilder();
            foreach (float x in new[] { -3.55f, 3.55f })
                foreach (float z in new[] { -1.3f, 1.7f })
                    frame.Box(new Vector3(x, 1.44f, z), new Vector3(0.14f, 2.6f, 0.14f));
            foreach (float z in new[] { -1.3f, 1.7f }) frame.Box(new Vector3(0f, 2.6f, z), new Vector3(7.4f, 0.12f, 0.12f));
            foreach (float x in new[] { -3.55f, 3.55f }) frame.Box(new Vector3(x, 2.6f, 0.2f), new Vector3(0.12f, 0.12f, 3.1f));
            frame.Box(new Vector3(0f, 2.6f, 0.2f), new Vector3(0.1f, 0.1f, 3.1f));
            Mesh frameMesh = SaveMesh("Station/frame", frame);
            var frameGo = PrefabKit.New("Frame", root.transform);
            PrefabKit.AddMesh(frameGo, frameMesh, M["frame"]);
            foreach (float x in new[] { -3.55f, 3.55f })
                foreach (float z in new[] { -1.3f, 1.7f })
                {
                    var bc = frameGo.AddComponent<BoxCollider>();
                    bc.center = new Vector3(x, 1.44f, z); bc.size = new Vector3(0.14f, 2.6f, 0.14f);
                }

            var plat = new MeshBuilder();
            plat.Box(new Vector3(0f, 0.07f, 0.2f), new Vector3(7.6f, 0.14f, 3.5f), 0.22f);
            var platGo = PrefabKit.New("Platform", root.transform);
            PrefabKit.AddMesh(platGo, SaveMesh("Station/platform", plat), M["grating"]);
            var pc = platGo.AddComponent<BoxCollider>();
            pc.center = new Vector3(0f, 0.07f, 0.2f); pc.size = new Vector3(7.6f, 0.14f, 3.5f);

            // lamp bar + sign + lift bag
            var lamp = new MeshBuilder();
            lamp.Box(new Vector3(0f, 2.5f, -1.3f), new Vector3(6.4f, 0.06f, 0.08f));
            PrefabKit.AddMesh(PrefabKit.New("LampBar", root.transform), SaveMesh("Station/lamp", lamp), M["lamp"]);
            M["sign"] = Mats.LitOpaque("M_StationSign", Color.white, 0f, 0.2f, SignTexture(), emission: Color.white * 0.45f);
            var sign = new MeshBuilder();
            sign.Panel(new Vector3(0f, 2.05f, -1.36f), Vector3.back, Vector3.up, 3.6f, 0.56f);
            PrefabKit.AddMesh(PrefabKit.New("Sign", root.transform), SaveMesh("Station/sign", sign), M["sign"]);

            var bag = new MeshBuilder();
            var bagProf = new List<Vector2>();
            for (int i = 0; i <= 12; i++) { float a = i / 12f * Mathf.PI; bagProf.Add(new Vector2(Mathf.Sin(a) * 0.5f, 3.2f + (1f - Mathf.Cos(a)) * 0.5f)); }
            bag.Lathe(bagProf, 20, 80f);
            foreach (float x in new[] { -3.55f, 3.55f })
                foreach (float z in new[] { -1.3f, 1.7f })
                    bag.Tube(new[] { new Vector3(x, 2.62f, z), new Vector3(x * 0.1f, 3.5f, z * 0.1f + 0.2f * (1f - Mathf.Sign(z) * 0f)) }, _ => 0.012f, 5, false, false);
            PrefabKit.AddMesh(PrefabKit.New("LiftBag", root.transform), SaveMesh("Station/liftbag", bag, true), M["balloon"]);

            // lights
            foreach (float x in new[] { -2.2f, 2.2f })
            {
                var l = PrefabKit.New("Spot", root.transform, new Vector3(x, 2.45f, -0.5f), Quaternion.Euler(75f, 0f, 0f));
                var light = l.AddComponent<Light>();
                light.type = LightType.Spot; light.range = 9f; light.spotAngle = 105f; light.innerSpotAngle = 60f;
                light.intensity = 38f; light.color = new Color(0.8f, 0.95f, 1f); light.shadows = LightShadows.None;
            }

            // bins
            var glow = new List<Renderer>();
            var cats = (BinCategory[])Enum.GetValues(typeof(BinCategory));
            for (int i = 0; i < cats.Length; i++)
            {
                BinCategory c = cats[i];
                float x = (i - 2) * 1.45f;
                var bin = PrefabKit.New("Bin_" + c, root.transform, new Vector3(x, 0.14f, 0.3f));
                var walls = new MeshBuilder();
                walls.Box(new Vector3(0f, 0.0375f, 0f), new Vector3(1.2f, 0.075f, 1.0f));
                walls.Box(new Vector3(-0.5625f, 0.475f, 0f), new Vector3(0.075f, 0.95f, 1.0f));
                walls.Box(new Vector3(0.5625f, 0.475f, 0f), new Vector3(0.075f, 0.95f, 1.0f));
                walls.Box(new Vector3(0f, 0.475f, -0.4625f), new Vector3(1.05f, 0.95f, 0.075f));
                walls.Box(new Vector3(0f, 0.475f, 0.4625f), new Vector3(1.05f, 0.95f, 0.075f));
                var wallGo = PrefabKit.New("Walls", bin.transform);
                PrefabKit.AddMesh(wallGo, SaveMesh("Station/bin_walls", walls), M["bin_" + c]);
                foreach (var (cx, cy, cz, sx, sy, sz) in new[] { (0f, 0.0375f, 0f, 1.2f, 0.075f, 1f), (-0.5625f, 0.475f, 0f, 0.075f, 0.95f, 1f), (0.5625f, 0.475f, 0f, 0.075f, 0.95f, 1f), (0f, 0.475f, -0.4625f, 1.05f, 0.95f, 0.075f), (0f, 0.475f, 0.4625f, 1.05f, 0.95f, 0.075f) })
                {
                    var bc = bin.AddComponent<BoxCollider>();
                    bc.center = new Vector3(cx, cy, cz); bc.size = new Vector3(sx, sy, sz);
                }
                var rim = new MeshBuilder();
                rim.Box(new Vector3(0f, 0.955f, -0.4625f), new Vector3(1.2f, 0.03f, 0.075f));
                rim.Box(new Vector3(0f, 0.955f, 0.4625f), new Vector3(1.2f, 0.03f, 0.075f));
                rim.Box(new Vector3(-0.5625f, 0.955f, 0f), new Vector3(0.075f, 0.03f, 1.0f));
                rim.Box(new Vector3(0.5625f, 0.955f, 0f), new Vector3(0.075f, 0.03f, 1.0f));
                var rimGo = PrefabKit.New("Rim", bin.transform);
                MeshRenderer rimR = PrefabKit.AddMesh(rimGo, SaveMesh("Station/bin_rim", rim), M["bin_" + c]);
                glow.Add(rimR);

                // label (placeholder is replaced by the baked UI-Toolkit render)
                Texture2D lt = BinLabelTexture(c);
                Material lm = Mats.LitOpaque("M_BinLabel_" + c, Color.white, 0f, 0.2f, lt, emission: Color.white * 0.5f);
                lm.SetTexture("_EmissionMap", lt);
                EditorUtility.SetDirty(lm);
                var label = new MeshBuilder();
                label.Panel(new Vector3(0f, 0.6f, -0.505f), Vector3.back, Vector3.up, 0.95f, 0.26f);
                PrefabKit.AddMesh(PrefabKit.New("Label", bin.transform), SaveMesh("Station/bin_label", label), lm);

                // fill indicator
                var fill = new MeshBuilder();
                fill.Box(new Vector3(0f, 0.4f, 0f), new Vector3(0.9f, 0.8f, 0.7f));
                var fillGo = PrefabKit.New("Fill", bin.transform, new Vector3(0f, 0.075f, 0f), Quaternion.identity, new Vector3(1f, 0.08f, 1f));
                PrefabKit.AddMesh(fillGo, SaveMesh("Station/bin_fill", fill), M["bin_fill"]);

                var mouth = PrefabKit.New("Mouth", bin.transform, new Vector3(0f, 0.8f, 0f));
                var trig = bin.AddComponent<BoxCollider>();
                trig.isTrigger = true; trig.center = new Vector3(0f, 0.7f, 0f); trig.size = new Vector3(1.0f, 0.8f, 0.8f);

                var accept = PrefabKit.MakePs("Accept", bin.transform, new PrefabKit.PsSpec
                {
                    material = M["ps_spark"], rate = 0f, lifetime = new Vector2(0.8f, 1.4f), speed = new Vector2(0.4f, 1.2f), size = new Vector2(0.03f, 0.08f),
                    start = Color.white, gravity = -0.1f, maxParticles = 60, world = true, growth = 0.4f,
                    shape = UnityEngine.ParticleSystemShapeType.Hemisphere, shapeRadius = 0.3f, loop = false, playOnAwake = false,
                });
                var accEm = accept.emission; accEm.SetBursts(new[] { new UnityEngine.ParticleSystem.Burst(0f, 28) });
                var reject = PrefabKit.MakePs("Reject", bin.transform, new PrefabKit.PsSpec
                {
                    material = M["ps_red"], rate = 0f, lifetime = new Vector2(0.5f, 1f), speed = new Vector2(0.6f, 1.6f), size = new Vector2(0.03f, 0.07f),
                    start = Color.white, gravity = -0.05f, maxParticles = 40, world = true, growth = 0.4f,
                    shape = UnityEngine.ParticleSystemShapeType.Hemisphere, shapeRadius = 0.3f, loop = false, playOnAwake = false,
                });
                var rejEm = reject.emission; rejEm.SetBursts(new[] { new UnityEngine.ParticleSystem.Burst(0f, 20) });

                var wb = bin.AddComponent<WasteBin>();
                PrefabKit.SetEnum(wb, "category", (int)c);
                PrefabKit.SetRef(wb, "mouth", mouth.transform);
                PrefabKit.SetRef(wb, "fillVisual", fillGo.transform);
                PrefabKit.SetRefs(wb, "glowRenderers", new UnityEngine.Object[] { rimR });
                PrefabKit.SetRef(wb, "acceptBurst", accept);
                PrefabKit.SetRef(wb, "rejectBurst", reject);
            }

            var gm = PrefabKit.New("Marker", root.transform, new Vector3(0f, 1.8f, 0f));
            var marker = gm.AddComponent<GuidanceMarker>();
            PrefabKit.SetString(marker, "markerId", "station");
            PrefabKit.SetString(marker, "displayName", "Recovery station");
            SavePrefabAt(root, "Station", "recovery_station");
        }

        public void BuildSurfaceProps()
        {
            var buoy = PrefabKit.New("surface_buoy");
            var inst = InstantiateFbx("ocean_buoy", 1.5f);
            inst.transform.SetParent(buoy.transform, false);
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = M["ocean_buoy"];
                r.sharedMaterials = mats;
            }
            Bounds b = PrefabKit.RendererBounds(buoy);
            inst.transform.localPosition += Vector3.up * (-b.min.y - b.size.y * 0.32f); // two thirds above the waterline
            SavePrefabAt(buoy, "Station", "surface_buoy");

            var life = PrefabKit.New("lifebuoy_deco");
            VisPh(life.transform, "lifebuoy", "lifebuoy", 0.75f);
            SavePrefabAt(life, "Station", "lifebuoy_deco");
        }
    }
}
#endif
