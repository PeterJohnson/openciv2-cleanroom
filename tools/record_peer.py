#!/usr/bin/env python3
"""Record a private desktop session or replay a previous run with WireRoundTrip."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import platform
import subprocess
import sys


def replay(directory, checker, trace=False, expected=None):
    streams = sorted(directory.glob("*.bin"))
    results = []
    failed = not streams
    for path in streams:
        arguments = [str(checker)]
        if path.name.startswith("udp-"):
            arguments.append("--datagram")
        result = subprocess.run(arguments + [str(path)], capture_output=True, text=True)
        with path.open("rb") as source:
            digest = hashlib.file_digest(source, "sha256").hexdigest()
        results.append(dict(file=path.name, sha256=digest, status=result.returncode,
                            output=result.stdout.strip(), error=result.stderr.strip()))
        failed |= result.returncode != 0
        if trace and path.name.startswith("tcp-"):
            report = subprocess.run([str(checker), "--trace", str(path)], capture_output=True, text=True)
            results[-1]["traceStatus"] = report.returncode
            results[-1]["trace"] = json.loads(report.stdout) if report.stdout else {"error": report.stderr.strip()}
            failed |= report.returncode != 0
    names = {p.name for p in streams}
    missing = []
    for path in streams:
        if path.name.startswith("tcp-"):
            prefix, direction = path.stem.rsplit("-", 1)
            other = prefix + ("-rx.bin" if direction == "tx" else "-tx.bin")
            if other not in names:
                missing.append(other)
    report = dict(streams=results, missing=missing)
    if expected is not None:
        # Compare decoded records as well as raw hashes. A changed decoder can
        # preserve all bytes while interpreting the wrong field boundaries.
        previous = {row["file"]: row for row in expected["streams"]}
        current = {row["file"]: row for row in results}
        changes = [name for name in sorted(previous.keys() | current.keys()) if previous.get(name) != current.get(name)]
        report["changed"] = changes
        failed |= bool(changes)
    print(json.dumps(report, indent=2))
    return int(failed or bool(missing) or not any(n.startswith("tcp-") for n in names))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--checker", type=Path, required=True)
    parser.add_argument("--desktop", type=Path)
    parser.add_argument("--content", type=Path, default=Path("build/desktop/content"))
    parser.add_argument("--host", choices=["original", "cleanroom"])
    parser.add_argument("--trace", action="store_true", help="Include TCP frame offsets and image section checksums")
    parser.add_argument("--expect", type=Path, help="Compare a private capture to its previous replay JSON")
    args = parser.parse_args()
    expected = None
    if args.expect:
        if args.desktop:
            parser.error("--expect applies to replay only")
        expected = json.loads(args.expect.read_text(encoding="utf-8-sig"))
        args.trace |= any("trace" in row for row in expected["streams"])
    directory = args.directory.resolve()
    if not args.checker.is_file():
        parser.error("Build WireRoundTrip first")
    if args.desktop:
        if not args.host:
            parser.error("Identify the host with --host")
        if directory.is_relative_to(Path(__file__).resolve().parents[1]):
            parser.error("Use a private directory outside the checkout")
        directory.mkdir(mode=0o700, parents=True, exist_ok=False)
        metadata = dict(host=args.host, system=platform.platform())
        with args.desktop.open("rb") as desktop:
            metadata["launcherSHA256"] = hashlib.file_digest(desktop, "sha256").hexdigest()
        command = [str(args.desktop.resolve()), "--checkout-content", str(args.content.resolve()),
                   "--game", "new", "--storage-directory", str(directory / "storage"),
                   "--observe", str(directory / "observation.json")]
        metadata["exit"] = subprocess.call(
            command, env=dict(os.environ, OPENCIV2_NETWORK_CAPTURE=str(directory)))
        (directory / "run.json").write_text(json.dumps(metadata, indent=2), encoding="utf-8")
    status = replay(directory, args.checker.resolve(), args.trace, expected)
    return status or int(bool(args.desktop and metadata["exit"]))


if __name__ == "__main__":
    sys.exit(main())
