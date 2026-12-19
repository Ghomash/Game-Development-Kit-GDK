"""Apply the Unity 6.5+ preview API migration to Asset Inventory 3.6.0."""
import argparse
import os
from pathlib import Path
import re
import stat
import tempfile

SOURCE = Path("Assets/AssetInventory/Editor/Scripts/Previews/Types/UnityPreviewGenerator.cs")
LEGACY = b"AssetPreview.IsLoadingAssetPreview(req.Obj.GetInstanceID())"
MODERN = b"AssetPreview.IsLoadingAssetPreview(req.Obj.GetEntityId())"
PATTERN = re.compile(rb"(?m)^(?P<indent>[ \t]*)if \(req\.Icon == null && " + re.escape(LEGACY) + rb"\)(?P<ending>\r?\n)")


def migrate(source):
    def replace(match):
        indent, ending = match["indent"], match["ending"]
        legacy = match[0][len(indent):-len(ending)]
        modern = legacy.replace(LEGACY, MODERN)
        lines = (b"#if UNITY_6000_5_OR_NEWER", modern, b"#else", legacy, b"#endif")
        return b"".join(indent + line + ending for line in lines)

    if source.count(MODERN) == 2:
        return source
    updated, count = PATTERN.subn(replace, source)
    if count != 2 or source.count(LEGACY) != 2 or MODERN in source:
        raise ValueError("Expected the two original preview calls from Asset Inventory 3.6.0.")
    return updated


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, required=True)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    path = args.project / SOURCE
    try:
        original = path.read_bytes()
        updated = migrate(original)
        if updated == original:
            print("Both EntityId preview calls are present.")
            return 0
        if args.check:
            print("Two legacy preview calls need migration.")
            return 1
        with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as staging:
            temporary = Path(staging.name)
        try:
            temporary.write_bytes(updated)
            temporary.chmod(stat.S_IMODE(path.stat().st_mode))
            os.replace(temporary, path)
        finally:
            temporary.unlink(missing_ok=True)
        print(f"Migrated both preview calls in {path}")
        return 0
    except (OSError, ValueError) as error:
        print(error)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
