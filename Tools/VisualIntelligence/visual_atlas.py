#!/usr/bin/env python3
"""Build indexed contact sheets from actual local sources or Unity evidence.
Requires Pillow. Source images are not Unity renders; sheets never up-rank evidence.
"""
import argparse, json, math, sys
from pathlib import Path
from collections import defaultdict, Counter
from PIL import Image, ImageDraw, ImageFont
from visual_catalog import OUT, read_jsonl, digest

def thumb(path, size):
    with Image.open(path) as raw:
        image=raw.convert("RGBA")
        image.thumbnail(size,Image.Resampling.LANCZOS)
        return image

def sheet(items, folder, prefix, cols=5, rows=4):
    folder.mkdir(parents=True,exist_ok=True)
    records=[]
    cellw,cellh=190,190
    for start in range(0,len(items),cols*rows):
        page=items[start:start+cols*rows]
        board=Image.new("RGB",(cols*cellw,rows*cellh),(24,30,39))
        draw=ImageDraw.Draw(board)
        name=f"{prefix}_{start//(cols*rows)+1:03}.png"
        for i,item in enumerate(page):
            x=(i%cols)*cellw; y=(i//cols)*cellh
            id_=start+i+1
            draw.rectangle((x+4,y+4,x+cellw-5,y+cellh-5),fill=(43,50,62),outline=(70,78,91))
            img=thumb(item["input"],(cellw-16,cellh-43))
            board.paste(img,(x+(cellw-img.width)//2,y+7+(cellh-43-img.height)//2),img)
            draw.text((x+9,y+cellh-34),f"{id_:04} | {item['label'][:23]}",fill="white")
            draw.text((x+9,y+cellh-20),item["detail"][:29],fill=(190,200,215))
            records.append({k:v for k,v in item.items() if k not in ("input","label","detail")} | {"atlas_file":name,"tile":i+1,"global_index":id_})
        board.save(folder/name,optimize=True)
    return records

def source(root, destination):
    groups=defaultdict(list); skipped=[]
    for r in read_jsonl(root/OUT/"gui_kit.jsonl"):
        if r["kind"] not in ("sprite","preview_reference"): continue
        p=root/r["path"]
        if not p.is_file() or digest(p)!=r["source_sha256"]:
            skipped.append({"object_key":r["object_key"],"reason":"source missing or stale"}); continue
        if r["kind"]=="sprite" and not r["source_image_is_single_sprite"]:
            skipped.append({"object_key":r["object_key"],"reason":"not verified single-sprite source"}); continue
        category="reference" if r["kind"]=="preview_reference" else "sprite"
        groups[category].append(dict(input=p,label=r["name"],detail=r["family"],object_key=r["object_key"],path=r["path"],
                                     source_sha256=r["source_sha256"],evidence="E2_source_pixels",production_candidate=r["production_candidate"]))
    # Render source texture dependencies for VFX separately; never label as prefab frames.
    texture_refs=defaultdict(list)
    for r in read_jsonl(root/OUT/"epic_toon_fx.jsonl"):
        for d in r["dependency_paths_v2"]:
            if Path(d).suffix.lower() in (".png",".jpg",".jpeg",".tga"):
                texture_refs[d].append(r["object_key"])
    for dep, keys in sorted(texture_refs.items()):
        p=root/dep
        if not p.is_file():
            skipped.append({"path":dep,"reason":"VFX dependency file unavailable"}); continue
        try:
            with Image.open(p) as raw: raw.verify()
        except (OSError,ValueError):
            skipped.append({"path":dep,"reason":"VFX dependency image unreadable"}); continue
        groups["vfx_texture"].append(dict(input=p,label=p.stem,detail=f"{len(set(keys))} candidate prefabs",
            path=dep,referencing_object_keys=sorted(set(keys)),source_sha256=digest(p),evidence="E2_dependency_texture_not_prefab_render",production_candidate=False))
    index=[]
    for category,items in sorted(groups.items()):
        index+=sheet(items,destination,category)
    return index,skipped

def unity(root,destination):
    evidence=root/"Library/GDKVisualIntelligence/unity"
    groups=defaultdict(list); skipped=[]
    for p in sorted(evidence.glob("*/*/record.json")):
        r=json.loads(p.read_text(encoding="utf-8-sig"))
        if r["status"]!="success":
            skipped.append({"object_key":r["object_key"],"reason":r["status"]+": "+r.get("message","")});continue
        for f in r["frames"]:
            name=f["file"]
            if Path(name).name!=name or not (p.parent/name).is_file():
                skipped.append({"object_key":r["object_key"],"reason":"missing/invalid frame "+name});continue
            groups[p.parent.parent.name].append(dict(input=p.parent/name,label=Path(r["path"]).stem,detail=f"{f['view']} {f['seconds']:.2f}s {f.get('parameter','')} {f.get('value','')}",
                object_key=r["object_key"],path=r["path"],evidence=r["evidence"],frame=f,record_path=p.relative_to(root).as_posix(),dependency_hash=r["dependencyHash"]))
    index=[]
    for category,items in sorted(groups.items()): index+=sheet(items,destination,category)
    return index,skipped

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("mode",choices=("source","unity"))
    parser.add_argument("--root",type=Path,default=Path(__file__).resolve().parents[2])
    parser.add_argument("--output",type=Path)
    args=parser.parse_args()
    root=args.root.resolve()
    dest=args.output or root/"Library/GDKVisualIntelligence"/("atlas_"+args.mode)
    dest.mkdir(parents=True,exist_ok=True)
    # Replace only generated pages owned by this tool, not arbitrary destination contents.
    for prefix in ("reference","sprite","vfx_texture","gui_kit","epic_toon_fx","allin1"):
        for p in dest.glob(prefix+"_[0-9][0-9][0-9].png"): p.unlink()
    index,skipped=(source if args.mode=="source" else unity)(root,dest)
    report={"mode":args.mode,"entries":index,"skipped":skipped,"count":len(index),"sheet_count":len(set(x["atlas_file"] for x in index))}
    (dest/"index.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({k:v for k,v in report.items() if k not in ("entries","skipped")}|{"skipped_count":len(skipped)},indent=2))
    if not index: sys.exit("No evidence available for requested mode.")
if __name__=="__main__": main()
