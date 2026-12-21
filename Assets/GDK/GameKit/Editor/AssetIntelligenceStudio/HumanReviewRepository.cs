#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public sealed class HumanReviewRepository
    {
        public static string FilePath => Path.Combine(Path.GetDirectoryName(DiscoveryStore.FilePath), "human_review.json");
        readonly string path;
        public HumanReviewRepository() : this(FilePath) { }
        public HumanReviewRepository(string path) { this.path = path; }
        public static T Copy<T>(T value) => JsonUtility.FromJson<T>(JsonUtility.ToJson(value));
        static void Validate(HumanReviewRecord r)
        {
            if (r == null || string.IsNullOrEmpty(r.objectKey) || r.revision < 0 ||
                !new[] { "draft", "approved", "rejected" }.Contains(r.status) || r.overrides == null ||
                r.overrides.Any(f => f == null || !ReviewResolver.Fields.Any(d => d.key == f.key)) ||
                r.overrides.Select(f => f.key).Distinct().Count() != r.overrides.Count ||
                (r.notes ?? "").Length > 20000)
                throw new InvalidDataException("Invalid human review record.");
            foreach (var f in r.overrides) f.value = ReviewResolver.Normalize(f.key, f.value);
        }
        public HumanReviewCatalog Load()
        {
            if (!File.Exists(path)) return new HumanReviewCatalog();
            var value = JsonUtility.FromJson<HumanReviewCatalog>(File.ReadAllText(path));
            if (value == null || value.schemaVersion != 1 || value.records == null || value.history == null ||
                value.records.Any(r => r == null) || value.records.Select(r => r.objectKey).Distinct().Count() != value.records.Count)
                throw new InvalidDataException("Invalid review catalog. Restore from backup; no data was overwritten.");
            foreach (var r in value.records) Validate(r);
            foreach (var h in value.history) { if (h == null) throw new InvalidDataException("Invalid review history."); Validate(h.snapshot); }
            return value;
        }
        // All changes are validated before publication. Expected revision prevents silently overwriting another editor's changes.
        public HumanReviewCatalog Commit(IEnumerable<HumanReviewRecord> drafts, string action)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var guard = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) {
                var catalog = Load();
                var input = drafts.Select(d => Copy(d)).ToArray();
                if (input.Length == 0 || input.Any(r => r == null) || input.Select(r => r.objectKey).Distinct().Count() != input.Length)
                    throw new ArgumentException("Review transaction must contain distinct assets.");
                foreach (var draft in input) {
                    Validate(draft);
                    var previous = catalog.Find(draft.objectKey);
                    if (draft.revision != (previous?.revision ?? 0)) throw new InvalidOperationException("Review changed on disk. Reload before saving: " + draft.objectKey);
                    draft.revision++;
                    draft.modifiedUtc = DateTime.UtcNow.ToString("o");
                    if (previous != null) catalog.records.Remove(previous);
                    catalog.records.Add(draft);
                    catalog.history.Add(new ReviewHistoryEntry { action = action, snapshot = Copy(draft) });
                }
                var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try {
                    File.WriteAllText(tmp, JsonUtility.ToJson(catalog, true));
                    if (File.Exists(path)) File.Replace(tmp, path, path + ".bak"); else File.Move(tmp, path);
                } finally { if (File.Exists(tmp)) File.Delete(tmp); }
                return catalog;
            }
        }
        public static HumanReviewRecord RestoreDraft(HumanReviewRecord snapshot, HumanReviewRecord current)
        {
            if (snapshot == null || current == null || snapshot.objectKey != current.objectKey) throw new ArgumentException("History asset mismatch.");
            var draft = Copy(snapshot);
            draft.revision = current.revision;
            draft.status = "draft";
            return draft;
        }
    }
}
#endif
