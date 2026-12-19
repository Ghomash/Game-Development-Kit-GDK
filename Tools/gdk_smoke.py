"""Run GDK integration checks in a Unity project and preserve each response."""
import argparse
import json
from pathlib import Path
import subprocess
import sys
import time

AI_PATH = "Assets/GameKit/AI"
DEFAULT_VARIANT = {
    "pickupKey": "Assets/GDK/Assets/GUI Kit Casual Game/ResourcesData/Sprite/Pass/pass_btn_collect.png",
    "soundKey": "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/Objects/Coins2.wav",
    "effectKey": "Assets/GDK/Assets/Epic Toon FX/Prefabs/Interactive/Loot/ItemSparkle/ItemSparkleBlue.prefab",
}


def save_json(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


class SmokeRun:
    def __init__(self, unity, project, folder):
        self.launcher = Path(__file__).with_name("gdk_gateway.py")
        self.unity = unity
        self.project = project
        self.folder = folder
        self.report = {"status": "in_progress", "steps": [], "playMode": "pending"}

    def call(self, operation, status, **arguments):
        prefix = self.folder / f"{len(self.report['steps']) + 1:02d}-{operation}"
        request = prefix.with_suffix(".request.json")
        log = prefix.with_suffix(".unity.log")
        response = prefix.with_suffix(".response.json")
        save_json(request, {"schemaVersion": 1, "operation": operation, **arguments})
        start = time.monotonic()
        command = [
            sys.executable, str(self.launcher), "--unity", str(self.unity),
            "--project", str(self.project), "--request", str(request), "--log", str(log),
        ]
        run = subprocess.run(command, stdout=subprocess.PIPE, check=False)
        try:
            result = json.loads(run.stdout)
        except ValueError as error:
            result = {"status": "invalid_response", "message": str(error)}
        save_json(response, result)
        self.report["steps"].append({
            "operation": operation, "expectedStatus": status,
            "actualStatus": result.get("status"), "exitCode": run.returncode,
            "wallSeconds": round(time.monotonic() - start, 3),
            "response": response.name, "log": log.name,
        })
        if result.get("status") != status or run.returncode != (1 if status == "error" else 0):
            raise RuntimeError(f"{operation}: expected {status}; see {response.name} and {log.name}.")
        return result

    def build(self, scene, assets, visual_root=None):
        plan = self.call("previewPickup", "planned", scenePath=scene, **assets)
        keys = [item["objectKey"] for item in plan["assets"]]
        paths = {item["path"] for item in plan["assets"]}
        if len(keys) != 3 or len(set(keys)) != 3 or not all(keys):
            raise RuntimeError("The preview did not resolve three distinct asset identities.")
        visual_path = plan["assets"][0]["path"]
        if visual_root is not None and not visual_path.startswith(visual_root + "/"):
            raise RuntimeError(f"Selected Sprite {visual_path} is outside {visual_root}.")
        resolved = dict(zip(("pickupKey", "soundKey", "effectKey"), keys))
        self.call("buildPickup", "applied", scenePath=scene, **resolved)
        validation = self.call("validatePickup", "success", scenePath=scene)
        if not paths.issubset(validation["dependencies"]):
            raise RuntimeError(f"Saved scene {scene} lacks one or more previewed asset paths.")
        return set(validation["dependencies"]), visual_path

    def execute(self, tag, variant, edit_only):
        first = self.call("scan", "success")
        repeat = self.call("scan", "success")
        if first["scannedRecords"] < 1 or repeat["scannedRecords"] != first["scannedRecords"] or repeat["reusedRecords"] < 1:
            raise RuntimeError("Repeated scan did not reproduce the count and reuse records.")
        self.report["scan"] = {
            "records": first["scannedRecords"], "reused": repeat["reusedRecords"],
            "firstMilliseconds": first["scanElapsedMilliseconds"],
            "secondMilliseconds": repeat["scanElapsedMilliseconds"],
        }
        search = self.call("search", "success", query="EmojiOne_0", limit=8)
        key = next((item["objectKey"] for item in search["assets"] if item.get("objectName") == "EmojiOne_0"), None)
        if not key:
            raise RuntimeError("Search did not return the reference Sprite.")
        inspected = self.call("inspect", "success", assetKey=key)
        if inspected["assets"][0].get("objectKey") != key:
            raise RuntimeError("Inspect returned the wrong sub-asset identity.")
        self.call("inspect", "error", assetKey="00000000000000000000000000000000:0")
        first_scene = f"{AI_PATH}/PickupSmoke_{tag}_A.unity"
        second_scene = f"{AI_PATH}/PickupSmoke_{tag}_B.unity"
        self.report["scenes"] = [first_scene, second_scene]
        _, first_visual = self.build(first_scene, {"pickupKey": key})
        _, second_visual = self.build(second_scene, variant)
        if first_visual == second_visual:
            raise RuntimeError("Both scenes reference the same pickup image source.")
        comparison = self.call("compareScenes", "success", scenePath=first_scene, secondScenePath=second_scene)
        dependencies = set(comparison["dependencies"])
        if f"first | {first_visual}" not in dependencies or f"second | {second_visual}" not in dependencies:
            raise RuntimeError("The two pickup image sources are not isolated in scene dependencies.")
        if edit_only:
            return

        self.report["playMode"] = "in_progress"
        for scene in (first_scene, second_scene):
            self.call("playPickup", "passed_play_mode", scenePath=scene)
        self.report["playMode"] = "passed"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("unity", "project", "out"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--variant", type=Path, help="JSON with pickupKey, soundKey and effectKey")
    parser.add_argument("--edit-only", action="store_true", help="Run without entering Play Mode")
    args = parser.parse_args()
    folder = args.out.resolve()
    run = SmokeRun(args.unity.resolve(), args.project.resolve(), folder)
    try:
        folder.mkdir(parents=True, exist_ok=False)
    except OSError as error:
        print(error, file=sys.stderr)
        return 1
    try:
        import uuid
        variant = DEFAULT_VARIANT if args.variant is None else json.loads(args.variant.read_text(encoding="utf-8-sig"))
        if not isinstance(variant, dict) or set(variant) != set(DEFAULT_VARIANT) or not all(
            isinstance(value, str) and value.strip() for value in variant.values()
        ):
            raise ValueError("Variant must supply pickupKey, soundKey and effectKey.")
        run.execute(uuid.uuid4().hex[:12], variant, args.edit_only)
        run.report["status"] = "passed_edit_mode" if args.edit_only else "passed_play_mode"
    except (OSError, ValueError, RuntimeError, KeyError, TypeError, IndexError) as error:
        run.report.update({"status": "failed", "error": str(error)})
        if run.report["playMode"] == "in_progress":
            run.report["playMode"] = "failed"
    save_json(folder / "SmokeReport.json", run.report)
    print(folder / "SmokeReport.json")
    return 0 if run.report["status"] in ("passed_edit_mode", "passed_play_mode") else 1


if __name__ == "__main__":
    sys.exit(main())
