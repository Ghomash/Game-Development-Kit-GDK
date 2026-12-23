#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public static class HumanReviewSmokeCheck
    {
        static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        [MenuItem("Ghomash/GDK/QA & Validation/Assets/Studio/Run Human Review Smoke Check")]
        public static void Run()
        {
            var root = Path.Combine(Path.GetTempPath(), "gdk-review-test-" + Guid.NewGuid().ToString("N"));
            try {
                var store = new HumanReviewRepository(Path.Combine(root, "review.json"));
                var ai = new AiAnalysisRecord { analysisId = "a", result = new AiModelOutput { caption = "AI", category = "VFX", tags = new[] { "fire" } } };
                var asset = new DiscoveryRecord { objectKey = "g:1", path = "Assets/A.prefab", dependencyHash = "h" };
                var draft = new HumanReviewRecord { objectKey = asset.objectKey, assetPath = asset.path, sourceHash = "h", analysisId = "a", previewIdentity = "p" };
                var caption = ReviewResolver.Fields.First(f => f.key == "caption");
                var tags = ReviewResolver.Fields.First(f => f.key == "tags");
                Assert(ReviewResolver.Effective(caption, ai, draft) == "AI", "AI inheritance");
                ReviewResolver.Set(draft, "caption", "", true);
                Assert(ReviewResolver.Effective(caption, ai, draft) == "", "Explicit empty override");
                Assert(!ReviewResolver.BulkSet(draft, ai, "caption", "overwrite", false), "Lock ignored");
                Assert(ReviewResolver.BulkSet(draft, ai, "tags", "Fire\nmagic", true), "Append failed");
                Assert(ReviewResolver.Effective(tags, ai, draft) == "fire\nmagic", "Tag normalization");
                ReviewResolver.Set(draft, "caption", "Human", true);
                draft.status = "approved";
                var committed = store.Commit(new[] { draft }, "approved").Find(asset.objectKey);
                Assert(committed.revision == 1 && store.Load().history.Count == 1, "Save/history");
                Assert(ReviewResolver.Status(committed, asset, ai, "p", true, true) == "approved", "Approval currency");
                Assert(ReviewResolver.Status(committed, asset, ai, "other", true, true) == "needs review", "Changed preview");
                ai.analysisId = "b";
                Assert(ReviewResolver.Status(committed, asset, ai, "p", true, true) == "needs review", "New AI needs review");
                Assert(ReviewResolver.Effective(caption, ai, committed) == "Human", "Reanalysis lost human correction");
                Assert(ReviewResolver.Status(committed, asset, ai, "p", false, true) == "needs review", "Stale source");
                var restored = HumanReviewRepository.RestoreDraft(committed, committed);
                Assert(restored.status == "draft" && restored.revision == 1, "Restore must not approve");
                store.Commit(new[] { restored }, "restore");
                bool conflict = false;
                try { store.Commit(new[] { committed }, "conflict"); } catch (InvalidOperationException) { conflict = true; }
                Assert(conflict && store.Load().Find(asset.objectKey).revision == 2, "Optimistic concurrency");
                var second = new HumanReviewRecord { objectKey = "g:2" };
                bool atomic = false;
                try { store.Commit(new[] { second, committed }, "failed batch"); } catch (InvalidOperationException) { atomic = true; }
                Assert(atomic && store.Load().Find("g:2") == null, "Partial batch persisted");
                restored.manualOnly = true;
                Assert(ReviewResolver.Effective(ReviewResolver.Fields.First(f => f.key == "category"), ai, restored) == "", "Human-only inheritance");
                Debug.Log("GDK Human Review smoke check PASS: inheritance, empty override, lock, tag normalization, stale evidence, history, atomic batch and conflict.");
            } finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
#endif
