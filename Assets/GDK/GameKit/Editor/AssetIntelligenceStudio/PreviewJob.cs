#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public sealed class PreviewJob
    {
        readonly DiscoveryState snapshot;
        readonly ScanScope scope;
        readonly PreviewSettings settings;
        readonly DiscoveryRecord[] selected;
        readonly bool force;
        readonly int revision;
        readonly string pipeline;
        readonly IAssetPreviewGenerator[] generators = {
            new SpriteImageGenerator(), new TextureImageGenerator(), new AudioImageGenerator(),
            new AnimationImageGenerator(), new SceneImageGenerator()
        };
        public int Processed { get; private set; }
        public int Total => selected.Length;
        public int Ready { get; private set; }
        public int Cached { get; private set; }
        public int Failed { get; private set; }
        public int Unsupported { get; private set; }
        public bool Cancelled { get; private set; }
        public string LastMessage { get; private set; }
        public PreviewJob(DiscoveryState state, PreviewSettings settings, bool force, int observedRevision)
        {
            this.settings = JsonUtility.FromJson<PreviewSettings>(JsonUtility.ToJson(settings));
            this.settings.Validate();
            snapshot = DiscoveryStore.Copy(state);
            scope = snapshot.scopes[snapshot.activeScope];
            DiscoveryScopePolicy.Validate(scope);
            revision = observedRevision;
            pipeline = PreviewRepository.PipelineSignature();
            CheckFresh();
            if (snapshot.lastScopeSignature != DiscoveryScopePolicy.Signature(scope) || string.IsNullOrEmpty(snapshot.lastScanUtc))
                throw new InvalidOperationException("Scan the current scope before preview generation.");
            var keys = new HashSet<string>(snapshot.selectedKeys);
            selected = snapshot.records.Where(r => keys.Contains(r.objectKey) && r.active &&
                r.availability == "discovered" && DiscoveryScopePolicy.Allows(scope, r.path)).ToArray();
            if (selected.Length == 0 || selected.Length != keys.Count)
                throw new InvalidOperationException("Select only current, discoverable objects within the active scope.");
            this.force = force;
        }
        void CheckFresh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || GdkLocalAssetImportNotice.Revision != revision ||
                pipeline != PreviewRepository.PipelineSignature())
                throw new InvalidOperationException("Editor mode, asset imports or render pipeline changed. Rescan before generating.");
        }
        Object Resolve(DiscoveryRecord record)
        {
            var path = AssetDatabase.GUIDToAssetPath(record.guid);
            if (!record.active || record.availability != "discovered" || path != record.path ||
                !DiscoveryScopePolicy.Allows(scope, path) ||
                AssetDatabase.GetAssetDependencyHash(path).ToString() != record.dependencyHash)
                throw new InvalidOperationException("Asset changed or left the current scope. Rescan: " + record.path);
            var obj = DiscoveryScanner.Resolve(record);
            if (obj == null) throw new InvalidOperationException("Exact GUID/local ID no longer resolves.");
            return obj;
        }
        GameObject ResolveRig(DiscoveryRecord clip, out string rigKey, out string rigHash)
        {
            var record = string.IsNullOrEmpty(settings.rigKey) ?
                snapshot.records.FirstOrDefault(r => r.active && r.path == clip.path && r.category == "3D Model" && !r.subAsset) :
                snapshot.records.FirstOrDefault(r => r.objectKey == settings.rigKey);
            rigKey = ""; rigHash = "";
            if (record == null) throw new PreviewUnsupportedException("Animation needs a discovered model/prefab rig in scope. Choose the rig explicitly.");
            var rig = Resolve(record) as GameObject;
            if (rig == null) throw new PreviewUnsupportedException("Animation target is not a GameObject.");
            rigKey = record.objectKey; rigHash = record.dependencyHash;
            return rig;
        }
        public void Cancel() { Cancelled = true; }
        public bool Step()
        {
            if (Cancelled || Processed >= Total) return true;
            CheckFresh();
            var record = selected[Processed];
            try { Generate(record); }
            catch (OperationCanceledException) { Cancelled = true; RecordAttempt(record, "cancelled", "Cancelled; previous published preview retained."); }
            catch (PreviewUnsupportedException ex) { Unsupported++; RecordAttempt(record, "unsupported", ex.Message); }
            catch (Exception ex) { Failed++; RecordAttempt(record, "failed", ex.GetType().Name + ": " + ex.Message); }
            finally { Processed++; EditorUtility.ClearProgressBar(); }
            return Cancelled || Processed >= Total;
        }
        void RecordAttempt(DiscoveryRecord record, string status, string message)
        {
            LastMessage = record.name + ": " + message;
            try { PreviewRepository.Attempt(record.objectKey, status, message); }
            catch (Exception error) { LastMessage += " | Attempt could not be saved: " + error.Message; }
        }
        void Generate(DiscoveryRecord record)
        {
            Object asset = Resolve(record);
            var generator = generators.FirstOrDefault(g => g.CanGenerate(asset));
            if (generator == null) throw new PreviewUnsupportedException("No supported visual generator for " + record.unityType);
            if (!(asset is AudioClip) && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new PreviewUnsupportedException("Graphics-enabled Unity Editor required for this generator.");
            GameObject rig = null; string rigKey = "", rigHash = "";
            if (asset is AnimationClip) rig = ResolveRig(record, out rigKey, out rigHash);
            var fingerprint = PreviewRepository.Fingerprint(record, settings, generator.Id, rigKey, rigHash);
            PreviewReceipt old = null;
            try { old = PreviewRepository.Load(record.objectKey); } catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is ArgumentException) { }
            if (!force && old != null && old.fingerprint == fingerprint && PreviewRepository.ValidFrames(old))
            { Cached++; RecordAttempt(record, "cached", "Existing preview verified."); return; }
            var generation = "generation-" + Guid.NewGuid().ToString("N");
            var dir = Path.Combine(PreviewRepository.AssetFolder(record.objectKey), generation);
            Directory.CreateDirectory(dir);
            var receipt = new PreviewReceipt {
                objectKey = record.objectKey, path = record.path, sourceHash = record.dependencyHash,
                fingerprint = fingerprint, generator = generator.Id, profile = PreviewRepository.Profile,
                utc = DateTime.UtcNow.ToString("o"), unityVersion = Application.unityVersion,
                pipeline = pipeline, rigKey = rigKey, rigHash = rigHash, status = "ready", settings = settings
            };
            bool published = false;
            try
            {
                var ctx = new PreviewContext(asset, rig, settings, receipt, dir, generation, (label, fraction) => {
                    CheckFresh();
                    if (Cancelled || (!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar("GDK previews",
                        record.name + " · " + label, (Processed + fraction) / Total)))
                        throw new OperationCanceledException();
                });
                ctx.Check("Preparing", 0);
                generator.Generate(ctx);
                if (receipt.frames.Count > 0 && receipt.frames.All(f => f.visualSignal >= 0 && f.visualSignal < .001f))
                    receipt.message += " REVIEW: all sampled rendered frames have very low visual contrast; output may be blank or uniform.";
                ctx.Check("Validating", 1);
                Resolve(record);
                if (rig != null) {
                    var r = snapshot.records.First(x => x.objectKey == rigKey);
                    Resolve(r);
                }
                if (!PreviewRepository.ValidFrames(receipt)) throw new InvalidDataException("Incomplete or corrupt preview output.");
                PreviewRepository.Publish(receipt);
                published = true; Ready++;
                RecordAttempt(record, "ready", string.IsNullOrEmpty(receipt.message) ? "Preview generated." : receipt.message);
                try { PreviewRepository.RemoveOldGenerations(record.objectKey, generation); }
                catch (Exception error) { LastMessage += " | Cache cleanup: " + error.Message; }
            }
            finally
            {
                if (!published && Directory.Exists(dir))
                    try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }
}
#endif
