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


def read_timelines(directory, streams):
    """Map each local I/O completion to the frames whose last byte it delivered."""
    names = {row["file"]: row.get("trace", {}).get("frames", []) for row in streams}
    owners = {}
    timelines = []
    for path in sorted(directory.glob("timeline-*.tsv")):
        data = path.read_bytes()
        events = []
        offsets = {}
        indices = {}
        first = last = None
        for line, record in enumerate(data.decode("utf-8").splitlines(), 1):
            fields = record.split("\t")
            if len(fields) != 3 or not fields[0].isdecimal() or not fields[2].isdecimal():
                raise ValueError(f"{path.name}:{line} invalid timeline record")
            tick, name, count = int(fields[0]), fields[1], int(fields[2])
            if name not in names or owners.setdefault(name, path.name) != path.name:
                raise ValueError(f"{path.name}:{line} unknown or shared stream")
            if (last is not None and tick < last) or (name.startswith("udp-") and name in offsets):
                raise ValueError(f"{path.name}:{line} invalid order or repeated datagram")
            if first is None:
                first = tick
            last = tick
            start = offsets.get(name, 0)
            end = offsets[name] = start + count
            completed = []
            frames = names[name]
            index = indices.get(name, 0)
            while index < len(frames) and frames[index]["offset"] + frames[index]["size"] <= end:
                completed.append(index)
                index += 1
            indices[name] = index
            events.append(dict(elapsedMs=tick-first, file=name, offset=start, length=count, completed=completed))
        if not events or not data.endswith(b"\n"):
            raise ValueError(f"{path.name} incomplete timeline")
        for name, size in offsets.items():
            if size != (directory / name).stat().st_size:
                raise ValueError(f"{name} timeline byte count mismatch")
        timelines.append(dict(file=path.name, sha256=hashlib.sha256(data).hexdigest(), events=events))
    if timelines and names.keys() != owners.keys():
        raise ValueError("Missing timeline entries for " + ", ".join(sorted(names.keys() - owners.keys())))
    return timelines


def handshakes(timelines, streams):
    """Locate the first N05 grant and N02 lobby exchange on each TCP link."""
    frames = {row["file"]: row.get("trace", {}).get("frames", []) for row in streams}
    links = {}
    for timeline in timelines:
        for event in timeline["events"]:
            name = event["file"]
            if not name.startswith("tcp-"):
                continue
            link, direction = Path(name).stem.rsplit("-", 1)
            state = links.setdefault(link, dict(link=link, timeline=timeline["file"]))
            if state["timeline"] != timeline["file"]:
                raise ValueError(f"{link} has different clocks for receive and transmit")
            now = event["elapsedMs"]
            for index in event["completed"]:
                frame = frames[name][index]
                if frame.get("tag") == 0xfa000000 and frame.get("payload") == 2:
                    state.setdefault("grantDirection", direction)
                    state.setdefault("grantMs", now)
                if "grantDirection" not in state:
                    continue
                from_host = direction == state["grantDirection"]
                kind = frame.get("kind")
                if from_host:
                    if "queryMs" in state and "firstHostFrameAfterQuery" not in state:
                        state["firstHostFrameAfterQuery"] = dict(index=index, kind=kind, elapsedMs=now)
                    if kind == 19 and "queryMs" in state and "answerMs" not in state:
                        state.update(answerMs=now, queryToAnswerMs=now - state["queryMs"])
                elif kind == 47:
                    state.setdefault("playerNodeMs", now)
                elif kind == 18:
                    state.setdefault("queryMs", now)
    return list(links.values())


TURN_SIGNALS = {
    13: "clientQuit", 14: "requestTransfer", 15: "hostQuit", 16: "ackTransfer",
    22: "startCivilization", 93: "dragOn", 94: "dragOff", 101: "holdForJoin",
    102: "continueAfterJoin", 105: "whoseTurn", 108: "timerChange",
    109: "timerStart", 110: "timerStop", 111: "timerRestart", 139: "productionBegin",
    140: "productionComplete", 141: "aiMovement", 142: "humanMovement",
    143: "humanMoveComplete", 156: "ready", 162: "turnFinished",
}


def turn_signals(timelines, streams, grants):
    """Preserve I/O completion order per link. Never infer dispatch or cross-clock order."""
    frames = {row["file"]: row.get("trace", {}).get("frames", []) for row in streams}
    directions = {row["link"]: row.get("grantDirection") for row in grants}
    links = {}
    for timeline in timelines:
        for event in timeline["events"]:
            name = event["file"]
            if not name.startswith("tcp-"):
                continue
            link, direction = Path(name).stem.rsplit("-", 1)
            for index in event["completed"]:
                frame = frames[name][index]
                kind = frame.get("kind")
                if kind not in TURN_SIGNALS:
                    continue
                state = links.setdefault(link, dict(link=link, timeline=timeline["file"], signals=[]))
                signal = dict(elapsedMs=event["elapsedMs"], direction=direction, index=index,
                              kind=kind, signal=TURN_SIGNALS[kind], sequence=frame["sequence"])
                if directions.get(link):
                    signal["fromHost"] = direction == directions[link]
                for key in ("civilizationWord", "civilization", "timerLimitMs"):
                    if key in frame:
                        signal[key] = frame[key]
                state["signals"].append(signal)
    return list(links.values())


def replay(directory, checker, trace=False, expected=None, state_trace=False, popup_trace=False, turn_trace=False,
           *, expected_missing=()):
    turn_trace |= bool(expected and expected.get("turnTrace"))
    popup_trace |= turn_trace
    popup_trace |= bool(expected and expected.get("popupTrace"))
    state_trace |= popup_trace
    state_trace |= bool(expected and expected.get("stateTrace"))
    trace |= state_trace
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
            mode = "--state-trace" if state_trace else "--trace"
            if popup_trace:
                mode = "--turn-trace" if turn_trace else "--popup-trace"
            report = subprocess.run([str(checker), mode, str(path)], capture_output=True, text=True)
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
    if turn_trace:
        report["turnTrace"] = True
    if popup_trace:
        report["popupTrace"] = True
    if state_trace:
        report["stateTrace"] = True
    if trace:
        try:
            timelines = read_timelines(directory, results)
            if timelines:
                report["timelines"] = timelines
                report["handshakes"] = handshakes(timelines, results)
                if turn_trace:
                    report["turnSignals"] = turn_signals(timelines, results, report["handshakes"])
        except (ValueError, OSError) as error:
            report["timelineError"] = str(error)
            failed = True
    if expected is not None:
        # Compare decoded records as well as raw hashes. A changed decoder can
        # preserve all bytes while interpreting the wrong field boundaries.
        previous = {row["file"]: row for row in expected["streams"]}
        current = {row["file"]: row for row in results}
        changes = [name for name in sorted(previous.keys() | current.keys()) if previous.get(name) != current.get(name)]
        if report.get("timelines") != expected.get("timelines"):
            changes.append("timelines")
        if "handshakes" in expected and report.get("handshakes") != expected["handshakes"]:
            changes.append("handshakes")
        if report.get("turnSignals") != expected.get("turnSignals"):
            changes.append("turnSignals")
        report["changed"] = changes
        failed |= bool(changes)
    print(json.dumps(report, indent=2))
    # Only the archive checker opts into reproducing a known one-sided failure.
    return int(failed or missing != list(expected_missing) or not any(n.startswith("tcp-") for n in names))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--checker", type=Path, required=True)
    parser.add_argument("--desktop", type=Path)
    parser.add_argument("--script", type=Path, help="Local player script for the automation desktop")
    parser.add_argument("--steps", type=int, help="Player step state version")
    parser.add_argument("--content", type=Path, default=Path("build/desktop/content"))
    parser.add_argument("--host", choices=["original", "cleanroom"])
    parser.add_argument("--trace", action="store_true", help="Include TCP frames, image checksums and local I/O timing")
    parser.add_argument("--state-trace", action="store_true", help="Also trace difference ranges and signed multiplayer settings")
    parser.add_argument("--popup-trace", action="store_true", help="Add popup kinds, counts and extents to the state trace")
    parser.add_argument("--turn-trace", action="store_true", help="Add turn actors and per-link timing to the popup trace")
    parser.add_argument("--expect", type=Path, help="Compare a private capture to its previous replay JSON")
    args = parser.parse_args()
    if args.script and (not args.desktop or not args.script.is_file()):
        parser.error("--script requires --desktop and a readable player script")
    if args.steps is not None and (not args.script or not 1 <= args.steps <= 0xffffffff):
        parser.error("--steps requires --script and a positive uint32 version")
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
        player = []
        if args.script:
            player = ["--script", str(args.script.resolve())]
            with args.script.open("rb") as source:
                metadata["scriptSHA256"] = hashlib.file_digest(source, "sha256").hexdigest()
            if args.steps:
                player.extend(["--steps", str(args.steps)])
                metadata["stateVersion"] = args.steps
        command = [str(args.desktop.resolve()), *player, "--checkout-content", str(args.content.resolve()),
                   "--game", "new", "--storage-directory", str(directory / "storage"),
                   "--observe", str(directory / "observation.json")]
        metadata["exit"] = subprocess.call(
            command, env=dict(os.environ, OPENCIV2_NETWORK_CAPTURE=str(directory)))
        (directory / "run.json").write_text(json.dumps(metadata, indent=2), encoding="utf-8")
    status = replay(directory, args.checker.resolve(), args.trace, expected, args.state_trace, args.popup_trace, args.turn_trace)
    return status or int(bool(args.desktop and metadata["exit"]))


if __name__ == "__main__":
    sys.exit(main())
