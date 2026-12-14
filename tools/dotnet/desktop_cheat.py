"""Real desktop checks on disposable S03 worlds. Never use a player's save."""
import subprocess
import time
from pathlib import Path

import write_identity as identity


def check_mode(driver, window, wait, read, args, checks):
    def menu(code):
        driver.play_command(window, wait, "single-player.menu/classic.CHEAT/" + code)

    def capture(name, state):
        path = Path(str(args.output) + "." + name + ".png")
        time.sleep(.3)
        subprocess.run(["import", "-window", str(window), str(path)], check=True, timeout=10)
        height = 600 if args.gesture_width == 800 else 850
        size = subprocess.check_output(["identify", "-format", "%wx%h", str(path)]).decode()
        assert size == f"{args.gesture_width}x{height}"
        checks.append(dict(name=name, sha256=identity.sha(path), mode=state["editMode"], title=state.get("editorHeading")))

    def mode(enabled, remembered):
        return wait(lambda s: not s.get("editorOpen") and s.get("editMode") == dict(Enabled=enabled, EverCheated=remembered)
                    and s["menu"]["single-player.menu/classic.CHEAT/701"][-1]["marked"] == enabled
                    and s["menu"]["single-player.menu/classic.CHEAT/711"][-1]["enabled"] == enabled)

    def warning():
        state = wait(lambda s: s.get("editorConfirming") and
                     (s["editorControls"].get("confirm") or {}).get("height", 0) > 0)
        assert state["editorHeading"] == "Cheat mode"
        assert not state["editorControls"]["scope"] and not state["editMode"]["EverCheated"]
        return state

    start = mode(False, False)
    menu("701")
    capture("cheat-warning", warning())
    driver.key("Escape")
    assert mode(False, False)["play"]["Observation"] == start["play"]["Observation"]
    driver.chord("Control_L", "k")
    driver.click(window, warning()["editorControls"]["decline"])
    assert mode(False, False)["play"]["Observation"] == start["play"]["Observation"]
    driver.chord("Control_L", "k", repeat=True)
    driver.click(window, warning()["editorControls"]["confirm"])
    capture("cheat-enabled", mode(True, True))
    menu("701")
    mode(False, True)
    driver.chord("Control_L", "k")
    active = mode(True, True)
    assert start.get("command") == active.get("command")

    def creation():
        return wait(lambda s: s.get("creationDraft") and
                    (s["editorControls"].get("creation.create") or {}).get("height", 0) > 0)

    def action(name):
        box = creation()["editorControls"]["creation." + name]
        assert box["enabled"] and 0 < box["y"] < (600 if args.gesture_width == 800 else 850), (name, box)
        driver.click(window, box)
        time.sleep(.25)

    menu("711")
    panel = creation()
    assert panel["editorControls"]["creation.portrait"]
    capture("create-open", panel)
    action("obsolete")
    action("prerequisites")
    action("veteran")
    all_types = creation()
    assert all_types["creationDraft"]["types"] > panel["creationDraft"]["types"]
    capture("create-filtered", all_types)
    driver.key("Escape")
    assert mode(True, True)["play"]["Observation"] == active["play"]["Observation"]
    driver.chord("Shift_L", "F1")
    retry = creation()
    assert retry["creationDraft"]["types"] == all_types["creationDraft"]["types"]
    action("create")
    result = wait(lambda s: (s.get("creationDraft") or {}).get("feedback") == "Unit created.")
    capture("create-result", result)
    assert len(result["play"]["Units"]) == len(active["play"]["Units"]) + 1
    driver.click(window, result["editorControls"]["close"])
    mode(True, True)
    driver.chord("Control_L", "k")
    end = mode(False, True)
    capture("cheat-remembered", end)
