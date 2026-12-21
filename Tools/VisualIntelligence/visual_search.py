#!/usr/bin/env python3
"""Phase 5: evidence-aware local visual retrieval. Never applies assets or changes Gateway."""
import argparse, json, math, os, re, sys, time, urllib.request, unicodedata
from collections import Counter
from pathlib import Path
from visual_catalog import OUT,read_jsonl,digest
from visual_vision import BASE,all_catalog,validate_source,safe,atomic_json,stable_hash,pixels,provider_config,NoRedirect,parse_model
from visual_recipes import RDIR,validate as validate_recipes

VERSION="5.0"
RETRIEVAL=BASE/"retrieval"
ALIASES={
"دکمه":"button","آبی":"blue","قرمز":"red","سبز":"green","زرد":"yellow","طلایی":"gold","بنفش":"purple","سفید":"white","سیاه":"black","سکه":"coin","جواهر":"gem","جایزه":"reward","پاداش":"reward","صندوق":"chest","فروشگاه":"shop","خرید":"purchase","انبار":"inventory","موجودی":"inventory","قفل":"lock","افکت":"effect","انفجار":"explosion","ضربه":"hit","آتش":"fire","آب":"water","یخ":"frost","درخشش":"glow","ستاره":"star","دود":"smoke","انتخاب":"selection","رابط":"ui","سلامتی":"health","سپر":"shield","پیروزی":"victory","بازنده":"defeat","مرحله":"stage","جادویی":"magic","گرد":"rounded","دایره":"circle","نور":"light","نشان":"icon","پنجره":"popup","چرخش":"rotate","محوشدن":"dissolve","کارتونی":"cartoon","لیزر":"laser","تکرارشونده":"loop"}
GROUPS=[("gold","golden","yellow"),("coin","money","currency"),("gem","jewel","crystal","diamond"),("reward","bonus","prize"),("shop","store","purchase"),("button","btn"),("selection","select","selected","focus","highlight"),("hit","impact","damage"),("outline","rim","border"),("spark","sparkle","sparks"),("glow","shine","shiny"),("frost","ice","freeze"),("circle","round","rounded"),("effect","fx","vfx"),("health","heal"),("portal","teleport"),("lock","locked"),("cartoon","toon","stylized")]
STOP={"a","an","the","of","for","with","and","in","to","is","یک","برای","با","از","و","در","می","خواهم"}
COLORS={"red":(225,40,45),"green":(50,185,65),"blue":(35,110,220),"cyan":(45,200,215),"purple":(135,55,180),"pink":(235,90,160),"gold":(226,165,40),"yellow":(235,215,35),"orange":(235,125,35),"white":(240,240,240),"black":(22,22,22),"gray":(130,130,130),"brown":(115,75,42)}
def tokens(value):
    s=unicodedata.normalize("NFKC",str(value or "")).replace("ي","ی").replace("ك","ک").replace("\u200c"," ")
    s=re.sub(r"([a-z0-9])([A-Z])",r"\1 \2",s).lower()
    return [ALIASES.get(w,w) for w in re.findall(r"[^\W_]+",s) if w not in STOP]
def expansion(t):
    return {t:1.0,**{v:.55 for g in GROUPS if t in g for v in g if v!=t}}
def listtext(x):
    return " ".join(str(a) for a in x) if isinstance(x,list) else str(x or "")
def fields(r,manifest,obs):
    return [("name",4,r.get("name","")),("role",3,listtext(r.get("role_tags_inferred"))+" "+str(r.get("suggested_role_inferred",""))),
        ("tags",2,listtext(r.get("semantic_tags_inferred"))+" "+listtext(r.get("motion_tags_inferred"))+" "+str(r.get("color_name_hint") or "")+" "+str(r.get("style_name_hint") or "")+" "+str(r.get("family") or "")+" "+str(r.get("keyword") or "")),
        ("manifest",1,listtext(manifest.get("tags"))+" "+listtext(manifest.get("recommendedUse"))+" "+str(manifest.get("style",""))),
        ("observation",2.5," ".join(str(z.get("caption",""))+" "+listtext(z.get("colors"))+" "+listtext(z.get("shapes"))+" "+listtext(z.get("style"))+" "+listtext(z.get("role_suggestions"))+" "+str(z.get("motion","")) for z in obs)),
        ("path",.35,r.get("path","").split("/")[-2] if "/" in r.get("path","") else "")]
def load_json(p):
    return json.loads(p.read_text(encoding="utf-8-sig"))
def read_optional(p):
    return read_jsonl(p) if p.is_file() else []
def rgb(h):
    if not isinstance(h,str) or not re.fullmatch(r"#[a-fA-F0-9]{6}",h):raise ValueError("invalid RGB hex")
    return tuple(int(h[i:i+2],16) for i in (1,3,5))
def color_score(palette,target):
    # Quantized source pixels, not rendered color. Use mass and RGB distance; small accents still score less.
    if not palette:return None
    best=0
    for p in palette:
        try:
            d=math.dist(rgb(p["hex"]),target)/441.67
            best=max(best,max(0,1-d*2.7)*math.sqrt(max(0,min(1,float(p["fraction"])))))
        except (ValueError,TypeError,KeyError):continue
    return best
def palette_similarity(a,b):
    if not a or not b:return None
    def direction(x,y):
        return sum(float(p["fraction"])*max(max(0,1-math.dist(rgb(p["hex"]),rgb(q["hex"]))/255) for q in y) for p in x)/max(.0001,sum(float(p["fraction"]) for p in x))
    return (direction(a,b)+direction(b,a))/2
def fresh_obs(root,r,records):
    result=[]; provenance=[]
    for o in records:
        if o.get("path")!=r["path"] or o.get("source_sha256")!=r["source_sha256"]:continue
        obs=o.get("observation")
        if not isinstance(obs,dict):continue
        if o.get("status")=="success":
            if o.get("meta_sha256")!=r["meta_sha256"]:continue
            ev=o.get("evidence",{})
            try:
                files=ev.get("files",[])
                if not files or any(digest(safe(root,f["path"]))!=f["sha256"] for f in files):continue
                if ev.get("kind")=="source_image":
                    if len(files)!=1 or files[0]["path"]!=r["path"] or r["kind"] not in ("sprite","preview_reference"):continue
                elif ev.get("kind")=="unity_frames":
                    deps=ev.get("dependency_files",[])
                    if not deps or any(digest(safe(root,f["path"]))!=f["sha256"] for f in deps):continue
                else:continue
                obs=parse_model(json.dumps(obs),ev)
            except (OSError,ValueError,KeyError,TypeError):continue
            provenance.append("unreviewed_vlm:"+str(o.get("model","unknown")))
        elif o.get("evidence")=="E2_source_contact_sheet_visual_observation":
            provenance.append("assistant_contact_sheet_observation")
        else:continue
        result.append(obs)
    return result,provenance
def build_index(root):
    # GDK_PRECOMPUTED_INTEGRATION_V1
    from precomputed_search import load_snapshot, validate as validate_precomputed, v3_fields
    precomputed=load_snapshot(root); precomputed_hashes={}
    catalog=all_catalog(root)
    manifest_path=root/"Assets/GameKit/AI/AssetManifest.json"
    manifest={r["objectKey"]:r for r in load_json(manifest_path)["assets"]}
    vision=root/BASE/"vision"
    pixel={r["object_key"]:r for r in read_optional(vision/"pixel_measurements.jsonl") if r.get("object_key")}
    observations={}
    for o in read_optional(vision/"assistant_sample_observations.jsonl"):
        observations.setdefault(o["object_key"],[]).append(o)
    for p in sorted((vision/"records").glob("*/*/*.json")):
        try:
            o=load_json(p);observations.setdefault(o["object_key"],[]).append(o)
        except (OSError,ValueError,KeyError):continue
    rows=[];skips=[]; bykey={}
    for r in catalog:
        key=r["object_key"]
        try:fresh=validate_source(root,r)
        except (OSError,ValueError):fresh=False
        if not fresh:skips.append({"key":key,"reason":"stale_source_or_meta"});continue
        m=manifest.get(key,{})
        if r["kind"]!="shader_keyword" and (m.get("path")!=r["path"] or m.get("guid")!=r["guid"] or str(m.get("localFileId"))!=r.get("local_id")):
            skips.append({"key":key,"reason":"manifest_identity_mismatch"});continue
        p=pixel.get(key,{})
        palette=p.get("measurements",{}).get("palette_quantized",[]) if p.get("sha256")==r["source_sha256"] and p.get("path")==r["path"] else []
        # Never use VFX texture colors as prefab colors; only single-source sprite/preview.
        if r["kind"] not in ("sprite","preview_reference"):palette=[]
        obs,prov=fresh_obs(root,r,observations.get(key,[]))
        fieldspec=fields(r,m,obs)
        pre=precomputed.get(key)
        if pre and validate_precomputed(root,pre,manifest,precomputed_hashes):
            fieldspec+=v3_fields(pre)
            prov.append("precomputed:"+pre["evidence"])
            if pre.get("reference_only") and r.get("production_candidate",True):
                r=dict(r,production_candidate=False)
        row={"key":key,"kind":r["kind"],"package":r["package"],"name":r["name"],"path":r["path"],"guid":r["guid"],"local_id":r.get("local_id",""),
            "source_sha256":r["source_sha256"],"meta_sha256":r["meta_sha256"],"domain":m.get("domain"),"platform":m.get("platform"),
            "supports2D":m.get("supports2D"),"supports3D":m.get("supports3D"),"loop":m.get("loopsParticles") if r["kind"] in ("vfx_prefab","prefab") and any("ParticleSystem" in c for c in r.get("components_v2",[])) else None,
            "candidate":r.get("production_candidate",True) and not m.get("deprecated",False) and not m.get("inspectionError"),
            "evidence":[r["visual_evidence"]]+(["E2_source_pixel_palette"] if palette else [])+prov,
            "palette":palette,"fields":fieldspec,"gateway_status":"pending_live_check" if r["kind"]!="shader_keyword" else "not_asset_key",
            "identity_type":"shader_keyword" if r["kind"]=="shader_keyword" else "asset",
            "technical_snapshot":{"manifest_content_fingerprint":m.get("contentFingerprint"),"platform":m.get("platform"),"domain":m.get("domain")}}
        rows.append(row);bykey[key]=row
    recipe_path=root/RDIR/"recipes.json"
    recipes=load_json(recipe_path)["items"]
    try:validate_recipes(root,recipes)
    except (ValueError,OSError,KeyError) as ex:
        # Fail closed for all recipe candidates if any source reference is stale.
        skips.append({"key":"recipes","reason":"recipe_validation_failed:"+str(ex)[:180]});recipes=[]
    for r in recipes:
        parts=([r[x] for x in ("ui_recipe","vfx_recipe","shader_recipe")] if r["kind"]=="cross" else [])
        names=[l.get("name","") for l in r.get("layers",[])]+[e.get("name","") for e in r.get("elements",[])]
        fieldspec=[("name",4,r["id"]+" "+r["title"]),("role",3,str(r.get("event",""))+" "+str(r.get("layout_name",""))),("tags",2," ".join(parts+names+r.get("keywords",[]))),("observation",.5,r.get("notes",""))]
        rows.append({"key":r["id"],"kind":"recipe_"+r["kind"],"package":"recipes","name":r["title"],"path":recipe_path.relative_to(root).as_posix(),"candidate":True,
            "identity_type":"recipe","source_sha256":digest(recipe_path),"gateway_status":"recipe_requires_build_and_role_validation","evidence":["authored_source_validated_unity_not_tested"],
            "palette":[],"fields":fieldspec,"technical_snapshot":{}})
    # Weighted term frequency; index is local and regenerated on each search/build (freshness checked).
    df=Counter()
    for r in rows:
        counts=Counter()
        for f,w,s in r["fields"]:
            for t,n in Counter(tokens(s)).items():counts[t]+=w*min(n,3)
        r["terms"]=dict(counts);df.update(counts.keys())
    data={"schema_version":5,"version":VERSION,"records":rows,"document_frequency":dict(df),"skipped":skips,
          "counts":dict(Counter(r["kind"] for r in rows)),"manifest_sha256":digest(manifest_path)}
    data["fingerprint"]=stable_hash([(r["key"],r["source_sha256"],r["fields"],r["candidate"],r.get("loop"),r.get("technical_snapshot"),r["palette"]) for r in rows])
    return data
def text_for_embedding(r):
    # Text embeddings of catalog+observations only; not image embeddings.
    return " ; ".join(str(s) for _,_,s in r["fields"] if s)[:3500]
def embed(args,texts):
    endpoint=provider_config(args)
    payload={"model":args.model,"input":texts}
    suffix="/api/embed" if args.provider=="ollama" else "/embeddings"
    headers={"Content-Type":"application/json"}
    if args.api_key_env:headers["Authorization"]="Bearer "+os.environ[args.api_key_env]
    req=urllib.request.Request(endpoint+suffix,data=json.dumps(payload).encode(),headers=headers,method="POST")
    with urllib.request.build_opener(urllib.request.ProxyHandler({}),NoRedirect()).open(req,timeout=args.timeout) as res:
        body=res.read(16_000_001)
        if len(body)>16_000_000:raise ValueError("embedding response too large")
        data=json.loads(body)
    if args.provider=="ollama": vectors=data["embeddings"]
    else:
        items=sorted(data["data"],key=lambda x:x["index"])
        if [x["index"] for x in items]!=list(range(len(texts))):raise ValueError("embedding indices mismatch")
        vectors=[x["embedding"] for x in items]
    if len(vectors)!=len(texts):raise ValueError("embedding response count mismatch")
    result=[];dimension=None
    for row in vectors:
        if not isinstance(row,list) or not 1<=len(row)<=8192 or any(type(x) not in (int,float) or not math.isfinite(x) for x in row):raise ValueError("invalid vector")
        if dimension is not None and len(row)!=dimension:raise ValueError("inconsistent vector dimension")
        dimension=len(row);n=math.sqrt(sum(x*x for x in row))
        if not n or not math.isfinite(n):raise ValueError("invalid vector norm")
        result.append([x/n for x in row])
    return result
def embedding_store(root,index,args):
    config={"provider":args.provider,"endpoint":provider_config(args),"model":args.model,"version":VERSION}
    path=root/RETRIEVAL/"embeddings.json"
    old=load_json(path) if path.is_file() else {}
    previous=old.get("records",{}) if old.get("config")==config and not args.force else {}
    output={};pending=[]
    for r in index["records"]:
        t=text_for_embedding(r); fp=stable_hash(t)
        cached=previous.get(r["key"])
        if cached and cached.get("text_hash")==fp:output[r["key"]]=cached
        else:pending.append((r["key"],fp,t))
    for i in range(0,len(pending),args.batch_size):
        chunk=pending[i:i+args.batch_size]
        vs=embed(args,[x[2] for x in chunk])
        for (k,fp,t),v in zip(chunk,vs):output[k]={"text_hash":fp,"vector":v}
    dims={len(x["vector"]) for x in output.values()}
    if len(dims)>1:raise ValueError("embedding dimension changed; rebuild with --force")
    atomic_json(path,{"config":config,"index_fingerprint":index["fingerprint"],"records":output})
    return {"embedded":len(output),"new":len(pending),"cached":len(output)-len(pending)}
def eligible(r,a):
    if not r["candidate"] and not (a.include_reference and r["kind"]=="preview_reference"):return "not_production_candidate"
    if a.package!="all" and r["package"]!=a.package:return "package"
    if a.kind!="all" and r["kind"]!=a.kind:return "kind"
    if a.template and (r["identity_type"]!="asset" or not r["candidate"]):return "role_requires_production_asset_key"
    if a.context!="all":
        if r["identity_type"]!="asset":return "context_requires_asset"
        if a.context=="ui" and not (r["domain"]=="ui" and r["kind"] in ("sprite","prefab")):return "ui_context"
        if a.context=="world" and not (r["domain"]=="content" and r["kind"]=="sprite"):return "world_context"
        if a.context=="vfx" and r["kind"]!="vfx_prefab":return "vfx_context"
    if a.platform and r.get("platform") not in ("all",a.platform):return "platform_or_unknown"
    if a.dimension and r.get("supports"+a.dimension) is not True:return "dimension_or_unknown"
    if a.loop!="any" and r.get("loop") is not (a.loop=="yes"):return "loop_or_unknown"
    return None
def rank(index,a,root):
    query=list(dict.fromkeys(tokens(a.query)))
    target=rgb(a.color) if a.color and a.color.startswith("#") else COLORS.get(a.color) if a.color else None
    if a.color and target is None:raise ValueError("unknown color; use a named color or #RRGGBB")
    ref=pixels(a.reference)["palette_quantized"] if a.reference else None
    if not query and target is None and not ref:raise ValueError("query, color or reference required")
    if a.require_color and target is None:raise ValueError("--require-color needs --color")
    vector=None;vectors={}
    if a.model:
        path=root/RETRIEVAL/"embeddings.json"
        if not path.is_file():raise ValueError("run embed first")
        store=load_json(path)
        config={"provider":a.provider,"endpoint":provider_config(a),"model":a.model,"version":VERSION}
        if store.get("config")!=config or store.get("index_fingerprint")!=index["fingerprint"]:raise ValueError("embedding index stale or configuration changed; run embed")
        vectors=store["records"];vector=embed(a,[a.query])[0]
    n=len(index["records"]);df=index["document_frequency"]; hits=[];rejected=Counter()
    for r in index["records"]:
        why=eligible(r,a)
        if why:rejected[why]+=1;continue
        parts=[];matched=[]
        for t in query:
            best=0;bestterm=None
            for v,w in expansion(t).items():
                tf=r["terms"].get(v,0)
                if tf:
                    score=w*(tf/(tf+2))*math.log(1+(n-df[v]+.5)/(df[v]+.5))
                    if score>best:best=score;bestterm=v
            if bestterm:matched.append({"query":t,"matched":bestterm})
            parts.append(best)
        lexical=sum(parts)/max(1,len(query))
        col=color_score(r["palette"],target) if target else None
        sim=palette_similarity(r["palette"],ref) if ref else None
        if a.require_color and (col is None or col<.30):rejected["no_measured_color_match"]+=1;continue
        sem=None
        if vector is not None:
            v=vectors.get(r["key"],{}).get("vector")
            if v is None or len(v)!=len(vector):raise ValueError("embedding missing or dimension mismatch")
            sem=max(0,sum(x*y for x,y in zip(v,vector)))
        if not matched and (col is None or col<.20) and (sim is None or sim<.35) and (sem is None or sem<.35):continue
        # Ranking is relative, not probability. Unknown optional evidence contributes zero.
        exact_name=2.0 if query and query==list(dict.fromkeys(tokens(r["name"]))) else 0.0
        score=lexical+exact_name+(col or 0)*a.color_weight+(sim or 0)*a.reference_weight+(sem or 0)*a.semantic_weight
        positive={f:sorted(set(tokens(s))&{x["matched"] for x in matched}) for f,w,s in r["fields"]}
        out={k:r[k] for k in ("key","kind","package","name","path","identity_type","source_sha256","gateway_status","evidence")};out.update({k:r.get(k) for k in ("guid","local_id","meta_sha256","technical_snapshot","loop","candidate")})
        out.update(score=round(score,6),components={"lexical":round(lexical,6),"exact_name_bonus":exact_name,"source_color":col,"source_palette_similarity":sim,"text_embedding_cosine":sem},matches=matched,matched_fields={k:v for k,v in positive.items() if v},
                   eligibility="candidate_only_not_live_validated" if r["candidate"] else "reference_only_not_for_binding")
        hits.append(out)
    hits.sort(key=lambda r:(-r["score"],r["key"]))
    return {"schema_version":5,"index_fingerprint":index["fingerprint"],"query":a.query,"template":a.template or "","role":a.role or "",
        "context":a.context,"filters":{"package":a.package,"kind":a.kind,"platform":a.platform,"dimension":a.dimension,"loop":a.loop,"color":a.color,"require_color":a.require_color},
        "status":"candidates" if hits else "no_match","candidate_count":len(hits),"rejected":dict(rejected),"results":hits[:a.limit]}
def main():
    p=argparse.ArgumentParser();p.add_argument("command",choices=["build","search","embed"]);p.add_argument("--root",type=Path,default=Path(__file__).resolve().parents[2])
    p.add_argument("--query",default="");p.add_argument("--package",choices=["all","gui_kit","epic_toon_fx","allin1","recipes"],default="all")
    p.add_argument("--kind",choices=["all","sprite","preview_reference","prefab","vfx_prefab","shader_keyword","recipe_shader","recipe_vfx","recipe_ui","recipe_cross"],default="all")
    p.add_argument("--context",choices=["all","ui","world","vfx"],default="all");p.add_argument("--platform");p.add_argument("--dimension",choices=["2D","3D"]);p.add_argument("--loop",choices=["any","yes","no"],default="any")
    p.add_argument("--template");p.add_argument("--role");p.add_argument("--limit",type=int,default=12);p.add_argument("--include-reference",action="store_true")
    p.add_argument("--color");p.add_argument("--require-color",action="store_true");p.add_argument("--reference",type=Path)
    p.add_argument("--color-weight",type=float,default=1.5);p.add_argument("--reference-weight",type=float,default=2);p.add_argument("--semantic-weight",type=float,default=3)
    p.add_argument("--provider",choices=["ollama","openai-compatible"],default="ollama");p.add_argument("--endpoint",default="http://127.0.0.1:11434");p.add_argument("--model");p.add_argument("--api-key-env");p.add_argument("--allow-remote",action="store_true");p.add_argument("--timeout",type=float,default=120);p.add_argument("--batch-size",type=int,default=16);p.add_argument("--force",action="store_true")
    a=p.parse_args()
    if not 1<=a.limit<=100 or not 1<=a.batch_size<=64 or a.timeout<=0 or bool(a.template)!=bool(a.role) or any(not math.isfinite(x) or x<0 for x in (a.color_weight,a.reference_weight,a.semantic_weight)):p.error("invalid limits, weights or role pair")
    root=a.root.resolve();idx=build_index(root)
    dest=root/RETRIEVAL
    if a.command=="build":
        atomic_json(dest/"index.json",idx);result={k:idx[k] for k in ("counts","fingerprint","skipped","manifest_sha256")}
    elif a.command=="embed":result=embedding_store(root,idx,a)
    else:
        result=rank(idx,a,root)
        atomic_json(dest/"last_search.json",result)
    print(json.dumps(result,ensure_ascii=False,indent=2))
if __name__=="__main__":main()
