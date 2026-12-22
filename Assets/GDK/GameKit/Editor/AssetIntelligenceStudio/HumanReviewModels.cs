#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    [Serializable] public sealed class ReviewField
    {
        public string key, value;
        public bool locked;
    }
    [Serializable] public sealed class HumanReviewRecord
    {
        public string objectKey, assetPath, sourceHash, analysisId, previewIdentity, modifiedUtc;
        public int revision;
        public string status = "draft", notes = "";
        public bool manualOnly;
        public List<ReviewField> overrides = new List<ReviewField>();
        public ReviewField Find(string key) => overrides.FirstOrDefault(f => f.key == key);
    }
    [Serializable] public sealed class ReviewHistoryEntry
    {
        public string action;
        public HumanReviewRecord snapshot;
    }
    [Serializable] public sealed class HumanReviewCatalog
    {
        public int schemaVersion = 1;
        public List<HumanReviewRecord> records = new List<HumanReviewRecord>();
        public List<ReviewHistoryEntry> history = new List<ReviewHistoryEntry>();
        public HumanReviewRecord Find(string key) => records.FirstOrDefault(r => r.objectKey == key);
    }
    public sealed class ReviewFieldDefinition
    {
        public readonly string key, label;
        public readonly bool list;
        public readonly Func<AiModelOutput, string> read;
        public ReviewFieldDefinition(string key, string label, bool list, Func<AiModelOutput, string> read)
        { this.key = key; this.label = label; this.list = list; this.read = read; }
    }
    public static class ReviewResolver
    {
        static string Lines(string[] values) => string.Join("\n", values ?? new string[0]);
        public static readonly ReviewFieldDefinition[] Fields = {
            new ReviewFieldDefinition("caption", "Description / context", false, a => a.caption),
            new ReviewFieldDefinition("category", "Semantic category", false, a => a.category),
            new ReviewFieldDefinition("subcategory", "Subcategory", false, a => a.subcategory),
            new ReviewFieldDefinition("tags", "Tags", true, a => Lines(a.tags)),
            new ReviewFieldDefinition("labels", "Labels", true, a => Lines(a.labels)),
            new ReviewFieldDefinition("graphicStyle", "Graphic style", false, a => a.graphicStyle),
            new ReviewFieldDefinition("potentialUsage", "Potential uses", true, a => Lines(a.potentialUsage)),
            new ReviewFieldDefinition("dominantColors", "Dominant colors", true, a => Lines(a.visualAttributes?.dominantColors)),
            new ReviewFieldDefinition("visualComplexity", "Visual complexity", false, a => a.visualAttributes?.visualComplexity),
            new ReviewFieldDefinition("shapeLanguage", "Shape language", false, a => a.visualAttributes?.shapeLanguage),
            new ReviewFieldDefinition("composition", "Composition", false, a => a.visualAttributes?.composition),
            new ReviewFieldDefinition("motionDescription", "Motion", false, a => a.visualAttributes?.motionDescription),
            new ReviewFieldDefinition("uncertainties", "Uncertainties", true, a => Lines(a.uncertainties)),
            new ReviewFieldDefinition("family", "Family / collection (human)", false, a => "")
        };
        public static string Normalize(string key, string value)
        {
            var def = Fields.First(f => f.key == key);
            value = (value ?? "").Trim();
            if (value.Length > 12000) throw new ArgumentException(def.label + " exceeds 12000 characters.");
            if (!def.list) return value;
            var items = value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (items.Length > 150 || items.Any(s => s.Length > 300)) throw new ArgumentException(def.label + ": maximum 150 entries, 300 characters per entry.");
            return string.Join("\n", items);
        }
        public static string Original(ReviewFieldDefinition field, AiAnalysisRecord analysis)
            => analysis?.result == null ? "" : field.read(analysis.result) ?? "";
        public static string Effective(ReviewFieldDefinition field, AiAnalysisRecord analysis, HumanReviewRecord review)
        {
            var over = review?.Find(field.key);
            return over != null ? over.value ?? "" : review != null && review.manualOnly ? "" : Original(field, analysis);
        }
        public static string Provenance(ReviewFieldDefinition field, AiAnalysisRecord analysis, HumanReviewRecord review, bool approved)
            => review?.Find(field.key) != null ? (approved ? "human · approved" : "human · unapproved") :
                string.IsNullOrEmpty(Effective(field, analysis, review)) ? "unset" : approved ? "AI · human approved" : "AI proposal";
        public static string Status(HumanReviewRecord review, DiscoveryRecord asset, AiAnalysisRecord ai, string previewIdentity, bool sourceCurrent, bool aiCurrent)
        {
            if (review == null) return "unreviewed";
            if (review.status != "approved") return review.status;
            if (!sourceCurrent || asset == null || review.assetPath != asset.path || review.sourceHash != asset.dependencyHash ||
                (review.analysisId ?? "") != (ai?.analysisId ?? "") || (review.previewIdentity ?? "") != (previewIdentity ?? "") ||
                (!review.manualOnly && !aiCurrent)) return "needs review";
            return "approved";
        }
        public static void Set(HumanReviewRecord record, string key, string value, bool locked)
        {
            var old = record.Find(key);
            if (old == null) record.overrides.Add(new ReviewField { key = key, value = value, locked = locked });
            else { old.value = value; old.locked = locked; }
        }
        // Bulk operations must respect explicitly locked overrides; direct editing requires unlocking first.
        public static bool BulkSet(HumanReviewRecord record, AiAnalysisRecord ai, string key, string value, bool append)
        {
            if (record.Find(key)?.locked == true) return false;
            var field = Fields.First(f => f.key == key);
            if (append && !field.list) throw new ArgumentException("Append is only for list fields.");
            Set(record, key, Normalize(key, append ? Effective(field, ai, record) + "\n" + value : value), false);
            return true;
        }
    }

    // Unity main-thread evidence validation. The identity includes frame hashes, not just generation settings.
    public sealed class ReviewEvidence
    {
        public bool sourceCurrent, aiCurrent;
        public string previewIdentity = "", message = "";
        public PreviewReceipt receipt;
        public static ReviewEvidence Read(DiscoveryState state, DiscoveryRecord asset, AiAnalysisRecord ai, bool fresh)
        {
            var result = new ReviewEvidence();
            if (asset == null) return result;
            try {
                var scope = state.scopes[state.activeScope];
                result.sourceCurrent = fresh && asset.active && asset.availability == "discovered" &&
                    DiscoveryScopePolicy.Allows(scope, asset.path) &&
                    AssetDatabase.GUIDToAssetPath(asset.guid) == asset.path &&
                    AssetDatabase.GetAssetDependencyHash(asset.path).ToString() == asset.dependencyHash &&
                    DiscoveryScanner.Resolve(asset) != null;
                var p = result.receipt = PreviewRepository.Load(asset.objectKey);
                if (p == null) { result.message = "No saved preview."; return result; }
                if (!PreviewRepository.ValidFrames(p)) { result.message = "Preview missing or checksum invalid."; result.receipt = null; return result; }
                result.previewIdentity = PreviewRepository.HashString(p.fingerprint + "\n" + string.Join("\n", p.frames.Select(f => f.file + ":" + f.sha256)));
                bool previewCurrent = result.sourceCurrent && p.path == asset.path && p.sourceHash == asset.dependencyHash &&
                    p.profile == PreviewRepository.Profile && p.unityVersion == Application.unityVersion && p.pipeline == PreviewRepository.PipelineSignature() &&
                    p.settings != null && p.fingerprint == PreviewRepository.Fingerprint(asset, p.settings, p.generator, p.rigKey, p.rigHash, p.targetKey);
                if (!string.IsNullOrEmpty(p.rigKey)) {
                    var rig = state.records.FirstOrDefault(r => r.objectKey == p.rigKey && r.active && r.availability == "discovered" && DiscoveryScopePolicy.Allows(scope, r.path));
                    previewCurrent &= rig != null && rig.dependencyHash == p.rigHash && AssetDatabase.GUIDToAssetPath(rig.guid) == rig.path &&
                        AssetDatabase.GetAssetDependencyHash(rig.path).ToString() == rig.dependencyHash && DiscoveryScanner.Resolve(rig) != null;
                }
                result.aiCurrent = previewCurrent && ai != null && ai.status == "analyzed" && ai.objectKey == asset.objectKey &&
                    ai.assetPath == asset.path && ai.sourceDependencyHash == asset.dependencyHash && ai.previewFingerprint == p.fingerprint &&
                    ai.previewFiles != null && ai.previewFiles.Count > 0 && ai.previewFiles.All(f => p.frames.Any(x => x.file == f)) &&
                    (string.IsNullOrEmpty(ai.previewEvidenceIdentity) || ai.previewEvidenceIdentity == result.previewIdentity);
                result.message = !previewCurrent ? "Historical preview — regenerate before AI approval." :
                    result.aiCurrent ? (string.IsNullOrEmpty(ai.previewEvidenceIdentity) ? "Current R3 analysis (legacy frame receipt)." : "Current preview and AI evidence.") : "No matching current AI analysis.";
            } catch (Exception ex) { result.aiCurrent = false; result.message = ex.Message; }
            return result;
        }
    }
}
#endif
