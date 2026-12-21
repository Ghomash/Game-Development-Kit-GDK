#!/usr/bin/env python3
"""Build a source-bound, precomputed GDK knowledge snapshot from authored visual labels.
No Unity render, VLM request or automatic approval is performed."""
import argparse, collections, hashlib, json, re, subprocess
from pathlib import Path
from PIL import Image
D=Path("Assets/GDK/Documentation/PackageDocs/VisualIntelligence/Precomputed")
M=Path("Assets/GameKit/AI/AssetManifest.json")
KINDS={1:"prefab",2:"material",3:"shader",4:"texture",5:"sprite",9:"font",10:"animation",12:"model",14:"sprite_atlas"}
PKGS={"GUI Kit Casual Game":"gui_kit","Epic Toon FX":"epic_toon_fx","AllIn1SpriteShader":"allin1"}
PACKAGE_TYPES={"gui_kit":"ui_kit","epic_toon_fx":"vfx_kit","allin1":"shader_toolkit"}
COLORS={"black":(12,12,12),"white":(248,248,248),"gray":(128,128,128),"red":(220,35,50),"orange":(235,120,25),"yellow":(240,221,35),"gold":(230,175,35),"green":(50,175,60),"cyan":(32,200,215),"blue":(35,105,215),"navy":(22,42,85),"purple":(130,50,175),"pink":(235,100,170),"magenta":(220,20,215),"brown":(128,76,45),"cream":(235,220,190)}
def read(p):return json.loads(p.read_text(encoding="utf-8-sig"))
def jl(p):return [json.loads(l) for l in p.read_text(encoding="utf-8").splitlines() if l.strip()]
def write(p,x):p.write_text(json.dumps(x,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
def jsonl(p,rows):
 with p.open("w",encoding="utf-8") as f:
  for row in rows:f.write(json.dumps(row,ensure_ascii=False,separators=(",",":"))+"\n")
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def words(s):return re.findall(r"[a-z0-9]+",re.sub(r"([a-z0-9])([A-Z])",r"\1 \2",s).lower())
def slug(s):return "_".join(words(s))
def unique(x):return list(dict.fromkeys(x))
def pkg(path):return PKGS.get(path.split("/")[3],"other")
def folder(path):return path.rsplit("/",1)[0]
def status(p):
 if not p.is_file():return "missing"
 with p.open("rb") as f:
  if f.read(43).startswith(b"version https://git-lfs.github.com/spec/v1"):return "lfs_pointer_only"
 return "present"
def measure(p,crop=None):
 try:
  with Image.open(p) as raw:
   im=raw.convert("RGBA")
   if crop:
    x,y,w,h=crop; im=im.crop((x,im.height-y-h,x+w,im.height-y))
   w,h=im.size;a=im.getchannel("A"); bbox=a.getbbox();im.thumbnail((160,160),Image.Resampling.BOX)
   pix=[(r,g,b) for r,g,b,a in im.getdata() if a>=32]
   c=collections.Counter(tuple(min(255,(v//24)*24+12) for v in x) for x in pix)
   q=[{"hex":"#%02x%02x%02x"%rgb,"fraction":round(n/len(pix),4)} for rgb,n in c.most_common(6)] if pix else []
   col=collections.Counter()
   for rgb,n in c.items():col[min(COLORS,key=lambda k:sum((u-v)**2 for u,v in zip(rgb,COLORS[k])))]+=n
   return {"width":w,"height":h,"alpha_bbox":list(bbox) if bbox else None,"visible_fraction_sample":round(len(pix)/(im.width*im.height),4),"palette":q,"dominant_colors":[k for k,n in col.most_common(4) if n>=len(pix)*.05]}
 except (OSError,ValueError):return {}
def classify(label,path,kind,package,reference=False):
 n=" ".join(words(Path(path).stem)); ctx=" ".join(words(folder(path))); s=(label or n).lower()
 def has(*xs):return any(re.search(r"\b"+re.escape(x)+r"\b",s) for x in xs)
 def hint(*xs):return any(re.search(r"\b"+re.escape(x)+r"\b",n+" "+ctx) for x in xs)
 if reference:return "ui","screen_layout_reference","ui_layout_reference"
 if kind=="prefab":
  if package=="epic_toon_fx":return "vfx","particle_effect","effect_candidate"
  if hint("fx","particle","effect"):return "vfx","ui_effect","ui_feedback_candidate"
  return "ui","ui_prefab","ui_layout_candidate"
 if kind in ("material","shader","font","model","animation","sprite_atlas"):
  return {"material":"material","shader":"material","font":"ui","model":"other","animation":"other","sprite_atlas":"collection"}[kind],kind,kind+"_candidate"
 if package=="allin1":
  if hint("palette","ramp","gradient"):return "texture","color_ramp","shader_color_mapping_candidate"
  if hint("normal","maps") or "normal map" in s:return "texture","normal_map","shader_normal_input_candidate"
  if hint("noise","fire","rainbow"):return "texture","pattern","shader_input_candidate"
  if "logo" in s:return "ui","logo","editor_reference"
  return "texture","utility_texture","shader_input_candidate"
 if package=="epic_toon_fx":
  sub="particle_texture"
  for key,terms in [("emoticon",("emoticon","face","poop")),("comic_text",("comic text",)),("lightning",("lightning",)),("flame",("flame","fire")),("smoke_cloud",("cloud","smoke")),("portal",("portal","rune")),("sparkle",("sparkle","starburst","glow")),("impact",("impact","explosion","slash","burst")),("bubble",("bubble",)),("symbol",("skull","heart","star","coin","note"))]:
   if has(*terms):sub=key;break
  return "texture",sub,"particle_texture_candidate"
 if has("robot") and not has("portrait","card","grid","illustration","scene","landscape","profile","dialog","banner","popup","screen"):return "character","robot","character_portrait_or_illustration"
 if has("forest","landscape","clearing","scene","doorway","island","entrance","illustration"):return "environment","scene_illustration","background_or_level_illustration"
 if has("flag"):return "icon","language_flag","language_selector"
 if has("coin","coins","gem","gems","banknote","pouch","chest","gift","clover","book","glove","axe","swords","magnet","potion","rocket","ticket","rune") and not has("frame","button","panel","slot","banner","bar","line","outline"):
  if has("rune"):return "icon","rune_badge","equipment_or_upgrade_icon"
  if has("coin","coins","gem","gems","banknote"):return "item","currency","currency_or_reward_icon"
  if has("chest","gift","pouch","ticket"):return "item","reward_container","reward_or_shop_icon"
  return "item","equipment_or_collectible","inventory_or_reward_icon"
 if has("button","toggle","slider","joystick","panel","frame","bar","divider","line","wedge","tab","slot","ribbon","banner","outline","tooltip","background","label","circle","disk","square","gradient","marker","rectangle","handle","arc"):
  sub=next((x for x in ("button","toggle","slider","joystick","panel","frame","bar","divider","ribbon","banner","tooltip","background") if has(x)),"ui_shape")
  return "ui",sub,"ui_"+sub
 if has("glow","sparkle","starburst","rays","gleam","streak"):return "vfx","ui_glow_or_particle","ui_feedback_candidate"
 if has("icon","symbol","badge","star","skull","padlock","crown","trophy","medal","portrait","shield","arrow","check","gear","bubble","lettering","stamp"):return "icon","symbol_or_badge","ui_icon"
 return ("ui","ui_graphic","ui_graphic_candidate") if package=="gui_kit" else ("unknown","unknown","unknown")
def style(label,package,category):
 if not label:return []
 if package=="gui_kit":
  if category in ("character","item","environment") or any(t in label for t in ("badge","robot","flag","button","chest")):return ["cartoon","stylized"]
  if category in ("ui","icon","vfx"):return ["flat"] if any(t in label for t in ("solid","line","silhouette","symbol")) else ["stylized"]
 if package=="epic_toon_fx":return ["cartoon"] if any(t in label for t in ("comic","emoticon","outlined","cartoon")) else []
 return []
def enrich(label,path,kind,package,measurement,ref=False):
 cat,sub,use=classify(label,path,kind,package,ref);styles=style(label,package,cat)
 theme=["casual"] if package=="gui_kit" and label else []
 if label and "robot" in label:theme.append("sci_fi")
 if label and ("magic" in label or "rune" in label):theme.append("fantasy")
 sw=words(label or "");n=words(Path(path).stem)
 color=unique([c for c in sw if c in COLORS]+measurement.get("dominant_colors",[]))[:5]
 stop=set("a an and the with of to in or white black gray dark light small large thin tiny short tall soft solid very bright muted blue cyan red green gold yellow purple pink orange navy brown magenta".split())
 subject=" ".join(w for w in sw if w not in stop) if label else "unknown"
 tags=unique([slug(label)] if label else []);tags+=unique([sub,cat]+[w for w in sw if w not in stop]+color+styles+theme+[w for w in n if len(w)>2 and w not in stop]);tags=unique([x for x in tags if x and x!="unknown"])[:15]
 return {"caption":label or "","subject":subject or "unknown","primary_category":cat,"subcategory":sub,"secondary_categories":[],"art_styles":styles,"themes":theme,"perspective":"unknown","dominant_colors":color,"visual_materials":[],"visual_features":unique([label] if label else []),"mood":[],"composition":"sprite_sheet" if label and ("sprite sheet" in label or "glyph atlas" in label) else "collection" if ref else "unknown","primary_use":use,"alternative_uses":[],"tags":tags,"confidence":{"subject":"high" if label else "low","category":"medium" if label else "low","style":"medium" if styles else "low","application":"medium" if label and use!="unknown" else "low"}}
def main(root,out,seed):
 out.mkdir(parents=True,exist_ok=True)
 seeds={x["path"]:x for x in jl(seed)}
 manifest=read(root/M)["assets"]; in_scope=[m for m in manifest if m["path"].startswith("Assets/GDK/") and pkg(m["path"])!="other"]
 all_visual=[m for m in in_scope if m["assetType"] in KINDS or (m["assetType"]==8 and "font" in m["path"].lower())]
 missing=[];assets=[];images=[];by_path={};groups=collections.defaultdict(list);edges=[];stats=collections.defaultdict(collections.Counter)
 image_paths=sorted(set(seeds)|{m["path"] for m in all_visual if m["assetType"] in (4,5)})
 for path in image_paths:
  p=root/path; st=status(p); s=seeds.get(path,{}); h=sha(p) if st=="present" else None
  valid=h and s.get("source_sha256")==h and s.get("label") not in (None,"unknown")
  label=s["label"] if valid else None; meas=measure(p) if st=="present" else {}
  ref="/Preview/" in path or "EditorImage" in path or "/_backup/" in path.lower()
  if not meas and st=="present":st="decode_failed"
  if not meas:label=None
  r={"id":"file:"+path,"path":path,"filename":Path(path).name,"folder":folder(path),"package":pkg(path),"package_name":path.split("/")[3],"package_type":PACKAGE_TYPES[pkg(path)],"source_sha256":h,"availability":st,"evidence":"assistant_source_image_observation" if label else "unavailable_or_unreviewed","observation":enrich(label,path,"texture",pkg(path),meas,ref),"measurement":meas,"reference_only":ref,"source_review":{k:s[k] for k in ("atlas_file","tile","source_sha256") if k in s} if label else {}}
  images.append(r);by_path[path]=r
 present=[]
 for m in all_visual:
  path=m["path"]; p=root/path; key=m["objectKey"]; package=pkg(path); st=status(p)
  if st!="present":
   missing.append({"object_key":key,"path":path,"package":package,"reason":st});continue
  meta=Path(str(p)+".meta")
  if not meta.is_file() or not re.search(r"(?m)^guid:\s*"+re.escape(m["guid"])+r"\s*$",meta.read_text(encoding="utf-8-sig",errors="replace")):
   missing.append({"object_key":key,"path":path,"package":package,"reason":"guid_missing_or_mismatch"});continue
  kind=KINDS.get(m["assetType"],"font")
  image=by_path.get(path) if kind in ("sprite","texture") else None;measurements={};label=None;ev="manifest_and_filename_inference_not_rendered"
  if image and image["availability"]=="present":
   measurements=image["measurement"]
   if kind=="texture" or (kind=="sprite" and all(float(m["spriteRect"].get(k,0))==v for k,v in zip(("x","y","width","height"),(0,0,measurements.get("width"),measurements.get("height"))))):
    label=image["observation"]["caption"] or None
    ev="assistant_source_image_observation" if label else "pixel_measurements_only"
   elif kind=="sprite":
    rect=m.get("spriteRect",{});box=tuple(int(rect.get(k,0)) for k in ("x","y","width","height"))
    x,y,w,h=box
    if w>0 and h>0 and x>=0 and y>=0 and x+w<=measurements.get("width",0) and y+h<=measurements.get("height",0):measurements=measure(p,box)
    else:measurements={}
    ev="subsprite_crop_pixels_only_no_visual_review" if measurements else "manifest_only_subsprite"
  ref=bool(image and image["reference_only"]) or "/_backup/" in path.lower() or "/Demo/" in path or "/Demos/" in path or "/Examples/" in path
  obs=enrich(label,path,kind,package,measurements,ref)
  if kind=="prefab" and package=="epic_toon_fx":
   obs["tags"]=unique(obs["tags"]+words(m["objectName"]))[:15]
  group_ids=["package:"+package,"folder:"+folder(path),"semantic:"+package+":"+obs["primary_category"]+":"+obs["subcategory"]]
  stem=slug(m["objectName"] or Path(path).stem)
  normalized="_".join(w for w in stem.split("_") if not w.isdigit() and w not in COLORS and w not in {"dim","dimed","disabled","active","normal","small","large","soft","hard","white","black"})
  group_ids.append("global_semantic:"+obs["primary_category"]+":"+obs["subcategory"])
  if label:group_ids.append("visual_motif:"+slug(label))
  if normalized:group_ids.append("family:"+package+":"+folder(path)+":"+normalized)
  if image and image.get("source_sha256"):group_ids.append("same_source_bytes:"+image["source_sha256"])
  r={"object_key":key,"guid":m["guid"],"local_file_id":str(m["localFileId"]),"name":m["objectName"],"path":path,"filename":Path(path).name,"folder":folder(path),"package":package,"package_name":path.split("/")[3],"package_type":PACKAGE_TYPES[package],"kind":kind,"domain":m.get("domain"),"source_sha256":sha(p),"meta_sha256":sha(meta),"manifest_fingerprint":m.get("contentFingerprint"),"evidence":ev,"observation":obs,"measurement":measurements,"group_ids":group_ids,"reference_only":ref,"binding_status":"reference_only" if ref else "requires_live_gateway_validation","technical":{"sprite_rect":m.get("spriteRect") if kind=="sprite" else None,"components":m.get("components",[]),"supports2D":m.get("supports2D"),"supports3D":m.get("supports3D"),"platform":m.get("platform"),"loops_particles_manifest":m.get("loopsParticles") if kind=="prefab" and any("ParticleSystem" in str(c) for c in m.get("components",[])) else None,"deprecated":m.get("deprecated"),"inspection_error":m.get("inspectionError"),"dependencies":m.get("dependencies",[]),"manifest_tags":m.get("tags",[]),"manifest_recommended_use":m.get("recommendedUse",[])}}
  assets.append(r);stats[package][ev]+=1
  for gid in group_ids:groups[gid].append(key);edges.append({"from":key,"to":gid,"relation":"member_of","evidence":"classification_or_hash"})
  edges.append({"from":key,"to":"file:"+path,"relation":"defined_in","evidence":"manifest"})
  for dep in m.get("dependencies",[]):edges.append({"from":key,"to":"file:"+dep,"relation":"depends_on_path","evidence":"manifest_not_object_resolution","target_availability":status(root/dep)})
 group_rows=[{"id":gid,"type":gid.split(":",1)[0],"count":len(keys),"members":keys} for gid,keys in sorted(groups.items())]
 # Explicit file and group nodes, including dependency paths outside the snapshot.
 paths=sorted({x["path"] for x in assets+images}|{e["to"][5:] for e in edges if e["to"].startswith("file:")})
 nodes=[{"id":"file:"+p,"type":"source_file","path":p,"availability":status(root/p)} for p in paths]
 pack_info={"gui_kit":{"description":"Bright cartoon casual game UI, robots, currencies, reward tracks, storefronts, menus, flags, HUD and reference screens.","use_cases":["mobile menus","HUD","reward and inventory UI","shop","character illustrations"],"limitations":["layout references are not prefabs","controls and robot illustrations do not prove gameplay or animation"]},"epic_toon_fx":{"description":"Cartoon effect prefabs, particle textures, comic text, emoticons, flame, cloud, lightning, portals and impact motifs.","use_cases":["combat feedback","magic effects","emotes","environmental particles"],"limitations":["prefab motion and rendered color require timed Unity preview; texture visuals are not prefab visuals","eight FBX models are Git LFS pointers"]},"allin1":{"description":"Sprite shader toolkit with ramps, palettes, noise, normal and utility textures, material/shader source.","use_cases":["sprite shading","palette mapping","effect inputs"],"limitations":["five PSD sources are Git LFS pointers in this snapshot","shader appearance and compatibility not rendered or tested"]}}
 packages=[{"id":k,"package_type":PACKAGE_TYPES[k],"name":next(x for x,y in PKGS.items() if y==k),**v,"counts":dict(stats[k]),"image_files":sum(x["package"]==k for x in images),"image_observed":sum(x["package"]==k and x["evidence"]=="assistant_source_image_observation" for x in images),"categories":dict(collections.Counter(x["observation"]["primary_category"] for x in assets if x["package"]==k))} for k,v in pack_info.items()]
 absent=collections.Counter(m["path"].split("/")[3] if m["path"].startswith("Assets/GDK/") and len(m["path"].split("/"))>3 else "outside_gdk" for m in manifest if not (root/m["path"]).is_file())
 summary={"schema_version":1,"manifest_missing_path_records_by_folder":dict(absent),"manifest_sha256":sha(root/M),"image_files":len(images),"reviewed_images":sum(x["evidence"]=="assistant_source_image_observation" for x in images),"image_availability":dict(collections.Counter(x["availability"] for x in images)),"object_count":len(assets),"object_evidence":dict(collections.Counter(x["evidence"] for x in assets)),"kind_counts":dict(collections.Counter(x["kind"] for x in assets)),"missing_object_count":len(missing),"groups":len(group_rows),"groups_with_multiple_members":sum(g["count"]>1 for g in group_rows),"edges":len(edges),"package_counts":{k:dict(v) for k,v in stats.items()},"limits":["Source images reviewed as a whole; sub-sprite crops not visually reviewed separately.","Unity runtime rendering was not performed.","Classification and possible application are suggested, not implemented functionality.","Source availability is the supplied checkout only."]}
 for f,rows in [("assets.jsonl",assets),("image_files.jsonl",images),("relationships.jsonl",edges),("file_nodes.jsonl",nodes),("unavailable.jsonl",missing)]:jsonl(out/f,rows)
 write(out/"groups.json",group_rows);write(out/"packages.json",packages);write(out/"summary.json",summary)
 print(json.dumps(summary,indent=2))
if __name__=="__main__":
 p=argparse.ArgumentParser();p.add_argument("--root",type=Path,default=Path(__file__).resolve().parents[2]);p.add_argument("--out",type=Path);p.add_argument("--seed",type=Path);a=p.parse_args();main(a.root,a.out or a.root/D,a.seed or a.root/D/"visual_labels.jsonl")
