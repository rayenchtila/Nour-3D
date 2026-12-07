#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    public sealed partial class AssetLibrary
    {
        // ------------------------------------------------------------------ Poly Haven model instance

        GameObject InstantiateFbx(string id, float targetLongest)
        {
            string path = PhModels + "/" + id + "/" + id + ".fbx";
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (fbx == null) throw new FileNotFoundException("Missing model " + path);
            GameObject inst = UnityEngine.Object.Instantiate(fbx);
            inst.name = "Model";
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;
            Bounds b = PrefabKit.RendererBounds(inst);
            float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (longest < 1e-5f) throw new InvalidOperationException("Empty model " + id);
            inst.transform.localScale *= targetLongest / longest;
            b = PrefabKit.RendererBounds(inst);
            inst.transform.position -= b.center;
            return inst;
        }

        Renderer[] VisPh(Transform parent, string id, string matKey, float target)
        {
            GameObject inst = InstantiateFbx(id, target);
            inst.transform.SetParent(parent, false);
            var list = new List<Renderer>();
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = M[matKey];
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                list.Add(r);
            }
            return list.ToArray();
        }

        Renderer[] VisMesh(Transform parent, string name, Mesh mesh, params Material[] mats)
        {
            var go = PrefabKit.New(name, parent);
            return new Renderer[] { PrefabKit.AddMesh(go, mesh, mats) };
        }

        // ------------------------------------------------------------------ item assembly

        GameObject AssembleWaste(string prefabKey, string wasteId, Func<Transform, Renderer[]> visual, ColliderKind collider, float labelLift = 0.12f)
        {
            WasteType wt = Waste[wasteId];
            var root = new GameObject(prefabKey);
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = wt.massKg;
            root.AddComponent<BuoyantBody>();
            root.AddComponent<WasteItem>();
            Renderer[] renderers = visual(root.transform);

            Bounds b = PrefabKit.RendererBounds(root);
            PrefabKit.AddCollider(root, collider, b);

            GameObject proxy = PrefabKit.BuildHighlightProxy(root, M["outline"], prefabKey);
            var bb = root.GetComponent<BuoyantBody>();
            PrefabKit.SetRef(bb, "type", wt);
            PrefabKit.SetRef(bb, "settings", Settings);
            var wi = root.GetComponent<WasteItem>();
            PrefabKit.SetRef(wi, "type", wt);
            PrefabKit.SetRef(wi, "highlightProxy", proxy);
            PrefabKit.SetRefs(wi, "visuals", renderers);
            PrefabKit.SetVector3(wi, "labelOffset", new Vector3(0f, b.extents.y + labelLift, 0f));

            // VR: the same piece can be taken with the hands (XR Grab Interactable). It stays dormant on the desktop;
            // XRDebrisGrab switches it on when the VR rig is active and carries the game rules over.
            var grab = root.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            grab.interactionLayers = UnityEngine.XR.Interaction.Toolkit.InteractionLayerMask.GetMask("Default");
            grab.selectMode = UnityEngine.XR.Interaction.Toolkit.Interactables.InteractableSelectMode.Single;
            grab.movementType = UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.VelocityTracking;
            grab.useDynamicAttach = true;
            grab.throwOnDetach = true;
            grab.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractableFarAttachMode.Near;
            grab.enabled = false;
            var bridge = root.AddComponent<XRDebrisGrab>();
            PrefabKit.SetRef(bridge, "interactable", grab);
            return root;
        }

        GameObject SaveWaste(GameObject root, string key)
        {
            GameObject prefab = AssetUtil.SavePrefab(root, Paths.Prefabs + "/Waste/" + key + ".prefab");
            P[key] = prefab;
            return prefab;
        }

        public void BuildWastePrefabs()
        {
            AssetUtil.Log("Building litter prefabs…");
            var pet = SaveMesh("Litter/pet_bottle", ProceduralLitter.PetBottle());
            var can = SaveMesh("Litter/alu_can", ProceduralLitter.AluCan());
            var glass = SaveMesh("Litter/glass_bottle", ProceduralLitter.GlassBottle());
            var bagA = SaveMesh("Litter/bag_a", ProceduralLitter.Bag(0.42f, 0.30f, 0.11f, 1), true);
            var bagB = SaveMesh("Litter/bag_b", ProceduralLitter.Bag(0.38f, 0.27f, 0.10f, 7), true);
            var six = SaveMesh("Litter/six_pack", ProceduralLitter.SixPackRing());
            var cup = SaveMesh("Litter/cup", ProceduralLitter.Cup());
            var bucket = SaveMesh("Litter/bucket", ProceduralLitter.Bucket());
            var foamA = SaveMesh("Litter/foam_a", ProceduralLitter.FoamChunk(3), true);
            var rope = SaveMesh("Litter/rope", ProceduralLitter.RopeCoil(5));
            var netA = SaveMesh("Litter/net_remnant_a", ProceduralLitter.NetRemnant(2), true);
            var butts = SaveMesh("Litter/butts", ProceduralLitter.CigaretteButts(4));

            SaveWaste(AssembleWaste("pet_bottle", "pet_bottle", t => VisMesh(t, "Visual", pet, M["pet"], M["pet_cap"], M["pet_label"]), ColliderKind.CapsuleY), "pet_bottle");
            SaveWaste(AssembleWaste("alu_can", "alu_can", t => VisMesh(t, "Visual", can, M["can"]), ColliderKind.CapsuleY), "alu_can");
            SaveWaste(AssembleWaste("glass_bottle", "glass_bottle", t => VisMesh(t, "Visual", glass, M["glass"], M["beer_label"]), ColliderKind.CapsuleY), "glass_bottle");
            SaveWaste(AssembleWaste("plastic_bag", "plastic_bag", t => VisMesh(t, "Visual", bagA, M["bag_clear"]), ColliderKind.Box), "plastic_bag");
            SaveWaste(AssembleWaste("plastic_bag_blue", "plastic_bag", t => VisMesh(t, "Visual", bagB, M["bag_blue"]), ColliderKind.Box), "plastic_bag_blue");
            SaveWaste(AssembleWaste("six_pack_ring", "six_pack_ring", t => VisMesh(t, "Visual", six, M["sixpack"]), ColliderKind.Box), "six_pack_ring");
            SaveWaste(AssembleWaste("plastic_cup", "plastic_cup", t => VisMesh(t, "Visual", cup, M["cup"]), ColliderKind.CapsuleY), "plastic_cup");
            SaveWaste(AssembleWaste("plastic_bucket", "plastic_bucket", t => VisMesh(t, "Visual", bucket, M["bucket"]), ColliderKind.CapsuleY), "plastic_bucket");
            SaveWaste(AssembleWaste("foam_chunk", "foam_chunk", t => VisMesh(t, "Visual", foamA, M["foam"]), ColliderKind.Box), "foam_chunk");
            SaveWaste(AssembleWaste("rope_coil", "rope_coil", t => VisMesh(t, "Visual", rope, M["rope"]), ColliderKind.Box), "rope_coil");
            SaveWaste(AssembleWaste("net_remnant", "net_remnant", t => VisMesh(t, "Visual", netA, M["net_remnant"]), ColliderKind.Box), "net_remnant");
            SaveWaste(AssembleWaste("cigarette_butts", "cigarette_butts", t => VisMesh(t, "Visual", butts, M["butts"]), ColliderKind.Box), "cigarette_butts");

            // Poly Haven scans
            SaveWaste(AssembleWaste("tyre", "tyre", t => VisPh(t, "old_tyre", "old_tyre", 0.66f), ColliderKind.ConvexMesh), "tyre");
            SaveWaste(AssembleWaste("rubber_duck", "rubber_duck", t => VisPh(t, "rubber_duck_toy", "rubber_duck_toy", 0.11f), ColliderKind.Sphere), "rubber_duck");
            SaveWaste(AssembleWaste("plastic_crate", "plastic_crate", t => VisPh(t, "plastic_crate_02", "plastic_crate_02", 0.55f), ColliderKind.Box), "plastic_crate");
            SaveWaste(AssembleWaste("refuse_bag", "refuse_bag", t => VisPh(t, "trashbag", "trashbag", 0.6f), ColliderKind.Box), "refuse_bag");
            SaveWaste(AssembleWaste("plastic_drum", "plastic_drum", t => VisPh(t, "Barrel_02", "Barrel_02", 0.92f), ColliderKind.CapsuleY), "plastic_drum");
            SaveWaste(AssembleWaste("spray_cleaner", "spray_cleaner", t => VisPh(t, "multi_cleaner_bottle", "multi_cleaner_bottle", 0.29f), ColliderKind.CapsuleY), "spray_cleaner");
            SaveWaste(AssembleWaste("bleach_bottle", "bleach_bottle", t => VisPh(t, "bleach_bottle", "bleach_bottle", 0.30f), ColliderKind.CapsuleY), "bleach_bottle");
            SaveWaste(AssembleWaste("solvent_tin", "solvent_tin", t => VisPh(t, "cleaner_tin_01", "cleaner_tin_01", 0.22f), ColliderKind.CapsuleY), "solvent_tin");
            SaveWaste(AssembleWaste("oil_tin", "oil_tin", t => VisPh(t, "oil_tin", "oil_tin", 0.20f), ColliderKind.CapsuleY), "oil_tin");
            SaveWaste(AssembleWaste("fuel_jerrycan", "fuel_jerrycan", t => VisPh(t, "plastic_jerrycan", "plastic_jerrycan", 0.40f), ColliderKind.Box), "fuel_jerrycan");
            SaveWaste(AssembleWaste("rusty_can", "rusty_can", t => VisPh(t, "can_rusted", "can_rusted", 0.12f), ColliderKind.CapsuleY), "rusty_can");
            SaveWaste(AssembleWaste("scrap_jerrycan", "scrap_jerrycan", t => VisPh(t, "metal_jerrycan_green", "metal_jerrycan_green", 0.45f), ColliderKind.Box), "scrap_jerrycan");
            SaveWaste(AssembleWaste("wheel_rim", "wheel_rim", t => VisPh(t, "rusted_wheel_rim_01", "rusted_wheel_rim_01", 0.42f), ColliderKind.ConvexMesh), "wheel_rim");
            SaveWaste(AssembleWaste("drum_hazard", "leaking_drum", t => VisPh(t, "Barrel_01", "Barrel_01_oxide_green", 0.9f), ColliderKind.CapsuleY), "drum_hazard");

            BuildLeakingDrum();
        }

        void BuildLeakingDrum()
        {
            GameObject root = AssembleWaste("leaking_drum", "leaking_drum", t => VisPh(t, "Barrel_01", "Barrel_01_explosive", 0.9f), ColliderKind.CapsuleY, 0.3f);
            Bounds b = PrefabKit.RendererBounds(root);

            var emit = PrefabKit.New("EmitPoint", root.transform, new Vector3(0.12f, b.extents.y * 0.55f, 0.05f));
            var plume = PrefabKit.MakePs("Plume", emit.transform, new PrefabKit.PsSpec
            {
                material = M["ps_plume"], rate = 9f, lifetime = new Vector2(7f, 11f), speed = new Vector2(0.22f, 0.45f), size = new Vector2(0.45f, 0.95f),
                start = new Color(1f, 1f, 1f, 0.9f), gravity = -0.01f, maxParticles = 110, world = true, noiseStrength = 0.4f, noiseFrequency = 0.35f,
                growth = 2.4f, shape = UnityEngine.ParticleSystemShapeType.Cone, shapeRadius = 0.04f, shapeAngle = 16f, loop = true, playOnAwake = false, rotationSpeed = 0.25f,
            });
            plume.transform.localRotation = Quaternion.Euler(-70f, 0f, 0f);
            var drops = PrefabKit.MakePs("Droplets", emit.transform, new PrefabKit.PsSpec
            {
                material = M["ps_drop"], rate = 4f, lifetime = new Vector2(5f, 9f), speed = new Vector2(0.15f, 0.4f), size = new Vector2(0.03f, 0.07f),
                start = new Color(1f, 1f, 1f, 1f), gravity = -0.04f, maxParticles = 50, world = true, noiseStrength = 0.15f, noiseFrequency = 0.6f,
                growth = 1f, shape = UnityEngine.ParticleSystemShapeType.Sphere, shapeRadius = 0.05f, loop = true, playOnAwake = false,
            });

            // sealant clamp: a green band around the drum, enabled when sealed
            var clamp = PrefabKit.New("SealClamp", root.transform, new Vector3(0f, b.extents.y * 0.55f, 0f));
            var cb = new MeshBuilder();
            var ring = new List<Vector3>();
            for (int i = 0; i <= 28; i++) { float a = i / 28f * Mathf.PI * 2f; ring.Add(new Vector3(Mathf.Cos(a) * (b.extents.x + 0.012f), 0f, Mathf.Sin(a) * (b.extents.z + 0.012f))); }
            cb.Tube(ring, _ => 0.03f, 8, false, false);
            cb.Box(new Vector3(b.extents.x + 0.04f, 0f, 0f), new Vector3(0.08f, 0.09f, 0.1f));
            Mesh clampMesh = SaveMesh("Hazard/seal_clamp", cb);
            var clampMat = Mats.LitOpaque("M_SealClamp", new Color(0.2f, 0.85f, 0.45f), 0.1f, 0.5f, emission: new Color(0.1f, 0.5f, 0.25f));
            PrefabKit.AddMesh(clamp, clampMesh, clampMat);

            var leak = root.AddComponent<LeakSource>();
            PrefabKit.SetRef(leak, "settings", Settings);
            PrefabKit.SetRef(leak, "emitPoint", emit.transform);
            PrefabKit.SetRef(leak, "plume", plume);
            PrefabKit.SetRef(leak, "droplets", drops);
            PrefabKit.SetRef(leak, "clamp", clamp);
            SaveWaste(root, "leaking_drum");
        }
    }
}
#endif
