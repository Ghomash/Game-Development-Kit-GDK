"""Generate and validate the GDK asset recognition templates."""
import argparse
import json
from pathlib import Path
import sys

from gdk_smoke import SmokeRun, save_json


MANIFEST = Path("Assets/GDK/GameKit/Templates/AssetRecognitionTemplates.json")
OUTPUT_ROOT = "Assets/GameKit/AI/Templates"


def resolve(run, role, expected):
    if role == "pickupKey":
        folder = expected["path"].rsplit("/", 1)[0]
        results = run.call("search", "success", query=expected["name"], scope=folder,
                           assetKind="Sprite", limit=20)["assets"]
        match = next((item for item in results if item["path"] == expected["path"]
                      and item["objectName"] == expected["name"]), None)
        if match is None or not match.get("objectKey"):
            raise RuntimeError(f"Sprite was not found in the catalog: {expected['name']}")
        lookup = match["objectKey"]
    else:
        lookup = expected["path"]

    asset = run.call("inspect", "success", assetKey=lookup)["assets"][0]
    key = asset.get("objectKey", "")
    if (asset["path"] != expected["path"] or key.split(":")[0] != expected["guid"]
            or not key or asset.get("inspectionError")):
        raise RuntimeError(f"Asset identity did not match {role}: {expected['path']}")
    if role == "pickupKey" and (asset.get("objectName") != expected["name"] or asset.get("assetType") != 5):
        raise RuntimeError(f"Wrong Sprite sub-asset for {expected['name']}")
    if role == "soundKey" and asset.get("assetType") != 6:
        raise RuntimeError("The chosen sound did not resolve to an AudioClip.")
    if role == "effectKey" and "ParticleSystem" not in asset.get("vfxSystems", []):
        raise RuntimeError("The chosen effect did not resolve to a particle prefab.")
    return key


def verify_template(run, template, play):
    count = template["count"]
    keys = {role: resolve(run, role, expected) for role, expected in template["assets"].items()}
    scene = f"{OUTPUT_ROOT}/{template['id']}.unity"
    preview = run.call("previewPickup", "planned", scenePath=scene, pickupCount=count, **keys)
    ordered_keys = [keys[role] for role in ("pickupKey", "soundKey", "effectKey")]
    if [asset["objectKey"] for asset in preview["assets"]] != ordered_keys:
        raise RuntimeError("Preview did not preserve the requested asset identities.")

    if not (run.project / scene).is_file():
        run.call("buildPickup", "applied", scenePath=scene, pickupCount=count, **keys)
    saved = run.call("validatePickup", "success", scenePath=scene)
    expected_bound_keys = [keys["pickupKey"]] * count + ordered_keys[1:]
    if saved.get("pickupCount") != count or saved.get("boundAssetKeys") != expected_bound_keys:
        raise RuntimeError(f"Saved scene {scene} differs from the template. Inspect its boundAssetKeys.")
    if not {asset["path"] for asset in template["assets"].values()}.issubset(saved["dependencies"]):
        raise RuntimeError(f"Saved scene {scene} is missing one or more asset dependencies.")
    if play:
        run.call("playPickup", "passed_play_mode", scenePath=scene)
    return {"id": template["id"], "scene": scene, "count": count, "boundAssetKeys": expected_bound_keys}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("unity", "project", "out"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--play", action="store_true", help="Also run the behavioural Play Mode check")
    args = parser.parse_args()
    output = args.out.resolve()
    try:
        output.mkdir(parents=True, exist_ok=False)
    except OSError as error:
        print(error, file=sys.stderr)
        return 1
    run = SmokeRun(args.unity.resolve(), args.project.resolve(), output)
    report = {"status": "failed", "templates": [], "playMode": args.play}
    try:
        manifest = json.loads((run.project / MANIFEST).read_text(encoding="utf-8-sig"))
        if manifest.get("schemaVersion") != 1 or not manifest.get("templates"):
            raise ValueError("Invalid asset recognition template manifest.")
        scan = run.call("scan", "success")
        report["scannedRecords"] = scan["scannedRecords"]
        for template in manifest["templates"]:
            report["templates"].append(verify_template(run, template, args.play))
        report["status"] = "passed_play_mode" if args.play else "passed_edit_mode"
    except (OSError, ValueError, RuntimeError, TypeError, KeyError, IndexError) as error:
        report["error"] = str(error)

    report["steps"] = run.report["steps"]
    save_json(output / "TemplateVerificationReport.json", report)
    print(output / "TemplateVerificationReport.json")
    return 0 if report["status"].startswith("passed_") else 1


if __name__ == "__main__":
    sys.exit(main())
