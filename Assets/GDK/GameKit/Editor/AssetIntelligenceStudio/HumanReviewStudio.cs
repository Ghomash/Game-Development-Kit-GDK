#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public sealed partial class DiscoveryWindow
    {
        HumanReviewRepository reviewRepo => new HumanReviewRepository();
        HumanReviewCatalog reviewCatalog;
        AiAnalysisState reviewAi;
        HumanReviewRecord reviewDraft;
        ReviewEvidence reviewEvidence;
        AiAnalysisRecord reviewAnalysis;
        string reviewKey = "", reviewSearch = "", reviewMessage = "", bulkValue = "";
        bool reviewSelected, reviewHistory, reviewDirty, reviewLoadFailed;
        int reviewFilter, reviewPage, reviewFrame, bulkField;
        Texture2D reviewImage;
        Vector2 reviewBrowserScroll, reviewViewerScroll, reviewInspectorScroll;
        readonly string[] reviewFilters = { "All saved states", "unreviewed", "draft", "approved", "rejected" };
        readonly string[] bulkFields = { "tags", "labels", "category", "graphicStyle", "family" };
        DiscoveryRecord ReviewAsset => state.records.FirstOrDefault(r => r.objectKey == reviewKey);

        void EnterReview()
        {
            if (reviewDirty) return;
            ReloadReview();
        }
        void CloseReview() { ClearReviewImage(); }
        void ClearReviewImage()
        {
            if (reviewImage != null) DestroyImmediate(reviewImage);
            reviewImage = null;
        }
        bool CanDiscardReview()
        {
            return !reviewDirty || EditorUtility.DisplayDialog("Discard unsaved review?", "Your unsaved edits will be lost. Saved reviews are retained.", "Discard", "Keep editing");
        }
        void ReloadReview()
        {
            try {
                reviewCatalog = reviewRepo.Load();
                reviewAi = AiAnalysisRepository.Load();
                reviewLoadFailed = false;
                reviewDirty = false;
                OpenReviewAsset(reviewKey);
                reviewMessage = "";
            } catch (Exception ex) { reviewLoadFailed = true; reviewMessage = "Review data not loaded: " + ex.Message; }
        }
        void OpenReviewAsset(string key)
        {
            reviewKey = key;
            var asset = ReviewAsset;
            var saved = reviewCatalog?.Find(key);
            reviewDraft = asset == null ? null : saved == null ? new HumanReviewRecord { objectKey = key } : HumanReviewRepository.Copy(saved);
            reviewAnalysis = reviewAi == null ? null : AiAnalysisRepository.Find(reviewAi, key);
            reviewEvidence = ReviewEvidence.Read(state, asset, reviewAnalysis, Fresh);
            reviewDirty = false;
            reviewFrame = 0;
            reviewInspectorScroll = Vector2.zero;
            LoadReviewImage();
        }
        void StartReviewPreview(DiscoveryRecord asset)
        {
            if (asset == null) return;
            if (scanner != null || previewJob != null || aiJob != null || ollamaProbe != null) {
                reviewMessage = "Another queue or connection test is running. Wait for it to finish or cancel it first.";
                return;
            }
            if (!Fresh || !IsActive(asset)) {
                reviewMessage = "Rescan the active scope before regenerating a preview.";
                return;
            }
            if (reviewDirty) {
                reviewMessage = "Save, approve, reject or discard review edits before regenerating the preview.";
                return;
            }
            try {
                previewSettings.Validate();
                PreviewRepository.SaveSettings(previewSettings);
                var single = DiscoveryStore.Copy(state);
                single.selectedKeys.Clear();
                single.selectedKeys.Add(asset.objectKey);
                previewJob = new PreviewJob(single, previewSettings, true, observedRevision, 1);
                message = "Regenerating preview for " + asset.name + " with current preview settings…";
                reviewMessage = "Preview regeneration started for " + asset.name +
                    ". The existing preview stays visible until the new generation is published; AI analysis of this asset will be needed again.";
            } catch (Exception ex) {
                previewJob?.Dispose(); previewJob = null;
                reviewMessage = "Preview regeneration not started: " + ex.Message;
            }
        }
        void StartReviewAnalysis(DiscoveryRecord asset)
        {
            if (asset == null) return;
            if (scanner != null || previewJob != null || aiJob != null || ollamaProbe != null) {
                reviewMessage = "Another queue or connection test is running. Wait for it to finish or cancel it first.";
                return;
            }
            if (!Fresh || !IsActive(asset)) {
                reviewMessage = "Rescan the active scope before AI re-analysis.";
                return;
            }
            if (reviewDirty) {
                reviewMessage = "Save, approve, reject or discard review edits before AI re-analysis.";
                return;
            }
            if (reviewEvidence == null || reviewEvidence.receipt == null) {
                reviewMessage = "No saved valid preview is available for this asset. Regenerate its preview first.";
                return;
            }
            try {
                ollamaSettings.Validate();
                AiAnalysisRepository.SaveSettings(ollamaSettings);
                var single = DiscoveryStore.Copy(state);
                single.selectedKeys.Clear();
                single.selectedKeys.Add(asset.objectKey);
                aiState = AiAnalysisRepository.Load();
                aiJob = new OllamaAnalysisJob(single, ollamaSettings, observedRevision, skipCurrent: false);
                if (aiJob.Total == 0) {
                    var why = string.IsNullOrEmpty(aiJob.SkipSummary) ? "no eligible preview" : aiJob.SkipSummary;
                    aiJob.Dispose(); aiJob = null;
                    reviewMessage = "AI re-analysis was not queued: " + why + ".";
                    return;
                }
                aiMessage = "Re-analyzing " + asset.name + " with local Ollama (ignoring the current saved analysis)…";
                reviewMessage = "AI re-analysis started for " + asset.name +
                    " using the saved preview and local Ollama. The existing saved analysis stays visible until the new result is committed.";
            } catch (Exception ex) {
                aiJob?.Dispose(); aiJob = null;
                reviewMessage = "AI re-analysis not started: " + ex.Message;
            }
        }
        void AfterReviewPreviewFinished()
        {
            if (tab != 5 || reviewCatalog == null) return;
            if (reviewDirty) {
                reviewMessage = "Preview queue finished. Save or discard review edits, then reload saved data to inspect the updated preview.";
                return;
            }
            OpenReviewAsset(reviewKey);
            reviewMessage = "Preview step finished. " + (message ?? "");
        }
        void AfterReviewAiFinished()
        {
            if (tab != 5 || reviewCatalog == null) return;
            if (reviewDirty) {
                reviewMessage = "AI queue finished. Save or discard review edits, then reload saved data to inspect the updated analysis.";
                return;
            }
            reviewAi = AiAnalysisRepository.Load();
            OpenReviewAsset(reviewKey);
            reviewMessage = "AI step finished. " + (aiMessage ?? "");
        }
        void LoadReviewImage()
        {
            ClearReviewImage();
            var receipt = reviewEvidence?.receipt;
            if (receipt == null || reviewFrame < 0 || reviewFrame >= receipt.frames.Count) return;
            try {
                var frame = receipt.frames[reviewFrame];
                var path = PreviewRepository.FramePath(receipt.objectKey, frame);
                if (PreviewRepository.HashFile(path) != frame.sha256) throw new InvalidDataException("Preview checksum changed.");
                reviewImage = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                if (!reviewImage.LoadImage(File.ReadAllBytes(path), true)) throw new InvalidDataException("Preview image could not be decoded.");
            } catch (Exception ex) { ClearReviewImage(); reviewMessage = ex.Message; }
        }
        void HumanReviewGUI()
        {
            if (reviewCatalog == null && !reviewLoadFailed) ReloadReview();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Human Review Studio", EditorStyles.boldLabel);
            if (GUILayout.Button("Reload saved data", GUILayout.Width(150)) && CanDiscardReview()) ReloadReview();
            EditorGUILayout.EndHorizontal();
            if (!Fresh) EditorGUILayout.HelpBox("Historical browsing only. Rescan the active scope to save or approve changes.", MessageType.Warning);
            if (!string.IsNullOrEmpty(reviewMessage)) EditorGUILayout.HelpBox(reviewMessage, reviewLoadFailed ? MessageType.Error : MessageType.Info);
            if (reviewLoadFailed) return;
            EditorGUILayout.BeginHorizontal();
            DrawReviewBrowser();
            DrawReviewViewer();
            DrawReviewInspector();
            EditorGUILayout.EndHorizontal();
        }
        void DrawReviewBrowser()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width * .26f));
            GUILayout.Label("Assets", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            reviewSearch = EditorGUILayout.TextField(reviewSearch);
            reviewSelected = EditorGUILayout.ToggleLeft("Selected only", reviewSelected);
            reviewHistory = EditorGUILayout.ToggleLeft("Include historical assets", reviewHistory);
            reviewFilter = EditorGUILayout.Popup(reviewFilter, reviewFilters);
            if (EditorGUI.EndChangeCheck()) reviewPage = 0;
            // Prepare O(N) lookup tables once per draw, avoiding repeated catalog scans on a large project.
            var reviews = reviewCatalog.records.ToDictionary(r => r.objectKey);
            var selection = new System.Collections.Generic.HashSet<string>(state.selectedKeys);
            var matches = state.records.Where(r => (reviewHistory || (r.active && DiscoveryScopePolicy.Allows(Scope, r.path))) &&
                (!reviewSelected || selection.Contains(r.objectKey)) &&
                (string.IsNullOrEmpty(reviewSearch) || (r.name + " " + r.path + " " + r.category).IndexOf(reviewSearch, StringComparison.OrdinalIgnoreCase) >= 0) &&
                (reviewFilter == 0 || (reviews.ContainsKey(r.objectKey) ? reviews[r.objectKey].status : "unreviewed") == reviewFilters[reviewFilter]))
                .OrderBy(r => r.path, StringComparer.Ordinal).ThenBy(r => r.objectKey, StringComparer.Ordinal).ToArray();
            int pages = Mathf.Max(1, (matches.Length + PageSize - 1) / PageSize);
            reviewPage = Mathf.Clamp(reviewPage, 0, pages - 1);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("‹", GUILayout.Width(30))) reviewPage = Mathf.Max(0, reviewPage - 1);
            GUILayout.Label((reviewPage + 1) + "/" + pages + " · " + matches.Length);
            if (GUILayout.Button("›", GUILayout.Width(30))) reviewPage = Mathf.Min(pages - 1, reviewPage + 1);
            EditorGUILayout.EndHorizontal();
            reviewBrowserScroll = EditorGUILayout.BeginScrollView(reviewBrowserScroll);
            foreach (var asset in matches.Skip(reviewPage * PageSize).Take(PageSize)) {
                var saved = reviews.ContainsKey(asset.objectKey) ? reviews[asset.objectKey] : null;
                string status = saved?.status ?? "unreviewed";
                // Listing reports saved status; the inspector verifies actual currency.
                if (GUILayout.Button(new GUIContent((asset.objectKey == reviewKey ? "▶ " : "") + asset.name + "\n" + asset.category + " · " + status, asset.path), GUILayout.Height(38)) &&
                    asset.objectKey != reviewKey && CanDiscardReview()) OpenReviewAsset(asset.objectKey);
            }
            EditorGUILayout.EndScrollView();
            GUILayout.Label("Bulk edit selected (" + state.selectedKeys.Count + ")", EditorStyles.boldLabel);
            bulkField = EditorGUILayout.Popup(bulkField, bulkFields);
            bulkValue = EditorGUILayout.TextArea(bulkValue, GUILayout.Height(45));
            using (new EditorGUI.DisabledScope(!Fresh || reviewDirty || state.selectedKeys.Count == 0 || string.IsNullOrWhiteSpace(bulkValue))) {
                if (GUILayout.Button("Replace field")) ApplyBulk(false);
                using (new EditorGUI.DisabledScope(bulkField > 1))
                    if (GUILayout.Button("Append unique entries")) ApplyBulk(true);
            }
            EditorGUILayout.EndVertical();
        }
        void DrawReviewViewer()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width * .29f));
            GUILayout.Label("Preview evidence", EditorStyles.boldLabel);
            reviewViewerScroll = EditorGUILayout.BeginScrollView(reviewViewerScroll);
            var asset = ReviewAsset;
            if (asset != null) {
                EditorGUILayout.LabelField(asset.name, EditorStyles.boldLabel);
                EditorGUILayout.SelectableLabel(asset.path, EditorStyles.wordWrappedLabel, GUILayout.Height(45));
                GUILayout.Label(asset.category + " · " + asset.unityType, EditorStyles.wordWrappedLabel);
                if (reviewEvidence != null) EditorGUILayout.HelpBox(reviewEvidence.message, reviewEvidence.aiCurrent ? MessageType.Info : MessageType.Warning);
                var p = reviewEvidence?.receipt;
                if (p != null) {
                    var rect = GUILayoutUtility.GetRect(80, 260, GUILayout.ExpandWidth(true));
                    EditorGUI.DrawRect(rect, new Color(.15f,.15f,.15f));
                    if (reviewImage != null) GUI.DrawTexture(rect, reviewImage, ScaleMode.ScaleToFit, true);
                    var frame = p.frames[reviewFrame];
                    GUILayout.Label(frame.label + " · " + frame.width + " × " + frame.height +
                        (frame.seconds >= 0 ? " · " + frame.seconds.ToString("0.00") + "s" : ""), EditorStyles.wordWrappedLabel);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Previous")) { reviewFrame = (reviewFrame + p.frames.Count - 1) % p.frames.Count; LoadReviewImage(); }
                    GUILayout.Label((reviewFrame + 1) + "/" + p.frames.Count);
                    if (GUILayout.Button("Next")) { reviewFrame = (reviewFrame + 1) % p.frames.Count; LoadReviewImage(); }
                    EditorGUILayout.EndHorizontal();
                    GUILayout.Label(reviewAnalysis?.previewFiles?.Contains(frame.file) == true ?
                        (string.IsNullOrEmpty(reviewAnalysis.previewEvidenceIdentity) ? "Listed in legacy AI receipt" : "Sent to AI") : "Not listed in AI receipt", EditorStyles.miniLabel);
                } else GUILayout.Label("No valid preview available.", EditorStyles.wordWrappedLabel);
                if (reviewAnalysis != null) {
                    GUILayout.Label((reviewAnalysis.analysisSource == AiAnalysisRepository.SourceAgent ? "Agent analysis: " : "AI model: ") + reviewAnalysis.model, EditorStyles.wordWrappedLabel);
                    GUILayout.Label("Analyzed: " + reviewAnalysis.analyzedUtc, EditorStyles.wordWrappedLabel);
                    GUILayout.Label("Analysis ID: " + reviewAnalysis.analysisId, EditorStyles.wordWrappedLabel);
                }
                bool reviewBusy = !IsActive(asset) || reviewDirty || scanner != null || previewJob != null || aiJob != null || ollamaProbe != null;
                using (new EditorGUI.DisabledScope(reviewBusy))
                    if (GUILayout.Button("Regenerate this asset's preview (current settings)"))
                        StartReviewPreview(asset);
                using (new EditorGUI.DisabledScope(reviewBusy || reviewEvidence == null || reviewEvidence.receipt == null))
                    if (GUILayout.Button("Re-analyze this asset with AI (local Ollama)"))
                        StartReviewAnalysis(asset);
                if (reviewDirty) EditorGUILayout.HelpBox("Save or discard review edits before regenerating the preview or re-analyzing with AI.", MessageType.Info);
                if (previewJob != null || aiJob != null) EditorGUILayout.HelpBox("Queue running. Progress and Cancel are shown at the top of the window.", MessageType.Info);
            } else GUILayout.Label("Choose an asset from the browser.");
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }
        void DrawReviewInspector()
        {
            EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            GUILayout.Label("Metadata inspector", EditorStyles.boldLabel);
            var asset = ReviewAsset;
            if (reviewDraft == null || asset == null) { GUILayout.Label("Choose an asset to review."); EditorGUILayout.EndVertical(); return; }
            var saved = reviewCatalog.Find(asset.objectKey);
            string status = ReviewResolver.Status(saved, asset, reviewAnalysis, reviewEvidence?.previewIdentity,
                Fresh && reviewEvidence != null && reviewEvidence.sourceCurrent, reviewEvidence != null && reviewEvidence.aiCurrent);
            GUILayout.Label("Saved: " + status + " · v" + (saved?.revision ?? 0) + (reviewDirty ? " · unsaved changes" : ""), EditorStyles.boldLabel);
            bool canEdit = IsActive(asset) && reviewEvidence != null && reviewEvidence.sourceCurrent;
            reviewInspectorScroll = EditorGUILayout.BeginScrollView(reviewInspectorScroll);
            using (new EditorGUI.DisabledScope(!canEdit)) {
                EditorGUI.BeginChangeCheck();
                reviewDraft.manualOnly = EditorGUILayout.ToggleLeft("Human only (ignore inherited AI values)", reviewDraft.manualOnly);
                if (EditorGUI.EndChangeCheck()) MarkReviewDirty();
                foreach (var field in ReviewResolver.Fields) DrawReviewField(field);
                GUILayout.Label("Personal notes (never sent to AI)", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                reviewDraft.notes = EditorGUILayout.TextArea(reviewDraft.notes ?? "", GUILayout.MinHeight(65));
                if (EditorGUI.EndChangeCheck()) MarkReviewDirty();
                EditorGUILayout.Space();
                GUILayout.Label("Saved revision history", EditorStyles.boldLabel);
                foreach (var entry in reviewCatalog.history.Where(h => h.snapshot.objectKey == asset.objectKey).OrderByDescending(h => h.snapshot.revision)) {
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Label("v" + entry.snapshot.revision + " · " + entry.action + "\n" + entry.snapshot.modifiedUtc, EditorStyles.wordWrappedLabel);
                    if (GUILayout.Button("Restore", GUILayout.Width(70)) && saved != null && CanDiscardReview()) {
                        reviewDraft = HumanReviewRepository.RestoreDraft(entry.snapshot, saved);
                        MarkReviewDirty(); reviewMessage = "Historical revision loaded as an unsaved draft. Save to create a new revision.";
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }
            EditorGUILayout.EndScrollView();
            using (new EditorGUI.DisabledScope(!canEdit)) {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Save draft")) CommitReview("draft");
                if (GUILayout.Button("Approve")) CommitReview("approved");
                if (GUILayout.Button("Reject") && EditorUtility.DisplayDialog("Reject metadata?", "Record a rejected review; retained AI and human metadata will not be deleted.", "Reject", "Cancel")) CommitReview("rejected");
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();
        }
        void MarkReviewDirty() { reviewDirty = true; reviewDraft.status = "draft"; }
        void DrawReviewField(ReviewFieldDefinition field)
        {
            var over = reviewDraft.Find(field.key);
            string original = ReviewResolver.Original(field, reviewAnalysis);
            GUILayout.Label(field.label, EditorStyles.boldLabel);
            GUILayout.Label("AI: " + (string.IsNullOrEmpty(original) ? "—" : original), EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.BeginHorizontal();
            bool enabled;
            using (new EditorGUI.DisabledScope(over?.locked == true))
                enabled = EditorGUILayout.ToggleLeft("Override", over != null, GUILayout.Width(85));
            if (enabled && over == null) { ReviewResolver.Set(reviewDraft, field.key, reviewDraft.manualOnly ? "" : original, false); over = reviewDraft.Find(field.key); MarkReviewDirty(); }
            else if (!enabled && over != null) { reviewDraft.overrides.Remove(over); over = null; MarkReviewDirty(); }
            if (over != null) {
                bool locked = EditorGUILayout.ToggleLeft("Lock", over.locked, GUILayout.Width(65));
                if (locked != over.locked) { over.locked = locked; MarkReviewDirty(); }
            }
            GUILayout.Label(ReviewResolver.Provenance(field, reviewAnalysis, reviewDraft, !reviewDirty && ReviewResolver.Status(reviewCatalog.Find(reviewKey), ReviewAsset, reviewAnalysis, reviewEvidence?.previewIdentity, Fresh && reviewEvidence != null && reviewEvidence.sourceCurrent, reviewEvidence != null && reviewEvidence.aiCurrent) == "approved"), EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
            if (over != null) {
                using (new EditorGUI.DisabledScope(over.locked)) {
                    EditorGUI.BeginChangeCheck();
                    over.value = EditorGUILayout.TextArea(over.value ?? "", GUILayout.MinHeight(field.list || field.key == "caption" ? 48 : 22));
                    if (EditorGUI.EndChangeCheck()) MarkReviewDirty();
                }
                if (field.list) GUILayout.Label("One entry per line", EditorStyles.miniLabel);
            } else GUILayout.Label("Effective: " + ReviewResolver.Effective(field, reviewAnalysis, reviewDraft), EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();
        }
        void BindReview(HumanReviewRecord draft, DiscoveryRecord asset, AiAnalysisRecord ai, ReviewEvidence evidence, string status)
        {
            if (!evidence.sourceCurrent) throw new InvalidOperationException("Asset or scope changed. Rescan before saving.");
            if (status == "approved") {
                if (!draft.manualOnly && !evidence.aiCurrent) throw new InvalidOperationException("Approval requires current AI evidence, or explicit Human only mode.");
                foreach (var key in new[] { "caption", "category" })
                    if (string.IsNullOrWhiteSpace(ReviewResolver.Effective(ReviewResolver.Fields.First(f => f.key == key), ai, draft)))
                        throw new InvalidOperationException("Approval requires a nonempty description and semantic category.");
            }
            draft.status = status; draft.assetPath = asset.path; draft.sourceHash = asset.dependencyHash;
            draft.analysisId = ai?.analysisId ?? ""; draft.previewIdentity = evidence.previewIdentity;
        }
        void CommitReview(string status)
        {
            try {
                var asset = ReviewAsset;
                var ai = AiAnalysisRepository.Find(AiAnalysisRepository.Load(), asset.objectKey);
                var evidence = ReviewEvidence.Read(state, asset, ai, Fresh);
                if ((ai?.analysisId ?? "") != (reviewAnalysis?.analysisId ?? "") || evidence.previewIdentity != reviewEvidence.previewIdentity)
                    throw new InvalidOperationException("Evidence changed while editing. Reload before committing; copy unsaved notes first.");
                var draft = HumanReviewRepository.Copy(reviewDraft);
                BindReview(draft, asset, ai, evidence, status);
                reviewCatalog = reviewRepo.Commit(new[] { draft }, status);
                reviewDirty = false; ReloadReview(); if (!reviewLoadFailed) reviewMessage = "Review saved: " + status;
            } catch (Exception ex) { reviewMessage = "Review not saved: " + ex.Message; }
        }
        void ApplyBulk(bool append)
        {
            if (!EditorUtility.DisplayDialog("Bulk edit selected assets?", "A new draft revision will be created for each eligible selected asset. Locked fields are skipped. Approval must be repeated.", "Apply", "Cancel")) return;
            try {
                var aiCatalog = AiAnalysisRepository.Load();
                var catalog = reviewRepo.Load();
                var drafts = new System.Collections.Generic.List<HumanReviewRecord>();
                int skipped = 0;
                foreach (var key in state.selectedKeys.Distinct()) {
                    var asset = state.records.FirstOrDefault(r => r.objectKey == key);
                    if (asset == null || !IsActive(asset)) throw new InvalidOperationException("Selection is stale. No changes were saved.");
                    var ai = AiAnalysisRepository.Find(aiCatalog, key);
                    var evidence = ReviewEvidence.Read(state, asset, ai, Fresh);
                    var saved = catalog.Find(key);
                    var draft = saved == null ? new HumanReviewRecord { objectKey = key } : HumanReviewRepository.Copy(saved);
                    if (!ReviewResolver.BulkSet(draft, ai, bulkFields[bulkField], bulkValue, append)) { skipped++; continue; }
                    BindReview(draft, asset, ai, evidence, "draft"); drafts.Add(draft);
                }
                if (drafts.Count > 0) reviewRepo.Commit(drafts, append ? "bulk append" : "bulk replace");
                ReloadReview(); reviewMessage = drafts.Count + " reviews updated, " + skipped + " locked fields skipped.";
            } catch (Exception ex) { reviewMessage = "Bulk edit not committed: " + ex.Message; }
        }
    }
}
#endif
