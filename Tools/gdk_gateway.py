"""Call the GDK gateway in an installed Unity Editor and return JSON."""
import argparse
import json
from pathlib import Path
import subprocess
import sys
import tempfile


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity", required=True, type=Path)
    parser.add_argument("--project", required=True, type=Path)
    parser.add_argument("--request", required=True, type=Path)
    parser.add_argument("--log", required=True, type=Path)
    parser.add_argument("--timeout", type=int, default=900, help="Maximum Unity runtime in seconds")
    args = parser.parse_args()
    project = args.project.resolve()
    log = args.log.resolve()
    try:
        if args.timeout <= 0:
            raise ValueError("Timeout must be positive.")
        if not (project / "ProjectSettings" / "ProjectVersion.txt").is_file():
            raise ValueError("Expected a Unity project with ProjectSettings/ProjectVersion.txt.")
        if log.exists():
            raise ValueError("Choose a fresh path for the Unity log.")
        request = json.loads(args.request.read_text(encoding="utf-8-sig"))
        if not isinstance(request, dict) or type(request.get("schemaVersion")) is not int or request["schemaVersion"] != 1:
            raise ValueError("Expected a JSON object with schemaVersion 1.")
        with tempfile.TemporaryDirectory(prefix="gdk_gateway_") as folder:
            request_path = Path(folder) / "request.json"
            response_path = Path(folder) / "response.json"
            request_path.write_text(json.dumps(request, ensure_ascii=False), encoding="utf-8")
            command = [
                str(args.unity.resolve()), "-batchmode",
                "-projectPath", str(project), "-logFile", str(log),
                "-executeMethod", "Ghomash.GameKit.Editor.GameKitAiBatch.Run",
                "-gdkRequest", str(request_path), "-gdkResponse", str(response_path),
            ]
            if request.get("operation") != "playPickup":
                command.append("-nographics")
            completed = subprocess.run(command, stdout=sys.stderr, check=False, timeout=args.timeout)
            if not response_path.is_file():
                raise RuntimeError(f"Unity exited ({completed.returncode}) without a gateway response. See {log}")
            result = json.loads(response_path.read_text(encoding="utf-8"))
            if not isinstance(result, dict) or not isinstance(result.get("status"), str):
                raise ValueError("Invalid gateway response.")
            print(json.dumps(result, ensure_ascii=True))
            return 1 if completed.returncode != 0 or result["status"] == "error" else 0
    except (OSError, ValueError, RuntimeError, subprocess.TimeoutExpired) as error:
        print(json.dumps({"status": "error", "message": str(error)}, ensure_ascii=True))
        return 1


if __name__ == "__main__":
    sys.exit(main())
