#!/usr/bin/env python3
"""Snapshot integrity checks on the actual project; no Unity launch."""
import argparse, collections, json
from pathlib import Path
from precomputed_search import DATA,MANIFEST,readjl,validate,search
p=argparse.ArgumentParser();p.add_argument("--root",type=Path,default=Path(__file__).resolve().parents[2]);a=p.parse_args();root=a.root;d=root/DATA
assets=readjl(d/"assets.jsonl");imgs=readjl(d/"image_files.jsonl");edges=readjl(d/"relationships.jsonl");nodes=readjl(d/"file_nodes.jsonl");groups=json.loads((d/"groups.json").read_text());summary=json.loads((d/"summary.json").read_text());manifest={m["objectKey"]:m for m in json.loads((root/MANIFEST).read_text(encoding="utf-8-sig"))["assets"]}
keys={r["object_key"] for r in assets};assert len(keys)==len(assets)==summary["object_count"]
assert len({r["path"] for r in imgs})==len(imgs)==summary["image_files"]
assert sum(x["evidence"]=="assistant_source_image_observation" for x in imgs)==summary["reviewed_images"]
hashes={};assert all(validate(root,r,manifest,hashes) for r in assets)
assert all((bool(r["observation"]["caption"])==(r["evidence"]=="assistant_source_image_observation")) for r in assets)
assert all(len(r["observation"]["tags"])<=15 for r in assets)
assert all(all(x in keys for x in g["members"]) and g["count"]==len(g["members"]) for g in groups)
ids=keys|{x["id"] for x in nodes}|{g["id"] for g in groups};assert len(edges)==summary["edges"] and all(e["from"] in ids and e["to"] in ids for e in edges)
for query,package,kind,word in [("gold coin","gui_kit","sprite","coin"),("purple robot","gui_kit","sprite","robot"),("lightning","epic_toon_fx","texture","lightning"),("rainbow gradient","allin1","texture","rainbow"),("قفل آبی","gui_kit","sprite","padlock")]:
 r=search(root,query,package,kind,observed=True,limit=5);assert r["results"] and any(word in x["observation"]["caption"] for x in r["results"]),(query,r)
 print("PASS search:",query,"=>",r["results"][0]["observation"]["caption"])
print("PASS",len(assets),"identities and source/meta hashes,",len(imgs),"images,",len(groups),"groups,",len(edges),"edges")
