#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public static class PreviewSmokeCheck
    {
        static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }

        // Deterministic burst fixture: one-shot particles emitted at t=0 with a short lifetime,
        // the same shape as the real VFX prefabs that failed before target-aware previews.
        static void ConfigureBurst(ParticleSystem system, Color color)
        {
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.duration = 1f; main.loop = false; main.startLifetime = .8f; main.startSpeed = .8f;
            main.startSize = .4f; main.maxParticles = 64;
            main.startColor = new ParticleSystem.MinMaxGradient(color);
            var emission = system.emission; emission.enabled = true; emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)24) });
            var shape = system.shape; shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .15f;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Assets/Studio/Run Preview Smoke Check")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Run in Edit Mode.");
            Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "Graphics-enabled Editor required.");
            var dim = PreviewPixels.Fit(1000, 500, 512);
            Require(dim.x == 512 && dim.y == 256, "Aspect ratio failed.");
            var re = Enumerable.Range(0,512).Select(i => Math.Sin(2*Math.PI*16*i/512)).ToArray();
            var im = new double[512]; AudioImageGenerator.Spectrum(re, im);
            Require(Math.Abs(Math.Abs(im[16]) - 256) < .001 && Math.Abs(re[12]) + Math.Abs(im[12]) < .001, "FFT failed.");

            string name = "GDKPreviewSmoke_" + Guid.NewGuid().ToString("N");
            string root = "Assets/" + name;
            Require(!AssetDatabase.IsValidFolder(root), "Fixture collision.");
            var cacheKeys = new System.Collections.Generic.List<string>();
            bool created = false;
            try {
                Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", name)), "Fixture create failed.");
                created = true;
                string path = root + "/sprite.png";
                var pixels = new Texture2D(8,4,TextureFormat.RGBA32,false);
                try {
                    for (int y=0;y<4;y++) for (int x=0;x<8;x++)
                        pixels.SetPixel(x,y,x<4 ? new Color(1,0,0,1) : new Color(0,0,1,0));
                    pixels.Apply(); File.WriteAllBytes(path,pixels.EncodeToPNG());
                } finally { Object.DestroyImmediate(pixels); }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                var importerSettings = new TextureImporterSettings();
                importer.ReadTextureSettings(importerSettings);
                importerSettings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(importerSettings);
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();

                var spriteAsset = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().First();

                // Nested particle prefab fixture (root system + child system).
                string prefabPath = root + "/particle.prefab";
                var particleShader = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                Require(particleShader != null, "No available shader for particle fixture.");
                var particleMaterial = new Material(particleShader);
                AssetDatabase.CreateAsset(particleMaterial, root + "/particle.mat");
                var particleRoot = new GameObject("ParticleRootFixture");
                try {
                    ConfigureBurst(particleRoot.AddComponent<ParticleSystem>(), new Color(.3f, 1f, .4f, 1f));
                    particleRoot.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial;
                    var child = new GameObject("ChildBurst");
                    child.transform.SetParent(particleRoot.transform, false);
                    child.transform.localPosition = new Vector3(.6f, 0, 0);
                    ConfigureBurst(child.AddComponent<ParticleSystem>(), new Color(1f, .4f, .3f, 1f));
                    child.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial;
                    Require(PrefabUtility.SaveAsPrefabAsset(particleRoot, prefabPath) != null, "Particle prefab fixture save failed.");
                } finally { Object.DestroyImmediate(particleRoot); }

                // SpriteAtlas fixture packing the sprite above.
                string atlasPath = root + "/fixture.spriteatlas";
                var atlasAsset = new UnityEngine.U2D.SpriteAtlas();
                AssetDatabase.CreateAsset(atlasAsset, atlasPath);
                UnityEditor.U2D.SpriteAtlasExtensions.Add(atlasAsset, new Object[] { spriteAsset });
                EditorUtility.SetDirty(atlasAsset);
                AssetDatabase.SaveAssets();

                // Short PCM WAV fixture for the background audio analysis path.
                string wavPath = root + "/beep.wav";
                int sampleRate = 8000, sampleCount = 800;
                using (var stream = new MemoryStream())
                using (var writer = new BinaryWriter(stream))
                {
                    int dataBytes = sampleCount * 2;
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + dataBytes);
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
                    writer.Write((short)1); writer.Write((short)1); writer.Write(sampleRate);
                    writer.Write(sampleRate * 2); writer.Write((short)2); writer.Write((short)16);
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(dataBytes);
                    for (int i = 0; i < sampleCount; i++)
                        writer.Write((short)(Math.Sin(2 * Math.PI * 440 * i / sampleRate) * 8000));
                    writer.Flush();
                    File.WriteAllBytes(wavPath, stream.ToArray());
                }
                AssetDatabase.ImportAsset(wavPath, ImportAssetOptions.ForceSynchronousImport);

                var state = new DiscoveryState();
                state.scopes[0].includes.Add(root);
                var scanner = new DiscoveryScanner(state, true);
                while (!scanner.Step()) { }
                state = scanner.Result;
                var sprite = state.records.Single(r => r.active && r.category == "Sprite");
                var texture = state.records.First(r => r.active && r.category == "Texture");
                cacheKeys.Add(sprite.objectKey); cacheKeys.Add(texture.objectKey);
                state.selectedKeys.Add(sprite.objectKey);
                var settings = new PreviewSettings();
                var job = new PreviewJob(state, settings, false, GdkLocalAssetImportNotice.Revision);
                while (!job.Step()) { }
                Require(job.Ready == 1 && job.Failed == 0 && job.Unsupported == 0, "Sprite job failed: " + job.LastMessage);
                Require(PreviewRepository.Load(texture.objectKey) == null, "Unselected texture was previewed.");
                var receipt = PreviewRepository.Load(sprite.objectKey);
                Require(PreviewRepository.ValidFrames(receipt) && receipt.frames.Count == 1, "Invalid sprite receipt.");
                Require(receipt.frames[0].width == 8 && receipt.frames[0].height == 4 && receipt.frames[0].alpha, "Incorrect sprite dimensions or alpha flag.");
                var img = new Texture2D(2,2);
                try {
                    Require(img.LoadImage(File.ReadAllBytes(PreviewRepository.FramePath(sprite.objectKey,receipt.frames[0]))), "PNG load failed.");
                    Require(img.GetPixel(1,1).a > .9f && img.GetPixel(1,1).r > .8f && img.GetPixel(6,1).a < .1f, "Sprite pixel/alpha fidelity failed.");
                } finally { Object.DestroyImmediate(img); }
                var reused = new PreviewJob(state, settings, false, GdkLocalAssetImportNotice.Revision);
                while (!reused.Step()) { }
                Require(reused.Cached == 1 && reused.Ready == 0, "Preview cache not reused.");
                var cancel = new PreviewJob(state, settings, true, GdkLocalAssetImportNotice.Revision);
                cancel.Cancel(); Require(cancel.Step() && cancel.Processed == 0, "Cancel before processing failed.");
                Require(PreviewRepository.Load(sprite.objectKey).fingerprint == receipt.fingerprint, "Cancelled job altered receipt.");
                settings.imageSize = 256;
                var changed = new PreviewJob(state, settings, false, GdkLocalAssetImportNotice.Revision);
                while (!changed.Step()) { }
                Require(changed.Ready == 1 && PreviewRepository.Load(sprite.objectKey).fingerprint != receipt.fingerprint, "Settings did not invalidate cache.");

                var childRecord = state.records.Single(r => r.active && r.path == prefabPath && r.name == "ChildBurst");
                var atlasRecord = state.records.Single(r => r.active && r.path == atlasPath && r.category == "Sprite Atlas");
                var audioRecord = state.records.Single(r => r.active && r.path == wavPath && r.unityType == "UnityEngine.AudioClip");
                cacheKeys.Add(childRecord.objectKey); cacheKeys.Add(atlasRecord.objectKey); cacheKeys.Add(audioRecord.objectKey);
                var extraState = DiscoveryStore.Copy(state);
                extraState.selectedKeys.Clear();
                extraState.selectedKeys.Add(childRecord.objectKey);
                extraState.selectedKeys.Add(atlasRecord.objectKey);
                var extra = new PreviewJob(extraState, settings, true, GdkLocalAssetImportNotice.Revision);
                while (!extra.Step()) { }
                Require(extra.Ready == 2 && extra.Unsupported == 0 && extra.Failed == 0,
                    "Prefab/atlas preview failed (ready=" + extra.Ready + ", unsupported=" + extra.Unsupported +
                    ", failed=" + extra.Failed + "): " + extra.LastMessage);
                var childReceipt = PreviewRepository.Load(childRecord.objectKey);
                Require(childReceipt != null && PreviewRepository.ValidFrames(childReceipt), "Child prefab receipt invalid.");
                Require(childReceipt.targetKey == "ChildBurst", "Child prefab target mismatch: " + childReceipt.targetKey);
                Require(childReceipt.frames.Any(f => f.particleCount > 0), "Particle frames contain no particles.");
                var atlasReceipt = PreviewRepository.Load(atlasRecord.objectKey);
                Require(atlasReceipt != null && PreviewRepository.ValidFrames(atlasReceipt) && atlasReceipt.frames.Count == 1,
                    "Atlas receipt invalid.");
                Require(atlasReceipt.generator == "sprite-atlas-contact-sheet", "Atlas generator mismatch.");

                var parallelState = DiscoveryStore.Copy(state);
                parallelState.selectedKeys.Clear();
                parallelState.selectedKeys.Add(sprite.objectKey);
                parallelState.selectedKeys.Add(texture.objectKey);
                parallelState.selectedKeys.Add(childRecord.objectKey);
                parallelState.selectedKeys.Add(atlasRecord.objectKey);
                parallelState.selectedKeys.Add(audioRecord.objectKey);
                var parallel = new PreviewJob(parallelState, settings, true, GdkLocalAssetImportNotice.Revision, 3);
                Require(!parallel.Step() && parallel.Active > 1, "Cooperative concurrency did not keep several assets active.");
                var liveProgress = new System.Collections.Generic.List<PreviewJob.SessionProgress>();
                parallel.CopyActiveProgress(liveProgress);
                Require(liveProgress.Count == parallel.Active &&
                    liveProgress.All(p => !string.IsNullOrEmpty(p.name) && !string.IsNullOrEmpty(p.label)),
                    "Active per-asset progress was not reported.");
                bool interleaved = false;
                while (!parallel.Step()) {
                    if (parallel.Processed > 0 && parallel.Processed < parallel.Total &&
                        parallel.Active > 0 && parallel.Pending > 0)
                        interleaved = true;
                }
                Require(interleaved, "Cooperative queue did not publish/complete work before other assets finished.");
                Require(parallel.Ready == 5 && parallel.Unsupported == 0 && parallel.Failed == 0,
                    "Cooperative batch failed (ready=" + parallel.Ready + ", unsupported=" + parallel.Unsupported +
                    ", failed=" + parallel.Failed + "): " + parallel.LastMessage);
                var audioReceipt = PreviewRepository.Load(audioRecord.objectKey);
                Require(audioReceipt != null && PreviewRepository.ValidFrames(audioReceipt) && audioReceipt.frames.Count == 2,
                    "Audio preview invalid: " + (audioReceipt == null ? "no receipt" : audioReceipt.frames.Count + " frames"));

                // Background selection: Auto resolves per rendered kind, legacy fingerprints stay
                // stable, sprite/texture/audio signatures ignore background, and scene previews
                // are regenerated with the resolved camera clear color recorded in the receipt.
                var autoSettings = JsonUtility.FromJson<PreviewSettings>(JsonUtility.ToJson(settings));
                autoSettings.background = PreviewBackgroundPreset.Auto;
                Require(PreviewBackgroundResolver.Resolve(autoSettings, PreviewBackgroundKind.Particles) == PreviewBackgroundResolver.Black,
                    "Auto particle background mismatch.");
                Require(PreviewBackgroundResolver.Resolve(autoSettings, PreviewBackgroundKind.Object3D) == PreviewBackgroundResolver.NeutralGray,
                    "Auto 3D background mismatch.");
                Require(PreviewBackgroundResolver.Resolve(autoSettings, PreviewBackgroundKind.Default) == PreviewBackgroundResolver.LegacyDarkSlate,
                    "Auto default background mismatch.");
                Require(!PreviewRepository.SettingsEquivalent(settings, autoSettings, "isolated-scene-render-v3"),
                    "Scene background change did not change scene settings signature.");
                Require(PreviewRepository.SettingsEquivalent(settings, autoSettings, "sprite-uv-alpha"),
                    "Background change should not invalidate sprite previews.");
                Require(!PreviewRepository.SettingsEquivalent(
                    new PreviewSettings { background = PreviewBackgroundPreset.Custom, backgroundColor = Color.red },
                    new PreviewSettings { background = PreviewBackgroundPreset.Custom, backgroundColor = Color.blue },
                    "isolated-scene-render-v3"), "Custom background color change did not change scene signature.");
                var autoState = DiscoveryStore.Copy(state);
                autoState.selectedKeys.Clear();
                autoState.selectedKeys.Add(sprite.objectKey);
                autoState.selectedKeys.Add(childRecord.objectKey);
                var autoJob = new PreviewJob(autoState, autoSettings, false, GdkLocalAssetImportNotice.Revision);
                while (!autoJob.Step()) { }
                Require(autoJob.Cached == 1 && autoJob.Ready == 1 && autoJob.Failed == 0 && autoJob.Unsupported == 0,
                    "Auto background job failed (cached=" + autoJob.Cached + ", ready=" + autoJob.Ready +
                    ", failed=" + autoJob.Failed + ", unsupported=" + autoJob.Unsupported + "): " + autoJob.LastMessage);
                var autoChild = PreviewRepository.Load(childRecord.objectKey);
                Require(autoChild != null && PreviewRepository.ValidFrames(autoChild) && autoChild.fingerprint != childReceipt.fingerprint,
                    "Scene background change did not regenerate particle preview.");
                Require(!string.IsNullOrEmpty(autoChild.background) &&
                    autoChild.background.IndexOf("Auto (VFX/particles)", StringComparison.Ordinal) >= 0 &&
                    autoChild.background.IndexOf("#000000", StringComparison.Ordinal) >= 0,
                    "Particle background was not recorded: " + autoChild.background);
                var bgTex = new Texture2D(2, 2);
                try
                {
                    Require(bgTex.LoadImage(File.ReadAllBytes(PreviewRepository.FramePath(childRecord.objectKey, autoChild.frames[0]))),
                        "Background PNG load failed.");
                    var corner = bgTex.GetPixel(0, 0);
                    Require(corner.r < .004f && corner.g < .004f && corner.b < .004f,
                        "Auto VFX preview corner was not black: " + corner);
                }
                finally { Object.DestroyImmediate(bgTex); }

                // Cancel while several sessions are still active: partial output must be discarded
                // while every previously published receipt remains intact.
                var cancelActive = new PreviewJob(parallelState, settings, true, GdkLocalAssetImportNotice.Revision, 3);
                cancelActive.Step();
                Require(cancelActive.Active > 0, "No active sessions to cancel.");
                cancelActive.Cancel();
                Require(cancelActive.Step() && cancelActive.Cancelled && cancelActive.Active == 0,
                    "Active cooperative cancellation did not stop and drain the queue.");
                Require(cancelActive.Processed > 0 && cancelActive.Processed < cancelActive.Total,
                    "Active cancellation did not leave unstarted/remaining assets (processed=" + cancelActive.Processed + ").");
                foreach (var key in parallelState.selectedKeys) {
                    var kept = PreviewRepository.Load(key);
                    Require(PreviewRepository.ValidFrames(kept), "Cancellation removed or damaged a published preview.");
                    var generation = kept.frames[0].file.Split('/')[0];
                    var generationDirs = Directory.GetDirectories(PreviewRepository.AssetFolder(key), "generation-*");
                    Require(generationDirs.Length == 1 && Path.GetFileName(generationDirs[0]) == generation,
                        "Cancellation left partial generation output for " + kept.path);
                }

                var moved = root + "/renamed.png";
                Require(AssetDatabase.MoveAsset(path, moved) == "", "Fixture move failed.");
                bool staleRejected = false;
                try { new PreviewJob(state, settings, false, GdkLocalAssetImportNotice.Revision - 1); }
                catch (InvalidOperationException) { staleRejected = true; }
                Require(staleRejected, "Stale editor revision accepted.");
                Debug.Log("GDK Preview smoke check PASS: FFT, aspect, exact Sprite selection, alpha, cache, settings invalidation, cancel, stale revision, nested particle prefab target, particle sampling, SpriteAtlas contact sheet, cooperative concurrency, per-asset progress, active cancellation, background audio analysis, preview background presets/auto and legacy signature compatibility.");
            } finally {
                foreach (var key in cacheKeys) {
                    var dir = PreviewRepository.AssetFolder(key);
                    if (Directory.Exists(dir)) Directory.Delete(dir,true);
                }
                if (created) AssetDatabase.DeleteAsset(root);
                EditorUtility.ClearProgressBar();
            }
        }
    }
}
#endif
