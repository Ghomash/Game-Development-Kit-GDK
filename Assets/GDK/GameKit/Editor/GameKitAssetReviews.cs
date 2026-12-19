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
    internal sealed class GameKitAssetReviews
    {
        private const string StorePath = GameKitAssetScanner.Root + "/AssetReviews.json";

        [Serializable]
        private sealed class ReviewStore
        {
            public int schemaVersion = 1;
            public List<AssetReview> reviews = new List<AssetReview>();
        }

        private readonly Dictionary<string, AssetReview> entries;
        private readonly Dictionary<string, string> fingerprints = new Dictionary<string, string>(StringComparer.Ordinal);

        private GameKitAssetReviews(ReviewStore store)
        {
            entries = new Dictionary<string, AssetReview>(StringComparer.Ordinal);
            if (store == null || store.reviews == null) return;
            foreach (AssetReview review in store.reviews)
                if (review != null && !string.IsNullOrEmpty(review.objectKey)) entries[review.objectKey] = review;
        }

        internal static GameKitAssetReviews Load()
        {
            if (!File.Exists(StorePath)) return new GameKitAssetReviews(new ReviewStore());
            try
            {
                var store = JsonUtility.FromJson<ReviewStore>(File.ReadAllText(StorePath, Encoding.UTF8));
                if (store != null && store.schemaVersion == 1 && store.reviews != null) return new GameKitAssetReviews(store);
            }
            catch (Exception exception) { Debug.LogWarning("[GameKit][AssetReviews] Review store is unreadable and was ignored: " + exception.Message); }
            return new GameKitAssetReviews(new ReviewStore());
        }

        internal AssetReview Current(AssetMetadata item)
        {
            if (item == null || string.IsNullOrEmpty(item.objectKey)) return null;
            AssetReview review = Fresh(item.objectKey, item);
            if (review != null) return review;
            // Sprites cut from one Texture inherit the manual review stored on the file itself.
            if (!string.IsNullOrEmpty(item.fileObjectKey) && item.fileObjectKey != item.objectKey)
                return Fresh(item.fileObjectKey, item);
            return null;
        }

        private AssetReview Fresh(string key, AssetMetadata item)
        {
            // Manual notes are attached to the asset by GUID + Local File ID (objectKey).
            // Rename, move and rescan keep that key, so the note stays attached.
            AssetReview review;
            if (!entries.TryGetValue(key, out review) || item == null || item.asset == null) return null;
            string path = AssetDatabase.GetAssetPath(item.asset);
            if (string.IsNullOrEmpty(path)) return null;
            return review;
        }

        internal string StoredFingerprint(string objectKey)
        {
            AssetReview review;
            return objectKey != null && entries.TryGetValue(objectKey, out review) ? review.contentFingerprint : "none";
        }

        internal bool HasStaleEntry(AssetMetadata item)
        {
            return item != null && !string.IsNullOrEmpty(item.objectKey) && entries.ContainsKey(item.objectKey) && Current(item) == null;
        }

        internal AssetMetadata Describe(AssetMetadata item)
        {
            var result = JsonUtility.FromJson<AssetMetadata>(JsonUtility.ToJson(item));
            result.asset = item.asset;
            if (item.asset != null) result.path = AssetDatabase.GetAssetPath(item.asset);
            AssetReview own = Fresh(item.objectKey, item);
            AssetReview review = own ?? Current(item);
            result.review = review;
            result.reviewStatus = own != null ? "current"
                : review != null ? "inherited"
                : HasStaleEntry(item) ? "stale" : "missing";
            return result;
        }

        internal void SaveManual(string objectKey, List<string> labels, string description)
        {
            if (string.IsNullOrWhiteSpace(objectKey)) throw new ArgumentException("Select an asset first.");
            if (string.IsNullOrWhiteSpace(description)) throw new ArgumentException("Write a short description before saving.");
            AssetMetadata asset = GameKitAssetScanner.InspectAsset(objectKey);
            if (asset == null || asset.objectKey != objectKey)
                throw new ArgumentException("Asset could not be found in the project: " + objectKey);
            AssetReview existing;
            entries.TryGetValue(objectKey, out existing);
            var review = new AssetReview
            {
                objectKey = objectKey,
                contentFingerprint = asset.contentFingerprint,
                evidenceKind = "filename",
                evidence = "Manual edit in Asset Library window",
                description = description.Trim(),
                observedUse = existing == null ? string.Empty : existing.observedUse,
                suggestedUse = existing == null ? string.Empty : existing.suggestedUse,
                labels = labels == null ? new List<string>() : new List<string>(labels)
            };
            SaveBatch(new List<AssetReview> { review });
        }

        internal void SaveBatch(List<AssetReview> reviews)
        {
            if (reviews == null || reviews.Count == 0 || reviews.Count > 100)
                throw new ArgumentException("Supply 1–100 reviewed assets.");

            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (AssetReview review in reviews)
            {
                Validate(review, keys);
                AssetMetadata asset = GameKitAssetScanner.InspectAsset(review.objectKey);
                if (asset == null || asset.objectKey != review.objectKey)
                    throw new ArgumentException("Asset key could not be resolved: " + review.objectKey);
                if (asset.contentFingerprint != review.contentFingerprint)
                    throw new InvalidOperationException("The asset changed since inspection: " + review.objectKey);
            }

            // Merge with the store on disk, so consecutive saves from one session never drop earlier notes.
            var store = new ReviewStore();
            GameKitAssetReviews latest = Load();
            store.reviews.AddRange(latest.entries.Where(pair => !keys.Contains(pair.Key)).Select(pair => pair.Value));
            foreach (AssetReview review in reviews)
            {
                review.recordedAtUtc = DateTime.UtcNow.ToString("o");
                store.reviews.Add(review);
            }
            store.reviews.Sort((left, right) => StringComparer.Ordinal.Compare(left.objectKey, right.objectKey));

            Directory.CreateDirectory(GameKitAssetScanner.Root);
            string staging = Path.Combine("Library", "GDKAssetReviews-" + Guid.NewGuid().ToString("N") + ".json");
            Directory.CreateDirectory("Library");
            try
            {
                File.WriteAllText(staging, JsonUtility.ToJson(store, true), new UTF8Encoding(false));
                if (File.Exists(StorePath)) File.Replace(staging, StorePath, null);
                else File.Move(staging, StorePath);
            }
            finally
            {
                if (File.Exists(staging)) File.Delete(staging);
            }
            entries.Clear();
            foreach (AssetReview review in store.reviews) entries[review.objectKey] = review;
        }

        private static void Validate(AssetReview review, HashSet<string> keys)
        {
            if (review == null || string.IsNullOrWhiteSpace(review.objectKey) || !keys.Add(review.objectKey)
                || string.IsNullOrWhiteSpace(review.contentFingerprint) || string.IsNullOrWhiteSpace(review.description)
                || string.IsNullOrWhiteSpace(review.evidence))
                throw new ArgumentException("Each review needs a unique objectKey, fingerprint, description and evidence.");
            switch (review.evidenceKind)
            {
                case "visual":
                case "audio":
                case "structure":
                case "filename":
                    break;
                default:
                    throw new ArgumentException("Use visual, audio, structure or filename as evidenceKind.");
            }
        }
    }
}
#endif
