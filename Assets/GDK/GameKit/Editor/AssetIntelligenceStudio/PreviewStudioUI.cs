#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public sealed partial class DiscoveryWindow
    {
        PreviewSettings previewSettings = new PreviewSettings();
        PreviewJob previewJob;
        bool forcePreview, previewSelectedOnly = true;
        int previewConcurrency = 3;
        string previewFilter = "", previewFocus = "", previewViewError = "", previewSupportNote = "";
        readonly System.Collections.Generic.List<PreviewJob.SessionProgress> previewProgress = new System.Collections.Generic.List<PreviewJob.SessionProgress>();
        int previewPage, frameIndex;
        Vector2 previewListScroll, previewDetailScroll;
        [NonSerialized] PreviewReceipt shownReceipt;
        [NonSerialized] PreviewAttempt shownAttempt;
        [NonSerialized] string previewLoadedKey;
        Texture2D shownImage;
        void InitPreviews()
        {
            try { previewSettings = PreviewRepository.LoadSettings(); }
            catch (Exception ex) { previewSettings = new PreviewSettings(); message = "Preview settings not loaded: " + ex.Message; }
        }
        void ClosePreviews()
        {
            previewJob?.Dispose(); previewJob = null;
            EditorUtility.ClearProgressBar();
            ClearImage();
        }
        void ClearImage()
        {
            if (shownImage != null) Object.DestroyImmediate(shownImage);
            shownImage = null;
        }
        void StartPreviews()
        {
            if (!Fresh || scanner != null || previewJob != null || !TrySave()) return;
            try {
                previewSettings.Validate();
                PreviewRepository.SaveSettings(previewSettings);
                previewJob = new PreviewJob(state, previewSettings, forcePreview, observedRevision, previewConcurrency);
                message = "Generating previews for " + previewJob.Total + " explicitly selected objects (" + previewConcurrency + " concurrently active).";
            } catch (Exception ex) { message = ex.Message; }
        }
        void TickPreviews()
        {
            if (previewJob == null) return;
            try {
                int before = previewJob.Processed;
                bool done = previewJob.Step();
                if (before != previewJob.Processed) {
                    if (!string.IsNullOrEmpty(previewFocus)) LoadPreview(previewFocus);
                    message = previewJob.LastMessage ?? "";
                }
                if (done) {
                    message = (previewJob.Cancelled ? "Cancelled · " : "Finished · ") +
                        previewJob.Ready + " generated, " + previewJob.Cached + " cached, " +
                        previewJob.Unsupported + " unsupported, " + previewJob.Failed + " failed; " +
                        (previewJob.Total-previewJob.Processed) + " not started. " + (previewJob.LastMessage ?? "");
                    previewJob = null;
                    AfterReviewPreviewFinished();
                }
            } catch (Exception ex) {
                previewJob?.Dispose(); previewJob = null; EditorUtility.ClearProgressBar();
                message = "Preview queue stopped: " + ex.Message;
            }
            Repaint();
        }
        void PreviewProgressGUI()
        {
            if (previewJob == null) return;
            previewJob.CopyActiveProgress(previewProgress);
            float activeProgress = 0;
            foreach (var item in previewProgress) activeProgress += Mathf.Clamp01(item.fraction);
            float overall = Mathf.Clamp01((previewJob.Processed + activeProgress) / Mathf.Max(1, previewJob.Total));
            var rect = GUILayoutUtility.GetRect(0, 20, GUILayout.ExpandWidth(true));
            EditorGUI.ProgressBar(rect, overall,
                previewJob.Processed + " / " + previewJob.Total + " completed · " + previewJob.Active + " active · " +
                previewJob.Pending + " queued");
            foreach (var item in previewProgress)
            {
                var row = GUILayoutUtility.GetRect(0, 18, GUILayout.ExpandWidth(true));
                EditorGUI.ProgressBar(row, item.fraction,
                    item.name + " · " + item.label + " · " + Mathf.RoundToInt(item.fraction * 100) + "%");
            }
            if (GUILayout.Button("Cancel preview queue")) previewJob.Cancel();
        }
        void PreviewGUI()
        {
            EditorGUILayout.HelpBox("Only explicitly selected current objects are processed. No AI requests. Some scripted, graph-based or unreadable assets are intentionally unsupported.", MessageType.Info);
            if (!Fresh) EditorGUILayout.HelpBox("Rescan current scope before generating. Published previews can still be viewed.", MessageType.Warning);
            EditorGUILayout.BeginHorizontal();
            previewSettings.imageSize = EditorGUILayout.IntPopup("Image size", previewSettings.imageSize, new[] { "256", "512", "768", "1024" }, new[] {256,512,768,1024});
            previewSettings.uiSize = EditorGUILayout.IntPopup("UI size", previewSettings.uiSize, new[] { "512", "1024", "2048" }, new[] {512,1024,2048});
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            previewSettings.particleFrames = EditorGUILayout.IntSlider("Particle frames", previewSettings.particleFrames, 3, 12);
            previewSettings.animationFrames = EditorGUILayout.IntSlider("Animation frames", previewSettings.animationFrames, 3, 12);
            EditorGUILayout.EndHorizontal();
            using (new EditorGUI.DisabledScope(previewJob != null))
                previewConcurrency = EditorGUILayout.IntSlider("Concurrent assets", previewConcurrency, 1, 6);
            previewSettings.particleMaxSeconds = EditorGUILayout.Slider("Particle horizon cap (s)", previewSettings.particleMaxSeconds, 1, 15);
            var bgLabels = new[] {
                "Auto — VFX black / 3D neutral gray", "Black (#000000)", "Neutral Gray (#404040)",
                "Light Gray (#B8B8B8)", "Dark Slate (legacy default)", "Custom color"
            };
            var bgValues = new[] {
                PreviewBackgroundPreset.Auto, PreviewBackgroundPreset.Black, PreviewBackgroundPreset.NeutralGray,
                PreviewBackgroundPreset.LightGray, PreviewBackgroundPreset.DarkSlate, PreviewBackgroundPreset.Custom
            };
            int bgIndex = Array.IndexOf(bgValues, previewSettings.background);
            if (bgIndex < 0) bgIndex = 0;
            EditorGUILayout.BeginHorizontal();
            bgIndex = EditorGUILayout.Popup("Preview background", bgIndex, bgLabels);
            previewSettings.background = bgValues[Mathf.Clamp(bgIndex, 0, bgValues.Length - 1)];
            if (previewSettings.background == PreviewBackgroundPreset.Custom)
            {
                previewSettings.backgroundColor = EditorGUILayout.ColorField(new GUIContent("Custom color"),
                    previewSettings.backgroundColor, true, false, false);
                var custom = previewSettings.backgroundColor; custom.a = 1f; previewSettings.backgroundColor = custom;
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox("Background applies to scene-rendered previews: VFX/particles, 3D models/prefabs, animation rigs, material/shader/mesh calibration and UI canvas. Auto uses Black for VFX/particles, Neutral Gray for 3D geometry and legacy Dark Slate otherwise. Sprite, texture, atlas and audio previews are unchanged. Changing it makes affected scene previews outdated; regenerate them to apply.", MessageType.None);
            var rig = state.records.FirstOrDefault(r => r.objectKey == previewSettings.rigKey);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Animation rig", string.IsNullOrEmpty(previewSettings.rigKey) ? "Auto: same-file model only" : rig?.name ?? "Missing rig");
            using (new EditorGUI.DisabledScope(!Fresh))
                if (GUILayout.Button("Use Project selection", GUILayout.Width(150)))
                {
                    var obj = Selection.activeObject as GameObject;
                    var record = obj == null ? null : state.records.FirstOrDefault(r => r.objectKey == GameKitAssetScanner.ObjectKeyOf(obj));
                    if (record != null && IsActive(record) &&
                        AssetDatabase.LoadMainAssetAtPath(record.path) == obj)
                        previewSettings.rigKey = record.objectKey;
                    else message = "Select a discovered main prefab/model root in the active scope.";
                }
            if (GUILayout.Button("Auto", GUILayout.Width(55))) previewSettings.rigKey = "";
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            forcePreview = GUILayout.Toggle(forcePreview, "Force regenerate", GUILayout.Width(130));
            using (new EditorGUI.DisabledScope(!Fresh || state.selectedKeys.Count == 0))
                if (GUILayout.Button("Generate selected (" + state.selectedKeys.Count + ")", GUILayout.Height(26))) StartPreviews();
            if (GUILayout.Button("Open cache", GUILayout.Width(100))) {
                if (Directory.Exists(PreviewRepository.Root)) EditorUtility.RevealInFinder(PreviewRepository.Root);
                else message = "Cache directory is created when a preview job writes output.";
            }
            EditorGUILayout.EndHorizontal();
            EditorGUI.BeginChangeCheck();
            previewFilter = EditorGUILayout.TextField("Filter assets", previewFilter);
            previewSelectedOnly = EditorGUILayout.ToggleLeft("Show only selected objects", previewSelectedOnly);
            if (EditorGUI.EndChangeCheck()) { previewPage = 0; previewListScroll = Vector2.zero; }
            var records = state.records.Where(r => (previewSelectedOnly ? state.selectedKeys.Contains(r.objectKey) :
                r.active && DiscoveryScopePolicy.Allows(Scope, r.path)) &&
                (string.IsNullOrWhiteSpace(previewFilter) || (r.name + " " + r.category + " " + r.path)
                    .IndexOf(previewFilter, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
            int pages = Math.Max(1, (records.Length + PageSize - 1) / PageSize);
            previewPage = Mathf.Clamp(previewPage, 0, pages - 1);
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(previewPage == 0)) if (GUILayout.Button("Previous", GUILayout.Width(80))) previewPage--;
            GUILayout.Label(records.Length + " objects · " + (previewPage+1) + "/" + pages);
            using (new EditorGUI.DisabledScope(previewPage + 1 >= pages)) if (GUILayout.Button("Next", GUILayout.Width(80))) previewPage++;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width * .38f));
            previewListScroll = EditorGUILayout.BeginScrollView(previewListScroll);
            foreach (var record in records.Skip(previewPage*PageSize).Take(PageSize))
                if (GUILayout.Button(new GUIContent(record.name + " · " + record.category, record.path), EditorStyles.miniButton))
                { previewFocus = record.objectKey; frameIndex = 0; LoadPreview(previewFocus); }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.BeginVertical();
            previewDetailScroll = EditorGUILayout.BeginScrollView(previewDetailScroll);
            DrawPreview();
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }
        void LoadPreview(string key)
        {
            ClearImage(); shownReceipt = null; shownAttempt = null; previewViewError = ""; previewSupportNote = "";
            previewFocus = key; previewLoadedKey = key;
            try {
                shownAttempt = PreviewRepository.LoadAttempt(key);
                shownReceipt = PreviewRepository.Load(key);
                if (shownReceipt != null) {
                    frameIndex = Mathf.Clamp(frameIndex, 0, shownReceipt.frames.Count - 1);
                    LoadFrame();
                } else previewSupportNote = ExplainSupport(key);
            } catch (Exception ex) { previewViewError = ex.Message; }
        }
        string ExplainSupport(string key)
        {
            var record = state.records.FirstOrDefault(r => r.objectKey == key);
            if (record == null) return "";
            try { return PreviewSupport.Explain(record, DiscoveryScanner.Resolve(record)) ?? ""; }
            catch (Exception ex) { return ex.GetType().Name + ": " + ex.Message; }
        }
        void LoadFrame()
        {
            ClearImage(); previewViewError = "";
            try {
                if (shownReceipt == null || shownReceipt.frames == null || shownReceipt.frames.Count == 0)
                { previewViewError = "Saved preview receipt has no frames; regenerate the preview."; return; }
                frameIndex = Mathf.Clamp(frameIndex, 0, shownReceipt.frames.Count - 1);
                var frame = shownReceipt.frames[frameIndex];
                var path = PreviewRepository.FramePath(shownReceipt.objectKey, frame);
                if (PreviewRepository.HashFile(path) != frame.sha256) throw new InvalidDataException("Preview PNG checksum mismatch.");
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try {
                    if (!tex.LoadImage(File.ReadAllBytes(path), true) || tex.width != frame.width || tex.height != frame.height)
                        throw new InvalidDataException("Preview PNG invalid.");
                    shownImage = tex; tex = null;
                } finally { if (tex != null) Object.DestroyImmediate(tex); }
            } catch (Exception ex) { previewViewError = ex.Message; }
        }
        void DrawPreview()
        {
            if (string.IsNullOrEmpty(previewFocus)) { EditorGUILayout.HelpBox("Choose an object to inspect its preview.", MessageType.Info); return; }
            if (previewLoadedKey != previewFocus) LoadPreview(previewFocus);
            var record = state.records.FirstOrDefault(r => r.objectKey == previewFocus);
            EditorGUILayout.LabelField(record?.name ?? previewFocus, EditorStyles.boldLabel);
            if (GUILayout.Button("Reload preview from disk")) LoadPreview(previewFocus);
            if (shownAttempt != null) EditorGUILayout.HelpBox(shownAttempt.status + " · " + shownAttempt.message,
                shownAttempt.status == "failed" || shownAttempt.status == "unsupported" ? MessageType.Warning : MessageType.Info);
            if (shownReceipt == null && !string.IsNullOrEmpty(previewSupportNote))
                EditorGUILayout.HelpBox("Preflight: " + previewSupportNote, MessageType.Info);
            if (!string.IsNullOrEmpty(previewViewError)) EditorGUILayout.HelpBox(previewViewError, MessageType.Error);
            if (shownReceipt == null) { EditorGUILayout.LabelField("No published preview."); return; }
            if (shownReceipt.frames == null || shownReceipt.frames.Count == 0)
            { EditorGUILayout.HelpBox("Saved preview receipt has no frames; regenerate the preview.", MessageType.Warning); return; }
            bool current = record != null && IsActive(record) && record.path == shownReceipt.path &&
                record.dependencyHash == shownReceipt.sourceHash &&
                shownReceipt.profile == PreviewRepository.Profile && shownReceipt.unityVersion == Application.unityVersion &&
                shownReceipt.pipeline == PreviewRepository.PipelineSignature() &&
                shownReceipt.settings != null && PreviewRepository.SettingsEquivalent(shownReceipt.settings, previewSettings, shownReceipt.generator) &&
                shownReceipt.fingerprint == PreviewRepository.Fingerprint(record, previewSettings, shownReceipt.generator, shownReceipt.rigKey, shownReceipt.rigHash, shownReceipt.targetKey) &&
                (string.IsNullOrEmpty(shownReceipt.rigKey) || state.records.Any(r => r.objectKey == shownReceipt.rigKey && IsActive(r) && r.dependencyHash == shownReceipt.rigHash));
            if (!current) EditorGUILayout.HelpBox("Historical preview or settings changed. Regenerate to verify current inputs.", MessageType.Warning);
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(frameIndex == 0))
                if (GUILayout.Button("‹", GUILayout.Width(36))) { frameIndex--; LoadFrame(); }
            int next = 0;
            if (shownReceipt.frames.Count > 1) next = EditorGUILayout.IntSlider(frameIndex + 1, 1, shownReceipt.frames.Count) - 1;
            else GUILayout.Label("1 / 1");
            if (next != frameIndex) { frameIndex = next; LoadFrame(); }
            using (new EditorGUI.DisabledScope(frameIndex+1 >= shownReceipt.frames.Count))
                if (GUILayout.Button("›", GUILayout.Width(36))) { frameIndex++; LoadFrame(); }
            EditorGUILayout.EndHorizontal();
            frameIndex = Mathf.Clamp(frameIndex, 0, shownReceipt.frames.Count - 1);
            var frame = shownReceipt.frames[frameIndex];
            EditorGUILayout.LabelField(frame.label + " · " + frame.width + "×" + frame.height +
                (frame.seconds < 0 ? "" : " · " + frame.seconds.ToString("0.00") + "s"), EditorStyles.wordWrappedLabel);
            if (shownImage != null) {
                var rect = GUILayoutUtility.GetRect(100, 300, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(rect, new Color(.22f,.22f,.22f));
                GUI.DrawTexture(rect, shownImage, ScaleMode.ScaleToFit, true);
            }
            Field("Evidence", shownReceipt.evidence); Field("Limitations", shownReceipt.message);
            Field("Generator", shownReceipt.generator); Field("Created", shownReceipt.utc);
            if (!string.IsNullOrEmpty(shownReceipt.background)) Field("Background", shownReceipt.background);
            if (!string.IsNullOrEmpty(shownReceipt.targetKey)) Field("Rendered target", shownReceipt.targetKey);
            Field("Source identity", shownReceipt.objectKey);
            if (GUILayout.Button("Reveal PNG"))
                try { EditorUtility.RevealInFinder(PreviewRepository.FramePath(shownReceipt.objectKey, frame)); }
                catch (Exception ex) { message = ex.Message; }
        }
    }
}
#endif
