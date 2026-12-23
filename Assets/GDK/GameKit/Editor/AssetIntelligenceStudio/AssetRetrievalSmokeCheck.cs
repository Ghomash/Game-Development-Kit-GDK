#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public static class AssetRetrievalSmokeCheck
    {
        static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        [MenuItem("Ghomash/GDK/QA & Validation/Assets/Studio/Run Asset Retrieval Smoke Check")]
        public static void Run()
        {
            var a = new DiscoveryRecord { objectKey="g:1", guid="g", localId="1", path="Assets/Test/GoldCoin.png", name="GoldCoin", category="Sprite", dependencyHash="h" };
            var ai = new AiAnalysisRecord { objectKey=a.objectKey, analysisId="ai", result=new AiModelOutput { caption="golden coin", category="currency", tags=new[]{"coin"}, graphicStyle="cartoon" } };
            var review = new HumanReviewRecord { objectKey=a.objectKey, status="approved", assetPath=a.path, sourceHash="h", analysisId="ai", previewIdentity="p" };
            ReviewResolver.Set(review,"family","Rewards",true);
            ReviewResolver.Set(review,"caption","human caption",false);
            ReviewResolver.Set(review,"tags","",true);
            var evidence = new ReviewEvidence { sourceCurrent=true, aiCurrent=true, previewIdentity="p" };
            var first = RetrievalProjection.Project(a,ai,review,evidence);
            Assert(first.status=="approved" && first.Value("caption")=="human caption" && first.Value("tags")=="" && first.fields.First(x=>x.key=="tags").locked,"Approved projection and explicit empty override");
            evidence.aiCurrent=false;
            var stale=RetrievalProjection.Project(a,ai,review,evidence);
            Assert(stale.status=="needs review" && stale.Value("category")=="" && stale.Value("caption")=="human caption","Stale AI isolation");
            evidence.sourceCurrent=false;
            Assert(RetrievalProjection.Project(a,ai,review,evidence)==null,"Stale source exclusion");
            evidence.sourceCurrent=true;
            review.status="rejected";
            Assert(RetrievalProjection.Project(a,ai,review,evidence)==null,"Rejected exclusion");
            var second=new RetrievalAsset { objectKey="g:2", path="Assets/Test/SilverCoin.png", name="SilverCoin", unityCategory="Sprite", status="draft" };
            second.fields.Add(new RetrievalField { key="family", value="rewards" });
            var unrelated=new RetrievalAsset { objectKey="g:3", path="Assets/Test/Tree.prefab", name="Tree", unityCategory="Prefab", status="approved" };
            var c=new RetrievalCatalog();
            c.assets.Add(first); c.assets.Add(second); c.assets.Add(unrelated);
            RetrievalProjection.Group(c);
            Assert(first.groupId==second.groupId && c.groups.Count==2,"Case-insensitive human family grouping");
            string signature=RetrievalRepository.ContentSignature(c);
            RetrievalProjection.Group(c);
            Assert(signature==RetrievalRepository.ContentSignature(c),"Deterministic grouping");
            var hits=AssetRetrievalSearch.Find(c,"سکه",new RetrievalFilter(),20);
            Assert(hits.Count==2 && hits[0].asset.objectKey==first.objectKey,"Alias search and approval boost");
            Assert(AssetRetrievalSearch.Find(c,"coin",new RetrievalFilter{approvedOnly=true},20).Count==1,"Approved-only filter");
            Assert(AssetRetrievalSearch.Find(c,"spaceship",new RetrievalFilter(),20).Count==0,"No unrelated results");
            Assert(AssetRetrievalSearch.Similar(c,first,new RetrievalFilter(),20).First().asset.objectKey==second.objectKey,"Family similarity");
            Assert(Math.Abs(AssetRetrievalSearch.Cosine(new[]{1f,0f},new[]{1f,0f})-1)<.00001,"Cosine");
            Assert(!RetrievalEmbeddingCache.ValidVector(new[]{float.NaN},1),"Invalid embedding rejection");
            Debug.Log("GDK Retrieval smoke check PASS: projection, stale/rejected exclusion, family, deterministic signature, aliases, ranking, filtering and vector validation.");
        }
    }
}
#endif
