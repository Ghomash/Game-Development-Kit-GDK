#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public sealed class OllamaAnalysisJob : IDisposable
    {
        // Benchmarked on the project's 6 GB laptop GPU: four parallel real-preview
        // requests were slower per asset (~20 s) than one in-flight request (~12 s).
        const int MaxInFlight = 1;

        sealed class PendingRequest
        {
            public DiscoveryRecord record;
            public UnityWebRequest request;
            public UnityWebRequestAsyncOperation operation;
            public string identity;
            public List<string> files;
        }

        readonly DiscoveryState snapshot;
        readonly ScanScope scope;
        readonly OllamaSettings settings;
        readonly int revision;
        readonly DiscoveryRecord[] selected;
        readonly AiAnalysisState catalog;
        readonly bool skipCurrent;
        readonly List<PendingRequest> active = new List<PendingRequest>();
        int nextToStart, processed;
        bool cancelled;
        public int Processed => processed;
        public int Total => selected.Length;
        public int SelectedTotal { get; private set; }
        public int Skipped { get; private set; }
        public int SkippedPreview { get; private set; }
        public int SkippedExisting { get; private set; }
        public int SkippedOther { get; private set; }
        public string SkipSummary { get; private set; } = "";
        public int Completed { get; private set; }
        public int Failed { get; private set; }
        public bool Cancelled => cancelled;
        public string LastMessage { get; private set; }
        public AiAnalysisState Catalog => catalog;
        public bool IsWaiting => active.Count > 0;

        public OllamaAnalysisJob(DiscoveryState state, OllamaSettings settings, int observedRevision, bool skipCurrent = true)
        {
            this.settings = JsonUtility.FromJson<OllamaSettings>(JsonUtility.ToJson(settings));
            this.settings.Validate();
            this.skipCurrent = skipCurrent;
            snapshot = DiscoveryStore.Copy(state);
            if (snapshot.scopes == null || snapshot.activeScope < 0 || snapshot.activeScope >= snapshot.scopes.Count)
                throw new InvalidOperationException("Active scan scope is invalid.");
            scope = snapshot.scopes[snapshot.activeScope];
            DiscoveryScopePolicy.Validate(scope);
            revision = observedRevision;
            if (EditorApplication.isPlayingOrWillChangePlaymode || GdkLocalAssetImportNotice.Revision != revision ||
                snapshot.lastScopeSignature != DiscoveryScopePolicy.Signature(scope) || string.IsNullOrEmpty(snapshot.lastScanUtc))
                throw new InvalidOperationException("Rescan the current scope before AI analysis.");
            if (snapshot.selectedKeys == null || snapshot.selectedKeys.Count == 0)
                throw new InvalidOperationException("Select one or more assets in Explorer first.");
            catalog = AiAnalysisRepository.Load();
            var keys = new HashSet<string>(snapshot.selectedKeys);
            var selectedRecords = snapshot.records.Where(r => keys.Contains(r.objectKey)).ToList();
            if (selectedRecords.Count != keys.Count)
                throw new InvalidOperationException("One or more selected asset records are missing.");

            SelectedTotal = keys.Count;
            var latest = AiAnalysisRepository.LatestByKey(catalog);
            var eligible = new List<DiscoveryRecord>();
            int skippedPreview = 0, skippedExisting = 0, skippedOther = 0;
            foreach (var record in selectedRecords)
            {
                string reason;
                bool previewIssue;
                if (!TryValidateInput(record, out reason, out previewIssue))
                {
                    if (previewIssue) skippedPreview++; else skippedOther++;
                    continue;
                }
                latest.TryGetValue(record.objectKey, out var prior);
                var receipt = PreviewRepository.Load(record.objectKey);
                if (skipCurrent && IsCurrentAnalysis(prior, record, receipt))
                {
                    skippedExisting++;
                    continue;
                }
                eligible.Add(record);
            }
            selected = eligible.ToArray();
            SkippedPreview = skippedPreview;
            SkippedExisting = skippedExisting;
            SkippedOther = skippedOther;
            Skipped = skippedPreview + skippedExisting + skippedOther;
            var parts = new List<string>();
            if (skippedPreview > 0) parts.Add(skippedPreview + " without a current valid preview");
            if (skippedExisting > 0) parts.Add(skippedExisting + " already analyzed with current inputs");
            if (skippedOther > 0) parts.Add(skippedOther + " outside scope or changed");
            SkipSummary = string.Join(", ", parts);
        }

        bool TryValidateInput(DiscoveryRecord record, out string reason, out bool previewIssue)
        {
            reason = "";
            previewIssue = false;
            try
            {
                if (!record.active || record.availability != "discovered" || !DiscoveryScopePolicy.Allows(scope, record.path))
                {
                    reason = "Selected asset is no longer active/in scope: " + record.path;
                    return false;
                }
                var path = AssetDatabase.GUIDToAssetPath(record.guid);
                if (path != record.path || AssetDatabase.GetAssetDependencyHash(path).ToString() != record.dependencyHash)
                {
                    reason = "Asset changed since discovery. Rescan: " + record.path;
                    return false;
                }
                PreviewReceipt receipt;
                try { receipt = PreviewRepository.Load(record.objectKey); }
                catch (Exception ex)
                {
                    previewIssue = true;
                    reason = "Saved preview receipt is invalid: " + ex.Message;
                    return false;
                }
                if (receipt == null || !PreviewRepository.ValidFrames(receipt))
                {
                    previewIssue = true;
                    reason = "A complete, checksum-valid preview is required: " + record.name;
                    return false;
                }
                if (receipt.path != record.path || receipt.sourceHash != record.dependencyHash ||
                    receipt.profile != PreviewRepository.Profile || receipt.unityVersion != Application.unityVersion ||
                    receipt.pipeline != PreviewRepository.PipelineSignature() || receipt.settings == null ||
                    receipt.fingerprint != PreviewRepository.Fingerprint(record, receipt.settings, receipt.generator, receipt.rigKey, receipt.rigHash, receipt.targetKey))
                {
                    previewIssue = true;
                    reason = "Preview is historical or stale. Regenerate it first: " + record.name;
                    return false;
                }
                if (!string.IsNullOrEmpty(receipt.rigKey))
                {
                    var rig = snapshot.records.FirstOrDefault(r => r.objectKey == receipt.rigKey && r.active &&
                        r.availability == "discovered" && DiscoveryScopePolicy.Allows(scope, r.path));
                    if (rig == null || rig.dependencyHash != receipt.rigHash ||
                        AssetDatabase.GUIDToAssetPath(rig.guid) != rig.path ||
                        AssetDatabase.GetAssetDependencyHash(rig.path).ToString() != rig.dependencyHash)
                    {
                        previewIssue = true;
                        reason = "Preview rig changed or is outside the active scope: " + record.name;
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                reason = "Asset validation failed: " + ex.Message;
                return false;
            }
        }

        void ValidateInput(DiscoveryRecord record)
        {
            if (!TryValidateInput(record, out var reason, out _))
                throw new InvalidOperationException(reason);
        }

        bool IsCurrentAnalysis(AiAnalysisRecord analysis, DiscoveryRecord record, PreviewReceipt receipt)
        {
            if (analysis == null || analysis.result == null || analysis.status != "analyzed") return false;
            if (analysis.objectKey != record.objectKey || analysis.assetPath != record.path) return false;
            // Agent analyses are evidence-bound but not tied to an Ollama model name.
            // Legacy records have no source and keep the original Ollama-only rule.
            if (analysis.analysisSource != AiAnalysisRepository.SourceAgent &&
                (analysis.model != settings.model || analysis.endpoint != settings.endpoint)) return false;
            if (analysis.sourceDependencyHash != record.dependencyHash || analysis.previewFingerprint != receipt.fingerprint ||
                analysis.promptVersion != AiAnalysisRepository.PromptVersion) return false;
            var identity = Identity(receipt);
            if (!string.IsNullOrEmpty(analysis.previewEvidenceIdentity) && analysis.previewEvidenceIdentity != identity) return false;
            var expectedFiles = SelectFrames(receipt.frames, settings.maxImagesPerAsset).Select(f => f.file).ToArray();
            return analysis.previewFiles != null && analysis.previewFiles.SequenceEqual(expectedFiles);
        }

        public void Cancel()
        {
            if (cancelled) return;
            cancelled = true;
            var slots = active.ToArray();
            active.Clear();
            foreach (var slot in slots)
            {
                try { slot.request.Abort(); } catch (Exception) { }
                try
                {
                    AiAnalysisRepository.Attempt(catalog, slot.record.objectKey, "cancelled", settings.model,
                        "User cancelled the analysis queue; any previously saved analysis is retained.");
                }
                catch (Exception ex) { LastMessage = "Cancelled; attempt log could not be saved: " + ex.Message; }
                try { slot.request.Dispose(); } catch (Exception) { }
            }
        }

        public bool Step()
        {
            if (cancelled) return true;
            if (EditorApplication.isPlayingOrWillChangePlaymode || GdkLocalAssetImportNotice.Revision != revision)
                throw new InvalidOperationException("Project changed during AI analysis. Queue stopped; completed results remain saved.");
            StartAvailable();
            FinishReady();
            return active.Count == 0 && nextToStart >= Total;
        }

        void StartAvailable()
        {
            while (active.Count < MaxInFlight && nextToStart < Total)
            {
                var record = selected[nextToStart++];
                UnityWebRequest request = null;
                try
                {
                    ValidateInput(record);
                    var receipt = PreviewRepository.Load(record.objectKey);
                    var identity = Identity(receipt);
                    var chosen = SelectFrames(receipt.frames, settings.maxImagesPerAsset);
                    var images = ReadPreviewImages(record, chosen, out var files);
                    receipt.frames = chosen;
                    var body = new OllamaChatRequest {
                        model = settings.model,
                        stream = false,
                        format = "json",
                        options = new OllamaOptions { temperature = settings.temperature, num_predict = 1200 },
                        messages = new[] { new OllamaMessage { role = "user", content = OllamaPromptBuilder.Build(record, receipt), images = images } }
                    };
                    var json = JsonUtility.ToJson(body);
                    var url = settings.endpoint.TrimEnd('/') + "/api/chat";
                    request = new UnityWebRequest(url, "POST") {
                        uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                        downloadHandler = new DownloadHandlerBuffer(),
                        timeout = settings.timeoutSeconds,
                        redirectLimit = 0
                    };
                    request.SetRequestHeader("Content-Type", "application/json");
                    var operation = request.SendWebRequest();
                    active.Add(new PendingRequest {
                        record = record, request = request, operation = operation, identity = identity, files = files
                    });
                    LastMessage = "Sending " + record.name + " to local Ollama" +
                        (active.Count > 1 ? " (" + active.Count + " requests in flight)…" : "…");
                    request = null;
                }
                catch (Exception ex)
                {
                    if (request != null)
                    {
                        try { request.Abort(); } catch (Exception) { }
                        request.Dispose();
                    }
                    Failed++;
                    processed++;
                    LastMessage = record.name + ": " + ex.GetType().Name + " — " + ex.Message;
                    try { AiAnalysisRepository.Attempt(catalog, record.objectKey, "failed", settings.model, LastMessage); }
                    catch (Exception saveError) { LastMessage += " | Attempt log save failed: " + saveError.Message; }
                }
            }
        }

        void FinishReady()
        {
            for (int i = 0; i < active.Count; )
            {
                if (!active[i].operation.isDone) { i++; continue; }
                var slot = active[i];
                active.RemoveAt(i);
                FinishRequest(slot);
            }
        }

        void FinishRequest(PendingRequest slot)
        {
            var record = slot.record;
            try
            {
                var request = slot.request;
                if (request.result != UnityWebRequest.Result.Success)
                    throw new IOException("Ollama HTTP error " + request.responseCode + ": " + request.error + ResponseExcerpt(request));
                var envelope = JsonUtility.FromJson<OllamaChatResponse>(request.downloadHandler.text);
                if (envelope == null || !string.IsNullOrEmpty(envelope.error))
                    throw new InvalidDataException(envelope == null ? "Invalid Ollama response envelope." : envelope.error);
                if (envelope.message == null || string.IsNullOrWhiteSpace(envelope.message.content))
                    throw new InvalidDataException("Ollama returned no message content.");
                var raw = envelope.message.content;
                var parsed = JsonUtility.FromJson<AiModelOutput>(OllamaPromptBuilder.JsonOnly(raw));
                OllamaPromptBuilder.Validate(parsed);
                ValidateInput(record); // Recheck identity, scope, source and preview after the network round trip.
                var receipt = PreviewRepository.Load(record.objectKey);
                if (Identity(receipt) != slot.identity) throw new InvalidDataException("Preview generation changed during analysis.");
                var result = new AiAnalysisRecord {
                    analysisId = Guid.NewGuid().ToString("N"), objectKey = record.objectKey, assetPath = record.path, assetName = record.name,
                    categoryFromUnity = record.category, model = settings.model, endpoint = settings.endpoint,
                    analysisSource = AiAnalysisRepository.SourceOllama,
                    analyzedUtc = DateTime.UtcNow.ToString("o"), sourceDependencyHash = record.dependencyHash,
                    previewFingerprint = receipt.fingerprint, promptVersion = AiAnalysisRepository.PromptVersion,
                    status = "analyzed", rawResponse = raw, result = parsed,
                    previewFiles = slot.files, previewEvidenceIdentity = slot.identity
                };
                AiAnalysisRepository.PutAndAttempt(catalog, result, "completed", settings.model, "Analysis saved.");
                Completed++;
                LastMessage = record.name + ": analysis saved." + (active.Count > 0 ? " " + active.Count + " still in flight." : "");
            }
            catch (Exception ex)
            {
                Failed++;
                LastMessage = record.name + ": " + ex.GetType().Name + " — " + ex.Message;
                try { AiAnalysisRepository.Attempt(catalog, record.objectKey, "failed", settings.model, LastMessage); }
                catch (Exception saveError) { LastMessage += " | Attempt log save failed: " + saveError.Message; }
            }
            finally
            {
                processed++;
                try { slot.request.Dispose(); } catch (Exception) { }
            }
        }

        static string ResponseExcerpt(UnityWebRequest request)
        {
            if (request == null || request.downloadHandler == null) return "";
            var body = request.downloadHandler.text ?? "";
            return body.Length == 0 ? "" : " | " + body.Substring(0, Math.Min(body.Length, 800));
        }

        static string Identity(PreviewReceipt p) => PreviewRepository.HashString(p.fingerprint + "\n" + string.Join("\n", p.frames.Select(f => f.file + ":" + f.sha256)));

        static List<PreviewFrame> SelectFrames(IList<PreviewFrame> frames, int maxImages)
        {
            var chosen = new List<PreviewFrame>();
            if (frames.Count <= maxImages) chosen.AddRange(frames);
            else
            {
                // Evenly sample the timeline, preserving first and last frames.
                for (int i = 0; i < maxImages; i++)
                {
                    int index = maxImages == 1 ? 0 : Mathf.RoundToInt(i * (frames.Count - 1f) / (maxImages - 1f));
                    if (!chosen.Contains(frames[index])) chosen.Add(frames[index]);
                }
            }
            return chosen;
        }

        static string[] ReadPreviewImages(DiscoveryRecord record, List<PreviewFrame> chosen, out List<string> sentFiles)
        {
            sentFiles = chosen.Select(f => f.file).ToList();
            var result = new List<string>();
            long totalBytes = 0;
            foreach (var frame in chosen)
            {
                var path = PreviewRepository.FramePath(record.objectKey, frame);
                if (PreviewRepository.HashFile(path) != frame.sha256) throw new InvalidDataException("Preview checksum changed before upload: " + frame.file);
                var bytes = File.ReadAllBytes(path);
                totalBytes += bytes.Length;
                if (bytes.Length > 4 * 1024 * 1024 || totalBytes > 12 * 1024 * 1024)
                    throw new InvalidDataException("Selected preview images exceed the safe 12 MB analysis payload limit. Reduce preview size or frame count.");
                result.Add(Convert.ToBase64String(bytes));
            }
            return result.ToArray();
        }

        public void Dispose()
        {
            var slots = active.ToArray();
            active.Clear();
            foreach (var slot in slots)
            {
                try { slot.request.Abort(); } catch (Exception) { }
                try { slot.request.Dispose(); } catch (Exception) { }
            }
        }
    }
}
#endif
