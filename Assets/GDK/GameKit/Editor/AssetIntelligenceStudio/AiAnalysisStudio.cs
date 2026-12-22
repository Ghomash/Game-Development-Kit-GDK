#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public sealed partial class DiscoveryWindow
    {
        AiAnalysisState aiState;
        OllamaSettings ollamaSettings = new OllamaSettings();
        OllamaAnalysisJob aiJob;
        string aiFocus = "", aiMessage = "";
        Vector2 aiListScroll, aiDetailScroll;
        bool aiShowRaw;
        UnityWebRequest ollamaProbe;
        UnityWebRequestAsyncOperation ollamaProbeOperation;
        string ollamaProbeMessage = "Not checked";
        void InitAi()
        {
            try { ollamaSettings = AiAnalysisRepository.LoadSettings(); }
            catch (Exception ex) { ollamaSettings = new OllamaSettings(); aiMessage = "Ollama settings not loaded: " + ex.Message; }
            try { aiState = AiAnalysisRepository.Load(); }
            catch (Exception ex) { aiState = new AiAnalysisState(); aiMessage = "AI catalog not loaded: " + ex.Message; }
        }
        void CloseAi()
        {
            aiJob?.Dispose(); aiJob = null;
            if (ollamaProbe != null) { ollamaProbe.Abort(); ollamaProbe.Dispose(); ollamaProbe = null; ollamaProbeOperation = null; }
        }
        void StartOllamaProbe()
        {
            if (ollamaProbe != null || aiJob != null) return;
            try {
                ollamaSettings.Validate();
                ollamaProbe = UnityWebRequest.Get(ollamaSettings.endpoint.TrimEnd('/') + "/api/tags");
                ollamaProbe.timeout = 12;
                ollamaProbe.redirectLimit = 0;
                ollamaProbeOperation = ollamaProbe.SendWebRequest();
                ollamaProbeMessage = "Checking local Ollama…";
            } catch (Exception ex) { ollamaProbeMessage = ex.Message; }
        }
        void TickOllamaProbe()
        {
            if (ollamaProbe == null || ollamaProbeOperation == null || !ollamaProbeOperation.isDone) return;
            try {
                if (ollamaProbe.result != UnityWebRequest.Result.Success)
                    ollamaProbeMessage = "Connection failed: " + ollamaProbe.error;
                else {
                    var data = JsonUtility.FromJson<OllamaTagsResponse>(ollamaProbe.downloadHandler.text);
                    var names = data == null || data.models == null ? new string[0] : data.models.Where(m => m != null).Select(m => m.name).ToArray();
                    bool found = names.Any(n => string.Equals(n, ollamaSettings.model, StringComparison.OrdinalIgnoreCase));
                    ollamaProbeMessage = found ? "Connected · requested model is installed." : "Connected · model not found. Installed: " + string.Join(", ", names.Take(20));
                }
            } catch (Exception ex) { ollamaProbeMessage = "Probe response invalid: " + ex.Message; }
            finally { ollamaProbe.Dispose(); ollamaProbe = null; ollamaProbeOperation = null; }
            Repaint();
        }
        void StartAiAnalysis()
        {
            if (!Fresh || scanner != null || previewJob != null || aiJob != null || !TrySave()) return;
            try {
                ollamaSettings.Validate();
                AiAnalysisRepository.SaveSettings(ollamaSettings);
                aiState = AiAnalysisRepository.Load();
                aiJob = new OllamaAnalysisJob(state, ollamaSettings, observedRevision);
                aiMessage = "Manual AI analysis started · " + aiJob.Total + " eligible of " + aiJob.SelectedTotal + " selected" +
                    (aiJob.Skipped > 0 ? " · skipped " + aiJob.Skipped + " (" + aiJob.SkipSummary + ")" : "") + ".";
            } catch (Exception ex) { aiMessage = ex.Message; }
        }
        void TickAi()
        {
            TickOllamaProbe();
            if (aiJob == null) return;
            try {
                bool done = aiJob.Step();
                aiMessage = aiJob.LastMessage ?? aiMessage;
                if (done) {
                    aiMessage = (aiJob.Cancelled ? "Cancelled · " : "Finished · ") + aiJob.Completed +
                        " analyzed, " + aiJob.Failed + " failed, " + (aiJob.Total - aiJob.Processed) + " not started" +
                        (aiJob.Skipped > 0 ? " · skipped " + aiJob.Skipped + " (" + aiJob.SkipSummary + ")" : "") +
                        ". " + aiMessage;
                    aiJob.Dispose(); aiJob = null;
                    aiState = AiAnalysisRepository.Load();
                    AfterReviewAiFinished();
                }
            } catch (Exception ex) {
                aiMessage = "AI queue stopped: " + ex.Message;
                aiJob?.Dispose(); aiJob = null;
            }
            Repaint();
        }
        void AiProgressGUI()
        {
            if (aiJob == null) return;
            var rect = GUILayoutUtility.GetRect(0, 20, GUILayout.ExpandWidth(true));
            EditorGUI.ProgressBar(rect, (float)aiJob.Processed / Mathf.Max(1, aiJob.Total),
                aiJob.Processed + " / " + aiJob.Total + " eligible assets · skipped " + aiJob.Skipped + " · " +
                (aiJob.IsWaiting ? "waiting for Ollama" : "preparing"));
            if (GUILayout.Button("Cancel AI queue")) aiJob.Cancel();
        }
        void AiAnalysisGUI()
        {
            EditorGUILayout.HelpBox("AI analysis is manual only. The queue accepts only explicitly selected, current assets with a checksum-valid, current Preview receipt. Images are sent to the configured local Ollama endpoint; no cloud AI request is made.", MessageType.Info);
            if (!Fresh) EditorGUILayout.HelpBox("Rescan the active scope before analysis.", MessageType.Warning);
            EditorGUILayout.LabelField("Local Ollama connection", EditorStyles.boldLabel);
            ollamaSettings.endpoint = EditorGUILayout.TextField("Endpoint", ollamaSettings.endpoint);
            ollamaSettings.model = EditorGUILayout.TextField("Model", ollamaSettings.model);
            EditorGUILayout.BeginHorizontal();
            ollamaSettings.timeoutSeconds = EditorGUILayout.IntSlider("Timeout (seconds)", ollamaSettings.timeoutSeconds, 15, 300);
            EditorGUILayout.EndHorizontal();
            ollamaSettings.maxImagesPerAsset = EditorGUILayout.IntSlider("Images per asset", ollamaSettings.maxImagesPerAsset, 1, 8);
            ollamaSettings.temperature = EditorGUILayout.Slider("Temperature", ollamaSettings.temperature, 0f, 1f);
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(ollamaProbe != null || aiJob != null))
                if (GUILayout.Button("Test local connection", GUILayout.Width(170))) StartOllamaProbe();
            GUILayout.Label(ollamaProbeMessage, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Save Ollama settings", GUILayout.Width(170))) {
                try { AiAnalysisRepository.SaveSettings(ollamaSettings); aiMessage = "Settings saved."; }
                catch (Exception ex) { aiMessage = ex.Message; }
            }
            using (new EditorGUI.DisabledScope(!Fresh || state.selectedKeys.Count == 0 || aiJob != null || previewJob != null || ollamaProbe != null))
                if (GUILayout.Button("Analyze selected with Ollama (" + state.selectedKeys.Count + ")", GUILayout.Height(26))) StartAiAnalysis();
            EditorGUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(aiMessage)) EditorGUILayout.HelpBox(aiMessage, aiMessage.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0 || aiMessage.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 ? MessageType.Warning : MessageType.Info);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Analysis results", EditorStyles.boldLabel);
            var records = state.records.Where(r => r.active && DiscoveryScopePolicy.Allows(Scope, r.path) &&
                (state.selectedKeys.Contains(r.objectKey) || AiAnalysisRepository.Find(aiState, r.objectKey) != null))
                .OrderBy(r => r.path, StringComparer.Ordinal).ToArray();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width * .38f));
            aiListScroll = EditorGUILayout.BeginScrollView(aiListScroll, GUILayout.MinHeight(180));
            foreach (var record in records) {
                var analysis = AiAnalysisRepository.Find(aiState, record.objectKey);
                string suffix = analysis == null ? " · not analyzed" : " · " + analysis.status;
                if (GUILayout.Button(record.name + suffix, EditorStyles.miniButton)) aiFocus = record.objectKey;
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.BeginVertical();
            aiDetailScroll = EditorGUILayout.BeginScrollView(aiDetailScroll, GUILayout.MinHeight(180));
            DrawAiResult();
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }
        void DrawAiResult()
        {
            if (string.IsNullOrEmpty(aiFocus)) { EditorGUILayout.HelpBox("Choose an asset to inspect its saved AI analysis.", MessageType.Info); return; }
            var asset = state.records.FirstOrDefault(r => r.objectKey == aiFocus);
            var analysis = AiAnalysisRepository.Find(aiState, aiFocus);
            EditorGUILayout.LabelField(asset == null ? aiFocus : asset.name, EditorStyles.boldLabel);
            if (analysis == null) { EditorGUILayout.HelpBox("No saved analysis for this asset. Select it in Explorer, generate its Preview, then explicitly start AI analysis.", MessageType.Info); return; }
            EditorGUILayout.LabelField("Source: " + (analysis.analysisSource == AiAnalysisRepository.SourceAgent ? "Agent-assisted visual analysis (not local Ollama)" : "Local Ollama"), EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Model: " + analysis.model, EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Analysis ID: " + analysis.analysisId, EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Analyzed: " + analysis.analyzedUtc, EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Prompt: " + analysis.promptVersion, EditorStyles.miniLabel);
            if (asset == null || !asset.active || asset.dependencyHash != analysis.sourceDependencyHash || asset.path != analysis.assetPath)
                EditorGUILayout.HelpBox("This result belongs to a historical source version. Rescan and analyze again if needed.", MessageType.Warning);
            var r = analysis.result;
            EditorGUILayout.LabelField("Caption", EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(r.caption, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(36));
            EditorGUILayout.LabelField("Classification", EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(r.category + (string.IsNullOrEmpty(r.subcategory) ? "" : " / " + r.subcategory));
            EditorGUILayout.LabelField("Graphic style", EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(string.IsNullOrEmpty(r.graphicStyle) ? "—" : r.graphicStyle);
            DrawStringList("Tags", r.tags); DrawStringList("Labels", r.labels); DrawStringList("Potential usage", r.potentialUsage);
            EditorGUILayout.LabelField("Visual attributes", EditorStyles.miniBoldLabel);
            if (r.visualAttributes != null) {
                DrawStringList("Dominant colors", r.visualAttributes.dominantColors);
                EditorGUILayout.LabelField("Complexity: " + r.visualAttributes.visualComplexity);
                EditorGUILayout.LabelField("Shape language: " + r.visualAttributes.shapeLanguage);
                EditorGUILayout.LabelField("Composition: " + r.visualAttributes.composition);
                EditorGUILayout.LabelField("Motion: " + r.visualAttributes.motionDescription);
            }
            EditorGUILayout.LabelField("Model confidence (uncalibrated)", EditorStyles.miniBoldLabel);
            if (r.confidence != null) EditorGUILayout.LabelField("Category " + ConfidenceText(r.confidence.category) + " · Style " + ConfidenceText(r.confidence.style) + " · Subject " + ConfidenceText(r.confidence.subject) + " · Usage " + ConfidenceText(r.confidence.usage));
            DrawStringList("Uncertainties", r.uncertainties);
            aiShowRaw = EditorGUILayout.Foldout(aiShowRaw, "Raw model response");
            if (aiShowRaw) EditorGUILayout.TextArea(analysis.rawResponse ?? "", GUILayout.MinHeight(100));
            EditorGUILayout.LabelField("Preview fingerprint", EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(analysis.previewFingerprint ?? "", EditorStyles.wordWrappedMiniLabel, GUILayout.Height(34));
            if (GUILayout.Button("Reveal AI catalog")) EditorUtility.RevealInFinder(AiAnalysisRepository.FilePath);
        }
        static string ConfidenceText(float value) => value < 0 ? "n/a" : value.ToString("0.00");
        static void DrawStringList(string title, string[] values)
        {
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(values == null || values.Length == 0 ? "—" : string.Join(", ", values), EditorStyles.wordWrappedLabel);
        }
    }
}
#endif
