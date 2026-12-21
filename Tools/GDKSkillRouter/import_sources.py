"""Install complete upstream snapshots as inert reference files, not Unity assets."""
import argparse, hashlib, json, os, re, shutil, stat, subprocess, tempfile, zipfile
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parents[2]
SOURCES = {
    "awesome-gamedev-agent-skills": "https://github.com/gamedev-skills/awesome-gamedev-agent-skills.git",
    "game-design-skills-bundle": "https://github.com/Stanestane/game-design-skills-bundle.git",
}
DEST = Path("ThirdParty/AgentSkills")
LICENSE = re.compile(r"^(?:(?:commercial|noncommercial)[-_])?(?:licen[cs]e|copying)(?:[._-].*)?$", re.I)

def digest(b):
    return hashlib.sha256(b).hexdigest()

def validate_path(name):
    p = PurePosixPath(name)
    if not name or "\\" in name or p.is_absolute() or any(x in (".", "..", ".git") or ":" in x or x.endswith((".", " ")) for x in p.parts):
        raise ValueError(f"Unsafe or unsupported path: {name}")
    return p

def read_source(source, url, tmp):
    revision = None
    if source is None:
        source = tmp / "clone"
        subprocess.run(["git", "clone", "--depth", "1", "--", url, str(source)], check=True)
    source = Path(source).resolve()
    if source.is_file():
        with zipfile.ZipFile(source) as z:
            infos = [i for i in z.infolist() if not i.is_dir()]
            paths = [validate_path(i.filename) for i in infos]
            wrapper = bool(paths) and all(len(p.parts)>1 and p.parts[0]==paths[0].parts[0] for p in paths)
            files = {}
            for i,p in zip(infos,paths):
                if stat.S_ISLNK(i.external_attr >> 16):
                    raise ValueError(f"Symlink not supported: {p}")
                rel = str(PurePosixPath(*p.parts[1:]) if wrapper else p)
                if rel in files: raise ValueError(f"Duplicate ZIP path: {rel}")
                files[rel] = z.read(i)
        revision = "zip-sha256:" + digest(source.read_bytes())
    elif source.is_dir():
        if (source / ".git").exists():
            if subprocess.check_output(["git","-C",str(source),"status","--porcelain"]).strip():
                raise ValueError("Source Git checkout is dirty; provide a clean clone or ZIP")
            revision = subprocess.check_output(["git","-C",str(source),"rev-parse","HEAD"],text=True).strip()
            names = subprocess.check_output(["git","-C",str(source),"ls-files","-z"]).decode().split("\0")
            paths = [source / n for n in names if n]
        else:
            paths = [p for p in source.rglob("*") if p.is_file() or p.is_symlink()]
        files={}
        for p in paths:
            rel=str(p.relative_to(source).as_posix())
            validate_path(rel)
            if p.is_symlink() or not p.is_file(): raise ValueError(f"Unsupported special file or submodule: {rel}")
            files[rel]=p.read_bytes()
        revision = revision or "directory-content-sha256:" + digest(json.dumps({k:digest(v) for k,v in sorted(files.items())},sort_keys=True).encode())
    else:
        raise ValueError(f"Source missing: {source}")
    if not any(PurePosixPath(p).name=="SKILL.md" for p in files):
        raise ValueError("Source contains no SKILL.md; use repository ZIP or full checkout")
    folded=set()
    for p in files:
        key=p.casefold()
        if key in folded: raise ValueError(f"Case-insensitive filename collision: {p}")
        folded.add(key)
    return revision, files

def stage_source(name, source, tmp):
    revision, files=read_source(source,SOURCES[name],tmp)
    target=tmp/"snapshot"
    included, excluded={},{}
    for rel,b in sorted(files.items()):
        if LICENSE.match(PurePosixPath(rel).name):
            excluded[rel]=digest(b)
            continue
        p=target/rel
        p.parent.mkdir(parents=True,exist_ok=True)
        p.write_bytes(b)
        included[rel]=digest(b)
    return target,{"source":SOURCES[name],"revision":revision,"files":included,"excluded_license_files":excluded,
                   "file_count":len(included),"skill_count":sum(PurePosixPath(p).name=="SKILL.md" for p in included)}

def tree_hashes(path):
    if any(p.is_symlink() for p in path.rglob("*")): raise ValueError(f"Symlink in destination: {path}")
    return {p.relative_to(path).as_posix():digest(p.read_bytes()) for p in path.rglob("*") if p.is_file()}

def install(root, inputs):
    dest=root/DEST
    dest.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=".gdk-import-",dir=dest) as d:
        tmp=Path(d); staged={}
        for name,source in zip(SOURCES,inputs):
            work=tmp/name; work.mkdir()
            staged[name]=stage_source(name,source,work)
        for name,(path,manifest) in staged.items():
            existing=dest/name
            if existing.exists() and tree_hashes(existing)!=manifest["files"]:
                raise ValueError(f"Existing snapshot differs: {existing}. Back it up and move it out manually before importing.")
        created=[]
        try:
            for name,(path,manifest) in staged.items():
                target=dest/name
                if not target.exists():
                    path.rename(target); created.append(target)
                if tree_hashes(target)!=manifest["files"]: raise ValueError(f"Verification failed: {target}")
            manifest_path=dest/"sources-manifest.json"
            pending=tmp/"manifest.json"
            pending.write_text(json.dumps({n:m for n,(_,m) in staged.items()},indent=2)+"\n",encoding="utf-8")
            os.replace(pending,manifest_path)
        except Exception:
            for path in created: shutil.rmtree(path)
            raise
    return {n:m for n,(_,m) in staged.items()}

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--root",type=Path,default=ROOT)
    p.add_argument("--awesome",type=Path); p.add_argument("--bundle",type=Path)
    p.add_argument("--download",action="store_true",help="Clone missing inputs from GitHub using normal Git/TLS")
    a=p.parse_args()
    if not a.download and not (a.awesome and a.bundle): p.error("provide both local sources or --download")
    root=a.root.resolve()
    if not (root/"Assets/GDK/Skills").is_dir(): p.error("not a GDK project root")
    try:
        manifests=install(root,[a.awesome,a.bundle])
        from router import build_catalog
        catalog=build_catalog(root)
        print(json.dumps({"imported":{n:{k:m[k] for k in ("revision","file_count","skill_count")} for n,m in manifests.items()},"catalog_entries":len(catalog["entries"])},indent=2))
    except (ValueError,OSError,subprocess.CalledProcessError,zipfile.BadZipFile) as e:
        p.exit(1,f"Import failed: {e}\n")
if __name__=="__main__": main()
