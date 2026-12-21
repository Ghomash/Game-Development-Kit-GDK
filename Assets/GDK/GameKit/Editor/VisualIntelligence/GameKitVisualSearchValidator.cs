#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Ghomash.GameKit.Editor
{
    // Bridge to the existing Gateway role validator, not a second role catalog or automatic binding.
    public static class GameKitVisualSearchValidator
    {
        const string Base="Library/GDKVisualIntelligence/retrieval";
        [Serializable] public sealed class Candidate
        {
            public string key,kind,path,guid,local_id,source_sha256,meta_sha256,identity_type,eligibility;
            public bool candidate;
        }
        [Serializable] public sealed class Search
        {
            public int schema_version;
            public string index_fingerprint,query,template,role,context;
            public Candidate[] results;
        }
        [Serializable] public sealed class Check
        {
            public string key,path,status,message,source_sha256,meta_sha256;
        }
        [Serializable] public sealed class Receipt
        {
            public string status,search_sha256,template,role,unityVersion,checkedAtUtc,index_fingerprint;
            public int passed,rejected,notApplicable;
            public List<Check> results=new List<Check>();
        }
        static string Hash(string path)
        {
            using(var sha=System.Security.Cryptography.SHA256.Create())
            using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();
        }
        [MenuItem("Ghomash/GDK/QA & Validation/Assets/Validate Last Visual Search")]
        public static void ValidateMenu()
        {
            try { var r=ValidateLast();Debug.Log("Visual search: "+r.status+"; accepted "+r.passed+", rejected "+r.rejected); }
            catch(Exception e){Debug.LogException(e);}
        }
        public static void ValidateBatch()
        {
            try { var r=ValidateLast();Debug.Log(JsonUtility.ToJson(r,true));if(Application.isBatchMode)EditorApplication.Exit(r.status=="success"?0:2); }
            catch(Exception e){Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}
        }
        public static Receipt ValidateLast()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Run live asset validation in Edit Mode.");
            string source=Base+"/last_search.json", dest=Base+"/last_validation.json";
            // Remove stale validation before a new attempt; an exception must not leave a misleading success receipt.
            Directory.CreateDirectory(Base);
            if(File.Exists(dest))File.Delete(dest);
            string hash=Hash(source);
            var search=JsonUtility.FromJson<Search>(File.ReadAllText(source));
            if(search==null||search.schema_version!=5||search.results==null||search.results.Length>100||
               string.IsNullOrEmpty(search.template)!=string.IsNullOrEmpty(search.role))throw new InvalidDataException("Invalid search result");
            bool role=!string.IsNullOrEmpty(search.role);
            if(role&&GameKitAssetRoleRecommender.FindRole(search.template,search.role)==null)throw new InvalidDataException("Unknown Gateway template/role");
            var receipt=new Receipt{search_sha256=hash,template=search.template,role=search.role,unityVersion=Application.unityVersion,
                checkedAtUtc=DateTime.UtcNow.ToString("o"),index_fingerprint=search.index_fingerprint};
            foreach(var c in search.results)
            {
                if(c==null)throw new InvalidDataException("Null candidate");
                var check=new Check{key=c.key,path=c.path,source_sha256=c.source_sha256,meta_sha256=c.meta_sha256};
                try
                {
                    if(c.identity_type!="asset")
                    {check.status="not_applicable";check.message="Recipe or shader keyword is not a Gateway asset key; build/validate independently.";receipt.notApplicable++;}
                    else if(!c.candidate||c.kind=="preview_reference")
                    {check.status="rejected";check.message="Reference or excluded candidate cannot be bound.";receipt.rejected++;}
                    else
                    {
                        if(string.IsNullOrEmpty(c.path)||!c.path.StartsWith("Assets/GDK/",StringComparison.Ordinal)||
                            AssetDatabase.GUIDToAssetPath(c.guid)!=c.path||Hash(c.path)!=c.source_sha256||Hash(c.path+".meta")!=c.meta_sha256)
                            throw new InvalidDataException("Source path, GUID or hash changed; rebuild search.");
                        if(c.key!=c.guid+":"+c.local_id)throw new InvalidDataException("Identity mismatch.");
                        Object obj=AssetDatabase.LoadAllAssetsAtPath(c.path).FirstOrDefault(o=>o!=null&&
                            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string g,out long lid)&&g==c.guid&&lid.ToString(CultureInfo.InvariantCulture)==c.local_id);
                        if(obj==null)throw new InvalidDataException("Exact local ID unavailable.");
                        if(c.kind=="sprite"&&!(obj is Sprite)|| (c.kind=="vfx_prefab"||c.kind=="prefab")&&!(obj is GameObject))
                            throw new InvalidDataException("Imported asset type mismatch.");
                        if(c.kind=="vfx_prefab"&&((GameObject)obj).GetComponentsInChildren<ParticleSystem>(true).Length==0)
                            throw new InvalidDataException("Expected particle prefab.");
                        if(role)
                        {
                            if(!GameKitAssetRoleRecommender.TryValidateSelection(search.template,search.role,c.key,out var validated,out string error))
                                throw new InvalidDataException(error);
                            if(validated.path!=c.path)throw new InvalidDataException("Gateway path differs.");
                        }
                        check.status=role?"gateway_role_pass":"identity_pass_only";
                        check.message=role?"Live identity and existing Gateway role conditions passed; still inspect target scene.":"Identity verified; no template role supplied.";
                        receipt.passed++;
                    }
                }
                catch(Exception e){check.status="rejected";check.message=e.Message;receipt.rejected++;}
                receipt.results.Add(check);
            }
            if(Hash(source)!=hash)throw new IOException("Search changed during validation.");
            receipt.status=receipt.passed==0?"no_valid_asset":receipt.rejected>0||receipt.notApplicable>0?"partial":"success";
            File.WriteAllText(dest,JsonUtility.ToJson(receipt,true));
            return receipt;
        }
    }
}
#endif
