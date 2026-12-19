"""Measure ranked GDK search results using expected Unity asset paths."""
import argparse
import json
from pathlib import Path
import sys

from gdk_smoke import SmokeRun, save_json


ASSET_KINDS = {
    "Prefab": 1, "Texture": 4, "Sprite": 5, "Audio": 6,
    "Material": 2, "Shader": 3, "Model": 12, "PrefabVariant": 13,
}


def evaluate_case(run, case, limit):
    query, scope, kind = (case[field] for field in ("query", "scope", "assetKind"))
    expected = case["expected"]
    accepted_rank = case["maxRank"]
    if kind not in ASSET_KINDS or not isinstance(accepted_rank, int) or not 1 <= accepted_rank <= limit:
        raise ValueError(f"{case['id']}: unsupported kind or maxRank outside result limit.")
    hits = run.call("search", "success", query=query, scope=scope, assetKind=kind, limit=limit)["assets"]
    outside = [
        item["path"] for item in hits
        if not item["path"].startswith(scope.rstrip("/") + "/") or item["assetType"] != ASSET_KINDS[kind]
    ]
    rank = next((index for index, item in enumerate(hits, 1)
                 if item["path"] == expected["path"]
                 and (not expected.get("objectName") or item["objectName"] == expected["objectName"])), None)
    return {
        "id": case["id"], "query": query, "scope": scope, "assetKind": kind,
        "expected": expected, "rank": rank, "maxRank": accepted_rank,
        "outOfFilterPaths": outside, "passed": not outside and rank is not None and rank <= accepted_rank,
        "results": [{"path": item["path"], "objectName": item.get("objectName"), "objectKey": item.get("objectKey")}
                    for item in hits],
    }


def seed_reviews(run, samples, cases):
    needed = {case["expected"]["path"] for case in cases if case.get("reviewRequired")}
    applicable = [item for item in samples if item["sourcePath"] in needed]
    if needed.difference(item["sourcePath"] for item in applicable):
        raise ValueError("A review-dependent case is missing its review sample.")
    reviews = []
    for sample in applicable:
        response = run.call("inspect", "success", assetKey=sample.get("objectKey", sample["sourcePath"]))
        asset = response["assets"][0]
        if asset["path"] != sample["sourcePath"]:
            raise RuntimeError("Review sample resolved to a different source asset.")
        if asset.get("reviewStatus") == "current":
            continue
        review = {key: value for key, value in sample.items() if key not in ("sourcePath", "objectKey", "contentFingerprint")}
        review.update(objectKey=asset["objectKey"], contentFingerprint=asset["contentFingerprint"])
        reviews.append(review)
    if reviews:
        run.call("recordReviews", "success", reviews=reviews)
    return len(reviews)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("unity", "project", "out", "cases"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--review-samples", type=Path, help="Register supplied samples before review-dependent cases")
    parser.add_argument("--limit", type=int, default=10)
    args = parser.parse_args()
    folder = args.out.resolve()
    try:
        folder.mkdir(parents=True, exist_ok=False)
    except OSError as error:
        print(error, file=sys.stderr)
        return 1

    report = {"status": "failed", "cases": [], "skipped": []}
    run = SmokeRun(args.unity.resolve(), args.project.resolve(), folder)
    try:
        if not 1 <= args.limit <= 100:
            raise ValueError("Limit must be between 1 and 100.")
        cases = json.loads(args.cases.read_text(encoding="utf-8-sig"))["cases"]
        if not cases:
            raise ValueError("At least one search case is required.")
        report["scan"] = run.call("scan", "success")["scannedRecords"]
        for case in cases:
            if case.get("reviewRequired"):
                if not args.review_samples:
                    report["skipped"].append(case["id"])
                continue
            report["cases"].append(evaluate_case(run, case, args.limit))
        if args.review_samples:
            samples = json.loads(args.review_samples.read_text(encoding="utf-8-sig"))["samples"]
            report["recordedReviews"] = seed_reviews(run, samples, cases)
            for case in cases:
                if case.get("reviewRequired"):
                    report["cases"].append(evaluate_case(run, case, args.limit))

        results = report["cases"]
        if not results:
            raise ValueError("No search cases ran.")
        report["metrics"] = {
            "evaluated": len(results), "passed": sum(case["passed"] for case in results),
            "hitAt1": sum(case["rank"] == 1 for case in results) / len(results),
            "hitAtLimit": sum(case["rank"] is not None for case in results) / len(results),
            "meanReciprocalRank": sum(1 / case["rank"] if case["rank"] else 0 for case in results) / len(results),
            "limit": args.limit,
        }
        report["status"] = "passed" if all(case["passed"] for case in results) else "failed"
    except (OSError, ValueError, RuntimeError, KeyError, TypeError, IndexError) as error:
        report["error"] = str(error)

    report["steps"] = run.report["steps"]
    save_json(folder / "SearchQualityReport.json", report)
    print(folder / "SearchQualityReport.json")
    return 0 if report["status"] == "passed" else 1


if __name__ == "__main__":
    sys.exit(main())
