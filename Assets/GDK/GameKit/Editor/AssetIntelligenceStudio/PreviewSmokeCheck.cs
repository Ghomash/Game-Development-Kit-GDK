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

        [MenuItem("Ghomash/GDK/Assets/Knowledge/Run Preview Smoke Check")]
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
                var moved = root + "/renamed.png";
                Require(AssetDatabase.MoveAsset(path, moved) == "", "Fixture move failed.");
                bool staleRejected = false;
                try { new PreviewJob(state, settings, false, GdkLocalAssetImportNotice.Revision - 1); }
                catch (InvalidOperationException) { staleRejected = true; }
                Require(staleRejected, "Stale editor revision accepted.");
                Debug.Log("GDK Preview smoke check PASS: FFT, aspect, exact Sprite selection, alpha, cache, settings invalidation, cancel, stale revision.");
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
