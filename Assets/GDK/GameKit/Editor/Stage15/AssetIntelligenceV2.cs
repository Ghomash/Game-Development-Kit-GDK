#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Filters for the smart asset search. An empty string means "no filter".</summary>
    [Serializable]
    public sealed class SmartQueryOptions
    {
        public string typeFilter = "";
        public string domain = "";
        public string style = "";
        public bool referencedOnly;
        public bool excludeDuplicates;
        public bool unusedOnly;
        public float minScore;
        public int limit = 20;
    }

    [Serializable]
    public sealed class SmartSearchHit
    {
        public string objectKey;
        public string path;
        public string assetName;
        public string assetType;
        public string domain;
        public string style;
        public float score;
        public string reason;
    }

    [Serializable]
    public sealed class DuplicateGroupInfo
    {
        public string fingerprint;
        public int count;
        public bool sameName;
        public List<string> paths = new List<string>();
    }

    [Serializable]
    public sealed class AssetIntelligenceSnapshot
    {
        public string schemaVersion = "2.0.0";
        public string generatedAtUtc;
        public int totalCount;
        public int spriteCount;
        public int textureCount;
        public int prefabCount;
        public int audioCount;
        public int duplicateGroupCount;
        public int unusedCandidateCount;
        public int referencedCount;
        public int missingKeyCount;
        public int inspectionErrorCount;
        public List<DuplicateGroupInfo> duplicateGroups = new List<DuplicateGroupInfo>();
        public List<string> qualityWarnings = new List<string>();
    }

    /// <summary>
    /// Stage 15 asset intelligence: read-only analysis over the existing AssetCatalog.
    /// It does not scan the project and does not modify the legacy AssetScanReport.json.
    /// </summary>
    public static class AssetIntelligenceV2
    {
        public const string SchemaVersion = "2.0.0";
        public const string ReportPath = "Assets/GameKit/AI/AssetIntelligenceReport.json";

        public static List<SmartSearchHit> Search(AssetCatalog catalog, string query, SmartQueryOptions options)
        {
            var hits = new List<SmartSearchHit>();
            if (catalog == null || catalog.entries == null) return hits;
            options = options ?? new SmartQueryOptions();
            string[] tokens = string.IsNullOrWhiteSpace(query)
                ? new string[0]
                : query.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int limit = Mathf.Max(1, options.limit <= 0 ? 20 : options.limit);
            for (int i = 0; i < catalog.entries.Count; i++)
            {
                AssetMetadata item = catalog.entries[i];
                if (item == null) continue;
                if (!string.IsNullOrEmpty(options.typeFilter) && !string.Equals(item.assetType.ToString(), options.typeFilter, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(options.domain) && !string.Equals(item.domain ?? string.Empty, options.domain, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(options.style) && !string.Equals(item.style ?? string.Empty, options.style, StringComparison.OrdinalIgnoreCase)) continue;
                if (options.referencedOnly && !item.referencedByProject) continue;
                if (options.excludeDuplicates && item.duplicateCandidate) continue;
                if (options.unusedOnly && !item.unusedCandidate) continue;

                string name = (item.objectName ?? string.Empty).ToLowerInvariant();
                string path = (item.path ?? string.Empty).ToLowerInvariant();
                string domain = (item.domain ?? string.Empty).ToLowerInvariant();
                string style = (item.style ?? string.Empty).ToLowerInvariant();
                string typeName = item.assetType.ToString().ToLowerInvariant();
                float score = 0f;
                var reasons = new List<string>();
                for (int tokenIndex = 0; tokenIndex < tokens.Length; tokenIndex++)
                {
                    string token = tokens[tokenIndex];
                    bool matched = false;
                    if (name.Contains(token)) { score += 3f; reasons.Add("name '" + token + "'"); matched = true; }
                    if (HasAny(item.tags, token)) { score += 2.5f; reasons.Add("tag '" + token + "'"); matched = true; }
                    if (ReviewContains(item.review, token)) { score += 2f; reasons.Add("note '" + token + "'"); matched = true; }
                    if (HasAny(item.recommendedUse, token)) { score += 1.5f; reasons.Add("use '" + token + "'"); matched = true; }
                    if (path.Contains(token)) { score += 1.5f; reasons.Add("path '" + token + "'"); matched = true; }
                    if (typeName.Contains(token)) { score += 1f; reasons.Add("type '" + token + "'"); matched = true; }
                    if (domain.Contains(token) || style.Contains(token)) { score += 1f; reasons.Add("domain/style '" + token + "'"); matched = true; }
                    if (!matched) { score = 0f; break; }
                }
                if (tokens.Length > 0 && score <= 0f) continue;
                if (score < options.minScore) continue;
                hits.Add(new SmartSearchHit
                {
                    objectKey = item.objectKey,
                    path = item.path,
                    assetName = item.objectName,
                    assetType = item.assetType.ToString(),
                    domain = item.domain,
                    style = item.style,
                    score = score,
                    reason = reasons.Count == 0 ? "no query text; matched filters" : string.Join("; ", reasons.ToArray())
                });
            }
            hits.Sort(CompareHits);
            if (hits.Count > limit) hits.RemoveRange(limit, hits.Count - limit);
            return hits;
        }

        public static List<DuplicateGroupInfo> FindDuplicates(AssetCatalog catalog)
        {
            var groups = new List<DuplicateGroupInfo>();
            if (catalog == null || catalog.entries == null) return groups;
            var byFingerprint = new Dictionary<string, List<AssetMetadata>>(StringComparer.Ordinal);
            for (int i = 0; i < catalog.entries.Count; i++)
            {
                AssetMetadata item = catalog.entries[i];
                if (item == null || string.IsNullOrEmpty(item.contentFingerprint) || string.IsNullOrEmpty(item.path)) continue;
                if (!byFingerprint.TryGetValue(item.contentFingerprint, out List<AssetMetadata> list))
                {
                    list = new List<AssetMetadata>();
                    byFingerprint.Add(item.contentFingerprint, list);
                }
                list.Add(item);
            }
            foreach (KeyValuePair<string, List<AssetMetadata>> pair in byFingerprint)
            {
                if (pair.Value.Count < 2) continue;
                var group = new DuplicateGroupInfo { fingerprint = pair.Key, count = pair.Value.Count, sameName = true };
                string firstName = pair.Value[0].objectName ?? string.Empty;
                for (int i = 0; i < pair.Value.Count; i++)
                {
                    group.paths.Add(pair.Value[i].path);
                    if (!string.Equals(firstName, pair.Value[i].objectName ?? string.Empty, StringComparison.OrdinalIgnoreCase)) group.sameName = false;
                }
                groups.Add(group);
            }
            groups.Sort(delegate(DuplicateGroupInfo left, DuplicateGroupInfo right)
            {
                int byCount = right.count.CompareTo(left.count);
                return byCount != 0 ? byCount : string.CompareOrdinal(left.fingerprint, right.fingerprint);
            });
            return groups;
        }

        public static AssetIntelligenceSnapshot Analyze(AssetCatalog catalog)
        {
            var snapshot = new AssetIntelligenceSnapshot { generatedAtUtc = DateTime.UtcNow.ToString("O") };
            if (catalog == null || catalog.entries == null)
            {
                snapshot.qualityWarnings.Add("Asset catalog is missing or empty.");
                return snapshot;
            }
            for (int i = 0; i < catalog.entries.Count; i++)
            {
                AssetMetadata item = catalog.entries[i];
                if (item == null) continue;
                snapshot.totalCount++;
                if (item.assetType == GdkAssetType.Sprite) snapshot.spriteCount++;
                else if (item.assetType == GdkAssetType.Texture) snapshot.textureCount++;
                else if (item.assetType == GdkAssetType.Audio) snapshot.audioCount++;
                if (item.assetType == GdkAssetType.Prefab || item.assetType == GdkAssetType.PrefabVariant) snapshot.prefabCount++;
                if (string.IsNullOrEmpty(item.objectKey)) snapshot.missingKeyCount++;
                if (!item.referencedByProject) snapshot.unusedCandidateCount++;
                else snapshot.referencedCount++;
                if (!string.IsNullOrEmpty(item.inspectionError)) snapshot.inspectionErrorCount++;
            }
            snapshot.duplicateGroups = FindDuplicates(catalog);
            snapshot.duplicateGroupCount = snapshot.duplicateGroups.Count;
            if (snapshot.missingKeyCount > 0) snapshot.qualityWarnings.Add(snapshot.missingKeyCount + " asset(s) have no GUID:LocalFileID key.");
            if (snapshot.inspectionErrorCount > 0) snapshot.qualityWarnings.Add(snapshot.inspectionErrorCount + " asset(s) have an inspection error.");
            if (snapshot.duplicateGroupCount > 0) snapshot.qualityWarnings.Add(snapshot.duplicateGroupCount + " byte-identical duplicate group(s) exist. Review before delete.");
            if (snapshot.unusedCandidateCount > 0) snapshot.qualityWarnings.Add(snapshot.unusedCandidateCount + " asset(s) have no detected static reference. This is a heuristic, not a safe delete list.");
            return snapshot;
        }

        public static string WriteReport(AssetIntelligenceSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            EnsureFolder("Assets/GameKit/AI");
            File.WriteAllText(ReportPath, JsonUtility.ToJson(snapshot, true), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(ReportPath);
            return ReportPath;
        }

        private static int CompareHits(SmartSearchHit left, SmartSearchHit right)
        {
            int byScore = right.score.CompareTo(left.score);
            if (byScore != 0) return byScore;
            int byPath = string.CompareOrdinal(left.path ?? string.Empty, right.path ?? string.Empty);
            if (byPath != 0) return byPath;
            return string.CompareOrdinal(left.objectKey ?? string.Empty, right.objectKey ?? string.Empty);
        }

        private static bool HasAny(List<string> values, string token)
        {
            if (values == null) return false;
            for (int i = 0; i < values.Count; i++)
                if (!string.IsNullOrEmpty(values[i]) && values[i].ToLowerInvariant().Contains(token)) return true;
            return false;
        }

        private static bool ReviewContains(AssetReview review, string token)
        {
            if (review == null) return false;
            if (!string.IsNullOrEmpty(review.description) && review.description.ToLowerInvariant().Contains(token)) return true;
            if (HasAny(review.labels, token)) return true;
            if (!string.IsNullOrEmpty(review.suggestedUse) && review.suggestedUse.ToLowerInvariant().Contains(token)) return true;
            return false;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace("\\", "/");
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
#endif
