"""Verify one shared GDK pickup mechanic in two independent Unity projects."""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import sys
import uuid

from gdk_smoke import AI_PATH, DEFAULT_VARIANT, SmokeRun, save_json


RUNTIME_ROOT = "Assets/GDK/GameKit/Runtime"
SHARED_SOURCES = tuple(f"{RUNTIME_ROOT}/{path}" for path in (
    "Core/PickupDemo.cs",
    "Economy/CurrencySystem.cs",
    "Audio/AudioManager.cs",
    "Feedback/FeedbackManager.cs",
))


def shared_source_hashes(project):
    return {
        path: hashlib.sha256((project / path).read_bytes().replace(b"\r\n", b"\n")).hexdigest()
        for path in SHARED_SOURCES
    }


def verify_projects(baseline, target, external_root):
    if baseline == target:
        raise ValueError("Provide two distinct Unity projects.")
    for project in (baseline, target):
        if not (project / "ProjectSettings/ProjectVersion.txt").is_file():
            raise ValueError(f"Missing ProjectVersion.txt in {project}.")
    parts = PurePosixPath(external_root).parts
    if (len(parts) < 2 or parts[0] != "Assets" or parts[1] in ("GDK", "GameKit")
            or "\\" in external_root or ".." in parts or "/".join(parts) != external_root):
        raise ValueError("Provide a distinct graphics package folder under Assets in the target project.")
    package = (target / external_root).resolve()
    if not package.is_relative_to(target / "Assets") or not package.is_dir():
        raise ValueError(f"The target project is missing the graphics folder {external_root}.")
    baseline_hashes = shared_source_hashes(baseline)
    target_hashes = shared_source_hashes(target)
    differences = [path for path in SHARED_SOURCES if baseline_hashes[path] != target_hashes[path]]
    if differences:
        raise ValueError("GDK pickup sources differ between projects: " + ", ".join(differences))
    return baseline_hashes


def inspect_dependency_isolation(baseline, target, original_visual, imported_visual, external_root):
    if original_visual in target or imported_visual in baseline:
        raise RuntimeError("The projects share one of the selected pickup image dependencies.")
    unexpected = [path for path in baseline if path.startswith(external_root + "/")]
    if unexpected:
        raise RuntimeError("Baseline scene depends on the target graphics package: " + ", ".join(sorted(unexpected)))
    shared_runtime = sorted(path for path in baseline & target if path.startswith(RUNTIME_ROOT + "/"))
    missing = set(SHARED_SOURCES).difference(shared_runtime)
    if missing:
        raise RuntimeError("Saved scenes lack shared GDK script dependencies: " + ", ".join(sorted(missing)))
    return shared_runtime


def execute_project(unity, project, folder, scene, choices, visual_root, edit_only):
    folder.mkdir()
    run = SmokeRun(unity, project, folder)
    try:
        scan = run.call("scan", "success")
        if scan["scannedRecords"] < 1:
            raise RuntimeError("The Unity catalog is empty.")
        dependencies, visual = run.build(scene, choices, visual_root)
        if not edit_only:
            run.report["playMode"] = "in_progress"
            run.call("playPickup", "passed_play_mode", scenePath=scene)
            run.report["playMode"] = "passed"
        run.report.update({"status": "passed_edit_mode" if edit_only else "passed_play_mode",
                           "visual": visual, "scene": scene, "scan": scan})
        return dependencies, visual
    except Exception as error:
        run.report.update({"status": "failed", "error": str(error)})
        if run.report["playMode"] == "in_progress":
            run.report["playMode"] = "failed"
        raise
    finally:
        save_json(folder / "SmokeReport.json", run.report)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("unity", "baseline", "target", "variant", "out"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--external-root", required=True, help="Imported graphics folder, such as Assets/SpacePack")
    parser.add_argument("--edit-only", action="store_true")
    args = parser.parse_args()
    output = args.out.resolve()
    try:
        output.mkdir(parents=True, exist_ok=False)
    except OSError as error:
        print(error, file=sys.stderr)
        return 1

    report = {"status": "failed", "externalRoot": args.external_root, "mode": "edit" if args.edit_only else "play"}
    try:
        baseline, target = args.baseline.resolve(), args.target.resolve()
        root = args.external_root.rstrip("/")
        variant = json.loads(args.variant.read_text(encoding="utf-8-sig"))
        if not isinstance(variant, dict) or set(variant) != set(DEFAULT_VARIANT) or not all(
            isinstance(value, str) and value.strip() for value in variant.values()
        ):
            raise ValueError("Variant must supply pickupKey, soundKey and effectKey.")
        report["sharedSourceHashes"] = verify_projects(baseline, target, root)
        tag = uuid.uuid4().hex[:12]
        first_scene = f"{AI_PATH}/PickupPortability_{tag}_Baseline.unity"
        second_scene = f"{AI_PATH}/PickupPortability_{tag}_Target.unity"
        first, first_visual = execute_project(args.unity.resolve(), baseline, output / "baseline", first_scene, {}, None, args.edit_only)
        second, second_visual = execute_project(args.unity.resolve(), target, output / "target", second_scene, variant, root, args.edit_only)
        report["sharedRuntimeDependencies"] = inspect_dependency_isolation(first, second, first_visual, second_visual, root)
        report.update({"status": "passed_edit_mode" if args.edit_only else "passed_play_mode",
                       "baselineVisual": first_visual, "targetVisual": second_visual})
    except (OSError, ValueError, RuntimeError, KeyError, TypeError, IndexError) as error:
        report["error"] = str(error)

    save_json(output / "PortabilityReport.json", report)
    print(output / "PortabilityReport.json")
    return 0 if report["status"].startswith("passed_") else 1


if __name__ == "__main__":
    sys.exit(main())
