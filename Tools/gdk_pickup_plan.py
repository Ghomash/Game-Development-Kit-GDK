"""Plan a Unity pickup scene from an asset brief, then apply the saved plan."""
import argparse
import json
from pathlib import Path
import sys

from gdk_smoke import SmokeRun, save_json


DEFAULT_QUERIES = {"sound": "صدای سکه coin", "effect": "افکت درخشش sparkle"}


def select(run, query, kind, scope, particle=False):
    candidates = run.call("search", "success", query=query, assetKind=kind, scope=scope, limit=20)["assets"]
    if particle:
        candidates = [item for item in candidates if "ParticleSystem" in item.get("vfxSystems", [])]
    candidates = [item for item in candidates if item.get("objectKey") and not item.get("inspectionError")]
    if not candidates:
        raise ValueError(f"No usable {kind} matches {query!r} in {scope}.")
    return candidates[0]


def create_plan(run, args):
    if not args.brief.strip():
        raise ValueError("Provide a Persian description of the pickup appearance.")
    options = [
        ("pickupKey", args.brief, "Sprite", args.scope, False),
        ("soundKey", args.sound_query, "Audio", args.sound_scope, False),
        ("effectKey", args.effect_query, "Prefab", args.effect_scope, True),
    ]
    if args.scan:
        run.call("scan", "success")
    selections = {}
    evidence = []
    for key, query, kind, scope, particle in options:
        item = select(run, query, kind, scope, particle)
        selections[key] = item["objectKey"]
        evidence.append({"role": key, "query": query, "scope": scope, "asset": item})
    run.call("previewPickup", "planned", scenePath=args.scene, pickupCount=args.count, **selections)
    return {
        "schemaVersion": 1, "project": str(run.project), "mode": "singlePickupDemo",
        "brief": args.brief, "pickupCount": args.count, "scenePath": args.scene, "selections": selections, "evidence": evidence,
        "services": ["CurrencySystem", "AudioManager", "FeedbackManager"],
    }


def apply_plan(run, plan):
    if plan.get("schemaVersion") != 1 or plan.get("mode") != "singlePickupDemo":
        raise ValueError("Unsupported pickup plan.")
    if Path(plan["project"]).resolve() != run.project:
        raise ValueError("This plan belongs to a different project. Create a fresh plan for this project.")
    scene = plan["scenePath"]
    keys = plan["selections"]
    if set(keys) != {"pickupKey", "soundKey", "effectKey"} or not all(
        isinstance(value, str) and value.strip() for value in keys.values()
    ):
        raise ValueError("The plan must supply three valid asset identifiers.")
    count = plan.get("pickupCount", 1)
    if count not in (1, 3):
        raise ValueError("Choose one or three pickups.")
    preview = run.call("previewPickup", "planned", scenePath=scene, pickupCount=count, **keys)
    run.call("buildPickup", "applied", scenePath=scene, pickupCount=count, **keys)
    result = run.call("validatePickup", "success", scenePath=scene)
    expected = {item["path"] for item in preview["assets"]}
    if not expected.issubset(result["dependencies"]):
        raise RuntimeError("The saved scene lacks one or more previewed dependencies.")
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("unity", "project", "out"):
        parser.add_argument("--" + name, type=Path, required=True)
    modes = parser.add_subparsers(dest="action", required=True)
    plan_parser = modes.add_parser("plan")
    for field in ("brief", "scope", "scene"):
        plan_parser.add_argument("--" + field, required=True)
    for role, query in DEFAULT_QUERIES.items():
        plan_parser.add_argument(f"--{role}-query", default=query)
        plan_parser.add_argument(f"--{role}-scope", default="Assets")
    plan_parser.add_argument("--count", type=int, choices=(1, 3), default=3)
    plan_parser.add_argument("--scan", action="store_true")
    apply_parser = modes.add_parser("apply")
    apply_parser.add_argument("--plan", type=Path, required=True)
    args = parser.parse_args()
    output = args.out.resolve()
    try:
        output.mkdir(parents=True, exist_ok=False)
    except OSError as error:
        print(error, file=sys.stderr)
        return 1
    run = SmokeRun(args.unity.resolve(), args.project.resolve(), output)
    try:
        if args.action == "plan":
            save_json(output / "PickupPlan.json", create_plan(run, args))
            run.report["status"] = "planned"
        else:
            plan = json.loads(args.plan.read_text(encoding="utf-8-sig"))
            result = apply_plan(run, plan)
            run.report.update({"status": "applied", "scene": result["asset"]})
    except (OSError, ValueError, RuntimeError, KeyError, TypeError) as error:
        run.report.update({"status": "failed", "error": str(error)})
    save_json(output / "PickupPlanReport.json", run.report)
    print(output / "PickupPlanReport.json")
    return 1 if run.report["status"] == "failed" else 0


if __name__ == "__main__":
    sys.exit(main())
