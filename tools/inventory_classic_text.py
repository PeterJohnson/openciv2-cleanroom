#!/usr/bin/env python3
"""Read-only preflight of a selected classic content directory.

Report candidate roles, never select, copy, install or execute files. Callers
still own section lookup, language fallback, precedence and validation.
"""
import argparse
import json
from pathlib import Path

INVENTORY = Path(__file__).resolve().parents[1] / "docs/content/text-resources.json"
LANGUAGES = {".TXT", ".FRE", ".GER", ".ITA", ".SPA"}


def inspect(directory: Path, world: str | None = None, events: str | None = None):
    catalog = json.loads(INVENTORY.read_text(encoding="utf-8"))
    roles = {row["file"]: row for row in catalog["files"] + catalog["otherTextInputs"]}
    extra = {row["selector"].split(".")[0]: row for row in catalog["additionalInputs"]}
    for name in (world, events):
        if name is not None and (not name or Path(name).name != name or "\\" in name or name == ".."):
            raise ValueError("Select a filename within the inspected directory")
    files = sorted(directory.iterdir(), key=lambda p: (p.name.upper(), p.name))
    names = {p.name for p in files if not p.is_symlink() and p.is_file()}
    for name in (world, events):
        if name and name not in names:
            raise ValueError(f"Selected file is missing or not a regular file: {name}")
    result = []
    for path in files:
        if path.name not in names:
            continue
        stem, suffix = path.stem.upper(), path.suffix.upper()
        role = roles.get(path.name.upper())
        if path.name == events:
            role = extra["EVENTS"]
        elif suffix in LANGUAGES:
            if world and stem == Path(world).stem.upper():
                role = extra["<final-selected-world-stem>"]
            elif stem in {"CITYPREF", "EVENTS"}:
                role = extra[stem]
            elif not role:
                candidate = roles.get(stem + ".TXT")
                if candidate and candidate["disposition"].startswith("runtime-"):
                    role = candidate
        elif not role:
            continue
        if role and role.get("file") in {"ALEXANDR.TXT", "ROME.TXT", "WWII.TXT"}:
            # Historical associations do not select the current scenario.
            role = None
        result.append({"file": path.name, "disposition": role["disposition"] if role else "unclassified/ancillary",
                       "component": role["nativeComponent"] if role else None})
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--world", help="final selected scenario filename")
    parser.add_argument("--events", help="explicit event filename")
    args = parser.parse_args()
    try:
        print(json.dumps(inspect(args.directory, args.world, args.events), indent=2))
    except (OSError, ValueError) as error:
        parser.error(str(error))
