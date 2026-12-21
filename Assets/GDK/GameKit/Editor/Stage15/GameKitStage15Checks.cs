#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Stage 15 Edit Mode checks. Reads the existing catalog; does not rescan the project.</summary>
    public static class GameKitStage15Checks
    {
        public const string ReportPath = "Assets/GameKit/AI/Stage15_AssetIntelligenceReport.json";

        [MenuItem("Ghomash/GDK/QA & Validation/Assets/Run Asset Intelligence Checks")]
        public static void RunMenu()
        {
            StageReportData report = RunAll();
            Debug.Log("[GameKit][Stage15] passed=" + report.passed + " failed=" + report.failed);
        }

        internal static StageReportData RunAll()
        {
            using (var harness = new StageCheckHarness("15", "AssetIntelligenceV2"))
            {
                AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                harness.Check("catalog_exists", catalog != null && catalog.entries != null && catalog.entries.Count > 0,
                    "entries=" + (catalog == null || catalog.entries == null ? 0 : catalog.entries.Count));
                if (catalog == null || catalog.entries == null || catalog.entries.Count == 0)
                {
                    harness.Note("Catalog is missing. Run Scan All Assets first.");
                    return harness.WriteReport("Stage15_AssetIntelligenceReport.json", "Stage 15 - Asset Intelligence v2");
                }

                List<AssetMetadata> entries = catalog.entries.Where(e => e != null).ToList();
                int missingKeys = entries.Count(e => string.IsNullOrEmpty(e.objectKey));
                harness.Check("every_entry_has_object_key", missingKeys == 0, "missing=" + missingKeys);

                AssetIntelligenceSnapshot snapshot = AssetIntelligenceV2.Analyze(catalog);
                harness.Check("snapshot_schema_v2", snapshot.schemaVersion == "2.0.0", "schema=" + snapshot.schemaVersion);
                harness.Check("snapshot_total_matches_catalog", snapshot.totalCount == entries.Count, "snapshot=" + snapshot.totalCount + " catalog=" + entries.Count);
                harness.Check("snapshot_has_mixed_types",
                    snapshot.spriteCount > 0 && snapshot.textureCount > 0 && snapshot.prefabCount > 0,
                    "sprite=" + snapshot.spriteCount + " texture=" + snapshot.textureCount + " prefab=" + snapshot.prefabCount + " audio=" + snapshot.audioCount);
                List<DuplicateGroupInfo> recomputed = AssetIntelligenceV2.FindDuplicates(catalog);
                harness.Check("duplicate_groups_consistent", recomputed.Count == snapshot.duplicateGroupCount && recomputed.All(g => g.count >= 2 && g.paths.Count == g.count),
                    "groups=" + snapshot.duplicateGroupCount);

                AssetMetadata sprite = entries.FirstOrDefault(e => e.assetType == GdkAssetType.Sprite && !string.IsNullOrEmpty(e.objectName));
                harness.Check("sprite_entry_available", sprite != null, "sprite=" + (sprite == null ? "none" : sprite.path));
                if (sprite != null)
                {
                    var all = new SmartQueryOptions { limit = entries.Count + 10 };
                    List<SmartSearchHit> hits = AssetIntelligenceV2.Search(catalog, sprite.objectName, all);
                    SmartSearchHit own = hits.FirstOrDefault(h => h.objectKey == sprite.objectKey);
                    harness.Check("smart_search_finds_known_sprite", own != null && own.score > 0f && !string.IsNullOrEmpty(own.reason),
                        "hits=" + hits.Count + " own=" + (own == null ? "missing" : own.score.ToString("0.0")));
                    bool sorted = true;
                    for (int i = 1; i < hits.Count; i++) if (hits[i].score > hits[i - 1].score) { sorted = false; break; }
                    harness.Check("smart_search_sorted_by_score", sorted && hits.Count > 0, "hits=" + hits.Count);

                    var audioOnly = new SmartQueryOptions { typeFilter = "Audio", limit = 5000 };
                    List<SmartSearchHit> audioHits = AssetIntelligenceV2.Search(catalog, "", audioOnly);
                    harness.Check("type_filter_returns_only_audio", audioHits.Count > 0 && audioHits.All(h => h.assetType == "Audio"),
                        "audioHits=" + audioHits.Count + " expectedAudio=" + snapshot.audioCount);
                    harness.Check("type_filter_matches_catalog_count", audioHits.Count == Math.Min(5000, snapshot.audioCount), "hits=" + audioHits.Count + " catalog=" + snapshot.audioCount);
                }

                List<SmartSearchHit> none = AssetIntelligenceV2.Search(catalog, "zzz_no_such_asset_token_9f3a", new SmartQueryOptions { limit = 50 });
                harness.Check("unknown_query_returns_no_hit", none.Count == 0, "hits=" + none.Count);
                List<SmartSearchHit> topFive = AssetIntelligenceV2.Search(catalog, "", new SmartQueryOptions { limit = 5 });
                harness.Check("empty_query_respects_limit", topFive.Count == 5, "hits=" + topFive.Count);
                List<SmartSearchHit> unreferenced = AssetIntelligenceV2.Search(catalog, "", new SmartQueryOptions { unusedOnly = true, limit = entries.Count + 10 });
                int expectedUnused = entries.Count(e => e.unusedCandidate);
                harness.Check("unused_filter_only_unused", unreferenced.Count == expectedUnused && unreferenced.All(h => entries.Any(e => e.objectKey == h.objectKey && e.unusedCandidate)),
                    "hits=" + unreferenced.Count + " expected=" + expectedUnused + " snapshotUnreferenced=" + snapshot.unusedCandidateCount);

                string reportPath = AssetIntelligenceV2.WriteReport(snapshot);
                string written = File.Exists(reportPath) ? File.ReadAllText(reportPath) : string.Empty;
                harness.Check("intelligence_report_written", written.Contains("\"schemaVersion\": \"2.0.0\"") && written.Contains("\"totalCount\""), "path=" + reportPath);
                harness.Check("legacy_scan_report_preserved", File.Exists("Assets/GameKit/AI/AssetScanReport.json"), "AssetScanReport.json exists");

                IReadOnlyList<AssetRoleTemplate> templates = GameKitAssetRoleRecommender.Templates;
                harness.Check("role_templates_available",
                    templates.Count >= 3 && GameKitAssetRoleRecommender.FindRole("shoptrial", "shoptrial.icon") != null && GameKitAssetRoleRecommender.FindRole("pickup", "pickup.sound") != null,
                    "templates=" + templates.Count);
                AssetRoleSuggestionResult suggestion = GameKitAssetRoleRecommender.Suggest("shoptrial", "shoptrial.icon", 5);
                harness.Check("role_suggestion_runs", suggestion != null && (suggestion.status == "ok" || suggestion.status == "no_match") && suggestion.compatibleCount >= 0,
                    "status=" + (suggestion == null ? "null" : suggestion.status) + " compatible=" + (suggestion == null ? 0 : suggestion.compatibleCount));

                harness.Note("total=" + snapshot.totalCount + " sprites=" + snapshot.spriteCount + " textures=" + snapshot.textureCount + " prefabs=" + snapshot.prefabCount
                    + " audio=" + snapshot.audioCount + " duplicates=" + snapshot.duplicateGroupCount + " unusedCandidates=" + snapshot.unusedCandidateCount);
                harness.Note("Analysis is read-only over the existing AssetCatalog. No project rescan and no asset modification were done.");
                return harness.WriteReport("Stage15_AssetIntelligenceReport.json", "Stage 15 - Asset Intelligence v2");
            }
        }
    }
}
#endif
