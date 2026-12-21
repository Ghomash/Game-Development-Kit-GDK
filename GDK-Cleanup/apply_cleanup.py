"""Checked Git patch for GDK fa83cbd. Close Unity before apply/restore.
Patch/manifest must remain together. Default plan has no project writes.
"""
from pathlib import Path
import argparse, json, os, re, subprocess, sys
HERE=Path(__file__).resolve().parent
PATCH=HERE/'GDK_cleanup_fa83cbd.patch'
REMOVED=json.loads((HERE/'removed_code.json').read_text())
def git(root,*args):
    return subprocess.run(['git','-C',str(root),*args],check=True,text=True,capture_output=True).stdout
def check_references(root):
    deleted={x['path'] for x in REMOVED}
    deleted |= {x+'.meta' for x in list(deleted)}
    changed={'Assets/GDK/GameKit/Editor/GameKitStage11To14Checks.cs','Assets/GDK/GameKit/Editor/GameKitProjectWizard.cs'}
    guids={x['guid'].encode():x['path'] for x in REMOVED}
    types={t:x['path'] for x in REMOVED for t in x['types']}
    exts={'.unity','.prefab','.asset','.controller','.anim','.overridecontroller','.playable','.json','.asmdef','.asmref','.meta','.mat','.spriteatlas','.preset','.mask','.guiskin','.rendertexture'}
    problems=[]
    for base in ('Assets','ProjectSettings','Packages'):
        path=root/base
        if not path.exists():continue
        for p in path.rglob('*'):
            if not p.is_file():continue
            rel=p.relative_to(root).as_posix()
            if rel in deleted or rel in changed:continue
            ext=p.suffix.lower()
            if ext not in exts and ext!='.cs':continue
            try:
                b=p.read_bytes()
                if ext=='.cs':
                    words=set(re.findall(r'\b\w+\b',b.decode('utf-8-sig',errors='replace')))
                    for t in sorted(words&types.keys()):problems.append((rel,t,types[t]))
                else:
                    # Binary serialized assets can contain ASCII GUIDs, but other formats cannot be proven safe.
                    for g,source in guids.items():
                        if g in b:problems.append((rel,g.decode(),source))
            except OSError as e:raise RuntimeError('Cannot read '+rel) from e
    return problems
def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('action',choices=['plan','apply','restore'],nargs='?',default='plan')
    parser.add_argument('--project',type=Path,default=Path.cwd())
    a=parser.parse_args();root=a.project.resolve()
    try:
        top=Path(git(root,'rev-parse','--show-toplevel').strip()).resolve()
        if top!=root:raise RuntimeError('Specify exact Unity Git root.')
        if not (root/'Assets/GDK/GameKit/Runtime').is_dir():raise RuntimeError('Not GDK Unity root.')
        opts=['--index']
        if a.action=='restore':opts+=['--reverse']
        git(root,'apply','--check',*opts,str(PATCH))
        if a.action!='restore':
            problems=check_references(root)
            if problems:
                for p,t,source in problems[:100]:print(f'BLOCKED: {p} -> {t} ({source})')
                print(f'{len(problems)} remaining reference(s). Back up and review them. No changes applied.')
                return 2
        if a.action=='plan':
            print(git(root,'apply','--stat',str(PATCH)))
            print('PASS: patch and local source/YAML reference preflight. Unity compile not tested. No changes made.')
            return 0
        # --index requires untouched index/worktree for affected files, stages patch. Never pushes.
        git(root,'apply',*opts,str(PATCH))
        print('PASS: '+a.action+' completed and staged. Inspect git diff --cached; no commit/push performed.')
        return 0
    except (subprocess.CalledProcessError,RuntimeError,OSError) as e:
        print('BLOCKED: '+(e.stderr if isinstance(e,subprocess.CalledProcessError) else str(e)),file=sys.stderr)
        return 2
if __name__=='__main__':sys.exit(main())
