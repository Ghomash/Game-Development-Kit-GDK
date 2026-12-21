"""V3 knowledge layer: measured previews, specialized observations and durable scoped graph."""
import base64, io, re, json, hashlib, itertools, os, tempfile
from collections import Counter, defaultdict
from PIL import Image, ImageStat, ImageOps, ImageChops
from jsonschema import validate
from local_asset_engine import BASE, safe, stable_hash, atomic_json, request, context, string, obj, arr
VERSION="3.0"
BG=(45,50,59)
# Each route has a different strict response schema; values are hypotheses, not Unity facts.
FIELDS={
 "ui":("control_role","visible_state","layout_structure","decorative_parts"),
 "icon":("symbol_identity","icon_family","visual_metaphor"),
 "character":("body_type","costume","visible_equipment","pose"),
 "creature":("body_type","anatomy","visible_features","pose"),
 "environment":("environment_type","visible_elements","construction_pattern"),
 "tileset":("tile_types","visible_edges","transition_shapes","grid_pattern"),
 "vfx":("effect_shape","apparent_energy","visible_phase_changes","direction"),
 "texture":("surface_pattern","visible_channels","repeat_pattern"),
 "material":("surface_appearance","roughness_appearance","reflective_appearance"),
 "weapon":("weapon_shape","visible_parts","ornament"),
 "animation":("visible_poses","apparent_motion","sequence_changes"),
 "shader":("sample_surface","visible_distortion","visible_lighting"),
 "prop":("object_parts","apparent_function","surface_details"),
 "item":("item_shape","visible_symbols","container_or_equipment"),
 "vehicle":("vehicle_shape","visible_components","orientation"),
 "background":("scene_layers","horizon","visible_depth"),
 "decal":("mark_shape","edge_pattern","visible_surface"),
 "collection":("visible_members","layout_pattern","shared_visual_traits"),
 "other":("object_parts","silhouette","visual_details"),
 "default":("object_parts","silhouette","visual_details")}
KIND_ROUTE={"ui_prefab":"ui","vfx_prefab":"vfx","texture":"texture","material":"material","animation_clip":"animation","shader_preview":"shader"}
def route_for(item,obs):
    return KIND_ROUTE.get(item["asset_type"], obs["primary_category"] if obs["primary_category"] in FIELDS else "default")
def schema_for(route):
    return obj({**{f:arr(6,string(100)) for f in FIELDS[route]}, "uncertainties":arr(5,string(160))})
def standard_preview(root,frame,res):
    """Letterbox without stretch; use nearest sampling for tiny inputs, preserve raw evidence."""
    with Image.open(safe(root,frame["path"])) as raw:
        im=raw.convert("RGBA")
        scale=int(res*.90)/max(im.size)
        if scale>1:im=im.resize((max(1,round(im.width*scale)),max(1,round(im.height*scale))),Image.Resampling.NEAREST if max(im.size)<128 else Image.Resampling.LANCZOS)
        else:im.thumbnail((int(res*.90),int(res*.90)),Image.Resampling.LANCZOS)
        canvas=Image.new("RGB",(res,res),BG)
        canvas.paste(im,((res-im.width)//2,(res-im.height)//2),im.getchannel("A"))
        out=io.BytesIO();canvas.save(out,format="PNG")
        return base64.b64encode(out.getvalue()).decode()
def save_standard(root,frame,res):
    data=base64.b64decode(standard_preview(root,frame,res))
    h=hashlib.sha256(data).hexdigest()
    dest=safe(root,frame["path"]).parent/("standard_"+h[:20]+".png")
    if not dest.exists() or hashlib.sha256(dest.read_bytes()).hexdigest()!=h:
        with tempfile.NamedTemporaryFile(dir=dest.parent,delete=False) as f:
            f.write(data);tmp=f.name
        os.replace(tmp,dest)
    return {"path":dest.relative_to(root).as_posix(),"sha256":h,"source_frame_sha256":frame["sha256"],"resolution":res}
def measure(root,f):
    with Image.open(safe(root,f["path"])) as raw:
        im=raw.convert("RGBA");im.thumbnail((128,128))
        rgb=im.convert("RGB");alpha=im.getchannel("A");px=list(rgb.getdata());ap=list(alpha.getdata())
        corners=[rgb.getpixel(p) for p in [(0,0),(rgb.width-1,0),(0,rgb.height-1),(rgb.width-1,rgb.height-1)]]
        bg=tuple(sorted(c[i] for c in corners)[1] for i in range(3))
        transparent=min(ap)<30
        mask=Image.new("L",rgb.size);mask.putdata([255 if a>30 and (transparent or max(abs(c[i]-bg[i]) for i in range(3))>25) else 0 for c,a in zip(px,ap)])
        occupied=sum(x>0 for x in mask.getdata())/len(px)
        contrast=max(ImageStat.Stat(rgb).stddev)
        magenta=sum(r>180 and b>150 and g<70 for r,g,b in px)/len(px)
        flags=[]
        if occupied<.025:flags.append("low_subject_coverage")
        if contrast<3:flags.append("low_contrast_or_uniform")
        if magenta>.1:flags.append("possible_shader_error_or_pink")
        if min(raw.size)<32:flags.append("small_source")
        bbox=mask.getbbox()
        return {"coverage":round(occupied,4),"contrast":round(contrast,2),"bbox":list(bbox) if bbox else None,"flags":flags,"score":round(min(occupied/.25,1)+min(contrast/40,1)-len(flags)*.25,4)}
def select_frames(root,frames,kind,limit):
    measured=[(f,measure(root,f)) for f in frames if f.get("nonBackgroundFraction",1)>.001 or kind=="texture"]
    if not measured:raise ValueError("no nonblank frames")
    if kind in ("animation_clip","vfx_prefab"):
        # Keep a time sequence within the same camera; do not treat camera movement as motion.
        by=defaultdict(list)
        for f,m in measured:by[f["view"]].append((f,m))
        group=max(by.values(),key=lambda g:(len({f.get("seconds") for f,m in g}),sum(m["score"] for f,m in g)/len(g)))
        group.sort(key=lambda x:x[0].get("seconds") or 0)
        if limit==1:return [max(group,key=lambda x:x[1]["score"])[0]]
        return [group[i][0] for i in sorted({round(k*(len(group)-1)/max(1,limit-1)) for k in range(min(limit,len(group)))})] if len(group)>=limit else [f for f,m in group]
    # Prefer quality and different views, rather than a fixed middle frame.
    ranked=sorted(measured,key=lambda x:-x[1]["score"])
    chosen=[];views=set()
    for f,m in ranked:
        if f["view"] not in views:chosen.append(f);views.add(f["view"])
        if len(chosen)>=limit:return chosen
    return (chosen+[f for f,m in ranked if f not in chosen])[:limit]
def specialize(root,item,frames,obs,a):
    route=route_for(item,obs);schema=schema_for(route)
    payload={"model":a.model,"stream":False,"format":schema,"options":{"temperature":0,"num_predict":900},"messages":[
        {"role":"system","content":"Specialist "+route+" visual analysis. Return strict JSON. Describe only visible evidence. Empty arrays for unknowns. No fabricated Unity functionality, dependencies, shader channels, rig or animation events. Metadata and previous caption are supplementary, not proof. For timed motion only compare same camera views."},
        {"role":"user","content":json.dumps({"context":context(item,frames),"prior_subject":obs["subject"]},ensure_ascii=False),"images":[standard_preview(root,f,a.resolution) for f in frames]}]}
    data=request(a.port,"/api/chat",payload,a.timeout)
    if data.get("done") is not True:raise ValueError("incomplete specialist response")
    values=json.loads(data["message"]["content"]);validate(values,schema)
    if route in ("animation","vfx") and not any(len({f.get("seconds") for f in frames if f["view"]==view and f.get("seconds") is not None})>1 for view in {f["view"] for f in frames}):
        for k in ("visible_phase_changes","apparent_motion","sequence_changes"):
            if k in values:values[k]=[]
    return {"route":route,"observations":values,"evidence":"model_inference_not_technical_fact"}
def package_key(t):
    return "package:"+stable_hash([t.get("package_root") or t["folder_path"],t.get("package_name"),t.get("package_type")])[:24]
def words(s):
    return set(re.findall(r"[a-z0-9]+",str(s).lower()))-{"a","the","of","and","unknown","asset","game","other"}
def family_name(t):
    return re.sub(r"(?:[ _-](?:red|blue|green|gold|yellow|purple|black|white|normal|hover|pressed|disabled|idle|walk|run|\d+))+$","",t["asset_name"].lower())
def knowledge(root,db,items):
    # Rebuild from current, validated records in requested scope; persist by exact scope membership.
    import local_asset_v2 as v
    rows=list(v.fresh_records(root,db,items));nodes={};edges={};packages=defaultdict(list);buckets=defaultdict(list)
    def edge(a,b,relation,evidence,score=None):
        if a==b:return
        key=(a,b,relation);edges[key]={"from":a,"to":b,"relation":relation,"evidence":evidence,"verified":False}
        if score is not None:edges[key]["score"]=round(score,4)
    for r in rows:
        t=r["technical"];o=r["observation"];k=r["identity"];p=package_key(t)
        nodes[k]={"id":k,"kind":"asset","label":o["subject"],"path":t["path"],"category":o["primary_category"],"tags":o["tags"],"package_id":p,"styles":o["art_styles"],"themes":o["themes"]}
        packages[p].append(r);edge(p,k,"contains","exact registered package context")
        for term in words(o["subject"])|words(family_name(t)):
            buckets[(o["primary_category"],term)].append(r)
    # Include packages without successful analyses, so coverage is visible.
    registered=defaultdict(list)
    for i in items.values():registered[package_key(i)].append(i)
    for p in registered:packages.setdefault(p,[])
    for p,rs in packages.items():
        t=registered[p][0]
        def counts(field):return dict(Counter(x for r in rs for x in r["observation"][field]).most_common(20))
        nodes[p]={"id":p,"kind":"package","label":t["package_name"],"root":t["package_root"] or t["folder_path"],"package_type":t["package_type"],"analyzed_count":len(rs),"registered_count":len(registered[p]),"ready_preview_count":sum(i.get("status")=="ready" for i in registered[p]),"package_evidence":t.get("package_evidence"),"observed_asset_types":dict(Counter(i["asset_type"] for i in registered[p])),"folders":dict(Counter(i["folder_path"] for i in registered[p]).most_common(20)),"common_uses":dict(Counter(r["observation"]["primary_use"] for r in rs).most_common(12)),"common_subcategories":dict(Counter(r["observation"]["subcategory"] for r in rs).most_common(20)),"categories":dict(Counter(r["observation"]["primary_category"] for r in rs)),"styles":counts("art_styles"),"themes":counts("themes"),"tags":counts("tags"),"representatives":[r["identity"] for r in rs[:8]],"summary":"Catalog-derived summary of analyzed subset; not complete package documentation."}
        n=nodes[p];cats=", ".join(f"{c} ({count})" for c,count in Counter(n["categories"]).most_common(5)) or "not analyzed"
        styles=", ".join(n["styles"]) or "unknown";themes=", ".join(n["themes"]) or "unknown"
        n["summary"]=f"{n['label']}: {n['analyzed_count']}/{n['registered_count']} registered assets analyzed in this scope. Categories: {cats}. Apparent styles: {styles}. Themes: {themes}. Coverage is not a full package inventory."
    # Candidate pairs across folders/packages, bounded per content bucket.
    compared=set();features={}
    for bucket,rs in buckets.items():
        rs=sorted(rs,key=lambda r:r["identity"])
        for idx,a in enumerate(rs):
            for b in rs[idx+1:idx+33]:
                ka,kb=a["identity"],b["identity"];pair=(ka,kb)
                if pair in compared:continue
                compared.add(pair)
                ao,bo=a["observation"],b["observation"];at,bt=a["technical"],b["technical"]
                sa,sb=words(ao["subject"]),words(bo["subject"])
                overlap=len(sa&sb)/max(1,len(sa|sb))
                same_name=family_name(at)==family_name(bt)
                style=bool(set(ao["art_styles"])&set(bo["art_styles"]))
                if not (same_name or overlap>=.5):continue
                for r in (a,b):
                    if r["identity"] not in features:features[r["identity"]]=v.visual_feature(root,db,r)
                sim=v.visual_similarity(features[ka],features[kb])
                if sim>=.72 and (same_name or style):
                    edge(ka,kb,"visual_family_candidate","subject/name + style + pixel similarity",sim)
    for e in v.relationships(root,db,items):
        edge(e["from"],e["to"],e["relation"],e["evidence"],e.get("score"))
    # Connected components over family-only edges; package or dependency edges cannot merge groups.
    parent={k:k for k,n in nodes.items() if n["kind"]=="asset"}
    def find(k):
        while parent[k]!=k:parent[k]=parent[parent[k]];k=parent[k]
        return k
    for e in list(edges.values()):
        if e["relation"] in ("visual_family_candidate","color_variant","state_variant","size_variant","same_family","duplicate_preview"):
            a,b=e["from"],e["to"]
            if a in parent and b in parent:parent[find(a)]=find(b)
    groups=defaultdict(list)
    for k in parent:groups[find(k)].append(k)
    for members in groups.values():
        if len(members)<2:continue
        g="group:"+stable_hash(sorted(members))[:24]
        nodes[g]={"id":g,"kind":"group","label":Counter(nodes[m]["label"] for m in members).most_common(1)[0][0],"count":len(members),"members":sorted(members),"status":"inferred_family_review_required"}
        for k in members:edge(g,k,"member","connected inferred family")
    # Complementary design cohorts: cross-category and cross-package, not exact families.
    cohorts=defaultdict(set)
    for k,n in nodes.items():
        if n["kind"]!="asset":continue
        for style in n["styles"]:
            for theme in n["themes"]:cohorts[(style,theme)].add(k)
    for (style,theme),members in cohorts.items():
        if len(members)<2 or len({nodes[m]["category"] for m in members})<2:continue
        g="cohort:"+stable_hash([style,theme,sorted(members)])[:24]
        nodes[g]={"id":g,"kind":"group","label":style+" / "+theme,"count":len(members),"members":sorted(members),"status":"style_theme_cohort_not_verified_compatibility"}
        for k in sorted(members):edge(g,k,"style_theme_member","shared model style and theme, possibly complementary")
    scope=stable_hash(sorted(items));data={"version":VERSION,"scope":scope,"registered":len(items),"analyzed":len(rows),"nodes":list(nodes.values()),"edges":list(edges.values()),"limitations":"Bounded candidates, inferred associations, no runtime validation."}
    db.execute("CREATE TABLE IF NOT EXISTS knowledge_snapshots(scope TEXT PRIMARY KEY, payload TEXT NOT NULL)")
    db.execute("CREATE TABLE IF NOT EXISTS knowledge_nodes(scope TEXT,id TEXT,kind TEXT,payload TEXT,PRIMARY KEY(scope,id))")
    db.execute("CREATE TABLE IF NOT EXISTS knowledge_edges(scope TEXT,source TEXT,target TEXT,relation TEXT,payload TEXT,PRIMARY KEY(scope,source,target,relation))")
    db.execute("CREATE INDEX IF NOT EXISTS knowledge_edge_target ON knowledge_edges(scope,target)")
    with db:
        db.execute("DELETE FROM knowledge_nodes WHERE scope=?",(scope,))
        db.execute("DELETE FROM knowledge_edges WHERE scope=?",(scope,))
        db.executemany("INSERT INTO knowledge_nodes VALUES(?,?,?,?)",[(scope,n["id"],n["kind"],json.dumps(n,ensure_ascii=False)) for n in nodes.values()])
        db.executemany("INSERT INTO knowledge_edges VALUES(?,?,?,?,?)",[(scope,e["from"],e["to"],e["relation"],json.dumps(e,ensure_ascii=False)) for e in edges.values()])
        db.execute("INSERT OR REPLACE INTO knowledge_snapshots VALUES(?,?)",(scope,json.dumps(data,ensure_ascii=False)))
    atomic_json(root/BASE/"knowledge"/(scope+".json"),data)
    return data
