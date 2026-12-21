#!/usr/bin/env python3
"""Offline discovery of precomputed GDK source observations, with freshness checks."""
import argparse, collections, hashlib, json, math, re, sys
from pathlib import Path
DATA=Path("Assets/GDK/Documentation/PackageDocs/VisualIntelligence/Precomputed")
MANIFEST=Path("Assets/GameKit/AI/AssetManifest.json")
ALIASES={"دکمه":"button","سکه":"coin","جواهر":"gem","صندوق":"chest","ربات":"robot","آبی":"blue","قرمز":"red","سبز":"green","زرد":"yellow","طلایی":"gold","بنفش":"purple","سفید":"white","سیاه":"black","تکسچر":"texture","افکت":"effect","آتش":"fire","دود":"smoke","انفجار":"explosion","قفل":"padlock","پاداش":"reward","فلش":"arrow","نور":"glow","قلب":"heart","ستاره":"star","فروشگاه":"shop","پرچم":"flag","رابط":"ui","شهاب":"meteor","صاعقه":"lightning","سپر":"shield","پس‌زمینه":"background"}
SYNONYMS=[{"coin","coins","currency","gold","money"},{"gem","gems","diamond","crystal"},{"chest","loot","reward_container"},{"lock","padlock","locked"},{"effect","vfx","particle"},{"fire","flame"},{"spark","sparkle","glow"},{"button","btn"},{"skull","boss"},{"robot","character"},{"background","bg"},{"shop","store"},{"gray","grey"}]
def tokens(s):
 s=re.sub(r"([a-z0-9])([A-Z])",r"\1 \2",str(s)).lower().replace("ي","ی").replace("ك","ک")
 return [ALIASES.get(x,x) for x in re.findall(r"[^\W_]+",s)]
def readjl(p):
 with p.open(encoding="utf-8") as f:return [json.loads(l) for l in f if l.strip()]
def sha(p):
 h=hashlib.sha256()
 with p.open("rb") as f:
  for b in iter(lambda:f.read(1024*1024),b""):h.update(b)
 return h.hexdigest()
def load_snapshot(root):
 p=root/DATA/"assets.jsonl"
 return {r["object_key"]:r for r in readjl(p)} if p.is_file() else {}
def validate(root,row,manifest,hashes):
 m=manifest.get(row["object_key"])
 if not m or m.get("path")!=row["path"] or m.get("guid")!=row["guid"] or str(m.get("localFileId"))!=row["local_file_id"]:return False
 if m.get("contentFingerprint")!=row.get("manifest_fingerprint"):return False
 for path,want in [(row["path"],row["source_sha256"]),(row["path"]+".meta",row["meta_sha256"])]:
  try:
   p=(root/path).resolve();p.relative_to(root.resolve())
   if path not in hashes:hashes[path]=sha(p)
   if hashes[path]!=want:return False
  except (OSError,ValueError):return False
 return True
def v3_fields(row):
 o=row["observation"];weight=2.8 if row["evidence"]=="assistant_source_image_observation" else 0.8
 return [("precomputed_observation",weight," ".join(str(o.get(k,"")) for k in ("caption","subject","primary_category","subcategory","art_styles","themes","dominant_colors","tags","primary_use")))]
def searchable(row):
 o=row["observation"]
 return [(4,row["name"]),(3,o["caption"]),(2," ".join(o["tags"])),(1.7,o["primary_category"]+" "+o["subcategory"]+" "+o["primary_use"]),(1," ".join(o["dominant_colors"]+o["art_styles"]+o["themes"])),(.7,row["folder"]+" "+row["package"]+" "+" ".join(row["technical"].get("manifest_tags",[])))]
def search(root,query,package="all",kind="all",category="all",observed=False,include_reference=False,limit=20,group=None,key=None):
 rows=load_snapshot(root); manifest={m["objectKey"]:m for m in json.loads((root/MANIFEST).read_text(encoding="utf-8-sig"))["assets"]};q=list(dict.fromkeys(tokens(query))); matches=[];hashes={};skipped=collections.Counter()
 if not q and all(x=="all" for x in (package,kind,category)) and not observed and not group and not key:raise ValueError("supply query or filter")
 for r in rows.values():
  if key and r["object_key"]!=key:continue
  if group and group not in r["group_ids"]:continue
  if not include_reference and r["reference_only"]:continue
  if package!="all" and r["package"]!=package:continue
  if kind!="all" and r["kind"]!=kind:continue
  if category!="all" and r["observation"]["primary_category"]!=category:continue
  if observed and r["evidence"]!="assistant_source_image_observation":continue
  fields=[(w,set(tokens(s))) for w,s in searchable(r)]
  scores=[]
  for t in q:
   expanded=set().union(*(g for g in SYNONYMS if t in g))
   scores.append(max([w if t in ts else w*.45 if ts&expanded else 0 for w,ts in fields],default=0))
  if q and not any(scores):continue
  if not validate(root,r,manifest,hashes):skipped["stale_or_missing"]+=1;continue
  score=sum(scores)/max(len(q),1)+sum(x>0 for x in scores)/max(len(q),1)+(.2 if r["evidence"]=="assistant_source_image_observation" else 0)
  matches.append((score,r))
 matches.sort(key=lambda t:(-t[0],t[1]["object_key"]))
 return {"query":query,"match_count":len(matches),"skipped":dict(skipped),"results":[dict(r,score=round(score,4)) for score,r in matches[:limit]]}
if __name__=="__main__":
 p=argparse.ArgumentParser();p.add_argument("--root",type=Path,default=Path(__file__).resolve().parents[2]);p.add_argument("--query",default="");p.add_argument("--package",default="all");p.add_argument("--kind",default="all");p.add_argument("--category",default="all");p.add_argument("--observed-only",action="store_true");p.add_argument("--include-reference",action="store_true");p.add_argument("--limit",type=int,default=20);p.add_argument("--group");p.add_argument("--key");a=p.parse_args()
 print(json.dumps(search(a.root,a.query,a.package,a.kind,a.category,a.observed_only,a.include_reference,a.limit,a.group,a.key),ensure_ascii=False,indent=2))
