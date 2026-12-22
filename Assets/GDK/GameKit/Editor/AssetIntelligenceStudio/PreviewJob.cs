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
    // Cooperative preview queue.
    //
    // Unity rendering and asset APIs are main-thread-only, so worker threads cannot render
    // previews safely. Instead several assets are kept "in flight" and advanced in short
    // main-thread slices: each frame the scheduler advances one session, then returns to the
    // Editor. Assets therefore complete incrementally and the window stays responsive.
    // Pure CPU work that does not touch Unity objects (for example audio FFT) may run on the
    // thread pool while other assets are being rendered.
    public sealed class PreviewJob : IDisposable
    {
        const int MaxConcurrency = 8;
        readonly DiscoveryState snapshot;
        readonly ScanScope scope;
        readonly PreviewSettings settings;
        readonly DiscoveryRecord[] selected;
        readonly Queue<DiscoveryRecord> pending;
        readonly List<Session> active = new List<Session>();
        readonly bool force;
        readonly int revision;
        readonly int concurrency;
        readonly string pipeline;
        readonly IAssetPreviewGenerator[] generators = PreviewGenerators.All;
        int cursor;
        public int Processed { get; private set; }
        public int Total => selected.Length;
        public int Ready { get; private set; }
        public int Cached { get; private set; }
        public int Failed { get; private set; }
        public int Unsupported { get; private set; }
        public int Active => active.Count;
        public int Pending => pending.Count;
        public bool Cancelled { get; private set; }
        public string LastMessage { get; private set; }
        public struct SessionProgress
        {
            public string name, label;
            public float fraction;
        }
        public void CopyActiveProgress(List<SessionProgress> output)
        {
            output.Clear();
            for (int i = 0; i < active.Count; i++)
            {
                var session = active[i];
                output.Add(new SessionProgress {
                    name = session.record.name,
                    label = string.IsNullOrEmpty(session.label) ? "Preparing" : session.label,
                    fraction = Mathf.Clamp01(session.fraction)
                });
            }
        }
        public PreviewJob(DiscoveryState state, PreviewSettings settings, bool force, int observedRevision, int concurrency = 3)
        {
            this.settings = JsonUtility.FromJson<PreviewSettings>(JsonUtility.ToJson(settings));
            this.settings.Validate();
            snapshot = DiscoveryStore.Copy(state);
            scope = snapshot.scopes[snapshot.activeScope];
            DiscoveryScopePolicy.Validate(scope);
            revision = observedRevision;
            pipeline = PreviewRepository.PipelineSignature();
            this.concurrency = Mathf.Clamp(concurrency, 1, MaxConcurrency);
            CheckFresh();
            if (snapshot.lastScopeSignature != DiscoveryScopePolicy.Signature(scope) || string.IsNullOrEmpty(snapshot.lastScanUtc))
                throw new InvalidOperationException("Scan the current scope before preview generation.");
            var keys = new HashSet<string>(snapshot.selectedKeys);
            selected = snapshot.records.Where(r => keys.Contains(r.objectKey) && r.active &&
                r.availability == "discovered" && DiscoveryScopePolicy.Allows(scope, r.path)).ToArray();
            if (selected.Length == 0 || selected.Length != keys.Count)
                throw new InvalidOperationException("Select only current, discoverable objects within the active scope.");
            pending = new Queue<DiscoveryRecord>(selected);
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
        public void Dispose()
        {
            Cancelled = true;
            CancelActive();
            EditorUtility.ClearProgressBar();
        }
        public bool Step()
        {
            if (Cancelled) { CancelActive(); return true; }
            if (pending.Count == 0 && active.Count == 0) return true;
            try { CheckFresh(); }
            catch { CancelActive(); throw; }

            int attempts = 0;
            while (!Cancelled && active.Count < concurrency && pending.Count > 0 && attempts++ < concurrency)
                Begin(pending.Dequeue());
            if (Cancelled) { CancelActive(); return true; }
            if (active.Count == 0) return pending.Count == 0;

            var session = active[cursor % active.Count];
            cursor = (cursor + 1) % Mathf.Max(1, active.Count);
            try
            {
                if (!session.steps.MoveNext()) Complete(session);
            }
            catch (OperationCanceledException) { Cancelled = true; Abort(session, "cancelled", "Cancelled; previous published preview retained."); }
            catch (PreviewUnsupportedException ex) { Abort(session, "unsupported", ex.Message); }
            catch (Exception ex) { Abort(session, "failed", ex.GetType().Name + ": " + ex.Message); }
            finally { EditorUtility.ClearProgressBar(); }
            if (Cancelled) { CancelActive(); return true; }
            return pending.Count == 0 && active.Count == 0;
        }

        void Begin(DiscoveryRecord record)
        {
            string dir = null;
            bool attached = false;
            try
            {
                Object asset = Resolve(record);
                var generator = generators.FirstOrDefault(g => g.CanGenerate(asset));
                if (generator == null) throw new PreviewUnsupportedException("No supported visual generator for " + record.unityType);
                if (!(asset is AudioClip) && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                    throw new PreviewUnsupportedException("Graphics-enabled Unity Editor required for this generator.");
                var target = PreviewTargetResolver.Resolve(record, asset);
                GameObject rig = null; string rigKey = "", rigHash = "";
                if (asset is AnimationClip) rig = ResolveRig(record, out rigKey, out rigHash);
                var fingerprint = PreviewRepository.Fingerprint(record, settings, generator.Id, rigKey, rigHash, target.key);
                PreviewReceipt old = null;
                try { old = PreviewRepository.Load(record.objectKey); } catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is ArgumentException) { }
                if (!force && old != null && old.fingerprint == fingerprint && PreviewRepository.ValidFrames(old))
                {
                    Cached++;
                    RecordAttempt(record, "cached", "Existing preview verified.");
                    Processed++;
                    return;
                }

                var generation = "generation-" + Guid.NewGuid().ToString("N");
                dir = Path.Combine(PreviewRepository.AssetFolder(record.objectKey), generation);
                Directory.CreateDirectory(dir);
                var receipt = new PreviewReceipt {
                    objectKey = record.objectKey, path = record.path, sourceHash = record.dependencyHash,
                    fingerprint = fingerprint, generator = generator.Id, profile = PreviewRepository.Profile,
                    utc = DateTime.UtcNow.ToString("o"), unityVersion = Application.unityVersion,
                    pipeline = pipeline, rigKey = rigKey, rigHash = rigHash, targetKey = target.key, status = "ready", settings = settings
                };
                var session = new Session {
                    record = record, dir = dir, generation = generation, receipt = receipt, rig = rig, rigKey = rigKey
                };
                var ctx = new PreviewContext(asset, target, rig, settings, receipt, dir, generation, (label, fraction) => {
                    CheckFresh();
                    session.label = label;
                    session.fraction = Mathf.Clamp01(fraction);
                    if (Cancelled) throw new OperationCanceledException();
                    if (Application.isBatchMode) return;
                    float activeFraction = 0;
                    for (int i = 0; i < active.Count; i++)
                        activeFraction += active[i] == session ? session.fraction : active[i].fraction;
                    if (EditorUtility.DisplayCancelableProgressBar("GDK previews", record.name + " · " + label,
                        Mathf.Clamp01((Processed + activeFraction) / Total)))
                        throw new OperationCanceledException();
                });
                session.ctx = ctx;
                ctx.Check("Preparing", 0);
                session.steps = CreateSteps(generator, ctx);
                active.Add(session);
                attached = true;
            }
            catch (OperationCanceledException)
            {
                Cancelled = true;
                FailStart(record, "cancelled", "Cancelled; previous published preview retained.");
            }
            catch (PreviewUnsupportedException ex) { FailStart(record, "unsupported", ex.Message); }
            catch (Exception ex) { FailStart(record, "failed", ex.GetType().Name + ": " + ex.Message); }
            finally
            {
                if (!attached && dir != null && Directory.Exists(dir))
                    try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        static IEnumerator<object> CreateSteps(IAssetPreviewGenerator generator, PreviewContext ctx)
        {
            if (generator is IIncrementalPreviewGenerator incremental) return incremental.Steps(ctx).GetEnumerator();
            return SingleShot(generator, ctx);
        }

        static IEnumerator<object> SingleShot(IAssetPreviewGenerator generator, PreviewContext ctx)
        {
            generator.Generate(ctx);
            yield break;
        }

        void Complete(Session session)
        {
            if (session.finished) return;
            try
            {
                session.ctx.Check("Validating", 1);
                Resolve(session.record);
                if (session.rig != null)
                {
                    var rigRecord = snapshot.records.First(x => x.objectKey == session.rigKey);
                    Resolve(rigRecord);
                }
                if (session.receipt.frames.Count > 0 && session.receipt.frames.All(f => f.visualSignal >= 0 && f.visualSignal < .001f))
                    session.receipt.message += " REVIEW: all sampled rendered frames have very low visual contrast; output may be blank or uniform.";
                if (!PreviewRepository.ValidFrames(session.receipt)) throw new InvalidDataException("Incomplete or corrupt preview output.");
                PreviewRepository.Publish(session.receipt);
                session.published = true;
                Ready++;
                RecordAttempt(session.record, "ready", string.IsNullOrEmpty(session.receipt.message) ? "Preview generated." : session.receipt.message);
                try { PreviewRepository.RemoveOldGenerations(session.record.objectKey, session.generation); }
                catch (Exception error) { LastMessage += " | Cache cleanup: " + error.Message; }
            }
            catch (OperationCanceledException)
            {
                Cancelled = true;
                Abort(session, "cancelled", "Cancelled; previous published preview retained.");
            }
            catch (PreviewUnsupportedException ex)
            {
                Unsupported++;
                RecordAttempt(session.record, "unsupported", ex.Message);
            }
            catch (Exception ex)
            {
                Failed++;
                RecordAttempt(session.record, "failed", ex.GetType().Name + ": " + ex.Message);
            }
            finally { Finish(session); }
        }

        void Abort(Session session, string status, string message)
        {
            if (session.finished) return;
            if (status == "unsupported") Unsupported++;
            else if (status == "failed") Failed++;
            RecordAttempt(session.record, status, message);
            Finish(session);
        }

        void Finish(Session session)
        {
            if (session.finished) return;
            session.finished = true;
            try { session.steps?.Dispose(); } catch (Exception) { }
            active.Remove(session);
            if (!session.published && session.dir != null && Directory.Exists(session.dir))
                try { Directory.Delete(session.dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            Processed++;
        }

        void FailStart(DiscoveryRecord record, string status, string message)
        {
            if (status == "unsupported") Unsupported++;
            else if (status == "failed") Failed++;
            RecordAttempt(record, status, message);
            Processed++;
        }

        void CancelActive()
        {
            foreach (var session in active.ToArray()) Abort(session, "cancelled", "Cancelled; previous published preview retained.");
            active.Clear();
        }

        void RecordAttempt(DiscoveryRecord record, string status, string message)
        {
            LastMessage = record.name + ": " + message;
            try { PreviewRepository.Attempt(record.objectKey, status, message); }
            catch (Exception error) { LastMessage += " | Attempt could not be saved: " + error.Message; }
        }

        sealed class Session
        {
            public DiscoveryRecord record;
            public PreviewContext ctx;
            public IEnumerator<object> steps;
            public string dir, generation, rigKey;
            public PreviewReceipt receipt;
            public GameObject rig;
            public string label = "Preparing";
            public float fraction;
            public bool published, finished;
        }
    }
}
#endif
