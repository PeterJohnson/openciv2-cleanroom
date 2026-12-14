#!/usr/bin/env python3
"""Check the M5a review inventory. Does not run the game or qualify any screen."""

import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
DOCS = ROOT / "docs"
# Sorted FILE:HEADER occurrences from the pinned external collection, joined
# by LF without a final newline. Regenerate only after reviewing source changes.
HEADER_SHA256 = "776e4f6902fc26ec593ec0d9a1d084f18a0f9a05306a9f0892acc01fc8896e83"
CASE = re.compile(r"[A-Z]{2}[0-9]{2}")


def rows(document, heading, width):
    """Read data rows in the simple, unescaped inventory tables."""
    for line in document.splitlines():
        if not line.startswith("|"):
            continue
        fields = [cell.strip() for cell in line.strip("|").split("|")]
        if fields[0] in (heading, "---"):
            continue
        if len(fields) != width or not all(fields):
            raise ValueError(f"Malformed {heading} row {line}")
        yield fields


def compare(label, expected, actual):
    missing = Counter(expected) - Counter(actual)
    extra = Counter(actual) - Counter(expected)
    if missing or extra:
        raise ValueError(f"{label} missing {dict(missing)}, extra {dict(extra)}")


def classic_headers(directory):
    inventory = json.loads((DOCS / "content/text-resources.json").read_text(encoding="utf-8"))
    for entry in inventory["files"]:
        if not entry["disposition"].startswith("runtime-") or entry["file"] == "RULES.TXT":
            continue
        source = directory / entry["observedName"]
        data = source.read_bytes()
        if hashlib.sha256(data).hexdigest() != entry["sha256"]:
            raise ValueError(f"Different resource baseline for {entry['file']}")
        # Header inventory convention only. F03 owns in-game section lookup.
        for key in re.findall(rb"^@([A-Z0-9_]+)[ \t]*(?:;[^\r\n]*)?\r?$", data, re.M):
            yield f"{Path(entry['file']).stem}:{key.decode('ascii')}"


def check(directory):
    screens = (DOCS / "m5a-dialogs.md").read_text(encoding="utf-8")
    checklist = (DOCS / "m5a-commands.md").read_text(encoding="utf-8")
    index = (DOCS / "testing/m5a-dialog-index.md").read_text(encoding="utf-8")
    references, native = index.split("## Bundled messages\n")
    cases = set()
    for case, *_ in rows(screens, "Case", 4):
        if not CASE.fullmatch(case) or case in cases:
            raise ValueError(f"Invalid or duplicate case {case}")
        cases.add(case)

    indexed, commands, headers = set(), [], []
    for case, routes, name, keys in rows(references, "Case", 4):
        indexed.add(case)
        if routes != "—":
            commands.extend(routes.split())
        if (name == "—") != (keys == "—"):
            raise ValueError(f"Missing file or headers for {case}")
        if keys != "—":
            headers.extend(f"{name}:{key}" for key in keys.split())
    compare("Review cases", cases, indexed)
    menu = re.findall(r"^\| ([0-9a-f]{3}) \|", checklist, re.M)
    if len(set(menu)) != 100 or len(menu) != 100:
        raise ValueError("Expected 99 fixed entries and one hotseat command")
    compare("Menu IDs", menu, commands)

    ledger = (DOCS / "m5a-progress.md").read_text(encoding="utf-8")
    delivery, dialogs = ledger.split("## Dialogs\n")
    dialogs, routes = dialogs.split("## Command routes\n")
    compare("Delivery ledger", [f"M5a-{i:02d}" for i in range(1, 8)],
            [row[0] for row in rows(delivery, "ID", 4)])
    compare("Dialog ledger", cases, [row[0] for row in rows(dialogs, "Case", 4)])
    destinations = {command: case for case, ids, *_ in rows(references, "Case", 4)
                    for command in ids.split()}
    bindings = re.findall(r"^\| ([0-9a-f]{3}) \| ([^|]+?) \|", checklist, re.M)
    entries = list(rows(routes, "ID", 6))
    compare("Command ledger", [(key, destinations[key], chord) for key, chord in bindings],
            [tuple(row[:3]) for row in entries])
    # Bundled headings are ordered by the high digit of the P05 ID.
    seen = set()
    for key, _, _, access, _, _ in entries:
        heading = "GKVOAWCEP"[int(key[0]) - 1]
        if not re.fullmatch(rf"Alt\+{heading}, [A-Z]", access) or access in seen:
            raise ValueError(f"Invalid or duplicate bundled access for {key}: {access}")
        seen.add(access)

    catalog = ROOT / "data/content/classic-en/text.en.json"
    messages = json.loads(catalog.read_text(encoding="utf-8"))["messages"]
    families = {item["id"].split(".")[0] for item in messages}
    prefixes = []
    for prefix, targets in rows(native, "Message prefix", 2):
        prefixes.append(prefix)
        unknown = set(targets.split()) - cases
        if unknown:
            raise ValueError(f"Unknown review cases for {prefix} {sorted(unknown)}")
    compare("Message prefixes", families, prefixes)

    if directory is not None:
        compare("Classic headers", list(classic_headers(directory)), headers)
    digest = hashlib.sha256("\n".join(sorted(headers)).encode("ascii")).hexdigest()
    if digest != HEADER_SHA256:
        raise ValueError(f"Header inventory changed ({digest}). Check against the pinned files.")
    print(f"Checked {len(cases)} cases, {len(menu)} commands, {len(prefixes)} message "
          f"prefixes and {len(headers)} header occurrences. Inventory only.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--classic-dir", type=Path, help="also compare the pinned external text files")
    args = parser.parse_args()
    try:
        check(args.classic_dir)
    except (OSError, ValueError, KeyError) as error:
        parser.error(str(error))
