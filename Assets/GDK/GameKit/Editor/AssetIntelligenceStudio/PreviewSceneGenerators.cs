#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    // Do not instantiate prefabs containing arbitrary scripts. A namespace alone is not a trust boundary.
    internal static class PreviewPrefabPolicy
    {
        static readonly string[] UiTypes = { "Image", "RawImage", "Text", "Button", "Toggle", "Slider", "Scrollbar",
            "ScrollRect", "Mask", "RectMask2D", "CanvasScaler", "LayoutElement", "HorizontalLayoutGroup",
            "VerticalLayoutGroup", "GridLayoutGroup", "ContentSizeFitter", "AspectRatioFitter",
            "Outline", "Shadow", "GraphicRaycaster", "Selectable" };
        public static void Validate(GameObject prefab)
        {
            if (prefab == null || !EditorUtility.IsPersistent(prefab) ||
                AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(prefab)) != prefab)
                throw new PreviewUnsupportedException("Only a persistent main prefab/model root can be instantiated.");
            foreach (var component in prefab.GetComponentsInChildren<Component>(true))
            {
                if (component == null) throw new PreviewUnsupportedException("Prefab has missing scripts.");
                var type = component.GetType();
                if (component is MonoBehaviour)
                {
                    bool ui = type.Assembly == typeof(Image).Assembly && type.Namespace == "UnityEngine.UI" &&
                        UiTypes.Contains(type.Name);
                    bool text = type.Assembly == typeof(TMPro.TMP_Text).Assembly &&
                        (type == typeof(TMPro.TextMeshProUGUI) || type == typeof(TMPro.TextMeshPro));
                    if (!ui && !text) throw new PreviewUnsupportedException("Custom/non-allowlisted script: " + type.FullName);
                }
                if (type.FullName == "UnityEngine.VFX.VisualEffect" ||
                    type.FullName == "UnityEngine.Playables.PlayableDirector")
                    throw new PreviewUnsupportedException("Unsupported native graph/director: " + type.FullName);
                // Native/UI events can target other objects. Do not execute prefabs with serialized callbacks.
                if (component is MonoBehaviour)
                {
                    var serialized = new SerializedObject(component);
                    var property = serialized.GetIterator();
                    while (property.Next(true))
                        if (property.isArray && property.propertyPath.EndsWith("m_PersistentCalls.m_Calls", StringComparison.Ordinal) &&
                            property.arraySize > 0)
                            throw new PreviewUnsupportedException("Serialized persistent callbacks: " + type.FullName);
                }
                if (component is Animator animator && animator.runtimeAnimatorController != null)
                    throw new PreviewUnsupportedException("Animator controller may invoke StateMachineBehaviour; not instantiated.");
            }
        }
        public static GameObject Instantiate(PreviewRenderUtility utility, GameObject prefab)
        {
            Validate(prefab);
            var clone = utility.InstantiatePrefabInScene(prefab);
            if (clone == null) throw new InvalidOperationException("Preview prefab instance failed.");
            foreach (var c in clone.GetComponentsInChildren<Component>(true)) {
                if (c is Camera camera) camera.enabled = false;
                else if (c is Light light) light.enabled = false;
                else if (c is AudioSource source) { source.Stop(); source.enabled = false; }
                else if (c is Animator animator) animator.enabled = false;
                else if (c is Animation animation) { animation.Stop(); animation.enabled = false; }
            }
            return clone;
        }
    }

    // Adapted from GDK's existing VisualExtractor camera and particle sampling pattern,
    // but independently scoped and with explicit preflight and configurable resolution.
    internal sealed class StudioRender : IDisposable
    {
        public readonly PreviewRenderUtility utility = new PreviewRenderUtility();
        public Camera Camera => utility.camera;
        public StudioRender()
        {
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(.13f, .16f, .20f, 1);
            Camera.orthographic = true; Camera.nearClipPlane = .01f; Camera.farClipPlane = 10000;
            Camera.allowHDR = false; Camera.allowMSAA = false;
            utility.ambientColor = Color.gray;
            utility.lights[0].intensity = 1.15f;
            utility.lights[0].transform.rotation = Quaternion.Euler(35, 40, 0);
            utility.lights[1].intensity = .7f;
        }
        public void Frame(Bounds bounds, Vector3 direction)
        {
            float extent = Mathf.Max(.01f, bounds.extents.magnitude);
            Camera.transform.position = bounds.center + direction.normalized * (extent * 3 + .2f);
            Camera.transform.LookAt(bounds.center);
            Camera.farClipPlane = Mathf.Max(100, extent * 10 + 2);
            float max = 0;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2) {
                        var local = Camera.transform.InverseTransformPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x,y,z)));
                        max = Mathf.Max(max, Mathf.Abs(local.x), Mathf.Abs(local.y));
                    }
            Camera.orthographicSize = Mathf.Max(.001f, max * 1.16f);
        }
        public void Render(PreviewContext ctx, int size, string label, float seconds = -1, int count = 0, Action draw = null)
        {
            Texture2D tex = null; bool begun = false;
            try
            {
                utility.BeginStaticPreview(new Rect(0, 0, size, size)); begun = true;
                draw?.Invoke();
                utility.Render(true, false);
                tex = utility.EndStaticPreview(); begun = false;
                if (tex == null) throw new InvalidOperationException("Renderer returned no pixels.");
                var data = tex.GetPixels32();
                var corner = data[0]; int different = 0;
                foreach (var pixel in data)
                    if (Math.Abs(pixel.r-corner.r)+Math.Abs(pixel.g-corner.g)+Math.Abs(pixel.b-corner.b)>30) different++;
                ctx.Save(tex, label, false, seconds, count, (float)different/data.Length);
            }
            finally
            {
                if (begun) { var abandoned = utility.EndStaticPreview(); if (abandoned != null) Object.DestroyImmediate(abandoned); }
                if (tex != null) Object.DestroyImmediate(tex);
            }
        }
        public static Bounds BoundsOf(Renderer[] renderers)
        {
            var visible = renderers.Where(r => r != null && r.enabled && r.gameObject.activeInHierarchy).ToArray();
            if (visible.Length == 0) throw new PreviewUnsupportedException("No visible renderer in preview target.");
            var bounds = visible[0].bounds;
            foreach (var r in visible) bounds.Encapsulate(r.bounds);
            return bounds;
        }
        public void Dispose() => utility.Cleanup();
    }

    public sealed class SceneImageGenerator : IAssetPreviewGenerator
    {
        public string Id => "isolated-scene-render";
        public bool CanGenerate(Object asset) => asset is GameObject || asset is Material || asset is Shader || asset is Mesh;
        static readonly Vector3[] Views = { Vector3.back, Vector3.right, Vector3.forward, new Vector3(1,.6f,-1) };
        static readonly string[] ViewNames = { "Front", "Side", "Back", "Oblique" };
        public void Generate(PreviewContext ctx)
        {
            using (var preview = new StudioRender())
            {
                if (ctx.asset is GameObject prefab)
                {
                    var clone = PreviewPrefabPolicy.Instantiate(preview.utility, prefab);
                    var systems = clone.GetComponentsInChildren<ParticleSystem>(false);
                    if (systems.Length > 0) { Particles(ctx, preview, clone, systems); return; }
                    if (clone.GetComponent<RectTransform>() != null) { UI(ctx, preview, clone); return; }
                    if (clone.GetComponentsInChildren<Canvas>(true).Length > 0)
                        throw new PreviewUnsupportedException("UI canvas is not rooted in a RectTransform.");
                    var bounds = StudioRender.BoundsOf(clone.GetComponentsInChildren<Renderer>(false));
                    for (int i = 0; i < Views.Length; i++) {
                        ctx.Check(ViewNames[i], (float)i / Views.Length);
                        preview.Frame(bounds, Views[i]); preview.Render(ctx, ctx.settings.imageSize, ViewNames[i]);
                    }
                    ctx.receipt.evidence = "Static prefab/model from isolated preview scene; no gameplay scripts.";
                    ctx.receipt.message = "Authored transforms and visible renderers only; runtime behaviour not validated.";
                }
                else Calibration(ctx, preview);
            }
        }
        static void UI(PreviewContext ctx, StudioRender preview, GameObject clone)
        {
            var rect = (RectTransform)clone.transform;
            var canvas = clone.GetComponent<Canvas>() ?? clone.AddComponent<Canvas>();
            foreach (var c in clone.GetComponentsInChildren<Canvas>(true)) { c.renderMode = RenderMode.WorldSpace; c.worldCamera = preview.Camera; }
            foreach (var scaler in clone.GetComponentsInChildren<CanvasScaler>(true)) scaler.enabled = false;
            float w = rect.rect.width > 1 ? rect.rect.width : 1080;
            float h = rect.rect.height > 1 ? rect.rect.height : 1920;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
            rect.localScale = Vector3.one / Mathf.Max(w, h);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            var bounds = new Bounds(corners[0], Vector3.zero);
            foreach (var corner in corners) bounds.Encapsulate(corner);
            preview.Frame(bounds, Vector3.back);
            preview.Render(ctx, ctx.settings.uiSize, "UI · static authored layout");
            ctx.receipt.evidence = "Static world-space Canvas preview.";
            ctx.receipt.message = "Responsive states, interaction and runtime data are not simulated.";
        }
        static float CurveMax(ParticleSystem.MinMaxCurve curve)
        {
            if (curve.mode == ParticleSystemCurveMode.Constant) return Mathf.Max(0, curve.constant);
            if (curve.mode == ParticleSystemCurveMode.TwoConstants) return Mathf.Max(0, curve.constantMax);
            float max = 0;
            for (int i = 0; i <= 32; i++) max = Mathf.Max(max, curve.Evaluate(i / 32f, 0), curve.Evaluate(i / 32f, 1));
            return max;
        }
        static void Particles(PreviewContext ctx, StudioRender preview, GameObject clone, ParticleSystem[] systems)
        {
            if (systems.Length > 32 || systems.Sum(p => (long)p.main.maxParticles) > 100000)
                throw new PreviewUnsupportedException("Particle budget exceeded (32 systems / 100,000 configured particles).");
            foreach (var p in systems) {
                var sub = p.subEmitters;
                for (int i = 0; i < sub.subEmittersCount; i++) {
                    var target = sub.GetSubEmitterSystem(i);
                    if (target != null && target.transform != clone.transform && !target.transform.IsChildOf(clone.transform))
                        throw new PreviewUnsupportedException("External particle sub-emitter reference.");
                }
            }
            var roots = systems.Where(p => !p.GetComponentsInParent<ParticleSystem>(false).Any(a => a != p)).ToArray();
            if (roots.Length == 0) throw new PreviewUnsupportedException("No independent particle root.");
            float estimate = systems.Max(p => CurveMax(p.main.startDelay) + p.main.duration +
                (p.main.loop ? 0 : CurveMax(p.main.startLifetime)));
            if (float.IsNaN(estimate) || float.IsInfinity(estimate)) throw new PreviewUnsupportedException("Invalid particle duration.");
            float horizon = Mathf.Clamp(estimate, .1f, ctx.settings.particleMaxSeconds);
            for (int i = 0; i < systems.Length; i++) { systems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); systems[i].useAutoRandomSeed = false; systems[i].randomSeed = (uint)(101 + i); }
            var times = Enumerable.Range(0, ctx.settings.particleFrames).Select(i => horizon * i / (ctx.settings.particleFrames - 1)).ToArray();
            var renderers = clone.GetComponentsInChildren<ParticleSystemRenderer>(false);
            Bounds bounds = new Bounds(clone.transform.position, Vector3.one * .1f);
            bool visible = false;
            for (int i = 0; i < times.Length; i++) {
                ctx.Check("Particle bounds", .4f * i / times.Length);
                foreach (var p in roots) p.Simulate(times[i], true, true, true);
                foreach (var r in renderers) if (r.enabled && r.GetComponent<ParticleSystem>().particleCount > 0) {
                    bounds.Encapsulate(r.bounds); visible = true;
                }
            }
            if (!visible) throw new PreviewUnsupportedException("No sampled visible particles; scripted or delayed effect not captured.");
            preview.Frame(bounds, Vector3.back);
            for (int i = 0; i < times.Length; i++) {
                ctx.Check("Particle frame", .4f + .6f * i / times.Length);
                foreach (var p in roots) p.Simulate(times[i], true, true, true);
                preview.Render(ctx, ctx.settings.imageSize, "Particle · front", times[i], systems.Sum(p => p.particleCount));
            }
            ctx.receipt.evidence = "Fixed-seed Edit Mode ParticleSystem simulation with shared bounds.";
            ctx.receipt.message = "Sampled horizon " + horizon.ToString("0.00") + "s" + (estimate > horizon ? " (capped)" : "") +
                "; no script-driven or VFX Graph simulation. Temporal and renderer fidelity require review.";
        }
        static Mesh MakeCalibration(bool sphere)
        {
            if (!sphere) {
                var m = new Mesh { name = "GDK calibration plane" };
                m.vertices = new[] { new Vector3(-1,-1,0), new Vector3(-1,1,0), new Vector3(1,1,0), new Vector3(1,-1,0) };
                m.uv = new[] { new Vector2(0,0), new Vector2(0,1), new Vector2(1,1), new Vector2(1,0) };
                m.triangles = new[] { 0,1,2, 0,2,3 }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
            }
            const int lat = 24, lon = 32;
            var vertices = new Vector3[(lat + 1) * (lon + 1)]; var uv = new Vector2[vertices.Length];
            var triangles = new int[lat * lon * 6]; int k = 0;
            for (int y = 0; y <= lat; y++) for (int x = 0; x <= lon; x++) {
                float phi = Mathf.PI * y / lat, theta = 2 * Mathf.PI * x / lon;
                int i = y * (lon+1) + x;
                vertices[i] = new Vector3(Mathf.Sin(phi)*Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi)*Mathf.Sin(theta));
                uv[i] = new Vector2((float)x/lon, 1f-(float)y/lat);
                if (y < lat && x < lon) { int b = i+lon+1; triangles[k++]=i; triangles[k++]=i+1; triangles[k++]=b; triangles[k++]=i+1; triangles[k++]=b+1; triangles[k++]=b; }
            }
            var mesh = new Mesh { name = "GDK calibration sphere" };
            mesh.vertices = vertices; mesh.normals = vertices; mesh.uv = uv; mesh.triangles = triangles; mesh.RecalculateBounds();
            return mesh;
        }
        static void Calibration(PreviewContext ctx, StudioRender preview)
        {
            Material mat = ctx.asset as Material, temp = null;
            Mesh source = ctx.asset as Mesh;
            if (mat == null) {
                var shader = ctx.asset as Shader;
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader == null || !shader.isSupported) throw new PreviewUnsupportedException("Shader unsupported by current renderer.");
                temp = mat = new Material(shader);
            }
            try {
                if (mat.shader == null || !mat.shader.isSupported) throw new PreviewUnsupportedException("Material shader unsupported.");
                for (int i = 0; i < (source == null ? 2 : 4); i++) {
                    ctx.Check("Calibration", (float)i / (source == null ? 2 : 4));
                    Mesh mesh = source ?? MakeCalibration(i == 0);
                    try {
                        preview.Frame(mesh.bounds, source == null ? (i == 0 ? Views[3] : Views[0]) : Views[i]);
                        preview.Render(ctx, ctx.settings.imageSize, source == null ? (i==0?"Calibration sphere":"Calibration plane") : ViewNames[i],
                            draw: () => { for (int sub = 0; sub < mesh.subMeshCount; sub++) preview.utility.DrawMesh(mesh, Matrix4x4.identity, mat, sub); });
                    } finally { if (source == null) Object.DestroyImmediate(mesh); }
                }
                ctx.receipt.evidence = source == null ? "Default material/shader calibration on generated geometry." : "Mesh geometry using neutral default material.";
                ctx.receipt.message = "Not an authored runtime scene; shader keywords/time-dependent effects are not comprehensively sampled.";
            } finally { if (temp != null) Object.DestroyImmediate(temp); }
        }
    }

    public sealed class AnimationImageGenerator : IAssetPreviewGenerator
    {
        public string Id => "animation-rig-samples";
        public bool CanGenerate(Object asset) => asset is AnimationClip;
        public void Generate(PreviewContext ctx)
        {
            var clip = (AnimationClip)ctx.asset;
            if (ctx.rig == null || clip.humanMotion) throw new PreviewUnsupportedException("Humanoid retargeting or absent rig is not supported in R2.");
            var bindings = AnimationUtility.GetCurveBindings(clip).Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip)).ToArray();
            if (bindings.Length == 0) throw new PreviewUnsupportedException("Animation has no supported bindings.");
            foreach (var b in bindings)
            {
                bool safe = b.type == typeof(Transform) || b.type == typeof(RectTransform) ||
                    (b.type == typeof(SkinnedMeshRenderer) && b.propertyName.StartsWith("blendShape.", StringComparison.Ordinal)) ||
                    (b.type == typeof(SpriteRenderer) && b.propertyName == "m_Sprite");
                var target = string.IsNullOrEmpty(b.path) ? ctx.rig.transform : ctx.rig.transform.Find(b.path);
                if (!safe || target == null || target.GetComponent(b.type) == null)
                    throw new PreviewUnsupportedException("Unsafe or unmatched animation binding: " + b.path + " / " + b.propertyName);
            }
            using (var preview = new StudioRender())
            {
                var clone = PreviewPrefabPolicy.Instantiate(preview.utility, ctx.rig);
                var renderers = clone.GetComponentsInChildren<Renderer>(false);
                Bounds bounds = StudioRender.BoundsOf(renderers);
                var times = Enumerable.Range(0, ctx.settings.animationFrames).Select(i => clip.length * i / (ctx.settings.animationFrames-1)).Distinct().ToArray();
                for (int i = 0; i < times.Length; i++) {
                    ctx.Check("Animation bounds", .4f*i/times.Length);
                    clip.SampleAnimation(clone, times[i]); bounds.Encapsulate(StudioRender.BoundsOf(renderers));
                }
                preview.Frame(bounds, new Vector3(1,.4f,-1));
                for (int i = 0; i < times.Length; i++) {
                    ctx.Check("Animation frame", .4f+.6f*i/times.Length);
                    clip.SampleAnimation(clone, times[i]); preview.Render(ctx, ctx.settings.imageSize, "Pose", times[i]);
                }
                ctx.receipt.evidence = "AnimationClip.SampleAnimation on explicitly resolved isolated rig, supported bindings only.";
                ctx.receipt.message = "Sampled poses; rig bindings matched but actual motion and visual fidelity require review.";
            }
        }
    }
}
#endif
