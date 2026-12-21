#!/usr/bin/env python3
"""Read-only agent retrieval against Unity's explicitly published R5 catalog."""
import argparse
import hashlib
import json
import math
import re
import sys
from pathlib import Path
from urllib.parse import urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener

STOP = set("a an the for of to in and with assets asset از برای و یک در".split())
CONCEPTS = [s.split() for s in (
    "coin coins currency سکه پول", "fire flame آتش شعله", "button buttons دکمه",
    "health hp سلامتی", "sound audio sfx صدا", "vfx particles particle پارتیکل",
    "tree trees درخت", "cartoon cartoony کارتونی", "weapon weapons سلاح",
    "chest treasure صندوق", "gem gems جواهر", "ui interface رابط")]
KEY5 = {"tags", "category", "family", "labels"}
KEY4 = {"graphicStyle", "subcategory", "potentialUsage"}

def tokens(value):
    value = re.sub(r"([a-z0-9])([A-Z])", r"\1 \2", value or "")
    return set(re.findall(r"[^\W_]+", value.lower().replace("ي", "ی").replace("ك", "ک"))) - STOP

def terms(asset):
    out = {}
    def add(text, weight):
        for t in tokens(text):
            out[t] = max(weight, out.get(t, 0))
    for k, w in (("name",5),("path",2),("unityCategory",3),("unityType",2),("groupName",3)):
        add(asset.get(k), w)
    add(" ".join(asset.get("roles",[])),3)
    add(" ".join(asset.get("components",[])),1)
    for f in asset.get("fields",[]):
        k = f["key"]
        if k != "uncertainties":
            add(f["value"], 5 if k in KEY5 else 4 if k in KEY4 else 2)
    return out

def aliases(token):
    return {word for group in CONCEPTS if token in group for word in group} | {token}

def lexical(asset, query):
    index = terms(asset)
    q = tokens(query)
    matches = {t: max((index.get(x,0)*(1 if x==t else .8) for x in aliases(t)), default=0) for t in q}
    return sum(matches.values())/(5*len(q)) if q else 0, sorted(k for k,v in matches.items() if v)

def cosine(a,b):
    if len(a)!=len(b) or not a: raise ValueError("Vector dimension mismatch")
    na,nb = math.sqrt(sum(x*x for x in a)), math.sqrt(sum(x*x for x in b))
    return sum(x*y for x,y in zip(a,b))/(na*nb) if na and nb else 0

def trust(a):
    return .08 if a["status"]=="approved" else -.06 if a["status"]=="needs review" else 0

def rank(assets, query, seed=None, vectors=None, qvec=None):
    rows = []
    seed_terms = terms(seed) if seed else None
    for a in assets:
        if seed:
            if a["objectKey"] == seed["objectKey"]: continue
            index = terms(a)
            union = seed_terms.keys() | index.keys()
            den = sum(max(seed_terms.get(k,0),index.get(k,0)) for k in union)
            overlap = sum(min(seed_terms.get(k,0),index.get(k,0)) for k in union)/den if den else 0
            same = a["groupId"] == seed["groupId"] and seed["groupBasis"] != "folder fallback"
            relevance = overlap + (.35 if same else 0)
            if relevance <= .08: continue
            why = {"overlap":round(overlap,4),"same_group":same}
        else:
            ls, matched = lexical(a,query)
            sim = cosine(qvec, vectors[a["objectKey"]]) if qvec is not None else None
            if tokens(query) and ls == 0 and (sim is None or sim < .35): continue
            relevance = ls if sim is None else .45*ls+.55*max(0,sim)
            why = {"matched":matched,"lexical":round(ls,4),"cosine":round(sim,4) if sim is not None else None}
        rows.append((relevance + trust(a), a, why))
    return sorted(rows, key=lambda x:(-x[0],x[1]["path"],x[1]["objectKey"]))

def input_signature(folder):
    parts = []
    for name in ("discovery.json","ai_analysis.json","human_review.json"):
        path = folder / name
        parts.append(hashlib.sha256(path.read_bytes()).hexdigest() if path.exists() else "missing")
    return hashlib.sha256("\n".join(parts).encode()).hexdigest()

def validate_catalog(c, folder):
    if c.get("schemaVersion")!=1 or not isinstance(c.get("assets"),list) or not isinstance(c.get("groups"),list):
        raise ValueError("Unsupported catalog schema")
    keys = [a["objectKey"] for a in c["assets"]]
    if len(keys)!=len(set(keys)): raise ValueError("Duplicate object keys")
    if c["inputSignature"] != input_signature(folder):
        raise ValueError("Input catalogs changed; rebuild and publish in Unity.")

class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        raise ValueError("Redirect blocked")

def local_query(cache, catalog, query):
    endpoint = cache["endpoint"]
    uri = urlsplit(endpoint)
    if (uri.scheme != "http" or uri.hostname not in ("127.0.0.1","localhost","::1")
        or uri.username or uri.password or uri.path not in ("","/") or uri.query or uri.fragment):
        raise ValueError("Embedding endpoint must use loopback HTTP")
    if cache["schemaVersion"]!=1 or cache["contentSignature"]!=catalog["contentSignature"]:
        raise ValueError("Embedding cache does not match published catalog")
    dimensions = cache["dimensions"]
    def valid(v):
        return isinstance(v,list) and len(v)==dimensions and 0<dimensions<=8192 and all(isinstance(x,(int,float)) and math.isfinite(x) for x in v) and any(v)
    vectors = {e["objectKey"]:e["vector"] for e in cache["entries"]}
    if len(vectors)!=len(cache["entries"]) or set(vectors)!={a["objectKey"] for a in catalog["assets"]} or not all(valid(v) for v in vectors.values()):
        raise ValueError("Invalid cache entries")
    req = Request(endpoint.rstrip("/")+"/v1/embeddings",
        data=json.dumps({"model":cache["model"],"input":[query[:8000]],"encoding_format":"float"}).encode(),
        headers={"Content-Type":"application/json"},method="POST")
    # Ignore machine proxy configuration; embedding queries stay local.
    from urllib.request import ProxyHandler
    with build_opener(ProxyHandler({}),NoRedirect()).open(req, timeout=120) as response:
        raw = response.read(16*1024*1024+1)
    if len(raw)>16*1024*1024: raise ValueError("Oversized embedding response")
    result=json.loads(raw)
    if result.get("model")!=cache["resolvedModel"] or len(result.get("data",[]))!=1 or result["data"][0]["index"]!=0:
        raise ValueError("Query embedding model mismatch")
    vec=result["data"][0]["embedding"]
    if not valid(vec): raise ValueError("Query vector invalid")
    return vectors, vec

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--project",type=Path,default=Path.cwd())
    p.add_argument("--query",default="")
    p.add_argument("--category",default="",help="Exact Unity category")
    p.add_argument("--group",default="",help="Group ID")
    p.add_argument("--include-unapproved",action="store_true",help="Include tentative metadata and technical-only assets")
    modes=p.add_mutually_exclusive_group()
    modes.add_argument("--similar",help="Exact seed objectKey")
    modes.add_argument("--groups",action="store_true")
    modes.add_argument("--semantic",action="store_true",help="Explicit local Ollama query; uses cache made in Unity")
    p.add_argument("--limit",type=int,default=20,choices=range(1,201),metavar="1..200")
    args=p.parse_args()
    folder=args.project/"ProjectSettings/GDK/AssetIntelligence"
    c=json.loads((folder/"agent_catalog.json").read_text(encoding="utf-8-sig"))
    validate_catalog(c,folder)
    assets=[a for a in c["assets"] if a["status"]!="rejected" and
            (args.include_unapproved or a["status"]=="approved") and
            (not args.category or a["unityCategory"]==args.category) and
            (not args.group or a["groupId"]==args.group)]
    data={"schemaVersion":1,"catalogCreatedUtc":c["createdUtc"],"scope":c["scopeName"],
        "warning":"Snapshot only. Resolve exact GUID/localId and revalidate source/evidence in Unity before modifying or using an asset."}
    if args.groups:
        valid={a["objectKey"] for a in assets}
        data["groups"]=[dict(g,members=[k for k in g["members"] if k in valid]) for g in c["groups"] if valid.intersection(g["members"])]
    else:
        seed=None
        if args.similar:
            seed=next((x for x in assets if x["objectKey"]==args.similar),None)
            if seed is None: raise ValueError("Seed absent or not allowed by current filters")
        vectors=qvec=None
        if args.semantic:
            if not args.query.strip(): raise ValueError("Semantic mode requires --query")
            cache=json.loads((folder/"retrieval_embeddings.json").read_text(encoding="utf-8-sig"))
            vectors,qvec=local_query(cache,c,args.query)
        hits=rank(assets,args.query,seed,vectors,qvec)
        data["results"]=[{"score":round(s,4),"reason":why,"asset":a} for s,a,why in hits[:args.limit]]
    print(json.dumps(data,ensure_ascii=True,indent=2))

if __name__=="__main__":
    try: main()
    except (OSError,ValueError,KeyError,TypeError) as exc:
        print("Retrieval failed: "+str(exc),file=sys.stderr)
        sys.exit(1)
