#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public sealed partial class DiscoveryWindow
    {
        RetrievalCatalog retrievalCatalog;
        RetrievalBuildJob retrievalBuild;
        RetrievalEmbeddingJob retrievalEmbeddingJob;
        RetrievalEmbedCall retrievalQueryCall;
        RetrievalEmbeddingCache retrievalCache;
        List<RetrievalHit> retrievalHits = new List<RetrievalHit>();
        RetrievalFilter retrievalFilter = new RetrievalFilter();
        bool retrievalVerified, retrievalPublish;
        string retrievalMessage = "", retrievalQuery = "", retrievalFocus = "", retrievalEndpoint = "http://127.0.0.1:11434", retrievalModel = "embeddinggemma";
        string retrievalPendingQuery;
        int retrievalPage, retrievalGroupPage;
        string retrievalGroupSearch = "";
        Vector2 retrievalGroupScroll, retrievalResultsScroll, retrievalDetailScroll;
        bool RetrievalBusy => retrievalBuild != null || retrievalEmbeddingJob != null || retrievalQueryCall != null;
        void EnterRetrieval()
        {
            retrievalVerified = false;
            retrievalFocus = "";
            try {
                retrievalCatalog = RetrievalRepository.Load();
                retrievalCache = RetrievalEmbeddingCache.Load();
                var settings = AiAnalysisRepository.LoadSettings();
                retrievalEndpoint = settings.endpoint;
                if (retrievalCache != null && retrievalCache.endpoint == retrievalEndpoint) retrievalModel = retrievalCache.model;
                retrievalMessage = retrievalCatalog == null ? "Build a catalog from a fresh scan." : "Saved snapshot loaded for reference. Build again to verify current assets and evidence.";
                RunLexical();
            } catch (Exception ex) { retrievalMessage = ex.Message; retrievalCatalog = null; retrievalHits.Clear(); }
        }
        void CloseRetrieval()
        {
            retrievalBuild = null; retrievalEmbeddingJob?.Dispose(); retrievalEmbeddingJob = null;
            retrievalQueryCall?.Dispose(); retrievalQueryCall = null;
        }
        void StartRetrieval(bool publish)
        {
            if (!Fresh || RetrievalBusy || !TrySave()) return;
            try {
                retrievalVerified = false;
                retrievalBuild = new RetrievalBuildJob(state);
                retrievalPublish = publish;
                retrievalMessage = "Validating active assets and evidence…";
            } catch (Exception ex) { retrievalMessage = ex.Message; }
        }
        bool VerifyRetrieval()
        {
            if (!retrievalVerified || !Fresh || retrievalCatalog == null || retrievalCatalog.scopeSignature != DiscoveryScopePolicy.Signature(Scope)) return false;
            try {
                if (retrievalCatalog.inputSignature == RetrievalRepository.InputSignature()) return true;
            } catch (Exception ex) { retrievalMessage = ex.Message; }
            retrievalVerified = false;
            retrievalMessage = "Input catalogs changed. Rebuild before operational use.";
            return false;
        }
        void TickRetrieval()
        {
            if (!RetrievalBusy) return;
            try {
                if (!Fresh) throw new InvalidOperationException("Scan became stale. Rebuild required.");
                if (retrievalBuild != null) {
                    double deadline = EditorApplication.timeSinceStartup + .012;
                    do {
                        if (retrievalBuild.Step()) {
                            var completed = retrievalBuild.Result;
                            if (!Fresh) throw new InvalidOperationException("Scope changed during build.");
                            if (retrievalPublish) RetrievalRepository.Write(RetrievalRepository.FilePath, completed);
                            retrievalCatalog = completed; retrievalBuild = null; retrievalVerified = true;
                            retrievalFilter.groupId = ""; retrievalFocus = "";
                            try { retrievalCache = RetrievalEmbeddingCache.Load(); } catch { retrievalCache = null; }
                            RunLexical();
                            retrievalMessage = "Catalog built: " + retrievalCatalog.assets.Count + " assets, " + retrievalCatalog.groups.Count +
                                " groups, " + retrievalCatalog.rejected + " rejected, " + retrievalCatalog.invalidSource + " invalid sources omitted, " +
                                retrievalCatalog.staleAi + " stale AI proposals excluded." + (retrievalPublish ? " Agent catalog published." : "");
                            break;
                        }
                    } while (EditorApplication.timeSinceStartup < deadline);
                } else if (retrievalEmbeddingJob != null) {
                    if (retrievalEmbeddingJob.Step()) {
                        if (!VerifyRetrieval()) throw new InvalidOperationException("Catalog changed during embedding.");
                        var result = retrievalEmbeddingJob.Result;
                        if (!result.Matches(retrievalCatalog, retrievalEndpoint, retrievalModel)) throw new InvalidDataException("Embedding cache does not match the catalog.");
                        RetrievalRepository.Write(RetrievalRepository.EmbeddingPath, result);
                        retrievalCache = result; retrievalEmbeddingJob.Dispose(); retrievalEmbeddingJob = null;
                        retrievalMessage = "Semantic index ready: " + result.entries.Count + " vectors, " + result.dimensions + " dimensions.";
                    }
                } else if (retrievalQueryCall != null && retrievalQueryCall.Done) {
                    var response = retrievalQueryCall.Read();
                    if (!VerifyRetrieval() || !CacheMatches() || response.model != retrievalCache.resolvedModel ||
                        response.data[0].embedding.Length != retrievalCache.dimensions)
                        throw new InvalidDataException("Query model or catalog changed; rebuild embeddings.");
                    retrievalHits = AssetRetrievalSearch.Find(retrievalCatalog, retrievalPendingQuery, retrievalFilter, 1000,
                        retrievalCache.Map(), response.data[0].embedding);
                    retrievalPage = 0;
                    retrievalMessage = "Hybrid search: " + retrievalHits.Count + " ranked matches.";
                    retrievalQueryCall.Dispose(); retrievalQueryCall = null;
                }
            } catch (Exception ex) {
                CloseRetrieval(); retrievalMessage = "Retrieval stopped: " + ex.Message;
            }
            Repaint();
        }
        void RunLexical()
        {
            retrievalPage = 0;
            retrievalHits = retrievalCatalog == null ? new List<RetrievalHit>() : AssetRetrievalSearch.Find(retrievalCatalog, retrievalQuery, retrievalFilter, 1000);
        }
        bool CacheMatches() => retrievalCache != null && retrievalCache.Matches(retrievalCatalog, retrievalEndpoint, retrievalModel);
        void StartEmbeddings()
        {
            try {
                if (!VerifyRetrieval()) throw new InvalidOperationException("Build current catalog first.");
                if (!EditorUtility.DisplayDialog("Build local semantic index?", "Send text metadata (including names and paths, but no original assets, images, or personal notes) for all assets in the active verified scope to the local Ollama endpoint. Continue?", "Build", "Cancel")) return;
                retrievalEmbeddingJob = new RetrievalEmbeddingJob(retrievalCatalog, retrievalEndpoint, retrievalModel);
                retrievalMessage = "Indexing metadata in local Ollama…";
            } catch (Exception ex) { retrievalMessage = ex.Message; }
        }
        void StartSemanticQuery()
        {
            try {
                if (!VerifyRetrieval() || !CacheMatches()) throw new InvalidOperationException("Build matching semantic index first.");
                retrievalPendingQuery = retrievalQuery;
                retrievalQueryCall = new RetrievalEmbedCall(retrievalEndpoint, retrievalModel, new[] { retrievalQuery });
                retrievalMessage = "Embedding query in local Ollama…";
            } catch (Exception ex) { retrievalMessage = ex.Message; }
        }
        void RetrievalProgressGUI()
        {
            if (!RetrievalBusy) return;
            int done = retrievalBuild?.Processed ?? retrievalEmbeddingJob?.Processed ?? 0;
            int total = retrievalBuild?.Total ?? retrievalEmbeddingJob?.Total ?? 1;
            var rect = GUILayoutUtility.GetRect(0, 20, GUILayout.ExpandWidth(true));
            EditorGUI.ProgressBar(rect, (float)done / Mathf.Max(1,total), retrievalQueryCall != null ? "Semantic query…" : done + " / " + total);
            if (GUILayout.Button("Cancel retrieval job")) { CloseRetrieval(); retrievalMessage = "Cancelled. Previous saved catalog and index retained."; }
        }
        void RetrievalGUI()
        {
            EditorGUILayout.LabelField("Asset Retrieval & Grouping", EditorStyles.boldLabel);
            bool live = Fresh && retrievalVerified;
            EditorGUILayout.HelpBox(live ? "Verified at build time. Rebuild after metadata, preview or source changes." :
                "Snapshot browsing only. Scan the selected scope and build to enable semantic search and project actions.",
                live ? MessageType.Info : MessageType.Warning);
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(!Fresh)) {
                if (GUILayout.Button("Build / refresh catalog")) StartRetrieval(false);
                if (GUILayout.Button("Build & publish agent catalog")) StartRetrieval(true);
            }
            if (GUILayout.Button("Reveal catalog folder", GUILayout.Width(150)))
                EditorUtility.RevealInFinder(Path.GetDirectoryName(RetrievalRepository.FilePath));
            EditorGUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(retrievalMessage)) EditorGUILayout.HelpBox(retrievalMessage, MessageType.Info);
            if (retrievalCatalog == null) return;
            EditorGUILayout.BeginHorizontal();
            retrievalEndpoint = EditorGUILayout.TextField("Embedding endpoint", retrievalEndpoint);
            retrievalModel = EditorGUILayout.TextField("Embedding model", retrievalModel);
            using (new EditorGUI.DisabledScope(!live))
                if (GUILayout.Button("Build embeddings", GUILayout.Width(130))) StartEmbeddings();
            EditorGUILayout.EndHorizontal();
            // Cheap cache flag for rendering; full vector validation happens at explicit query/build boundaries.
            bool cacheCandidate = retrievalCache != null && retrievalCache.contentSignature == retrievalCatalog.contentSignature &&
                retrievalCache.endpoint == retrievalEndpoint && retrievalCache.model == retrievalModel;
            GUILayout.Label(cacheCandidate ? "Matching embedding cache available (validated on use)." : "Optional embeddings not built. Keyword + concept search remains available.", EditorStyles.miniLabel);
            EditorGUILayout.BeginHorizontal();
            retrievalQuery = EditorGUILayout.TextField(retrievalQuery);
            if (GUILayout.Button("Search", GUILayout.Width(70))) RunLexical();
            using (new EditorGUI.DisabledScope(!live || !cacheCandidate || string.IsNullOrWhiteSpace(retrievalQuery)))
                if (GUILayout.Button("Semantic search", GUILayout.Width(125))) StartSemanticQuery();
            EditorGUILayout.EndHorizontal();
            var categories = new[] { "" }.Concat(retrievalCatalog.assets.Select(a => a.unityCategory ?? "").Where(x => x.Length > 0)
                .Distinct().OrderBy(x => x, StringComparer.Ordinal)).ToArray();
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            bool approved = EditorGUILayout.ToggleLeft("Approved only", retrievalFilter.approvedOnly, GUILayout.Width(125));
            int categoryIndex = EditorGUILayout.Popup(Math.Max(0,Array.IndexOf(categories,retrievalFilter.unityCategory)),
                categories.Select(x => x == "" ? "All Unity types" : x).ToArray());
            if (EditorGUI.EndChangeCheck()) { retrievalFilter.approvedOnly = approved; retrievalFilter.unityCategory = categories[categoryIndex]; RunLexical(); }
            GUILayout.Label(retrievalHits.Count + " results (max 1000)");
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            DrawRetrievalGroups();
            DrawRetrievalResults();
            DrawRetrievalDetail(live);
            EditorGUILayout.EndHorizontal();
        }
        void DrawRetrievalGroups()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width*.23f));
            GUILayout.Label("Groups / families", EditorStyles.boldLabel);
            if (GUILayout.Button("All groups")) { retrievalFilter.groupId = ""; RunLexical(); }
            EditorGUI.BeginChangeCheck();
            retrievalGroupSearch = EditorGUILayout.TextField(retrievalGroupSearch);
            if (EditorGUI.EndChangeCheck()) retrievalGroupPage = 0;
            var groups = retrievalCatalog.groups.Where(g => string.IsNullOrEmpty(retrievalGroupSearch) ||
                g.name.IndexOf(retrievalGroupSearch, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            int pages = Mathf.Max(1, (groups.Length + PageSize - 1) / PageSize);
            retrievalGroupPage = Mathf.Clamp(retrievalGroupPage, 0, pages - 1);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("‹", GUILayout.Width(30))) retrievalGroupPage = Mathf.Max(0, retrievalGroupPage - 1);
            GUILayout.Label((retrievalGroupPage + 1) + "/" + pages);
            if (GUILayout.Button("›", GUILayout.Width(30))) retrievalGroupPage = Mathf.Min(pages - 1, retrievalGroupPage + 1);
            EditorGUILayout.EndHorizontal();
            retrievalGroupScroll = EditorGUILayout.BeginScrollView(retrievalGroupScroll);
            foreach (var group in groups.Skip(retrievalGroupPage * PageSize).Take(PageSize)) {
                if (GUILayout.Button(new GUIContent((retrievalFilter.groupId == group.id ? "▶ " : "") + group.name + "\n" + group.members.Count +
                    " assets · " + group.approvedCount + " approved", group.basis), GUILayout.Height(38))) {
                    retrievalFilter.groupId = group.id; RunLexical();
                }
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }
        void DrawRetrievalResults()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width*.34f));
            GUILayout.Label("Ranked results", EditorStyles.boldLabel);
            int pages = Mathf.Max(1,(retrievalHits.Count+PageSize-1)/PageSize);
            retrievalPage = Mathf.Clamp(retrievalPage,0,pages-1);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("‹", GUILayout.Width(32))) retrievalPage = Mathf.Max(0,retrievalPage-1);
            GUILayout.Label((retrievalPage+1) + "/" + pages);
            if (GUILayout.Button("›", GUILayout.Width(32))) retrievalPage = Mathf.Min(pages-1,retrievalPage+1);
            EditorGUILayout.EndHorizontal();
            retrievalResultsScroll = EditorGUILayout.BeginScrollView(retrievalResultsScroll);
            foreach (var hit in retrievalHits.Skip(retrievalPage*PageSize).Take(PageSize)) {
                var a = hit.asset;
                if (GUILayout.Button(new GUIContent((a.objectKey == retrievalFocus ? "▶ " : "") + a.name + "\n" + a.unityCategory + " · " +
                    a.status + " · " + hit.score.ToString("0.00"), a.path + "\n" + hit.explanation), GUILayout.Height(42))) retrievalFocus = a.objectKey;
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }
        void DrawRetrievalDetail(bool live)
        {
            EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            GUILayout.Label("Asset evidence", EditorStyles.boldLabel);
            retrievalDetailScroll = EditorGUILayout.BeginScrollView(retrievalDetailScroll);
            var asset = retrievalCatalog.assets.FirstOrDefault(a => a.objectKey == retrievalFocus);
            if (asset != null) {
                GUILayout.Label(asset.name, EditorStyles.boldLabel);
                GUILayout.Label(asset.path, EditorStyles.wordWrappedLabel);
                GUILayout.Label(asset.status + " · " + asset.groupBasis, EditorStyles.wordWrappedLabel);
                GUILayout.Label(asset.groupName, EditorStyles.wordWrappedLabel);
                EditorGUILayout.SelectableLabel(asset.objectKey, GUILayout.Height(19));
                var hit = retrievalHits.FirstOrDefault(h => h.asset.objectKey == asset.objectKey);
                if (hit != null) EditorGUILayout.HelpBox(hit.explanation, MessageType.Info);
                foreach (var f in asset.fields) {
                    GUILayout.Label(f.key + " [" + f.provenance + "]", EditorStyles.miniLabel);
                    GUILayout.Label(f.value, EditorStyles.wordWrappedLabel);
                }
                if (GUILayout.Button("Copy exact asset reference"))
                    EditorGUIUtility.systemCopyBuffer = JsonUtility.ToJson(asset, true);
                if (GUILayout.Button("Find similar assets")) {
                    retrievalFilter.groupId = "";
                    retrievalHits = AssetRetrievalSearch.Similar(retrievalCatalog, asset, retrievalFilter, 1000); retrievalPage = 0;
                }
                using (new EditorGUI.DisabledScope(!live)) {
                    if (GUILayout.Button("Ping exact asset")) {
                        var obj = ResolveRetrieval(asset);
                        if (obj != null) { Selection.activeObject = obj; EditorGUIUtility.PingObject(obj); }
                    }
                    if (GUILayout.Button("Add to processing selection")) {
                        if (ResolveRetrieval(asset) != null && !state.selectedKeys.Contains(asset.objectKey)) {
                            state.selectedKeys.Add(asset.objectKey); Changed(); retrievalVerified = false;
                            retrievalMessage = "Asset selected. Rebuild to refresh snapshot signature.";
                        }
                    }
                    if (GUILayout.Button("Open in Human Review") && ResolveRetrieval(asset) != null) {
                        tab = 5; EnterReview(); if (!reviewLoadFailed) OpenReviewAsset(asset.objectKey);
                    }
                }
            } else GUILayout.Label("Select a search result.");
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }
        UnityEngine.Object ResolveRetrieval(RetrievalAsset asset)
        {
            if (!VerifyRetrieval()) return null;
            var record = state.records.FirstOrDefault(r => r.objectKey == asset.objectKey && IsActive(r));
            if (record == null || record.path != asset.path || AssetDatabase.GUIDToAssetPath(record.guid) != record.path ||
                AssetDatabase.GetAssetDependencyHash(record.path).ToString() != asset.sourceHash) {
                retrievalVerified = false; retrievalMessage = "Asset changed. Rescan and rebuild."; return null;
            }
            var obj = DiscoveryScanner.Resolve(record);
            if (obj == null) { retrievalVerified = false; retrievalMessage = "Exact asset could not be resolved."; }
            return obj;
        }
    }
}
#endif
