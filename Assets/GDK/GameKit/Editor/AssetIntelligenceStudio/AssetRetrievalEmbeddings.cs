#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    [Serializable] public sealed class RetrievalVector
    {
        public string objectKey;
        public float[] vector;
    }
    [Serializable] public sealed class RetrievalEmbeddingCache
    {
        public int schemaVersion = 1, dimensions;
        public string contentSignature, endpoint, model, resolvedModel;
        public List<RetrievalVector> entries = new List<RetrievalVector>();
        public Dictionary<string, float[]> Map() => entries.ToDictionary(e => e.objectKey, e => e.vector);
        public bool Matches(RetrievalCatalog catalog, string endpoint, string model)
            => catalog != null && schemaVersion == 1 && contentSignature == catalog.contentSignature && this.model == model &&
                this.endpoint == endpoint && !string.IsNullOrEmpty(resolvedModel) && dimensions > 0 && dimensions <= 8192 &&
                entries != null && entries.Count == catalog.assets.Count && entries.All(e => e != null && ValidVector(e.vector, dimensions)) &&
                new HashSet<string>(entries.Select(e => e.objectKey)).SetEquals(catalog.assets.Select(a => a.objectKey));
        public static bool ValidVector(float[] v, int dimensions)
            => v != null && v.Length == dimensions && v.All(x => !float.IsNaN(x) && !float.IsInfinity(x)) && v.Any(x => x != 0);
        public static RetrievalEmbeddingCache Load()
        {
            if (!File.Exists(RetrievalRepository.EmbeddingPath)) return null;
            return JsonUtility.FromJson<RetrievalEmbeddingCache>(File.ReadAllText(RetrievalRepository.EmbeddingPath));
        }
    }
    [Serializable] public sealed class RetrievalEmbedRequest
    {
        public string model;
        public string[] input;
        public string encoding_format = "float";
    }
    [Serializable] public sealed class RetrievalEmbedResponse
    {
        public string model;
        public RetrievalEmbedItem[] data;
    }
    [Serializable] public sealed class RetrievalEmbedItem
    {
        public int index;
        public float[] embedding;
    }
    // Same request class for document batches and user queries. No network activity occurs before explicit UI action.
    public sealed class RetrievalEmbedCall : IDisposable
    {
        readonly UnityWebRequest request;
        readonly UnityWebRequestAsyncOperation operation;
        readonly int count;
        public bool Done => operation.isDone;
        public RetrievalEmbedCall(string endpoint, string model, string[] texts)
        {
            new OllamaSettings { endpoint = endpoint, model = model }.Validate();
            count = texts.Length;
            if (count < 1 || count > 16) throw new ArgumentException("Embedding batch must contain 1–16 records.");
            var json = JsonUtility.ToJson(new RetrievalEmbedRequest { model = model, input = texts.Select(t => t.Length > 8000 ? t.Substring(0,8000) : t).ToArray() });
            request = new UnityWebRequest(endpoint.TrimEnd('/') + "/v1/embeddings", "POST") {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)), downloadHandler = new DownloadHandlerBuffer(),
                timeout = 120, redirectLimit = 0
            };
            request.SetRequestHeader("Content-Type","application/json");
            try { operation = request.SendWebRequest(); }
            catch { request.Dispose(); throw; }
        }
        public RetrievalEmbedResponse Read()
        {
            if (!Done) throw new InvalidOperationException("Request not finished.");
            if (request.result != UnityWebRequest.Result.Success) throw new IOException("Embedding request failed: HTTP " + request.responseCode + " " + request.error);
            if (request.downloadedBytes > 16 * 1024 * 1024) throw new InvalidDataException("Embedding response too large.");
            var response = JsonUtility.FromJson<RetrievalEmbedResponse>(request.downloadHandler.text);
            if (response == null || string.IsNullOrEmpty(response.model) || response.data == null || response.data.Length != count ||
                response.data.Any(e => e == null || e.embedding == null || e.embedding.Length < 1 || e.embedding.Length > 8192 ||
                    !RetrievalEmbeddingCache.ValidVector(e.embedding, e.embedding.Length)) ||
                !response.data.Select(e => e.index).OrderBy(i => i).SequenceEqual(Enumerable.Range(0,count)) ||
                response.data.Select(e => e.embedding.Length).Distinct().Count() != 1)
                throw new InvalidDataException("Invalid embedding response.");
            response.data = response.data.OrderBy(e => e.index).ToArray();
            return response;
        }
        public void Dispose() { if (!Done) request.Abort(); request.Dispose(); }
    }
    public sealed class RetrievalEmbeddingJob : IDisposable
    {
        readonly RetrievalCatalog catalog;
        RetrievalEmbedCall call;
        public readonly RetrievalEmbeddingCache Result;
        public int Processed => Result.entries.Count;
        public int Total => catalog.assets.Count;
        public RetrievalEmbeddingJob(RetrievalCatalog catalog, string endpoint, string model)
        {
            new OllamaSettings { endpoint = endpoint, model = model }.Validate();
            if (catalog.assets.Count == 0) throw new InvalidOperationException("Catalog is empty.");
            this.catalog = catalog;
            Result = new RetrievalEmbeddingCache { contentSignature = catalog.contentSignature, endpoint = endpoint, model = model };
        }
        public bool Step()
        {
            if (call == null) {
                if (Processed == Total) return true;
                call = new RetrievalEmbedCall(Result.endpoint, Result.model,
                    catalog.assets.Skip(Processed).Take(16).Select(AssetRetrievalSearch.Document).ToArray());
                return false;
            }
            if (!call.Done) return false;
            var response = call.Read();
            if (Processed == 0) { Result.dimensions = response.data[0].embedding.Length; Result.resolvedModel = response.model; }
            if (response.model != Result.resolvedModel || response.data.Any(e => e.embedding.Length != Result.dimensions))
                throw new InvalidDataException("Embedding model/dimensions changed during indexing.");
            int start = Processed;
            for (int i = 0; i < response.data.Length; i++)
                Result.entries.Add(new RetrievalVector { objectKey = catalog.assets[start+i].objectKey, vector = response.data[i].embedding });
            call.Dispose(); call = null;
            return Processed == Total;
        }
        public void Dispose() { call?.Dispose(); call = null; }
    }
}
#endif
