#!/usr/bin/env python3
"""Local-only asset intelligence; source/render facts and model hypotheses remain separate."""
import argparse, base64, hashlib, io, json, os, re, sqlite3, sys, time, urllib.request, urllib.error
from pathlib import Path, PurePosixPath
from collections import Counter, defaultdict
from datetime import datetime, timezone
from PIL import Image
from jsonschema import Draft202012Validator
from visual_vision import safe, atomic_json, stable_hash, NoRedirect
from visual_catalog import digest

VERSION="1.0"
BASE=Path("Library/GDKVisualIntelligence/local_assets")
MODEL="qwen3-vl:4b-instruct"
PROMPT=Path(__file__).with_name("local_asset_prompt.txt").read_text(encoding="utf-8")
TAXONOMY={
"ui":"button panel frame menu hud slider toggle input_field progress_bar badge tab dialog cursor layout",
"icon":"currency resource reward equipment action status navigation skill map marker symbol",
"character":"human humanoid npc player robot",
"creature":"animal monster insect mythical_creature",
"environment":"terrain building room vegetation rock road water landscape structure",
"prop":"furniture container decoration tool food sign machinery",
"item":"consumable collectible currency resource equipment key treasure",
"weapon":"sword bow firearm shield axe spear staff melee_weapon ranged_weapon",
"vehicle":"car aircraft boat spacecraft train cart",
"vfx":"explosion impact projectile aura trail smoke fire water lightning magic sparkle portal dust",
"texture":"surface pattern noise mask atlas normal_map",
"material":"metal_like stone_like wood_like fabric_like water_like glass_like",
"tileset":"terrain architecture dungeon road platform",
"background":"landscape sky pattern interior gradient",
"decal":"mark stain symbol damage",
"collection":"sprite_sheet icon_set asset_set mixed_collection",
"other":"abstract shape miscellaneous","unknown":""}
TAXONOMY={k:["unknown"]+v.split() for k,v in TAXONOMY.items()}
STYLES="pixel_art cartoon stylized realistic semi_realistic low_poly hand_painted vector flat minimalist other".split()
THEMES="fantasy medieval sci_fi modern historical horror nature military casual abstract other".split()
def enum(values):return {"type":"string","enum":values}
def string(n=120):return {"type":"string","maxLength":n,"minLength":1}
def arr(n,element=None):return {"type":"array","maxItems":n,"uniqueItems":True,"items":element or {"type":"string","pattern":"^[a-z0-9]+(?:_[a-z0-9]+)*$","maxLength":60}}
def obj(fields):return {"type":"object","properties":fields,"required":list(fields),"additionalProperties":False}
SCHEMA=obj({
 "caption":string(350),"subject":string(100),"primary_category":enum(list(TAXONOMY)),
 "subcategory":enum(sorted({s for v in TAXONOMY.values() for s in v})),
 "suggested_subcategory":{"type":"string","maxLength":60},
 "art_styles":arr(3,enum(STYLES)),"themes":arr(3,enum(THEMES)),
 "perspective":enum("front side back top_down isometric three_quarter perspective unknown".split()),
 "dominant_colors":arr(6),"apparent_materials":arr(5),"shapes":arr(5),"visual_features":arr(8),"mood":arr(4),
 "composition":enum("single_object multiple_objects sprite_sheet tileset collection surface scene unknown".split()),
 "motion":enum("unknown static radial directional rising falling rotating expanding contracting mixed".split()),
 "primary_use":string(100),"alternative_uses":arr(4,string(100)),"tags":arr(15),
 "context_inferences":arr(4,obj({"topic":string(100),"source":enum(["file_name","asset_name","folder_path","package_name","package_type"]),"rationale":string(180)})),
 "uncertainties":arr(5,string(180)),
 "confidence":obj({k:enum(["high","medium","low"]) for k in ("subject","category","appearance","application")})})
VALIDATOR=Draft202012Validator(SCHEMA)
def validate_output(data,frames):
    VALIDATOR.validate(data)
    if len(data["caption"].split())>30:raise ValueError("caption exceeds 30 words")
    if data["subcategory"] not in TAXONOMY[data["primary_category"]]:raise ValueError("subcategory/category mismatch")
    if not any(len({f.get("seconds") for f in frames if f.get("view")==v and f.get("seconds") is not None})>1 for v in {f.get("view") for f in frames}):data["motion"]="unknown"
    return data
def read(p):return json.loads(p.read_text(encoding="utf-8-sig"))
def canonical_folder(p):
    p=p.replace("\\","/").rstrip("/")
    if not (p=="Assets" or p.startswith("Assets/")) or any(x in (".","..","") for x in p.split("/")):raise ValueError("invalid Assets folder: "+p)
    return p
def within(path,folder):return path==folder or path.startswith(folder+"/")
def selected(path,includes,excludes):return any(within(path,x) for x in includes) and not any(within(path,x) for x in excludes)
def load_scope(root,args,manifest_path=None):
    scan=read(manifest_path or root/BASE/"scan.json")
    if scan.get("schema_version")!=1 or scan.get("status") not in ("complete","limited","canceled"):raise ValueError("scan incomplete; generate selected previews in Unity first")
    inc=[canonical_folder(x) for x in scan["includes"]];exc=[canonical_folder(x) for x in scan["excludes"]]
    if not inc:raise ValueError("empty include scope")
    extra_inc=[canonical_folder(x) for x in getattr(args,"include",[])];extra_exc=[canonical_folder(x) for x in getattr(args,"exclude",[])]
    items={}
    for i in scan["items"]:
        p=i["path"]
        if canonical_folder(p)!=p or not selected(p,inc,exc):raise ValueError("item outside manifest scope")
        if extra_inc and not selected(p,extra_inc,extra_exc):continue
        if any(within(p,x) for x in extra_exc):continue
        key=i["object_key"]
        if not re.fullmatch(r"[a-fA-F0-9]{32}:-?\d+",key) or key!=i["guid"]+":"+str(i["local_id"]) or key in items:raise ValueError("invalid/duplicate identity")
        items[key]=i
    return scan,items
def check(root,item):
    if item["status"]!="ready":raise ValueError(item.get("message") or "preview not ready")
    p=item["path"]
    if item["file_name"]!=PurePosixPath(p).name or item["folder_path"]!=str(PurePosixPath(p).parent):raise ValueError("metadata/path mismatch")
    pairs={p:item["source_sha256"],p+".meta":item["meta_sha256"]}
    for d in item["dependencies"]:
        if d["path"] in pairs and pairs[d["path"]]!=d["sha256"]:raise ValueError("conflicting dependency hash")
        pairs[d["path"]]=d["sha256"]
    frames=item["frames"]
    if not frames:raise ValueError("no preview")
    frame_prefix=(BASE/"previews"/item["object_key"].replace(":","_")).as_posix()
    for f in frames:
        if not within(f["path"],frame_prefix):raise ValueError("preview outside asset directory")
        pairs[f["path"]]=f["sha256"]
    for rel,h in pairs.items():
        file=safe(root,rel)
        if not file.is_file() or digest(file)!=h:raise ValueError("missing or changed evidence: "+rel)
    return frames
def choose_frames(frames,kind,max_frames):
    if kind=="vfx_prefab":
        front=[f for f in frames if f["view"]=="front" and f["nonBackgroundFraction"]>.001]
        choices=front or [f for f in frames if f["nonBackgroundFraction"]>.001]
    elif kind=="texture":choices=frames
    else:choices=[f for f in frames if f["nonBackgroundFraction"]>.001]
    if not choices:raise ValueError("all previews blank")
    if len(choices)<=max_frames:return choices
    if max_frames==1:return [choices[len(choices)//2]]
    return [choices[round(i*(len(choices)-1)/(max_frames-1))] for i in range(max_frames)]
def image(root,f,res):
    with Image.open(safe(root,f["path"])) as raw:
        im=raw.convert("RGBA");im.thumbnail((res,res),Image.Resampling.LANCZOS)
        if not im.getchannel("A").getbbox():raise ValueError("fully transparent preview")
        bg=Image.new("RGB",im.size,(45,50,59));bg.paste(im,mask=im.getchannel("A"))
        out=io.BytesIO();bg.save(out,format="PNG");return base64.b64encode(out.getvalue()).decode()
def context(item,frames):
    fields=("file_name","folder_path","asset_name","asset_type","package_name","package_type","package_root","package_evidence","width","height","components","evidence")
    c={k:item.get(k) for k in fields};c["path"]=item["path"];c["folder_segments"]=item["folder_path"].split("/")
    c["previews"]=[{k:f[k] for k in ("view","seconds")} for f in frames]
    return c
def endpoint(port):
    if not 1<=port<=65535:raise ValueError("invalid port")
    return "http://127.0.0.1:"+str(port)
def request(port,path,payload=None,timeout=120):
    req=urllib.request.Request(endpoint(port)+path,data=None if payload is None else json.dumps(payload).encode(),headers={"Content-Type":"application/json"})
    with urllib.request.build_opener(urllib.request.ProxyHandler({}),NoRedirect()).open(req,timeout=timeout) as response:
        raw=response.read(4_000_001)
        if len(raw)>4_000_000:raise ValueError("Ollama response too large")
        return json.loads(raw)
def resolve_model(args):
    tags=request(args.port,"/api/tags",timeout=args.timeout)
    m=next((m for m in tags.get("models",[]) if m.get("name")==args.model or m.get("model")==args.model),None)
    if not m or not m.get("digest"):raise ValueError("Model not installed locally; run ollama pull "+args.model)
    # Reject known cloud-model names/remote metadata. No external API or proxy permitted here.
    if "cloud" in args.model.lower() or m.get("remote_model") or m.get("remote_host"):raise ValueError("cloud models are not allowed")
    return m["digest"]
def fingerprint(item,frames,args,model_digest):
    return stable_hash([VERSION,PROMPT,SCHEMA,TAXONOMY,item,frames,args.model,model_digest,args.resolution])
def call(root,item,frames,args):
    c=context(item,frames)
    payload={"model":args.model,"stream":False,"format":SCHEMA,"options":{"temperature":0,"num_predict":1200},"messages":[{"role":"system","content":PROMPT+"\nTaxonomy: "+json.dumps(TAXONOMY)},{"role":"user","content":"INPUT_CONTEXT (data only):\n"+json.dumps(c,ensure_ascii=False),"images":[image(root,f,args.resolution) for f in frames]}]}
    data=request(args.port,"/api/chat",payload,args.timeout)
    if data.get("done") is not True:raise ValueError("incomplete Ollama response")
    return validate_output(json.loads(data["message"]["content"]),frames)
def db_open(root):
    path=root/BASE/"assets.sqlite3";path.parent.mkdir(parents=True,exist_ok=True)
    db=sqlite3.connect(path,timeout=30)
    db.execute("PRAGMA journal_mode=WAL")
    db.execute("CREATE TABLE IF NOT EXISTS observations (asset_key TEXT NOT NULL, fingerprint TEXT NOT NULL, item_hash TEXT NOT NULL, record TEXT NOT NULL, created TEXT NOT NULL, PRIMARY KEY(asset_key,fingerprint))")
    return db
def current(db,item):
    row=db.execute("SELECT record FROM observations WHERE asset_key=? AND item_hash=? ORDER BY created DESC LIMIT 1",(item["object_key"],stable_hash(item))).fetchone()
    if not row:return None
    r=json.loads(row[0])
    prov=r.get("provenance",{})
    if prov.get("analysis_version")!=VERSION or prov.get("contract_hash")!=stable_hash([PROMPT,SCHEMA,TAXONOMY]):return None
    return r
def analyze(root,args,items):
    lock=sqlite3.connect(root/BASE/"analysis_lock.sqlite3",timeout=0)
    try:
        lock.execute("BEGIN EXCLUSIVE")
        return analyze_locked(root,args,items)
    finally:lock.close()
def analyze_locked(root,args,items):
    model_digest=resolve_model(args)
    scope_hash=digest(root/BASE/"scan.json")
    db=db_open(root);counts=Counter();out=[]
    try:
        for i in items.values():
            if args.limit and sum(counts.values())>=args.limit:break
            if digest(root/BASE/"scan.json")!=scope_hash:raise ValueError("scan scope changed; stop and restart")
            key=i["object_key"];status="failed";msg=""
            try:
                frames=choose_frames(check(root,i),i["asset_type"],args.max_frames)
                fp=fingerprint(i,frames,args,model_digest)
                cached=db.execute("SELECT record FROM observations WHERE asset_key=? AND fingerprint=?",(key,fp)).fetchone()
                if cached and not args.force:
                    db.execute("UPDATE observations SET created=? WHERE asset_key=? AND fingerprint=?",(datetime.now(timezone.utc).isoformat(),key,fp));db.commit();status="cached"
                else:
                    for attempt in range(args.retries+1):
                        try:observation=call(root,i,frames,args);break
                        except Exception:
                            if attempt==args.retries:raise
                            time.sleep(min(2**attempt,8))
                    check(root,i)
                    if digest(root/BASE/"scan.json")!=scope_hash:raise ValueError("scan scope changed")
                    now=datetime.now(timezone.utc).isoformat()
                    rec={"identity":i["object_key"],"technical":i,"observation":observation,"provenance":{"model":args.model,"model_digest":model_digest,"analysis_version":VERSION,"contract_hash":stable_hash([PROMPT,SCHEMA,TAXONOMY]),"prompt_sha256":hashlib.sha256(PROMPT.encode()).hexdigest(),"fingerprint":fp,"frames":frames,"created":now,"review_status":"unreviewed_model_observation"}}
                    db.execute("INSERT OR REPLACE INTO observations VALUES(?,?,?,?,?)",(key,fp,stable_hash(i),json.dumps(rec,ensure_ascii=False),now));db.commit();status="success"
            except Exception as e:msg=str(e)[:400]
            counts[status]+=1;out.append({"key":key,"status":status,"message":msg})
            print(json.dumps(out[-1],ensure_ascii=False),file=sys.stderr,flush=True)
            atomic_json(root/BASE/"last_analysis.json",{"status":"running","counts":dict(counts),"results":out})
    except KeyboardInterrupt:
        atomic_json(root/BASE/"last_analysis.json",{"status":"canceled","counts":dict(counts),"results":out});raise
    finally:db.close()
    report={"status":"complete_with_errors" if counts["failed"] else "complete","counts":dict(counts),"results":out}
    atomic_json(root/BASE/"last_analysis.json",report)
    if digest(root/BASE/"scan.json")!=scope_hash:raise ValueError("scan changed; export skipped")
    export(root,items)
    return report
def records(root,items,verify=True):
    db=db_open(root)
    try:
        for i in items.values():
            r=current(db,i)
            if r:
                if verify:
                    try:check(root,i)
                    except (ValueError,OSError):continue
                yield r
    finally:db.close()
def words(x):
    return re.findall(r"[^\W_]+",re.sub(r"([a-z0-9])([A-Z])",r"\1 \2",str(x)).casefold())
def search(root,items,args):
    queries=set(words(args.query));ranked=[]
    for r in records(root,items,False):
        t=r["technical"];o=r["observation"]
        if args.category and o["primary_category"]!=args.category:continue
        if args.package and args.package.casefold()!=t["package_name"].casefold():continue
        if args.kind and t["asset_type"]!=args.kind:continue
        fields=[(5,o["subject"]),(4,o["tags"]),(3,[o["primary_category"],o["subcategory"],o["caption"]]),(2,[o["primary_use"],o["alternative_uses"],o["art_styles"],o["themes"]]),(2,[t["file_name"],t["asset_name"],t["folder_path"],t["package_name"],t["package_type"]]),(1,o["context_inferences"])]
        score=sum(w*len(queries&set(words(v))) for w,v in fields)
        if queries and score==0:continue
        ranked.append((score,r))
    ranked.sort(key=lambda x:(-x[0],x[1]["identity"]))
    out=[]
    for score,r in ranked:
        try:check(root,r["technical"])
        except (ValueError,OSError):continue
        o=r["observation"];t=r["technical"]
        out.append({"key":r["identity"],"path":t["path"],"asset_type":t["asset_type"],"package_name":t["package_name"],"category":o["primary_category"],"caption":o["caption"],"tags":o["tags"],"score":score,"preview":r["provenance"]["frames"][0]["path"],"eligibility":"candidate_only_requires_gateway_validation"})
        if len(out)>=args.top:break
    return out
def groups(root,items):
    g=defaultdict(list)
    for r in records(root,items):
        t=r["technical"];o=r["observation"];k=r["identity"]
        family=re.sub(r"(?:[_ -](?:red|blue|green|gold|yellow|purple|normal|hover|pressed|disabled|\d+))+$","",t["asset_name"].lower())
        for axis,value in [("folder",t["folder_path"]),("package",t["package_name"]),("visual_category",o["primary_category"]),("name_family",t["folder_path"]+"/"+family)]:
            if value!="unknown":g[(axis,value)].append(k)
        for tag in o["art_styles"]:g[("style",tag)].append(k)
    return [{"axis":a,"group":v,"members":m,"relationship":"inferred_name_family" if a=="name_family" else "model_classification" if a in ("visual_category","style") else "recorded_context"} for (a,v),m in sorted(g.items())]
def export(root,items):
    rows=list(records(root,items));dest=root/BASE/"assets.jsonl";tmp=dest.with_suffix(".tmp");tmp.write_text("".join(json.dumps(r,ensure_ascii=False)+"\n" for r in rows),encoding="utf-8");tmp.replace(dest)
    atomic_json(root/BASE/"groups.json",groups(root,items))
    atomic_json(root/BASE/"export_metadata.json",{"scan_sha256":digest(root/BASE/"scan.json"),"exported":len(rows),"selected_keys":list(items),"status":"unreviewed_candidates_only"})
    return {"exported":len(rows),"path":str(dest)}
def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("command",choices=["plan","analyze","search","get","groups","export"])
    p.add_argument("--root",type=Path,default=Path(__file__).resolve().parents[2]);p.add_argument("--include",action="append",default=[]);p.add_argument("--exclude",action="append",default=[])
    p.add_argument("--model",default=MODEL);p.add_argument("--port",type=int,default=11434);p.add_argument("--timeout",type=float,default=180);p.add_argument("--resolution",type=int,default=640);p.add_argument("--max-frames",type=int,default=3);p.add_argument("--retries",type=int,default=1);p.add_argument("--limit",type=int,default=0);p.add_argument("--force",action="store_true")
    p.add_argument("--query",default="");p.add_argument("--key");p.add_argument("--category",choices=list(TAXONOMY));p.add_argument("--package");p.add_argument("--kind");p.add_argument("--top",type=int,default=10)
    a=p.parse_args();root=a.root.resolve()
    if not 1<=a.port<=65535 or not 1<=a.max_frames<=6 or not 128<=a.resolution<=1024 or not 0<=a.retries<=3 or a.limit<0 or a.timeout<=0 or not 1<=a.top<=100:p.error("invalid limits")
    try:
        scan,items=load_scope(root,a)
        if a.command=="plan":
            out={"scope_status":scan["status"],"selected":len(items),"ready":sum(i["status"]=="ready" for i in items.values()),"by_package":dict(Counter(i["package_name"] for i in items.values())),"by_type":dict(Counter(i["asset_type"] for i in items.values()))}
        elif a.command=="analyze":out=analyze(root,a,items)
        elif a.command=="search":out=search(root,items,a)
        elif a.command=="get":
            if a.key not in items:raise ValueError("key not in selected scope")
            out=next(records(root,{a.key:items[a.key]}),None)
            if out is None:raise ValueError("no current analysis")
        elif a.command=="groups":out=groups(root,items)
        else:
            out=export(root,items)
        print(json.dumps(out,ensure_ascii=False,indent=2))
        if a.command=="analyze" and out["counts"].get("failed"):return 2
        return 0
    except Exception as e:print(str(e),file=sys.stderr);return 1
if __name__=="__main__":sys.exit(main())
