#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public sealed class RetrievalHit
    {
        public RetrievalAsset asset;
        public float score, lexical, similarity;
        public string explanation;
    }
    public sealed class RetrievalFilter
    {
        public string unityCategory = "", groupId = "";
        public bool approvedOnly;
        public bool Allows(RetrievalAsset a) => a.status != "rejected" && (!approvedOnly || a.status == "approved") &&
            (string.IsNullOrEmpty(unityCategory) || a.unityCategory == unityCategory) && (string.IsNullOrEmpty(groupId) || a.groupId == groupId);
    }
    public static class AssetRetrievalSearch
    {
        static readonly Regex Camel = new Regex(@"(\p{Ll}|\d)(\p{Lu})", RegexOptions.Compiled);
        static readonly Regex Words = new Regex(@"[\p{L}\p{Nd}]+", RegexOptions.Compiled);
        static readonly HashSet<string> Stop = new HashSet<string> { "a","an","the","for","of","to","in","and","with","assets","asset","از","برای","و","یک","در" };
        // Small explicit bilingual alias set, not a substitute for embeddings.
        static readonly string[][] Concepts = {
            new[] {"coin","coins","currency","سکه","پول"}, new[] {"fire","flame","آتش","شعله"},
            new[] {"button","buttons","دکمه"}, new[] {"health","hp","سلامتی"},
            new[] {"sound","audio","sfx","صدا"}, new[] {"vfx","particles","particle","پارتیکل"},
            new[] {"tree","trees","درخت"}, new[] {"cartoon","cartoony","کارتونی"},
            new[] {"weapon","weapons","سلاح"}, new[] {"chest","treasure","صندوق"},
            new[] {"gem","gems","جواهر"}, new[] {"ui","interface","رابط"}
        };
        public static string[] Tokens(string value) => Words.Matches(Camel.Replace(value ?? "", "$1 $2").ToLowerInvariant()
            .Replace('ي','ی').Replace('ك','ک')).Cast<Match>().Select(m => m.Value).Where(t => !Stop.Contains(t)).Distinct().ToArray();
        static IEnumerable<string> Aliases(string token)
        {
            yield return token;
            foreach (var group in Concepts) if (group.Contains(token)) foreach (var alias in group) if (alias != token) yield return alias;
        }
        static void Index(Dictionary<string, float> result, string text, float weight)
        {
            foreach (var word in Tokens(text)) if (!result.TryGetValue(word, out var old) || old < weight) result[word] = weight;
        }
        static Dictionary<string, float> Index(RetrievalAsset a)
        {
            var result = new Dictionary<string, float>();
            Index(result, a.name, 5); Index(result, a.path, 2); Index(result, a.unityCategory, 3); Index(result, a.unityType, 2);
            Index(result, a.groupName, 3); Index(result, string.Join(" ", a.roles), 3); Index(result, string.Join(" ", a.components), 1);
            foreach (var f in a.fields) {
                if (f.key == "uncertainties") continue;
                float weight = f.key == "tags" || f.key == "category" || f.key == "family" || f.key == "labels" ? 5 :
                    f.key == "graphicStyle" || f.key == "subcategory" || f.key == "potentialUsage" ? 4 : 2;
                Index(result, f.value, weight);
            }
            return result;
        }
        public static string Document(RetrievalAsset a) => string.Join("\n", new[] { a.name, a.path, a.unityCategory, a.unityType,
            string.Join(", ", a.roles), string.Join(", ", a.components) }.Concat(a.fields.Where(f => f.key != "uncertainties").Select(f => f.key + ": " + f.value)));
        static float Trust(RetrievalAsset a) => a.status == "approved" ? .08f : a.status == "needs review" ? -.06f : 0f;
        public static List<RetrievalHit> Find(RetrievalCatalog catalog, string query, RetrievalFilter filter, int limit,
            Dictionary<string,float[]> vectors = null, float[] queryVector = null)
        {
            var terms = Tokens(query);
            var hits = new List<RetrievalHit>();
            foreach (var a in catalog.assets.Where(filter.Allows)) {
                var index = Index(a);
                var matched = new List<string>();
                float total = 0;
                foreach (string t in terms) {
                    float best = 0;
                    foreach (var alias in Aliases(t)) if (index.TryGetValue(alias, out var w)) best = Math.Max(best, w * (alias == t ? 1f : .8f));
                    if (best > 0) { matched.Add(t); total += best; }
                }
                float lexical = terms.Length == 0 ? 0 : total / (terms.Length * 5);
                bool semantic = queryVector != null && vectors != null && vectors.TryGetValue(a.objectKey, out var vector) && vector.Length == queryVector.Length;
                float similarity = 0;
                if (semantic) similarity = Cosine(queryVector, vectors[a.objectKey]);
                if (terms.Length > 0 && lexical == 0 && (!semantic || similarity < .35f)) continue;
                float relevance = semantic ? .45f * lexical + .55f * Math.Max(0, similarity) : lexical;
                hits.Add(new RetrievalHit { asset = a, lexical = lexical, similarity = similarity, score = relevance + Trust(a),
                    explanation = (matched.Count > 0 ? "Matched: " + string.Join(", ", matched) : terms.Length == 0 ? "Browse" : "Semantic match") +
                        (semantic ? " | cosine " + similarity.ToString("0.00") : "") + " | " + a.status });
            }
            return hits.OrderByDescending(h => h.score).ThenBy(h => h.asset.path, StringComparer.Ordinal).ThenBy(h => h.asset.objectKey, StringComparer.Ordinal).Take(limit).ToList();
        }
        public static float Cosine(float[] a, float[] b)
        {
            if (a == null || b == null || a.Length != b.Length || a.Length == 0) return 0;
            double dot = 0, aa = 0, bb = 0;
            for (int i = 0; i < a.Length; i++) { dot += (double)a[i]*b[i]; aa += (double)a[i]*a[i]; bb += (double)b[i]*b[i]; }
            return aa == 0 || bb == 0 ? 0 : (float)(dot / Math.Sqrt(aa*bb));
        }
        public static List<RetrievalHit> Similar(RetrievalCatalog catalog, RetrievalAsset seed, RetrievalFilter filter, int limit)
        {
            var original = Index(seed);
            return catalog.assets.Where(a => a.objectKey != seed.objectKey && filter.Allows(a)).Select(a => {
                var tokens = Index(a);
                var union = original.Keys.Union(tokens.Keys).ToArray();
                double numerator = 0, denominator = 0;
                foreach (var key in union) {
                    original.TryGetValue(key, out var l); tokens.TryGetValue(key, out var r);
                    numerator += Math.Min(l,r); denominator += Math.Max(l,r);
                }
                float overlap = denominator == 0 ? 0 : (float)(numerator / denominator);
                bool sameGroup = a.groupId == seed.groupId && seed.groupBasis != "folder fallback";
                float score = overlap + (sameGroup ? .35f : 0);
                return new RetrievalHit { asset = a, lexical = score, score = score + Trust(a),
                    explanation = (sameGroup ? "Same family / suggestion; " : "") + "weighted overlap " + overlap.ToString("0.00") };
            }).Where(h => h.lexical > .08f).OrderByDescending(h => h.score).ThenBy(h => h.asset.objectKey, StringComparer.Ordinal).Take(limit).ToList();
        }
    }
}
#endif
