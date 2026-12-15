"""Read aggregate diagnostics from M5c desktop captures without using driver state."""

from pathlib import Path
import subprocess
import sys


def check(folder, screen, expected, silent):
    # Read the panel in the driver's 1200 x 850 captures, excluding the map.
    bounds = "500x150+351+555" if screen.endswith("graphics") else "612x170+294+423"
    panel = subprocess.check_output(
        [
            "convert",
            str(folder / (screen + ".png")),
            "-crop",
            bounds,
            "-resize",
            "175%",
            "png:-",
        ]
    )
    text = (
        subprocess.check_output(
            ["tesseract", "stdin", "stdout", "--psm", "6"],
            input=panel,
            stderr=subprocess.DEVNULL,
        )
        .decode()
        .lower()
    )
    line = next(row for row in text.splitlines() if "event sounds" in row)
    line = line[line.index("event sounds") :]
    assert expected in line and ("silent" in line) == silent, line
    assert all(
        word not in line
        for word in ("bell", "catapult", ".wav", "scenarioloaded", "/", "\\")
    )
    print(folder.name, screen, line)


if __name__ == "__main__":
    for case, message in {
        "bad": "invalid wav",
        "missing": "missing",
        "empty": "empty",
        "unreadable": "unreadable",
        "large": "over budget",
        "home": "home fallback",
        "free": "matching free fallback",
    }.items():
        folder = Path(sys.argv[1]) / ("event-" + case)
        for page in ("entry-isles-scenario-briefing", "entry-graphics"):
            check(folder, page, message, case not in ("home", "free"))
        if case in ("empty", "unreadable", "large"):
            message = "empty or failed capture"
        if case in ("home", "free"):
            message = "captured fallback"
        check(folder, "recovery-graphics", message, case not in ("home", "free"))
