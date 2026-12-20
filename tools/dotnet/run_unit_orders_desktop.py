#!/usr/bin/env python3
"""Stack selection, city orders and paradrop targeting from authored native saves under isolated X11."""
import argparse
import ctypes
import json
import os
from pathlib import Path
import subprocess
import time

from run_application import validate, map_content_inputs
from run_application_native import X11
import write_identity as identity


JOBS = {
    'automate': ('41b','k','k',None),
    'road': ('410','r','r',5), 'irrigate': ('411','i','i',6),
    'mine': ('412','m','m',7), 'transform': ('413','o','o',8),
    'airbase': ('417','e','e',10), 'fortress': ('418','f','t',4),
    'clean': ('420','p','p',9), 'pillage': ('421','P','l',None),
    'blocked': ('410','r','r',5), 'fortify': ('450','f','y',1), 'sleep': ('451','s','s',3),
}


def check_work(driver, window, wait, read, capture, checks, job, route, root, probe):
    before = wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mode') == 'MoveUnits' and s.get('terrainWork'))
    active = before['play']['ActiveUnit']
    code, key, letter, order = JOBS[job]
    path = 'single-player.menu/classic.ORDERS/' + code

    def actor(s):
        return next(u['Unit'] for u in s['play']['Units'] if all(u['Unit'][k] == active[k] for k in ('Slot','Token')))

    def submit(way):
        if way == 'menu':
            driver.play_command(window, wait, path)
        elif way == 'mnemonic':
            driver.chord('Alt_L','o')
            time.sleep(.3)
            driver.key(letter)
        elif key.isupper() or (job == 'clean' and way == 'shift'):
            driver.chord('Shift_L',key.lower())
        else:
            driver.key(key)

    capture('initial')
    if job == 'blocked':
        for index, shortcut in ((5,'r'),(9,'p')):
            problem = next(o for o in before['terrainWork']['Options'] if o['Id']==index)
            assert problem['Rejection'] and not before['commandState']['work.'+str(index)]['enabled']
            driver.key(shortcut)
            after = wait(lambda s:s['message']==problem['Message'])
            assert actor(after)==actor(before) and after['command']==before['command']
            capture('blocked-'+shortcut)
        return
    if job == 'pillage':
        for way in ('key','mnemonic','menu'):
            submit(way)
            choice = wait(lambda s: (s.get('prompt') or '').startswith('Choose an improvement') and s.get('choices'))
            options = choice['command']['Interaction']['Spec']['Options']
            assert {o['Label'] for o in options} == {'Road','Irrigation','Cancel'}
            assert wait(lambda s:s.get('focusedReply') == -1)['visiblePrompt'].endswith('Uses all remaining movement')
            capture('pillage-'+way)
            if way == 'menu':
                row = next(o for o in options if o['Label']=='Road')
                driver.click(window,read()['choices'][str(row['Value'])])
            else:
                driver.key('Escape')
                cancelled = wait(lambda s: not s.get('prompt') and s['play']['CanAct'])
                assert actor(cancelled) == actor(before)
    else:
        submit(route)
    def finished(s):
        if not (s.get('play') or {}).get('CanAct') or s.get('prompt'):
            return False
        if job == 'automate':
            return any(row['Automated'] and row['Unit']['Token']==active['Token'] for row in s['play']['Units'])
        return s['play']['ActiveUnit'] != active

    after = wait(finished)
    unit = actor(after)
    if job != 'automate':
        assert unit['Position'] == actor(before)['Position'] and after['play']['ActiveUnit']
    if order is not None:
        assert unit['Orders']==order, unit
        assert (unit['MovesUsed']==0) == (job=='sleep')
    capture('automated' if job == 'automate' else 'next-unit')
    saved = root / 'Single-Loaded.oc2save'
    saved.unlink(missing_ok=True)
    driver.play_command(window, wait, 'save')
    wait(lambda s: s.get('message', '').startswith('Saved to ') and saved.exists())
    subprocess.run(['dotnet', str(probe), '--verify-job', str(saved), str(active['Slot']['Value']),
                    str(order) if order is not None else job], check=True)
    checks.append(dict(name='restored-job',sha256=identity.sha(saved)))
    checks.append(dict(name=job,route=route,unit=unit,nextUnit=after['play']['ActiveUnit']))


def check_lift(driver, window, wait, read, capture, checks, variant, root, probe):
    before = wait(lambda s:(s.get('play') or {}).get('CanAct') and s.get('mode')=='MoveUnits' and s.get('terrainWork'))
    active = before['play']['ActiveUnit']
    def actor(s):
        return next((u['Unit'] for u in s['play']['Units'] if all(u['Unit'][k]==active[k] for k in ('Slot','Token'))),None)
    def in_play(s):
        return not s.get('prompt') and (s.get('play') or {}).get('CanAct')
    def open_list(route):
        if route == 'key':
            driver.key('l')
        elif route == 'menu':
            driver.play_command(window,wait,'single-player.menu/classic.ORDERS/442')
        else:
            driver.chord('Alt_L','o')
            time.sleep(.3)
            driver.key('f')
        prompt = wait(lambda s: s.get('focusedReply')==-1 and 'airlift' in (s.get('prompt') or '').lower())
        assert 'Harbor' in prompt['visiblePrompt']
        city = next(c for c in prompt['cities']['Records'] if c['Name']=='Juniper')
        capture('airport-'+route)
        return str(city['Slot']['Value'])
    if variant in ('ship','aircraft','used','alone','nofield','busy'):
        if variant == 'busy':
            slot = open_list('key')
            driver.click(window,read()['choices'][slot])
        else:
            driver.key('l')
        reason = {'ship':'ships cannot','aircraft':'aircraft cannot','used':'harbor has already',
                  'alone':'no other owned','nofield':'with an airport','busy':'juniper has already'}[variant]
        refused = wait(lambda s:in_play(s) and reason in s['strip'].lower())
        assert actor(refused)==actor(before) and refused['play']['ActiveUnit']==active
        capture('refusal')
        checks.append(dict(name=variant,reason=refused['strip']))
        return
    for route in ('key','mnemonic','menu'):
        slot = open_list(route)
        if route == 'key' or variant != 'intercept' and route == 'mnemonic':
            driver.key('Escape')
        else:
            driver.click(window,read()['choices'][slot])
            if variant == 'intercept':
                warning = wait(lambda s:s.get('focusedReply')==0 and 'fighters' in (s.get('prompt') or '').lower())
                assert 'Juniper' in warning['visiblePrompt']
                capture('warning-'+route)
                if route == 'menu':
                    driver.click(window,read()['choices']['1'])
                else:
                    driver.key('Escape')
        if route != 'menu':
            cancelled = wait(in_play)
            assert actor(cancelled)==actor(before) and cancelled['play']['ActiveUnit']==active
    result = wait(lambda s:in_play(s) and s['play']['ActiveUnit'] and s['play']['ActiveUnit']!=active)
    if variant=='lift':
        assert actor(result)['Position']==next(c['Position'] for c in result['cities']['Records'] if c['Name']=='Juniper')
        assert actor(result)['MovesUsed']>0
    else:
        assert actor(result) is None
    capture('result')
    driver.key('l')
    wait(lambda s:in_play(s) and 'harbor has already' in s['strip'].lower())
    capture('spent')
    saved=root/'Single-Loaded.oc2save'
    saved.unlink(missing_ok=True)
    driver.play_command(window,wait,'save')
    wait(lambda s:s.get('message','').startswith('Saved to ') and saved.exists())
    subprocess.run(['dotnet',str(probe),'--verify-airports',str(saved)],check=True)
    checks.append(dict(name=variant,actor=actor(result),nextUnit=result['play']['ActiveUnit'],save=identity.sha(saved)))


def check_landing(driver, window, wait, read, capture, checks, variant, route):
    before=wait(lambda s:(s.get('play') or {}).get('CanAct') and s.get('mode')=='MoveUnits' and s.get('terrainWork'))
    def in_play(s):
        return not s.get('prompt') and (s.get('play') or {}).get('CanAct')
    def ship(s):
        return next(r['Unit'] for r in s['play']['Units'] if r['Unit']['Type']['Value']==43)
    def soldier(s):
        return next(r['Unit'] for r in s['play']['Units'] if r['Unit']['Type']['Value']==0)
    def active(s):
        return s['play']['ActiveUnit']['Slot']
    start=ship(before)['Position']
    target={'X':start['X']+2,'Y':start['Y']}
    assert soldier(before)['Orders']==3 and soldier(before)['Position']==start and active(before)==ship(before)['Slot']
    capture('aboard')
    if variant=='unload':
        if route=='menu':
            driver.play_command(window,wait,'single-player.menu/classic.ORDERS/430')
        elif route=='mnemonic':
            driver.chord('Alt_L','o')
            time.sleep(.3)
            driver.key('u')
        else:
            driver.key('u')
        result=wait(lambda s:in_play(s) and active(s)==soldier(before)['Slot'])
        assert soldier(result)['Orders']==-1 and soldier(result)['Position']==start and ship(result)['Position']==start
    elif variant=='stranded':
        driver.key('Right')
        result=wait(lambda s:in_play(s) and 'insufficient movement' in s['strip'].lower())
        assert result['play']['Units']==before['play']['Units']
    elif variant=='port':
        driver.key('Right')
        result=wait(lambda s:in_play(s) and ship(s)['Position']==target and s['cursor']==target)
        assert soldier(result)['Position']==target and soldier(result)['Orders']==-1
    else:
        for way in ('stay','cancel','go'):
            driver.key('Right')
            decision=wait(lambda s:'disembark' in (s.get('prompt') or '').lower() and s.get('focusedReply')==0)
            assert 'Unit '+str(soldier(before)['Slot']['Value']) in decision['visiblePrompt']
            capture('landfall-'+way)
            if way=='cancel':
                driver.key('Escape')
            else:
                driver.click(window,read()['choices']['1' if way=='go' else '0'])
            result=wait(in_play)
            if way!='go':
                assert result['play']['Units']==before['play']['Units']
        assert soldier(result)['Position']==target and soldier(result)['Orders']==-1 and ship(result)['Position']==start
    selected = next(u['Unit'] for u in result['play']['Units'] if u['Unit']['Slot']==active(result))
    assert result['cursor']==selected['Position'] and result['selectedUnit']==result['play']['ActiveUnit']
    capture('result')
    checks.append(dict(name=variant,route=route,ship=ship(result),passenger=soldier(result),active=active(result)))


def check_capture(driver, window, start, wait, read, capture, checks, variant):
    if variant in ("evacuate", "stay", "friend", "partner"):
        driver.click(window, read()["controls"]["end"])
    else:
        driver.key("Right")
    prompts = []
    prior = None
    for i in range(10):

        def advanced(s):
            question = (s.get("command") or {}).get("Interaction")
            if not s.get("prompt"):
                return s.get("command") != start.get("command") and (s.get("play") or {}).get("CanAct")
            if not question or question["Id"] == prior or question["Spec"]["Prompt"] != s["prompt"]:
                return False
            return any(b and b["enabled"] and b["height"] > 0 for b in s["choices"].values())

        step = wait(advanced)
        if not step.get("prompt"):
            break
        prior = step["command"]["Interaction"]["Id"]
        prompt = step["prompt"]
        prompts.append(prompt)
        if prompt.startswith("Move the Palace"):
            assert set(step["choices"]) == {"0", "1"}
            wait(lambda s: s.get("focusedReply") == 0)
            assert "Reserve for 1000" in prompt
        if prompt.startswith("Choose captured technology"):
            assert set(step["choices"]) == (
                {"17", "34", "100"} if variant == "partisans" else {"66", "84", "100"}
            )
        if prompt == "City: Ashford":
            assert step["command"]["Interaction"]["Spec"]["CityReport"]
        capture("decision" + str(i))
        value = (
            "1"
            if step["prompt"].startswith("Attack")
            or variant == "evacuate"
            and step["prompt"].startswith("Move the Palace")
            else next(iter(step["choices"]))
        )
        driver.click(window, read()["choices"][value])
    capture("settled")
    driver.click(window, read()["controls"]["tools"])
    report = wait(lambda s: s.get("log") is not None)
    log = report["log"]
    news = report["cityNews"]
    gold = report["play"]["Gold"]
    checks.append(dict(name="result", prompts=prompts, log=log, news=news, gold=gold))
    assert report["play"]["CanAct"]

    capture("notices")

    if variant in ("friend", "partner"):
        assert (
            "Your allies," in log
            and ("have captured Ashford" if variant == "friend" else "have lost Ashford") in log
        )
        assert "Plunder" not in log and "improvements" not in log and "has been destroyed" in log
        assert not any("Ashford" in n["Text"] and n["zoom"] for n in news)
        driver.key("Escape")
        wait(lambda s: not s.get("toolsOpen") and s.get("log") is None)
        return
    defender = variant in ("stay", "evacuate")
    escape = variant in ("evacuate", "palaceai")
    assert ("escaped to Reserve, spending 1000 gold" in log) == escape
    assert sum(p.startswith("Move the Palace") for p in prompts) == int(defender)
    assert ("Civil war has divided" in log) == (variant == "schism")
    assert ("partisans have gathered near Ashford" in log) == (variant == "partisans")
    assert ("recaptured Ashford" in log) == (variant == "recapture")
    assert prompts.count("City: Ashford") == int(not defender)
    if variant in ("spoils", "partisans"):
        assert prompts.index("Choose captured technology") < prompts.index("City: Ashford")
        assert ("Advance 66" if variant == "spoils" else "Advance 17") in log
    plunder = 1680 if defender else {"palaceai": 3000, "schism": 125}.get(variant, 500)
    assert f"Plunder: {plunder} gold" in log
    for item in (39, 40):
        phrase = "You " + ("lost" if defender else "captured") + f" improvements {item} in Ashford"
        assert log.count(phrase) == 1
        assert any(phrase in n["Text"] and n["details"]["Item"] == -item for n in news)
    if defender:
        assert gold == (1319 if escape else 2320)
        assert all(not n["zoom"] for n in news if "Ashford" in n["Text"])
        focus = "escaped to Reserve" if escape else "Reserve:"
    else:
        assert gold == 100 + plunder
        assert not any(n["zoom"] for n in news if "Reserve" in n["Text"])
        focus = "Plunder:"
    def location(state):
        return next(n["zoom"] for n in state["cityNews"] if focus in n["Text"])

    zoom = location(read())
    if zoom["y"] + zoom["height"] > report["controls"]["cities"]["y"] - 26:
        driver.move(window, zoom["x"] - 50, report["controls"]["cities"]["y"] - 90)
        driver.button(5, 1)
        driver.button(5, 0)
        wait(lambda s: location(s)["y"] < zoom["y"])
        capture("scrolled")
        zoom = location(read())
    driver.click(window, zoom)
    view = wait(
        lambda s: s.get("cityOpen")
        and s.get("city")
        and (s["cityControls"].get("close") or {}).get("enabled")
    )
    city = view["city"]["City"]
    facilities = [f["Item"] for f in city["Facilities"]]
    assert city["Name"] == ("Reserve" if defender else "Ashford")
    assert (1 in facilities) == (variant == "evacuate")
    assert (39 in facilities and 40 in facilities) == (not defender)
    checks.append(dict(name="review", city=city["Name"], facilities=facilities))
    capture("review")
    driver.click(window, read()["cityControls"]["close"])
    wait(lambda s: not s.get("cityOpen") and s.get("log") == log)
    driver.key("Escape")
    wait(lambda s: s.get("log") is None and (s.get("play") or {}).get("CanAct"))


def check_city_news(driver, window, start, wait, read, capture, checks, variant):
    review_kind = variant
    if variant in ("teach", "persistent", "king"):
        variant = "riot"
    if variant in ("heat", "climate", "smog", "disaster"):
        driver.click(window, read()["controls"]["tools"])
        pre = wait(lambda s: s.get("environment"))
        driver.key("Escape")
        wait(lambda s: s.get("log") is None)
    driver.click(window, read()["controls"]["end"])
    prior = None
    for i in range(8):

        def advanced(s):
            if (s.get("wonderContinue") or {}).get("height", 0) > 0 or s.get("encyclopediaOpen"):
                return True
            if not s.get("prompt"):
                return (s.get("play") or {}).get("Turn", -1) > start["play"]["Turn"] and s["play"]["CanAct"]
            question = (s.get("command") or {}).get("Interaction")
            if not question or question["Id"] == prior or question["Spec"]["Prompt"] != s["prompt"]:
                return False
            box = s["choices"].get("0") or {}
            return box.get("enabled") and box.get("height", 0) > 0

        current = wait(advanced)
        if current.get("wonderContinue"):
            assert variant in ("monument", "expired") and current["wonderPlaying"] == 0
            if variant == "monument":
                wait(lambda s: s["wonderFrames"] > 0)
            capture("movie")
            film = read()
            checks.append(dict(name="playback", status=film["wonderStatus"], frames=film["wonderFrames"]))
            if variant == "expired":
                assert film["wonderStatus"] == "Video unavailable." and film["wonderSkip"] is None
            else:
                driver.click(window, read()["wonderSkip"])
                wait(lambda s: s["wonderSkip"] is None)
                capture("skip")
                assert read()["wonderStatus"] == "Video skipped."
            driver.click(window, read()["wonderContinue"])
            wait(lambda s: s.get("wonderPlaying") is None)
            continue
        if current.get("encyclopediaOpen"):
            capture("context")
            details = read()["encyclopediaReference"]
            assert "improvements 39" in details and "100 shields" in details
            assert ("Already obsolete with Advance 84" in details) == (variant == "expired")
            checks.append(dict(name="reference", description=details))
            driver.key("Escape")
            wait(lambda s: not s.get("encyclopediaOpen"))
            continue
        if not current.get("prompt"):
            break
        prior = current["command"]["Interaction"]["Id"]
        checks.append(dict(name="decision", text=current["prompt"]))
        capture("prompt" + str(i))
        if review_kind == "teach" and current["prompt"] == "Choose the next advance.":
            assert read()["researchGuide"]
            checks.append(dict(name="first-research"))
        reply = "1" if variant == "abandon" and "Abandon Juniper" in current["prompt"] else "0"
        if "Abandon Juniper" in current["prompt"]:
            assert read()["focusedReply"] == 0
            if variant == "lasttown":
                driver.key("Return")
                continue
        driver.click(window, read()["choices"][reply])
    assert not current.get("prompt")
    if review_kind in ("mining", "military", "caravan"):
        expected = {"mining": ["mine", "road"], "military": ["military"], "caravan": ["trade unit"]}[review_kind]
        for index, text in enumerate(expected):
            guide = wait(lambda s: ((s.get("tutorialGuide") or {}).get("help") or {}).get("height", 0) > 0)
            tip = guide["tutorialGuide"]
            assert text in tip["Text"].lower(), tip
            slot = 0 if review_kind == "mining" else 2
            assert tip["subject"]["Slot"] == slot
            capture("hint" + str(index))
            driver.click(window, tip["help"])
            article = wait(lambda s: s.get("encyclopediaOpen"))
            page = article["encyclopediaSelection"]
            if page:
                assert page["Kind"] == 3 and page["RuleSlot"] == slot
            else:
                assert f"Unit {slot}" in article["encyclopediaReference"], article["encyclopediaReference"]
            capture("reading" + str(index))
            driver.key("Escape")
            restored = wait(lambda s: not s.get("encyclopediaOpen") and s.get("tutorialGuide"))
            assert restored["tutorialGuide"]["Sequence"] == tip["Sequence"] and restored["play"] == guide["play"]
            if index:
                driver.key("Escape")
            else:
                driver.click(window, restored["tutorialGuide"]["dismiss"])
            wait(lambda s: (s.get("tutorialGuide") or {}).get("Sequence") != tip["Sequence"])
            checks.append(dict(name="unit-guide", tip=tip["Text"], slot=slot, page=page))
        assert not read().get("tutorialGuide")
        capture("resume")
        return
    if review_kind == "teach":
        assert any(c["name"] == "first-research" for c in checks)
        assert not read().get("tutorialGuide")
    capture("settled")
    driver.click(window, read()["controls"]["tools"])
    shown = wait(lambda s: s.get("log") is not None)
    capture("messages")
    assert shown["play"]["Turn"] == start["play"]["Turn"] + 1
    roster = {r["Name"]: r for r in shown["cities"]["Records"]}
    units = [u["Unit"]["Type"]["Value"] for u in shown["play"]["Units"]]
    checks.append(
        dict(
            name="settled-turn",
            turn=shown["play"]["Turn"],
            cities=roster,
            units=units,
            gold=shown["play"]["Gold"],
            news=shown["cityNews"],
            government=shown["play"]["Government"],
        )
    )
    if variant == "fullarmy":
        assert "capacity" in shown["log"].lower(), shown["log"]
        assert len(units) == len(start["play"]["Units"]) == 1949
        assert roster["Juniper"]["Production"] == 2 and roster["Juniper"]["ShieldBox"] > 0
        checks.append(dict(name="production-at-capacity", text=shown["log"]))
        driver.key("Escape")
        wait(lambda s: s.get("log") is None and s["play"]["CanAct"])
        return
    if variant in ("heat", "climate", "smog", "disaster"):
        before = pre["environment"]
        after = shown["environment"]
        log = shown["log"]
        checks.append(dict(name="world", before=before, after=after, log=log))
        assert before["pollution"] == 0 and after["pollution"] == {"smog": 1, "disaster": 6}.get(variant, 0)
        assert (before["terrain"] != after["terrain"]) == (variant == "climate")
        assert ("Scientists warn that pollution may cause global warming" in log) == (variant == "heat")
        assert ("Global warming is changing" in log) == (variant == "climate")
        assert (shown.get("locateSite") is not None) == (variant == "smog")
        if variant in ("smog", "disaster"):
            assert "Civil disorder" in log
            text = "Pollution has appeared" if variant == "smog" else "meltdown"
            notice = next(n for n in shown["cityNews"] if text in n["Text"])
            assert "Juniper" in notice["Text"] and notice["zoom"]
            if variant == "smog":
                driver.click(window, read()["locateSite"])
                visit = wait(lambda s: s.get("cursor") == {"X": 24, "Y": 20} and s.get("log") is None)
                assert visit["play"]["ActiveUnit"] == shown["play"]["ActiveUnit"]
                capture("site")
                checks.append(dict(name="location", site=visit["cursor"]))
                driver.click(window, read()["controls"]["tools"])
                wait(lambda s: s.get("log") == log)
            else:
                assert notice["details"]["Item"] == -21
            zoom = next(n["zoom"] for n in read()["cityNews"] if text in n["Text"])
            driver.click(window, zoom)
            view = wait(
                lambda s: s.get("cityOpen")
                and s.get("city")
                and (s["cityControls"].get("close") or {}).get("enabled")
            )
            city = view["city"]["City"]
            assert city["Name"] == "Juniper" and city["Size"] == (6 if variant == "disaster" else 12)
            facilities = [f["Item"] for f in city["Facilities"]]
            assert 21 not in facilities
            checks.append(dict(name="review", city=city["Name"], size=city["Size"], facilities=facilities))
            capture("review")
            driver.click(window, read()["cityControls"]["close"])
            wait(lambda s: not s.get("cityOpen") and s.get("log") == log)
        driver.key("Escape")
        wait(lambda s: s.get("log") is None and (s.get("play") or {}).get("CanAct"))
        capture("return")
        return
    if variant in ("monument", "expired", "near", "rival", "lostwonder", "withdraw"):
        completed = variant in ("monument", "expired")
        for kind in ("reference", "playback"):
            assert sum(c["name"] == kind for c in checks) == int(completed)
        notices = shown["cityNews"]
        if variant in ("withdraw", "near"):
            assert len(notices) == (2 if variant == "near" else 1)
            assert all(n["zoom"] is None and n["details"]["Item"] == -39 for n in notices)
            assert "Shore" not in shown["log"]
            if variant == "near":
                assert "nearing completion" in notices[0]["Text"]
            assert "abandoned building" in notices[-1]["Text"]
            return
        if variant == "rival":
            assert (
                len(notices) == 2
                and "completed improvements 39 in Shore" in notices[0]["Text"]
                and notices[0]["zoom"] is None
            )
    if variant in ("lasttown", "abandon"):
        assert sum(c.get("text", "").startswith("Abandon Juniper") for c in checks) == 1
        assert "Grove" in roster and ("Juniper" in roster) == (variant == "lasttown")
        assert (2 in units) == (variant == "abandon")
    else:
        expected = {
            "build": "Completed improvements 4",
            "automatic": "Completed improvements 4",
            "repeat": "Cannot build",
            "obsolete": "Unit 2 to Unit 3",
            "monument": "Completed improvements 39",
            "expired": "Completed improvements 39",
            "rival": "Cannot build improvements 39",
            "lostwonder": "Cannot build improvements 39",
            "shortage": "Production cannot support",
            "diplomat": "Completed Unit 2",
            "famine": "Food shortages cost one population",
            "limit": "Growth requires",
            "upkeep": "Unable to pay upkeep",
            "riot": "Civil disorder",
            "calm": "Order has been restored",
            "revolt": "Continued disorder",
            "festival": "citizens are celebrating",
            "ended": "celebration has ended",
        }[variant]

        def find(state):
            return [n for n in state["cityNews"] if expected in n["Text"]]

        count = 2 if variant == "shortage" else 1
        assert len(find(shown)) == count, shown["cityNews"]
        if variant == "shortage":
            assert units.count(2) == 2 and len(start["play"]["Units"]) == 4
        if variant == "diplomat":
            assert units.count(2) == 1
        item = find(read())[0]
        assert "Juniper" in item["Text"] and item["details"]["Caption"]
        driver.click(window, item["zoom"])

        def prepared(s):
            return (
                s.get("cityOpen")
                and s.get("city")
                and (s["cityControls"].get("production") or {}).get("enabled")
                and s["play"]["CanAct"]
                and not s.get("prompt")
            )

        if review_kind in ("teach", "persistent"):
            def button(s):
                return (s.get("cityControls") or {}).get("guide-next") or {}

            offer = wait(lambda s: button(s).get("enabled") and button(s).get("height", 0) > 0)
            capture("disorder-offer")
            if review_kind == "persistent":
                driver.key("Escape")
            else:
                driver.click(window, button(offer))
                wait(lambda s: s.get("cityDetail") == "happiness" and button(s).get("height", 0) > 0)
                capture("disorder-faces")
                driver.click(window, button(read()))
                wait(lambda s: "guide-close" not in s["cityControls"] and button(s).get("height", 0) > 0)
                capture("disorder-work")
                driver.click(window, button(read()))
            wait(lambda s: not button(s))
            checks.append(dict(name="disorder-guide", mode=review_kind))

        review = wait(prepared)
        assert "guide-next" not in review["cityControls"]
        if review_kind == "teach":
            assert review["cityDetail"] == "happiness"
        capture("review")
        report = review["city"]["City"]
        prod = report["Production"]
        assert report["Name"] == "Juniper" and review["cityExitAction"] == "Close city"
        facilities = [f["Item"] for f in report["Facilities"]]
        checks.append(
            dict(
                name="review",
                production=prod,
                facilities=facilities,
                disorder=report["Disorder"],
                celebrating=report["Celebrating"],
                size=report["Size"],
            )
        )
        if variant in ("expired", "monument", "rival", "lostwonder"):
            wonders = [f for f in report["Facilities"] if f["Item"] == 39]
            assert len(wonders) == int(variant in ("expired", "monument"))
            if wonders:
                assert wonders[0]["Expired"] == (variant == "expired") and prod["Stock"] == 0
            else:
                assert prod["Stock"] >= (2000 if variant == "lostwonder" else 5)
            checks.append(dict(name="wonder-state", wonders=wonders))
        if variant == "famine":
            assert report["Size"] == 2 and "Size 3" in item["details"]["Caption"]
        if variant == "limit":
            assert report["Size"] == 6 and 9 not in facilities and "Food consumption exceeds" in shown["log"]
        if variant == "upkeep":
            assert 4 not in facilities and shown["play"]["Gold"] == 40
        if variant in ("riot", "revolt", "calm"):
            assert report["Disorder"] == (variant != "calm")
        if variant == "revolt":
            assert shown["play"]["Government"]["Name"] == "governments 0" and "Civil disorder" in shown["log"]
        if variant in ("festival", "ended"):
            assert report["Celebrating"] == (variant == "festival")
        if variant in ("build", "automatic", "repeat"):
            assert item["details"]["Item"] == -4 and 4 in facilities
            assert prod["Item"] == (2 if variant == "automatic" else -4)
            assert prod["Automated"] == (variant == "automatic")
            assert prod["Stock"] >= 2000 if variant == "repeat" else prod["Stock"] == 0
        if variant == "obsolete":
            assert item["details"]["Item"] == 3 and 3 in units and prod["Item"] == 3
        if variant == "build":
            driver.click(window, read()["cityControls"]["production"])
            wait(lambda s: (s.get("choices", {}).get("2") or {}).get("height", 0) > 0)
            capture("reselect")
            driver.click(window, read()["choices"]["2"])
            changed = wait(lambda s: prepared(s) and s["city"]["City"]["Production"]["Item"] == 2)
            capture("next")
            checks.append(dict(name="next", production=changed["city"]["City"]["Production"]))
        driver.click(window, read()["cityControls"]["close"])
        back = wait(lambda s: s.get("log") is not None and not s.get("cityOpen"))
        assert len(find(back)) == count and back["play"]["Turn"] == shown["play"]["Turn"]


def check_industry(driver, window, wait, read, capture, checks, variant):
    def ready(s):
        return (
            s.get("cityOpen")
            and (s.get("cityControls", {}).get("production") or {}).get("enabled")
            and s.get("city")
            and (s.get("play") or {}).get("CanAct")
            and (s["cityControls"].get("close") or {}).get("width", 0) > 0
            and not s.get("prompt")
        )

    def report(s):
        return s["city"]["City"]

    wait(lambda s: (s.get("play") or {}).get("CanAct") and s.get("mode") == "MoveUnits")
    driver.key("v")
    state = wait(lambda s: s.get("mode") == "View" and s["play"]["CanAct"])
    area = state["worldMap"]
    driver.move(
        window, area["x"] + area["width"] / 2 - 128 * state["camera"]["Zoom"], area["y"] + area["height"] / 2
    )
    driver.button(1, 1)
    driver.button(1, 0)
    city = wait(ready)
    assert city["cityExitAction"] == "Close city"
    capture("city")

    def open_choices():
        current = report(read())["Production"]["Item"]
        driver.key("c")
        return wait(
            lambda s: (s.get("productHelp", {}).get("2") or {}).get("height", 0) > 0
            and s.get("focusedReply") == current
        )

    def stock(item, amount):
        current = wait(ready)
        actual = report(current)["Production"]
        assert (actual["Item"], actual["Stock"]) == (item, amount)
        checks.append(dict(name="stock", item=item, shields=amount))

    def control(name):
        shown = wait(lambda s: ready(s) and (s["cityControls"][name] or {}).get("width", 0) > 0)
        driver.click(window, shown["cityControls"][name])

    def click_disabled(box):
        assert not box["enabled"]
        driver.move(window, box["x"] + box["width"] / 2, box["y"] + box["height"] / 2)
        driver.button(1, 1)
        driver.button(1, 0)

    if variant in ("sell", "poor", "disorder", "purchase"):
        selling = variant == "sell"
        gold = city["play"]["Gold"]

        def items(s):
            return {o["Item"] for o in report(s)["Facilities"]}

        if selling:
            assert {1, 4, 6} <= items(city)
            assert not city["cityControls"]["sell.1"]["enabled"]
            click_disabled(city["cityControls"]["sell.1"])
            capture("palace")
            assert not read()["prompt"] and items(read()) == items(city)
        for reply in ([0] if variant in ("poor", "disorder") else [0, 1]):
            control("sell.4" if selling else "buy")
            question = wait(lambda s: s.get("focusedReply") == 0 and s["choices"]["0"]["width"] > 0)
            text = question["prompt"]
            capture("offer" + str(reply))
            assert str(gold) in text and ("improvements 4" if selling else "Unit 2") in text
            assert ("1" in question["choices"]) == (variant in ("sell", "purchase"))
            if variant == "disorder":
                assert "disorder" in text.lower()
            price = 80 if selling else 37
            assert str(price) in text
            hitbox = question["choices"][str(reply)]
            driver.click(window, hitbox)
            now = wait(ready)
            assert now["play"]["Gold"] == gold + reply * (price if selling else -price)
            assert report(now)["Production"]["Stock"] == (50 if reply and not selling else 36)
            assert items(now) == (items(city) - {4} if reply and selling else items(city))
            checks.append(
                dict(
                    name="transaction",
                    prompt=text,
                    reply=reply,
                    gold=now["play"]["Gold"],
                    facilities=report(now)["Facilities"],
                    production=report(now)["Production"],
                )
            )
        if selling:
            now = wait(lambda s: ready(s) and (s["cityControls"]["sell.6"] or {}).get("width", 0) > 0)
            assert report(now)["ImprovementSold"] and not now["cityControls"]["sell.6"]["enabled"]

            def upkeep(s):
                return sum(o["Upkeep"] for o in report(s)["Facilities"])

            assert upkeep(city) - upkeep(now) == next(
                o["Upkeep"] for o in report(city)["Facilities"] if o["Item"] == 4
            )
            click_disabled(now["cityControls"]["sell.6"])
            capture("second")
            assert (
                not read()["prompt"] and items(read()) == items(now) and read()["play"]["Gold"] == gold + 80
            )
        capture("returned")
        control("close")
        wait(lambda s: not s.get("cityOpen"))
        return

    if variant == "advice":
        control("advice")
        received = wait(
            lambda s: ready(s)
            and s.get("productionAdvice")
            and (s["cityControls"]["automate.1"] or {}).get("width", 0) > 0
        )
        assert report(received)["Production"] == report(city)["Production"]
        capture("counsel")
        entries = received["productionAdvice"]["Options"]
        checks.append(dict(name="recommendations", options=entries))
        assert {o["Military"] for o in entries} == {True, False} and all(
            o["Name"] and o["Explanation"] for o in entries
        )
        for mode in (1, 2, 0):
            control("automate." + str(mode))

            def applied(s):
                if not ready(s):
                    return False
                prod = report(s)["Production"]
                return (
                    prod["Automated"]
                    and prod["UnitsOnly"] == (mode == 1)
                    and prod["ImprovementsOnly"] == (mode == 2)
                )

            automated = wait(applied)
            assert not automated.get("productionAdvice")
            assert report(automated)["Production"]["Item"] == (-3 if mode == 2 else 2)
            capture("auto" + str(mode))
            checks.append(dict(name="automated", mode=mode, production=report(automated)["Production"]))
        control("next")
        wait(lambda s: ready(s) and report(s)["Name"] != report(city)["Name"])
        control("previous")
        back = wait(lambda s: ready(s) and report(s)["Name"] == report(city)["Name"])
        assert report(back)["Production"] == report(automated)["Production"]
        capture("revisited")
        control("production")
        wait(lambda s: (s.get("choices", {}).get("2") or {}).get("width", 0) > 0)
        driver.click(window, read()["choices"]["2"])
        manual = wait(lambda s: ready(s) or s.get("focusedReply") == 0)
        if manual.get("prompt"):
            driver.click(window, manual["choices"]["1"])
        restored = wait(lambda s: ready(s) and not report(s)["Production"]["Automated"])
        assert report(restored)["Production"]["Item"] == 2
        capture("manual")
        control("close")
        wait(lambda s: not s.get("cityOpen"))
        return

    if variant == "race":
        for item in (-39, -40, 2):
            options = open_choices()
            entries = options["command"]["Interaction"]["Spec"]["Options"]
            assert "Expired wonder" in next(o["Detail"] for o in entries if o["Value"] == -40)
            assert "Expired wonder" not in next(o["Detail"] for o in entries if o["Value"] == -39)
            capture("choose" + str(item))
            driver.click(window, read()["choices"][str(item)])
            state = wait(lambda s: ready(s) or s.get("focusedReply") == 0)
            if state.get("prompt"):
                driver.click(window, state["choices"]["1"])
            now = wait(lambda s: ready(s) and report(s)["Production"]["Item"] == item)
            assert report(now)["Production"]["Stock"] == {-39: 18, -40: 18, 2: 9}[item]
            capture("order" + str(item))
            checks.append(dict(name="order", production=report(now)["Production"]))
        control("close")
        wait(lambda s: not s.get("cityOpen"))
        return
    opened = open_choices()
    capture("choose")
    assert {"2", "4", "-4", "-38", "-39"} == opened["choices"].keys()

    def hit(key, item):
        driver.click(window, read()[key][str(item)])

    if variant == "select":
        driver.click(window, read()["restrictions"]["box"])
        wait(lambda s: s["restrictions"]["open"])
        capture("blocked")
        driver.key("Escape")
        stock(2, 36)
        opened = open_choices()
        for item, detail in ((2, "Firepower"), (-4, "Upkeep"), (-38, "gold"), (-39, "once")):
            hit("productHelp", item)
            ref = wait(lambda s: s.get("encyclopediaOpen"))
            capture("help" + str(item))
            assert detail in ref["encyclopediaReference"]
            driver.key("Escape")
            restored = wait(lambda s: not s.get("encyclopediaOpen") and s.get("focusedReply") == item)
            assert opened["command"] == restored["command"]
        driver.key("Escape")
        settled = wait(ready)
        assert report(settled)["Production"] == report(city)["Production"]
    else:
        hit("choices", 4)
        stock(4, 36)
        for item, before, after, confirm in ((-4, 4, 18, False), (-4, 4, 18, True), (-39, -4, 9, True)):
            open_choices()
            hit("choices", item)
            quote = wait(lambda s: s.get("focusedReply") == 0 and "1" in s.get("choices", {}))
            assert "50%" in quote["prompt"] and str(after) + " shields" in quote["prompt"]
            capture("confirm" + str(item) + str(confirm))
            hit("choices", int(confirm))
            stock(item if confirm else before, after if confirm else 36)
        capture("changed")
    capture("returned")
    driver.click(window, read()["cityControls"]["close"])
    wait(lambda s: not s.get("cityOpen"))


def check_garrison(driver, window, wait, read, capture, checks, variant, root, probe):
    def box(s, key):
        return (s.get("cityControls", {}).get(key) or {}) if s.get("cityOpen") else {}

    def ready(s):
        return box(s, "close").get("enabled") and s.get("city") and not s.get("prompt")

    def click(key):
        b = wait(lambda s: box(s, key).get("enabled") and box(s, key).get("height", 0) > 0)
        driver.click(window, box(b, key))

    def report(s):
        return s["city"]["City"]

    state = wait(lambda s: (s.get("play") or {}).get("CanAct") and s.get("mode") == "MoveUnits")
    driver.key("v")
    state = wait(lambda s: s.get("mode") == "View" and s["play"]["CanAct"])
    area = state["worldMap"]
    driver.move(
        window, area["x"] + area["width"] / 2 - 128 * state["camera"]["Zoom"], area["y"] + area["height"] / 2
    )
    driver.button(1, 1)
    driver.button(1, 0)
    state = wait(ready)
    capture("city")
    r = report(state)
    guard = r["PresentUnits"][0]["Owned"]
    away = r["SupportedUnits"][0]["Owned"]
    assert guard["Home"] != r["City"]["Slot"] and away["Position"] != r["Position"]
    remote = "support." + str(away["Slot"]["Value"])
    here = "local.0"
    click("support-map")
    wait(lambda s: s.get("cityDetail") == "support-map")
    capture("support")
    click("units")
    click(here if variant in ("station", "removeguard", "activeclose") else remote)
    s = wait(lambda s: box(s, "order.cancel").get("enabled"))
    capture("actions")
    checks.append(
        dict(
            name="options", options=[k for k, v in s["cityControls"].items() if v and k.startswith("order.")]
        )
    )
    driver.key("Escape")
    wait(lambda s: ready(s) and not box(s, "order.cancel"))
    assert report(read()) == r
    click(here)
    wait(lambda s: box(s, "order.cancel").get("enabled"))
    click("happiness")
    wait(lambda s: s.get("cityDetail") == "happiness")
    click("units")
    wait(lambda s: s.get("cityDetail") == "units" and not box(s, "order.cancel"))
    assert report(read()) == r

    def actor(state, reference):
        return next(
            (
                entry["Unit"]
                for entry in state["play"]["Units"]
                if all(entry["Unit"][k] == reference[k] for k in ("Slot", "Token"))
            ),
            None,
        )

    def action(item, key):
        click(item)
        click("order." + key)

    def changed(who, test):
        return wait(lambda s: ready(s) and not box(s, "order.cancel") and test(actor(s, who)))

    if variant == "station":
        action(here, "open-home")
        wait(lambda s: ready(s) and report(s)["Name"] == "Pine")
        capture("home")
        click("previous")
        wait(lambda s: ready(s) and report(s)["Name"] == "Hazel")
        action(here, "city.unit.sleep")
        changed(guard, lambda u: u["Orders"] == 3)
        capture("sleep")
        action(here, "city.unit.clear")
        changed(guard, lambda u: u["Orders"] == -1)
        action(here, "city.unit.home")
        now = changed(guard, lambda u: u["Home"] == r["City"]["Slot"])
        assert len(report(now)["SupportedUnits"]) == 2
        capture("reassigned")
        action(here, "city.unit.fortify")
        now = changed(guard, lambda u: u["Orders"] == 1 and u["MovesUsed"] > 0)
        checks.append(dict(name="fortified", unit=actor(now, guard)))
        click(here)
        final = wait(lambda s: box(s, "order.cancel").get("enabled"))
        assert not box(final, "order.unit.select") and not box(final, "order.city.unit.fortify")
        capture("spent")
        click("order.cancel")
    elif variant == "recall":
        action(remote, "city.unit.recall")
        now = changed(away, lambda u: u["Orders"] == 11)
        assert actor(now, away)["Position"] == away["Position"]
        capture("ordered")
        checks.append(dict(name="ordered", unit=actor(now, away)))
    elif variant == "removeguard":
        for keep in [True, False]:
            action(here, "unit.disband")
            ask = wait(
                lambda s: "Disband" in (s.get("prompt") or "")
                and (s.get("choices", {}).get("1") or {}).get("height", 0) > 0
            )
            capture("keep" if keep else "remove")
            driver.click(window, read()["choices"]["0" if keep else "1"])
            if keep:
                now = wait(ready)
                assert actor(now, guard) == guard
            else:
                now = changed(guard, lambda u: u is None)
                assert not report(now)["PresentUnits"] and report(now)["Production"]["Stock"] == 27
                capture("removed")
                checks.append(dict(name="credit", stock=report(now)["Production"]["Stock"]))
    elif variant == "recallvisit":
        action(remote, "locate")
        found = wait(lambda s: not s.get("cityOpen") and s.get("cursor") == away["Position"])
        assert actor(found, away) == away
        capture("located")
        return
    else:
        action(here, "unit.select")
        selected = wait(lambda s: ready(s) and s["play"]["ActiveUnit"]["Slot"] == guard["Slot"])
        capture("active")
        action(remote, "activate-close")
        closed = wait(lambda s: not s.get("cityOpen") and s["play"]["ActiveUnit"]["Slot"] == away["Slot"])
        capture("active-closed")
        checks.append(
            dict(name="activated", first=selected["play"]["ActiveUnit"], last=closed["play"]["ActiveUnit"])
        )
        return
    click("close")
    wait(lambda s: not s.get("cityOpen"))
    if variant == "recall":
        saved = root / "Single-Loaded.oc2save"
        driver.play_command(window, wait, "save")
        wait(lambda s: s.get("message", "").startswith("Saved to ") and saved.exists())
        subprocess.run(
            ["dotnet", str(probe), "--verify-job", str(saved), str(away["Slot"]["Value"]), "recall"],
            check=True,
        )
        checks.append(dict(name="restored-recall", sha256=identity.sha(saved)))


def check_radius(driver, window, wait, read, capture, checks, args):
    scale = args.scale

    def ready(s):
        return s.get('cityOpen') and not s.get('panorama') and (s.get('cityControls', {}).get('tile.20') or {}).get('enabled')

    def report(s):
        return s['city']['City']

    def click(key):
        hit(
            wait(lambda s: ready(s) and (s['cityControls'].get(key) or {}).get('height', 0) > 0)[
                'cityControls'
            ][key]
        )

    def hit(control):
        box = dict(control)
        for k in ('x', 'y', 'width', 'height'):
            box[k] *= scale
        driver.click(window, box)

    wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mode') == 'MoveUnits')
    driver.key('v')
    state = wait(lambda s: s.get('mode') == 'View' and s['play']['CanAct'])
    capture('map')
    box = state['worldMap']
    driver.move(
        window,
        scale * (box['x'] + box['width'] / 2 - 128 * state['camera']['Zoom']),
        scale * (box['y'] + box['height'] / 2),
    )
    driver.button(1, 1)
    driver.button(1, 0)
    state = wait(ready)
    capture('start')
    checks.append(dict(name='prepared', report=report(read())))
    assert report(state)['Name'] == 'Hazel'
    driver.key('w')
    wait(lambda s: s.get('cityFocus') == 'tile.20')
    capture('focus')
    initial = report(read())

    def labor(r):
        return [t['Index'] for t in r['Tiles'] if t['Worked']]

    def values(t):
        return t['Food'], t['Shields'], t['Trade']

    def verify(r):
        worked = [t for t in r['Tiles'] if t['Worked']]
        assert len(worked) + len(r['Citizens']['Specialists']) == r['Size'] + 1
        resources = r['Resources']
        for key in ('Food', 'Shields', 'Trade'):
            assert sum(t[key] for t in worked) == resources[key], (key, r)
        item = r['Production']
        net = resources['Shields'] - resources['ShieldSupport']
        assert item['Stock'] == 2 and item['Cost'] == 50 and item['Turns'] == (48 + net - 1) // net

    def record(label, s):
        r = report(s)
        verify(r)
        checks.append(
            dict(
                name=label,
                workers=labor(r),
                specialists=r['Citizens']['Specialists'],
                resources=r['Resources'],
                production=r['Production'],
                focus=s['cityFocus'],
                position=r['Position'],
            )
        )

    def navigate(index):
        # Walk the same doubled-coordinate lattice as the keyboard, starting at the center.
        driver.key('w')
        wait(lambda s: s.get('cityFocus') == 'tile.20')
        for key in routes[index]:
            driver.key(key)
        wait(lambda s: s.get('cityFocus') == 'tile.' + str(index))

    def press(index):
        if args.route == 'key':
            navigate(index)
            driver.key('space')
        else:
            click('tile.' + str(index))

    def change(index, label):
        old = read()['city']['Observation']['Revision']
        press(index)
        time.sleep(0.2)
        s = wait(
            lambda s: ready(s)
            and s['city']['Observation']['Revision'] != old
            and s.get('cityFocus') == 'tile.' + str(index)
        )
        record(label, s)
        return report(s)

    routes = [
        ['Prior'],
        ['Right'],
        ['Next'],
        ['Down'],
        ['End'],
        ['Left'],
        ['Home'],
        ['Up'],
        ['Up', 'Right'],
        ['Down', 'Right'],
        ['Down', 'Left'],
        ['Up', 'Left'],
        ['Up', 'Prior'],
        ['Right', 'Prior'],
        ['Right', 'Next'],
        ['Down', 'Next'],
        ['Down', 'End'],
        ['Left', 'End'],
        ['Left', 'Home'],
        ['Up', 'Home'],
        [],
    ]
    boxes = read()['cityControls']
    cells = [i for i in range(21) if boxes.get('tile.' + str(i))]
    assert len(cells) == (12 if args.radius == 'flatborder' else 21), cells
    for i in cells:
        box = boxes['tile.' + str(i)]
        assert box['width'] > 0 and box['height'] > 0
        if args.route == 'key':
            navigate(i)
        else:
            driver.move(window, scale * (box['x'] + box['width'] / 2), scale * (box['y'] + box['height'] / 2))
            time.sleep(0.14)
            wait(lambda s: s.get('workTile') == i)
    checks.append(dict(name='targets', cells=cells, route=args.route, scale=scale))
    # The empty notch between B[13] and B[14] lies inside the map's rectangle.
    center = boxes['tile.20']
    dx, dy = center['width'] / 2, center['height'] / 2

    def point(x, y):
        driver.move(window, scale * (center['x'] + (x + 1) * dx), scale * (center['y'] + (y + 1) * dy))

    point(3.5, 0)
    driver.button(1, 1)
    driver.button(1, 0)
    time.sleep(0.25)
    assert read()['city'] == state['city']
    for x, i in ((0.43, 20), (0.57, 0)):
        point(x, -x)
        wait(lambda s: s.get('workTile') == i)
    assert not initial['Tiles'][12]['Available'] and initial['Tiles'][12]['Food'] is None
    for i in (1, 12):
        assert not initial['Tiles'][i]['Available'] and not initial['Tiles'][i]['Worked']
        press(i)
        time.sleep(0.25)
        assert read()['city'] == state['city']
    capture('blocked')

    def panorama(label, dismiss=None):
        old = read()['city']
        if dismiss:
            driver.key('v')
        else:
            click('view')
        wait(lambda s: (s.get('panorama') or {}).get('close') and s['panorama']['close']['height'] > 0)
        capture(label)
        start = read()['panorama']['offset']
        driver.key('Right')
        end = wait(lambda s: s.get('panorama') and s['panorama']['offset'] > start)['panorama']['offset']
        capture(label + '-right')
        if args.radius == 'crowded':
            for _ in range(18):
                driver.key('Right')
            capture('wonder')
            end = read()['panorama']['offset']
        driver.key('Left')
        wait(lambda s: s.get('panorama') and s['panorama']['offset'] < end)
        if dismiss:
            driver.key(dismiss)
        else:
            hit(read()['panorama']['close'])
        assert wait(ready)['city'] == old
        # Wait for the restored report to be presented before the next
        # pointer action, especially after a high-DPI panorama.
        time.sleep(.5)
        assert ready(read())
        checks.append(dict(name='pan-' + label, start=start, end=end, dismiss=dismiss or 'click'))

    if args.radius == 'crowded':
        assert (
            initial['Citizens']['Specialists']
            and initial['Resources']['Food'] < initial['Resources']['FoodRequired']
        )
        assert len(initial['Facilities']) >= 20 and any(f['Item'] >= 39 for f in initial['Facilities'])
        assert initial['Disorder']
        panorama('large-town', 'Escape')
        click('close')
        wait(lambda s: not s.get('cityOpen'))
        return
    verify(initial)
    assert not initial['Citizens']['Specialists']
    original = labor(initial)
    worked = next(t for t in initial['Tiles'][:20] if t['Worked'])
    free = [
        t for t in initial['Tiles'][:20] if t['Available'] and not t['Worked'] and values(t) != values(worked)
    ]
    if args.radius == 'wrapborder':
        free = [t for t in free if t['Position']['X'] > 10]
    other = free[0]
    a, b = worked['Index'], other['Index']
    after = change(a, 'release')
    assert labor(after) == [i for i in original if i != a]
    assert after['Citizens']['Specialists'] == [1]
    capture('specialist')
    who = 'citizen.' + str(initial['Size'] - 1)
    if args.route == 'key':
        driver.key('s')
        wait(lambda s: s.get('cityFocus') == who)
        driver.key('space')
    else:
        click(who)
    if args.radius == 'tiny':
        refused = wait(lambda s: ready(s) and 'size 5' in (s.get('cityFeedback') or ''))
        assert report(refused)['Citizens']['Specialists'] == [1]
        capture('refused')
    else:
        role = wait(lambda s: ready(s) and report(s)['Citizens']['Specialists'] == [2])
        record('tax', role)
    changed = change(b, 'assignment')
    assert not changed['Citizens']['Specialists']
    assert labor(changed) == sorted([i for i in original if i != a] + [b])
    capture('assigned')
    checks.append(dict(name='transfer', previous=worked, assigned=other))
    if args.radius == 'workers':
        click('happiness')
        wait(lambda s: s.get('cityDetail') == 'happiness')
        large = args.width == 800
        new_size = (1200, 850) if large else (800, 600)
        driver.x.XResizeWindow(driver.display, window, *(round(v * scale) for v in new_size))
        driver.x.XFlush(driver.display)
        wait(lambda s: ready(s) and (s['cityControls']['close']['x'] > 800) == large)
        assert labor(report(read())) == labor(changed)
        driver.x.XResizeWindow(
            driver.display, window, round(args.width * scale), round((600 if large else 850) * scale)
        )
        driver.x.XFlush(driver.display)
        wait(lambda s: ready(s) and (s['cityControls']['close']['x'] > 800) != large)
        capture('resized')
        panorama('town', 'Return')
    click('next')
    wait(lambda s: ready(s) and report(s)['Name'] == 'Pine')
    capture('neighbor')
    if args.radius == 'workers':
        panorama('pine')
    click('previous')
    wait(lambda s: ready(s) and report(s)['Name'] == 'Hazel')
    assert labor(report(read())) == labor(changed)
    auto = change(a, 'automatic')
    assert labor(auto) == original
    change(a, 'release-again')
    center = change(20, 'center')
    assert labor(center) == original
    capture('auto')
    if args.radius == 'workers':
        driver.key('r')
        wait(lambda s: s.get('cityFocus') == 'name')
        driver.key('BackSpace')
        click('rename')
        invalid = wait(lambda s: ready(s) and 'visible text' in (s.get('cityFeedback') or ''))
        assert report(invalid)['Name'] == 'Hazel'
        capture('invalid-name')
        click('name')
        driver.chord('Control_L', 'a')
        for key in 'holly':
            driver.key(key)
        click('rename')
        wait(lambda s: ready(s) and report(s)['Name'] == 'holly')
        capture('renamed')
    click('close')
    wait(lambda s: not s.get('cityOpen'))
    if args.radius == 'workers':
        capture('returned')
        driver.key('F1')
        shown = wait(
            lambda s: s.get('advisorPrepared') and s.get('advisorKind') == 0 and s.get('advisorCities')
        )
        row = next(r for r in shown['advisorRows'] if r['Name'] == 'holly')
        capture('status')
        hit(read()['advisorCities']['advisors.city.' + row['Key']])
        restored = report(wait(ready))
        assert (
            restored['City'] == initial['City']
            and restored['Name'] == 'holly'
            and labor(restored) == original
        )
        capture('reopened')
        click('close')
        wait(lambda s: s.get('advisorPrepared'))
        driver.key('Escape')
        wait(lambda s: not s.get('advisorsOpen') and not s.get('cityOpen'))


def check_village(driver,window,wait,read,capture,checks,variant):
    before=wait(lambda s:(s.get('play') or {}).get('CanAct') and s.get('mode')=='MoveUnits')["command"]
    capture('start')
    driver.key('Right')
    expected={'tribe':'offers to join','mercenaries':'Mercenaries','metals':'treasure worth','deserted':'deserted',
              'hostile':'hostile village','scrolls':'Ancient scrolls','nomads':'nomads'}[variant]
    if variant in ('scrolls','tribe'):
        title='Begin a revolution' if variant=='scrolls' else 'City:'
        ask=wait(lambda s:title in (s.get('prompt') or '') and (s.get('choices',{}).get('0') or {}).get('height',0)>0)
        if variant=="tribe":
            assert ask["command"]["Interaction"]["Spec"]["CityReport"]["Position"]=={"X":20,"Y":12}
        capture('revolution' if variant=='scrolls' else 'town')
        driver.click(window,read()['choices']['0'])
    result=wait(lambda s:(s.get("play") or {}).get("CanAct") and not s.get("prompt") and s.get("command")!=before)
    capture('result')
    driver.click(window,read()['controls']['tools'])
    log=wait(lambda s:s.get('locateSite'))['log']
    assert expected in log and '20, 12' in log,log
    capture('log')
    driver.click(window,read()['locateSite'])
    visit=wait(lambda s:s.get('cursor')=={'X':20,'Y':12} and s.get('log') is None)
    assert visit['play']['ActiveUnit']==result['play']['ActiveUnit']
    capture('site')
    checks.append(dict(name=variant,message=log,location=visit['cursor']))


def check_stop(driver,window,wait,read,capture,checks,variant):
    before=wait(lambda s:(s.get('play') or {}).get('CanAct') and s.get('mode')=='MoveUnits')
    active=before['play']['ActiveUnit']
    def actor(s):
        return next((u['Unit'] for u in s['play']['Units'] if u['Unit']['Slot']==active['Slot']),None)
    def free(s):
        return (s.get('play') or {}).get('CanAct') and not s.get('prompt')
    start=actor(before)['Position']
    capture('start')
    if variant in ('keepgoing','halt'):
        box=before['worldMap']
        driver.move(window,box['x']+box['width']/2+128*before['camera']['Zoom'],box['y']+box['height']/2)
        key=driver.x.XKeysymToKeycode(driver.display,driver.x.XStringToKeysym(b'Shift_L'))
        driver.input.XTestFakeKeyEvent(driver.display,key,1,0)
        driver.button(1,1)
        driver.input.XTestFakeKeyEvent(driver.display,key,0,0)
        driver.x.XFlush(driver.display)
        driver.button(1,0)
        wait(lambda s:s.get('targeting'))
        driver.button(1,1)
        driver.button(1,0)
        ask=wait(lambda s:'automated movement' in (s.get('prompt') or '') and s.get('focusedReply')==1)
        capture('long')
        assert '26, 20' in ask['visiblePrompt']
        driver.click(window,read()['choices']['1' if variant=='halt' else '0'])
        result=wait(lambda s:free(s) and actor(s)['Position']!=start)
        assert (actor(result)['Orders']==11)==(variant=='keepgoing')
        assert actor(result)['Position']=={'X':24,'Y':20} and result['play']['ActiveUnit']==active
    else:
        driver.key('Left' if variant=='wreck' else 'Right')
        if variant=='tired':
            for accept in (False,True):
                ask=wait(lambda s:'movement remaining' in (s.get('visiblePrompt') or '') and s.get('focusedReply')==1)
                assert 'Tile 22, 20' in ask['visiblePrompt']
                capture('tired-'+str(accept))
                if not accept:
                    driver.key('Escape')
                    assert actor(wait(free))['Position']==start
                    driver.key('Right')
                else:
                    driver.click(window,read()['choices']['0'])
            result=wait(lambda s:free(s) and s.get('battles'))
            assert actor(result) and result['play']['ActiveUnit']!=active
        else:
            expected={'fighter':'fighter','amphibious':'amphibious','zone':'zone of control','pacifist':'cannot attack','ford':'transport','partial':'not enough movement','fuel':'fuel','wreck':'lost at sea'}[variant]
            result=wait(lambda s:free(s) and expected in (s.get('strip') or '').lower())
            if variant in ('fuel','wreck'):
                assert actor(result) is None
            else:
                assert actor(result)['Position']==start
            next_unit=result['play']['ActiveUnit']
            assert next_unit and (next_unit!=active)==(variant in ('fuel','wreck','partial'))
    capture('result')
    checks.append(dict(name=variant,actor=actor(result),nextUnit=result['play']['ActiveUnit'],message=result.get('strip')))


def check_encounter(driver, window, wait, read, capture, checks, variant, root, probe):
    start = wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mode')=='MoveUnits')
    active = start['play']['ActiveUnit']
    def free(s):
        return not s.get('prompt') and (s.get('play') or {}).get('CanAct')
    if variant == "steady":
        for action, before, after in (("cancel", False, False), ("apply", False, True), ("apply", True, False)):
            driver.chord("Control_L", "p")
            for name in ("options.radius", "options.ownership"):
                field = wait(lambda s: name in (s.get("optionFields") or {}))["optionFields"][name]
                assert field["value"] is before
                driver.click(window, field["box"])
                chosen = wait(lambda s: s["optionFields"][name]["value"] != before)
            if action == "cancel":
                capture("layer-options")
            driver.click(window, chosen["optionFields"]["options." + action]["box"])
            changed = wait(lambda s: not s.get("optionsOpen") and free(s))
            assert changed["radiusShown"] is after and changed["ownershipShown"] is after
            assert changed["camera"] == start["camera"] and changed["play"]["ActiveUnit"] == active
            assert changed["cursor"] == start["cursor"] and changed["play"]["Units"] == start["play"]["Units"]
            capture("layers-" + ("cancel" if action == "cancel" else "on" if after else "off"))
    if variant=='swift':
        driver.chord('Control_L','o')
        field=wait(lambda s:'options.field.0' in (s.get('optionFields') or {}))['optionFields']['options.field.0']
        assert field['value']
        driver.click(window,field['box'])
        muted=wait(lambda s:not s['optionFields']['options.field.0']['value'])
        capture('muted')
        driver.click(window,muted['optionFields']['options.apply']['box'])
        wait(lambda s:not s.get('optionsOpen') and free(s))
    if variant=='reduced':
        for action in ('cancel','apply'):
            driver.chord('Control_L','p')
            field=wait(lambda s:'options.motion' in (s.get('optionFields') or {}))['optionFields']['options.motion']
            assert field['value'] is False
            driver.click(window,field['box'])
            selected=wait(lambda s:s['optionFields']['options.motion']['value'])
            capture('motion-'+action)
            driver.click(window,selected['optionFields']['options.'+action]['box'])
            wait(lambda s:not s.get('optionsOpen') and s['reducedMotion']==(action=='apply'))
    capture('approach')
    driver.key('Left' if variant=='outside' else 'Right')
    live = variant in ('steady','stackwin','lostattack','chieftain','swift','customsound','badwave','obscured','reduced')
    special=variant in ('declinespecial','shield','special')
    if special:
        question=wait(lambda s:'nuclear' in (s.get('visiblePrompt') or '') and s.get('focusedReply')==0)
        capture('special-warning')
        if variant=='declinespecial':
            driver.key('Escape')
        else:
            driver.click(window,read()['choices']['1'])
    if not special and not live and variant!='outside':
        def offer():
            shown=wait(lambda s:'Expel' in (s.get('prompt') or '') and s.get('focusedReply')==0)
            assert 'Near Juniper' in shown['visiblePrompt'] and ('Cease-fire' if variant=='truce' else 'Peace') in shown['visiblePrompt']
            assert set(shown['choices'])=={'0','1','2'}
            return shown
        offer()
        capture('encounter')
        if variant=='standdown':
            driver.key('Escape')
            assert wait(free)['play']['ActiveUnit']==active
            driver.key('Right')
            offer()
            time.sleep(.2)
            driver.click(window,read()['choices']['2'])
        elif variant in ('expel','unnamed'):
            driver.key('Return')
        else:
            driver.click(window,read()['choices']['1'])
    if variant in ('challenge','outside','overrule','reprisal','truce'):
        relation='Cease-fire and tribute' if variant=='truce' else 'Peace'
        warning=wait(lambda s:relation in (s.get('visiblePrompt') or '') and s.get('focusedReply')==0 and '2' not in (s.get('choices') or {}))
        capture('warning')
        if variant=='truce':
            driver.key('Return')
        else:
            driver.click(window,read()['choices']['1' if variant in ('overrule','reprisal') else '0'])
    result=wait(lambda s:free(s) and (not live or s.get('battles')))
    if variant=='special':
        flash=wait(lambda s:'Nuclear' in (s.get('impacts') or []))
        capture('impact')
        wait(lambda s:not s.get('impacts'))
    elif special:
        assert not result['impacts']
    if variant=='reduced':
        battle=wait(lambda s:s.get('mapNotices'))
        assert not battle.get('impacts') and battle['battles']
        capture('reduced')
    elif variant=='obscured':
        battle=wait(lambda s:s.get('impacts'))
        assert battle['impacts']==['CombatParticipant'] and 'unidentified unit' in battle['battles'][0]
        capture('obscured')
        wait(lambda s:not s.get('impacts'))
    elif live or variant=='reprisal':
        battle = wait(lambda s:s.get('battles') and 'Explosion' in (s.get('impacts') or []))
        assert battle['impacts'].count('CombatParticipant')==2, battle['battles']
        capture('battle')
        if variant!='swift' and battle['worldMap']['width']<700:
            assert read()['impacts']
            driver.key('Escape')
            assert not wait(lambda s:not s.get('impacts'))['mapNotices']
        else:
            wait(lambda s:not s.get('impacts'))
        checks.append(dict(name='outcome',battles=battle['battles'],effects=battle['impacts']))
    # U06 charges movement on combat entry, before V04 checks the treaty.
    after = result['play']['ActiveUnit']
    assert after and (after==active)==(variant in ('standdown','expel','unnamed'))
    capture('result')
    driver.click(window,read()['controls']['tools'])
    log=wait(lambda s:s.get('log') is not None)['log']
    if variant=='shield':
        assert 'intercepted' in log,log
    if variant=='overrule':
        assert 'blocks an attack' in log,log
    if variant=='reprisal':
        assert 'because of their aggression' in log,log
    if variant=='outside':
        assert 'cannot be expelled' in log,log
    if variant in ('expel','unnamed'):
        assert ('Hillside' if variant=='expel' else 'an undisclosed location') in log,log
    capture('notices')
    if live or variant=='special':
        if variant in ('swift','obscured'):
            assert not read().get('lastSound')
            checks.append(dict(name='muted' if variant=='swift' else 'withheld',cue=None))
        else:
            cue=wait(lambda s:s.get('lastSound'))['lastSound']
            source={'customsound':'WAV ', 'badwave':'Unavailable '}.get(variant,'Stock ')
            assert cue==source+('NUKEXPLO.WAV' if variant=='special' else 'SWORDFGT.WAV'),cue
            checks.append(dict(name='sound',cue=cue))
    if variant=='stackwin':
        assert 'defeated 2' in log and 'veteran' in log,log
    if variant=='chieftain':
        assert '100 gold in ransom' in log,log
    if live or variant in ('reprisal','special'):
        driver.click(window,read()['locateBattle'])
        visit = wait(lambda s:s.get('cursor')=={'X':24,'Y':20} and s.get('log') is None)
        assert visit['play']['ActiveUnit']==after
        capture('battle-site')
    else:
        driver.key('Escape')
    wait(lambda s:s.get('log') is None)
    saved=root/'Single-Loaded.oc2save'
    saved.unlink(missing_ok=True)
    driver.play_command(window,wait,'save')
    wait(lambda s:s.get('message','').startswith('Saved to ') and saved.exists())
    subprocess.run(['dotnet',str(probe),'--verify-encounter',str(saved),'reduced' if variant=='steady' else variant],check=True)
    checks.append(dict(name=variant,active=active,nextUnit=after,log=log,save=identity.sha(saved)))


def check_market(driver, window, wait, read, capture, checks, variant):
    start = wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mode')=='MoveUnits')
    driver.key('v')
    state = wait(lambda s:s.get('mode')=='View' and s['play']['CanAct'])
    before = state['command']
    active = start['play']['ActiveUnit']
    box=state['worldMap']
    x,y=box['x']+box['width']/2,box['y']+box['height']/2
    target={'X':18,'Y':20}
    capture('view')
    driver.move(window,x-2*64*state['camera']['Zoom'],y)
    driver.button(1,1)
    driver.button(1,0)
    if variant=='ownvisit':
        opened=wait(lambda s:s.get('cityOpen') and (s.get('cityControls',{}).get('close') or {}).get('enabled'))
        capture('managed')
        driver.click(window,read()['cityControls']['close'])
    elif variant=='investigated':
        visit=wait(lambda s:'Hillside' in (s.get('prompt') or '') and s.get('choices'))
        assert visit['command']['Interaction']['Spec']['CityReport']['Name']=='Hillside'
        assert not visit.get('cityOpen') and '0' in visit['choices']
        capture('investigated')
        driver.click(window,read()['choices']['0'])
    elif variant=='market':
        shown=wait(lambda s:s.get('market'))
        assert shown['market']['name']=='Hillside' and 'Pears (unavailable)' in shown['market']['demand']
        assert 'Apples' in shown['market']['demand'] and 'Melons' in shown['market']['demand']
        assert not shown.get('cityOpen') and not shown.get('prompt') and shown['command']==before
        capture('demand')
        driver.key('Escape')
        wait(lambda s:not s.get('optionsOpen'))
        driver.key('Return')
        again=wait(lambda s:s.get('market') and s['optionFields'].get('options.city.close'))
        driver.click(window,again['optionFields']['options.city.close']['box'])
    else:
        assert any(u['Unit']['Position']==target for u in state['play']['Units'])
        blocked=wait(lambda s:s.get('cursor')==target)
        time.sleep(.4)
        blocked=read()
        assert not any(blocked.get(k) for k in ('market','prompt','cityOpen','optionsOpen'))
        assert blocked['camera']==state['camera'] and blocked['command']==before
        capture('blocked')
    closed=wait(lambda s:not any(s.get(k) for k in ('optionsOpen','cityOpen','prompt')) and s['play']['CanAct'])
    assert closed['play']['ActiveUnit']==active and closed['play']['Units']==state['play']['Units']
    checks.append(dict(name=variant,unit=active,cursor=closed['cursor']))


def check_site(driver, window, wait, read, capture, checks, variant):
    before = wait(lambda s:(s.get('play') or {}).get('CanAct') and s.get('mode')=='MoveUnits' and s.get('terrainWork'))
    active = before['play']['ActiveUnit']
    initial = before['cities']['Records']
    route = 'single-player.menu/classic.ORDERS/401'

    def in_play(s):
        return not s.get('prompt') and (s.get('play') or {}).get('CanAct')

    def exists(s):
        return any(all(u['Unit'][k]==active[k] for k in ('Slot','Token')) for u in s['play']['Units'])

    if variant in ('settle','last'):
        driver.key('b')
        naming = wait(lambda s:s.get('textInput') and s.get('prompt'))
        assert naming['founding'] and naming['command']['Interaction']['Spec']['TextInput']['MaximumLength']==15
        capture('proposed')
        driver.key('Escape')
        cancelled = wait(in_play)
        assert exists(cancelled) and cancelled['cities']['Records']==initial
        driver.chord('Alt_L','o')
        time.sleep(.3)
        driver.key('b')
        wait(lambda s:s.get('textInput') and s.get('prompt'))
        capture('rename')
        driver.click(window,read()['textInput'])
        driver.chord('Control_L','a')
        for key in 'cedar': driver.key(key)
        driver.click(window,read()['choices']['0'])
        report = wait(lambda s:'cedar' in (s.get('prompt') or '').lower() and not s.get('textInput') and s.get('choices'))
        assert report['command']['Interaction']['Spec']['CityReport']['Name'].lower()=='cedar'
        assert report['founding']
        capture('founded')
        driver.click(window,read()['choices']['0'])
        settled = wait(in_play)
        assert len(settled['cities']['Records'])==len(initial)+1 and not exists(settled)
        if variant == 'last':
            assert not settled['play']['Units'] and settled['play']['ActiveUnit'] is None
            settled = wait(lambda s: (s.get('turnOptions') or {}).get('EndOfTurn'))
            assert not settled['commandState']['work.5']['enabled']
        else:
            assert settled['play']['ActiveUnit'] and settled['play']['ActiveUnit'] != active
        capture('settlement')
        checks.append(dict(name='cancel-and-found',city=report['prompt']))
    elif variant == 'join':
        driver.play_command(window,wait,route)
        joined = wait(lambda s:in_play(s) and not exists(s))
        assert len(joined['cities']['Records'])==len(initial)
        assert next(c for c in joined['cities']['Records'] if c['Name']=='Bay')['Size']==3
        capture('joined')
        checks.append(dict(name='joined',size=3))
    else:
        reason={'capacity':'capacity','crowded':'population','adjacent':'next to','sea':'ocean'}[variant]
        driver.key('b')
        failed=wait(lambda s:in_play(s) and reason in (s.get('strip') or '').lower())
        assert exists(failed) and failed['cities']['Records']==initial
        capture('refusal')
        checks.append(dict(name=variant,reason=failed['strip'],cities=len(initial)))


def check_direction(driver, window, wait, capture, checks, direction):
    # Independent P01 offsets in doubled-column map coordinates.
    steps = {"NE": (0, 1, -1), "E": (1, 2, 0), "SE": (2, 1, 1), "S": (3, 0, 2),
             "SW": (4, -1, 1), "W": (5, -2, 0), "NW": (6, -1, -1), "N": (7, 0, -2)}
    index, dx, dy = steps[direction]
    start = wait(lambda s: (s.get("play") or {}).get("CanAct") and s["mapFocused"])
    active = start["play"]["ActiveUnit"]
    def actor(state):
        return next(row["Unit"] for row in state["play"]["Units"] if row["Unit"]["Token"] == active["Token"])
    before = actor(start)
    path = "single-player.menu/group.additional/move." + str(index)
    driver.play_command(window, wait, path)
    resumed = wait(lambda s: (s.get("play") or {}).get("CanAct") and s["mapFocused"] and actor(s)["Position"] != before["Position"])
    after = actor(resumed)
    assert after["Position"] == {"X": before["Position"]["X"] + dx, "Y": before["Position"]["Y"] + dy}
    assert after["Slot"] == before["Slot"] and after["MovesUsed"] > before["MovesUsed"]
    assert resumed["play"]["Turn"] == start["play"]["Turn"]
    capture(direction)
    checks.append(dict(name=direction + "-step", path=path, before=before, after=after))


def check_more(driver, window, wait, read, capture, checks, root, pid):
    base = "single-player.menu/group.additional/"
    cities = ("city.manage", "city.prepare", "city.production.choose", "city.buy", "city.production.advice")
    start = wait(lambda s: (s.get("play") or {}).get("CanAct") and s["mapFocused"])
    expected = {"save", "new-game", "locate", "research.goal", "civilization.history", "civilization.hall",
                "trade.commodities", "encyclopedia", "editor", "media", *cities, *("move." + str(i) for i in range(8))}
    assert {k[len(base):] for k in start["menu"] if k.startswith(base)} == expected
    assert not start["selectedCity"] and all(not start["menu"][base + item][-1]["enabled"] for item in cities)
    capture("start")

    def popup(name):
        time.sleep(.35)
        child = driver.window_for(pid, excluding=window, visible=True)
        assert child
        path = root / (name + ".png")
        subprocess.run(["import", "-window", str(child), str(path)], check=True)
        checks.append(dict(name=name, sha256=identity.sha(path)))
        return child

    driver.key("F1")
    wait(lambda s: s.get("advisorPrepared") and s.get("advisorCities"))
    capture("select")
    report = read()
    row = report["advisorRows"][0]
    driver.click(window, report["advisorCities"]["advisors.city." + row["Key"]])
    target = wait(lambda s: s.get("cityOpen") and s.get("city"))["city"]["City"]["City"]
    driver.key("Escape")
    wait(lambda s: not s.get("cityOpen") and s.get("advisorPrepared"))
    driver.key("Escape")
    selected = wait(lambda s: s.get("mapFocused") and s.get("selectedCity") == target)
    assert all(selected["menu"][base + item][-1]["enabled"] for item in cities)
    driver.chord("Alt_L", "m")
    wait(lambda s: s["menu"][base + "city.manage"][0]["open"])
    popup("selected-menu")
    branch = base + "move.0"
    driver.key("Home")
    driver.key("Down")
    driver.key("Down")
    driver.key("Right")
    nested = wait(lambda s: s["menu"][branch][1]["open"])
    assert nested["menu"][branch][0]["open"]
    popup("nested-movement")
    driver.key("Escape")
    parent = wait(lambda s: not s["menu"][branch][1]["open"])
    assert parent["menu"][branch][0]["open"] and parent["selectedCity"] == target
    checks.append(dict(name="escape-one-level", city=target))
    driver.key("Escape")
    wait(lambda s: not s["menu"][base + "city.manage"][0]["open"] and s["mapFocused"])

    def number(s):
        return s["command"]["Correlation"]["Command"]["Value"]

    def back():
        state = wait(lambda s: s.get("mapFocused") and (s.get("play") or {}).get("CanAct"))
        assert state["play"]["ActiveUnit"] == start["play"]["ActiveUnit"] and state["selectedCity"] == target
        return state

    labels = {"city.production.choose": "Choose production for Juniper", "city.buy": "Buying Unit 2 costs",
              "research.goal": "Choose a research goal", "civilization.history": "Power history",
              "civilization.hall": "Hall of Fame"}
    results = {"city.prepare": "Juniper  ·  #2  ·  City report refreshed",
               "city.production.advice": "Juniper  ·  #2  ·  Suggested production  ·  Unit 2",
               "trade.commodities": "Supply search requires knowledge of Trade."}
    for item in (*cities, "research.goal", "civilization.history", "civilization.hall", "trade.commodities"):
        previous = number(read())
        driver.play_command(window, wait, base + item)
        if item == "city.manage":
            opened = wait(lambda s: s.get("cityOpen") and s.get("city"))
            assert opened["city"]["City"]["City"] == target
        elif item in results:
            opened = wait(lambda s: s.get("strip") == results[item])
        else:
            opened = wait(lambda s: (s.get("prompt") or "").startswith(labels[item]))
        capture("more-" + item)
        assert number(opened) == previous + 1, (item, previous, opened["command"])
        if item not in results:
            driver.key("Escape")
        resumed = back()
        assert number(resumed) == previous + 1, item
        checks.append(dict(name=item, target=target, command=number(resumed),
                           outcome=opened.get("prompt") or opened.get("strip")))
    for item, flag in (("encyclopedia", "encyclopediaOpen"), ("editor", "editorOpen")):
        driver.play_command(window, wait, base + item)
        opened = wait(lambda s: s.get(flag))
        capture("more-" + item)
        if item == "editor":
            driver.click(window, read()["editorControls"]["close"])
        else:
            driver.key("Escape")
        back()
    driver.key("v")
    wait(lambda s: s.get("mode") == "View")
    driver.key("Right")
    wait(lambda s: s.get("cursor") != start["cursor"])
    driver.play_command(window, wait, base + "locate")
    wait(lambda s: s["cursor"] == start["cursor"])
    capture("located")
    back()
    driver.play_command(window, wait, base + "save")
    saved = root / "Single-Loaded.oc2save"
    wait(lambda s: s.get("message", "").startswith("Saved to ") and saved.exists())
    checks.append(dict(name="save", sha256=identity.sha(saved)))
    driver.play_command(window, wait, base + "media")
    time.sleep(.55)
    child = popup("media-window")
    driver.key("Escape")
    time.sleep(.45)
    assert driver.window_for(pid, excluding=window, visible=True) is None
    driver.play_command(window, wait, base + "new-game")
    title = wait(lambda s: s.get("kind") == "new-game-setup" and (s.get("controls", {}).get("return") or {}).get("enabled"))
    capture("new-game")
    driver.click(window, title["controls"]["return"])
    resumed = back()
    assert resumed["play"]["Turn"] == selected["play"]["Turn"]
    capture("returned")
    checks.append(dict(name="return-game", actor=resumed["play"]["ActiveUnit"], city=resumed["selectedCity"]))


def check_empire(driver, window, wait, read, capture, checks):
    initial = wait(lambda s: (s.get("play") or {}).get("CanAct") and s["mapFocused"])
    active = initial["play"]["ActiveUnit"]
    def units(s):
        return {u["Unit"]["Slot"]["Value"]: u["Unit"] for u in s["play"]["Units"]}
    before = units(initial)
    assert len(before) == 36 and len(initial["cities"]["Records"]) == 18
    assert all(sum(u["Orders"] == order for u in before.values()) == 17 for order in (2, 3))
    capture("empire")
    driver.key("F4")
    report = wait(lambda s: s.get("advisorPrepared") and s["advisorKind"] == 1)
    capture("attitudes")
    twins = [row for row in report["advisorRows"] if row["Name"] == "Juniper"]
    assert len(twins) == 2 and "Unhappy" in twins[-1]["Detail"] and "Unhappy" not in twins[0]["Detail"], twins

    def scroll(button):
        driver.move(window, 350, 328)
        for _ in range(15):
            driver.button(button, 1)
            driver.button(button, 0)
        time.sleep(.5)

    def visit(row, name, keyboard=False):
        key = "advisors.city." + row["Key"]
        box = read()["advisorCities"][key]
        if keyboard:
            driver.key("Return")
        else:
            driver.click(window, box)
        opened = wait(lambda s: s.get("cityOpen") and s.get("city"))
        city = opened["city"]["City"]
        target = city["City"]
        assert row["Key"] == "city.{}.{}".format(target["Slot"]["Value"], target["Token"]["Value"])
        assert city["Name"] == row["Name"]
        if name == "problem":
            assert city["Disorder"] and len(city["PresentUnits"]) == 2
        if not name.startswith("status-") or name in ("status-1", "status-18"):
            capture(name)
        driver.key("Escape")
        wait(lambda s: not s.get("cityOpen") and s.get("advisorPrepared"))
        restored = wait(lambda s: ((s.get("advisorCities") or {}).get(key) or {}).get("y") == box["y"])
        assert restored["play"]["ActiveUnit"] == active and units(restored) == before
        checks.append(dict(name=name + "-return", subject=row, target=target, y=box["y"], actor=active))

    scroll(5)
    capture("tail")
    visit(twins[-1], "problem")
    capture("return")
    visit(twins[-1], "refocus", keyboard=True)
    scroll(4)
    visit(twins[0], "namesake")
    driver.key("Escape")
    wait(lambda s: not s.get("advisorsOpen") and s.get("mapFocused"))
    driver.key("F1")
    status = wait(lambda s: s.get("advisorPrepared") and s["advisorKind"] == 0)
    assert len(status["advisorRows"]) == 18 and len({r["Key"] for r in status["advisorRows"]}) == 18
    capture("status")
    for index, row in enumerate(status["advisorRows"]):
        if index:
            driver.key("Tab")
            time.sleep(.25)
        visit(row, "status-" + str(index + 1), keyboard=index > 0)
    capture("last-row")
    driver.key("Escape")
    back = wait(lambda s: not s.get("advisorsOpen") and s.get("mapFocused"))
    assert back["play"]["ActiveUnit"] == active and units(back) == before
    capture("ready")
    driver.key("Left")
    slot = active["Slot"]["Value"]
    moved = wait(lambda s: (s.get("play") or {}).get("CanAct") and units(s)[slot]["Position"] != before[slot]["Position"])
    after = units(moved)
    expected = dict(before[slot]["Position"])
    expected["X"] -= 2
    assert after[slot]["Position"] == expected and after[slot]["Token"] == active["Token"]
    assert all(u == after[k] for k, u in before.items() if k != slot)
    capture("resumed")
    checks.append(dict(name="empire", cities=len(initial["cities"]["Records"]), units=len(before),
                       standing=34, before=before[slot], after=after[slot]))


def check_aliases(driver, window, wait, read, capture, checks):
    initial = wait(lambda s: s["mode"] == "MoveUnits" and s["play"]["CanAct"])
    driver.chord("Control_L", "o")
    field = wait(lambda s: "options.field.10" in (s.get("optionFields") or {}))["optionFields"]["options.field.10"]
    if not field["value"]:
        driver.click(window, field["box"])
        wait(lambda s: s["optionFields"]["options.field.10"]["value"])
    driver.click(window, read()["optionFields"]["options.apply"]["box"])
    wait(lambda s: not s["optionsOpen"])
    driver.key("v")
    view = wait(lambda s: s["mode"] == "View")
    origin = view["cursor"]
    directions = (("Prior", 9, 1, -1), ("Right", 6, 2, 0), ("Next", 3, 1, 1), ("Down", 2, 0, 2),
                  ("End", 1, -1, 1), ("Left", 4, -2, 0), ("Home", 7, -1, -1), ("Up", 8, 0, -2))
    for keypad in (False, True):
        if keypad:
            driver.key("Num_Lock")
        x, y = origin["X"], origin["Y"]
        for key, number, dx, dy in directions:
            name = "KP_" + str(number) if keypad else key
            x, y = x + dx, y + dy
            driver.key(name)
            current = wait(lambda s: s["cursor"] == {"X": x, "Y": y})
            assert current["play"]["Observation"] == view["play"]["Observation"]
            assert current["play"]["Units"] == initial["play"]["Units"]
            checks.append(dict(name="view-" + name, cursor=current["cursor"]))
        assert current["cursor"] == origin
    capture("view-cursor")
    driver.key("Caps_Lock")
    driver.key("c")
    wait(lambda s: s.get("findResults"))
    capture("caps-find")
    driver.key("Escape")
    wait(lambda s: not s.get("findResults"))
    driver.key("Caps_Lock")
    driver.key("space")

    def at(name):
        return wait(lambda s: s.get("cityOpen") and ((s.get("city") or {}).get("City") or {}).get("Name") == name)

    at("Harbor")
    for index, name in enumerate(("KP_2", "KP_4", "KP_6", "KP_8", "Down", "Left", "Right", "Up")):
        driver.key(name)
        city = "Juniper" if index % 2 == 0 else "Harbor"
        result = at(city)
        assert result["play"]["Units"] == initial["play"]["Units"]
        checks.append(dict(name="city-" + name, city=city))
    capture("cycled")
    driver.key("Num_Lock")
    driver.key("v")
    wait(lambda s: s.get("panorama"))
    driver.key("Return")
    wait(lambda s: s.get("cityOpen") and not s.get("panorama"))
    driver.chord("Shift_L", "x")
    wait(lambda s: not s.get("cityOpen") and s["mode"] == "View")
    driver.chord("Shift_L", "v", repeat=True)
    end = wait(lambda s: s["mode"] == "MoveUnits")
    assert end["play"]["Units"] == initial["play"]["Units"]
    capture("return-map")


def check_order(driver, window, wait, read, capture, checks, variant, pid, root):
    initial = wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mode') == 'MoveUnits')
    active = initial['play']['ActiveUnit']

    def actor(s):
        return next((u['Unit'] for u in s['play']['Units']
                     if all(u['Unit'][k] == active[k] for k in ('Slot','Token'))), None)

    def city(s, name):
        return next(c for c in s['cities']['Records'] if c['Name'] == name)

    def settled():
        return wait(lambda s: not s.get('prompt') and (s.get('play') or {}).get('CanAct') and not s.get('cityOpen'))

    def inspect(name):
        driver.chord('Shift_L','c')
        wait(lambda s: s.get('findResults'))
        driver.click(window, read()['controls']['find.search'])
        driver.chord('Control_L','a')
        for key in name.lower(): driver.key(key)
        found = wait(lambda s: len(s.get('findResults') or []) == 1 and s['findResults'][0].startswith(name))
        driver.click(window, found['controls']['find.open'])
        shown = wait(lambda s: s.get('cityOpen') and ((s.get('city') or {}).get('City') or {}).get('Name') == name
                     and (s['cityControls'].get('close') or {}).get('height', 0)>0)
        capture('support-' + name)
        supported = [u['Target'] for u in shown['city']['City']['SupportedUnits']]
        driver.click(window, shown['cityControls']['close'])
        settled()
        return supported

    old = actor(initial)
    assert old['Home'] == city(initial, 'Juniper')['Slot']
    capture('initial')
    if variant == "translated":
        route = next(name for name in initial["menu"] if name.endswith("/102"))
        original = None
        for step in ("cancel", "apply", "check"):
            if step == "cancel":
                driver.play_command(window, wait, route, open_only=True)
                time.sleep(.3)
                popup = driver.window_for(pid, excluding=window, visible=True)
                assert popup
                path = root / "translated-menu.png"
                subprocess.run(["import", "-window", str(popup), str(path)], check=True, timeout=10)
                checks.append(dict(name="translated-menu", sha256=identity.sha(path)))
                driver.play_command(window, wait, route)
            elif step == "apply":
                driver.chord("Alt_L", "j")
                other = next(name for name in initial["menu"] if name.endswith("/103"))
                wait(lambda s: s["menu"][route][0]["open"] and s["menu"][other][-1]["bounds"])
                for expected in (route, other, route):
                    driver.key("p")
                    selected = wait(lambda s: s["menu"][expected][-1]["focused"])
                    assert selected["menu"][route][0]["open"] and not selected.get("optionsOpen")
                    assert selected["command"] == initial["command"]
                    checks.append(dict(name="focus", id=expected))
                driver.key("Return")
            else:
                driver.chord("Control_L", "p")
            opened = wait(lambda s: "options.field.4" in (s.get("optionFields") or {}))
            field = opened["optionFields"]["options.field.4"]
            if original is None:
                original = field["value"]
            assert field["value"] == (not original if step == "check" else original)
            capture("translated-" + step)
            if step != "check":
                driver.click(window, field["box"])
                wait(lambda s: s["optionFields"]["options.field.4"]["value"] != original)
            if step == "apply":
                driver.click(window, opened["optionFields"]["options.apply"]["box"])
            else:
                driver.key("Escape")
            closed = wait(lambda s: not s.get("optionsOpen") and s.get("mapFocused"))
            assert closed["play"]["Units"] == initial["play"]["Units"] and closed["cursor"] == initial["cursor"]
        last = next(name for name in initial["menu"] if name.endswith("/901"))
        box = initial["menu"][last][0]["bounds"]
        assert box["x"] + box["width"] <= initial["controls"]["end"]["x"] + initial["controls"]["end"]["width"]
        assert box["y"] + box["height"] <= initial["worldMap"]["y"]
        driver.play_command(window, wait, last)
        wait(lambda s: s.get("encyclopediaOpen"))
        capture("translated-last-group")
        driver.key("Escape")
        wait(lambda s: not s.get("encyclopediaOpen") and s.get("mapFocused"))
        checks.append(dict(name="translated", before=original, after=not original, lastGroup=box))
        return
    if variant in ("links", "gap"):
        paths = wait(lambda s: s.get("tradePaths"))["tradePaths"]
        expected = "TradeBonusSatisfied" if variant == "links" else "TradeBonusUnsatisfied"
        assert [p["kind"] for p in paths] == ["TradePartner", expected], paths
        assert paths[0]["points"] == [city(initial, name)["Position"] for name in ("Harbor", "Juniper")]
        assert len(paths[1]["points"]) == (3 if variant == "links" else 2)
        driver.key("v")
        wait(lambda s: s["mode"] == "View")
        driver.key("Left")
        away = wait(lambda s: not s.get("tradePaths") and s["cursor"] != initial["cursor"])
        capture("away")
        driver.key("Right")
        restored = wait(lambda s: s.get("tradePaths") == paths)
        assert restored["play"]["ActiveUnit"] == active and restored["cursor"] == initial["cursor"]
        assert "Juniper" in restored["strip"] and ("Green road link" if variant == "links" else "Dashed road gap") in restored["strip"]
        capture("restored")
        checks.append(dict(name=variant, paths=paths, cursorAway=away["cursor"]))
        return
    if variant in ('credit','remove'):
        inside = variant == 'credit'
        for route in ('key','mnemonic','menu'):
            if route == 'key': driver.chord('Shift_L','d')
            elif route == 'menu': driver.play_command(window,wait,'single-player.menu/classic.ORDERS/460')
            else: driver.chord('Alt_L','o'); time.sleep(.3); driver.key('d')
            prompt = wait(lambda s: s.get('visiblePrompt') and '1' in s.get('choices', {}))
            assert ('Harbor receives 20 shields' if inside else 'No city receives shields') in prompt['visiblePrompt']
            capture('confirm-' + route)
            driver.click(window, read()['choices']['1' if route == 'menu' else '0'])
            after = settled()
            if route != 'menu':
                assert actor(after) == old
                if inside: assert city(after,'Harbor')['ShieldBox'] == 3
        assert actor(after) is None and after['play']['ActiveUnit'] not in (None, active)
        assert len(after['play']['Units']) + 1 == len(initial['play']['Units'])
        if inside: assert city(after,'Harbor')['ShieldBox'] == 23
        capture('survivor')
        checks.append(dict(name='disband-credit' if inside else 'disband-in-field',
                           removed=active, nextUnit=after['play']['ActiveUnit'], cities=after['cities']['Records']))
        return
    if variant == 'rehome':
        driver.play_command(window,wait,'single-player.menu/classic.ORDERS/445')
        after = wait(lambda s: (s.get('play') or {}).get('CanAct') and actor(s)['Home'] == city(s,'Harbor')['Slot'])
        capture('new-home')
        previous = inspect('Juniper')
        current = inspect('Harbor')
        assert active not in previous and active in current
        checks.append(dict(name='support-moved', old=previous, new=current, unit=active))
    elif variant == 'tradehome':
        driver.chord('Alt_L','o'); time.sleep(.3); driver.key('h')
        refused = wait(lambda s:'trade unit' in (s.get('message') or ''))
        assert actor(refused) == old
        capture('refused')
        assert active in inspect('Juniper') and active not in inspect('Harbor')
        checks.append(dict(name='trade-home-refused', unit=active))
    else:
        driver.key('h')
        result = wait(lambda s:(s.get('play') or {}).get('CanAct') and actor(s)['Orders'] == 11)
        assert actor(result)['Home'] == old['Home'] and actor(result)['Position'] == old['Position']
        capture('return-home')
        checks.append(dict(name='return-order',unit=actor(result)))


def check_ship(driver, window, wait, read, capture, checks, variant, root, probe):
    initial = read()
    actor = initial['play']['Observation']['Observer']['Value']
    def choose(key):
        time.sleep(.25)
        driver.click(window, read()['choices'][str(key)])

    def chooser():
        driver.key('F12')
        return wait(lambda s: s.get('choices') and not s.get('spaceship'))

    def settled():
        return wait(lambda s: not s.get('prompt') and (s.get('play') or {}).get('CanAct'))

    def inspect(owner):
        choose(owner)
        question = wait(lambda s: s.get('spaceship'))
        ship = question['spaceship']['Ship']
        assert ship['Civilization'] == owner
        assert ship['CanLaunch'] == ('1' in question['choices'])
        return ship

    if variant=='chronicle':
        driver.key('F7')
        wonders = wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==7)
        assert any(row['Era']==1 and 'Destroyed' in row['Detail'] for row in wonders['advisorRows'])
        capture('eras')
        driver.key('Escape')
        wait(lambda s:not s.get('advisorsOpen') and (s.get('play') or {}).get('CanAct'))
        driver.click(window, initial['controls']['end'])
        previous = None
        shown = False
        for _ in range(12):
            step = wait(lambda s: (s.get('choices') and ((s.get('command') or {}).get('Interaction') or {}).get('Id') not in (None,previous))
                        or (shown and not s.get('prompt') and (s.get('play') or {}).get('CanAct')))
            if not step.get('choices'):
                assert step['play']['Turn']==61
                capture('resumed')
                return
            previous = step['command']['Interaction']['Id']
            if step['prompt'].startswith('Historian report'):
                assert not shown
                report = step['scoring']
                assert report['Author']=='Reed' and report['Subject'] in ('Treasury','Forces','Inventions','Contentment','Citizens')
                ranks = [r['Rank'] for r in report['Rows']]
                assert ranks==[2] and report['Subject']=='Contentment'
                assert sum(r['Local'] for r in report['Rows'])==1
                capture('chronicle')
                checks.append(dict(name='dated-ranking',turn=step['play']['Turn'],report=report))
                shown = True
            else:
                assert step['prompt'].startswith('Choose the next advance'),step['prompt']
            choose(next(iter(step['choices'])))
        raise AssertionError('No return after historian')
    if variant in ('locked','low','score','retire','quit','scheduled','warning','limit','victory','loss'):
        def report(heading,name):
            step = wait(lambda s: (s.get('prompt') or '').startswith(heading) and (s.get('choices',{}).get('0') or {}).get('height',0)>0)
            capture(name)
            return step
        def history():
            step = report('Power history','history')
            chart = step['command']['Interaction']['Spec']['PowerHistory']
            assert len(chart['Dates']) == 15 and chart['Interval'] == 4
            assert [d['Turn'] for d in chart['Dates']] == list(range(1,61,4))
            extinct = [max(0,150-i*15) for i in range(15)]
            assert any(series['Values'] == extinct for series in chart['Series'])
            for series in chart['Series']:
                c = series['Civilization']
                assert series['Values'] in (extinct,[i*(c+2)+c*8+i*i%17 for i in range(15)])
            checks.append(dict(name='retained-series',chart=chart))
            choose(0)
        def fame(name='fame'):
            step = report('Civilization rating',name)
            panel = step['scoring']
            checks.append(dict(name='ladder',panel=panel))
            if variant in ('locked','low'):
                assert len(panel['Titles']) == (24 if variant=='locked' else 1), panel
                assert panel['Titles'][-1] == ('Leader the Navigator 24' if variant=='locked' else 'Leader the Explorer 1')
            choose(0)
        if variant in ('scheduled','warning','limit','victory','loss'):
            def advance(previous, expected=None):
                for _ in range(12):
                    step = wait(lambda s: (s.get('choices') and ((s.get('command') or {}).get('Interaction') or {}).get('Id') not in (None,previous))
                                or (expected is None and not s.get('prompt') and (s.get('play') or {}).get('CanAct')))
                    if not step.get('choices') or expected and step['prompt'].startswith(expected):
                        return step
                    assert step['prompt'].startswith('Choose the next advance'), step['prompt']
                    previous = step['command']['Interaction']['Id']
                    choose(next(iter(step['choices'])))
                raise AssertionError('Turn did not reach the expected report')
            driver.click(window, initial['controls']['end'])
            heading = dict(scheduled='Scheduled retirement',warning='Retirement warning',limit='Scenario warning').get(variant,'Scenario ended')
            notice = advance(None,heading)
            capture('notice')
            checks.append(dict(name='calendar',prompt=notice['prompt']))
            choose(0)
            previous = notice['command']['Interaction']['Id']
            if variant not in ('warning','limit'):
                report('Power history','history')
                choose(0)
                step = report('Civilization score','outcome')
                result = step['scoring']['Report']
                assert result['Scenario'] and not step['scoring']['IncludeRating']
                if variant in ('victory','loss'):
                    assert result['Objective'] and result['CivObjectives']==1
                    assert result['ObjectiveOutcome']==(4 if variant=='loss' else 0)
                    assert result['Cheated']==(variant=='loss')
                checks.append(dict(name='result',report=result))
                choose(0)
                fame()
                hall = report('Hall of Fame','records')
                previous = hall['command']['Interaction']['Id']
                choose(0)
                if variant=='scheduled':
                    keep = report('Keep playing?','continue')
                    previous = keep['command']['Interaction']['Id']
                    choose(1)
            advance(previous)
            driver.key('F9')
            locked = variant=='scheduled'
            report('This game has already been scored' if locked else 'Civilization score','recheck')
            choose(0)
            if locked:
                fame('recheck-fame')
                report('Power history','recheck-history')
                choose(0)
            settled()
            capture('play')
            return
        if variant in ('score','locked','low'):
            driver.key('F9')
            if variant == 'score':
                step = report('Civilization score','score')
                assert step['scoring']['IncludeRating']
                checks.append(dict(name='components',score=step['scoring']))
                choose(0)
            else:
                report('This game has already been scored','locked')
                choose(0)
                fame()
                history()
            settled()
            if variant == 'score':
                for route in ('menu', 'mnemonic'):
                    if route == 'menu':
                        driver.play_command(window,wait,'single-player.menu/classic.WORLD/603')
                    else:
                        driver.chord('Alt_L','w'); time.sleep(.3); driver.key('c')
                    again = report('Civilization score','score-' + route)
                    assert again['scoring'] == step['scoring']
                    choose(0)
                    settled()
                    checks.append(dict(name='score-route-' + route))
            driver.play_command(window,wait,'civilization.hall')
            step = report('Hall of Fame','ordinary-hall')
            assert set(step['choices']) == {'0'}
            choose(0)
            settled()
        else:
            key = 'r' if variant=='retire' else 'q'
            heading = 'Retire from' if variant=='retire' else 'Quit this'
            driver.chord('Control_L',key)
            report(heading,'cancel')
            choose(0)
            settled()
            driver.chord('Control_L',key)
            report(heading,'confirm')
            choose(1)
            if variant=='retire':
                history()
                score = report('Civilization score','final-score')
                assert not score['scoring']['IncludeRating']
                choose(0)
                fame()
                hall = report('Hall of Fame','insertion')
                assert '1' in hall['choices']
                choose(1)
                wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') not in (None,hall['command']['Interaction']['Id']))
                reset = report('Hall of Fame','reinsert')
                assert reset['scoring']['Highlight'] == 0 and len(reset['scoring']['Rows']) == 1
                checks.append(dict(name='reinserted',prompt=reset['prompt']))
                choose(0)
            wait(lambda s: s.get('kind')=='new-game-setup' and not s['busy'])
            capture('closed')
        return

    if variant in ('recall','destroy'):
        offered = chooser()
        rival, cancel = map(int,offered['choices'])
        assert cancel == -1 and rival != actor
        before = inspect(rival)
        assert before['Launched'] == (variant == 'recall')
        capture('prior')
        choose(0)
        settled()
        if read()['turnOptions']['EndOfTurn']:
            driver.key('Return')
            wait(lambda s: not s['turnOptions']['EndOfTurn'])
        if not read()['commandState']['move.1']['enabled']:
            driver.click(window, read()['worldMap'])
            active = wait(lambda s: s['commandState']['move.1']['enabled'] or (s.get('prompt') or '').startswith('Receive an emissary'))
            if active.get('prompt'):
                choose(1)
                wait(lambda s: s['commandState']['move.1']['enabled'])
        driver.play_surface(window, read, wait, 'move.1')
        previous = None
        captured = False
        for _ in range(8):
            step = wait(lambda s: s.get('choices') and ((s.get('command') or {}).get('Interaction') or {}).get('Id') not in (None,previous)
                        or captured and not s.get('prompt') and (s.get('play') or {}).get('CanAct'))
            if not step.get('prompt'):
                break
            previous = step['command']['Interaction']['Id']
            if step['prompt'].startswith('City: '):
                captured = True
                choose(0)
            elif step['prompt'].startswith(('Attack the ', 'Receive an emissary')):
                choose(1)
            else:
                raise AssertionError(step['prompt'])
        assert captured
        capture('capture-report-closed')
        settled()
        driver.click(window, read()['controls']['tools'])
        log = wait(lambda s: s.get('log'))['log']
        assert ('returning home' if variant == 'recall' else 'destroyed') in log, log
        capture('loss')
        driver.key('Escape')
        wait(lambda s: s.get('log') is None)
        assert 'No spaceships' in chooser()['prompt']
        capture('empty')
        choose(0)
        settled()
        checks.append(dict(name='capital-loss',ship=before,notice=log))
        return
    if variant in ('arrival','rival','defeat','conquest'):
        driver.click(window, initial['controls']['end'])
        previous = None
        seen = False
        for _ in range(18):
            step = wait(lambda s: s.get('choices') and ((s.get('command') or {}).get('Interaction') or {}).get('Id') not in (None,previous))
            inter = step['command']['Interaction']
            previous = inter['Id']
            if seen:
                assert step['prompt'].startswith('Power history')
                capture('next-report')
                checks.append(dict(name='return',prompt=step['prompt'][:180]))
                return
            if inter['Spec'].get('Ending') is not None:
                assert inter['Spec']['Ending'] == ['defeat','arrival','rival','conquest'].index(variant)
                if variant in ('arrival','rival'):
                    assert all(value in step['prompt'] for value in ('3950 BC','30,000','3900 BC','Leader'))
                if variant == 'conquest':
                    assert all(value in step['prompt'] for value in ('North Coast','Island League','Hill Kingdom'))
                if variant == 'defeat':
                    assert 'Leader' in step['prompt']
                capture('ending')
                checks.append(dict(name='ending-content',kind=inter['Spec']['Ending'],prompt=step['prompt']))
                seen = True
            if 'landing' in step['prompt'].lower():
                capture('landing')
            key = next(iter(step['choices']))
            wait(lambda s: (s.get('choices',{}).get(key) or {}).get('height',0)>0)
            choose(key)
        raise AssertionError('Ending did not reach next report')
    if variant in ('automatic','pending'):
        if variant == 'automatic':
            driver.click(window, initial['controls']['end'])
        seen = False
        ship = None
        previous = None
        for _ in range(10):
            step = wait(lambda s: s.get('choices') and ((s.get('command') or {}).get('Interaction') or {}).get('Id') not in (None, previous)
                        or (s.get('play') or {}).get('CanAct') and s['play']['Turn'] > initial['play']['Turn'])
            if not step.get('choices'):
                break
            previous = step['command']['Interaction']['Id']
            if step['prompt'] == 'Choose the next advance.':
                wait(lambda s: (s.get('choices',{}).get('0') or {}).get('height',0)>0)
            elif step.get('spaceship'):
                ship = step['spaceship']['Ship']
                assert seen and ship['Civilization'] == rival != actor
                assert ship['Launched'] and not ship['CanLaunch'] and set(step['choices']) == {'0'}
                assert not any(e['Name']=='spaceship.launched' for e in step['command']['Committed'])
                capture('rival-flight')
            else:
                rival = step['command']['Interaction']['Spec']['SpaceshipLaunch']['Value']
                assert rival != actor and not seen
                seen = True
                capture('rival-launch')
            choose(0)
            if variant == 'pending' and ship:
                break
        assert seen and ship and ship['Launched']
        settled()
        chooser()
        assert inspect(rival) == ship
        choose(0)
        settled()
        checks.append(dict(name='rival-reopened',flight=ship))
        return
    builds = ['first','engine','fuel','habitat','life','solar','maxed']
    if variant in builds:
        part = builds.index(variant)
        driver.click(window, initial['controls']['end'])
        def question(previous=None):
            return wait(lambda s: s.get('choices') and ((s.get('command') or {}).get('Interaction') or {}).get('Id') not in (None, previous))
        def research(step):
            if step['prompt'] != 'Choose the next advance.':
                return step
            wait(lambda s: (s.get('choices',{}).get('0') or {}).get('height',0)>0)
            choose(0)
            return None

        step = research(question())
        if part == 6:
            wait(lambda s: s['play']['Turn'] > initial['play']['Turn'] and s['play']['CanAct'])
            capture('maxed')
            driver.click(window, read()['controls']['tools'])
            log = wait(lambda s: 'Cannot add' in (s.get('log') or ''))
            assert 'Juniper' in log['log'] and 'spaceship' in log['log']
            capture('blocked-log')
            checks.append(dict(name='blocked',notice=log['log'],strip=log['strip']))
            driver.key('Escape')
            wait(lambda s: s.get('log') is None)
            chooser()
            assert inspect(actor)['Parts'] == [39,8,8,4,4,4]
            choose(0)
            settled()
            return
        if part:
            assert len(step['choices']) == (2 if part <= 2 else 3)
            capture('select')
            index = part - (1 if part <= 2 else 3)
            if index:
                choose(0)
                step = question(step['command']['Interaction']['Id'])
                assert 'full' in step['prompt'].lower()
                capture('reselect')
            choose(index)
            step = research(question(step['command']['Interaction']['Id']))
        if not step:
            step = wait(lambda s: s.get('spaceship'))
        display = step['spaceship']
        assert display['Ship']['Civilization'] == actor
        after = display['Ship']['Parts']
        before = display['Previous']
        assert [x-y for x,y in zip(after,before)] == [int(i==part) for i in range(6)]
        capture('installed')
        checks.append(dict(name='production', before=before, after=after))
        choose(0)
        settled()
        chooser()
        assert inspect(actor)['Parts'] == after
        choose(0)
        settled()
        return

    if variant == 'disabled':
        assert not initial['commandState']['spaceship.view']['enabled']
        driver.key('F12')
        time.sleep(.45)
        assert not read()['prompt'] and read()['command'] == initial['command']
        checks.append(dict(name='bloodlust-suppressed'))
        return
    offered = chooser()
    capture('chooser')
    if variant == 'empty':
        assert set(offered['choices']) == {'0'} and 'No spaceships' in offered['prompt']
        choose(0)
        settled()
        checks.append(dict(name='empty-dismissed'))
        return
    owners = list(map(int,offered['choices']))
    assert owners == (list(range(1,8)) if variant == 'fleet' else [actor]) + [-1]
    driver.key('Escape')
    settled()
    def verify_performance(ship):
        # V07 §§2–3. These stock fixtures have nonnegative raw counts,
        # no extra human players, P=75 and one rival with Fusion.
        parts = ship['Parts']
        structure = parts[0]
        module = 4 if ship['Civilization'] == actor else 1
        limits = [39, min(8, (structure+1)//4), min(8, max(0, (structure-1)//4)),
                  *(min(module, max(0, (structure+offset)//8)) for offset in (1, -3, -7))]
        _, engines, tanks, beds, life, solar = [min(n, cap) for n, cap in zip(parts, limits)]
        support = 100 * life // max(1, beds)
        energy = 200 * solar // max(1, beds + life)
        mass = sum(max(1,n)*weight for n,weight in zip(parts,(1,4,4,16,16,16)))
        thrust = [0,1,2,3,4,6,8,11,14][min(engines,tanks)]
        flight = mass * (56 if ship['Fusion'] else 75) // (10*thrust + 1)
        success = min(100,support)*min(100,energy)//100 - max(0,flight-150)//10
        for field, expected in dict(Limits=limits, Population=parts[3], Support=support, Energy=energy,
                                    Mass=mass, Fuel=100*tanks//max(1,engines), FlightTime=flight,
                                    Success=max(0,success)).items():
            assert ship[field] == expected, (field, expected, ship)

    for route in ('menu', 'mnemonic'):
        if route == 'menu':
            driver.play_command(window, wait, 'single-player.menu/classic.WORLD/606')
        else:
            driver.chord('Alt_L', 'w'); time.sleep(.3); driver.key('s')
        state = wait(lambda s: s.get('choices'))
        assert list(map(int, state['choices'])) == owners
        capture('world-' + route)
        driver.key('Escape')
        settled()
        checks.append(dict(name='spaceship-' + route + '-cancel', owners=owners))
    if variant == 'fleet':
        for part, rival in enumerate(i for i in owners if i not in (actor,-1)):
            chooser()
            ship = inspect(rival)
            assert ship['Parts'][part] == 0 and not ship['CanLaunch']
            assert ship['OverCapacity'] == any(p>l for p,l in zip(ship['Parts'],ship['Limits']))
            assert ship['Fusion'] == (part == 4)
            verify_performance(ship)
            capture(f'without-{part}')
            checks.append(dict(name='rival',ship=ship))
            choose(0)
            settled()
    driver.play_command(window, wait, 'spaceship.view')
    wait(lambda s: str(actor) in s.get('choices',{}))
    ready = inspect(actor)
    assert ready['CanLaunch'] and ready['Success'] > 0
    verify_performance(ready)
    capture('ready')
    prior = read()['command']['Interaction']['Id']
    driver.key('F12')
    time.sleep(.35)
    assert read()['command']['Interaction']['Id'] == prior and read()['spaceship']['Ship'] == ready
    checks.append(dict(name='second-window-suppressed'))
    choose(1)
    launch = wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Spec',{}).get('SpaceshipLaunch'))
    assert not launch.get('spaceship')
    capture('launch')
    choose(0)
    flight = wait(lambda s: s.get('spaceship') and s['spaceship']['Ship']['Launched'])
    after = flight['spaceship']['Ship']
    assert not after['CanLaunch'] and after['Parts'] == ready['Parts']
    assert sum(e['Name']=='spaceship.launched' for e in flight['command']['Committed']) == 1
    capture('in-flight')
    choose(0)
    settled()
    chooser()
    assert inspect(actor) == after
    choose(0)
    settled()
    saved = root / 'Single-Loaded.oc2save'
    saved.unlink(missing_ok=True)
    driver.play_command(window, wait, 'save')
    wait(lambda s: s.get('message','').startswith('Saved to ') and saved.exists())
    subprocess.run(['dotnet',str(probe),'--verify-arrival',str(saved),str(after['ArrivalYear'])],check=True)
    checks.append(dict(name='launch-and-reopen',ready=ready,flight=after,sha256=identity.sha(saved)))


def check_drop(driver, window, wait, read, capture, checks, variant):
    state = read()
    box = state['worldMap']
    x, y = box['x']+box['width']/2, box['y']+box['height']/2
    step = 64*state['camera']['Zoom']
    unit = next(u['Unit'] for u in state['play']['Units'] if u['Paradrop'])
    assert unit['Position'] == {'X': 22, 'Y': 20}

    def arm(menu=False):
        if menu:
            driver.play_command(window, wait, 'paradrop')
        else:
            driver.key('p')
        return wait(lambda s: (s.get('targeting') or {}).get('dropRange') == 2)

    def hover(offset, hint):
        driver.move(window, x+step*offset, y)
        landing = {'X': 22+2*offset, 'Y': 20}
        shown = wait(lambda s: (s.get('targeting') or {}).get('destination') == landing)
        assert shown['targeting']['hint'] == hint and not shown['targeting']['preview']
        checks.append(dict(name=hint or 'valid', target=landing))

    def click(button=1):
        driver.button(button, 1)
        driver.button(button, 0)

    def cancel(key):
        driver.key(key)
        result = wait(lambda s: s.get('play') and not s.get('targeting'))
        assert result['play']['Units'] == state['play']['Units']
        checks.append(dict(name='cancel-'+key))

    def refused(fragment, name):
        response = wait(lambda s: fragment in (s.get('strip') or '').lower() and not s.get('targeting'))
        assert response['play']['Units'] == unit_list and response['mode'] == 'MoveUnits'
        checks.append(dict(name=name, message=response['strip']))
        capture(name + '-notice')

    unit_list = state['play']['Units']
    if variant not in ('base','trooper'):
        driver.key('p')
        refused('already moved' if variant == 'moved' else 'airbase', variant)
        return

    driver.key('v')
    wait(lambda s: s.get('mode') == 'View')
    for column in (20, 18, 20, 22):
        driver.key('Left' if column < read()['cursor']['X'] else 'Right')
        seen = wait(lambda s: s.get('cursor') == {'X': column, 'Y': 20})
        assert seen['play']['Units'] == unit_list
        if column == 18:
            label = seen['inspectedSubject']
            assert label.startswith(next(u['Name'] for u in state['play']['Units'] if u['Paradrop']) + '\nCivilization ')
            assert seen['inspectedArtwork'] and len(label.splitlines()) == 2
            capture('visible-unit')
            checks.append(dict(name='visible-unit-inspection', subject=label))
        elif column == 20:
            assert not seen.get('inspectedSubject') and not seen['inspectedArtwork']
    driver.key('v')
    wait(lambda s: s.get('mode') == 'MoveUnits')
    arm()
    hover(1, None)
    cancel('Escape')
    driver.chord('Alt_L','o')
    time.sleep(.3)
    driver.key('j')
    wait(lambda s: (s.get('targeting') or {}).get('dropRange') == 2)
    capture('mnemonic-drop')
    cancel('Escape')
    arm(True)
    cancel('p')
    before = arm()
    driver.play_command(window, wait, 'paradrop')
    wait(lambda s: s.get('play') and not s.get('targeting'))
    time.sleep(.25)
    after = read()
    assert not after['targeting'] and after['command'] == before['command'] and after['play']['Units'] == unit_list
    checks.append(dict(name='cancel-repeat-menu'))
    for offset, hint, message in [(3, 'Out of range', 'beyond'), (-1, 'Ocean', 'ocean'), (-2, 'Occupied', 'foreign unit')]:
        arm()
        hover(offset, hint)
        capture(hint.lower().replace(' ', '-'))
        click()
        refused(message, 'reject-' + message.replace(' ', '-'))
    armed = arm()
    hover(1, None)
    click(3)
    centered = wait(lambda s: s.get('targeting') and s['camera'] != state['camera'])
    assert centered['command'] == armed['command'] and centered['mode'] == 'MoveUnits'
    checks.append(dict(name='right-click-center'))
    driver.move(window, x, y)
    wait(lambda s: (s.get('targeting') or {}).get('destination') == {'X': 24, 'Y': 20})
    capture('landing')
    click()
    landed = wait(lambda s: not s.get('targeting') and any(
        u['Unit']['Token'] == unit['Token'] and u['Unit']['Position'] == {'X': 24, 'Y': 20}
        for u in (s.get('play') or {}).get('Units', [])))
    assert [e['Name'] for e in landed['command']['Committed']].count('movement.paradrop.completed') == 1
    assert landed['cursor'] == {'X': 24, 'Y': 20} and 'Paradrop completed' in landed['strip']
    checks.append(dict(name='landing-completed', destination=landed['cursor'], message=landed['strip']))
    capture('landed')


def check_turn(root, probe, driver, window, wait, read, capture, checks, variant, route, following):
    def issue(code):
        if route == 'menu':
            driver.play_command(window,wait,'single-player.menu/classic.ORDERS/'+code)
        elif route == 'mnemonic':
            driver.chord('Alt_L','o')
            time.sleep(.3)
            driver.key({'470':'w','480':'v','490':'n'}[code])
        elif code == '490':
            driver.chord('Control_L','n')
        else:
            driver.key('w' if code == '470' else 'space')

    start = read()
    play = start['play']
    assert start['turnOptions']['Wait'] == (variant in ('wait', 'pair'))
    if following:
        local = variant == 'pair'
        if following in ('disabled','reduced'):
            field = 'options.motion' if following == 'reduced' else 'options.follow-' + ('local' if local else 'foreign')
            for change in (True, False):
                driver.chord('Control_L','p')
                fields = wait(lambda s: field in (s.get('optionFields') or {}))['optionFields']
                expected = following == 'reduced'
                if change:
                    assert fields[field]['value'] != expected
                    driver.click(window, fields[field]['box'])
                    fields = wait(lambda s: s['optionFields'][field]['value'] == expected)['optionFields']
                assert fields[field]['value'] == expected
                driver.click(window, fields['options.apply' if change else 'options.cancel']['box'])
                start = wait(lambda s: not s.get('optionsOpen') and (s.get('play') or {}).get('CanAct'))
            assert start['followLocal'] == (not local or following != 'disabled')
            assert start['followForeign'] == (local or following != 'disabled')
        box = start['worldMap']
        if following != 'steady':
            # Voluntarily pan far enough to lose both the actor and destination.
            y = box['y'] + box['height'] * .52
            x = box['x'] + box['width'] * .08
            driver.move(window, x, y)
            driver.button(1, 1)
            for i in range(1, 6):
                driver.move(window, x + box['width'] * .17 * i, y)
            driver.button(1, 0)
            before = start
            start = wait(lambda s:s.get('camera') != before['camera'])
            assert start['play']['ActiveUnit'] == play['ActiveUnit'] and start['cursor'] == before['cursor']
            assert start['camera']['X'] + 22 * 32 * start['camera']['Zoom'] > box['width'], start['camera']
        camera = start['camera']
        def check_camera(state):
            moved = state['camera'] != camera
            expected = following not in ('disabled','steady') and variant != 'unseen'
            assert moved == expected, (variant, following, camera, state['camera'])
            if moved:
                c = state['camera']
                assert 0 < c['X'] + 24 * 32 * c['Zoom'] < box['width']
                assert 0 < c['Y'] + 20 * 16 * c['Zoom'] < box['height']
            checks.append(dict(name='camera', mode=following, before=camera, after=state['camera']))
    capture('start')
    if variant in ("opponent", "noslide", "unseen", "nohold"):
        driver.click(window, start["controls"]["end"])
        history = []
        def observe(s):
            if not s.get("play"):
                return False
            status = (s["enemyPause"], s["impacts"], s["strip"], s["play"]["Turn"], s["play"]["CanAct"])
            if not history or history[-1] != status:
                history.append(status)
            return s.get("prompt") or s["play"]["Turn"] > play["Turn"] and s["play"]["CanAct"]
        end = wait(observe)
        if following:
            check_camera(end)
        contact = (end.get("prompt") or "").startswith("Receive an emissary")
        assert contact == (variant != "unseen"), end.get("prompt")
        if contact:
            capture("emissary")
            driver.click(window, read()["choices"]["1"])
            end = wait(lambda s: observe(s) and not (s.get("prompt") or "").startswith("Receive an emissary"))
        assert not end.get("prompt") and end["play"]["CanAct"]
        assert end["play"]["Turn"] == play["Turn"] + 1 and end["play"]["ActiveUnit"] == play["ActiveUnit"]
        assert any("Move" in row[1] for row in history) == (variant in ("opponent", "nohold") and following != "reduced"), history
        assert any(row[0] for row in history) == (variant in ("opponent", "noslide")), history
        assert all(not row[4] and not row[1] for row in history if row[0]), history
        capture("after")
        saved = root / "Single-Loaded.oc2save"
        saved.unlink(missing_ok=True)
        driver.play_command(window, wait, "save")
        wait(lambda s: s.get("message", "").startswith("Saved to ") and saved.exists())
        subprocess.run(["dotnet", str(probe), "--verify-opponent", str(root / "turn.oc2save"), str(saved)], check=True)
        checks.append(dict(name=variant, contact=contact, states=history, save=identity.sha(saved)))
        return
    if variant == 'city':
        box = start['worldMap']
        x, y = box['x']+box['width']/2, box['y']+box['height']/2
        driver.move(window, x + 2*64*start['camera']['Zoom'], y)
        driver.button(1, 1)
        driver.button(1, 0)
        opened = wait(lambda s: s.get('cityOpen') and (s.get('cityControls', {}).get('close') or {}).get('enabled'))
        capture('city-before-skip')
        driver.click(window, read()['cityControls']['close'])
        wait(lambda s: not s.get('cityOpen') and s.get('mode') == 'MoveUnits')
    elif variant == 'pair':
        issue('470')
        second = wait(lambda s: (s.get('play') or {}).get('ActiveUnit') and s['play']['ActiveUnit'] != play['ActiveUnit'])
        assert all(u['Unit']['MovesUsed'] == 0 for u in second['play']['Units'])
        assert second['cursor'] == {'X':24, 'Y':20}
        if following:
            check_camera(read())
            if following == "disabled":
                driver.play_command(window, wait, "locate")
                wait(lambda s: s["camera"] != camera)
        capture('wait-switch')
        issue('480')
        first = wait(lambda s: (s.get('play') or {}).get('ActiveUnit') == play['ActiveUnit'] and s['cursor'] == {'X':22, 'Y':20})
        assert sorted(u['MovesLeft'] for u in first['play']['Units']) == [0, 3]
        capture('skip-return')
        # Click the lone unit we just skipped. Inspect without submitting a
        # fresh activation or taking the camera away from the movable unit.
        before = read()
        box, camera = before['worldMap'], before['camera']
        driver.move(window, box['x'] + camera['X'] + 24 * 32 * camera['Zoom'],
                    box['y'] + camera['Y'] + 20 * 16 * camera['Zoom'])
        driver.button(1, 1)
        driver.button(1, 0)
        spent = wait(lambda s: 'Movement spent' in s.get('strip', '') and s['cursor'] == {'X':24, 'Y':20})
        assert spent['camera'] == camera and spent['command']['Correlation'] == before['command']['Correlation']
        assert spent['play']['ActiveUnit'] == play['ActiveUnit'] and spent['mode'] == 'MoveUnits'
        capture('spent-inspection')
    issue('480')
    if variant == 'auto':
        advanced = wait(lambda s: (s.get('play') or {}).get('Turn',0) > play['Turn'] and s['play']['CanAct'])
        assert advanced['play']['Turn'] == play['Turn'] + 1 and advanced['play']['ActiveUnit'] == play['ActiveUnit']
        assert advanced['play']['Units'][0]['MovesLeft'] == play['Units'][0]['MovesLeft']
        checks.append(dict(name='automatic', turn=advanced['play']['Turn'], unit=advanced['play']['ActiveUnit']))
        capture('advanced')
        # Start the following phase in View. No active-unit wait has occurred in it.
        driver.play_command(window, wait, 'unit.view')
        inspecting = wait(lambda s: s.get('mode') == 'View')
        driver.click(window, inspecting['controls']['end'])
        idle = wait(lambda s: (s.get('turnOptions') or {}).get('EndOfTurn') and s['play']['Turn'] > advanced['play']['Turn'])
        time.sleep(.65)
        assert read()['play']['Turn'] == advanced['play']['Turn'] + 1
        assert idle['play']['ActiveUnit'] is None and not idle['turnOptions']['Wait']
        checks.append(dict(name='idle-without-active-input',turn=idle['play']['Turn'],options=idle['turnOptions']))
        capture('no-prior-wait')
        return
    idle = wait(lambda s: (s.get('turnOptions') or {}).get('EndOfTurn') and 'End of turn' in s.get('strip',''))
    time.sleep(.45)
    assert read()['play']['Turn'] == play['Turn'] and idle['play']['ActiveUnit'] is None
    assert not idle['commandState']['goto']['enabled'] and not idle['commandState']['unit.wait']['enabled']
    checks.append(dict(name='manual-'+variant, options=idle['turnOptions'], strip=idle['strip']))
    capture('waiting')
    driver.play_command(window, wait, 'unit.view')
    wait(lambda s: s.get('mode')=='View' and (s.get('turnOptions') or {}).get('EndOfTurn'))
    driver.key('Return')
    accepted = wait(lambda s: s.get('mode')=='View' and s.get('turnOptions') and not s['turnOptions']['EndOfTurn'])
    assert accepted['play']['Turn'] == play['Turn'] and not accepted['cityOpen']
    checks.append(dict(name='accept-wait-without-ending-phase'))
    if variant == 'pair':
        issue('490')
    else:
        driver.click(window, accepted['controls']['end'])
    manual = wait(lambda s: (s.get('play') or {}).get('Turn',0)>play['Turn'] and (s['play']['CanAct'] or s.get('prompt')))
    assert manual['play']['Turn'] == play['Turn'] + 1
    checks.append(dict(name='manual-advance',turn=manual['play']['Turn'],prompt=manual.get('prompt')))
    capture('manual-advance')
    if variant == "wait":
        ready = wait(lambda s: s["mode"] == "View" and s["mapFocused"])
        driver.key("Left")
        moved = wait(lambda s: s["cursor"] != ready["cursor"])
        assert moved["cursor"] == {"X": ready["cursor"]["X"] - 2, "Y": ready["cursor"]["Y"]}
        assert moved["play"]["Units"] == ready["play"]["Units"]
        checks.append(dict(name="end-button-focus", before=ready["cursor"], after=moved["cursor"]))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('assets', 'fonts', 'probe', 'output'):
        parser.add_argument('--' + name, required=True, type=Path)
    parser.add_argument('--width', required=True, type=int, choices=(800, 1200))
    variants = parser.add_mutually_exclusive_group()
    pretexts=('pretext','pardon','disavow','forgive')
    field_missions=('bribeback','bribeno','bribeimmune','bribepoor','bribeone','bribetwo','hitunit')
    incidents=('clemency','scandal','terror','rupture')
    espionage=incidents+('emptyvault', 'randomtech', 'failedtheft', 'canceltheft', 'repeattheft', 'stealgoal', 'targetworks', 'targetbuilding', 'randomdamage', 'protect', 'hardback', 'backtarget', 'majorback', 'exposed', 'unknownagent', 'intercepted')
    deliveries=('freight','donate','shipfood','continue','domestic','export','hometown')
    governments=('revolt','newrule','republic','monarch','statusquo','graphics')
    variants.add_argument('--foreign',choices=deliveries+governments+pretexts+field_missions+espionage+('established','spyback','embassyvisit','investigate','quote','broke','incite','immune','doublepay','theft','sabotage','poison','warning','withdraw','violate','democracy','demand','assist','declinehelp','compulsory','news','receive','rebuff','consult','nuclear','peace','cease','senate','pact','cancelpact','price','declineprice','tribute','resist','cede','withhold','unit','rejected','vacant','share','exchange','decline','sale','nosale','grant','known','allies','intervene','refuse','patience','audience','embassy','denied','veto','empty'))
    variants.add_argument('--defense',choices=('log','empty','battle','spoils','recapture','partisans','palaceai','evacuate','stay','friend','partner','schism'))
    variants.add_argument('--research',choices=('normal','future'))
    variants.add_argument('--cargo', choices=('visit','empty','disabled','trade','withdraw','near','rival','monument','expired','lostwonder','diplomat','heat','climate','smog','disaster','shortage','famine','limit','upkeep','mining','fullarmy','military','caravan','teach','persistent','king','riot','calm','revolt','festival','ended','abandon','build','automatic','repeat','obsolete','lasttown'))
    variants.add_argument('--ship', choices=('fleet','solo','empty','disabled','first','engine','fuel','habitat','life','solar','maxed','automatic','pending','arrival','rival','defeat','conquest','recall','destroy','locked','low','score','retire','quit','scheduled','warning','limit','victory','loss','chronicle'))
    variants.add_argument('--throne', choices=('pieces','decorations'))
    parser.add_argument('--follow', choices=('offscreen','disabled','reduced','steady'))
    parser.add_argument('--switch-wait',action='store_true')
    variants.add_argument('--turn', choices=('wait','auto','city','pair','opponent','noslide','unseen','nohold'))
    variants.add_argument('--save-as', action='store_true')
    variants.add_argument('--work',choices=JOBS)
    parser.add_argument('--route',choices=['menu','key','mnemonic','shift','pointer'],default='key')
    variants.add_argument('--lift',choices=['lift','intercept','alone','used','busy','nofield','aircraft','ship'])
    variants.add_argument('--landing',choices=['coast','port','unload','stranded'])
    variants.add_argument('--industry',choices=['select','switch','race','advice','poor','disorder','sell','purchase'])
    variants.add_argument('--garrison',choices=['station','recall','removeguard','recallvisit','activeclose'])
    variants.add_argument('--radius',choices=['workers', 'flatborder', 'wrapborder', 'tiny', 'crowded'])
    parser.add_argument('--scale',type=float,choices=(1,1.5),default=1)
    variants.add_argument('--village',choices=['tribe', 'mercenaries', 'metals', 'deserted', 'hostile', 'scrolls', 'nomads'])
    variants.add_argument('--stop',choices=['fighter','amphibious','zone','ford','partial','pacifist','fuel','wreck','tired','keepgoing','halt'])
    variants.add_argument('--encounter',choices=['steady','expel','unnamed','challenge','standdown','outside','overrule','reprisal','truce','stackwin','lostattack','chieftain','swift','customsound','badwave','obscured','reduced','declinespecial','shield','special'])
    variants.add_argument('--market',choices=['market','unseen','notrade','investigated','ownvisit'])
    variants.add_argument('--site',choices=['settle','last','join','crowded','adjacent','sea','capacity'])
    variants.add_argument('--direction', choices=['NE', 'E', 'SE', 'S', 'SW', 'W', 'NW', 'N'])
    variants.add_argument('--order', choices=['more','empire','translated','aliases','links','gap','rehome','tradehome','credit','return','remove'])
    variants.add_argument('--reload', action='store_true')
    variants.add_argument('--drop', choices=('base', 'field', 'moved', 'trooper'))
    parser.add_argument('--adapter', required=True, nargs=argparse.REMAINDER)
    args = parser.parse_args()
    if args.follow and args.turn not in ('opponent','unseen','noslide','nohold','pair'):
        parser.error('--follow requires a movement or turn-pair fixture')
    root = args.output.resolve()
    # Reserve the whole run before producing a fixture or touching evidence.
    try:
        root.mkdir(parents=True)
    except FileExistsError:
        parser.error('Choose a new --output directory for each desktop run')
    kind = 'order' if args.direction or args.order or args.work or args.industry or args.garrison or args.radius or args.village or args.stop or args.encounter or args.market or args.landing or args.site or args.lift else 'foreign' if args.foreign else 'defense' if args.defense else 'research' if args.research else 'cargo' if args.cargo else 'ship' if args.ship else 'throne' if args.throne else 'turn' if args.turn else 'drop' if args.drop else 'stack'
    source = root / (kind + '.oc2save')
    snapshot = root / 'state.json'
    variant = args.industry if args.industry in ("race","advice","sell","poor","disorder","purchase") else "industry" if args.industry else "garrison" if args.garrison else args.radius or args.village or args.stop or args.encounter or args.market or args.landing or args.lift or args.site or args.order or args.foreign or args.defense or args.turn or args.drop or args.throne or args.ship or args.cargo or ('future' if args.research=='future' else None)
    if variant == "aliases":
        variant = "rehome"
    if args.direction:
        variant = "compass"
    if variant == "more":
        variant = "empire"
    if variant == "steady":
        # Same position as the reduced-motion pass. Leave motion enabled.
        variant = "reduced"
    if args.radius and args.route not in ('key','pointer'):
        parser.error('--radius uses --route key or pointer')
    if not args.radius and args.route=='pointer':
        parser.error('--route pointer requires --radius')
    if args.work:
        if args.route == 'shift' and args.work != 'clean': parser.error('shift route is for clean only')
        variant = {'transform':'engineer','pillage':'pillage','fortify':'pillage','sleep':'pillage','blocked':'blocked'}.get(args.work,'worker')
    if args.foreign=='graphics': variant='statusquo'
    if args.switch_wait:
        if args.turn not in ('wait','auto'): parser.error('--switch-wait requires --turn auto or wait')
        variant = 'wait' if args.turn == 'auto' else 'auto'
    subprocess.run(['dotnet', str(args.probe), f'--desktop-{kind}-fixture', str(source),
                    *([variant] if variant else [])], check=True)
    cmd = [*args.adapter, '--assets', str(args.assets.resolve()), '--fonts', str(args.fonts.resolve()),
           '--game', 'loaded', '--load-save', str(source), '--observe', str(snapshot),
           '--storage-directory', str(root), '--renderer-settings', str(root / 'renderer.json')]
    driver = X11()
    checks = []
    with (root / 'desktop.log').open('w') as log:
        if args.scale!=1 and not args.radius:
            parser.error('--scale requires --radius')
        environment=dict(os.environ, AVALONIA_GLOBAL_SCALE_FACTOR=str(args.scale))
        process = subprocess.Popen(cmd, stdout=log, stderr=subprocess.STDOUT, env=environment)
        def read():
            try: return json.loads(snapshot.read_text())
            except (FileNotFoundError, json.JSONDecodeError): return {}

        def wait(test):
            deadline = time.monotonic() + 30
            while time.monotonic() < deadline:
                if process.poll() is not None: raise RuntimeError('Desktop exited')
                state = read()
                if test(state): return state
                time.sleep(.04)
            raise RuntimeError('Desktop timeout, inspect state.json')

        try:
            start = wait(lambda s: s.get('ready') and s.get('mapDrawn') and (args.foreign or args.defense or args.research or args.cargo or args.ship or args.throne or s.get('mode') == 'MoveUnits'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('Missing owned window')
            driver.wait_placement(window)
            height = 600 if args.width == 800 else 850
            driver.x.XResizeWindow.argtypes = [ctypes.c_void_p, ctypes.c_ulong, ctypes.c_uint, ctypes.c_uint]
            pixels=round(args.width*args.scale),round(height*args.scale)
            driver.x.XResizeWindow(driver.display, window, *pixels)
            driver.x.XFlush(driver.display)
            time.sleep(.6)

            def capture(name):
                time.sleep(.35)
                path = root / (name + '.png')
                subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
                size = subprocess.check_output(['identify', '-format', '%wx%h', str(path)]).decode()
                assert size == f'{pixels[0]}x{pixels[1]}'
                checks.append(dict(name=name, sha256=identity.sha(path), size=size))

            if kind == 'stack' or args.drop == 'trooper':
                state = wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('terrainWork'))
                active = state['play']['ActiveUnit']
                before = state.get('command')
                route = 'single-player.menu/classic.ORDERS/'
                opened = driver.play_command(window, wait, route+'490', open_only=True)
                orders = {k[len(route):]: v[-1]['enabled'] for k, v in opened['menu'].items() if k.startswith(route)}
                if kind == 'stack':
                    assert {'401', '41b'} <= orders.keys() and not {'450', '421', '430'} & orders.keys(), orders
                else:
                    assert orders['441'] and '450' in orders and not {'401', '41b', '417', '418'} & orders.keys(), orders
                    assert not orders['410'] and not orders['430'], orders
                time.sleep(.4)
                popup = driver.window_for(process.pid, excluding=window, visible=True)
                assert popup
                path = root / 'orders-menu.png'
                subprocess.run(['import', '-window', str(popup), str(path)], check=True, timeout=10)
                driver.click(window, opened['menu'][route+'490'][0]['bounds'])
                closed = wait(lambda s: not s['menu'][route+'490'][0]['open'])
                assert closed['play']['ActiveUnit'] == active and closed.get('command') == before
                checks.append(dict(name='orders-menu', orders=orders, sha256=identity.sha(path)))

            def discovery(name,subject):
                card=next(d for d in read()['discoveries'] if subject in d['Subject'])
                original=read()['command']['Interaction']['Id']
                driver.click(window,card['help'])
                opened=wait(lambda s:any(c['reference'] for c in s.get('discoveries') or []))
                capture(name)
                detail=next(d for d in opened['discoveries'] if d['reference'])
                assert detail['Name'] in detail['reference']
                checks.append(dict(name=name+'-reference',content=detail['reference'],subject=detail['Subject']))
                driver.click(window,detail['help'])
                wait(lambda s:s.get('discoveries') and not any(d['reference'] for d in s['discoveries']))
                assert read()['command']['Interaction']['Id']==original
            if args.industry:
                check_industry(driver,window,wait,read,capture,checks,args.industry)
            elif args.garrison:
                check_garrison(driver,window,wait,read,capture,checks,args.garrison,root,args.probe)
            elif args.radius:
                check_radius(driver,window,wait,read,capture,checks,args)
            elif args.village:
                check_village(driver,window,wait,read,capture,checks,args.village)
            elif args.stop:
                check_stop(driver,window,wait,read,capture,checks,args.stop)
            elif args.encounter:
                check_encounter(driver, window, wait, read, capture, checks, args.encounter, root, args.probe)
            elif args.market:
                check_market(driver, window, wait, read, capture, checks, args.market)
            elif args.landing:
                check_landing(driver, window, wait, read, capture, checks, args.landing, args.route)
            elif args.lift:
                check_lift(driver, window, wait, read, capture, checks, args.lift, root, args.probe)
            elif args.site:
                check_site(driver, window, wait, read, capture, checks, args.site)
            elif args.work:
                check_work(driver, window, wait, read, capture, checks, args.work, args.route, root, args.probe)
            elif args.direction:
                check_direction(driver, window, wait, capture, checks, args.direction)
            elif args.order == "more":
                check_more(driver, window, wait, read, capture, checks, root, process.pid)
            elif args.order == "empire":
                check_empire(driver, window, wait, read, capture, checks)
            elif args.order == "aliases":
                check_aliases(driver, window, wait, read, capture, checks)
            elif args.order:
                check_order(driver, window, wait, read, capture, checks, args.order, process.pid, root)
            elif args.foreign in deliveries:
                before=wait(lambda s:s['commandState']['move.1']['enabled'] and s['play']['ActiveUnit']==s['selectedUnit'])
                def destination(s):
                    return next(c for c in s['cities']['Records'] if c['Name']=='Hilltop')
                capture('before')
                driver.key('Right')
                if args.foreign!='export':
                    arrived=wait(lambda s:s.get('caravan'))
                    route=arrived['caravan']
                    assert route['Origin']==('Hilltop' if args.foreign=='hometown' else 'Homeland')
                    assert route['Destination']=='Hilltop' and route['Unit']==49
                    assert route['Demanded']==(None if args.foreign=='shipfood' else True)
                    assert set(arrived['choices'])==({'0','2'} if args.foreign=='hometown' else {'0','1','2'})
                    capture('arrival')
                    assert read()['focusedReply']==0
                    if args.foreign=='freight': driver.key('Escape')
                    elif args.foreign=='continue': driver.key('Return')
                    else:
                        action='2' if args.foreign in ('donate','hometown') else '1'
                        driver.click(window,read()['choices'][action])
                after=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'] and s.get('command')!=before.get('command'))
                capture('after')
                remaining=[row['Unit'] for row in after['play']['Units']]
                amount=after['play']['Gold']-before['play']['Gold']
                checks.append(dict(name='entry',units=remaining,payment=amount,message=after['strip']))
                if args.foreign in ('freight','continue'):
                    assert next(u for u in remaining if u['Type']['Value']==49)['Position']==dict(X=16,Y=16)
                    if args.foreign=='continue':
                        saved=root/'Single-Loaded.oc2save'
                        saved.unlink(missing_ok=True)
                        driver.play_command(window,wait,'save')
                        wait(lambda s:s.get('message','').startswith('Saved to ') and saved.exists())
                        subprocess.run(['dotnet',str(args.probe),'--verify-caravan-stack',str(source),str(saved)],check=True)
                        checks.append(dict(name='escorts-in-order',saved=identity.sha(saved)))
                else:
                    assert not remaining
                if args.foreign in ('hometown','donate'):
                    assert destination(after)['ShieldBox']-destination(before)['ShieldBox']==20
                if args.foreign=='shipfood':
                    assert destination(after)['FoodBox']-destination(before)['FoodBox']==20
                if args.foreign in ('domestic','export','shipfood'):
                    assert after['play']['Research']['Progress']-before['play']['Research']['Progress']==amount
                    assert amount==(16 if args.foreign=='domestic' else 0 if args.foreign=='shipfood' else 40),amount
                    driver.chord('Shift_L','c')
                    picker=wait(lambda s:s.get('findResults'))
                    driver.click(window,picker['controls']['find.search'])
                    for letter in 'homeland': driver.key(letter)
                    wait(lambda s:len(s.get('findResults') or [])==1 and s['findResults'][0].startswith('Homeland'))
                    driver.chord('Control_L','Return')
                    home=wait(lambda s:(s.get('city') or {}).get('City',{}).get('Name')=='Homeland')['city']['City']
                    capture('routes')
                    checks.append(dict(name='routes',routes=home['Routes']))
                    assert any(c['PartnerName']=='Hilltop' and c['Commodity']==(-1 if args.foreign=='shipfood' else 1) for c in home['Routes']),home['Routes']
            elif args.foreign in governments:
                def reply(value):
                    time.sleep(.32)
                    driver.click(window,read()['choices'][str(value)])
                def opened():
                    return wait(lambda s:s.get('governmentDecision'))
                def done():
                    return wait(lambda s:not s.get('prompt') and (s.get('play') or {}).get('CanAct'))
                before=done()['play']['Government']
                capture('before')
                if args.foreign=='graphics':
                    def toggle():
                        return wait(lambda s:(s.get('optionFields') or {}).get('options.field.3'))['optionFields']
                    driver.chord('Control_L','p')
                    fields=toggle()
                    capture('graphics')
                    assert fields['options.field.3']['value']
                    driver.click(window,fields['options.field.3']['box'])
                    wait(lambda s:not s['optionFields']['options.field.3']['value'])
                    driver.click(window,toggle()['options.apply']['box'])
                    wait(lambda s:not s.get('optionsOpen'))
                    driver.play_command(window,wait,'options.graphics')
                    assert not toggle()['options.field.3']['value']
                    capture('off')
                    driver.click(window,toggle()['options.cancel']['box'])
                    wait(lambda s:not s.get('optionsOpen'))
                if args.foreign in ('monarch','statusquo','graphics'):
                    driver.key('Right')
                    for label,value in [('Unit 47',2),('Risk a treaty',1),('Choose technology to steal',1),('Choose captured technology',54)]:
                        wait(lambda s:label in (s.get('prompt') or ''))
                        reply(value)
                    invitation=opened()['governmentDecision']
                    assert invitation['Keep']==0 and invitation['Proposed']=='governments 2'
                    capture('invitation')
                    if args.foreign=='graphics':
                        assert not read()['discoveries']
                    else:
                        discovery('captured-help','Acquired from Cedar Union')
                    wait(lambda s:s.get('focusedReply')==0)
                    if args.foreign=='monarch':
                        reply(1)
                    else:
                        driver.key('Return')
                else:
                    driver.chord('Shift_L','r')
                    first=opened()
                    if args.foreign=='revolt':
                        assert first['governmentDecision']['Keep']==1
                        capture('confirm')
                        driver.key('Return')
                        assert done()['play']['Government']==before
                        driver.chord('Shift_L','r')
                        opened()
                        reply(0)
                    else:
                        selected = 5 if args.foreign == 'republic' else 2
                        assert set(first['choices']) == {'1', str(selected)}
                        capture('select')
                        driver.key('Tab')
                        driver.key('space')
                        capture('help')
                        driver.key('space')
                        capture('return')
                        reply(selected)
                        rates=wait(lambda s:s.get('rateDraft'))['rateDraft']
                        assert rates['Draft']['Cap'] == (8 if selected == 5 else 7)
                        capture('rates')
                        reply(1)
                result=done()['play']
                if args.foreign in ('statusquo','graphics'):
                    assert result['Government']==before
                elif args.foreign=='republic':
                    assert result['Government']['Id'] == 5
                    guide = wait(lambda s: ((s.get('tutorialGuide') or {}).get('dismiss') or {}).get('height', 0) > 0)
                    assert guide['tutorialGuide']['subject']['Slot'] == 71
                    capture('republic')
                    driver.click(window, read()['tutorialGuide']['dismiss'])
                    wait(lambda s: not s.get('tutorialGuide'))
                    assert done()['play'] == result
                    checks.append(dict(name='government-guide', government=result['Government']))
                elif args.foreign=='newrule':
                    assert result['CanRevolt'] and result['Government']!=before
                else:
                    assert not result['CanRevolt'] and result['Government']!=before
                driver.click(window,read()['controls']['tools'])
                log=wait(lambda s:s.get('log'))['log']
                capture('outcome')
                if args.foreign=='newrule': assert 'governments 2' in log
                if args.foreign in ('monarch','statusquo'): assert 'Advance 54' in log
                if args.foreign=='graphics': assert 'Advance 54' not in log
                checks.append(dict(name='government',original=before,final=result['Government'],log=log))
                driver.key('Escape')
                if args.foreign=='revolt':
                    wait(lambda s:not s.get('log'))
                    driver.click(window,read()['controls']['end'])
                    def advance():
                        last=None
                        for _ in range(10):
                            stage=wait(lambda s:s.get('choices') and ((s.get('command') or {}).get('Interaction') or {}).get('Id') not in (last,None)
                                or not s.get('prompt') and (s.get('play') or {}).get('CanAct') and s['play']['Turn']>99)
                            if not stage.get('prompt') or stage.get('governmentDecision'): return stage
                            last=stage['command']['Interaction']['Id']
                            if stage['prompt'].startswith(('High Council','Receive an emissary')): reply(1)
                            elif stage['prompt'].startswith('Historian report'): reply(0)
                            else: raise AssertionError(stage['prompt'])
                    mandatory=advance()
                    assert mandatory.get('governmentDecision') and set(mandatory['choices'])=={'1'}
                    capture('transition')
                    reply(1)
                    wait(lambda s:s.get('rateDraft'))
                    capture('review')
                    reply(1)
                    wait(lambda s:not s.get('rateDraft'))
                    restored=advance()['play']
                    assert restored['Government']==before and restored['Turn']==100
                    capture('restored')

            elif args.foreign in pretexts:
                def choose(key):
                    time.sleep(.32)
                    driver.click(window,read()['choices'][str(key)])
                allied=args.foreign in ('disavow','forgive')
                act=args.foreign in ('pretext','disavow')
                capture('before')
                driver.click(window,read()['controls']['end'])
                previous=None
                seen=False
                for i in range(10):
                    stage=wait(lambda s:s.get('choices') and ((s.get('command') or {}).get('Interaction') or {}).get('Id') not in (None,previous)
                        or seen and not s.get('prompt') and (s.get('play') or {}).get('CanAct'))
                    if not stage.get('prompt'):
                        break
                    previous=stage['command']['Interaction']['Id']
                    prompt=stage['prompt']
                    if prompt.startswith('Espionage incident'):
                        assert not seen and set(stage['choices'])=={'0','1'}
                        assert 'Cedar Union' in prompt and 'River League' in prompt
                        assert ('Cancel the alliance' if allied else 'Declare war') in prompt
                        capture('incident')
                        checks.append(dict(name='pretext',text=prompt,accepted=act))
                        seen=True
                        choose(int(act))
                    elif prompt.startswith(('High Council','Receive an emissary')):
                        choose(1)
                    elif prompt.startswith('Historian report'):
                        choose(0)
                    else:
                        raise AssertionError(prompt)
                assert seen and not stage.get('prompt')
                capture('continued')
                driver.key('F3')
                report=wait(lambda s:(s.get('prompt') or '').startswith('Foreign Minister'))
                row=next(line for line in report['prompt'].splitlines() if 'Cedar Union' in line)
                capture('relations')
                expected={'pretext':' War.','pardon':' Peace.','disavow':' None.','forgive':' Alliance.'}
                assert expected[args.foreign] in row,row
                choose(-1)
                wait(lambda s:not s.get('prompt'))
                driver.click(window,read()['controls']['tools'])
                log=wait(lambda s:s.get('log'))['log']
                capture('disclosure')
                assert ('Cedar Union acquired Advance 12 from River League.' in log)==allied
                assert 'Your Unit 47' not in log
                checks.append(dict(name='observer',report=row,log=log))
                driver.key('Escape')
            elif args.foreign in field_missions:
                def choose(key):
                    time.sleep(.3)
                    driver.click(window,read()['choices'][str(key)])
                wait(lambda s:s['commandState']['move.3']['enabled'] and s['play']['ActiveUnit']==s['selectedUnit'])
                capture('start')
                driver.key('Down')
                offered=wait(lambda s:(s.get('mission') or {}).get('Heading')=='Unit mission')
                capture('orders')
                kind=0 if args.foreign=='bribetwo' else 2
                assert offered['mission']['Location']==f'Cedar Unit {kind}'
                assert set(offered['choices'])=={'0','1'}
                paid=0
                if args.foreign=='bribeback':
                    driver.key('Escape')
                elif args.foreign=='hitunit':
                    choose(1)
                else:
                    choose(0)
                    if args.foreign!='bribeimmune':
                        quote=wait(lambda s:(s.get('mission') or {}).get('Heading')=='Bribe unit')
                        capture('quote')
                        assert quote['mission']['Location']==offered['mission']['Location']
                        price=quote['mission']['Price']
                        assert price>0 and str(start['play']['Gold']) in quote['mission']['Context']
                        if args.foreign=='bribepoor':
                            assert price>start['play']['Gold'] and list(quote['choices'])==['0']
                        if args.foreign in ('bribeone','bribetwo'):
                            paid=price
                        choose(1 if paid else 0)
                closed=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                capture('after')
                assert closed['command']['Correlation']==offered['command']['Correlation']
                assert closed['play']['Gold']==start['play']['Gold']-paid
                units=[r['Unit'] for r in closed['play']['Units']]
                if paid:
                    assert len(units)==2
                    recruit=next(u for u in units if u['Type']['Value']==kind)
                    assert recruit['Position']=={'X':14,'Y':18} and recruit['MovesUsed']==0
                    assert f'Unit {kind} has joined your forces for {paid} gold' in closed['strip']
                elif args.foreign!='hitunit':
                    assert len(units)==1
                driver.click(window,read()['controls']['tools'])
                log=wait(lambda s:s.get('log'))['log']
                capture('report')
                if args.foreign=='bribeimmune': assert 'Cedar Unit 2 cannot be bribed' in log
                if args.foreign=='hitunit': assert 'sabotaging the Cedar Unit 2' in log and not units
                checks.append(dict(name='transfer',units=units,paid=paid,log=log))
                driver.key('Escape')
            elif args.foreign in espionage+('established', 'spyback', 'embassyvisit', 'investigate', 'quote', 'broke', 'incite', 'immune', 'doublepay', 'theft', 'sabotage', 'poison'):
                def reply(value):
                    time.sleep(.3)
                    driver.click(window,read()['choices'][str(value)])
                def ask(key):
                    return wait(lambda s:(s.get('prompt') or '').startswith(key))
                wait(lambda s:s['commandState']['move.1']['enabled'] and s['play']['ActiveUnit']==s['selectedUnit'])
                capture('agent')
                driver.key('Right')
                offered=wait(lambda s:(s.get('mission') or {}).get('Agent')==47)
                capture('missions')
                assert offered['mission']['Location']=='Hilltop'
                choices={'1','2','3','4','6'}
                major=args.foreign in ('majorback','exposed','unknownagent','intercepted')
                if major: choices.add('5')
                if args.foreign!='established': choices.add('0')
                assert set(offered['choices'])==choices,offered['choices']
                before=start['play']['Gold']
                if args.foreign=='spyback':
                    driver.key('Escape')
                elif args.foreign=='embassyvisit':
                    reply(0)
                    embassy=ask('Intelligence:')
                    capture('embassy')
                    assert 'Cedar Union' in embassy['prompt']
                    reply(0)
                elif args.foreign in ('investigate','established'):
                    reply(1)
                    visit=ask('City: Hilltop')
                    capture('report')
                    assert set(visit['choices'])=={'0'} and not visit['cityOpen']
                    assert visit['command']['Interaction']['Spec']['CityReport']['Owner']['Value']==1
                    driver.key('b')
                    unchanged=read()
                    assert unchanged['command']['Interaction']['Id']==visit['command']['Interaction']['Id']
                    reply(0)
                elif args.foreign in ('quote','incite','broke','doublepay','immune'):
                    reply(6)
                    if args.foreign!='immune':
                        quote=ask('Insufficient' if args.foreign=='broke' else 'Incite a revolt')
                        capture('quote')
                        assert str(before) in quote['mission']['Context']
                        assert '71' in quote['prompt']
                        if args.foreign=='broke': assert set(quote['choices'])=={'0'}
                        price={'incite':1,'doublepay':2}.get(args.foreign,0)
                        reply(price)
                        if price:
                            ask('Choose captured technology')
                            capture('acquire')
                            reply(12)
                            acquired=ask('City: Hilltop')
                            assert acquired['command']['Interaction']['Spec']['CityReport']['Owner']['Value']==4
                            capture('capture')
                            reply(0)
                elif major:
                    reply(5)
                    ask('Risk a major')
                    capture('incident')
                    reply(0 if args.foreign=='majorback' else 1)
                else:
                    damage=args.foreign in ('targetworks','targetbuilding','randomdamage','protect','hardback','backtarget','sabotage')
                    reply(3 if damage else 4 if args.foreign=='poison' else 2)
                    ask('Risk a treaty')
                    capture('breach')
                    reply(1)
                    if damage and args.foreign!='sabotage':
                        ask('Choose a sabotage')
                        capture('targeting')
                        reply(0 if args.foreign=='randomdamage' else 1)
                        if args.foreign!='randomdamage':
                            targets=ask('Sabotage target')
                            assert {'0','4'}<=set(targets['choices'])
                            capture('targets')
                            if args.foreign=='backtarget':
                                driver.key('Escape')
                            else:
                                reply({'targetworks':0,'protect':17,'hardback':8}.get(args.foreign,4))
                                if args.foreign=='hardback':
                                    ask('Attempt difficult')
                                    capture('difficult')
                                    reply(0)
                    elif args.foreign=='repeattheft':
                        ask('Attempt another theft')
                        capture('repeat')
                        reply(1)
                    elif not damage and args.foreign not in ('poison','emptyvault'):
                        ask('Choose technology to steal')
                        capture('risk')
                        if args.foreign=='canceltheft':
                            driver.key('Escape')
                        elif args.foreign=='randomtech':
                            reply(0)
                        else:
                            reply(1)
                            if args.foreign!='failedtheft':
                                ask('Choose captured technology')
                                capture('stolen')
                                if args.foreign=='stealgoal':
                                    reply(100)
                                    goals=wait(lambda s:'201' in s.get('choices',{}))
                                    capture('goals')
                                    reply(0)
                                    path=wait(lambda s:list(s.get('choices',{}))==['0'])
                                    capture('path')
                                    assert 'No available advances to steal' in path['prompt']
                                    reply(0)
                                    ask('Choose captured technology')
                                    reply(100)
                                    wait(lambda s:s.get('focusedReply')==0 and '201' in s['choices'])
                                    for _ in range(24):
                                        driver.key('Tab')
                                    wait(lambda s:s.get('focusedReply')==12)
                                    capture('goal12')
                                    driver.key('Return')
                                    path=wait(lambda s:list(s.get('choices',{}))==['0'])
                                    assert 'Advance 12' in path['prompt'] and 'No available' not in path['prompt']
                                    capture('available')
                                    checks.append(dict(name='path-message',message=path['prompt']))
                                    reply(0)
                                    ask('Choose captured technology')
                                reply(12)
                closed=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                capture('outcome')
                assert closed['play']['Gold']==before-{'incite':29,'doublepay':100}.get(args.foreign,0),closed['play']['Gold']
                assert closed['command']['Correlation']==offered['command']['Correlation']
                towns=[r['Name'] for r in closed['cities']['Records']]
                assert ('Hilltop' in towns)==(args.foreign in ('incite','doublepay'))
                if args.foreign=='immune': assert 'cannot be incited' in closed['strip']
                if args.foreign in ('majorback','canceltheft','hardback','protect','backtarget','spyback','quote','broke','immune','investigate','established','embassyvisit'):
                    agent=closed['play']['Units'][0]['Unit']
                    expected=dict(start['play']['Units'][0]['Unit'])
                    if args.foreign in ('investigate','established','embassyvisit'): expected['MovesUsed']+=1
                    assert agent==expected,agent
                if args.foreign in ('embassyvisit','investigate','established'):
                    driver.key('F3')
                    heading=ask('Foreign Minister')
                    capture('foreign')
                    row=next(line for line in heading['prompt'].splitlines() if 'Cedar Union' in line)
                    assert ('No embassy.' if args.foreign=='investigate' else 'Treasury: 100.') in row,row
                    checks.append(dict(name='disclosure',heading=row))
                    reply(-1)
                if args.foreign in ('theft','sabotage','poison'):
                    driver.click(window,read()['controls']['tools'])
                    log=wait(lambda s:s.get('log'))['log']
                    capture('result')
                    if args.foreign=='theft':
                        assert not closed['play']['Units'] and 'died during' in log and 'cause for war' in log,log
                        driver.key('Escape')
                        wait(lambda s:s.get('log') is None)
                        driver.key('F6')
                        science=wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==6)
                        assert any(r['Key']=='advance.12' for r in science['advisorRows'])
                        capture('science')
                        driver.key('Escape')
                    else:
                        assert ('sabotaged production' if args.foreign=='sabotage' else 'poisoned the water') in log,log
                        assert 'Hilltop' in log and 'veteran' in log and 'Homeland' in log,log
                        assert closed['play']['Units'][0]['Unit']['Position']==start['cities']['Records'][0]['Position']
                    checks.append(dict(name='agent-result',log=log))
                if args.foreign in ('incite','doublepay'):
                    driver.click(window,read()['controls']['tools'])
                    log=wait(lambda s:s.get('log'))['log']
                    capture('plunder')
                    assert 'Plunder: 42 gold' in log,log
                if args.foreign in espionage:
                    driver.click(window,read()['controls']['tools'])
                    log=wait(lambda s:s.get('log'))['log']
                    capture('result')
                    expected={
                        'clemency':'show leniency',
                        'scandal':'forces your government to resign',
                        'terror':'vow revenge',
                        'rupture':'breaking their alliance',
                        'emptyvault':'no technology available to steal in Hilltop',
                        'failedtheft':'Unit 47 was caught and lost',
                        'randomtech':'Technology theft in Hilltop: Advance 12',
                        'repeattheft':'Technology theft in Hilltop: Advance 12',
                        'targetworks':'sabotaged production of improvements 10 in Hilltop',
                        'targetbuilding':'sabotaged improvements 4 in Hilltop',
                        'randomdamage':'sabotaged improvements 4 in Hilltop',
                        'protect':'improvements 17 in Hilltop cannot be sabotaged',
                        'exposed':'in Hilltop. The River League were identified',
                        'unknownagent':'in Hilltop. Those responsible were not identified',
                        'intercepted':'Unit 47 was caught and lost',
                        'stealgoal':'died during the escape attempt',
                    }.get(args.foreign)
                    if expected:
                        assert expected in log,log
                    else:
                        assert log==start['strip'],log
                    if args.foreign in ('failedtheft','intercepted','targetworks','targetbuilding','repeattheft','stealgoal'):
                        assert not closed['play']['Units']
                    assert start['cities']['Records']==closed['cities']['Records']
                    checks.append(dict(name='aftermath',log=log))
                    driver.key('Escape')
                    wait(lambda s:s.get('log') is None)
                    if args.foreign in ('emptyvault','randomtech','failedtheft','canceltheft','repeattheft','stealgoal'):
                        driver.key('F6')
                        science=wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==6)
                        acquired=[r['Key'] for r in science['advisorRows'] if r['Key'] in ('advance.12','advance.13')]
                        capture('science')
                        assert acquired==(['advance.12'] if args.foreign in ('randomtech','repeattheft','stealgoal') else [])
                        checks.append(dict(name='knowledge',acquired=acquired))
                        driver.key('Escape')
                    if args.foreign in incidents:
                        assert (closed['play']['Government']['Id']==0)==(args.foreign=='scandal')
                        assert not closed['play']['Units']
                    if major or args.foreign in incidents:
                        driver.key('F3')
                        summary=ask('Foreign Minister')
                        row=next(line for line in summary['prompt'].splitlines() if 'Cedar Union' in line)
                        capture('relations')
                        checks.append(dict(name='relations',row=row))
                        expected={'exposed':' War.','scandal':' War.','clemency':' Alliance.','rupture':' None.'}
                        assert expected.get(args.foreign,' Peace.') in row,row
                        reply(-1)
                checks.append(dict(name='mission-result',strip=closed['strip'],gold=closed['play']['Gold'],units=len(closed['play']['Units']),towns=towns))
            elif args.foreign in ('warning', 'withdraw', 'violate', 'democracy', 'demand'):
                def reply(value):
                    time.sleep(.3)
                    driver.click(window,read()['choices'][str(value)])
                def ask(key):
                    return wait(lambda s:(s.get('prompt') or '').startswith(key))
                capture('before')
                if args.foreign=='demand':
                    driver.key('F3')
                    contacts=ask('foreign-report.heading')
                    other=min(int(n) for n in contacts['choices'] if 0<int(n)<8)
                    reply(other+16)
                    ask('diplomacy.opening-alliance')
                    reply(1)
                    table=ask('audience.conversation')
                    capture('request')
                    reply(5)
                    result=wait(lambda s:'demand-notice-apologize' in (s.get('audience') or {}).get('Statement',''))
                    capture('apology')
                    reply(5)
                    wait(lambda s:'demand-notice-no-violators' in (s.get('audience') or {}).get('Statement','') or not s.get('prompt'))
                    if read().get('prompt'): reply(0)
                    wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                    driver.click(window,read()['controls']['tools'])
                    log=wait(lambda s:'no-violators' in (s.get('log') or ''))['log']
                    capture('cleared')
                    assert 'demand-notice-apologize' in log
                    checks.append(dict(name='withdrawal-request',log=log))
                else:
                    driver.click(window,read()['controls']['end'])
                    warning=args.foreign=='warning'
                    request=ask('diplomacy.border-warning' if warning else 'diplomacy.withdraw-demand')
                    capture('terms')
                    details=request['audience']['Statement']
                    assert 'Cedar Haven' in request['prompt'] and '(51, 23)' in details,details
                    assert ('government will fall' in details)==(args.foreign=='democracy')
                    assert set(request['choices'])==({'0'} if warning else {'0','1'})
                    war=args.foreign in ('violate','democracy')
                    reply(1 if war else 0)
                    resumed=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                    capture('returned')
                    position=next(row['Unit']['Position'] for row in resumed['play']['Units'] if row['Unit']['Slot']['Value']==3)
                    assert position==({'X':12,'Y':8} if args.foreign=='withdraw' else {'X':51,'Y':23}),position
                    assert resumed['play']['Turn']==13
                    if not warning:
                        driver.click(window,read()['controls']['tools'])
                        log=wait(lambda s:s.get('log'))['log']
                        capture('notice')
                        assert ('border-violation' if war else 'withdrawn-one') in log,log
                        assert ('senate-scandal' in log)==(args.foreign=='democracy')
                        driver.key('Escape')
                        wait(lambda s:s.get('log') is None)
                    driver.key('F3')
                    heading=ask('foreign-report.heading')
                    capture('standing')
                    row=next(line for line in heading['prompt'].splitlines() if 'Cedar Union' in line)
                    assert ('treaty-war' if war else 'treaty-peace') in row,row
                    checks.append(dict(name='border-result',position=position,terms=details,standing=row))
                    reply(-1)
            elif args.foreign in ('assist','declinehelp','compulsory'):
                def reply(value):
                    time.sleep(.3)
                    driver.click(window,read()['choices'][str(value)])
                capture('before')
                driver.click(window,read()['controls']['end'])
                first=wait(lambda s:s.get('prompt'))
                if args.foreign!='compulsory':
                    assert first['prompt'].startswith('audience.receive-prompt'),first['prompt']
                    capture('reception')
                    reply(0)
                else:
                    assert first['prompt'].startswith('diplomacy.ally-request'),first['prompt']
                request=wait(lambda s:(s.get('prompt') or '').startswith('diplomacy.ally-request'))
                capture('appeal')
                assert 'Cedar Union' in request['prompt'] and 'Silver Coast' in request['prompt']
                assert ('forced-reception' in request['audience']['Statement'])==(args.foreign=='compulsory')
                reply(1 if args.foreign=='assist' else 0)
                resumed=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                capture('resumed')
                assert resumed['play']['Turn']==16
                driver.click(window,read()['controls']['tools'])
                log=wait(lambda s:s.get('log'))['log']
                capture('news')
                assert 'ally-makes-war' in log and ('did-not-help' in log)==(args.foreign!='assist'),log
                driver.key('Escape')
                wait(lambda s: s.get('log') is None)
                driver.key('F3')
                relations=wait(lambda s:(s.get('prompt') or '').startswith('foreign-report.heading'))
                capture('report')
                contacts=relations['prompt'].splitlines()
                assert any('Cedar Union' in row and 'treaty-alliance' in row for row in contacts)
                rival=next(row for row in contacts if 'Silver Coast' in row)
                assert ('treaty-war' if args.foreign=='assist' else 'treaty-none') in rival,rival
                checks.append(dict(name='ally-outcome',turn=resumed['play']['Turn'],log=log,standing=relations['prompt']))
                reply(-1)
            elif args.foreign in ('news', 'receive', 'rebuff', 'consult', 'nuclear'):
                def step(prefix):
                    return wait(lambda s:(s.get('prompt') or '').startswith(prefix))
                def choose(value):
                    time.sleep(.3)
                    driver.click(window,read()['choices'][str(value)])
                capture('before')
                driver.click(window,read()['worldMap'])
                receive=step('audience.receive-prompt')
                capture('receive')
                assert receive['audience']['Nation']=='Cedar Union'
                assert ('2' in receive['choices'])==(args.foreign=='consult')
                if args.foreign=='consult':
                    choose(2)
                    report=step('foreign-report.intelligence-heading')
                    assert 'Cedar Union' in report['prompt']
                    capture('intelligence')
                    choose(0)
                    again=step('audience.receive-prompt')
                    assert again['command']['Interaction']['Id']!=receive['command']['Interaction']['Id']
                    capture('return')
                if args.foreign=='rebuff':
                    choose(1)
                else:
                    choose(0)
                    peace=step('diplomacy.opening-peace')
                    capture('greeting')
                    assert 'audience.greeting' in peace['audience']['Statement']
                    if args.foreign=='nuclear':
                        assert 'both-nuclear-weapons' in peace['audience']['Statement']
                    choose(1 if args.foreign=='news' else 0)
                    expected='No treaty' if args.foreign=='news' else 'Peace'
                    assert step('audience.conversation')['audience']['Agreement']==expected
                    choose(0)
                    if args.foreign=='news':
                        embassy=step('foreign-report.intelligence-heading')
                        assert 'Cedar Union' in embassy['prompt']
                        capture('embassy')
                        choose(0)
                closed=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                capture('returned')
                assert closed['play']['Turn']==start['play']['Turn']
                selected=start['play']['Units'][0]['Unit']
                assert closed['play']['ActiveUnit']=={key:selected[key] for key in ('Slot','Token')}
                assert closed['play']['Units'][0]['Unit']==selected
                assert closed['command']['Correlation']==receive['command']['Correlation']
                if args.foreign=='news':
                    driver.click(window,read()['controls']['tools'])
                    log=wait(lambda s:s.get('log'))['log']
                    capture('news')
                    assert log.index('notice-ambassadors')<log.index('notice-cease-expire')<log.index('opening-notice-no-peace')
                    checks.append(dict(name='diplomatic-news',log=log))
                checks.append(dict(name='selection',active=closed['play']['ActiveUnit'],strip=closed['strip']))
            elif args.foreign:
                def report(prefix):
                    return wait(lambda s:(s.get('prompt') or '').startswith('foreign-report.'+prefix))
                def answer(value):
                    time.sleep(.3)
                    driver.click(window,read()['choices'][str(value)])
                driver.key('F3')
                initial=report('heading')
                capture('foreign')
                initial=read()
                assert initial['foreignHelp'] and 'foreign-report.power' in initial['prompt'] and 'foreign-report.reputation' in initial['prompt']
                if args.foreign=='empty':
                    assert set(initial['choices'])=={'0','-1'}
                    answer(-1)
                else:
                    other=min(int(n) for n in initial['choices'] if 0<int(n)<8)
                    if args.foreign in ('peace', 'cease', 'senate', 'pact', 'cancelpact', 'price', 'declineprice', 'tribute', 'resist', 'cede', 'withhold'):
                        def terms(key):
                            pending=wait(lambda s:(s.get('prompt') or '').startswith(key+' '))
                            capture(key.split('.')[1]+str(len(checks)))
                            assert pending['audience']['Nation']=='Cedar Union'
                            return pending
                        def table():
                            return terms('audience.conversation')['audience']['Agreement']
                        answer(other+16)
                        if args.foreign in ('peace','cease','senate'):
                            first=terms('diplomacy.opening-grant-cease')
                            assert first['audience']['Agreement']=='At war'
                            wait(lambda s:s.get('focusedReply')==1)
                            answer(1 if args.foreign=='senate' else 0)
                            follow=terms('diplomacy.opening-peace')
                            if args.foreign=='senate':
                                assert 'overrule-cease' in follow['audience']['Statement'],follow['audience']['Statement']
                            assert follow['audience']['Agreement']=='Ceasefire'
                            wait(lambda s:s.get('focusedReply')==1)
                            if args.foreign=='peace': answer(0)
                            else: driver.key('Return')
                        elif args.foreign in ('pact','cancelpact'):
                            terms('diplomacy.opening-alliance')
                            wait(lambda s:s.get('focusedReply')==1)
                            answer(0)
                            if args.foreign=='cancelpact':
                                assert table()=='Alliance'
                                answer(6)
                        elif args.foreign in ('price','declineprice'):
                            assert table()=='Peace'
                            answer(1)
                            cost=terms('diplomacy.treaty-gold')
                            assert 'number=550' in cost['prompt'],cost['prompt']
                            wait(lambda s:s.get('focusedReply')==0)
                            answer(1 if args.foreign=='price' else 0)
                        elif args.foreign in ('cede','withhold'):
                            demand=terms('audience.give-technology')
                            assert 'dialog.about.12' in demand['termsHelp']
                            answer(1 if args.foreign=='cede' else 0)
                        else:
                            demand=terms('audience.tribute')
                            assert 'number=1000' in demand['prompt'],demand['prompt']
                            assert 'nuclear-weapons' in demand['audience']['Statement']
                            answer(1 if args.foreign=='tribute' else 0)
                        time.sleep(.6)
                        if read().get('prompt'):
                            position=table()
                            if args.foreign=='senate': assert 'overrule-peace' in read()['audience']['Statement']
                            answer(0)
                        else:
                            position=None
                        closed=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                        paid={'tribute':1000,'price':550}.get(args.foreign,0)
                        initial_gold=0 if args.foreign in ('cede','withhold') else 1200
                        assert closed['play']['Gold']==initial_gold-paid,closed['play']['Gold']
                        if args.foreign=='resist':
                            driver.click(window,read()['controls']['tools'])
                            log=wait(lambda s:'audience-provoke' in (s.get('log') or ''))['log']
                            capture('consequences')
                            checks.append(dict(name='refusal',log=log))
                            driver.key('Escape')
                            wait(lambda s:s.get('log') is None)
                        driver.key('F3')
                        result=report('heading')
                        capture('standing')
                        expected={'peace':'peace','cease':'ceasefire','senate':'peace','pact':'alliance','cancelpact':'peace',
                                  'price':'alliance','declineprice':'peace','tribute':'peace','resist':'war',
                                  'cede':'peace','withhold':'war'}[args.foreign]
                        row=next(line for line in result['prompt'].splitlines() if 'Cedar Union' in line)
                        assert 'treaty-'+expected in row,row
                        if position: assert position.lower()==expected,position
                        answer(other)
                        relations=report('intelligence-heading')['prompt']
                        capture('embassy')
                        treasury=next(line for line in relations.splitlines() if 'government-capital-gold' in line)
                        assert 'number='+str(300+paid) in treasury,treasury
                        if args.foreign=='withhold':
                            assert '3' not in read()['choices']
                        if args.foreign=='cede':
                            answer(3)
                            received=report('known-advances')
                            capture('received')
                            assert '112' in received['choices']
                        answer(-1)
                        checks.append(dict(name='treaty-result',remaining=closed['play']['Gold'],agreement=position,report=row,treasury=treasury))
                    elif args.foreign in ('unit','rejected','vacant','share','exchange','decline','sale','nosale','grant','known','allies','intervene','refuse','audience','patience'):
                        def meeting(prefix):
                            return wait(lambda s:(s.get('prompt') or '').startswith('audience.'+prefix))
                        answer(other+16)
                        for _ in range(16):
                            step=wait(lambda s:s.get('prompt') and s['prompt']!=initial['prompt'] and s.get('choices'))
                            if step['prompt'].startswith('audience.conversation'): break
                            answer(0 if '0' in step['choices'] else next(iter(step['choices'])))
                            wait(lambda s:s.get('prompt')!=step['prompt'])
                        menu=meeting('conversation')
                        capture('audience')
                        assert menu['audience']['Nation']=='Cedar Union'
                        if args.foreign in ('unit','rejected','vacant','share'):
                            answer(8)
                            meeting('gift')
                            answer(1 if args.foreign=='share' else 3)
                            if args.foreign=='share':
                                meeting('gift-technology')
                                capture('gift-technology')
                                answer(1)
                            else:
                                cities=meeting('gift-city')
                                capture('gift-city')
                                answer(next(n for n in cities['choices'] if n!='-1'))
                                if args.foreign=='unit':
                                    units=meeting('gift-unit')
                                    capture('gift-unit')
                                    answer(next(n for n in units['choices'] if n!='-1'))
                            returned=meeting('conversation')
                            capture('outcome')
                            message=returned['audience']['Statement']
                            assert 'gift-notice-'+{'unit':'accept','share':'accept','vacant':'military-none','rejected':'military-no'}[args.foreign] in message,message
                            answer(0)
                            closed=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                            if args.foreign=='share':
                                driver.key('F3')
                                report('heading')
                                answer(other)
                                report('intelligence-heading')
                                answer(3)
                                assert '112' in report('known-advances')['choices']
                                answer(-1)
                            else:
                                delta=len(initial['play']['Units'])-len(closed['play']['Units'])
                                assert delta==(1 if args.foreign=='unit' else 0)
                            checks.append(dict(name='gift-result',result=message))
                        elif args.foreign in ('exchange','decline','sale','nosale','known','grant'):
                            answer(7)
                            wait(lambda s:(s.get('prompt') or '').startswith('diplomacy.favor'))
                            answer(1)
                            if args.foreign not in ('grant','known'):
                                action='sale' if args.foreign in ('sale','nosale') else 'exchange'
                                state=wait(lambda s:(s.get('prompt') or '').startswith('diplomacy.technology-'+action))
                                capture('terms')
                                if action=='sale':
                                    assert 'number=1000' in state['prompt']
                                else:
                                    assert 'dialog.about.12' in state['termsHelp']
                                driver.click(window,read()['termsHelp']['dialog.about.13'])
                                page=wait(lambda s:s.get('encyclopediaOpen'))
                                assert page['encyclopediaReference'].startswith('Advance 13\nRequires:')
                                capture('reference')
                                driver.key('Escape')
                                same=wait(lambda s:s and not s.get('encyclopediaOpen'))
                                assert same['command']['Interaction']['Id']==state['command']['Interaction']['Id']
                                answer(1 if args.foreign in ('sale','exchange') else 0)
                                if args.foreign=='exchange':
                                    wait(lambda s:'13' in s.get('choices',{}))
                                    capture('receive')
                                    answer(13)
                                    wait(lambda s:(s.get('prompt') or '').startswith('diplomacy.favor'))
                                    answer(0)
                            reply=meeting('conversation')
                            capture('reply')
                            if args.foreign in ('grant','known'):
                                notice='gift' if args.foreign=='grant' else 'unavailable'
                                assert 'technology-notice-'+notice in reply['audience']['Statement']
                                if args.foreign=='grant': discovery('gift-help','Gift from')
                            answer(0)
                            closed=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                            driver.key('F6')
                            science=wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==6)
                            capture('ours')
                            known=[r['Key'] for r in science['advisorRows']]
                            driver.key('Escape')
                            wait(lambda s:not s.get('advisorsOpen'))
                            driver.key('F3')
                            report('heading')
                            answer(other)
                            report('intelligence-heading')
                            answer(3)
                            theirs=report('known-advances')
                            capture('theirs')
                            answer(-1)
                            expected={'advance.8'}
                            if args.foreign in ('exchange','decline'): expected.add('advance.12')
                            if args.foreign in ('sale','exchange'): expected.add('advance.13')
                            if args.foreign=='grant': expected.add('advance.23')
                            assert set(known)==expected,known
                            assert ('112' in theirs['choices'])==(args.foreign=='exchange'),theirs['choices']
                            assert closed['play']['Gold']==(200 if args.foreign=='sale' else 1200)
                            checks.append(dict(name='technology-result',remaining=closed['play']['Gold'],known=known,other=list(theirs['choices'])))
                        elif args.foreign in ('intervene','refuse','allies'):
                            def favor(prefix):
                                return wait(lambda s:(s.get('prompt') or '').startswith('diplomacy.'+prefix))
                            answer(7)
                            favor('favor')
                            capture('favor')
                            answer(2)
                            targets=favor('oppose')
                            capture('targets')
                            target=min(int(n) for n in targets['choices'] if int(n)>0)
                            answer(0)
                            favor('favor')
                            answer(2)
                            favor('oppose')
                            answer(target)
                            if args.foreign!='allies':
                                offer=favor('war-payment')
                                assert 'number=50' in offer['prompt'] and 'Silver Coast' in offer['prompt']
                                capture('terms')
                                answer(1 if args.foreign=='intervene' else 0)
                            statement=meeting('conversation')['audience']['Statement']
                            capture('decision')
                            answer(0)
                            closed=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                            balance=closed['play']['Gold']
                            if args.foreign=='intervene':
                                assert 'favor-notice-declare' in statement and balance==950,statement
                            else:
                                assert balance==1000
                                if args.foreign=='allies': assert 'favor-notice-eternal-allies' in statement,statement
                            driver.key('F3')
                            report('heading')
                            answer(other)
                            relations=report('intelligence-heading')['prompt']
                            capture('terms-check')
                            treasury=next(line for line in relations.splitlines() if 'government-capital-gold' in line)
                            assert ('number=350' if args.foreign=='intervene' else 'number=300') in treasury,treasury
                            assert 'Silver Coast' in relations
                            assert ('treaty-war' in relations)==(args.foreign=='intervene'),relations
                            answer(-1)
                            checks.append(dict(name='intervention',response=args.foreign,remaining=balance,statement=statement))
                        elif args.foreign=='patience':
                            answer(8)
                            meeting('gift')
                            answer(0)
                            assert meeting('conversation')['audience']['Requests']==menu['audience']['Requests']
                            # V05 cancellation refunds the request. Aid reaches the
                            # patience limit immediately, regardless of the prior count.
                            capture('gift-cancelled')
                            answer(3)
                            closed=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                            capture('farewell')
                            assert closed['play']['Gold']==200 and 'notice-patience-ally' in closed['strip']
                            assert closed['play']['Turn']==initial['play']['Turn']
                            driver.click(window,read()['controls']['tools'])
                            wait(lambda s:'notice-patience' in (s.get('log') or ''))
                            capture('log')
                            checks.append(dict(name='patience-exhausted',threshold=menu['audience']['Patience'],turn=closed['play']['Turn']))
                        else:
                            answer(8)
                            meeting('gift')
                            capture('gift')
                            answer(2)
                            meeting('gift-gold')
                            capture('amount')
                            answer(0)
                            time.sleep(.5)
                            if read()['prompt'].startswith('audience.gift'): answer(0)
                            meeting('conversation')
                            answer(8)
                            meeting('gift')
                            answer(2)
                            amounts=meeting('gift-gold')
                            gold=min(int(n) for n in amounts['choices'] if int(n)>0)
                            answer(gold)
                            result=meeting('conversation')
                            capture('thanks')
                            answer(0)
                            closed=wait(lambda s:not s.get('prompt') and s.get('play') and s['play']['CanAct'])
                            assert closed['play']['Gold']==200-gold
                            checks.append(dict(name='gold-transfer',gift=gold,remaining=closed['play']['Gold'],speaker=result['audience']['Nation']))
                    elif args.foreign=='veto':
                        answer(other+16)
                        report('negotiation-denied')
                        capture('veto')
                        answer(0)
                    elif args.foreign=='denied':
                        assert '19753' not in initial['prompt']
                        answer(other)
                        assert '19753' not in report('no-intelligence')['prompt']
                        capture('denied')
                        answer(0)
                        assert report('heading')['prompt']==initial['prompt']
                        answer(-1)
                    else:
                        driver.click(window,read()['foreignHelp'])
                        capture('help')
                        driver.click(window,read()['foreignHelp'])
                        answer(other)
                        facts=report('intelligence-heading')
                        capture('intelligence')
                        assert '321' in facts['prompt'] and 'Morgan' in facts['prompt']
                        driver.click(window,read()['embassyCities'])
                        driver.key('End')
                        city=wait(lambda s:'Pine Hill' in (s.get('embassyCity') or ''))
                        capture('city')
                        assert city['command']['Interaction']['Id']==facts['command']['Interaction']['Id']
                        answer(3)
                        report('known-advances')
                        capture('advances')
                        answer(0)
                        assert report('intelligence-heading')['prompt']==facts['prompt']
                        answer(0)
                        assert report('heading')['prompt']==initial['prompt']
                        wait(lambda s:s.get('focusedReply')==other)
                        capture('return')
                        second=max(int(n) for n in initial['choices'] if 0<int(n)<8)
                        assert second!=other
                        answer(second+8)
                        report('attitude-prompt')
                        capture('attitude')
                        answer(-2)
                        report('heading')
                        wait(lambda s:s.get('focusedReply')==second+8)
                        capture('second')
                        answer(-1)
                wait(lambda s:not s.get('prompt') and not s.get('foreignHelp'))
                checks.append(dict(name='foreign-return',variant=args.foreign))
            elif args.defense in ("spoils","recapture","partisans","palaceai","schism","evacuate","stay","friend","partner"):
                check_capture(driver,window,start,wait,read,capture,checks,args.defense)
            elif args.defense=='battle':
                driver.key('F2')
                initial=wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==3)
                assert any(row['Key']=='unit.22' and 'Owned 1' in row['Detail'] for row in initial['advisorRows'])
                capture('before')
                driver.click(window,read()['defenseActions']['advisors.compare'])
                assert not wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==4)['advisorRows']
                driver.key('Escape')
                wait(lambda s:not s.get('advisorsOpen'))
                driver.key('Right')
                wait(lambda s:s.get('prompt') or (s.get('command') or {}).get('Status')==3 and not (s.get('play') or {}).get('ActiveUnit'))
                capture('battle')
                if read().get('choices') and '1' in read()['choices']:
                    driver.click(window,read()['choices']['1'])
                wait(lambda s:not s.get('prompt') and (s.get('command') or {}).get('Status')==3 and not (s.get('play') or {}).get('ActiveUnit'))
                capture('after')
                driver.key('F2')
                remaining=wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==3)
                assert all(row['Key']!='unit.22' for row in remaining['advisorRows'])
                capture('survivors')
                driver.click(window,read()['defenseActions']['advisors.compare'])
                result=wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==4)
                capture('loss')
                assert len(result['advisorRows'])==1 and result['advisorRows'][0]['Detail'].splitlines()[0].endswith(': 1')
                driver.key('Escape')
                wait(lambda s:not s.get('advisorsOpen'))
                driver.chord('Control_L','d')
                log=wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==9)
                capture('entry')
                assert len(log['advisorRows'])==1 and log['advisorRows'][0]['Name']==result['advisorRows'][0]['Name']
                checks.append(dict(name='combat-loss',loss=result['advisorRows'][0],event=log['advisorRows'][0]))
                driver.key('Escape')
                wait(lambda s:not s.get('advisorsOpen'))
            elif args.defense:
                def prepared(kind):
                    return wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==kind)
                def toggle(kind):
                    time.sleep(.3)
                    driver.click(window,read()['defenseActions']['advisors.compare'])
                    return prepared(kind)
                driver.key('F2')
                active_report=prepared(3)
                capture('defense')
                assert any(row['Key']=='unit.2' and 'Owned 1 · In production 2' in row['Detail'] for row in active_report['advisorRows'])
                comparison=toggle(4)
                capture('losses')
                values=next(row['Detail'] for row in comparison['advisorRows'] if row['Key']=='losses.1')
                assert values.splitlines()[0].endswith(': '+('12' if args.defense=='log' else '0')) and ': 7' in values,values
                assert toggle(3)['advisorRows']==active_report['advisorRows']
                driver.key('Escape')
                wait(lambda s:not s.get('advisorsOpen'))
                driver.chord('Control_L','d')
                history=prepared(9)
                capture('history')
                entries=history['advisorRows']
                if args.defense=='log':
                    assert len(entries)==24 and entries[0]['Key']=='casualty.23' and entries[-1]['Key']=='casualty.0'
                    driver.move(window,360,400)
                    for _ in range(30):
                        driver.button(5,1)
                        driver.button(5,0)
                    time.sleep(.6)
                    capture('earlier')
                    driver.click(window,read()['defenseActions']['advisors.location.casualty.0'])
                    wait(lambda s:not s.get('advisorsOpen') and s['cursor']==dict(X=6,Y=6))
                    driver.chord('Control_L','d')
                    assert prepared(9)['advisorRows']==entries
                else:
                    assert not entries and not history['defenseActions']
                driver.key('Escape')
                wait(lambda s:not s.get('advisorsOpen'))
                checks.append(dict(name='compare-and-return',losses=values,events=len(entries)))
            elif args.research:
                def see(key):
                    return wait(lambda s:(s.get('choices',{}).get(str(key)) or {}).get('height',0)>0)
                def choose(key):
                    time.sleep(.28)
                    driver.click(window,read()['choices'][str(key)])
                def science():
                    return wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==6 and s.get('researchGoals'))
                driver.key('F6')
                initial=science()
                capture('known')
                assert initial['play']['Research']['Advance'] is None
                if args.research=='future':
                    driver.key('Escape')
                    wait(lambda s:not s.get('advisorsOpen'))
                    driver.click(window,read()['controls']['end'])
                    future=see(89)
                    assert set(future['choices'])=={'89','1089','100'}
                    title=next(o['Label'] for o in future['command']['Interaction']['Spec']['Options'] if o['Value']==89)
                    assert title.endswith(' 4'),title
                    capture('future')
                    for category in (200, 201):
                        choose(100)
                        goals = see(category)
                        assert set(goals['choices']) == {'89', '1089', '200', '201'}
                        capture(f'future-goals-{category}')
                        choose(category)
                        restored = see(100)
                        assert restored['command']['Correlation'] == future['command']['Correlation']
                        assert restored['command']['Interaction']['Spec'] == future['command']['Interaction']['Spec']
                        assert restored['play']['Research'] == future['play']['Research']
                        capture(f'exhausted-{category}')
                        checks.append(dict(name='exhausted-goals', category=category, returned=title))
                    subject=89
                    choose(subject)
                else:
                    driver.click(window,read()['researchGoals'])
                    see(201)
                    capture('goals')
                    choose(200)
                    see(1000)
                    capture('unit')
                    choose(1000)
                    wait(lambda s:set(s.get('choices',{}))=={'0','1'})
                    capture('prerequisite')
                    choose(1)
                    wait(lambda s:list(s.get('choices',{}))==['0'])
                    capture('help')
                    choose(0)
                    see(1000)
                    choose(201)
                    see(1001)
                    capture('improvement')
                    choose(1)
                    path=wait(lambda s:list(s.get('choices',{}))==['0'])
                    assert 'Advance 12' in path['prompt']
                    capture('path')
                    choose(0)
                    unchanged=science()
                    assert unchanged['advisorRows']==initial['advisorRows']
                    assert unchanged['play']['Research']==initial['play']['Research']
                    capture('return')
                    driver.key('Escape')
                    wait(lambda s:not s.get('advisorsOpen'))
                    driver.click(window,read()['controls']['end'])
                    pending=see(100)
                    assert '100' in pending['choices']
                    capture('choice')
                    subject=next(int(k) for k in pending['choices'] if 0<=int(k)<100)
                    choose(subject+1000)
                    wait(lambda s:list(s.get('choices',{}))==['0'])
                    capture('advance-help')
                    choose(0)
                    see(100)
                    choose(100)
                    see(200)
                    driver.key('Escape')
                    see(100)
                    assert read()['command']['Correlation']==pending['command']['Correlation']
                    choose(subject)
                settled=wait(lambda s:not s.get('prompt') and (s.get('play') or {}).get('CanAct'))
                assert settled['play']['Turn']==initial['play']['Turn']+1
                driver.key('F6')
                active=science()
                capture('active')
                result=active['play']['Research']
                assert result['Advance']==subject and result['Progress']>0,result
                checks.append(dict(name='goal-and-research',path=path['prompt'] if args.research=='normal' else title,advance=subject,beakers=result['Progress']))
                driver.key('Escape')
                wait(lambda s:not s.get('advisorsOpen'))
            elif args.cargo in ('withdraw','near','rival','monument','expired','lostwonder','diplomat','heat','climate','smog','disaster','shortage','famine','limit','upkeep','mining','fullarmy','military','caravan','teach','persistent','king','riot','calm','revolt','festival','ended',"abandon","build","automatic","repeat","obsolete","lasttown"):
                check_city_news(driver,window,start,wait,read,capture,checks,args.cargo)
            elif args.cargo=='trade':
                driver.key('F5')
                trade=wait(lambda s:s.get('advisorPrepared') and s.get('supplySearch'))
                capture('trade')
                driver.click(window,read()['supplySearch'])
                def see_goods():
                    wait(lambda s:s.get('prompt')=='Search commodities' and (s.get('choices',{}).get('1') or {}).get('height',0)>0)
                def pick(key):
                    time.sleep(.25)
                    driver.click(window,read()['choices'][str(key)])
                see_goods()
                capture('commodity')
                pick(1)
                found=wait(lambda s:'supply and demand' in (s.get('prompt') or ''))
                assert 'Supplies' in found['prompt'] and 'Demands' in found['prompt'] and 'Juniper' in found['prompt']
                capture('matches')
                pick(next(k for k in found['choices'] if k!='-1'))
                see_goods()
                pick(2)
                wait(lambda s:'No known cities' in (s.get('prompt') or ''))
                capture('no-match')
                pick(0)
                see_goods()
                driver.key('Escape')
                restored=wait(lambda s:s.get('advisorPrepared') and s.get('supplySearch'))
                assert restored['advisorRows']==trade['advisorRows']
                capture('restored')
                driver.key('Escape')
                wait(lambda s:not s.get('advisorsOpen') and s.get('play') and s['play']['CanAct'])
                capture('map')
                driver.key('F4')
                moods=wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==1)
                row=next(r for r in moods['advisorRows'] if r['Name']=='Juniper')
                assert 'Unhappy' in row['Detail']
                capture('unrest')
                driver.click(window,read()['advisorCities']['advisors.city.'+row['Key']])
                opened=wait(lambda s:s.get('cityOpen') and s.get('city') and s['cityControls'].get('tile.20'))
                assert opened['city']['City']['Disorder']
                def work(index):
                    time.sleep(.3)
                    driver.click(window,read()['cityControls']['tile.'+str(index)])
                work(20)
                ready=wait(lambda s:s.get('cityOpen') and s.get('city') and any(t['Index']!=20 and t['Worked'] for t in s['city']['City']['Tiles']))
                assignment=next(t for t in ready['city']['City']['Tiles'] if t['Index']!=20 and t['Worked'])
                work(assignment['Index'])
                wait(lambda s:s.get('city') and not s['city']['City']['Tiles'][assignment['Index']]['Worked'] and s['city']['City']['Citizens']['Specialists'])
                capture('specialist')
                driver.click(window,read()['cityControls']['close'])
                updated=wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==1)
                changed=next(r for r in updated['advisorRows'] if r['Key']==row['Key'])
                assert changed!=row and 'entertainers' in changed['Detail']
                capture('changed')
                driver.key('Escape')
                wait(lambda s:not s.get('advisorsOpen') and s.get('play') and s['play']['CanAct'])
            elif args.cargo:
                def choice(value):
                    time.sleep(.25)
                    driver.click(window, read()['choices'][str(value)])

                def prompt(key):
                    return wait(lambda s: (s.get('choices',{}).get(str(key)) or {}).get('height',0)>0)
                driver.click(window, read()['controls']['end'])
                step = prompt(0 if args.cargo!='empty' else 3)
                if step['prompt'].startswith('Choose the next advance'):
                    choice(next(iter(step['choices'])))
                step = prompt(7)
                assert ('0' in step['choices']) == (args.cargo!='empty'), step['choices']
                assert step['choices']['3']['y']==step['choices']['7']['y']
                capture('supplies')
                driver.key('Escape')
                time.sleep(.2)
                assert read()['command']['Interaction']['Id']==step['command']['Interaction']['Id']
                choice(7 if args.cargo=='empty' else 4)
                wait(lambda s: list(s.get('choices',{}))==['0'])
                capture('report')
                if args.cargo=='visit':driver.key('Escape')
                else:choice(0)
                prompt(7)
                choice(3)
                wait(lambda s: '1' in s.get('choices',{}) and '7' not in s['choices'])
                capture('confirm-food')
                if args.cargo=='empty':driver.key('Escape')
                else:choice(1)
                prompt(7)
                choice(3 if args.cargo=='empty' else 0)
                confirm=wait(lambda s: '1' in s.get('choices',{}) and '7' not in s['choices'])
                assert ('2' in confirm['choices']) == (args.cargo!='disabled')
                capture('load')
                choice(0 if args.cargo=='disabled' else 2)
                wait(lambda s: s.get('prompt')=='Choose the next advance.' and (s.get('choices',{}).get('0') or {}).get('height',0)>0)
                choice(0)
                if args.cargo!='disabled':
                    wait(lambda s:s.get('cityOpen') and (s.get('cityControls',{}).get('close') or {}).get('enabled'))
                    capture('visit')
                    visit=read()
                    assert visit['cityExitAction']=='Proceed' and visit['city']['City']['Name']=='Juniper'
                    assert visit['play']['Turn']==start['play']['Turn']+1
                    checks.append(dict(name='turn-visit',turn=visit['play']['Turn'],exit=visit['cityExitAction'],production=visit['city']['City']['Production']))
                    if args.cargo=='empty':
                        driver.key('Escape')
                    else:
                        driver.click(window,visit['cityControls']['close'])
                settled=wait(lambda s:not s.get('cityOpen') and not s.get('prompt') and (s.get('play') or {}).get('CanAct'))
                assert settled['play']['Turn']==start['play']['Turn']+1
                capture('return')
                if args.cargo!='disabled':
                    assert settled['play']['ActiveUnit']==visit['play']['ActiveUnit'] and settled['command']==visit['command']
            elif args.ship:
                check_ship(driver, window, wait, read, capture, checks, args.ship, root, args.probe)
            elif args.throne:
                def inspect():
                    driver.play_command(window, wait, 'throne')
                    room = wait(lambda s: s.get('throneOpen'))['throneRoom']
                    capture('inspect-' + str(room['Progress']))
                    driver.key('Escape')
                    wait(lambda s: not s.get('throneOpen'))
                    return room

                before = inspect()
                driver.click(window, read()['controls']['end'])
                for _ in range(20):
                    step = wait(lambda s: s.get('prompt') and s.get('choices'))
                    if step['prompt'].startswith('Throne room'):
                        break
                    time.sleep(.25)
                    driver.click(window, next(iter(read()['choices'].values())))
                    time.sleep(.4)
                assert step['prompt'].startswith('Throne room')
                capture('award')
                if args.width == 800:
                    driver.click(window, read()['choices']['0' if args.throne == 'pieces' else '100'])
                else:
                    driver.key('Tab')
                    capture('keyboard-selection')
                    driver.key('Return')
                wait(lambda s: not (s.get('prompt') or '').startswith('Throne room'))
                for _ in range(20):
                    state = wait(lambda s: (s.get('play') or {}).get('CanAct') or s.get('choices'))
                    if not state.get('prompt'):
                        break
                    time.sleep(.25)
                    driver.click(window, next(iter(read()['choices'].values())))
                    time.sleep(.4)
                after = inspect()
                assert after['Progress'] == before['Progress'] + 1
                index = 0 if args.width == 800 else 1
                pieces, overlays = before['Pieces'].copy(), before['Overlays'].copy()
                if args.throne == 'pieces':
                    pieces[index] += 1
                else:
                    assert not overlays[index]
                    overlays[index] = True
                assert after['Pieces'] == pieces and after['Overlays'] == overlays
                saved = root / 'Single-Loaded.oc2save'
                saved.unlink(missing_ok=True)
                driver.play_command(window, wait, 'save')
                wait(lambda s: s.get('message', '').startswith('Saved to ') and saved.exists())
                restored = json.loads(subprocess.check_output(['dotnet', str(args.probe), '--read-throne-save', str(saved)]))
                assert restored == after
                checks.append(dict(name='earned-upgrade', before=before, after=after, restored=identity.sha(saved)))
            elif args.turn:
                if args.switch_wait:
                    expected = args.turn == 'wait'
                    assert read()['turnOptions']['Wait'] != expected
                    def field(name):
                        key = 'options.' + name
                        return wait(lambda s: ((s.get('optionFields') or {}).get(key) or {}).get('box',{}).get('height',0)>0)['optionFields'][key]
                    for confirm in (False,True):
                        if confirm: driver.play_command(window,wait,'options.game')
                        else: driver.chord('Control_L','o')
                        current=field('field.2')
                        assert current['value'] != expected
                        driver.click(window,current['box'])
                        wait(lambda s:s['optionFields']['options.field.2']['value']==expected)
                        if confirm: capture('game-options')
                        driver.click(window,field('apply' if confirm else 'cancel')['box'])
                        result=wait(lambda s:not s.get('optionsOpen') and s.get('turnOptions'))
                        assert result['turnOptions']['Wait']==(expected if confirm else not expected)
                        checks.append(dict(name='apply' if confirm else 'cancel',wait=result['turnOptions']['Wait']))
                check_turn(root, args.probe, driver, window, wait, read, capture, checks, args.turn, args.route, args.follow)
            elif args.drop:
                check_drop(driver, window, wait, read, capture, checks, args.drop)
            else:
                def stack(previous=None):
                    return wait(lambda s: (s.get('prompt') or '').startswith('Select a unit')
                                and s['command']['Interaction']['Id'] != previous
                                and (s.get('choices', {}).get('0') or {}).get('height', 0) > 0)

                def rows(s):
                    return s['command']['Interaction']['Spec']['Options']

                def choose(s, value):
                    driver.click(window, s['choices'][str(value)])

                def settled():
                    return wait(lambda s: not s.get('prompt') and (s.get('play') or {}).get('CanAct'))

                capture('start')
                box = read()['worldMap']
                driver.click(window, box)
                first = stack()
                capture('stack')
                veteran = next(o for o in rows(first) if 'Veteran' in o['Label'] and 0 <= o['Value'] < 9)
                assert 'Fortified' in veteran['Detail'] and veteran['Illustration']
                choose(first, veteran['Value'] + 9)
                second = stack(first['command']['Interaction']['Id'])
                assert 'Fortified' not in next(o['Detail'] for o in rows(second) if o['Value'] == veteran['Value'])
                driver.key('Escape')
                cancel = settled()
                assert cancel['play']['ActiveUnit'] == start['play']['ActiveUnit']
                checks.append(dict(name='wake-then-cancel', initial=rows(first), updated=rows(second)))
                driver.key('a')
                third = stack()
                choose(third, veteran['Value'])
                selected = settled()
                wanted = next(row['Unit'] for row in selected['play']['Units'] if row['Veteran'])
                assert selected['play']['ActiveUnit'] == {k: wanted[k] for k in ('Slot','Token')}
                capture('activated')
                for key in ('a','g'):
                    driver.chord('Alt_L','o')
                    time.sleep(.3)
                    driver.key(key)
                    opened = wait(lambda s: s.get('prompt') and s.get('choices'))
                    assert (opened['prompt'].startswith('Go to city')) == (key == 'g')
                    capture('mnemonic-' + key)
                    driver.key('Escape')
                    unchanged = settled()['play']
                    assert unchanged['ActiveUnit'] == selected['play']['ActiveUnit']
                    assert unchanged['Units'] == selected['play']['Units']
                driver.play_command(window, wait, 'single-player.menu/classic.ORDERS/468')
                fourth = stack()
                assert fourth['command']['Interaction']['Id'] != third['command']['Interaction']['Id']
                driver.key('Escape')
                final = settled()
                assert final['play']['ActiveUnit'] == selected['play']['ActiveUnit']
                checks.append(dict(name='activate-veteran-and-cancel-menu', unit=final['play']['ActiveUnit']))
                def city_list():
                    return wait(lambda s: (s.get('prompt') or '').startswith('Go to city')
                                and (s.get('choices', {}).get('-2') or {}).get('height', 0) > 0)

                driver.key('g')
                own = city_list()
                city = next(o for o in rows(own) if o['Label'].startswith('Juniper'))
                assert 'pollution' in city['Label']
                capture('destinations')
                choose(own, -2)
                more = wait(lambda s: s.get('prompt') and s['command']['Interaction']['Id'] != own['command']['Interaction']['Id']
                            and any(o['Label'] == 'Show own cities' for o in rows(s)))
                assert city in rows(more)
                driver.key('Escape')
                cancelled = settled()
                assert cancelled['play']['Units'] == final['play']['Units']
                checks.append(dict(name='city-toggle-cancel', initial=rows(own), expanded=rows(more)))
                driver.play_command(window, wait, 'single-player.menu/classic.ORDERS/440')
                reopened = city_list()
                choose(reopened, city['Value'])
                ordered = settled()
                actor = next(u['Unit'] for u in ordered['play']['Units'] if u['Veteran'])
                assert actor['Position'] == wanted['Position'] and actor['Orders'] == 11
                assert any(e['Name'] == 'unit.goto-city' for e in ordered['command']['Committed'])
                checks.append(dict(name='city-order-without-coordinate-step', unit=actor, destination=city))
                capture('ordered')
                saved = root / 'Single-Loaded.oc2save'
                saved.unlink(missing_ok=True)
                driver.play_command(window, wait, 'save')
                wait(lambda s: s.get('message', '').startswith('Saved to ') and saved.exists())
                subprocess.run(['dotnet', str(args.probe), '--verify-stack-order', str(saved)], check=True)
                checks.append(dict(name='restored-veteran-destination', sha256=identity.sha(saved)))
                def system_picker():
                    # Under isolated KWin, the toolkit chooser takes input
                    # focus asynchronously. Never send a path to the map.
                    def focused(_):
                        focus, revert = ctypes.c_ulong(), ctypes.c_int()
                        driver.x.XGetInputFocus(driver.display, ctypes.byref(focus), ctypes.byref(revert))
                        return focus.value not in (0, 1, window)
                    wait(focused)
                    time.sleep(.45)

                def type_path(path):
                    for char in str(path):
                        if char == '_': driver.chord('Shift_L', 'minus')
                        elif char.isupper(): driver.chord('Shift_L', char.lower())
                        else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

                if args.save_as:
                    def picker_control(key):
                        state = wait(lambda s: (((s.get('savePicker') or {}).get('controls') or {}).get(key) or {}).get('height', 0) > 0)
                        return state['savePicker']['controls'][key]

                    def select(key):
                        driver.click(window, picker_control(key))

                    def destination(text):
                        select('path')
                        driver.chord('Control_L', 'a')
                        for char in text:
                            driver.key({'.':'period', '-':'minus'}.get(char, char))
                        select('save')

                    original = saved.read_bytes()
                    driver.chord('Control_L', 's')
                    picker_control('path')
                    capture('save-game')
                    select('browse')
                    wait(lambda s: not s['savePicker']['controls']['browse']['enabled'])
                    system_picker()
                    driver.key('Escape')
                    wait(lambda s: s['savePicker']['pathFocused'] and s['savePicker']['controls']['browse']['enabled'])
                    capture('save-return')
                    driver.key('Escape')
                    wait(lambda s: not s.get('savePicker') and s.get('mapFocused'))
                    checks.append(dict(name='cancel-folder-return-path-and-map'))
                    assert saved.read_bytes() == original
                    driver.chord('Shift_L', 's')
                    picker_control('save')
                    select('cancel')
                    wait(lambda s: not s.get('savePicker'))
                    checks.append(dict(name='both-save-shortcuts-cancelled'))

                    driver.chord('Alt_L', 'g'); time.sleep(.3); driver.key('s')
                    picker_control('path')
                    select('cancel')
                    wait(lambda s: not s.get('savePicker') and s.get('mapFocused'))
                    checks.append(dict(name='game-save-mnemonic'))
                    driver.play_command(window, wait, 'single-player.menu/classic.GAME/110')
                    (root/'blocked.oc2save').mkdir(exist_ok=True)
                    destination('blocked.oc2save')
                    wait(lambda s: 'Could not save' in (s.get('savePicker') or {}).get('message', ''))
                    capture('save-failed')
                    assert saved.read_bytes() == original
                    path = root/'first.oc2save'
                    path.write_bytes(source.read_bytes())
                    destination('first')
                    picker_control('replace')
                    capture('save-replace')
                    select('back')
                    assert path.read_bytes() == source.read_bytes()
                    destination('first.oc2save')
                    select('replace')
                    wait(lambda s: not s.get('savePicker') and s.get('message', '').endswith(str(path)))
                    assert saved.read_bytes() == original
                    subprocess.run(['dotnet', str(args.probe), '--verify-stack-order', str(path)], check=True)
                    chosen = identity.sha(path)
                    driver.play_command(window, wait, 'save')
                    wait(lambda s: s.get('message','').endswith(str(saved)))
                    assert identity.sha(path) == chosen
                    driver.chord('Control_L', 'l')
                    current = wait(lambda s: (s.get('controls', {}).get('load') or {}).get('height', 0) > 0)
                    driver.click(window, current['controls']['load'])
                    resumed = wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mapDrawn'))
                    assert next(u['Unit'] for u in resumed['play']['Units'] if u['Veteran']) == actor
                    checks.append(dict(name='failed-write-decline-replace-quick-save-reload', sha256=chosen))
                if args.reload:
                    def picker():
                        return wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy')
                                    and (s.get('controls', {}).get('load') or {}).get('height', 0) > 0)

                    def play_again():
                        return wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mapDrawn'))

                    old = read()['play']
                    driver.chord('Control_L', 'l')
                    current = picker()
                    assert 'start' not in current['controls']
                    capture('load-picker')
                    driver.click(window, current['controls']['browse-save'])
                    wait(lambda s: s.get('picking'))
                    system_picker()
                    driver.key('Escape')
                    wait(lambda s: not s.get('picking') and s.get('fileSummary') == current['fileSummary'])
                    driver.key('Escape')
                    assert play_again()['play'] == old
                    checks.append(dict(name='cancel-current-load'))

                    driver.chord('Alt_L', 'g'); time.sleep(.3); driver.key('l')
                    picker()
                    driver.key('Escape')
                    assert play_again()['play'] == old
                    checks.append(dict(name='game-load-mnemonic'))
                    driver.play_command(window, wait, 'single-player.menu/classic.GAME/120')
                    def load_file(path):
                        current = picker()
                        driver.click(window, current['controls']['load-path'])
                        driver.chord('Control_L', 'a')
                        type_path(path)
                        driver.click(window, picker()['controls']['load'])

                    image = saved.read_bytes()
                    assert image.startswith(b'OC2DSP01')
                    for name, data, expected in [('bad.oc2save', image[:48], 'Invalid desktop single-player save'),
                                                  ('new.oc2save', b'OC2DSP99'+image[8:], 'Unsupported desktop save version'),
                                                  ('seat.oc2save', b'OC2DHT03'+image[8:], 'hotseat save'),
                                                  ('classic.sav', bytes(64), 'classic content folder')]:
                        trial = root / name
                        trial.write_bytes(data)
                        load_file(trial)
                        error = wait(lambda s: expected in s.get('message', '') and (s.get('controls', {}).get('home') or {}).get('height', 0) > 0)
                        capture('load-'+name.split('.')[0])
                        assert trial.read_bytes() == data and saved.read_bytes() == image
                        checks.append(dict(name='rejected-'+name, error=error['message']))
                    driver.click(window, error['controls']['home'])
                    assert play_again()['play'] == old

                    # Native saves carry the runtime identity. Distinguish the owners
                    # by the veteran's order before and after the saved command.
                    driver.chord('Control_L', 'l')
                    driver.click(window, picker()['controls']['browse-save'])
                    wait(lambda s: s.get('picking'))
                    system_picker()
                    driver.chord('Control_L', 'l')
                    driver.chord('Control_L', 'a')
                    type_path(source)
                    time.sleep(.65)
                    driver.key('Return')
                    selected = wait(lambda s: not s.get('picking') and source.name in (s.get('fileSummary') or ''))
                    assert 'Native save' in selected['fileSummary']
                    capture('selected-source')
                    checks.append(dict(name='choose-existing-file', summary=selected['fileSummary']))
                    driver.click(window, selected['controls']['load'])
                    earlier = play_again()
                    prior = next(u['Unit'] for u in earlier['play']['Units'] if u['Veteran'])
                    assert prior['Orders'] != actor['Orders']
                    checks.append(dict(name='loaded-before-order', unit=prior))
                    driver.chord('Alt_L', 'g'); time.sleep(.3); driver.key('l')
                    picker()
                    driver.key('Escape')
                    assert play_again()['play'] == earlier['play']
                    checks.append(dict(name='game-load-mnemonic-after-replacement'))
                    driver.play_command(window, wait, 'single-player.menu/classic.GAME/120')
                    driver.click(window, picker()['controls']['load'])
                    resumed = play_again()
                    for field in ('Units','Turn','Civilization','ActiveUnit','Research'):
                        assert resumed['play'][field] == old[field], field
                    capture('loaded')
                    driver.key('F2')
                    report = wait(lambda s: s.get('advisorPrepared'))
                    assert report['advisorKind'] == 3
                    driver.key('Escape')
                    wait(lambda s: not s.get('advisorsOpen') and (s.get('play') or {}).get('CanAct'))
                    checks.append(dict(name='replacement-reached-defense-and-returned'))
            build = json.loads(Path(str(snapshot) + '.identity.json').read_text())
            validate(build)
            driver.close_window(window)
            assert process.wait(timeout=10) == 0
            receipt = dict(passed=True, checks=checks, fixture=identity.sha(source), driver=identity.sha(Path(__file__)),
                           build=build, content={str(p): identity.sha(p) for p in map_content_inputs(args.assets, args.fonts)})
            (root / 'receipt.json').write_text(json.dumps(receipt, indent=2))
        finally:
            if process.poll() is None: process.terminate()
            process.wait(timeout=10)


if __name__ == '__main__':
    main()
