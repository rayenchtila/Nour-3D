#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanDiscovery.Pollution.EditorTools
{
    public enum ColliderKind { Box, CapsuleY, CapsuleLongest, Sphere, ConvexMesh }

    /// <summary>Shared helpers for building prefabs and scene objects from code.</summary>
    public static class PrefabKit
    {
        public static GameObject New(string name, Transform parent = null, Vector3? pos = null, Quaternion? rot = null, Vector3? scale = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos ?? Vector3.zero;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale ?? Vector3.one;
            return go;
        }

        public static MeshRenderer AddMesh(GameObject go, Mesh mesh, params Material[] mats)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            return mr;
        }

        // ------------------------------------------------------------------ serialized field access

        static SerializedProperty Prop(UnityEngine.Object target, string name, out SerializedObject so)
        {
            so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(name);
            if (p == null) throw new InvalidOperationException($"Property '{name}' not found on {target.GetType().Name}");
            return p;
        }

        public static void SetRef(UnityEngine.Object target, string name, UnityEngine.Object value)
        {
            var p = Prop(target, name, out var so);
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetRefs(UnityEngine.Object target, string name, IList<UnityEngine.Object> values)
        {
            var p = Prop(target, name, out var so);
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetFloat(UnityEngine.Object target, string name, float v)
        {
            var p = Prop(target, name, out var so);
            p.floatValue = v;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetInt(UnityEngine.Object target, string name, int v)
        {
            var p = Prop(target, name, out var so);
            p.intValue = v;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetBool(UnityEngine.Object target, string name, bool v)
        {
            var p = Prop(target, name, out var so);
            p.boolValue = v;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetString(UnityEngine.Object target, string name, string v)
        {
            var p = Prop(target, name, out var so);
            p.stringValue = v;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetVector3(UnityEngine.Object target, string name, Vector3 v)
        {
            var p = Prop(target, name, out var so);
            p.vector3Value = v;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetVector2(UnityEngine.Object target, string name, Vector2 v)
        {
            var p = Prop(target, name, out var so);
            p.vector2Value = v;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetEnum(UnityEngine.Object target, string name, int index)
        {
            var p = Prop(target, name, out var so);
            p.enumValueIndex = index;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ bounds & colliders

        public static Bounds RendererBounds(GameObject root, Func<Renderer, bool> filter = null)
        {
            bool has = false;
            Bounds b = new Bounds(root.transform.position, Vector3.zero);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is LineRenderer) continue;
                if (filter != null && !filter(r)) continue;
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        public static Collider AddCollider(GameObject root, ColliderKind kind, Bounds b, float shrink = 0.92f)
        {
            Vector3 c = root.transform.InverseTransformPoint(b.center);
            Vector3 s = b.size;
            switch (kind)
            {
                case ColliderKind.Box:
                {
                    var bc = root.AddComponent<BoxCollider>();
                    bc.center = c; bc.size = s * shrink;
                    return bc;
                }
                case ColliderKind.Sphere:
                {
                    var sc = root.AddComponent<SphereCollider>();
                    sc.center = c; sc.radius = Mathf.Max(s.x, s.y, s.z) * 0.5f * shrink;
                    return sc;
                }
                case ColliderKind.CapsuleY:
                case ColliderKind.CapsuleLongest:
                {
                    int axis = 1;
                    if (kind == ColliderKind.CapsuleLongest)
                        axis = s.x >= s.y && s.x >= s.z ? 0 : (s.y >= s.z ? 1 : 2);
                    float h = s[axis];
                    float r = 0.5f * (axis == 0 ? Mathf.Min(s.y, s.z) : axis == 1 ? Mathf.Min(s.x, s.z) : Mathf.Min(s.x, s.y)) * shrink;
                    var cc = root.AddComponent<CapsuleCollider>();
                    cc.direction = axis; cc.center = c; cc.radius = Mathf.Max(0.004f, r); cc.height = Mathf.Max(cc.radius * 2f, h * shrink);
                    return cc;
                }
                default:
                {
                    MeshCollider last = null;
                    foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.sharedMesh == null || mf.gameObject.name == "Highlight") continue;
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = true;
                        last = mc;
                    }
                    return last;
                }
            }
        }

        // ------------------------------------------------------------------ highlight proxy

        /// <summary>Creates an inactive child that renders a merged, smooth-normal copy of the object with the outline material.</summary>
        public static GameObject BuildHighlightProxy(GameObject root, Material outline, string meshName)
        {
            var combine = new List<CombineInstance>();
            Matrix4x4 inv = root.transform.worldToLocalMatrix;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null) continue;
                for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                    combine.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = inv * mf.transform.localToWorldMatrix });
            }
            var merged = new Mesh { name = meshName + "_outline", indexFormat = IndexFormat.UInt32 };
            merged.CombineMeshes(combine.ToArray(), true, true);
            SmoothNormals(merged);
            Mesh saved = AssetUtil.Save(merged, Paths.Meshes + "/Outline/" + meshName + "_outline.asset");

            var proxy = New("Highlight", root.transform);
            var mfp = proxy.AddComponent<MeshFilter>(); mfp.sharedMesh = saved;
            var mrp = proxy.AddComponent<MeshRenderer>();
            mrp.sharedMaterial = outline;
            mrp.shadowCastingMode = ShadowCastingMode.Off;
            mrp.receiveShadows = false;
            proxy.SetActive(false);
            return proxy;
        }

        static void SmoothNormals(Mesh m)
        {
            Vector3[] v = m.vertices, n = m.normals;
            if (n.Length != v.Length) { m.RecalculateNormals(); n = m.normals; }
            var acc = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
            for (int i = 0; i < v.Length; i++)
            {
                var k = Key(v[i]);
                acc[k] = acc.TryGetValue(k, out var cur) ? cur + n[i] : n[i];
            }
            var outN = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) outN[i] = acc[Key(v[i])].normalized;
            m.normals = outN;
        }

        // ------------------------------------------------------------------ particles

        public struct PsSpec
        {
            public Material material;
            public float rate;
            public Vector2 lifetime, speed, size;
            public Color start, end;
            public float gravity;
            public int maxParticles;
            public bool world;
            public float noiseStrength, noiseFrequency;
            public float growth;       // size multiplier at end of life (1 = constant)
            public ParticleSystemShapeType shape;
            public float shapeRadius, shapeAngle;
            public Vector3 shapeScale;
            public bool loop;
            public bool playOnAwake;
            public float rotationSpeed;
        }

        public static ParticleSystem MakePs(string name, Transform parent, PsSpec s)
        {
            var go = New(name, parent);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = s.loop;
            main.playOnAwake = s.playOnAwake;
            main.simulationSpace = s.world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.lifetime.x, s.lifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(s.speed.x, s.speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(s.size.x, s.size.y);
            main.startColor = s.start;
            main.gravityModifier = s.gravity;
            main.maxParticles = s.maxParticles <= 0 ? 200 : s.maxParticles;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = s.rate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = s.shape == 0 ? ParticleSystemShapeType.Sphere : s.shape;
            shape.radius = s.shapeRadius <= 0 ? 0.1f : s.shapeRadius;
            shape.angle = s.shapeAngle <= 0 ? 25f : s.shapeAngle;
            if (s.shapeScale != Vector3.zero) shape.scale = s.shapeScale;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            if (s.end.a > 0f)
            {
                var g2 = new Gradient();
                g2.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(s.end, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
                col.color = g2;
            }

            if (s.growth > 0f && !Mathf.Approximately(s.growth, 1f))
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f / s.growth), new Keyframe(1f, 1f)));
            }
            if (s.noiseStrength > 0f)
            {
                var n = ps.noise;
                n.enabled = true;
                n.strength = s.noiseStrength;
                n.frequency = s.noiseFrequency <= 0 ? 0.4f : s.noiseFrequency;
                n.quality = ParticleSystemNoiseQuality.Medium;
            }
            if (s.rotationSpeed != 0f)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-s.rotationSpeed, s.rotationSpeed);
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = s.material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.allowRoll = false;
            return ps;
        }
    }
}
#endif
