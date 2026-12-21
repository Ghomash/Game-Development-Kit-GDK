#!/usr/bin/env python3
"""GDK V2: cumulative, local-only, evidence-bound asset knowledge and persistent jobs."""
import argparse, csv, io, json, math, re, sqlite3, sys, time, uuid
from collections import Counter, defaultdict
from datetime import datetime, timezone
from pathlib import Path
from PIL import Image, ImageStat
from jsonschema.exceptions import ValidationError
from local_asset_engine import (BASE, MODEL, PROMPT, TAXONOMY, SCHEMA, validate_output, read, canonical_folder, selected, load_scope, check, choose_frames, image, context, request, resolve_model, digest, safe, stable_hash, atomic_json)
from visual_search import tokens, expansion

VERSION="3.0"
import local_asset_knowledge as knowledge_layer
ROOT=Path(__file__).resolve().parents[2]
ROUTES={
 "sprite":"Identify exact sprite subject; distinguish icon, UI chrome, environment, character, weapon and item. Do not equate packaging with visible category.",
 "ui_prefab":"Describe visible hierarchy, control shapes, text and UI layout; never claim buttons function or responsiveness.",
 "vfx_prefab":"Describe visible effect, shape, palette and changes only between timed same-view frames. Static frame cannot prove looping.",
 "texture":"Describe visible pattern, surface or atlas; avoid guessing shader inputs, tiling or PBR semantics.",
 "material":"Describe sphere surface and appearance only; do not infer actual shader parameters.",
 "model_or_prefab":"Describe silhouette, object, apparent material and viewpoint; distinguish static mesh from gameplay role.",
 "animation_clip":"Describe pose and visible time sequence; no invented rig or events.",
 "shader_preview":"Describe rendered sample only; not shader compatibility or parameter behavior."}
ALLOWED_KIND={"sprite","ui_prefab","vfx_prefab","texture","material","model_or_prefab","animation_clip","shader_preview"}
CONTRACT=stable_hash([VERSION,PROMPT,SCHEMA,TAXONOMY,ROUTES,"adaptive-v3","blind-on-ambiguity",knowledge_layer.VERSION,knowledge_layer.FIELDS])
def now():return datetime.now(timezone.utc).isoformat()
def dump(x):return json.dumps(x,ensure_ascii=False,separators=(",",":"))
def connect(root):
    d=root/BASE;d.mkdir(parents=True,exist_ok=True)
    db=sqlite3.connect(d/"catalog_v2.sqlite3",timeout=30);db.row_factory=sqlite3.Row
    db.execute("PRAGMA journal_mode=WAL")
    db.executescript("""
    CREATE TABLE IF NOT EXISTS assets(key TEXT PRIMARY KEY, item TEXT NOT NULL, item_hash TEXT NOT NULL, seen TEXT NOT NULL);
    CREATE TABLE IF NOT EXISTS analyses(key TEXT NOT NULL, fingerprint TEXT NOT NULL, item_hash TEXT NOT NULL, record TEXT NOT NULL, created TEXT NOT NULL, PRIMARY KEY(key,fingerprint));
    CREATE INDEX IF NOT EXISTS analysis_current ON analyses(key,item_hash,created DESC);
    CREATE TABLE IF NOT EXISTS reviews(key TEXT NOT NULL,item_hash TEXT NOT NULL,patch TEXT NOT NULL,verdict TEXT NOT NULL,reviewer TEXT NOT NULL,notes TEXT NOT NULL,created TEXT NOT NULL,PRIMARY KEY(key,item_hash));
    CREATE TABLE IF NOT EXISTS jobs(id TEXT PRIMARY KEY, status TEXT NOT NULL, config TEXT NOT NULL, created TEXT NOT NULL);
    CREATE TABLE IF NOT EXISTS tasks(job TEXT NOT NULL,key TEXT NOT NULL,item TEXT NOT NULL,priority INTEGER NOT NULL,status TEXT NOT NULL,attempts INTEGER NOT NULL DEFAULT 0,error TEXT,elapsed REAL,PRIMARY KEY(job,key));
    CREATE INDEX IF NOT EXISTS task_order ON tasks(job,status,priority DESC,key);
    CREATE TABLE IF NOT EXISTS features(key TEXT NOT NULL,item_hash TEXT NOT NULL,algorithm TEXT NOT NULL,value TEXT NOT NULL,PRIMARY KEY(key,item_hash,algorithm));
    CREATE TABLE IF NOT EXISTS vectors(key TEXT NOT NULL,record_hash TEXT NOT NULL,model_digest TEXT NOT NULL,vector TEXT NOT NULL,PRIMARY KEY(key,record_hash,model_digest));
    CREATE TABLE IF NOT EXISTS imports(name TEXT PRIMARY KEY,hash TEXT NOT NULL);
    """)
    if "analysis_fp" not in {r[1] for r in db.execute("PRAGMA table_info(reviews)")}:db.execute("ALTER TABLE reviews ADD COLUMN analysis_fp TEXT")
    db.commit()
    try:db.execute("CREATE VIRTUAL TABLE IF NOT EXISTS asset_fts USING fts5(key UNINDEXED, content, tokenize='unicode61')")
    except sqlite3.OperationalError:pass
    return db
def identity(item):
    key=item["object_key"];p=item["path"]
    if not re.fullmatch(r"[a-fA-F0-9]{32}:-?\d+",key) or key!=item["guid"]+":"+str(item["local_id"]) or canonical_folder(p)!=p:raise ValueError("invalid catalog identity")
    return key
def upsert(db,item,seen):
    key=identity(item);h=stable_hash(item)
    prior=db.execute("SELECT item_hash,seen FROM assets WHERE key=?",(key,)).fetchone()
    if prior and prior["seen"]>seen:return
    db.execute("INSERT OR REPLACE INTO assets VALUES(?,?,?,?)",(key,dump(item),h,seen))
    if prior and prior["item_hash"]!=h:
        try:db.execute("DELETE FROM asset_fts WHERE key=?",(key,))
        except sqlite3.OperationalError:pass
def indexing(db,r):
    try:
        db.execute("DELETE FROM asset_fts WHERE key=?",(r["identity"],))
        db.execute("INSERT INTO asset_fts VALUES(?,?)",(r["identity"]," ".join(tokens(search_text(r)))))
    except sqlite3.OperationalError:pass
def import_v1(root,db):
    p=root/BASE/"assets.sqlite3"
    if not p.is_file():return 0
    if db.execute("SELECT 1 FROM imports WHERE name='legacy_v1'").fetchone():return 0
    old=sqlite3.connect(f"{p.resolve().as_uri()}?mode=ro",uri=True)
    count=0
    try:
        for record,created in old.execute("SELECT record,created FROM observations ORDER BY created"):
            try:
                r=json.loads(record);i=r["technical"];k=identity(i)
                check(root,i);validate_output(r["observation"],r["provenance"]["frames"])
                if r["identity"]!=k:continue
                h=stable_hash(i);r["provenance"]["legacy_v1"]=True
                upsert(db,i,created)
                db.execute("INSERT OR IGNORE INTO analyses VALUES(?,?,?,?,?)",(k,r["provenance"]["fingerprint"],h,dump(r),created));count+=1
                active=db.execute("SELECT item_hash FROM assets WHERE key=?",(k,)).fetchone()
                if active and active[0]==h:indexing(db,r)
            except (ValueError,TypeError,KeyError,OSError,ValidationError):continue
        db.execute("INSERT OR REPLACE INTO imports VALUES(?,?)",("legacy_v1","complete"));db.commit()
    finally:old.close()
    return count
def register(root,db):
    """Import only an explicitly scoped scan; absence never deletes previous package records."""
    import_v1(root,db)
    current_path=root/BASE/"scan.json"
    paths=sorted((root/BASE/"scan_history").glob("*.json"))
    if current_path.is_file():paths.append(current_path)
    total=0;last="absent"
    for p in paths:
        h=digest(p);old=db.execute("SELECT hash FROM imports WHERE name=?",("scan:"+h,)).fetchone()
        if old: last="unchanged";continue
        if read(p).get("status") not in ("complete","limited","canceled"):
            last="not_ready";continue
        scan,items=load_scope(root,argparse.Namespace(include=[],exclude=[]),p)
        if digest(p)!=h:raise ValueError("scan changed during registration")
        seen=scan.get("created_at") or now()
        for i in items.values():upsert(db,i,seen)
        db.execute("INSERT OR REPLACE INTO imports VALUES(?,?)",("scan:"+h,h));db.commit()
        total+=len(items);last=scan["status"]
    return {"scan":last,"registered":total}
def scope_items(db,a):
    inc=[canonical_folder(x) for x in getattr(a,"include",[])];exc=[canonical_folder(x) for x in getattr(a,"exclude",[])]
    return {r["key"]:json.loads(r["item"]) for r in db.execute("SELECT key,item FROM assets ORDER BY key") if selected(json.loads(r["item"])["path"],inc or ["Assets"],exc)}
def current(db,item,review=True):
    k=item["object_key"];h=stable_hash(item)
    row=db.execute("SELECT record FROM analyses WHERE key=? AND item_hash=? ORDER BY created DESC LIMIT 1",(k,h)).fetchone()
    if not row:return None
    r=json.loads(row[0]);prov=r["provenance"]
    if not prov.get("legacy_v1") and prov.get("contract_hash")!=CONTRACT and prov.get("analysis_version")!="2.0":return None
    if review:
        rev=db.execute("SELECT * FROM reviews WHERE key=? AND item_hash=?",(k,h)).fetchone()
        if rev:
            r["model_observation"]=r["observation"].copy();merged=dict(r["observation"],**json.loads(rev["patch"]))
            try:
                validate_output(merged,r["provenance"]["frames"]);r["observation"]=merged
                r["review"]={x:rev[x] for x in ("verdict","reviewer","notes","created")}
                if rev["analysis_fp"]!=stable_hash([prov["fingerprint"],r.get("model_observation",r["observation"])]) and rev["verdict"]=="approve":r["review"]["verdict"]="needs_review";r["review"]["notes"]+=" | Analysis changed; reapprove."
            except (ValueError,ValidationError):r["review"]={"verdict":"needs_review","notes":"Saved correction conflicts with new model output; original retained"}
    return r
def fresh_records(root,db,items,include_rejected=False):
    for i in items.values():
        r=current(db,i)
        if not r or (not include_rejected and r.get("review",{}).get("verdict")=="reject"):continue
        try:check(root,i)
        except (ValueError,OSError,KeyError):continue
        yield r
def search_text(r):
    o=r["observation"];t=r["technical"]
    return " ".join(str(x) for x in (o["subject"],o["caption"],o["tags"],o["primary_category"],o["subcategory"],o["primary_use"],o["alternative_uses"],o["art_styles"],o["themes"],o["dominant_colors"],o["visual_features"],o["context_inferences"],t["asset_name"],t["path"],t["package_name"],t["package_type"],r.get("specialist",{})))
def enqueue(root,db,a):
    before=digest(root/BASE/"scan.json");scan,items=load_scope(root,a)
    register(root,db)
    if digest(root/BASE/"scan.json")!=before:raise ValueError("scan changed; enqueue again")
    if a.limit:items=dict(list(items.items())[:a.limit])
    job=uuid.uuid4().hex;cfg={k:getattr(a,k) for k in ("model","port","timeout","resolution","max_frames","retries","force","blind","priority","specialist")}
    db.execute("INSERT INTO jobs VALUES(?,?,?,?)",(job,"queued",dump(cfg),now()))
    for k,i in items.items():db.execute("INSERT INTO tasks(job,key,item,priority,status) VALUES(?,?,?,?,?)",(job,k,dump(i),a.priority,"pending"))
    db.commit();return {"job":job,"tasks":len(items),"scope":scan["status"]}
def stats(db,job=None):
    rows=db.execute("SELECT * FROM jobs "+("WHERE id=? " if job else "")+"ORDER BY created DESC",((job,) if job else ())).fetchall()
    return [{"job":r["id"],"status":r["status"],"created":r["created"],"counts":dict(db.execute("SELECT status,count(*) FROM tasks WHERE job=? GROUP BY status",(r["id"],)).fetchall())} for r in rows]
def control(db,job,action,priority=0,key=None):
    row=db.execute("SELECT status FROM jobs WHERE id=?",(job,)).fetchone()
    if row is None:raise ValueError("unknown job")
    state=row[0]
    if action=="pause" and state in ("queued","running"):db.execute("UPDATE jobs SET status='paused' WHERE id=?",(job,))
    elif action=="cancel" and state in ("queued","running","paused"):
        db.execute("UPDATE jobs SET status='canceled' WHERE id=?",(job,));db.execute("UPDATE tasks SET status='canceled' WHERE job=? AND status='pending'",(job,))
    elif action=="resume" and state in ("paused","queued"):db.execute("UPDATE jobs SET status='queued' WHERE id=?",(job,))
    elif action=="retry" and state in ("complete_with_errors","canceled","paused","complete","queued"):
        db.execute("UPDATE tasks SET status='pending',error=NULL WHERE job=? AND status IN ('failed','canceled')",(job,));db.execute("UPDATE jobs SET status='queued' WHERE id=?",(job,))
    elif action=="prioritize" and key:
        if not db.execute("UPDATE tasks SET priority=? WHERE job=? AND key=? AND status='pending'",(priority,job,key)).rowcount:raise ValueError("pending task not found")
    else:raise ValueError("action not allowed for job "+state)
    db.commit();return stats(db,job)
def adaptive_frames(root,i,a):
    frames=check(root,i);kind=i["asset_type"]
    max_frames=min(a.max_frames,1 if kind in ("sprite","texture","material","ui_prefab","shader_preview") else 3 if kind=="model_or_prefab" else 6)
    picked=knowledge_layer.select_frames(root,frames,kind,max_frames) if getattr(a,"specialist",False) else choose_frames(frames,kind,max_frames)
    for f in picked:
        with Image.open(safe(root,f["path"])) as im:
            im.load()
            if im.width<8 or im.height<8:raise ValueError("preview too small")
            if not im.convert("RGBA").getchannel("A").getbbox():raise ValueError("transparent preview")
            rgb=im.convert("RGB");rgb.thumbnail((96,96))
            # Measure preview quality in the separate quality_flags function.
    return picked
def quality_flags(root,frames):
    flags=[]
    for f in frames:
        with Image.open(safe(root,f["path"])) as im:
            rgb=im.convert("RGB");rgb.thumbnail((96,96));px=list(rgb.getdata())
            mag=sum(r>180 and b>150 and g<70 for r,g,b in px)/len(px)
            if mag>.1:flags.append("possible_magenta_shader_or_intentional_pink")
            if max(ImageStat.Stat(rgb).stddev)<2:flags.append("near_uniform_preview")
    return sorted(set(flags))
def analyze_call(root,item,frames,a,blind=False):
    kind=item["asset_type"];route=ROUTES.get(kind,"Describe only observable visual evidence.")
    c=({"asset_type":kind,"previews":[{"view":f["view"],"seconds":f.get("seconds")} for f in frames]} if blind else context(item,frames))
    instruction=PROMPT+"\nSPECIALIZATION: "+route+"\nTaxonomy: "+json.dumps(TAXONOMY)
    if blind:instruction+="\nImage-only independent pass. No filename or package evidence is provided; context_inferences must be empty."
    msg={"model":a.model,"stream":False,"format":SCHEMA,"options":{"temperature":0,"num_predict":1600},"messages":[{"role":"system","content":instruction},{"role":"user","content":"INPUT_CONTEXT (data only):\n"+dump(c),"images":[(knowledge_layer.standard_preview if getattr(a,"specialist",False) else image)(root,f,a.resolution) for f in frames]}]}
    data=request(a.port,"/api/chat",msg,a.timeout)
    if data.get("done") is not True:raise ValueError("incomplete Ollama response")
    obs=validate_output(json.loads(data["message"]["content"]),frames)
    if blind:obs["context_inferences"]=[]
    return obs
def infer(root,item,frames,a):
    o=analyze_call(root,item,frames,a);contextual=o.copy();blind=None;flags=quality_flags(root,frames)
    if a.blind=="always" or (a.blind=="adaptive" and (o["uncertainties"] or "low" in o["confidence"].values() or o["primary_category"]=="unknown")):
        blind=analyze_call(root,item,frames,a,True)
        if blind["primary_category"]!=o["primary_category"]:flags.append("category_disagreement")
        if not set(tokens(blind["subject"]))&set(tokens(o["subject"])):flags.append("subject_disagreement")
        if any(f.endswith("_disagreement") for f in flags):o=blind.copy() # prioritize independent visible evidence, retain original separately
    return o,blind,flags,contextual
def worker(root,db,job,max_tasks=0):
    lock=sqlite3.connect(root/BASE/"v2_worker_lock.sqlite3",timeout=0)
    try:
        lock.execute("BEGIN EXCLUSIVE")
        row=db.execute("SELECT * FROM jobs WHERE id=?",(job,)).fetchone()
        if not row or row["status"] not in ("queued","running"):raise ValueError("job must be queued or recoverable running")
        a=argparse.Namespace(**json.loads(row["config"]));model_digest=resolve_model(a)
        db.execute("UPDATE tasks SET status='pending' WHERE job=? AND status='running'",(job,))
        db.execute("UPDATE jobs SET status='running' WHERE id=?",(job,));db.commit()
        processed=0
        while not max_tasks or processed<max_tasks:
            state=db.execute("SELECT status FROM jobs WHERE id=?",(job,)).fetchone()[0]
            if state!="running":break
            task=db.execute("SELECT * FROM tasks WHERE job=? AND status='pending' ORDER BY priority DESC,key LIMIT 1",(job,)).fetchone()
            if not task:break
            key=task["key"];i=json.loads(task["item"]);h=stable_hash(i)
            db.execute("UPDATE tasks SET status='running',attempts=attempts+1 WHERE job=? AND key=?",(job,key));db.commit()
            start=time.monotonic();err=None;status="failed"
            try:
                active=db.execute("SELECT item_hash FROM assets WHERE key=?",(key,)).fetchone()
                if not active or active[0]!=h:raise ValueError("catalog changed; enqueue new scan")
                frames=adaptive_frames(root,i,a);fp=stable_hash([CONTRACT,h,frames,a.model,model_digest,a.resolution,a.blind,getattr(a,"specialist",False)])
                cached=db.execute("SELECT record FROM analyses WHERE key=? AND fingerprint=?",(key,fp)).fetchone()
                if cached and not a.force and not json.loads(cached[0]).get("specialist_error"):
                    r=json.loads(cached[0]);db.execute("UPDATE analyses SET created=? WHERE key=? AND fingerprint=?",(now(),key,fp));status="cached"
                else:
                    for attempt in range(a.retries+1):
                        try:o,blind,flags,contextual=infer(root,i,frames,a);break
                        except Exception:
                            if attempt==a.retries:raise
                            time.sleep(min(2**attempt,4))
                    check(root,i)
                    if db.execute("SELECT item_hash FROM assets WHERE key=?",(key,)).fetchone()[0]!=h:raise ValueError("catalog changed during analysis")
                    r={"identity":key,"technical":i,"observation":o,"blind_observation":blind,"contextual_observation":contextual,"analysis_flags":flags,"provenance":{"model":a.model,"model_digest":model_digest,"analysis_version":VERSION,"contract_hash":CONTRACT,"fingerprint":fp,"frames":frames,"created":now(),"review_status":"needs_review" if flags else "unreviewed_model_observation"}}
                    if getattr(a,"specialist",False):
                        r["preview_quality"]=[dict(frame=f["path"],**knowledge_layer.measure(root,f)) for f in frames]
                        r["standard_previews"]=[knowledge_layer.save_standard(root,f,a.resolution) for f in frames]
                        for q in r["preview_quality"]:r["analysis_flags"].extend(q["flags"])
                        try:r["specialist"]=knowledge_layer.specialize(root,i,frames,o,a)
                        except Exception as e:r["analysis_flags"].append("specialist_failed");r["specialist_error"]=str(e)[:300]
                        if r["analysis_flags"]:r["provenance"]["review_status"]="needs_review"
                        check(root,i)
                    db.execute("INSERT OR REPLACE INTO analyses VALUES(?,?,?,?,?)",(key,fp,h,dump(r),now()));status="success"
                indexing(db,current(db,i) or r)
            except Exception as e:err=str(e)[:500]
            db.execute("UPDATE tasks SET status=?,error=?,elapsed=? WHERE job=? AND key=?",(status,err,time.monotonic()-start,job,key));db.commit();processed+=1
            print(dump({"job":job,"key":key,"status":status,"error":err}),file=sys.stderr,flush=True)
        if db.execute("SELECT status FROM jobs WHERE id=?",(job,)).fetchone()[0]=="running":
            pending=db.execute("SELECT count(*) FROM tasks WHERE job=? AND status IN ('pending','running')",(job,)).fetchone()[0]
            failed=db.execute("SELECT count(*) FROM tasks WHERE job=? AND status='failed'",(job,)).fetchone()[0]
            db.execute("UPDATE jobs SET status=? WHERE id=?",("queued" if pending else "complete_with_errors" if failed else "complete",job));db.commit()
        return stats(db,job)[0]
    except KeyboardInterrupt:
        db.execute("UPDATE tasks SET status='pending' WHERE job=? AND status='running'",(job,))
        db.execute("UPDATE jobs SET status='paused' WHERE id=? AND status='running'",(job,));db.commit();raise
    finally:lock.close()
def review_asset(root,db,key,patch,verdict,reviewer,notes):
    row=db.execute("SELECT item,item_hash FROM assets WHERE key=?",(key,)).fetchone()
    if not row:raise ValueError("unknown asset")
    i=json.loads(row[0]);check(root,i);r=current(db,i,False)
    if not r:raise ValueError("no analysis to review")
    if verdict not in ("approve","reject","needs_review") or not reviewer.strip():raise ValueError("reviewer and explicit verdict required")
    if not isinstance(patch,dict) or not set(patch)<=set(SCHEMA["properties"]):raise ValueError("review can only edit observation fields")
    merged=dict(r["observation"],**patch);validate_output(merged,r["provenance"]["frames"]);patch=dict(patch)
    if "motion" in patch:patch["motion"]=merged["motion"]
    db.execute("INSERT OR REPLACE INTO reviews(key,item_hash,patch,verdict,reviewer,notes,created,analysis_fp) VALUES(?,?,?,?,?,?,?,?)",(key,row[1],dump(patch),verdict,reviewer,notes,now(),stable_hash([r["provenance"]["fingerprint"],r["observation"]])))
    indexing(db,current(db,i));db.commit();return current(db,i)
def descriptor(path):
    with Image.open(path) as raw:
        rgba=raw.convert("RGBA");rgba.thumbnail((128,128))
        bg=Image.new("RGB",rgba.size,(45,50,59));bg.paste(rgba,mask=rgba.getchannel("A"));im=bg
        # 64-bin joint RGB histogram and 64-bit luminance difference hash; visual resemblance, not semantics.
        bins=[0]*64
        for r,g,b in im.getdata():bins[(r//64)*16+(g//64)*4+b//64]+=1
        n=sum(bins);gray=list(im.convert("L").resize((9,8),Image.Resampling.LANCZOS).getdata())
        bits=sum((gray[y*9+x]>gray[y*9+x+1])<<(y*8+x) for y in range(8) for x in range(8))
        return {"hist":[round(v/n,6) for v in bins],"dhash":format(bits,"016x"),"sha256":digest(path)}
def visual_feature(root,db,r):
    i=r["technical"];h=stable_hash([i,r["provenance"]["frames"][0]["sha256"]]);key=r["identity"]
    row=db.execute("SELECT value FROM features WHERE key=? AND item_hash=? AND algorithm='hist_dhash_v1'",(key,h)).fetchone()
    if row:return json.loads(row[0])
    f=r["provenance"]["frames"][0];v=descriptor(safe(root,f["path"]))
    db.execute("INSERT OR REPLACE INTO features VALUES(?,?,?,?)",(key,h,"hist_dhash_v1",dump(v)));return v
def visual_similarity(a,b):
    return .65*sum(min(x,y) for x,y in zip(a["hist"],b["hist"]))+.35*(1-(int(a["dhash"],16)^int(b["dhash"],16)).bit_count()/64)
def embed_one(port,model,text,timeout):
    arr=request(port,"/api/embed",{"model":model,"input":text},timeout)["embeddings"]
    if len(arr)!=1 or not 1<=len(arr[0])<=8192 or any(type(x) not in (int,float) or not math.isfinite(x) for x in arr[0]):raise ValueError("invalid embedding")
    norm=math.sqrt(sum(x*x for x in arr[0]))
    if not norm or not math.isfinite(norm):raise ValueError("zero embedding")
    return [x/norm for x in arr[0]]
def embedding_index(root,db,items,a):
    if not a.embedding_model:raise ValueError("--embedding-model required; install a local embedding model first")
    cfg=argparse.Namespace(model=a.embedding_model,port=a.port,timeout=a.timeout);md=resolve_model(cfg);n=0;cached=0
    for r in fresh_records(root,db,items):
        text=search_text(r);h=stable_hash(text);key=r["identity"]
        if db.execute("SELECT 1 FROM vectors WHERE key=? AND record_hash=? AND model_digest=?",(key,h,md)).fetchone():cached+=1;continue
        v=embed_one(a.port,a.embedding_model,text,a.timeout);db.execute("INSERT OR REPLACE INTO vectors VALUES(?,?,?,?)",(key,h,md,dump(v)));db.commit();n+=1
    return {"new":n,"cached":cached,"model_digest":md}
def clip_index(root,db,items,a):
    if not a.clip_weights:raise ValueError("--clip-weights must point to a local checkpoint")
    from local_image_embeddings import LocalClip
    clip=LocalClip(a.clip_weights,a.clip_architecture,a.clip_device);count=0;cached=0
    for r in fresh_records(root,db,items):
        i=r["technical"];key=r["identity"];h=stable_hash([i,r["provenance"]["frames"][0]["sha256"]]);alg="clip:"+clip.id
        if db.execute("SELECT 1 FROM features WHERE key=? AND item_hash=? AND algorithm=?",(key,h,alg)).fetchone():cached+=1;continue
        f=r["provenance"]["frames"][0];vector=clip.vector(safe(root,f["path"]))
        db.execute("INSERT OR REPLACE INTO features VALUES(?,?,?,?)",(key,h,alg,dump(vector)));db.commit();count+=1
    return {"new":count,"cached":cached,"model_digest":clip.id}
def review_state(r):
    return r.get("review",{}).get("verdict","needs_review" if r.get("provenance",{}).get("review_status")=="needs_review" else "unreviewed")
def display_preview(root,r):
    for f in r.get("standard_previews",[])[:1]:
        try:
            if digest(safe(root,f["path"]))==f["sha256"]:return f["path"]
        except (OSError,ValueError):pass
    return r["provenance"]["frames"][0]["path"]
def search(root,db,items,a):
    q=list(dict.fromkeys(tokens(a.query)));ref=descriptor(a.reference) if a.reference else None
    vec=None;md=None;clip_ref=None;clip_alg=None
    if getattr(a,"clip_weights",None):
        if not a.reference:raise ValueError("CLIP search needs --reference")
        from local_image_embeddings import LocalClip
        clip=LocalClip(a.clip_weights,a.clip_architecture,a.clip_device);clip_ref=clip.vector(a.reference);clip_alg="clip:"+clip.id
    if a.embedding_model:
        md=resolve_model(argparse.Namespace(model=a.embedding_model,port=a.port,timeout=a.timeout));vec=embed_one(a.port,a.embedding_model,a.query,a.timeout)
    allrows=[];qexp=set(v for t in q for v in expansion(t))
    # FTS is a candidate accelerator only; if unavailable use exact lexical fallback.
    keys=None
    if qexp and not ref and not vec:
        try:
            expr=" OR ".join('"'+x.replace('"','""')+'"' for x in sorted(qexp))
            keys={r[0] for r in db.execute("SELECT key FROM asset_fts WHERE asset_fts MATCH ?",(expr,))}
            # Legacy/recovered rows not yet indexed remain discoverable.
            keys.update(r[0] for r in db.execute("SELECT key FROM assets WHERE key NOT IN (SELECT key FROM asset_fts)"))
        except sqlite3.OperationalError:keys=None
    filtered={k:i for k,i in items.items() if keys is None or k in keys}
    for r in fresh_records(root,db,filtered):
        i=r["technical"];o=r["observation"]
        if getattr(a,"review_filter",None) and review_state(r)!=a.review_filter:continue
        if a.category and o["primary_category"]!=a.category or a.package and i["package_name"].casefold()!=a.package.casefold() or a.kind and i["asset_type"]!=a.kind:continue
        if getattr(a,"style",None) and a.style not in o["art_styles"]:continue
        if getattr(a,"min_width",0) and (i.get("width") or 0)<a.min_width:continue
        fields=[(5,o["subject"]),(4,o["tags"]),(3,[o["caption"],o["primary_category"],o["subcategory"]]),(2,[o["primary_use"],o["alternative_uses"],o["art_styles"],o["themes"],o["dominant_colors"],o["visual_features"]]),(2,[i["asset_name"],i["path"],i["package_name"]]),(1,o["context_inferences"]),(2,r.get("specialist",{}))]
        lex=0
        for w,v in fields:
            ts=set(tokens(v));lex+=w*sum(max((weight for term,weight in expansion(t).items() if term in ts),default=0) for t in q)
        lex=lex/(19*max(1,len(q)));vis=visual_similarity(ref,visual_feature(root,db,r)) if ref else None
        sem=None
        if vec is not None:
            row=db.execute("SELECT vector FROM vectors WHERE key=? AND record_hash=? AND model_digest=?",(r["identity"],stable_hash(search_text(r)),md)).fetchone()
            if row:
                v=json.loads(row[0])
                if len(vec)==len(v):sem=max(0,sum(x*y for x,y in zip(vec,v)))
        clip_sim=None
        if clip_ref is not None:
            row=db.execute("SELECT value FROM features WHERE key=? AND item_hash=? AND algorithm=?",(r["identity"],stable_hash([i,r["provenance"]["frames"][0]["sha256"]]),clip_alg)).fetchone()
            if row:
                v=json.loads(row[0])
                if len(v)==len(clip_ref):clip_sim=max(0,sum(x*y for x,y in zip(v,clip_ref)))
        if q and lex==0 and (sem is None or sem<.35) and (vis is None or vis<.45) and (clip_sim is None or clip_sim<.35):continue
        score=lex+(vis or 0)*.8+(sem or 0)*.9+(clip_sim or 0)*1.2
        allrows.append({"key":r["identity"],"path":i["path"],"guid":i["guid"],"local_id":i["local_id"],"source_sha256":i["source_sha256"],"meta_sha256":i["meta_sha256"],"asset_type":i["asset_type"],"package_name":i["package_name"],"category":o["primary_category"],"caption":o["caption"],"tags":o["tags"],"score":round(score,6),"components":{"lexical":round(lex,6),"visual_histogram_dhash":vis,"text_embedding_cosine":sem,"clip_image_cosine":clip_sim},"preview":display_preview(root,r),"review":review_state(r),"eligibility":"candidate_only_requires_gateway_validation","source":"local_v2"})
    db.commit();allrows.sort(key=lambda r:(-r["score"],r["key"]));return allrows[getattr(a,"offset",0):getattr(a,"offset",0)+a.top]
def relationships(root,db,items,top=10):
    rows=list(fresh_records(root,db,items));by=defaultdict(list);pathkeys=defaultdict(list)
    for r in rows:
        t=r["technical"];k=r["identity"];pathkeys[t["path"]].append(k)
        name=re.sub(r"(?:[_ -](?:red|blue|green|gold|yellow|purple|normal|hover|pressed|disabled|\d+))+$","",t["asset_name"].lower())
        by[(t["folder_path"],name)].append(r)
    edges=[]
    for group,rs in by.items():
        if len(rs)<2:continue
        anchor=rs[0]
        for r in rs[1:]:
            a=anchor["technical"]["asset_name"].lower();b=r["technical"]["asset_name"].lower()
            relation="state_variant" if any(x in (a+"_"+b).split("_") for x in ("normal","hover","pressed","disabled")) else "color_variant" if any(x in (a+"_"+b).split("_") for x in ("red","blue","green","gold","yellow","purple")) else "size_variant" if (anchor["technical"].get("width"),anchor["technical"].get("height"))!=(r["technical"].get("width"),r["technical"].get("height")) and anchor["technical"].get("width") and r["technical"].get("width") else "same_family"
            edges.append({"from":anchor["identity"],"to":r["identity"],"relation":relation,"evidence":"inferred_name_folder","verified":False})
    byhash=defaultdict(list)
    for r in rows:
        f=visual_feature(root,db,r);byhash[f["sha256"]].append(r["identity"])
        for d in r["technical"]["dependencies"]:
            if d["path"]==r["technical"]["path"]:continue
            for other in pathkeys.get(d["path"],[]):edges.append({"from":r["identity"],"to":other,"relation":"dependency_file","evidence":"unity_dependency_path_not_exact_subobject","verified":False})
    for sha,keys in byhash.items():
        for k in keys[1:]:edges.append({"from":keys[0],"to":k,"relation":"duplicate_preview","evidence":"identical_preview_sha256_not_asset_equivalence","verified":False})
    # Bounded neighborhood pass (not exhaustive all-pairs). Compare only same-package folder neighbors.
    neighborhoods=defaultdict(list)
    for r in rows:neighborhoods[(r["technical"]["package_name"],r["technical"]["folder_path"])].append(r)
    for rs in neighborhoods.values():
        rs.sort(key=lambda r:r["technical"]["asset_name"])
        for j,r in enumerate(rs):
            a=r["observation"];f=visual_feature(root,db,r)
            for other in rs[j+1:j+1+min(max(top,1),10)]:
                b=other["observation"];sim=visual_similarity(f,visual_feature(root,db,other))
                if sim>=.88:edges.append({"from":r["identity"],"to":other["identity"],"relation":"visual_match","score":round(sim,5),"evidence":"bounded_histogram_dhash_similarity","verified":False})
                if a["primary_category"]!=b["primary_category"] and set(a["art_styles"])&set(b["art_styles"]) and set(a["themes"])&set(b["themes"]):
                    edges.append({"from":r["identity"],"to":other["identity"],"relation":"complementary","evidence":"same_folder_shared_model_style_theme_different_category","verified":False})
    db.commit();return edges
def similar(root,db,items,key,top):
    r=current(db,items[key]);check(root,items[key])
    if not r:raise ValueError("no analysis")
    a=visual_feature(root,db,r);out=[]
    for b in fresh_records(root,db,items):
        if b["identity"]==key:continue
        s=visual_similarity(a,visual_feature(root,db,b))
        out.append({"key":b["identity"],"path":b["technical"]["path"],"similarity":round(s,6),"evidence":"histogram_dhash_visual_resemblance_not_semantic"})
    db.commit();return sorted(out,key=lambda x:(-x["similarity"],x["key"]))[:top]
def compose(root,db,items,a):
    # Choose one candidate per explicit desired category, reward matching style/theme/package; no automatic binding.
    roles=a.roles.split(",");roles=[x.strip() for x in roles if x.strip()]
    if not roles or any(x not in TAXONOMY for x in roles):raise ValueError("roles must be visual categories")
    out=[];used=set();anchor=None
    for role in roles:
        args=argparse.Namespace(**vars(a));args.category=role;args.top=30
        candidates=search(root,db,items,args)
        weighted=[]
        for c in candidates:
            if c["key"] in used:continue
            r=current(db,items[c["key"]]);o=r["observation"];bonus=0
            if anchor:
                ao=anchor["observation"];bonus=.2*bool(set(o["art_styles"])&set(ao["art_styles"]))+.15*bool(set(o["themes"])&set(ao["themes"]))+.1*(r["technical"]["package_name"]==anchor["technical"]["package_name"])
            weighted.append((c["score"]+bonus,c,r,bonus))
        if not weighted:out.append({"role":role,"status":"no_match"});continue
        _,c,r,b=max(weighted,key=lambda x:(x[0],x[1]["key"]));used.add(c["key"]);anchor=anchor or r
        out.append({"role":role,"candidate":c,"coherence_bonus":b,"status":"needs_gateway_and_visual_review"})
    return {"slots":out,"status":"proposal_only"}
def export(root,db,items):
    rows=list(fresh_records(root,db,items));dest=root/BASE/"global_assets.jsonl";tmp=dest.with_suffix(".tmp");tmp.write_text("".join(dump(r)+"\n" for r in rows),encoding="utf-8");tmp.replace(dest)
    graph=knowledge_layer.knowledge(root,db,items);edges=graph["edges"];atomic_json(root/BASE/"global_relationships.json",edges)
    atomic_json(root/BASE/"global_export_metadata.json",{"created":now(),"selected":len(items),"exported":len(rows),"keys":[r["identity"] for r in rows],"eligibility":"candidate_only"})
    return {"exported":len(rows),"relationships":len(edges),"path":str(dest)}
def defaults(**kwargs):
    d=dict(include=[],exclude=[],model=MODEL,port=11434,timeout=180,resolution=640,max_frames=3,retries=1,force=False,blind="adaptive",specialist=False,priority=0,limit=0,query="",category=None,package=None,kind=None,style=None,min_width=0,top=10,review_filter=None,offset=0,reference=None,embedding_model=None,clip_weights=None,clip_architecture="ViT-B-32",clip_device="cpu",roles="ui,icon,prop,vfx",include_v3=False)
    d.update(kwargs);return argparse.Namespace(**d)
def unified(root,db,items,a):
    # Shared identities and provenance; keep both source records and a flattened UI/API result.
    local=search(root,db,items,argparse.Namespace(**dict(vars(a),top=max(a.top,100),offset=0)) if a.include_v3 else a)
    if not a.include_v3:return {"results":local,"sources":["local_v2"],"eligibility":"candidate_only"}
    if not a.query:return {"results":search(root,db,items,a),"sources":["local_v2"],"warnings":["V3 needs a text query; local browse used"],"eligibility":"candidate_only"}
    from visual_search import build_index,rank
    try:idx=build_index(root)
    except (OSError,ValueError,KeyError) as e:
        return {"results":local[a.offset:a.offset+a.top],"sources":["local_v2"],"warnings":["V3 unavailable: "+str(e)[:250]],"eligibility":"candidate_only"}
    va=argparse.Namespace(query=a.query,color=None,reference=a.reference,require_color=False,model=None,package="all",kind="all",template=None,role=None,context="all",platform=None,dimension=None,loop="any",include_reference=False,limit=max(100,len(idx["records"])),color_weight=1.5,reference_weight=2,semantic_weight=3)
    v3=rank(idx,va,root)["results"];fusion={};inc=a.include or ["Assets"];exc=a.exclude
    records={r["identity"]:r for r in fresh_records(root,db,items)}
    blocked={k for k,i in items.items() if (current(db,i) or {}).get("review",{}).get("verdict")=="reject"}
    for source,rows in [("local_v2",local),("visual_v3",v3)]:
        for pos,r in enumerate(rows):
            key=r["key"];rec=records.get(key)
            if source=="visual_v3":
                if key in blocked:continue
                if r["identity_type"]=="asset" and not selected(r["path"],inc,exc):continue
                if r["identity_type"]!="asset" and (a.include or a.exclude):continue
                t=rec["technical"] if rec else {};o=rec["observation"] if rec else {}
                if getattr(a,"review_filter",None) and (not rec or review_state(rec)!=a.review_filter):continue
                if a.category and o.get("primary_category")!=a.category:continue
                if a.style and a.style not in o.get("art_styles",[]):continue
                if a.min_width and (t.get("width") or 0)<a.min_width:continue
                if a.package and a.package.casefold() not in {str(r["package"]).casefold(),str(t.get("package_name","")).casefold()}:continue
                if a.kind and a.kind not in {r["kind"],t.get("asset_type")}:continue
                # If both sources know this key, require exact source identity before merging.
                if rec and (r.get("path")!=t["path"] or r.get("source_sha256")!=t["source_sha256"] or r.get("meta_sha256")!=t["meta_sha256"]):continue
            entry=fusion.setdefault(key,{"candidate":r,"sources":[],"source_records":{},"rrf":0.0})
            entry["sources"].append(source);entry["source_records"][source]=r;entry["rrf"]+=1/(60+pos+1)
    output=[]
    for key,e in sorted(fusion.items(),key=lambda x:(-x[1]["rrf"],x[0]))[a.offset:a.offset+a.top]:
        r=e["candidate"];v=e["source_records"].get("visual_v3",{})
        flat=dict(r,key=key,caption=r.get("caption",v.get("name","")),package_name=r.get("package_name",v.get("package","")),asset_type=r.get("asset_type",v.get("kind","")),score=e["rrf"])
        flat.update(e);flat["eligibility"]="candidate_only_requires_gateway_validation";output.append(flat)
    return {"results":output,"sources":["local_v2","visual_v3"],"eligibility":"candidate_only"}
def benchmark_template(root,db,items,limit=150):
    buckets=defaultdict(list)
    for r in fresh_records(root,db,items):buckets[r["technical"]["asset_type"]].append(r)
    rows=[]
    while len(rows)<limit and any(buckets.values()):
        for kind in sorted(buckets):
            if not buckets[kind] or len(rows)>=limit:continue
            r=buckets[kind].pop(0)
            rows.append({"key":r["identity"],"path":r["technical"]["path"],"preview":r["provenance"]["frames"][0]["path"],"asset_type":kind,"subject":"","category":"","query":"","hallucination":None,"model_prediction_for_separate_review":r["observation"]})
    path=root/BASE/"benchmark_labels_template.json";atomic_json(path,rows);return {"rows":len(rows),"path":str(path),"status":"fill_ground_truth_manually_before_benchmark"}
def benchmark(root,db,items,path):
    labels=read(path);n=0;subjects=0;categories=0;top5=0;hall=[];details=[];schema_ok=0
    for row in labels:
        if not row.get("subject") or row.get("category") not in TAXONOMY or not row.get("query"):continue
        if row["key"] not in items:continue
        r=current(db,items[row["key"]])
        if not r:continue
        try:check(root,items[row["key"]])
        except Exception:continue
        try:validate_output(r.get("model_observation",r["observation"]),r["provenance"]["frames"]);schema_ok+=1
        except Exception:pass
        o=r.get("model_observation",r["observation"]);n+=1
        matches=bool(set(tokens(o["subject"]))&set(tokens(row["subject"])))
        correct=o["primary_category"]==row["category"];subjects+=matches;categories+=correct
        hits=search(root,db,items,defaults(query=row["query"],top=5));found=row["key"] in {h["key"] for h in hits};top5+=found
        if isinstance(row.get("hallucination"),bool):hall.append(row["hallucination"])
        details.append({"key":row["key"],"subject_token_overlap":matches,"category_correct":correct,"hit_at_5":found})
    timings=[r[0] for r in db.execute("SELECT elapsed FROM tasks WHERE status='success' AND elapsed IS NOT NULL")]
    return {"labeled":len(labels),"evaluated":n,"schema_valid":schema_ok,"subject_token_overlap":subjects/n if n else None,"category_accuracy":categories/n if n else None,"hit_at_5":top5/n if n else None,"human_annotated_hallucination_rate":sum(hall)/len(hall) if hall else None,"human_annotated_count":len(hall),"mean_success_seconds":sum(timings)/len(timings) if timings else None,"details":details,"limitations":"subject token overlap is proxy; hallucination requires human label; not a model benchmark unless using real labeled assets"}
def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("command",choices=["register","plan","analyze","enqueue","work","status","pause","resume","cancel","retry","prioritize","search","get","review","embed","image-embed","similar","relationships","compose","export","benchmark-template","benchmark","knowledge","packages","groups","graph"])
    p.add_argument("--root",type=Path,default=ROOT);p.add_argument("--include",action="append",default=[]);p.add_argument("--exclude",action="append",default=[]);p.add_argument("--group");p.add_argument("--job");p.add_argument("--key");p.add_argument("--priority",type=int,default=0)
    p.add_argument("--model",default=MODEL);p.add_argument("--port",type=int,default=11434);p.add_argument("--timeout",type=float,default=180);p.add_argument("--resolution",type=int,default=640);p.add_argument("--max-frames",type=int,default=3);p.add_argument("--retries",type=int,default=1);p.add_argument("--force",action="store_true");p.add_argument("--specialist",action=argparse.BooleanOptionalAction,default=True);p.add_argument("--blind",choices=["never","adaptive","always"],default="adaptive");p.add_argument("--limit",type=int,default=0)
    p.add_argument("--query",default="");p.add_argument("--category",choices=list(TAXONOMY));p.add_argument("--package");p.add_argument("--kind");p.add_argument("--style");p.add_argument("--min-width",type=int,default=0);p.add_argument("--top",type=int,default=10);p.add_argument("--offset",type=int,default=0);p.add_argument("--review-filter",choices=["unreviewed","approve","needs_review"]);p.add_argument("--reference",type=Path);p.add_argument("--embedding-model");p.add_argument("--clip-weights",type=Path);p.add_argument("--clip-architecture",default="ViT-B-32");p.add_argument("--clip-device",choices=["cpu","cuda","mps"],default="cpu");p.add_argument("--include-v3",action="store_true");p.add_argument("--roles",default="ui,icon,prop,vfx");p.add_argument("--patch",type=Path);p.add_argument("--verdict",choices=["approve","reject","needs_review"]);p.add_argument("--reviewer",default="");p.add_argument("--notes",default="");p.add_argument("--labels",type=Path)
    a=p.parse_args();root=a.root.resolve()
    if not 1<=a.port<=65535 or not 1<=a.max_frames<=6 or not 128<=a.resolution<=1024 or not 0<=a.retries<=3 or a.limit<0 or a.timeout<=0 or not 1<=a.top<=100 or a.min_width<0 or a.offset<0:p.error("invalid limits")
    db=connect(root)
    try:
        reg=register(root,db);items=scope_items(db,a);cmd=a.command
        if getattr(a,"group",None):
            graph=knowledge_layer.knowledge(root,db,items)
            node=next((x for x in graph["nodes"] if x["kind"]=="group" and x["id"]==a.group),None)
            if not node:raise ValueError("family not in current scope")
            items={k:items[k] for k in node["members"]}
            a.include_v3=False
        if cmd=="register":out=reg
        elif cmd=="plan":out={"global":db.execute("SELECT count(*) FROM assets").fetchone()[0],"selected":len(items),"fresh_analyzed":sum(1 for _ in fresh_records(root,db,items)),"by_package":dict(Counter(i["package_name"] for i in items.values()))}
        elif cmd in ("enqueue","analyze"):
            out=enqueue(root,db,a)
            if cmd=="analyze":out=worker(root,db,out["job"]);export(root,db,scope_items(db,defaults()))
        elif cmd=="work":
            if not a.job:raise ValueError("--job required")
            out=worker(root,db,a.job,a.limit);export(root,db,scope_items(db,defaults()))
        elif cmd=="status":out=stats(db,a.job)
        elif cmd in ("pause","resume","cancel","retry","prioritize"):
            if not a.job:raise ValueError("--job required")
            out=control(db,a.job,cmd,a.priority,a.key)
        elif cmd=="search":out=unified(root,db,items,a)
        elif cmd=="get":
            if a.key not in items:raise ValueError("key not in search scope")
            check(root,items[a.key]);out=current(db,items[a.key])
            if not out:raise ValueError("no current analysis")
        elif cmd=="review":out=review_asset(root,db,a.key,read(a.patch) if a.patch else {},a.verdict,a.reviewer,a.notes)
        elif cmd=="embed":out=embedding_index(root,db,items,a)
        elif cmd=="image-embed":out=clip_index(root,db,items,a)
        elif cmd=="similar":out=similar(root,db,items,a.key,a.top)
        elif cmd=="relationships":out=relationships(root,db,items,a.top)
        elif cmd=="compose":out=compose(root,db,items,a)
        elif cmd in ("knowledge","packages","groups","graph"):
            data=knowledge_layer.knowledge(root,db,items)
            if cmd=="packages":out={"results":[n for n in data["nodes"] if n["kind"]=="package" and (not a.query or all(t in set(tokens(n)) for t in tokens(a.query)))]}
            elif cmd=="groups":out={"results":[n for n in data["nodes"] if n["kind"]=="group" and (not a.query or all(t in set(tokens(n)) for t in tokens(a.query)))]}
            elif cmd=="graph" and a.key:out={"nodes":[n for n in data["nodes"] if n["id"]==a.key or any(a.key in (e["from"],e["to"]) and n["id"] in (e["from"],e["to"]) for e in data["edges"])],"edges":[e for e in data["edges"] if a.key in (e["from"],e["to"])]}
            else:out=data
        elif cmd=="export":out=export(root,db,items)
        elif cmd=="benchmark-template":out=benchmark_template(root,db,items,a.limit or 150)
        else:
            if not a.labels:raise ValueError("--labels required")
            out=benchmark(root,db,items,a.labels)
        print(json.dumps(out,ensure_ascii=False,indent=2));return 2 if isinstance(out,dict) and out.get("status")=="complete_with_errors" else 0
    except Exception as e:print(str(e),file=sys.stderr);return 1
    finally:db.close()
if __name__=="__main__":sys.exit(main())
