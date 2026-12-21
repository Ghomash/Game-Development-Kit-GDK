#!/usr/bin/env python3
"""Plan/apply/restore native GDK top-level menu routes. Never overwrite .meta files."""
import argparse, hashlib, json, os, re, shutil, sys, tempfile
from pathlib import Path
from menu_routes import OLD,NEW,route,info
BASE=Path("Assets/GDK/GameKit/Editor")
BACKUP=Path("Library/GDKWorkbench/MenuMigration")
DOC_ROOTS=(Path("Assets/GDK/GameKit/Documentation"),Path("Assets/GDK/Documentation/PackageDocs"),Path("Assets/GDK/Skills"))
EXPLICIT=(Path("AGENTS.md"),Path("Assets/GDK/GameKit/README_GDK.md"))
GATEWAY=Path("Tools/VisualIntelligence")
def allowed(rel):
 return rel.is_relative_to(BASE) or rel in EXPLICIT or any(rel.is_relative_to(d) and rel.suffix==".md" for d in DOC_ROOTS) or rel.is_relative_to(GATEWAY) and rel.suffix==".py"

# Lex comments and strings explicitly, so comments and textual examples are untouched.
TOKEN=re.compile(r'//[^\r\n]*|/\*[\s\S]*?\*/|\$?@"(?:""|[^"])*"|\$?"(?:\\.|[^"\\])*"|\x27(?:\\.|[^\x27\\])*\x27|[A-Za-z_]\w*|[^\s]',re.M)
ATTR=re.compile(r'^MenuItem(?:Attribute)?$')
def sha(b):return hashlib.sha256(b).hexdigest()
def decode(b):return b.decode("utf-8-sig"),b.startswith(b"\xef\xbb\xbf")
def encode(s,bom):return (b"\xef\xbb\xbf" if bom else b"")+s.encode("utf-8")
def lex(s):return [m for m in TOKEN.finditer(s) if not m.group().startswith(("//","/*"))]
def literal(t):
 if t.startswith('"') and t.endswith('"') and '\\' not in t:return t[1:-1]
 return None
def attributes(s):
 ts=lex(s); found=[];unresolved=[]
 for i,t in enumerate(ts):
  if not ATTR.fullmatch(t.group()) or i+2>=len(ts) or ts[i+1].group()!="(":continue
  # Only attributes, not regular method calls named MenuItem.
  j=i-1
  while j>=0 and ts[j].group() in (".","UnityEditor","global",":"):j-=1
  if j<0 or ts[j].group() not in ("[",","):continue
  a=ts[i+2];v=literal(a.group())
  if v is None or i+3>=len(ts) or ts[i+3].group() not in (",",")"):
   unresolved.append({"line":s.count("\n",0,t.start())+1,"expression":s[a.start():min(a.start()+100,len(s))].splitlines()[0]});continue
  found.append((v,a.start(),a.end()))
 return found,unresolved
def shortcut(p):
 # Unity hotkeys are appended after a space, e.g. %g, #g, _g.
 m=re.search(r" (?:[%#&]+\S+|_\S+)$",p)
 return (p[:m.start()],m.group()) if m else (p,"")
def plan(root):
 base=root/BASE
 if not base.is_dir():raise ValueError("GDK Editor source folder not found")
 files={};unresolved=[];legacy={};existing=set()
 for p in sorted(base.rglob("*.cs")):
  if "Workbench" in p.relative_to(base).parts:continue
  if p.is_symlink():raise ValueError(f"symlink not supported: {p}")
  b=p.read_bytes();s,bom=decode(b);attrs,unknown=attributes(s);files[p]=(b,s,bom)
  unresolved.extend(dict(x,file=p.relative_to(root).as_posix()) for x in unknown)
  for v,_,_ in attrs:
   raw,_=shortcut(v)
   if raw.startswith(OLD):legacy[raw]=NEW+route(raw[len(OLD):])
   elif raw.startswith(NEW):existing.add(raw)
 if len(set(legacy.values()))!=len(legacy):raise ValueError("Two legacy paths resolve to the same destination; extend menu_routes.py")
 collisions=set(legacy.values())&existing
 if collisions:raise ValueError("Destination already registered: "+", ".join(sorted(collisions)))
 changes={}
 # Update exact references as well as attribute arguments in GDK-owned Editor code.
 for p,(b,s,bom) in files.items():
  edits=[]
  for t in lex(s):
   v=literal(t.group())
   if v is None:continue
   raw,suffix=shortcut(v)
   if raw in legacy:edits.append((t.start(),t.end(),'"'+legacy[raw]+suffix+'"'))
  if edits:
   for a,z,new in reversed(edits):s=s[:a]+new+s[z:]
   changes[p]=(b,encode(s,bom))
 # Update exact known menu references in installed GDK guidance and Visual Intelligence CLI.
 # No generated results, vendor sources, or unrelated project files are touched.
 if legacy:
  pattern=re.compile(r"(?<![A-Za-z0-9_/])(?:"+"|".join(re.escape(k) for k in sorted(legacy,key=len,reverse=True))+r")(?![A-Za-z0-9_/])")
  candidates=[root/p for p in EXPLICIT]
  for d in DOC_ROOTS:candidates.extend((root/d).rglob("*.md"))
  candidates.extend((root/GATEWAY).rglob("*.py"))
  for p in sorted(set(candidates)):
   if not p.is_file() or p.is_symlink():continue
   rel=p.relative_to(root)
   if not allowed(rel) or "Precomputed" in rel.parts:continue
   b=p.read_bytes()
   try:s,bom=decode(b)
   except UnicodeDecodeError:continue
   n=pattern.sub(lambda m:legacy[m.group()],s)
   if n!=s:changes[p]=(b,encode(n,bom))
 return changes,legacy,unresolved
def write_atomic(p,b):
 fd,tmp=tempfile.mkstemp(prefix=".gdk-menu-",dir=p.parent)
 try:
  with os.fdopen(fd,"wb") as f:f.write(b)
  if p.exists():os.chmod(tmp,p.stat().st_mode)
  os.replace(tmp,p)
 finally:
  if os.path.exists(tmp):os.unlink(tmp)
def apply(root,changes,legacy,unresolved):
 if not changes:return
 bdir=root/BACKUP
 if bdir.exists():raise ValueError("Migration backup already exists. Restore first or archive backup manually.")
 # Persist complete backups before touching any source.
 bdir.mkdir(parents=True)
 records=[]
 for p,(old,new) in changes.items():
  rel=p.relative_to(root);dst=bdir/"original"/rel;dst.parent.mkdir(parents=True,exist_ok=True);dst.write_bytes(old)
  records.append({"path":rel.as_posix(),"before":sha(old),"after":sha(new)})
 (bdir/"manifest.json").write_text(json.dumps({"files":records,"routes":legacy,"unresolved":unresolved},indent=2),encoding="utf-8")
 if any(p.read_bytes()!=old for p,(old,new) in changes.items()):raise ValueError("Source changed during migration; no writes performed.")
 completed=[]
 try:
  for p,(old,new) in changes.items():write_atomic(p,new);completed.append(p)
 except BaseException:
  for p in completed:write_atomic(p,changes[p][0])
  raise
def restore(root):
 bdir=root/BACKUP
 m=json.loads((bdir/"manifest.json").read_text(encoding="utf-8"));pending=[]
 for r in m["files"]:
  rel=Path(r["path"])
  if rel.is_absolute() or ".." in rel.parts or not allowed(rel):raise ValueError("Invalid backup path")
  p=root/rel;original=bdir/"original"/rel
  if p.is_symlink() or sha(original.read_bytes())!=r["before"]:raise ValueError("Invalid backup: "+str(rel))
  h=sha(p.read_bytes())
  if h not in (r["after"],r["before"]):raise ValueError("Source changed since migration; refusing to overwrite: "+str(rel))
  if h==r["after"]:pending.append((p,original.read_bytes()))
 for p,b in pending:write_atomic(p,b)
 shutil.rmtree(bdir);print("Restored",len(pending),"files.")
def main():
 p=argparse.ArgumentParser();p.add_argument("command",choices=["plan","apply","restore"],default="plan",nargs="?");p.add_argument("--root",type=Path,default=Path(__file__).resolve().parents[2]);p.add_argument("--json",action="store_true");a=p.parse_args();root=a.root.resolve()
 if a.command=="restore":restore(root);return
 changes,legacy,unresolved=plan(root)
 report={"command":a.command,"commands":len(legacy),"changed_files":len(changes),"editor_files":sum(p.relative_to(root).is_relative_to(BASE) for p in changes),"guidance_files":sum(not p.relative_to(root).is_relative_to(BASE) for p in changes),"unresolved_expressions":unresolved,"routes":[info(k[len(OLD):]) for k in sorted(legacy)]}
 if a.command=="apply":apply(root,changes,legacy,unresolved)
 if a.json:print(json.dumps(report,indent=2))
 else:
  for r in report["routes"]:print(r["oldPath"]," -> ",r["newPath"])
  print(f"{report['commands']} menu paths, {report['changed_files']} source files; {len(unresolved)} unresolved expression(s).")
  if unresolved:print("Unresolved expressions were not changed; Workbench may still discover them at runtime.")
  if a.command=="plan":print("Dry run only. Close Unity before 'apply'.")
if __name__=="__main__":
 try:main()
 except (OSError,ValueError) as e:print("ERROR:",e,file=sys.stderr);raise SystemExit(1)
