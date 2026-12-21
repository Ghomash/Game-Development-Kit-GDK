"""Validate the handoff contract, never claim a real Unity test passed."""
import argparse,json
from pathlib import Path

def validate(data):
    errors=[]
    def required_text(obj,key,where):
        if not isinstance(obj.get(key),str) or not obj[key].strip(): errors.append(f"{where}.{key}: nonempty string required")
    if not isinstance(data,dict): return ["Expected JSON object"]
    for field in ("design_intent","player_problem","hypothesis"): required_text(data,field,"brief")
    tasks=data.get("tasks",[])
    if not isinstance(tasks,list) or not tasks: return errors+["tasks: nonempty array required"]
    seen=set()
    for i,t in enumerate(tasks):
        where=f"tasks[{i}]"
        if not isinstance(t,dict): errors.append(where+": expected object"); continue
        for field in ("id","intent","implementation_target","rollback"): required_text(t,field,where)
        tid=t.get("id")
        if isinstance(tid,str) and tid in seen: errors.append(where+": duplicate ID")
        deps=t.get("depends_on")
        if not isinstance(deps,list) or any(not isinstance(d,str) or d not in seen for d in deps): errors.append(where+": dependencies must reference earlier tasks")
        if isinstance(tid,str): seen.add(tid)
        for field in ("inspected_evidence","acceptance_checks","assets","test_evidence"):
            if not isinstance(t.get(field),list): errors.append(where+"."+field+": array required")
        if not t.get("acceptance_checks"): errors.append(where+": acceptance checks required")
        if t.get("status") not in {"planned","dry_run","applied","tested_pass","tested_fail","blocked"}: errors.append(where+": invalid status")
        if t.get("status") in {"applied","tested_pass","tested_fail"} and not t.get("inspected_evidence"): errors.append(where+": inspected evidence required")
        if t.get("status") in {"tested_pass","tested_fail"} and not t.get("test_evidence"): errors.append(where+": test evidence required")
    return errors
if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__); p.add_argument("file",type=Path); a=p.parse_args()
    errors=validate(json.loads(a.file.read_text(encoding="utf-8")))
    print(json.dumps({"valid":not errors,"errors":errors,"note":"Structural validation only; not Unity test evidence."},indent=2))
    raise SystemExit(bool(errors))
