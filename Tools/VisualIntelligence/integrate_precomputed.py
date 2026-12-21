#!/usr/bin/env python3
"""Non-destructive, explicit integration with the existing V3 search index.
Refuses unknown source layout rather than overwriting a newer implementation."""
import argparse, pathlib, shutil
p=argparse.ArgumentParser();p.add_argument("--root",type=pathlib.Path,default=pathlib.Path(__file__).resolve().parents[2]);p.add_argument("--check",action="store_true");a=p.parse_args()
path=a.root/"Tools/VisualIntelligence/visual_search.py"
s=path.read_text(encoding="utf-8");marker="# GDK_PRECOMPUTED_INTEGRATION_V1"
if marker in s:print("Already integrated");raise SystemExit(0)
edits=[
 ('def build_index(root):\n    catalog=all_catalog(root)', 'def build_index(root):\n    '+marker+'\n    from precomputed_search import load_snapshot, validate as validate_precomputed, v3_fields\n    precomputed=load_snapshot(root); precomputed_hashes={}\n    catalog=all_catalog(root)'),
 ('        fieldspec=fields(r,m,obs)\n','        fieldspec=fields(r,m,obs)\n        pre=precomputed.get(key)\n        if pre and validate_precomputed(root,pre,manifest,precomputed_hashes):\n            fieldspec+=v3_fields(pre)\n            prov.append("precomputed:"+pre["evidence"])\n            if pre.get("reference_only") and r.get("production_candidate",True):\n                r=dict(r,production_candidate=False)\n'),
]
for old,new in edits:
 if s.count(old)!=1:raise SystemExit("Not applied: V3 source anchors do not match. Standalone search remains available.")
 s=s.replace(old,new,1)
compile(s,str(path),"exec")
if a.check:print("Integration compatible (no changes)");raise SystemExit(0)
backup=path.with_suffix(".py.precomputed-backup")
if backup.exists():raise SystemExit("Backup already exists; inspect before modifying.")
shutil.copy2(path,backup)
path.write_text(s,encoding="utf-8");print("V3 enriched; original preserved at",backup)
