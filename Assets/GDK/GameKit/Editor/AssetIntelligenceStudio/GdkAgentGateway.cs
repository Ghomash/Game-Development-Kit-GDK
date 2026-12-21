#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    [Serializable] public sealed class AgentGatewayRequest
    {
        public string requestId, action, query, objectKey, groupId, unityCategory;
        public int limit = 20;
        public bool includeUnapproved;
    }
    [Serializable] public sealed class AgentGatewayResponse
    {
        public int schemaVersion = 1;
        public string requestId, status, message, catalogSignature, generatedUtc;
        public int resultCount;
        public string json;
    }
    [Serializable] public sealed class AgentGatewayCapabilities { public int schemaVersion = 1; public bool readOnly = true, requiresUnityEditor = true; public string[] actions; }
    [Serializable] public sealed class AgentGatewayHit { public float score; public string explanation; public RetrievalAsset asset; }
    [Serializable] public sealed class AgentGatewayHits { public List<AgentGatewayHit> results = new List<AgentGatewayHit>(); }
    [Serializable] public sealed class AgentGatewayGroups { public List<AssetFamily> groups = new List<AssetFamily>(); }
    [Serializable] public sealed class AgentGatewayAsset { public bool valid; public RetrievalAsset asset; }
    public static class GdkAgentGateway
    {
        public static string Root => Path.Combine(Path.GetDirectoryName(DiscoveryStore.FilePath), "agent_gateway");
        public static string Inbox => Path.Combine(Root, "inbox");
        public static string Outbox => Path.Combine(Root, "outbox");
        public static string StatusPath => Path.Combine(Root, "gateway_status.json");
        static bool ValidId(string id) => !string.IsNullOrEmpty(id) && id.Length == 32 && id.All(Uri.IsHexDigit);
        public static void EnsureFolders() { Directory.CreateDirectory(Inbox); Directory.CreateDirectory(Outbox); }
        public static void WriteStatus(bool enabled, string message)
        {
            EnsureFolders(); RetrievalRepository.Write(StatusPath, new AgentGatewayResponse { status = enabled ? "ready" : "offline", message = message, generatedUtc = DateTime.UtcNow.ToString("o") });
        }
        public static int Process(DiscoveryState state, Func<bool> fresh, int maxRequests)
        {
            EnsureFolders(); int processed = 0;
            foreach (var file in Directory.GetFiles(Inbox, "req-*.json").OrderBy(x => x, StringComparer.Ordinal).Take(Mathf.Clamp(maxRequests, 1, 20))) {
                string id = Path.GetFileNameWithoutExtension(file).Substring(4);
                if (!ValidId(id)) { File.Delete(file); continue; }
                string responsePath = Path.Combine(Outbox, "res-" + id + ".json");
                if (File.Exists(responsePath)) { File.Delete(file); continue; }
                try {
                    if (new FileInfo(file).Length > 64 * 1024) throw new InvalidDataException("Request exceeds 64 KiB.");
                    var req = JsonUtility.FromJson<AgentGatewayRequest>(File.ReadAllText(file));
                    if (req == null || req.requestId != id) throw new InvalidDataException("Request ID mismatch.");
                    if (!fresh()) throw new InvalidOperationException("Unity discovery snapshot is stale. Rescan before agent operations.");
                    var catalog = RetrievalRepository.Load();
                    if (catalog == null || catalog.inputSignature != RetrievalRepository.InputSignature() ||
                        catalog.scopeSignature != DiscoveryScopePolicy.Signature(state.scopes[state.activeScope]))
                        throw new InvalidOperationException("Published catalog is missing or stale. Rebuild and publish in Retrieval first.");
                    var payload = Execute(req, state, catalog);
                    var response = new AgentGatewayResponse { requestId = id, status = "success", message = "Read-only request completed.",
                        catalogSignature = catalog.contentSignature, generatedUtc = DateTime.UtcNow.ToString("o"),
                        resultCount = payload is AgentGatewayHits ? ((AgentGatewayHits)payload).results.Count : payload is AgentGatewayGroups ? ((AgentGatewayGroups)payload).groups.Count : 1,
                        json = JsonUtility.ToJson(payload, true) };
                    RetrievalRepository.Write(responsePath, response);
                } catch (Exception ex) {
                    RetrievalRepository.Write(responsePath, new AgentGatewayResponse { requestId = id, status = "error", message = ex.Message, generatedUtc = DateTime.UtcNow.ToString("o"), json = "{}" });
                } finally { try { File.Delete(file); } catch { } }
                processed++;
            }
            return processed;
        }
        static object Execute(AgentGatewayRequest req, DiscoveryState state, RetrievalCatalog catalog)
        {
            int limit = Mathf.Clamp(req.limit, 1, 100);
            var assets = catalog.assets.Where(a => a.status != "rejected" && (req.includeUnapproved || a.status == "approved") &&
                (string.IsNullOrEmpty(req.unityCategory) || a.unityCategory == req.unityCategory) &&
                (string.IsNullOrEmpty(req.groupId) || a.groupId == req.groupId)).ToList();
            switch (req.action) {
                case "capabilities": return new AgentGatewayCapabilities { actions = new[] { "capabilities", "search", "groups", "get_asset", "similar", "validate_asset" } };
                case "groups": return new AgentGatewayGroups { groups = catalog.groups.Where(g => assets.Any(a => a.groupId == g.id)).Select(g => new AssetFamily { id = g.id, name = g.name, basis = g.basis,
                    approvedCount = g.approvedCount, members = g.members.Where(k => assets.Any(a => a.objectKey == k)).ToList() }).ToList() };
                case "search":
                    if (string.IsNullOrWhiteSpace(req.query)) throw new ArgumentException("Search query is required.");
                    var filtered = new RetrievalCatalog { assets = assets, groups = catalog.groups };
                    return new AgentGatewayHits { results = AssetRetrievalSearch.Find(filtered, req.query, new RetrievalFilter { unityCategory = req.unityCategory, groupId = req.groupId, approvedOnly = !req.includeUnapproved }, limit)
                        .Select(h => new AgentGatewayHit { score = h.score, explanation = h.explanation, asset = h.asset }).ToList() };
                case "get_asset":
                case "validate_asset":
                    if (string.IsNullOrEmpty(req.objectKey)) throw new ArgumentException("Exact objectKey is required.");
                    var item = assets.FirstOrDefault(a => a.objectKey == req.objectKey);
                    if (item == null) throw new InvalidOperationException("Asset is not in the currently allowed catalog subset.");
                    var source = state.records.FirstOrDefault(r => r.objectKey == item.objectKey && r.active && r.availability == "discovered");
                    if (source == null || !DiscoveryScopePolicy.Allows(state.scopes[state.activeScope], source.path) || source.guid != item.guid ||
                        source.localId != item.localId || source.path != item.path || source.dependencyHash != item.sourceHash ||
                        AssetDatabase.GUIDToAssetPath(source.guid) != source.path || AssetDatabase.GetAssetDependencyHash(source.path).ToString() != source.dependencyHash)
                        throw new InvalidOperationException("Exact asset identity or source hash is stale. Rescan and republish.");
                    var resolved = DiscoveryScanner.Resolve(source);
                    if (resolved == null) throw new InvalidOperationException("Exact Unity object could not be resolved.");
                    return new AgentGatewayAsset { valid = true, asset = item };
                case "similar":
                    if (string.IsNullOrEmpty(req.objectKey)) throw new ArgumentException("Seed objectKey is required.");
                    var seed = assets.FirstOrDefault(a => a.objectKey == req.objectKey);
                    if (seed == null) throw new InvalidOperationException("Seed asset is absent or not allowed.");
                    return new AgentGatewayHits { results = AssetRetrievalSearch.Similar(new RetrievalCatalog { assets = assets }, seed,
                        new RetrievalFilter { unityCategory = req.unityCategory, groupId = req.groupId, approvedOnly = !req.includeUnapproved }, limit)
                        .Select(h => new AgentGatewayHit { score = h.score, explanation = h.explanation, asset = h.asset }).ToList() };
                default: throw new ArgumentException("Unsupported action. Request capabilities to list supported actions.");
            }
        }
    }
}
#endif
