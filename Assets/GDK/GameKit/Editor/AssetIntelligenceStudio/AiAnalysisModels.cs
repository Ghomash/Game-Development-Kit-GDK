#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    [Serializable] public sealed class OllamaSettings
    {
        public string endpoint = "http://127.0.0.1:11434";
        public string model = "qwen3-vl:4b-instruct";
        public int timeoutSeconds = 180;
        public int maxImagesPerAsset = 4;
        public float temperature = 0.1f;
        public void Validate()
        {
            Uri uri;
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttp || !uri.IsLoopback || !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
                throw new ArgumentException("For safety, Ollama endpoint must be a local HTTP loopback address (localhost / 127.0.0.1 / ::1).");
            if (string.IsNullOrWhiteSpace(model) || model.Length > 160) throw new ArgumentException("Enter a valid Ollama model name.");
            if (timeoutSeconds < 15 || timeoutSeconds > 900) throw new ArgumentException("Timeout must be between 15 and 900 seconds.");
            if (maxImagesPerAsset < 1 || maxImagesPerAsset > 8) throw new ArgumentException("Images per asset must be between 1 and 8.");
            if (temperature < 0 || temperature > 1) throw new ArgumentException("Temperature must be between 0 and 1.");
        }
    }

    [Serializable] public sealed class AiVisualAttributes
    {
        public string[] dominantColors = new string[0];
        public string visualComplexity = "";
        public string shapeLanguage = "";
        public string composition = "";
        public string motionDescription = "";
    }

    [Serializable] public sealed class AiConfidence
    {
        public float category = -1;
        public float style = -1;
        public float subject = -1;
        public float usage = -1;
    }

    // Parsed model output. Human corrections are deliberately not stored here.
    [Serializable] public sealed class AiModelOutput
    {
        public string caption = "";
        public string category = "";
        public string subcategory = "";
        public string[] tags = new string[0];
        public string[] labels = new string[0];
        public string graphicStyle = "";
        public string[] potentialUsage = new string[0];
        public AiVisualAttributes visualAttributes = new AiVisualAttributes();
        public string[] uncertainties = new string[0];
        public AiConfidence confidence = new AiConfidence();
    }

    [Serializable] public sealed class AiAnalysisRecord
    {
        public string analysisId, objectKey, assetPath, assetName, categoryFromUnity;
        public string model, endpoint, analyzedUtc, sourceDependencyHash, previewFingerprint;
        public string promptVersion, status, rawResponse, error, previewEvidenceIdentity;
        // "ollama" (or empty for legacy records) is a local Ollama result; "agent" is a
        // separately recorded visual analysis by the coding agent. Both are model
        // interpretations of the same validated preview evidence, never runtime proof.
        public string analysisSource;
        public AiModelOutput result = new AiModelOutput();
        public List<string> previewFiles = new List<string>();
    }

    [Serializable] public sealed class AiAnalysisAttempt
    {
        public string objectKey, utc, status, model, message;
    }

    [Serializable] public sealed class AiAnalysisState
    {
        public int schemaVersion = 1;
        public List<AiAnalysisRecord> records = new List<AiAnalysisRecord>();
        public List<AiAnalysisAttempt> attempts = new List<AiAnalysisAttempt>();
    }

    [Serializable] public sealed class OllamaChatRequest
    {
        public string model;
        public OllamaMessage[] messages;
        public bool stream;
        public string format;
        public OllamaOptions options;
        public string keep_alive = "5m";
    }
    [Serializable] public sealed class OllamaMessage
    {
        public string role, content;
        public string[] images;
    }
    [Serializable] public sealed class OllamaOptions
    {
        public float temperature;
        public int num_predict = 1200;
    }
    [Serializable] public sealed class OllamaChatResponse
    {
        public string model;
        public OllamaResponseMessage message;
        public bool done;
        public string error;
    }
    [Serializable] public sealed class OllamaResponseMessage
    {
        public string role, content;
    }
    [Serializable] public sealed class OllamaTagEntry { public string name; }
    [Serializable] public sealed class OllamaTagsResponse { public OllamaTagEntry[] models; }

    public static class AiAnalysisRepository
    {
        public const string PromptVersion = "gdk-asset-analysis-v1.1";
        public const string SourceOllama = "ollama";
        public const string SourceAgent = "agent";
        public static string FilePath => Path.Combine(Path.GetDirectoryName(DiscoveryStore.FilePath), "ai_analysis.json");
        public static string SettingsPath => Path.Combine(Path.GetDirectoryName(DiscoveryStore.FilePath), "ollama_settings.json");
        public static OllamaSettings LoadSettings()
        {
            if (!File.Exists(SettingsPath)) return new OllamaSettings();
            var value = JsonUtility.FromJson<OllamaSettings>(File.ReadAllText(SettingsPath));
            if (value == null) throw new InvalidDataException("Invalid Ollama settings file.");
            value.Validate(); return value;
        }
        public static void SaveSettings(OllamaSettings value) { value.Validate(); Write(SettingsPath, value); }
        public static AiAnalysisState Load()
        {
            if (!File.Exists(FilePath)) return new AiAnalysisState();
            var value = JsonUtility.FromJson<AiAnalysisState>(File.ReadAllText(FilePath));
            if (value == null || value.schemaVersion != 1 || value.records == null || value.attempts == null ||
                value.records.Any(r => r == null || string.IsNullOrEmpty(r.objectKey) || string.IsNullOrEmpty(r.analysisId) || r.result == null) ||
                value.records.Select(r => r.analysisId).Distinct().Count() != value.records.Count)
                throw new InvalidDataException("AI analysis catalog is invalid. Existing data was not overwritten.");
            return value;
        }
        public static void Save(AiAnalysisState value) => Write(FilePath, value);
        public static AiAnalysisRecord Find(AiAnalysisState value, string key) => value.records.Where(r => r.objectKey == key).OrderByDescending(r => r.analyzedUtc, StringComparer.Ordinal).FirstOrDefault();
        public static Dictionary<string, AiAnalysisRecord> LatestByKey(AiAnalysisState value)
        {
            var result = new Dictionary<string, AiAnalysisRecord>();
            foreach (var record in value.records)
            {
                if (record == null) continue;
                if (!result.TryGetValue(record.objectKey, out var current) ||
                    string.CompareOrdinal(record.analyzedUtc, current.analyzedUtc) > 0)
                    result[record.objectKey] = record;
            }
            return result;
        }
        static void AppendRecord(AiAnalysisState value, AiAnalysisRecord record)
        {
            if (string.IsNullOrEmpty(record.analysisId)) record.analysisId = Guid.NewGuid().ToString("N");
            value.records.Add(record);
            // Retain a bounded analysis history per asset; newest result is returned by Find.
            var obsolete = value.records.Where(r => r.objectKey == record.objectKey)
                .OrderByDescending(r => r.analyzedUtc, StringComparer.Ordinal).Skip(10).ToArray();
            foreach (var old in obsolete) value.records.Remove(old);
        }
        static void AppendAttempt(AiAnalysisState value, string key, string status, string model, string message)
        {
            value.attempts.Add(new AiAnalysisAttempt { objectKey = key, utc = DateTime.UtcNow.ToString("o"), status = status, model = model, message = message });
            if (value.attempts.Count > 2000) value.attempts.RemoveRange(0, value.attempts.Count - 2000);
        }
        public static void Put(AiAnalysisState value, AiAnalysisRecord record)
        {
            AppendRecord(value, record);
            Save(value);
        }
        public static void PutAndAttempt(AiAnalysisState value, AiAnalysisRecord record, string status, string model, string message)
        {
            AppendRecord(value, record);
            AppendAttempt(value, record.objectKey, status, model, message);
            Save(value);
        }
        public static void Attempt(AiAnalysisState value, string key, string status, string model, string message)
        {
            AppendAttempt(value, key, status, model, message);
            Save(value);
        }
        static void Write(string path, object obj)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                File.WriteAllText(temp, JsonUtility.ToJson(obj, true));
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
#endif
