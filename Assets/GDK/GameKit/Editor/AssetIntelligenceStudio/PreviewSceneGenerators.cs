#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    // Do not instantiate prefabs containing scripts that actually execute in Edit Mode.
    // Ordinary MonoBehaviours are inert here (no Awake/OnEnable/Update in Edit Mode), so they
    // are allowed; only ExecuteInEditMode/ExecuteAlways scripts would run and are rejected.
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
                    if (!ui && !text && RunsInEditor(type))
                        throw new PreviewUnsupportedException("Editor-executing script would run in preview: " + type.FullName);
                }
                if (type.FullName == "UnityEngine.VFX.VisualEffect" ||
                    type.FullName == "UnityEngine.Playables.PlayableDirector")
                    throw new PreviewUnsupportedException("Unsupported native graph/director: " + type.FullName);
            }
        }

        static bool RunsInEditor(Type type) =>
            type.GetCustomAttributes(typeof(ExecuteInEditMode), true).Length > 0 ||
            type.GetCustomAttributes(typeof(ExecuteAlways), true).Length > 0;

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
            SetBackground(PreviewBackgroundResolver.LegacyDarkSlate);
            Camera.orthographic = true; Camera.nearClipPlane = .01f; Camera.farClipPlane = 10000;
            Camera.allowHDR = false; Camera.allowMSAA = false;
            utility.ambientColor = Color.gray;
            utility.lights[0].intensity = 1.15f;
            utility.lights[0].transform.rotation = Quaternion.Euler(35, 40, 0);
            utility.lights[1].intensity = .7f;
        }
        public void SetBackground(Color color)
        {
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = PreviewBackgroundResolver.Normalized(color);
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
            if (!TryBounds(renderers, out var bounds)) throw new PreviewUnsupportedException("No visible renderer in preview target.");
            return bounds;
        }
        public static bool TryBounds(Renderer[] renderers, out Bounds bounds)
        {
            bounds = default; bool any = false;
            foreach (var renderer in renderers ?? Array.Empty<Renderer>())
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                var current = renderer.bounds;
                if (!Usable(current))
                {
                    // Skinned/model renderers can report degenerate bounds in Edit Mode.
                    var mesh = MeshOf(renderer);
                    if (mesh == null) continue;
                    current = TransformBounds(mesh.bounds, renderer.transform);
                }
                if (!any) { bounds = current; any = true; }
                else bounds.Encapsulate(current);
            }
            return any;
        }
        static bool Usable(Bounds bounds)
        {
            var size = bounds.size;
            return size.sqrMagnitude > 1e-8f && !float.IsNaN(size.x) && !float.IsInfinity(size.x) &&
                !float.IsNaN(size.y) && !float.IsInfinity(size.y) && !float.IsNaN(size.z) && !float.IsInfinity(size.z);
        }
        static Mesh MeshOf(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            var filter = renderer.GetComponent<MeshFilter>();
            return filter == null ? null : filter.sharedMesh;
        }
        static Bounds TransformBounds(Bounds local, Transform transform)
        {
            var center = transform.TransformPoint(local.center);
            var extents = local.extents;
            var x = transform.TransformVector(new Vector3(extents.x, 0, 0));
            var y = transform.TransformVector(new Vector3(0, extents.y, 0));
            var z = transform.TransformVector(new Vector3(0, 0, extents.z));
            var size = new Vector3(
                Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            return new Bounds(center, size * 2);
        }
        public void Dispose() => utility.Cleanup();
    }

    public sealed class SceneImageGenerator : IAssetPreviewGenerator, IIncrementalPreviewGenerator
    {
        public string Id => "isolated-scene-render-v3";
        public bool CanGenerate(Object asset) => asset is GameObject || asset is Material || asset is Shader || asset is Mesh;
        static readonly Vector3[] Views = { Vector3.back, Vector3.right, Vector3.forward, new Vector3(1,.6f,-1) };
        static readonly string[] ViewNames = { "Front", "Side", "Back", "Oblique" };

        internal static bool Has3DGeometry(Renderer[] renderers) =>
            renderers != null && renderers.Any(r => r is MeshRenderer || r is SkinnedMeshRenderer);
        static void ApplyBackground(PreviewContext ctx, StudioRender preview, PreviewBackgroundKind kind)
        {
            preview.SetBackground(PreviewBackgroundResolver.Resolve(ctx.settings, kind));
            ctx.receipt.background = PreviewBackgroundResolver.Describe(ctx.settings, kind);
        }

        public void Generate(PreviewContext ctx)
        {
            foreach (var _ in Steps(ctx)) { }
        }

        public IEnumerable<object> Steps(PreviewContext ctx)
        {
            using (var preview = new StudioRender())
            {
                if (ctx.target != null && ctx.target.root != null)
                    foreach (var _ in Hierarchy(ctx, preview)) yield return _;
                else
                    foreach (var _ in Calibration(ctx, preview)) yield return _;
            }
        }

        static Transform FindFocus(GameObject clone, PreviewTarget target)
        {
            if (string.IsNullOrEmpty(target.focusPath)) return clone.transform;
            var direct = clone.transform.Find(target.focusPath);
            if (direct != null) return direct;
            // Prefab variants and nested prefabs can rename or re-parent the instance.
            foreach (var candidate in clone.GetComponentsInChildren<Transform>(true))
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(candidate.gameObject);
                if (source != null && GameKitAssetScanner.ObjectKeyOf(source) == target.objectKey) return candidate;
            }
            return null;
        }

        // Activate the path from the focus up to the root without touching unrelated siblings.
        static void ActivatePath(Transform focus, Transform root)
        {
            for (var t = focus; t != null && t != root; t = t.parent)
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        }

        // Hide branches that are not on the path to the focus so a sub-effect is shown alone.
        static void Isolate(Transform focus, Transform root)
        {
            var chain = new List<Transform>();
            for (var t = focus; t != null && t != root; t = t.parent) chain.Add(t);
            foreach (var t in chain)
            {
                var parent = t.parent;
                if (parent == null) continue;
                foreach (Transform sibling in parent)
                    if (sibling != t) sibling.gameObject.SetActive(false);
            }
        }

        // Include the focus subtree plus any sub-emitters it references, so isolating a child
        // does not silently remove the systems that its effect emits into.
        static ParticleSystem[] CollectSystems(Transform focus, GameObject clone)
        {
            var list = new List<ParticleSystem>();
            var seen = new HashSet<ParticleSystem>();
            void Add(ParticleSystem system) { if (system != null && seen.Add(system)) list.Add(system); }
            foreach (var system in focus.GetComponentsInChildren<ParticleSystem>(true)) Add(system);
            for (int i = 0; i < list.Count; i++)
            {
                var sub = list[i].subEmitters;
                for (int j = 0; j < sub.subEmittersCount; j++)
                {
                    var target = sub.GetSubEmitterSystem(j);
                    if (target == null) continue;
                    if (target.transform != clone.transform && !target.transform.IsChildOf(clone.transform))
                        throw new PreviewUnsupportedException("External particle sub-emitter reference.");
                    Add(target);
                }
            }
            return list.ToArray();
        }

        // Systems outside the simulated set (for example a parent system on the path to a child
        // target) must not emit into the isolated preview.
        static void SuppressOutside(GameObject clone, ParticleSystem[] keep)
        {
            var set = new HashSet<ParticleSystem>(keep);
            foreach (var system in clone.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (set.Contains(system)) continue;
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                if (renderer != null) renderer.enabled = false;
            }
        }

        static IEnumerable<object> Hierarchy(PreviewContext ctx, StudioRender preview)
        {
            var target = ctx.target;
            var clone = PreviewPrefabPolicy.Instantiate(preview.utility, target.root);
            var focus = FindFocus(clone, target);
            bool isRoot;
            string note = target.note ?? "";
            if (focus == null)
            {
                focus = clone.transform;
                isRoot = true;
                note += " The exact child was not found in the instance; the whole root was rendered.";
            }
            else
            {
                isRoot = focus == clone.transform;
                if (!isRoot)
                {
                    if (!focus.gameObject.activeSelf) note += " Inactive branch activated for sampling.";
                    ActivatePath(focus, clone.transform);
                    Isolate(focus, clone.transform);
                }
            }

            var systems = CollectSystems(focus, clone);
            if (systems.Length > 0)
            {
                if (!isRoot)
                {
                    // Sub-emitters may live outside the isolated branch; bring their path back.
                    foreach (var system in systems) ActivatePath(system.transform, clone.transform);
                    SuppressOutside(clone, systems);
                }
                foreach (var step in Particles(ctx, preview, clone, systems, note)) yield return step;
                yield break;
            }

            if (isRoot)
            {
                var allSystems = clone.GetComponentsInChildren<ParticleSystem>(true)
                    .Where(p => p.gameObject.activeInHierarchy).ToArray();
                if (allSystems.Length > 0)
                {
                    foreach (var step in Particles(ctx, preview, clone, allSystems, note)) yield return step;
                    yield break;
                }
            }

            var rect = focus.GetComponent<RectTransform>() ?? (isRoot ? clone.GetComponent<RectTransform>() : null);
            if (rect != null)
            {
                UI(ctx, preview, clone, rect, note);
                yield return null;
                yield break;
            }
            if (isRoot)
            {
                var canvas = clone.GetComponentsInChildren<Canvas>(true).FirstOrDefault();
                if (canvas != null)
                {
                    UI(ctx, preview, clone, canvas.transform as RectTransform, note);
                    yield return null;
                    yield break;
                }
            }

            var focusRenderers = focus.GetComponentsInChildren<Renderer>(false);
            var allRenderers = clone.GetComponentsInChildren<Renderer>(false);
            if (!StudioRender.TryBounds(focusRenderers, out var bounds) &&
                !StudioRender.TryBounds(allRenderers, out bounds))
                throw new PreviewUnsupportedException("No visible renderer in preview target. The selected object has no drawable geometry.");
            ApplyBackground(ctx, preview, Has3DGeometry(focusRenderers) || Has3DGeometry(allRenderers)
                ? PreviewBackgroundKind.Object3D : PreviewBackgroundKind.Default);

            for (int i = 0; i < Views.Length; i++) {
                ctx.Check(ViewNames[i], (float)i / Views.Length);
                preview.Frame(bounds, Views[i]); preview.Render(ctx, ctx.settings.imageSize, ViewNames[i]);
                yield return null;
            }
            ctx.receipt.evidence = (isRoot
                ? "Static prefab/model from isolated preview scene; no gameplay scripts."
                : "Static sub-object rendered in isolation inside its prefab/model root.") + note;
            ctx.receipt.message = "Authored transforms and visible renderers only; runtime behaviour not validated.";
        }

        static void UI(PreviewContext ctx, StudioRender preview, GameObject clone, RectTransform rect, string note)
        {
            if (rect == null) throw new PreviewUnsupportedException("UI canvas has no RectTransform.");
            if (rect.GetComponent<Canvas>() == null) rect.gameObject.AddComponent<Canvas>();
            foreach (var c in clone.GetComponentsInChildren<Canvas>(true)) { c.renderMode = RenderMode.WorldSpace; c.worldCamera = preview.Camera; }
            foreach (var scaler in clone.GetComponentsInChildren<CanvasScaler>(true)) scaler.enabled = false;
            float w = rect.rect.width, h = rect.rect.height;
            if (w <= 1 || h <= 1)
            {
                var rootRect = clone.GetComponent<RectTransform>();
                w = rootRect != null && rootRect.rect.width > 1 ? rootRect.rect.width : 1080;
                h = rootRect != null && rootRect.rect.height > 1 ? rootRect.rect.height : 1920;
            }
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
            rect.localScale = Vector3.one / Mathf.Max(w, h);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            var bounds = new Bounds(corners[0], Vector3.zero);
            foreach (var corner in corners) bounds.Encapsulate(corner);
            ApplyBackground(ctx, preview, PreviewBackgroundKind.Default);
            preview.Frame(bounds, Vector3.back);
            preview.Render(ctx, ctx.settings.uiSize, "UI · static authored layout");
            ctx.receipt.evidence = "Static world-space Canvas preview." + note;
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

        static void Simulate(ParticleSystem[] roots, float time)
        {
            foreach (var root in roots) root.Simulate(time, true, true, true);
        }

        // Renderer bounds are unreliable in Edit Mode; sample actual particle positions instead.
        static bool ParticleBounds(ParticleSystem system, ref Bounds bounds)
        {
            int capacity = Mathf.Clamp(system.main.maxParticles, 1, 8192);
            var particles = new ParticleSystem.Particle[capacity];
            int count = system.GetParticles(particles);
            if (count <= 0) return false;
            var space = system.main.simulationSpace;
            Transform custom = space == ParticleSystemSimulationSpace.Custom ? system.main.customSimulationSpace : null;
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                var particle = particles[i];
                Vector3 world = space == ParticleSystemSimulationSpace.World ? particle.position :
                    (custom != null ? custom.TransformPoint(particle.position) : system.transform.TransformPoint(particle.position));
                float size = Mathf.Max(particle.GetCurrentSize(system), .01f);
                if (float.IsNaN(world.x) || float.IsInfinity(world.x)) continue;
                bounds.Encapsulate(new Bounds(world, Vector3.one * size));
                any = true;
            }
            return any;
        }

        static bool Usable(Bounds bounds)
        {
            var size = bounds.size;
            return size.sqrMagnitude > 1e-8f && !float.IsNaN(size.x) && !float.IsInfinity(size.x) &&
                !float.IsNaN(size.y) && !float.IsInfinity(size.y) && !float.IsNaN(size.z) && !float.IsInfinity(size.z);
        }

        // A system is a root of the simulated set when none of its particle-system ancestors
        // are also being simulated. Ancestors outside the set are suppressed separately.
        static IEnumerable<object> Particles(PreviewContext ctx, StudioRender preview, GameObject clone, ParticleSystem[] systems, string note)
        {
            if (systems.Length > 64 || systems.Sum(p => (long)p.main.maxParticles) > 250000)
                throw new PreviewUnsupportedException("Particle budget exceeded (64 systems / 250,000 configured particles).");
            var set = new HashSet<ParticleSystem>(systems);
            var roots = systems.Where(p => !p.GetComponentsInParent<ParticleSystem>(false)
                .Any(a => a != p && set.Contains(a))).ToArray();
            if (roots.Length == 0) throw new PreviewUnsupportedException("No independent particle root.");
            float estimate = systems.Max(p => CurveMax(p.main.startDelay) + p.main.duration +
                (p.main.loop ? 0 : CurveMax(p.main.startLifetime)));
            if (float.IsNaN(estimate) || float.IsInfinity(estimate)) throw new PreviewUnsupportedException("Invalid particle duration.");
            float horizon = Mathf.Clamp(estimate, .1f, ctx.settings.particleMaxSeconds);
            for (int i = 0; i < systems.Length; i++)
            {
                systems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                systems[i].useAutoRandomSeed = false;
                systems[i].randomSeed = (uint)(101 + i);
                systems[i].Play(false);
            }
            // Probe the timeline to find when particles are actually alive, because a one-shot
            // effect can be empty for most of duration+lifetime. Frames are then distributed
            // across the visible lifetime instead of producing mostly empty images.
            int probes = Mathf.Max(24, ctx.settings.particleFrames * 4);
            int first = -1, last = -1;
            for (int i = 1; i <= probes; i++)
            {
                ctx.Check("Particle sampling", .4f * i / probes);
                Simulate(roots, horizon * i / probes);
                int count = 0;
                foreach (var p in systems) count += p.particleCount;
                if (count > 0) { if (first < 0) first = i; last = i; }
                yield return null;
            }
            var renderers = clone.GetComponentsInChildren<ParticleSystemRenderer>(false);
            Bounds bounds = new Bounds(clone.transform.position, Vector3.one * .1f);
            float[] times;
            if (first < 0)
            {
                // No sampled particles; fall back to renderer bounds only if they exist and are usable.
                bool rendererVisible = false;
                foreach (var r in renderers)
                    if (r != null && r.enabled && r.gameObject.activeInHierarchy && Usable(r.bounds))
                    { bounds.Encapsulate(r.bounds); rendererVisible = true; }
                if (!rendererVisible)
                    throw new PreviewUnsupportedException("No sampled visible particles; scripted, delayed or emission-free effect not captured.");
                times = Enumerable.Repeat(horizon * .5f, ctx.settings.particleFrames).ToArray();
                for (int i = 0; i < times.Length; i++)
                {
                    ctx.Check("Particle bounds", .4f + .2f * (i + 1) / times.Length);
                    Simulate(roots, times[i]);
                    foreach (var p in systems) ParticleBounds(p, ref bounds);
                    yield return null;
                }
            }
            else
            {
                float start = horizon * first / probes, end = horizon * last / probes;
                times = Enumerable.Range(0, ctx.settings.particleFrames)
                    .Select(i => Mathf.Lerp(start, end, i / (float)(ctx.settings.particleFrames - 1)))
                    .ToArray();
                bool visible = false;
                for (int i = 0; i < times.Length; i++)
                {
                    ctx.Check("Particle bounds", .4f + .2f * (i + 1) / times.Length);
                    Simulate(roots, times[i]);
                    foreach (var p in systems) if (ParticleBounds(p, ref bounds)) visible = true;
                    yield return null;
                }
                if (!visible)
                    foreach (var r in renderers)
                        if (r != null && r.enabled && r.gameObject.activeInHierarchy && Usable(r.bounds))
                        { bounds.Encapsulate(r.bounds); visible = true; }
                if (!visible)
                    throw new PreviewUnsupportedException("No sampled visible particles; scripted, delayed or emission-free effect not captured.");
            }
            ApplyBackground(ctx, preview, PreviewBackgroundKind.Particles);
            preview.Frame(bounds, Vector3.back);
            for (int i = 0; i < times.Length; i++)
            {
                ctx.Check("Particle frame", .6f + .4f * i / times.Length);
                Simulate(roots, times[i]);
                preview.Render(ctx, ctx.settings.imageSize, "Particle · front", times[i], systems.Sum(p => p.particleCount));
                yield return null;
            }
            string window = first < 0 ? "renderer bounds only" :
                "visible " + (horizon * first / probes).ToString("0.00") + "–" + (horizon * last / probes).ToString("0.00") + "s";
            ctx.receipt.evidence = "Fixed-seed Edit Mode ParticleSystem simulation; sampled visible lifetime and particle bounds." + note;
            ctx.receipt.message = "Sampled horizon " + horizon.ToString("0.00") + "s" + (estimate > horizon ? " (capped)" : "") +
                " (" + window + "); no script-driven or VFX Graph simulation. Temporal and renderer fidelity require review.";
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

        static IEnumerable<object> Calibration(PreviewContext ctx, StudioRender preview)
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
                ApplyBackground(ctx, preview, PreviewBackgroundKind.Object3D);
                for (int i = 0; i < (source == null ? 2 : 4); i++) {
                    ctx.Check("Calibration", (float)i / (source == null ? 2 : 4));
                    Mesh mesh = source ?? MakeCalibration(i == 0);
                    try {
                        preview.Frame(mesh.bounds, source == null ? (i == 0 ? Views[3] : Views[0]) : Views[i]);
                        preview.Render(ctx, ctx.settings.imageSize, source == null ? (i==0?"Calibration sphere":"Calibration plane") : ViewNames[i],
                            draw: () => { for (int sub = 0; sub < mesh.subMeshCount; sub++) preview.utility.DrawMesh(mesh, Matrix4x4.identity, mat, sub); });
                    } finally { if (source == null) Object.DestroyImmediate(mesh); }
                    yield return null;
                }
                ctx.receipt.evidence = source == null ? "Default material/shader calibration on generated geometry." : "Mesh geometry using neutral default material.";
                ctx.receipt.message = "Not an authored runtime scene; shader keywords/time-dependent effects are not comprehensively sampled.";
            } finally { if (temp != null) Object.DestroyImmediate(temp); }
        }
    }

    public sealed class AnimationImageGenerator : IAssetPreviewGenerator, IIncrementalPreviewGenerator
    {
        public string Id => "animation-rig-samples";
        public bool CanGenerate(Object asset) => asset is AnimationClip;
        public void Generate(PreviewContext ctx)
        {
            foreach (var _ in Steps(ctx)) { }
        }
        public IEnumerable<object> Steps(PreviewContext ctx)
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
                var backgroundKind = SceneImageGenerator.Has3DGeometry(renderers) ? PreviewBackgroundKind.Object3D : PreviewBackgroundKind.Default;
                preview.SetBackground(PreviewBackgroundResolver.Resolve(ctx.settings, backgroundKind));
                ctx.receipt.background = PreviewBackgroundResolver.Describe(ctx.settings, backgroundKind);
                var times = Enumerable.Range(0, ctx.settings.animationFrames).Select(i => clip.length * i / (ctx.settings.animationFrames-1)).Distinct().ToArray();
                for (int i = 0; i < times.Length; i++) {
                    ctx.Check("Animation bounds", .4f*i/times.Length);
                    clip.SampleAnimation(clone, times[i]); bounds.Encapsulate(StudioRender.BoundsOf(renderers));
                    yield return null;
                }
                preview.Frame(bounds, new Vector3(1,.4f,-1));
                for (int i = 0; i < times.Length; i++) {
                    ctx.Check("Animation frame", .4f+.6f*i/times.Length);
                    clip.SampleAnimation(clone, times[i]); preview.Render(ctx, ctx.settings.imageSize, "Pose", times[i]);
                    yield return null;
                }
                ctx.receipt.evidence = "AnimationClip.SampleAnimation on explicitly resolved isolated rig, supported bindings only.";
                ctx.receipt.message = "Sampled poses; rig bindings matched but actual motion and visual fidelity require review.";
            }
        }
    }
}
#endif
