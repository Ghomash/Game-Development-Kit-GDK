#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public enum PreviewBackgroundPreset
    {
        DarkSlate = 0,
        Black = 1,
        NeutralGray = 2,
        LightGray = 3,
        Custom = 4,
        Auto = 5
    }
    public enum PreviewBackgroundKind { Default, Particles, Object3D }
    public static class PreviewBackgroundResolver
    {
        public static readonly Color LegacyDarkSlate = new Color(.13f, .16f, .20f, 1f);
        public static readonly Color Black = new Color(0f, 0f, 0f, 1f);
        public static readonly Color NeutralGray = new Color(.25f, .25f, .25f, 1f);
        public static readonly Color LightGray = new Color(.72f, .72f, .72f, 1f);
        public static Color Normalized(Color color)
        {
            if (float.IsNaN(color.r) || float.IsInfinity(color.r) || float.IsNaN(color.g) || float.IsInfinity(color.g) ||
                float.IsNaN(color.b) || float.IsInfinity(color.b)) return LegacyDarkSlate;
            return new Color(Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b), 1f);
        }
        public static Color Resolve(PreviewSettings settings, PreviewBackgroundKind kind)
        {
            if (settings == null) return LegacyDarkSlate;
            switch (settings.background)
            {
                case PreviewBackgroundPreset.Black: return Black;
                case PreviewBackgroundPreset.NeutralGray: return NeutralGray;
                case PreviewBackgroundPreset.LightGray: return LightGray;
                case PreviewBackgroundPreset.Custom: return Normalized(settings.backgroundColor);
                case PreviewBackgroundPreset.Auto:
                    if (kind == PreviewBackgroundKind.Particles) return Black;
                    if (kind == PreviewBackgroundKind.Object3D) return NeutralGray;
                    return LegacyDarkSlate;
                default: return LegacyDarkSlate;
            }
        }
        public static string Hex(Color color)
        {
            var c = Normalized(color);
            return "#" + ColorUtility.ToHtmlStringRGB(c);
        }
        public static string Describe(PreviewSettings settings, PreviewBackgroundKind kind)
        {
            var color = Resolve(settings, kind);
            if (settings == null || settings.background == PreviewBackgroundPreset.DarkSlate)
                return "Dark Slate (legacy) · " + Hex(color);
            if (settings.background == PreviewBackgroundPreset.Auto)
                return "Auto (" + (kind == PreviewBackgroundKind.Particles ? "VFX/particles" : kind == PreviewBackgroundKind.Object3D ? "3D geometry" : "default") + ") → " + Hex(color);
            if (settings.background == PreviewBackgroundPreset.Custom)
                return "Custom · " + Hex(color);
            return settings.background + " · " + Hex(color);
        }
    }

    [Serializable] public sealed class PreviewSettings
    {
        public int imageSize = 512, uiSize = 1024, particleFrames = 7, animationFrames = 8;
        public float particleMaxSeconds = 8;
        public string rigKey = "";
        public PreviewBackgroundPreset background = PreviewBackgroundPreset.DarkSlate;
        public Color backgroundColor = PreviewBackgroundResolver.LegacyDarkSlate;
        public void Validate()
        {
            if (imageSize < 128 || imageSize > 1024 || uiSize < 256 || uiSize > 2048 ||
                particleFrames < 3 || particleFrames > 12 || animationFrames < 3 || animationFrames > 12 ||
                !(particleMaxSeconds >= 1 && particleMaxSeconds <= 15))
                throw new ArgumentException("Preview settings outside supported bounds.");
            if (background < PreviewBackgroundPreset.DarkSlate || background > PreviewBackgroundPreset.Auto)
                throw new ArgumentException("Unsupported preview background preset.");
            if (float.IsNaN(backgroundColor.r) || float.IsInfinity(backgroundColor.r) ||
                float.IsNaN(backgroundColor.g) || float.IsInfinity(backgroundColor.g) ||
                float.IsNaN(backgroundColor.b) || float.IsInfinity(backgroundColor.b))
                throw new ArgumentException("Preview background color is not finite.");
            backgroundColor = backgroundColor.a <= 0f ? PreviewBackgroundResolver.LegacyDarkSlate :
                PreviewBackgroundResolver.Normalized(backgroundColor);
        }
    }
    [Serializable] public sealed class PreviewFrame
    {
        public string file, label, sha256;
        public int width, height, particleCount;
        public float seconds = -1, visualSignal = -1;
        public bool alpha;
    }
    [Serializable] public sealed class PreviewReceipt
    {
        public int schemaVersion = 1;
        public string objectKey, path, sourceHash, fingerprint, generator, profile, utc, status, evidence, message;
        public string unityVersion, pipeline, rigKey, rigHash, targetKey, background;
        public PreviewSettings settings;
        public List<PreviewFrame> frames = new List<PreviewFrame>();
    }
    [Serializable] public sealed class PreviewAttempt
    {
        public string objectKey, utc, status, message;
    }
    public sealed class PreviewUnsupportedException : Exception
    {
        public PreviewUnsupportedException(string message) : base(message) { }
    }
    public static class PreviewRepository
    {
        public const string Profile = "gdk-studio-r2-v1.1.0";
        public static string Root => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "GDKGenerated", "AssetIntelligence", "Previews");
        public static string HashString(string content)
        {
            using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(content)));
        }
        public static string HashFile(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(stream));
        }
        static string Hex(byte[] hash) => BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        public static string SettingsPath => Path.Combine(Path.GetDirectoryName(DiscoveryStore.FilePath), "preview_settings.json");
        public static PreviewSettings LoadSettings()
        {
            if (!File.Exists(SettingsPath)) return new PreviewSettings();
            var value = JsonUtility.FromJson<PreviewSettings>(File.ReadAllText(SettingsPath));
            if (value == null) throw new InvalidDataException("Invalid preview settings.");
            value.Validate(); return value;
        }
        public static void SaveSettings(PreviewSettings value) { value.Validate(); Write(SettingsPath, value); }
        public static string AssetFolder(string key) => Path.Combine(Root, HashString(key));
        public static string PipelineSignature()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline;
            var path = pipeline == null ? "" : AssetDatabase.GetAssetPath(pipeline);
            return (pipeline == null ? "Built-in" : pipeline.GetType().FullName) + "|" +
                (string.IsNullOrEmpty(path) ? "" : AssetDatabase.GetAssetDependencyHash(path).ToString()) + "|" +
                QualitySettings.GetQualityLevel() + "|" + QualitySettings.activeColorSpace + "|" + SystemInfo.graphicsDeviceType;
        }
        [Serializable] sealed class LegacyPreviewSettingsShape
        {
            // Exact field order and types of the pre-background PreviewSettings JSON so
            // legacy receipts keep the same fingerprint when using the legacy default.
            public int imageSize = 512, uiSize = 1024, particleFrames = 7, animationFrames = 8;
            public float particleMaxSeconds = 8;
            public string rigKey = "";
        }
        public static bool UsesRenderBackground(string generator) =>
            generator == "isolated-scene-render-v3" || generator == "animation-rig-samples";
        public static string SettingsSignature(PreviewSettings settings, string generator)
        {
            if (settings == null) return "";
            var legacy = JsonUtility.ToJson(new LegacyPreviewSettingsShape {
                imageSize = settings.imageSize, uiSize = settings.uiSize,
                particleFrames = settings.particleFrames, animationFrames = settings.animationFrames,
                particleMaxSeconds = settings.particleMaxSeconds, rigKey = settings.rigKey ?? ""
            });
            if (!UsesRenderBackground(generator)) return legacy;
            if (settings.background == PreviewBackgroundPreset.DarkSlate) return legacy;
            if (settings.background == PreviewBackgroundPreset.Custom)
                return legacy + "\nbackground=Custom:" + ColorUtility.ToHtmlStringRGBA(PreviewBackgroundResolver.Normalized(settings.backgroundColor));
            return legacy + "\nbackground=" + settings.background +
                (settings.background == PreviewBackgroundPreset.Auto ? ":v1" : "");
        }
        public static bool SettingsEquivalent(PreviewSettings a, PreviewSettings b, string generator)
        {
            if (a == null || b == null) return a == b;
            return SettingsSignature(a, generator) == SettingsSignature(b, generator);
        }
        // targetKey identifies the exact rendered target inside a shared prefab/model file.
        // It is appended only when non-empty so receipts written before target support stay valid.
        public static string Fingerprint(DiscoveryRecord record, PreviewSettings settings, string generator, string rigKey, string rigHash, string targetKey = null)
            => HashString(Profile + "\n" + Application.unityVersion + "\n" + PipelineSignature() + "\n" +
                record.objectKey + "\n" + record.path + "\n" + record.dependencyHash + "\n" +
                generator + "\n" + SettingsSignature(settings, generator) + "\n" + rigKey + "\n" + rigHash +
                (string.IsNullOrEmpty(targetKey) ? "" : "\n" + targetKey));
        static void Write(string path, object obj)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                File.WriteAllText(temp, JsonUtility.ToJson(obj, true));
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static PreviewReceipt Load(string key)
        {
            var file = Path.Combine(AssetFolder(key), "receipt.json");
            if (!File.Exists(file)) return null;
            var result = JsonUtility.FromJson<PreviewReceipt>(File.ReadAllText(file));
            if (result == null || result.schemaVersion != 1 || result.objectKey != key ||
                result.frames == null || result.frames.Count == 0 || result.frames.Any(f => f == null))
                throw new InvalidDataException("Invalid preview receipt.");
            return result;
        }
        public static PreviewAttempt LoadAttempt(string key)
        {
            var file = Path.Combine(AssetFolder(key), "attempt.json");
            return File.Exists(file) ? JsonUtility.FromJson<PreviewAttempt>(File.ReadAllText(file)) : null;
        }
        public static string FramePath(string key, PreviewFrame frame)
        {
            // Expected relative path: generation-GUID/frame.png. Do not accept traversal.
            var parts = (frame.file ?? "").Split('/');
            if (parts.Length != 2 || !parts[0].StartsWith("generation-", StringComparison.Ordinal) ||
                !Guid.TryParseExact(parts[0].Substring("generation-".Length), "N", out _) ||
                parts[1] != Path.GetFileName(parts[1]) || parts[1].Contains("\\") ||
                !parts[1].EndsWith(".png", StringComparison.OrdinalIgnoreCase) || parts[1].Contains(".."))
                throw new InvalidDataException("Invalid preview frame path.");
            return Path.Combine(AssetFolder(key), parts[0], parts[1]);
        }
        public static bool ValidFrames(PreviewReceipt receipt)
        {
            try {
                return receipt != null && receipt.status == "ready" && receipt.frames.Count > 0 &&
                    receipt.frames.All(f => f.width > 0 && f.height > 0 && File.Exists(FramePath(receipt.objectKey, f)) &&
                        HashFile(FramePath(receipt.objectKey, f)) == f.sha256);
            } catch { return false; }
        }
        public static void Publish(PreviewReceipt receipt) => Write(Path.Combine(AssetFolder(receipt.objectKey), "receipt.json"), receipt);
        public static void Attempt(string key, string status, string message) => Write(Path.Combine(AssetFolder(key), "attempt.json"),
            new PreviewAttempt { objectKey = key, utc = DateTime.UtcNow.ToString("o"), status = status, message = message });
        public static void RemoveOldGenerations(string key, string keep)
        {
            // Only own GUID-named generation folders, not other project files.
            foreach (var dir in Directory.GetDirectories(AssetFolder(key), "generation-*"))
            {
                var name = Path.GetFileName(dir);
                if (name != keep && Guid.TryParseExact(name.Substring("generation-".Length), "N", out _) &&
                    (File.GetAttributes(dir) & FileAttributes.ReparsePoint) == 0)
                    try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }
    public sealed class PreviewContext
    {
        public readonly Object asset;
        public readonly PreviewTarget target;
        public readonly GameObject rig;
        public readonly PreviewSettings settings;
        public readonly PreviewReceipt receipt;
        readonly string dir, generation;
        readonly Action<string,float> progress;
        public PreviewContext(Object asset, PreviewTarget target, GameObject rig, PreviewSettings settings, PreviewReceipt receipt,
            string dir, string generation, Action<string,float> progress)
        { this.asset = asset; this.target = target; this.rig = rig; this.settings = settings; this.receipt = receipt; this.dir = dir; this.generation = generation; this.progress = progress; }
        public void Check(string label, float fraction) => progress(label, Mathf.Clamp01(fraction));
        public void Save(Texture2D tex, string label, bool alpha = false, float seconds = -1, int particleCount = 0, float visualSignal = -1)
        {
            if (tex == null || tex.width < 1 || tex.height < 1) throw new InvalidDataException("No image generated.");
            var name = "frame_" + receipt.frames.Count.ToString("D3") + ".png";
            var target = Path.Combine(dir, name);
            var bytes = tex.EncodeToPNG();
            if (bytes == null || bytes.Length == 0) throw new InvalidDataException("PNG encoding failed.");
            File.WriteAllBytes(target, bytes);
            receipt.frames.Add(new PreviewFrame { file = generation + "/" + name, label = label,
                width = tex.width, height = tex.height, sha256 = PreviewRepository.HashFile(target),
                alpha = alpha, seconds = seconds, particleCount = particleCount, visualSignal = visualSignal });
        }
    }
    public interface IAssetPreviewGenerator
    {
        string Id { get; }
        bool CanGenerate(Object asset);
        void Generate(PreviewContext ctx);
    }
    // Generators that can be advanced incrementally. Each yielded item is one safe main-thread
    // slice; the job can therefore interleave several assets without using worker threads for
    // Unity rendering APIs.
    public interface IIncrementalPreviewGenerator
    {
        IEnumerable<object> Steps(PreviewContext ctx);
    }
}
#endif
