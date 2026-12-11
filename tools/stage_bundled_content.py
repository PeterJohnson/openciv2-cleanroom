#!/usr/bin/env python3
"""Materialize the same standalone English pack embedded by Formats.

Only the four approved stock components are reused. No installation paths,
original prose or source-branch Civilopedia data are consulted.
"""
import argparse
import hashlib
import json
from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parents[1]
PRESENTATION = ROOT / "data/content/classic-en"
STOCK = ROOT / "data/gameplay/classic-mge-5.4.0f"
STOCK_NAMES = {"rules.json", "city-names.json", "city-preferences.json", "classic-compatibility.json"}


def stage(destination: Path) -> None:
    manifest = json.loads((PRESENTATION / "content.json").read_text())
    descriptors = [manifest["compatibility"]]
    for component in manifest["files"].values():
        descriptors.extend([component] if "path" in component else component.values())
    prepared = {}
    for descriptor in descriptors:
        name = descriptor["path"]
        if Path(name).name != name:
            raise ValueError("Bundled components must use simple leaf paths")
        data = ((STOCK if name in STOCK_NAMES else PRESENTATION) / name).read_bytes()
        if hashlib.sha256(data).hexdigest() != descriptor["sha256"]:
            raise ValueError("Bundled component hash differs: " + name)
        prepared[name] = data
    destination.mkdir(parents=True, exist_ok=True)
    for name, data in prepared.items():
        (destination / name).write_bytes(data)
    for source in (PRESENTATION / "content.json", PRESENTATION / "text-provenance.json",
                   STOCK / "classic-data-provenance.json", ROOT / "LICENSE"):
        shutil.copyfile(source, destination / source.name)
    (destination / "README.md").write_text(
        "# OpenCiv2 bundled English content\n\n"
        "Select content.json with Start package, or use the equivalent embedded pack\n"
        "by leaving the classic content folder empty when starting a new desktop game.\n\n"
        "Presentation is independently authored under MIT (LICENSE). Stock rules and\n"
        "city names are separately approved redistributable data retaining their\n"
        "original copyright/license; see classic-data-provenance.json. Conversion\n"
        "does not relicense them. text-provenance.json records owned prose sources.\n"
        "No original or source-branch Civilopedia payload is included. Graphics,\n"
        "fonts and optional media use the desktop's separately pinned packages.\n")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="Dedicated output folder for the complete content pack")
    args = parser.parse_args()
    stage(args.output)
    print("Staged bundled English content: " + str(args.output.resolve()))


if __name__ == "__main__":
    main()
