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
        readonly DiscoveryState snapshot;
        readonly ScanScope scope;
        readonly OllamaSettings settings;
        readonly int revision;
        readonly DiscoveryRecord[] selected;
        readonly AiAnalysisState catalog;
        UnityWebRequest request;
        UnityWebRequestAsyncOperation operation;
        string currentKey, sentIdentity;
        List<string> sentFiles;
        int cursor;
        bool cancelled;
        public int Processed => cursor;
        public int Total => selected.Length;
        public int Completed { get; private set; }
        public int Failed { get; private set; }
        public bool Cancelled => cancelled;
        public string LastMessage { get; private set; }
        public bool IsWaiting => request != null && operation != null && !operation.isDone;

        public OllamaAnalysisJob(DiscoveryState state, OllamaSettings settings, int observedRevision)
        {
            this.settings = JsonUtility.FromJson<OllamaSettings>(JsonUtility.ToJson(settings));
            this.settings.Validate();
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
            selected = snapshot.records.Where(r => keys.Contains(r.objectKey)).ToArray();
            if (selected.Length != keys.Count) throw new InvalidOperationException("One or more selected asset records are missing.");
            foreach (var record in selected) ValidateInput(record);
        }

        void ValidateInput(DiscoveryRecord record)
        {
            if (!record.active || record.availability != "discovered" || !DiscoveryScopePolicy.Allows(scope, record.path))
                throw new InvalidOperationException("Selected asset is no longer active/in scope: " + record.path);
            var path = AssetDatabase.GUIDToAssetPath(record.guid);
            if (path != record.path || AssetDatabase.GetAssetDependencyHash(path).ToString() != record.dependencyHash)
                throw new InvalidOperationException("Asset changed since discovery. Rescan: " + record.path);
            var receipt = PreviewRepository.Load(record.objectKey);
            if (receipt == null || !PreviewRepository.ValidFrames(receipt))
                throw new InvalidOperationException("A complete, checksum-valid preview is required: " + record.name);
            if (receipt.path != record.path || receipt.sourceHash != record.dependencyHash ||
                receipt.profile != PreviewRepository.Profile || receipt.unityVersion != Application.unityVersion ||
                receipt.pipeline != PreviewRepository.PipelineSignature() || receipt.settings == null ||
                receipt.fingerprint != PreviewRepository.Fingerprint(record, receipt.settings, receipt.generator, receipt.rigKey, receipt.rigHash))
                throw new InvalidOperationException("Preview is historical or stale. Regenerate it first: " + record.name);
            if (!string.IsNullOrEmpty(receipt.rigKey)) {
                var rig = snapshot.records.FirstOrDefault(r => r.objectKey == receipt.rigKey && r.active &&
                    r.availability == "discovered" && DiscoveryScopePolicy.Allows(scope, r.path));
                if (rig == null || rig.dependencyHash != receipt.rigHash || AssetDatabase.GUIDToAssetPath(rig.guid) != rig.path || AssetDatabase.GetAssetDependencyHash(rig.path).ToString() != rig.dependencyHash)
                    throw new InvalidOperationException("Preview rig changed or is outside the active scope: " + record.name);
            }
        }

        public void Cancel()
        {
            cancelled = true;
            if (request != null) request.Abort();
            if (!string.IsNullOrEmpty(currentKey))
                try { AiAnalysisRepository.Attempt(catalog, currentKey, "cancelled", settings.model, "User cancelled the analysis queue; any previously saved analysis is retained."); }
                catch (Exception ex) { LastMessage = "Cancelled; attempt log could not be saved: " + ex.Message; }
        }

        public bool Step()
        {
            if (cancelled) return true;
            if (EditorApplication.isPlayingOrWillChangePlaymode || GdkLocalAssetImportNotice.Revision != revision)
                throw new InvalidOperationException("Project changed during AI analysis. Queue stopped; completed results remain saved.");
            if (request == null) {
                if (cursor >= Total) return true;
                StartCurrent();
                return false;
            }
            if (!operation.isDone) return false;
            FinishCurrent();
            return cursor >= Total || cancelled;
        }

        void StartCurrent()
        {
            var record = selected[cursor];
            currentKey = record.objectKey;
            ValidateInput(record);
            var receipt = PreviewRepository.Load(record.objectKey);
            sentIdentity = Identity(receipt);
            var images = ReadPreviewImages(record, receipt, settings.maxImagesPerAsset, out sentFiles);
            receipt.frames = receipt.frames.Where(f => sentFiles.Contains(f.file)).ToList();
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
                timeout = settings.timeoutSeconds, redirectLimit = 0
            };
            request.SetRequestHeader("Content-Type", "application/json");
            operation = request.SendWebRequest();
            LastMessage = "Sending " + record.name + " to local Ollama…";
        }

        static string Identity(PreviewReceipt p) => PreviewRepository.HashString(p.fingerprint + "\n" + string.Join("\n", p.frames.Select(f => f.file + ":" + f.sha256)));

        static string[] ReadPreviewImages(DiscoveryRecord record, PreviewReceipt receipt, int maxImages, out List<string> sentFiles)
        {
            var frames = receipt.frames;
            var chosen = new List<PreviewFrame>();
            if (frames.Count <= maxImages) chosen.AddRange(frames);
            else {
                // Evenly sample the timeline, preserving first and last frames.
                for (int i = 0; i < maxImages; i++) {
                    int index = maxImages == 1 ? 0 : Mathf.RoundToInt(i * (frames.Count - 1f) / (maxImages - 1f));
                    if (!chosen.Contains(frames[index])) chosen.Add(frames[index]);
                }
            }
            sentFiles = chosen.Select(f => f.file).ToList();
            var result = new List<string>();
            long totalBytes = 0;
            foreach (var frame in chosen) {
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

        void FinishCurrent()
        {
            var record = selected[cursor];
            try {
                if (request.result != UnityWebRequest.Result.Success)
                    throw new IOException("Ollama HTTP error " + request.responseCode + ": " + request.error + ResponseExcerpt());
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
                if (Identity(receipt) != sentIdentity) throw new InvalidDataException("Preview generation changed during analysis.");
                var result = new AiAnalysisRecord {
                    analysisId = Guid.NewGuid().ToString("N"), objectKey = record.objectKey, assetPath = record.path, assetName = record.name,
                    categoryFromUnity = record.category, model = settings.model, endpoint = settings.endpoint,
                    analyzedUtc = DateTime.UtcNow.ToString("o"), sourceDependencyHash = record.dependencyHash,
                    previewFingerprint = receipt.fingerprint, promptVersion = AiAnalysisRepository.PromptVersion,
                    status = "analyzed", rawResponse = raw, result = parsed,
                    previewFiles = sentFiles, previewEvidenceIdentity = sentIdentity
                };
                AiAnalysisRepository.Put(catalog, result);
                Completed++;
                LastMessage = record.name + ": analysis saved.";
                try { AiAnalysisRepository.Attempt(catalog, record.objectKey, "completed", settings.model, "Analysis saved."); }
                catch (Exception logError) { LastMessage += " Attempt log warning: " + logError.Message; }
            }
            catch (Exception ex) {
                Failed++;
                LastMessage = record.name + ": " + ex.GetType().Name + " — " + ex.Message;
                try { AiAnalysisRepository.Attempt(catalog, record.objectKey, "failed", settings.model, LastMessage); }
                catch (Exception saveError) { LastMessage += " | Attempt log save failed: " + saveError.Message; }
            }
            finally {
                request.Dispose(); request = null; operation = null; cursor++;
            }
        }
        string ResponseExcerpt()
        {
            if (request == null || request.downloadHandler == null) return "";
            var body = request.downloadHandler.text ?? "";
            return body.Length == 0 ? "" : " | " + body.Substring(0, Math.Min(body.Length, 800));
        }
        public void Dispose()
        {
            if (request != null) { request.Abort(); request.Dispose(); request = null; operation = null; }
        }
    }
}
#endif
