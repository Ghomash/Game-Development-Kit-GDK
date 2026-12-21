#!/usr/bin/env python3
"""Read-only local MCP stdio interface + explicit CLI handoff to existing Unity validators."""
import argparse, json, sys
from pathlib import Path
from local_asset_v2 import (ROOT, BASE, connect, register, scope_items, defaults, unified, current, check, similar, relationships, compose, stats, read, stable_hash, atomic_json)
from visual_recipes import RDIR, validate as validate_recipes
from jsonschema import validate

def prop(kind="string",**kw):return {"type":kind,**kw}
def schema(fields,required=()):return {"type":"object","properties":fields,"required":list(required),"additionalProperties":False}
def spec(name,description,fields,required=()):return {"name":name,"description":description,"inputSchema":schema(fields,required),"annotations":{"readOnlyHint":True,"destructiveHint":False}}
TOOLS=[
 spec("search_assets","Search local catalog plus optional V3 recipes/assets. Results are candidates; validate via Unity Gateway.",{"query":prop(maxLength=1000),"category":prop(),"package":prop(),"kind":prop(),"style":prop(),"top":prop("integer",minimum=1,maximum=30),"include_v3":prop("boolean"),"include":prop("array",items=prop(),maxItems=30),"exclude":prop("array",items=prop(),maxItems=30)},("query",)),
 spec("get_asset","Get exact current asset metadata, preview paths, model observations and review.",{"key":prop()},("key",)),
 spec("get_preview","Return one verified preview as image content to this MCP client; do not call if imagery may leave the device without user permission.",{"key":prop(),"frame":prop("integer",minimum=0,maximum=30)},("key",)),
 spec("find_similar_assets","Find measured pixel-histogram/dHash resemblance; not semantic image vectors.",{"key":prop(),"top":prop("integer",minimum=1,maximum=30)},("key",)),
 spec("get_relationships","Get inferred and dependency-file relationships for asset.",{"key":prop()},("key",)),
 spec("compose_asset_set","Propose coherent candidate set by requested visual categories. No binding.",{"query":prop(maxLength=1000),"roles":prop(maxLength=200),"style":prop()},("query","roles")),
 spec("list_recipes","List source-validated authored V3 recipes. Not compiled or applied.",{"query":prop(maxLength=1000)}),
 spec("package_knowledge","Summarize analyzed package subset and coverage.",{"query":prop(maxLength=1000)}),
 spec("asset_families","List inferred asset families within scope.",{"query":prop(maxLength=1000)}),
 spec("project_workflow","Get GDK workflows and file paths for Unity Gateway, recipe builder, visual quality gate.",{}),
 spec("analysis_status","Read persisted job progress.",{"job":prop()})]
SPEC={x["name"]:x for x in TOOLS}
def dispatch(root,db,name,args,base_inc=(),base_exc=()):
    if name not in SPEC:raise ValueError("unknown tool")
    validate(args,SPEC[name]["inputSchema"])
    a=defaults(**args);a.include=list(base_inc);a.exclude=list(base_exc)+args.get("exclude",[])
    items=scope_items(db,a)
    if args.get("include"):
        from local_asset_engine import canonical_folder,selected
        narrow=[canonical_folder(x) for x in args["include"]]
        items={k:i for k,i in items.items() if selected(i["path"],narrow,[])}
        # V3 uses only intersection or remains disabled if startup scope is configured.
        a.include=(narrow if not base_inc else list(base_inc))
        if base_inc:a.include_v3=False
    if base_inc or base_exc:a.include_v3=False  # scoped MCP cannot expose unapproved V3 content
    if name=="search_assets":return unified(root,db,items,a)
    if name in ("get_asset","get_preview","find_similar_assets","get_relationships"):
        key=args["key"]
        if key not in items:raise ValueError("key not in approved search scope")
        if name in ("get_asset","get_preview"):
            check(root,items[key]);r=current(db,items[key])
            if not r:raise ValueError("no analysis")
            if name=="get_preview":
                from local_asset_engine import image
                frames=r["provenance"]["frames"];idx=args.get("frame",0)
                if idx>=len(frames):raise ValueError("frame out of range")
                return {"__image__":image(root,frames[idx],768),"mimeType":"image/png"}
            return r
        if name=="find_similar_assets":return similar(root,db,items,key,a.top)
        from local_asset_knowledge import knowledge
        return [r for r in knowledge(root,db,items)["edges"] if key in (r["from"],r["to"])]
    if name in ("package_knowledge","asset_families"):
        from local_asset_knowledge import knowledge
        data=knowledge(root,db,items)
        from visual_search import tokens
        return [n for n in data["nodes"] if n["kind"]==("package" if name=="package_knowledge" else "group") and (not a.query or all(t in set(tokens(n)) for t in tokens(a.query)))][:100]
    if name=="compose_asset_set":return compose(root,db,items,a)
    if name=="list_recipes":
        if base_inc or base_exc:raise ValueError("recipe listing unavailable for restricted catalog session")
        rows=read(root/RDIR/"recipes.json")["items"];validate_recipes(root,rows);q=args.get("query","").casefold()
        return [dict(id=r["id"],title=r["title"],kind=r["kind"],status="source_validated_not_live_tested") for r in rows if q in (r["title"]+" "+r["id"]).casefold()][:100]
    if name=="analysis_status":
        if base_inc or base_exc:raise ValueError("job listing unavailable for restricted catalog session")
        return stats(db,args.get("job"))
    return {"start":"AGENTS.md","visual_docs":"Assets/GDK/Documentation/PackageDocs/VisualIntelligence/README.md","local_cli":"Tools/VisualIntelligence/local_asset_v2.py","prepare_gateway":"python Tools/VisualIntelligence/gdk_asset_gateway.py prepare --key GUID:LOCAL_ID --template ID --role ID","unity_validate":"Ghomash/GDK/QA & Validation/Assets/Validate Last Visual Search","unity_executeMethod":"Ghomash.GameKit.Editor.GameKitVisualSearchValidator.ValidateBatch","quality":"Tools/VisualIntelligence/visual_quality.py evaluate --run RUN_DIRECTORY","recipe_docs":"Assets/GDK/Documentation/PackageDocs/VisualIntelligence/RecipeLibrary.md","policy":"candidate selection only; no automatic changes or runtime approval"}
def prepare(root,db,key,template,role):
    if not template or not role:raise ValueError("template and role required")
    # Use authoritative Gateway snapshot to prevent arbitrary assets from being passed as role-approved.
    m=read(root/"Assets/GameKit/AI/AssetManifest.json");asset=next((x for x in m["assets"] if x["objectKey"]==key),None)
    if not asset or asset.get("deprecated") or asset.get("inspectionError"):raise ValueError("asset absent or excluded from Gateway manifest")
    items=scope_items(db,defaults());i=items.get(key)
    if not i or not current(db,i):raise ValueError("asset not analyzed in local catalog")
    check(root,i)
    if current(db,i).get("review",{}).get("verdict")=="reject":raise ValueError("human-rejected asset")
    if asset.get("path")!=i["path"] or asset.get("guid")!=i["guid"] or str(asset.get("localFileId"))!=i["local_id"]:raise ValueError("Gateway identity differs")
    kinds={"sprite":"sprite","vfx_prefab":"vfx_prefab","ui_prefab":"prefab","model_or_prefab":"prefab"}
    if i["asset_type"] not in kinds or not i["path"].startswith("Assets/GDK/"):raise ValueError("not supported by existing Gateway validator")
    candidate={"key":key,"kind":kinds[i["asset_type"]],"path":i["path"],"guid":i["guid"],"local_id":i["local_id"],"source_sha256":i["source_sha256"],"meta_sha256":i["meta_sha256"],"identity_type":"asset","candidate":True,"eligibility":"pending_gateway_role_validation"}
    doc={"schema_version":5,"index_fingerprint":stable_hash(candidate),"query":"explicit candidate handoff","template":template,"role":role,"context":"all","results":[candidate]}
    atomic_json(root/"Library/GDKVisualIntelligence/retrieval/last_search.json",doc);return {"status":"pending_live_validation","key":key,"next":"Unity Validate Last Search"}
def rpc(root,db,msg,inc,exc):
    if not isinstance(msg,dict) or msg.get("jsonrpc")!="2.0":return {"jsonrpc":"2.0","id":None,"error":{"code":-32600,"message":"Invalid Request"}}
    method=msg.get("method");params=msg.get("params") or {};id=msg.get("id")
    if "id" not in msg:return None
    try:
        if method=="initialize":result={"protocolVersion":"2025-03-26" if params.get("protocolVersion") not in ("2024-11-05","2025-03-26","2025-06-18") else params["protocolVersion"],"capabilities":{"tools":{"listChanged":False}},"serverInfo":{"name":"gdk-asset-intelligence","version":"3.0"}}
        elif method=="ping":result={}
        elif method=="tools/list":result={"tools":TOOLS}
        elif method=="tools/call":
            try:
                register(root,db);val=dispatch(root,db,params["name"],params.get("arguments",{}),inc,exc)
                result={"content":[{"type":"image","data":val["__image__"],"mimeType":val["mimeType"]}],"isError":False} if isinstance(val,dict) and "__image__" in val else {"content":[{"type":"text","text":json.dumps(val,ensure_ascii=False)}],"isError":False}
            except Exception as e:result={"content":[{"type":"text","text":str(e)[:1000]}],"isError":True}
        else:return {"jsonrpc":"2.0","id":id,"error":{"code":-32601,"message":"Method not found"}}
        return {"jsonrpc":"2.0","id":id,"result":result}
    except Exception as e:return {"jsonrpc":"2.0","id":id,"error":{"code":-32602,"message":str(e)[:500]}}
def main():
    p=argparse.ArgumentParser();p.add_argument("command",choices=["serve","prepare","tools"]);p.add_argument("--root",type=Path,default=ROOT);p.add_argument("--include",action="append",default=[]);p.add_argument("--exclude",action="append",default=[]);p.add_argument("--key");p.add_argument("--template");p.add_argument("--role");a=p.parse_args()
    db=connect(a.root.resolve());root=a.root.resolve()
    try:
        register(root,db)
        if a.command=="prepare":
            if a.include or a.exclude:raise ValueError("prepare requires explicit key and no server scope flags")
            print(json.dumps(prepare(root,db,a.key,a.template,a.role),indent=2));return
        if a.command=="tools":print(json.dumps(TOOLS,indent=2));return
        for line in sys.stdin:
            try:res=rpc(root,db,json.loads(line),a.include,a.exclude)
            except ValueError:res={"jsonrpc":"2.0","id":None,"error":{"code":-32700,"message":"Parse error"}}
            if res is not None:print(json.dumps(res,ensure_ascii=False),flush=True)
    finally:db.close()
if __name__=="__main__":main()
