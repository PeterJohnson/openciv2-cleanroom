"""Automated bundled durability exercise, separate from M5a-07 manual review."""

import json
import time


def exercise(driver, window, wait, capture, root, phase):
    journal = root / (phase + "-rounds.jsonl")

    def log(event, state, **extra):
        play = state["play"]
        opened = sorted(
            {name.split("/")[1] for name, path in state["menu"].items() if path[0]["open"] and "/" in name}
        )
        record = dict(
            focus=state["mapFocused"],
            menus=opened,
            cursor=state["cursor"],
            event=event,
            round=play["CompletedRounds"],
            year=play["Year"],
            actor=play["ActiveUnit"],
            cities=state["cities"]["Records"],
            **extra
        )
        with journal.open("a") as output:
            output.write(json.dumps(record) + "\n")

    def settled():
        time.sleep(0.2)
        return wait(
            lambda s: (
                any(box and box["height"] > 0 and box["enabled"] for box in s["choices"].values())
                if s.get("choices")
                else s.get("cityOpen") or s.get("play", {}).get("CanAct")
            )
        )

    def reply(state, value):
        box = state["choices"][str(value)]
        assert box and box["height"] > 0, (value, state["prompt"])
        log("reply", state, choice=value, question=state.get("visiblePrompt"))
        driver.click(window, box)
        response = state["command"]["Interaction"]["Id"]
        wait(lambda s: ((s.get("command") or {}).get("Interaction") or {}).get("Id") != response)

    start = settled()
    log("after-founding", start)
    driver.key("Return")
    opened = wait(lambda s: s.get("cityOpen") and (s.get("cityControls") or {}).get("tile.20"))
    capture("opening-city")
    worker = next(t for t in opened["city"]["City"]["Tiles"] if t["Index"] != 20 and t["Worked"])
    index = worker["Index"]
    driver.click(window, opened["cityControls"]["tile." + str(index)])
    idle = wait(lambda s: s.get("city") and not s["city"]["City"]["Tiles"][index]["Worked"])
    capture("opening-specialist")
    driver.click(window, idle["cityControls"]["tile.20"])
    staffed = wait(
        lambda s: s.get("city") and any(t["Worked"] and t["Index"] != 20 for t in s["city"]["City"]["Tiles"])
    )
    driver.click(window, staffed["cityControls"]["production"])
    options = wait(lambda s: ((s.get("choices") or {}).get("0") or {}).get("height", 0) > 0)
    capture("opening-production")
    reply(options, 0)
    changed = settled()
    if changed.get("choices"):
        reply(changed, 1)
    wait(
        lambda s: s.get("cityOpen") and not s.get("choices") and s["cities"]["Records"][0]["Production"] == 0
    )
    capture("opening-settlers")
    driver.key("Escape")
    wait(lambda s: not s.get("cityOpen"))
    last = -1
    explorer = None
    explored = None
    road = False
    completed = False
    for _ in range(185):
        current = settled()
        play = current["play"]
        rounds = play["CompletedRounds"]
        if current.get("choices"):
            assert not (current.get("prompt") or "").startswith("Begin a revolution")
            if current.get("researchGuide"):
                capture("research-" + str(rounds))
            choice = current["focusedReply"]
            if choice is None:
                choice = next(
                    k for k, v in current["choices"].items() if v and v["height"] > 0 and v["enabled"]
                )
            reply(current, choice)
            continue
        if current.get("cityOpen"):
            capture("city-" + str(rounds))
            driver.key("Escape")
            wait(lambda s: not s.get("cityOpen"))
            continue
        if current.get("tutorialGuide"):
            driver.key("Escape")
            wait(lambda s: not s.get("tutorialGuide"))
            continue
        if rounds != last:
            assert current["mapFocused"] and not any(path[0]["open"] for path in current["menu"].values())
            log("round", current, units=play["Units"])
            if rounds in (2, 10, 20, 30):
                capture("turn-" + str(rounds))
            assert last < 0 or rounds == last + 1
            last = rounds
        if (
            road
            and not completed
            and any(
                u["Unit"]["Position"] == explored
                and u["Unit"]["Orders"] == -1
                and all(u["Unit"][k] == explorer[k] for k in ("Slot", "Token"))
                for u in play["Units"]
            )
        ):
            log("work-ended", current, position=explored, unit=explorer)
            completed = True
            capture("completed")
        if rounds >= 30:
            break
        if play["ActiveUnit"] and current["mode"] == "MoveUnits" and not road:
            if explored is None:
                explorer = play["ActiveUnit"]
                capture("before-explore")
                assert current["mapFocused"], "the last turn did not return focus to the map"
                for key in ("Left", "Right", "Up", "Down", "Home", "Next", "Prior", "End"):
                    driver.key(key)
                    moved = settled()
                    log("try-" + key, moved)
                    # Exhausting movement may leave the cursor at the city during
                    # an end-of-turn wait. Follow the actor by slot and token.
                    actor = next(
                        u["Unit"]
                        for u in moved["play"]["Units"]
                        if all(u["Unit"][k] == explorer[k] for k in ("Slot", "Token"))
                    )
                    if actor["Position"] != current["cursor"]:
                        explored = actor["Position"]
                        capture("explore")
                        break
                    if moved.get("choices"):
                        break
                assert explored is not None or moved.get("choices")
            else:
                assert play["ActiveUnit"] == explorer
                assert (
                    next(
                        u["Unit"]["Position"]
                        for u in play["Units"]
                        if all(u["Unit"][k] == explorer[k] for k in ("Slot", "Token"))
                    )
                    == explored
                )
                driver.key("r")
                assigned = wait(
                    lambda s: s.get("choices") or any(u["Unit"]["Orders"] == 5 for u in s["play"]["Units"])
                )
                road = any(u["Unit"]["Orders"] == 5 for u in assigned["play"]["Units"])
                capture("road")
            continue
        if play["ActiveUnit"] and current["mode"] == "MoveUnits":
            driver.key("space")
        else:
            driver.click(window, current["controls"]["end"])
        wait(
            lambda s: s.get("choices")
            or not s.get("play", {}).get("CanAct")
            or s["play"]["Observation"] != play["Observation"]
            or s["play"]["ActiveUnit"] != play["ActiveUnit"]
        )
    assert last == 30 and road and completed
