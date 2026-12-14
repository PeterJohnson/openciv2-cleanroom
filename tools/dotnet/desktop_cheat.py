"""Real desktop checks on disposable S03 worlds. Never use a player's save."""
import subprocess
import time
from pathlib import Path

import write_identity as identity


def check_mode(driver, window, wait, read, args, checks, pid, root):
    def menu(code):
        # A change of observer rebuilds menu controls. Wait for the new layout.
        group = "CHEAT" if code.startswith("7") else "EDITOR"
        path = "single-player.menu/classic." + group + "/" + code
        wait(lambda s: not s["editorOpen"] and (s.get("menu") or {}).get(path)
             and s["menu"][path][-1]["enabled"])
        time.sleep(.25)
        if not args.edit_mnemonics:
            driver.play_command(window, wait, path)
            return

        # P05 IDs and bundled access keys independent of the emitted caption.
        keys = {
            "701": "c", "711": "u", "712": "r", "713": "h", "721": "y", "722": "e",
            "731": "a", "732": "n", "740": "g", "748": "t", "750": "d", "752": "m",
            "755": "i", "760": "b", "765": "k", "768": "p", "770": "s",
            "801": "s", "802": "a", "803": "c", "804": "e", "805": "i",
            "806": "t", "807": "r", "808": "u", "809": "v",
        }
        heading = group[0].lower()
        driver.chord("Alt_L", heading)
        opened = wait(lambda s: s["menu"][path][0]["open"] and s["menu"][path][-1]["bounds"])
        assert opened["menu"][path][-1]["bounds"]["enabled"]
        driver.key(keys[code])
        checks.append(dict(name="access-" + code, keys="Alt+" + heading + ", " + keys[code],
                           mode=opened["editMode"]))

    def capture(name, state):
        path = Path(str(args.output) + "." + name + ".png")
        time.sleep(.3)
        subprocess.run(["import", "-window", str(window), str(path)], check=True, timeout=10)
        height = 600 if args.gesture_width == 800 else 850
        size = subprocess.check_output(["identify", "-format", "%wx%h", str(path)]).decode()
        assert size == f"{args.gesture_width}x{height}"
        checks.append(dict(name=name, sha256=identity.sha(path), mode=state["editMode"], view=state.get("editorView"), title=state.get("editorHeading")))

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
    driver.key("q")
    driver.key("y")
    time.sleep(.3)
    assert not read()["throneOpen"] and read().get("editorView") is None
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

    if args.editor_case:
        def control(name):
            return wait(lambda s: s["editorOpen"] and (s["editorControls"].get(name) or {}).get("enabled"))

        def click(name):
            time.sleep(.25)
            driver.click(window, control(name)["editorControls"][name])

        def close():
            click("close")
            return mode(True, True)

        def field(number):
            click("civilization.value")
            driver.chord("Control_L", "a")
            for c in str(number):
                driver.key("minus" if c == "-" else c)
            click("civilization.apply")
            return wait(lambda s: s.get("editorStatus") == "Change applied.")

        if args.editor_case in ("rules", "folder"):
            def create(keys, message):
                click("scenario-mode.name")
                driver.chord("Control_L", "a")
                for c in keys:
                    driver.key(c)
                click("scenario-mode.create")
                return wait(lambda s: message in (s.get("editorStatus") or ""))

            menu("801")
            capture("folder", control("scenario-mode.name"))
            click("scenario-mode.cancel")
            close()
            driver.chord("Control_L", "f")
            capture("invalid", create(["period"], "valid folder name"))
            capture("existing", create("taken", "already exists"))
            capture("written", create("desktop", "initial SCN written"))
            close()
            if args.editor_case == "rules":
                menu("765")
                click("civilization.operation")
                time.sleep(.3)
                driver.key("End")
                driver.key("Return")
                time.sleep(.4)
                click("civilization.apply")
                control("civilization.leader-name")
                time.sleep(.4)
                driver.move(window, 375, 396)
                for _ in range(9):
                    driver.button(5, 1)
                    driver.button(5, 0)
                time.sleep(.5)
                for label, text in (("leader", "tacitus"), ("plural", "citizens"), ("adjective", "civic")):
                    click("civilization." + label + "-name")
                    driver.chord("Control_L", "a")
                    for letter in text:
                        driver.key(letter)
                capture("renamed-people", read())
                click("civilization.apply")
                wait(lambda s: "tacitus" in (s.get("civilizationDetails") or ""))
                close()
                sections = [
                    ("rule-technology", "Technology rules"), ("city-images", "City graphics"),
                    ("rule-cosmic", "Cosmic rules"), ("rule-improvement", "Improvement and wonder rules"),
                    ("rule-terrain", "Terrain rules"), ("rule-tribe", "Tribe rules"),
                    ("rule-unit", "Unit rules"), ("events", "Events")
                ]
                for i, (prefix, heading) in enumerate(sections, 1):
                    menu(str(801 + i))
                    target = prefix + (".close" if prefix == "city-images" else ".begin")
                    panel = control(target)
                    assert panel["editorHeading"] == heading and not panel["editorControls"]["scope"]
                    capture(prefix + "-entry", panel)
                    close()
                    driver.chord("Control_L", str(i), shift=True)
                    assert control(target)["editorHeading"] == heading
                    if prefix == "city-images":
                        click("city-images.target")
                        time.sleep(.3)
                        driver.key("End")
                        driver.key("Return")
                        time.sleep(.5)
                        capture("city-walled", control("city-images.current-image"))
                        pixel = "city-images.pixel."
                        click(pixel + "open")
                        time.sleep(.55)
                        canvas = control(pixel + "canvas")["editorControls"][pixel + "canvas"]
                        palette = control(pixel + "palette")["editorControls"][pixel + "palette"]
                        def sample(name):
                            state = control(pixel + "thumbnail")
                            capture(name, state)
                            path = str(args.output) + "." + name + ".png"
                            def pixels(box):
                                rect = "%dx%d+%d+%d" % tuple(round(box[key]) for key in ("width", "height", "x", "y"))
                                return subprocess.check_output(["convert", path, "-crop", rect, "+repage", "-depth", "8", "rgb:-"])
                            return pixels(canvas), pixels(state["editorControls"][pixel + "thumbnail"])
                        before = sample("city-pixel")
                        driver.click(window, dict(palette, width=60, height=60))
                        time.sleep(.3)
                        driver.click(window, dict(canvas, width=14, height=14))
                        painted = sample("city-painted")
                        assert all(a != b for a, b in zip(before, painted))
                        click(pixel + "undo")
                        assert sample("city-undone") == before
                        click(pixel + "cancel")
                        control("city-images.current-image")
                    else:
                        if args.gesture_width == 800:
                            driver.key("Return")
                        else:
                            click(target)
                        control(prefix + ".cancel")
                        time.sleep(.6)
                        panel = read()
                        capture(prefix + "-draft", panel)
                        assert panel["editorControls"][prefix + ".cancel"], prefix
                        if prefix in ("rule-unit", "rule-terrain", "rule-tribe", "rule-improvement", "rule-technology"):
                            suffix = ".icon" if prefix in ("rule-improvement", "rule-technology") else ".art"
                            assert panel["editorControls"][prefix + suffix], prefix
                        if prefix == "events":
                            def event(key):
                                key = "events." + key
                                time.sleep(.25)
                                box = control(key)["editorControls"][key]
                                if box["y"] + box["height"] > (552 if args.gesture_width == 800 else 800):
                                    driver.move(window, 93, 315)
                                    for _ in range(8):
                                        driver.button(5, 1)
                                        driver.button(5, 0)
                                    time.sleep(.5)
                                click(key)

                            def choose_event(key, index):
                                event(key)
                                time.sleep(.3)
                                driver.key("Home")
                                for _ in range(index):
                                    driver.key("Down")
                                driver.key("Return")
                                time.sleep(.4)

                            def pick(x, y):
                                box = control("events.pick-map")["editorControls"]["events.pick-map"]
                                driver.click(window, dict(box, x=box["x"] + (x - .5) * box["width"],
                                                          y=box["y"] + (y - .5) * box["height"]))
                                time.sleep(.3)

                            choose_event("trigger-kind", 2)
                            event("add-trigger")
                            event("draft-help")
                            capture("event-turn", control("events.turn"))
                            event("apply")
                            choose_event("action-kind", 1)
                            event("add-action")
                            event("rectangle-pick")
                            time.sleep(.4)
                            for xy in ((.43, .25), (.57, .25), (.57, .7), (.43, .7)):
                                pick(*xy)
                            capture("event-area", control("events.pick-use"))
                            event("pick-undo")
                            assert not read()["editorControls"]["events.pick-use"]["enabled"]
                            pick(.43, .75)
                            event("pick-use")
                            event("destination-pick")
                            time.sleep(.4)
                            pick(.6, .5)
                            control("events.pick-use")
                            driver.key("Escape")
                            capture("event-cancel-pick", control("events.destination"))
                            event("destination-pick")
                            time.sleep(.4)
                            pick(.5, .5)
                            event("pick-use")
                            event("apply")
                            choose_event("action-kind", 2)
                            event("add-action")
                            event("locations-pick")
                            time.sleep(.4)
                            pick(.46, .54)
                            pick(.54, .46)
                            capture("event-creation", control("events.pick-use"))
                            event("pick-use")
                            event("discard")
                            capture("event-actions", control("events.edit-action"))
                        if prefix == "rule-tribe":
                            click(prefix + ".cities")
                            detail = wait(lambda s: "tacitus" in (s.get("tribeDetails") or ""))
                            assert "Rome" in detail["tribeDetails"]
                            capture("tribe-names", detail)
                            close()
                            driver.chord("Control_L", str(i), shift=True)
                            click(target)
                            reloaded = control(prefix + ".cities")
                            assert reloaded["tribeDetails"] == detail["tribeDetails"]
                            capture("tribe-reopened", reloaded)
                        if prefix == "rule-terrain":
                            click(prefix + ".images")
                            child = prefix + ".images."
                            capture("terrain-base", control(child + "current-image"))
                            click(child + "terrain-help")
                            for name, key in (("coast", "End"), ("river", "Up")):
                                click(child + "mode")
                                time.sleep(.3)
                                driver.key(key)
                                driver.key("Return")
                                time.sleep(.5)
                                capture("terrain-" + name, control(child + "current-image"))
                        if prefix in ("rule-technology", "rule-cosmic"):
                            click(prefix + ".help")
                            time.sleep(.4)
                            capture(prefix + "-help", read())
                            expanded = read()["editorControls"][prefix + ".help"]
                            driver.click(window, dict(expanded, height=30))
                            wait(lambda s: s["editorControls"][prefix + ".help"]["height"] < expanded["height"])
                    close()
            driver.chord("Control_L", "f")
            capture("disabled", wait(lambda s: s.get("editorStatus") == "Scenario mode updated."))
            close()
            if args.editor_case == "rules":
                driver.chord("Control_L", "k")
                mode(False, True)
                return

            def picker():
                deadline = time.monotonic() + 12
                while time.monotonic() < deadline:
                    target = driver.window_for(pid, excluding=window, visible=True)
                    if target:
                        driver.wait_placement(target)
                        driver.x.XRaiseWindow(driver.display, target)
                        driver.x.XSetInputFocus(driver.display, target, 1, 0)
                        time.sleep(.4)
                        return
                    time.sleep(.1)
                raise RuntimeError("No native scenario save chooser")

            menu("770")
            picker()
            driver.key("Escape")
            capture("save-cancel", wait(lambda s: s.get("editorStatus") == "Export of scenario cancelled."))
            close()
            destination = root / "campaign.scn"
            driver.chord("Control_L", "s", shift=True)
            picker()
            driver.chord("Control_L", "l")
            driver.chord("Control_L", "a")
            for c in str(destination):
                if c == "_":
                    driver.chord("Shift_L", "minus")
                else:
                    driver.key({"/": "slash", ".": "period", "-": "minus"}.get(c, c))
            driver.key("Return")
            saved = wait(lambda s: (s.get("editorStatus") or "").startswith("Saved scenario to "))
            assert destination.stat().st_size > 1000
            capture("saved", saved)
            checks[-1]["scn"] = identity.sha(destination)
            close()
        if args.editor_case == "parameters":
            menu("768")
            initial = control("scenario.list")
            capture("parameters", initial)
            click("scenario.value")
            driver.chord("Control_L", "a")
            for letter in "campaign":
                driver.key(letter)
            click("scenario.cancel-draft")
            assert control("scenario.value")["scenarioDetails"] == initial["scenarioDetails"]
            close()
            driver.chord("Control_L", "p", shift=True)
            click("scenario.list")
            driver.key("Home")
            driver.key("Down")
            click("scenario.value")
            driver.chord("Control_L", "a")
            driver.key("1")
            driver.key("6")
            click("scenario.apply")
            capture("paradigm", wait(lambda s: "Research cost 16/10" in (s.get("scenarioDetails") or "")))
            click("scenario.list")
            driver.key("Home")
            for i in range(6):
                driver.key("Down")
            click("scenario.apply")
            capture("victory", wait(lambda s: s.get("editorStatus") == "Applied." and "Objective victory: On" in s["scenarioDetails"]))
            close()
        if args.editor_case == "king":
            def subject(key):
                click("civilization.roster")
                driver.key("Home")
                if key:
                    driver.key(key)
                time.sleep(.35)

            def attitude():
                click("civilization.operation")
                time.sleep(.3)
                driver.key("Home")
                driver.key("Down")
                driver.key("Down")
                driver.key("Return")
                return control("civilization.value")["civilizationDetails"]

            menu("765")
            original = control("civilization.roster")
            assert "Caesar → Tokugawa" in original["civilizationDetails"]
            capture("treaties", original)
            attitude()
            edited = field(217)
            capture("attitude", edited)
            assert "Caesar → Tokugawa · Attitude 217" in edited["civilizationDetails"]
            subject("Down")
            reverse = wait(lambda s: "Tokugawa → Caesar" in (s.get("civilizationDetails") or ""))
            assert "Attitude 217" not in reverse["civilizationDetails"]
            capture("counterpart", reverse)
            subject(None)
            assert "Caesar → Tokugawa · Attitude 217" in attitude()
            close()
            driver.chord("Control_L", "k", shift=True)
            assert "Caesar → Tokugawa · Attitude 217" in control("civilization.roster")["civilizationDetails"]
            click("civilization.research")
            research = wait(lambda s: s.get("choices") and s.get("focusedReply") is not None)
            capture("research-choice", research)
            driver.key("Return")
            result = wait(lambda s: not s.get("choices") and s.get("editorStatus") == "Research choice applied.")
            assert "Caesar → Tokugawa · Attitude 217" in result["civilizationDetails"]
            assert "Alphabet" in result["civilizationDetails"]
            capture("research-selected", result)
            close()
        if args.editor_case == "citycheats":
            def ready():
                return wait(lambda s: (s.get("play") or {}).get("CanAct") and not s.get("choices") and not s.get("editorOpen"))

            def reply(number):
                time.sleep(.35)
                driver.click(window, wait(lambda s: (s.get("choices") or {}).get(str(number)))["choices"][str(number)])

            def view():
                if read()["mode"] != "View":
                    driver.key("v")
                    wait(lambda s: s["mode"] == "View")

            # The last city's removal can end play. Found two cities first.
            start_point = active["cursor"]
            view()
            def across(key):
                for direction in (key, "Home" if key == "Left" else "Next"):
                    prior = read()["cursor"]
                    driver.key(direction)
                    wait(lambda s: s["cursor"] != prior)

            across("Left")
            other = read()["cursor"]
            for _ in range(2):
                menu("711")
                click("creation.create")
                wait(lambda s: (s.get("creationDraft") or {}).get("feedback") == "Unit created.")
                close()
            across("Right")
            assert read()["cursor"] == start_point
            driver.key("v")
            wait(lambda s: s["mode"] != "View")
            for i in range(2):
                driver.key("b")
                wait(lambda s: s.get("textInput") and s.get("choices"))
                reply(0)
                wait(lambda s: not s.get("textInput") and s.get("choices"))
                reply(0)
                assert len(ready()["cities"]["Records"]) == i + 1
            view()
            if read()["cursor"] == other:
                across("Right")
            assert read()["cursor"] == start_point
            driver.key("Return")
            city = wait(lambda s: s.get("cityOpen") and (s.get("city") or {}).get("City"))
            stock = city["city"]["City"]["Production"]["Stock"]
            units = len(city["play"]["Units"])
            driver.key("c")
            offer = wait(lambda s: any(int(k) >= 256 for k in (s.get("choices") or {})))
            capture("free-items", offer)
            grant = next(int(k) for k in offer["choices"] if int(k) >= 256)
            reply(grant)
            notice = wait(lambda s: "without spending shields" in (s.get("prompt") or ""))
            capture("free-notice", notice)
            reply(1)
            changed = wait(lambda s: s.get("cityOpen") and len(s["play"]["Units"]) == units + 1)
            assert changed["city"]["City"]["Production"]["Stock"] == stock
            capture("free-unit", changed)
            driver.key("Escape")
            wait(lambda s: not s.get("cityOpen"))
            view()
            assert read()["cursor"] == start_point
            driver.chord("Control_L", "d", shift=True)
            wait(lambda s: len(s["play"]["Units"]) == units and s["play"]["CanAct"])
            view()
            assert read()["cursor"] == start_point
            driver.chord("Shift_L", "d")
            capture("keep-city", wait(lambda s: (s.get("choices") or {}).get("1")))
            reply(0)
            assert len(ready()["cities"]["Records"]) == 2
            path = next(name for name in read()["menu"] if name.endswith("/460"))
            driver.play_command(window, wait, path)
            capture("remove-city", wait(lambda s: (s.get("choices") or {}).get("1")))
            reply(1)
            removed = ready()
            assert len(removed["cities"]["Records"]) == 1 and len(removed["play"]["Units"]) == units
            capture("removed", removed)
        if args.editor_case == "objects":
            def choose(label):
                choices = wait(lambda s: (s.get("objectActions") or {}).get(label))
                time.sleep(.25)
                driver.click(window, choices["objectActions"][label])

            def number(label, text):
                choose(label)
                click("value")
                driver.chord("Control_L", "a")
                for c in text:
                    driver.key(c)

            def commit():
                click("apply")
                return wait(lambda s: s.get("editorStatus") == "Change applied.")

            for i in range(2):
                menu("711")
                click("creation.create")
                wait(lambda s: (s.get("creationDraft") or {}).get("feedback") == "Unit created.")
                close()
            driver.key("b")
            naming = wait(lambda s: s.get("textInput") and s.get("choices"))
            driver.click(window, naming["choices"]["0"])
            founded = wait(lambda s: not s.get("textInput") and s.get("choices"))
            name = founded["command"]["Interaction"]["Spec"]["CityReport"]["Name"]
            time.sleep(.25)
            driver.click(window, read()["choices"]["0"])
            wait(lambda s: not s.get("choices") and s["play"]["CanAct"])
            menu("755")
            initial = control("stack")
            capture("stack", initial)
            first = initial["objectDetails"]
            driver.key("Escape")
            mode(True, True)
            driver.chord("Control_L", "u", shift=True)
            click("stack")
            driver.key("End")
            selected = wait(lambda s: s.get("objectDetails") and s["objectDetails"] != first)
            unit = selected["objectDetails"].split()[0]
            number("Set damage", "5")
            click("cancel-draft")
            assert control("stack")["objectDetails"] == selected["objectDetails"]
            number("Set damage", "3")
            hurt = commit()
            assert hurt["objectDetails"].startswith(unit + " ") and "damage 3 /" in hurt["objectDetails"]
            capture("damage", hurt)
            choose("Set home city")
            click("source")
            time.sleep(.3)
            driver.key("End")
            driver.key("Return")
            housed = commit()
            assert "Home: " + name in housed["objectDetails"] and "damage 3 /" in housed["objectDetails"]
            capture("home", housed)
            click("stack")
            driver.key("Home")
            wait(lambda s: s.get("objectDetails") == first)
            close()
            menu("760")
            number("Set city size", "4")
            size = commit()
            assert name in size["objectDetails"] and "Size 4 " in size["objectDetails"]
            capture("size", size)
            close()
            driver.chord("Control_L", "c", shift=True)
            number("Set shield stock", "31")
            stock = commit()
            assert "Size 4 · shields 31" in stock["objectDetails"]
            capture("shields", stock)
            close()
        if args.editor_case == "ground":
            def terrain():
                panel = control("terrain.apply")
                assert not panel["editorControls"]["terrain.repeat"]
                capture("terrain", panel)
                click("terrain.railroad")
                click("terrain.apply")
                applied = wait(lambda s: (s.get("editorStatus") or "").startswith("Applied at "))
                assert applied["terrainFeatures"] & 12 == 12
                capture("railroad", applied)
                close()

            def destroy(keyboard, count):
                before = read()
                if keyboard:
                    driver.chord("Control_L", "d", shift=True)
                else:
                    menu("750")
                effect = "editor.destruction.completed" if keyboard else "unit.focus.completed"
                after = wait(lambda s: not s["editorOpen"] and s.get("command")
                             and s["command"]["Correlation"] != (before.get("command") or {}).get("Correlation")
                             and any(c["Name"] == effect for c in s["command"]["Committed"]))
                assert len(after["play"]["Units"]) == len(before["play"]["Units"]) - count
                if keyboard:
                    assert after["cursor"] == before["cursor"]
                else:
                    assert after["cursor"] == active["cursor"]
                capture(("key" if keyboard else "menu") + ("-stack" if count else "-empty"), after)

            menu("748")
            terrain()
            driver.key("v")
            time.sleep(.5)
            driver.key("Right")
            destination = wait(lambda s: s["cursor"] != active["cursor"])
            previous = destination["play"]["Observation"]
            driver.chord("Control_L", "F8", shift=True)
            capture("repeat", wait(lambda s: not s["editorOpen"] and s["play"]["Observation"] != previous))
            driver.chord("Shift_L", "F8")
            reset = control("terrain.apply")
            assert reset["terrainFeatures"] & 12 == 12 and not reset["editorControls"]["terrain.repeat"]
            capture("terrain-reset", reset)
            click("terrain.apply")
            wait(lambda s: (s.get("editorStatus") or "").startswith("Applied at "))
            close()
            menu("748")
            assert not control("terrain.apply")["editorControls"]["terrain.repeat"]
            close()
            for keyboard, count in ((True, 0), (True, 2), (False, 0), (False, 2)):
                if read()["cursor"] == active["cursor"]:
                    driver.key("v")
                    time.sleep(.5)
                    driver.key("Right")
                    wait(lambda s: s["cursor"] != active["cursor"])
                for i in range(count):
                    menu("711")
                    click("creation.create")
                    wait(lambda s: (s.get("creationDraft") or {}).get("feedback") == "Unit created.")
                    close()
                destroy(keyboard, count)
        if args.editor_case == "knowledge":
            menu("731")
            initial = control("technology.complete-research")
            assert not initial["editorControls"]["technology.knowledge"]
            capture("research-completion", initial)
            close()
            driver.chord("Shift_L", "F6")
            control("technology.complete-research")
            driver.key("Escape")
            mode(True, True)
            menu("732")
            start = control("technology.apply")
            assert not start["editorControls"]["technology.complete-research"]
            capture("knowledge", start)
            close()
            driver.chord("Control_L", "F6", shift=True)
            state = control("technology.knowledge")
            box = state["editorControls"]["technology.knowledge"]
            driver.click(window, dict(box, height=28))
            time.sleep(.3)
            selected = read()["editorTechnology"]
            for i in range(2):
                click("technology.apply")
                result = wait(lambda s: s.get("editorStatus") == "Technology edit applied."
                              and s.get("editorTechnology") and s["editorTechnology"]["Known"] != selected["Known"])
                assert result["editorTechnology"]["Advance"] == selected["Advance"]
                assert result["editorTechnology"]["Name"] == selected["Name"]
                selected = result["editorTechnology"]
                capture("known" if selected["Known"] else "removed", result)
            close()
        if args.editor_case == "civilization":
            menu("721")
            draft = control("civilization.value")
            assert "Turn 1 " in draft["civilizationDetails"]
            capture("year", draft)
            driver.key("Escape")
            assert mode(True, True)["play"]["Turn"] == 1
            driver.chord("Shift_L", "F4")
            changed = field(65573)
            assert "Turn 37  ·  Calendar year -2200" in changed["civilizationDetails"] and changed["civilizationDetails"] != draft["civilizationDetails"]
            capture("year-recalculated", changed)
            assert field(1)["civilizationDetails"] == draft["civilizationDetails"]
            close()
            menu("752")
            high = field(30001)
            assert "treasury 30000 " in high["civilizationDetails"]
            capture("treasury-limit", high)
            assert close()["play"]["Gold"] == 30000
            driver.chord("Shift_L", "F9")
            low = field(-5)
            assert "treasury 0 " in low["civilizationDetails"]
            capture("treasury-minimum", low)
            assert close()["play"]["Gold"] == 0
            menu("740")
            capture("government", control("civilization.government"))
            close()
            driver.chord("Shift_L", "F7")
            click("civilization.government")
            choices = wait(lambda s: s["choices"] and s["prompt"])
            capture("governments", choices)
            driver.key("Escape")
            wait(lambda s: not s["choices"] and s["editorOpen"])
            close()
            menu("722")
            capture("destroy", control("destruction.roster"))
            close()
            driver.chord("Shift_L", "F5")
            click("destruction.roster")
            driver.key("Home")
            driver.key("Down")
            click("destruction.nation")
            warning_state = control("destruction.cancel")
            assert "Japanese civilization led by Tokugawa" in warning_state["editorStatus"]
            capture("destroy-warning", warning_state)
            click("destruction.cancel")
            close()
        driver.chord("Control_L", "k")
        mode(False, True)
        return

    def upgrade():
        return wait(lambda s: s.get("throneOpen") and s.get("throneOffers")
                    and all(box and box["height"] > 0 for box in s["throneOffers"].values()))

    driver.chord("Shift_L", "q", repeat=True)
    offer = upgrade()
    before = offer["throneRoom"]
    capture("upgrade-cancel", offer)
    driver.key("Escape")
    wait(lambda s: not s["throneOpen"])
    driver.key("q")
    again = upgrade()
    assert again["throneRoom"] == before
    time.sleep(.3)
    if args.gesture_width == 800:
        driver.click(window, again["throneOffers"]["0"])
    else:
        driver.key("Return")
    wait(lambda s: not s["throneOpen"])
    time.sleep(.3)
    driver.play_command(window, wait, "throne")
    inspected = wait(lambda s: s["throneOpen"] and s["throneRoom"])
    assert not inspected["throneOffers"]
    after = inspected["throneRoom"]
    expected = before["Pieces"].copy()
    expected[0] += 1
    assert after == dict(before, Pieces=expected), (before, after)
    capture("upgraded", inspected)
    checks.append(dict(name="throne-change", before=before, after=after))
    driver.key("Escape")
    upgraded = wait(lambda s: not s["throneOpen"])
    assert upgraded["play"]["Observation"]["Revision"] == active["play"]["Observation"]["Revision"] + 1
    active = upgraded

    def creation():
        return wait(lambda s: s.get("creationDraft") and
                    (s["editorControls"].get("creation.create") or {}).get("height", 0) > 0)

    def action(name):
        box = creation()["editorControls"]["creation." + name]
        assert box["enabled"] and 0 < box["y"] < (600 if args.gesture_width == 800 else 850), (name, box)
        driver.click(window, box)
        time.sleep(.25)

    def selector(name):
        return wait(lambda s: s.get("editorHeading") == name and
                    (s["editorControls"].get("control.roster") or {}).get("height", 0) > 0)

    def revealed(value):
        return wait(lambda s: not s["editorOpen"] and (s.get("editorView") or {}).get("Revealed") == value
                    and s["editorView"]["LocalHuman"] == active["editorView"]["LocalHuman"])

    def apply(name):
        driver.click(window, selector(name)["editorControls"]["control.apply"])

    assert not active["editorView"]["Revealed"]
    menu("712")
    reveal = selector("Reveal map")
    assert not reveal["editorControls"]["scope"] and not reveal["editorControls"]["control.action"]
    capture("reveal-draft", reveal)
    driver.key("Escape")
    assert revealed(False)["play"]["Observation"] == active["play"]["Observation"]
    driver.chord("Shift_L", "F2")
    apply("Reveal map")
    capture("revealed", revealed(True))
    driver.key("y")
    hidden = revealed(False)
    assert hidden["editorView"] == active["editorView"]
    driver.chord("Shift_L", "y", repeat=True)
    revealed(True)
    menu("712")
    apply("Reveal map")
    capture("normal", revealed(False))
    # View a named civilization. Y must preserve ViewCiv even when it is non-null.
    driver.chord("Shift_L", "F2")
    box = selector("Reveal map")["editorControls"]["control.roster"]
    driver.click(window, dict(box, y=box["y"] + 56, height=28))
    time.sleep(.2)
    apply("Reveal map")
    viewed = wait(lambda s: not s["editorOpen"] and (s.get("editorView") or {}).get("ViewCivilization") == 2)
    assert viewed["editorView"]["LocalHuman"] == 2
    driver.key("y")
    wait(lambda s: s["editorView"]["Revealed"] and s["editorView"]["ViewCivilization"] == 2)
    driver.key("y")
    capture("named-view", wait(lambda s: s.get("editorView") == viewed["editorView"]))
    menu("712")
    box = selector("Reveal map")["editorControls"]["control.roster"]
    driver.click(window, dict(box, y=box["y"] + 28, height=28))
    time.sleep(.2)
    apply("Reveal map")
    assert revealed(False)["editorView"]["ViewCivilization"] == 1
    menu("712")
    apply("Reveal map")
    assert revealed(False)["editorView"]["ViewCivilization"] is None
    menu("713")
    human = selector("Choose human player")
    assert not human["editorControls"]["control.apply"]["enabled"]
    capture("human-draft", human)
    driver.click(window, human["editorControls"]["control.cancel"])
    revealed(False)
    driver.chord("Shift_L", "F3")
    human = selector("Choose human player")
    box = human["editorControls"]["control.roster"]
    driver.click(window, dict(box, height=30))
    wait(lambda s: s["editorControls"]["control.apply"]["enabled"])
    capture("human-selected", selector("Choose human player"))
    driver.key("Escape")
    revealed(False)
    # Transfer to another live slot and return to the same turn and owner.
    driver.chord("Shift_L", "F3")
    box = selector("Choose human player")["editorControls"]["control.roster"]
    driver.click(window, dict(box, y=box["y"] + 28, height=28))
    wait(lambda s: s["editorControls"]["control.apply"]["enabled"])
    apply("Choose human player")
    other = wait(lambda s: not s["editorOpen"] and s.get("editorView") and
                 s["editorView"]["LocalHuman"] != active["editorView"]["LocalHuman"])
    assert other["play"]["Turn"] == active["play"]["Turn"]
    capture("second-human", other)
    menu("713")
    box = selector("Choose human player")["editorControls"]["control.roster"]
    driver.click(window, dict(box, height=28))
    wait(lambda s: s["editorControls"]["control.apply"]["enabled"])
    apply("Choose human player")
    returned = revealed(False)
    assert returned["play"]["Turn"] == active["play"]["Turn"]
    capture("first-human", returned)
    active = returned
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
