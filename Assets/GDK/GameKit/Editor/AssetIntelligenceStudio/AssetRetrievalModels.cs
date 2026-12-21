#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    [Serializable] public sealed class RetrievalField
    {
        public string key, value, provenance;
        public bool locked;
    }
    [Serializable] public sealed class RetrievalAsset
    {
        public string objectKey, guid, localId, path, name, unityType, unityCategory, sourceHash;
        public string status, analysisId, previewIdentity, groupId, groupName, groupBasis;
        public int reviewRevision, width, height;
        public bool aiCurrent, legacyAiReceipt, subAsset;
        public float audioSeconds, animationSeconds;
        public List<string> roles = new List<string>(), components = new List<string>();
        public List<RetrievalField> fields = new List<RetrievalField>();
        public string Value(string key) => fields.FirstOrDefault(x => x.key == key)?.value ?? "";
    }
    [Serializable] public sealed class AssetFamily
    {
        public string id, name, basis;
        public int approvedCount;
        public List<string> members = new List<string>();
    }
    [Serializable] public sealed class RetrievalCatalog
    {
        public int schemaVersion = 1;
        public string createdUtc, scanUtc, scopeName, scopeSignature, inputSignature, contentSignature;
        public int rejected, invalidSource, staleAi;
        public List<string> includes = new List<string>(), excludes = new List<string>();
        public List<RetrievalAsset> assets = new List<RetrievalAsset>();
        public List<AssetFamily> groups = new List<AssetFamily>();
    }
    public static class RetrievalRepository
    {
        public static string FilePath => Path.Combine(Path.GetDirectoryName(DiscoveryStore.FilePath), "agent_catalog.json");
        public static string EmbeddingPath => Path.Combine(Path.GetDirectoryName(DiscoveryStore.FilePath), "retrieval_embeddings.json");
        public static string InputSignature()
        {
            return PreviewRepository.HashString(string.Join("\n", new[] { DiscoveryStore.FilePath, AiAnalysisRepository.FilePath, HumanReviewRepository.FilePath }
                .Select(p => File.Exists(p) ? PreviewRepository.HashFile(p) : "missing")));
        }
        public static string ContentSignature(RetrievalCatalog catalog)
            => PreviewRepository.HashString(JsonUtility.ToJson(new RetrievalCatalog { assets = catalog.assets, groups = catalog.groups, scopeSignature = catalog.scopeSignature }));
        public static void Write(string path, object value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                File.WriteAllText(temp, JsonUtility.ToJson(value, true));
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak"); else File.Move(temp, path);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static RetrievalCatalog Load()
        {
            if (!File.Exists(FilePath)) return null;
            var catalog = JsonUtility.FromJson<RetrievalCatalog>(File.ReadAllText(FilePath));
            if (catalog == null || catalog.schemaVersion != 1 || catalog.assets == null || catalog.groups == null ||
                catalog.assets.Any(a => a == null || string.IsNullOrEmpty(a.objectKey) || a.fields == null || a.roles == null || a.components == null ||
                    a.fields.Any(f => f == null || string.IsNullOrEmpty(f.key))) ||
                catalog.assets.Select(a => a.objectKey).Distinct().Count() != catalog.assets.Count ||
                catalog.groups.Any(g => g == null || g.members == null) ||
                catalog.contentSignature != ContentSignature(catalog))
                throw new InvalidDataException("Agent catalog invalid; rebuild from the current scan.");
            return catalog;
        }
    }
    public static class RetrievalProjection
    {
        // Stale AI results never become effective agent fields. Explicit human values survive; their review status may become stale.
        public static RetrievalAsset Project(DiscoveryRecord asset, AiAnalysisRecord analysis, HumanReviewRecord review, ReviewEvidence evidence)
        {
            if (!evidence.sourceCurrent || review?.status == "rejected") return null;
            var ai = evidence.aiCurrent ? analysis : null;
            var status = ReviewResolver.Status(review, asset, analysis, evidence.previewIdentity, evidence.sourceCurrent, evidence.aiCurrent);
            var result = new RetrievalAsset {
                objectKey = asset.objectKey, guid = asset.guid, localId = asset.localId, path = asset.path, name = asset.name,
                unityType = asset.unityType, unityCategory = asset.category, sourceHash = asset.dependencyHash, subAsset = asset.subAsset,
                width = asset.width, height = asset.height, audioSeconds = asset.audioSeconds, animationSeconds = asset.animationSeconds,
                status = status, aiCurrent = evidence.aiCurrent, analysisId = ai?.analysisId ?? "",
                legacyAiReceipt = ai != null && string.IsNullOrEmpty(ai.previewEvidenceIdentity),
                previewIdentity = evidence.previewIdentity, reviewRevision = review?.revision ?? 0,
                roles = new List<string>(asset.roles), components = new List<string>(asset.components)
            };
            foreach (var def in ReviewResolver.Fields) {
                var over = review?.Find(def.key);
                string value = ReviewResolver.Effective(def, ai, review);
                if (over == null && string.IsNullOrEmpty(value)) continue;
                result.fields.Add(new RetrievalField { key = def.key, value = value, locked = over?.locked == true,
                    provenance = ReviewResolver.Provenance(def, ai, review, status == "approved") });
            }
            return result;
        }
        static string Normal(string text) => string.Join(" ", (text ?? "").Trim().ToLowerInvariant().Split(new[] {' ', '\r', '\n', '\t'}, StringSplitOptions.RemoveEmptyEntries));
        public static void Group(RetrievalCatalog catalog)
        {
            foreach (var a in catalog.assets) {
                string family = a.Value("family").Trim();
                string style = a.Value("graphicStyle").Trim(), cat = a.Value("category").Trim(), sub = a.Value("subcategory").Trim();
                string prefix = string.IsNullOrWhiteSpace(a.unityCategory) ? "Other" : a.unityCategory;
                string key;
                if (family.Length > 0) { a.groupName = family; a.groupBasis = "human family"; key = Normal(family); }
                else if (style.Length > 0 && cat.Length > 0) {
                    a.groupName = style + " / " + cat + (sub.Length > 0 ? " / " + sub : "");
                    a.groupBasis = "metadata suggestion"; key = Normal(prefix) + "|" + Normal(style) + "|" + Normal(cat) + "|" + Normal(sub);
                } else {
                    string folder = (Path.GetDirectoryName(a.path) ?? "").Replace('\\', '/');
                    a.groupName = prefix + " / " + folder;
                    a.groupBasis = "folder fallback"; key = Normal(prefix) + "|" + folder;
                }
                a.groupId = PreviewRepository.HashString(a.groupBasis + "\n" + key);
            }
            catalog.groups = catalog.assets.GroupBy(a => a.groupId).Select(g => new AssetFamily {
                id = g.Key, name = g.First().groupName, basis = g.First().groupBasis,
                approvedCount = g.Count(a => a.status == "approved"),
                members = g.Select(a => a.objectKey).OrderBy(k => k, StringComparer.Ordinal).ToList()
            }).OrderBy(g => g.name, StringComparer.OrdinalIgnoreCase).ThenBy(g => g.id, StringComparer.Ordinal).ToList();
        }
    }

    // One asset per step; called only on Unity's main thread. The published file is never mutated before completion.
    public sealed class RetrievalBuildJob
    {
        readonly DiscoveryState source;
        readonly DiscoveryRecord[] records;
        readonly Dictionary<string, AiAnalysisRecord> analyses;
        readonly Dictionary<string, HumanReviewRecord> reviews;
        public readonly RetrievalCatalog Result;
        public int Processed { get; private set; }
        public int Total => records.Length;
        public RetrievalBuildJob(DiscoveryState state)
        {
            source = state;
            string signature = RetrievalRepository.InputSignature();
            analyses = AiAnalysisRepository.Load().records.GroupBy(a => a.objectKey).ToDictionary(g => g.Key, g =>
                g.OrderByDescending(a => a.analyzedUtc, StringComparer.Ordinal).First());
            reviews = new HumanReviewRepository().Load().records.ToDictionary(r => r.objectKey);
            if (signature != RetrievalRepository.InputSignature()) throw new InvalidOperationException("Input catalogs changed while loading.");
            var scope = state.scopes[state.activeScope];
            records = state.records.Where(a => a.active && a.availability == "discovered" && DiscoveryScopePolicy.Allows(scope, a.path))
                .OrderBy(a => a.objectKey, StringComparer.Ordinal).ToArray();
            Result = new RetrievalCatalog { createdUtc = DateTime.UtcNow.ToString("o"), scanUtc = state.lastScanUtc,
                scopeName = scope.name, scopeSignature = DiscoveryScopePolicy.Signature(scope), inputSignature = signature,
                includes = new List<string>(scope.includes), excludes = new List<string>(scope.excludes) };
        }
        public bool Step()
        {
            if (Processed < Total) {
                var asset = records[Processed++];
                analyses.TryGetValue(asset.objectKey, out var ai);
                reviews.TryGetValue(asset.objectKey, out var review);
                if (review?.status == "rejected") { Result.rejected++; return false; }
                var evidence = ReviewEvidence.Read(source, asset, ai, true);
                if (!evidence.sourceCurrent) { Result.invalidSource++; return false; }
                if (ai != null && !evidence.aiCurrent) Result.staleAi++;
                Result.assets.Add(RetrievalProjection.Project(asset, ai, review, evidence));
                return false;
            }
            if (Result.inputSignature != RetrievalRepository.InputSignature()) throw new InvalidOperationException("Inputs changed during build; rebuild required.");
            RetrievalProjection.Group(Result);
            Result.contentSignature = RetrievalRepository.ContentSignature(Result);
            return true;
        }
    }
}
#endif
