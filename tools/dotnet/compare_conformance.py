#!/usr/bin/env python3
"""Require complete native/browser managed X02 equality, including consumed prefixes."""
import argparse
from pathlib import Path
import run_conformance as managed
from conformance import require


def verify_artifacts(report):
    recorded = report["adapterArtifacts"]
    command = report["adapterCommand"]
    if command is None:
        roots = [Path(path).parent for path in recorded if Path(path).name == "index.html"]
        require(len(roots) == 1 and report["browser"].get("browser") and report["browser"].get("playwright"),
                "Missing browser bundle or execution identity")
        expected = managed.browser_artifacts(roots[0])
    else:
        require(command and not report["browser"], "Invalid native invocation")
        expected = managed.artifact_hashes(command)
    require(recorded == expected, "Incomplete or changed adapter artifacts")


def report_host(report):
    require(report.get("format") == "openciv2-managed-conformance-run/1", "Unknown managed conformance report")
    host = "OpenCiv2.ConformanceBrowser" if report["adapterCommand"] is None else "OpenCiv2.ConformanceAdapter"
    require(host in {entry["Assembly"] for entry in report["adapterIdentity"]["Build"]},
            "Adapter identity does not match invocation")
    return host


def compare(left, right):
    require({report_host(left), report_host(right)} == managed.HOSTS, "Expected one native and one browser report")
    manifest, paths = managed.selection()
    inputs = managed.run_inputs(manifest)
    for report in (left, right):
        require(report["compiledSources"] == managed.validate_identity(report["adapterIdentity"]),
                "Incomplete or stale compiled inputs")
        require(report["reportingSources"] == inputs, "Incomplete or stale reporting inputs")
        require(len(report["cases"]) == len(paths) and all(c["status"] == "passed" for c in report["cases"]),
                "Missing or failed conformance cases")
        require(report["selection"] == manifest, "Report fixture selection is stale")
        verify_artifacts(report)
        for path, result in zip(paths, report["cases"]):
            case = managed.runner.load_fixture(path, random_policy=managed.POLICY)
            require(result["id"] == case["id"] and result["sha256"] == managed.write_identity.sha(path),
                    "Missing, duplicate or reordered report case")
            require(managed.runner.compare(case, result["actual"]) is None, "Report contains a false passing observation")
            if case["boundary"]["operation"] == managed.runner.scripted.OPERATION:
                consumed = managed.runner.scripted.consumed(result["actual"])
            else:
                consumed = {**managed.runner.consumed_inputs(case), "events": len(result["actual"]["trace"])}
            require(result["consumed"] == consumed, "Report consumed prefix is incorrect")

    def observations(report):
        return [(c["id"], c["sha256"], c["actual"], c["consumed"]) for c in report["cases"]]

    require(observations(left) == observations(right), "Native/browser observations or consumed prefixes differ")
    common = set(left["compiledSources"]) & set(right["compiledSources"])
    require(all(left["compiledSources"][p] == right["compiledSources"][p] for p in common), "Native/browser compiled sources differ")
    return len(common)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("left", type=Path)
    parser.add_argument("right", type=Path)
    args = parser.parse_args()
    left = managed.read_json(args.left)
    count = compare(left, managed.read_json(args.right))
    print(f"All {len(left['cases'])} observations and consumed prefixes match across {count} common compiled inputs.")
