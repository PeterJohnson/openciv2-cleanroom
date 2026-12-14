#!/usr/bin/env python3
"""Exercise generated native play through X11 input and scoped read-only observations.

The selected installation supplies classic text data only. This is an implementation
integration check, not an independent observation of the original game's behavior.
Run under run_xvfb.py; never target the user's desktop.
"""
import argparse
import ctypes
import json
from pathlib import Path
import subprocess
import tempfile
import time

from run_application_native import X11
from run_application import validate
import write_identity as identity
from rule_inputs import snapshot_bundle, continuation_identity


def check_overview(driver, window, wait, read, args, checks):
    """Click the outermost minimap tile and cross the edge with real arrow input."""
    width=args.overview_width
    height=600 if width==800 else 850
    driver.x.XResizeWindow.argtypes = [ctypes.c_void_p, ctypes.c_ulong, ctypes.c_uint, ctypes.c_uint]
    driver.x.XResizeWindow(driver.display,window,width,height)
    driver.x.XFlush(driver.display)
    time.sleep(.6)
    start=wait(lambda s:s.get('overview') and s['worldMap']['enabled'])
    inset=start['overview']
    flat=args.topology=='flat'
    assert inset['Flat']==flat
    box=inset['bounds']
    scale=min((box['width']-8)/(2*inset['Width']),(box['height']-8)/inset['Height'])
    left=box['x']+box['width']/2-inset['Width']*scale
    top=box['y']+(box['height']-inset['Height']*scale)/2
    row=inset['Height']//2
    x=round(left+2*scale)
    y=round(top+(row+.5)*scale)
    row=int((y-top)/scale)
    def capture(name,column):
        time.sleep(.45)
        s=read()
        assert s['command']==start['command'] and s['play']['Units']==start['play']['Units']
        assert s['play']['Observation']==start['play']['Observation']
        camera=s['camera']
        assert abs(camera['X']+(column+(row&1))*32*camera['Zoom']-s['worldMap']['width']/2)<1,(camera,column,inset)
        assert abs(camera['Y']+row*16*camera['Zoom']-s['worldMap']['height']/2)<1,(camera,row,inset)
        path=Path(str(args.output)+'.'+name+'.png')
        subprocess.run(['import','-window',str(window),str(path)],check=True,timeout=10)
        checks.append(dict(name=name,sha256=identity.sha(path),column=column,row=row,camera=camera,inset=inset))
    driver.move(window,x,y)
    driver.button(1,1)
    driver.button(1,0)
    capture('overview-west',0)
    driver.key('Left')
    driver.key('Return')
    capture('overview-left',0 if flat else inset['Width']-2)
    driver.key('Right')
    driver.key('Return')
    capture('overview-right',2 if flat else 0)
    driver.key('c')
    restored=wait(lambda s:s['camera']!=checks[-1]['camera'])
    assert restored['play']['Units']==start['play']['Units']


def resize_play(driver, window, width):
    height = 600 if width == 800 else 850
    driver.x.XResizeWindow.argtypes = [ctypes.c_void_p, ctypes.c_ulong, ctypes.c_uint, ctypes.c_uint]
    driver.x.XResizeWindow(driver.display, window, width, height)
    driver.x.XFlush(driver.display)
    time.sleep(.7)
    return height


def check_book(driver, window, wait, read, args, checks):
    def record(name, state):
        time.sleep(0.25)
        path = Path(str(args.output) + "." + name + ".png")
        subprocess.run(["import", "-window", str(window), str(path)], check=True, timeout=10)
        checks.append(
            dict(
                name=name,
                topic=state["encyclopediaTopic"],
                view=state["encyclopediaSelection"],
                sha256=identity.sha(path),
            )
        )
        assert state["encyclopediaSelection"]["selected"] >= 0

    def search(query):
        driver.chord("Control_L", "f")
        driver.chord("Control_L", "a")
        for key in query:
            driver.key(key)
        state = wait(lambda s: s["encyclopediaSelection"]["count"] == 1)
        box = state["encyclopediaControls"]["topics"]
        driver.click(window, dict(box, height=30))
        return wait(
            lambda s: query in s["encyclopediaSelection"]["Name"].lower()
            and s["encyclopediaSelection"]["selected"] == 0
        )

    for code, kind in zip(("901", "903", "905", "907", "909", "90b", "90d"), (0, 1, 2, 3, 5, 4, 6)):
        driver.play_command(window, wait, "single-player.menu/classic.PEDIA/" + code)
        page = wait(lambda s: s.get("encyclopediaSelection") and s["encyclopediaSelection"]["selected"] >= 0)
        assert page["encyclopediaSelection"]["Kind"] == page["encyclopediaSelection"]["category"] == kind
        record("category-" + code, page)
        if code == "909":
            page = search("monarchy")
            assert page["encyclopediaSelection"]["RuleSlot"] == 2
            record("monarchy", page)
        if code in ("903", "905", "907", "909", "90b"):
            link = page["encyclopediaLinks"][0]
            driver.click(window, link["bounds"])
            target = link["id"].removeprefix("encyclopedia.link.")
            shown = wait(lambda s: s["encyclopediaTopic"] == target)
            record("related-" + code, shown)
            driver.click(window, read()["encyclopediaControls"]["back"])
            restored = wait(lambda s: s["encyclopediaTopic"] == page["encyclopediaTopic"])
            assert restored["encyclopediaSelection"]["count"] == page["encyclopediaSelection"]["count"]
            assert restored["encyclopediaSelection"]["selected"] == page["encyclopediaSelection"]["selected"]
        driver.key("Escape")
        wait(lambda s: not s.get("encyclopediaOpen"))


def check_targeting(driver, window, wait, read, width, height, output, checks):
    """Use the seed-99 settler on the cylindrical map. No direct event dispatch."""
    start = wait(lambda s: s.get('mode') == 'MoveUnits' and s.get('worldMap', {}).get('width', 0) > width * .65)
    assert not start['cities']['Records']
    driver.key('F11')
    demographics = wait(lambda s: s.get('advisorPrepared') and s.get('advisorKind')==8)
    rows = demographics['advisorRows']
    assert len(rows)==13 and any(r['Key']=='metric.1' and r['Detail'].startswith('10,000 people') for r in rows)
    time.sleep(.45)
    report = Path(str(output)+'.demographics.png')
    subprocess.run(['import', '-window', str(window), str(report)], check=True, timeout=10)
    checks.append(dict(name='no-cities',rows=rows,sha256=identity.sha(report)))
    driver.key('Escape')
    start = wait(lambda s:not s.get('advisorsOpen') and (s.get('play') or {}).get('CanAct'))
    box = start['worldMap']
    x, y = box['x'] + box['width']/2, box['y'] + box['height']/2
    unit = start['play']['Units'][0]['Unit']
    assert unit['Position'] == {'X': 69, 'Y': 15}
    revision = start['play']['Observation']['Revision']
    step = 64 * start['camera']['Zoom']

    def unchanged():
        time.sleep(.15)
        s = read()
        assert not s['targeting'] and s['play']['Observation']['Revision'] == revision
        assert s['command'] == start['command'] and s['play']['ActiveUnit'] == start['play']['ActiveUnit']

    def press(shift=False):
        key = driver.x.XKeysymToKeycode(driver.display, driver.x.XStringToKeysym(b'Shift_L'))
        if shift: driver.input.XTestFakeKeyEvent(driver.display, key, 1, 0)
        driver.button(1, 1)
        if shift:
            driver.input.XTestFakeKeyEvent(driver.display, key, 0, 0)
            driver.x.XFlush(driver.display)

    driver.move(window, box['x']+box['width']-3, y)
    scrolled = wait(lambda s: s.get('camera', {}).get('X', 0) < start['camera']['X'])
    driver.chord('Control_L', 'e')
    opened = wait(lambda s: s.get('optionsOpen'))
    time.sleep(.55)
    assert read()['camera'] == opened['camera']
    driver.move(window, x, y)
    driver.key('Escape')
    wait(lambda s: not s.get('optionsOpen'))
    unchanged()
    checks.append({'name': 'edge-scroll-modal-stop', 'before': start['camera'], 'after': opened['camera']})
    x += opened['camera']['X'] - start['camera']['X']
    driver.move(window, x-step, y)
    for _ in range(2):
        press()
        driver.button(1, 0)
        time.sleep(.08)
    shown = wait(lambda s: s.get('encyclopediaOpen'))
    assert shown['encyclopediaTopic'] == 'classic:4:13' and shown['cursor'] == {'X': 67, 'Y': 15}
    time.sleep(.45)
    path = Path(str(output) + '.terrain.png')
    subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
    checks.append({'name': 'terrain-double-click', 'topic': shown['encyclopediaTopic'],
                   'target': shown['cursor'], 'sha256': identity.sha(path)})
    driver.key('Escape')
    wait(lambda s: not s.get('encyclopediaOpen'))
    unchanged()

    def book_control(name):
        current = wait(lambda s: ((s.get('encyclopediaControls') or {}).get(name) or {}).get('enabled'))
        driver.click(window, current['encyclopediaControls'][name])

    driver.play_command(window, wait, 'encyclopedia')
    book_control('tree')
    def branches(s):
        return [link for link in s.get('encyclopediaLinks') or [] if link['id'].startswith('encyclopedia.branch.')
                and link.get('bounds') and 0 < link['bounds']['y'] < height-40]
    chart = wait(lambda s: s.get('encyclopediaTree') and branches(s))
    time.sleep(.4)
    chart = read()
    path = Path(str(output) + '.tree.png')
    subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
    link = branches(chart)[0]
    driver.click(window, link['bounds'])
    linked = wait(lambda s: s.get('encyclopediaTree') and s.get('encyclopediaTopic') == link['id'].removeprefix('encyclopedia.branch.'))
    book_control('back')
    wait(lambda s: s.get('encyclopediaTree') and s.get('encyclopediaTopic') == chart['encyclopediaTopic'])
    checks.append({'name': 'tree-explore-back', 'root': chart['encyclopediaTopic'], 'branch': linked['encyclopediaTopic'],
                   'sha256': identity.sha(path)})
    book_control('close')
    wait(lambda s: not s.get('encyclopediaOpen'))
    unchanged()
    time.sleep(.5)
    driver.move(window, x-step, y)
    press()
    driver.button(1, 0)
    time.sleep(.5)
    unchanged()
    checks.append({'name': 'early-release'})
    press()
    driver.move(window, x-step+30, y)
    time.sleep(.5)
    driver.button(1, 0)
    wait(lambda s: s.get('camera') != opened['camera'])
    unchanged()
    checks.append({'name': 'drag-cancels-hold'})
    pan = read()['camera']['X'] - opened['camera']['X']
    x += pan
    driver.move(window, x, y)
    press()
    wait(lambda s: s.get('targeting'))
    driver.button(1, 0)
    driver.move(window, x-step, y)
    armed = wait(lambda s: (s.get('targeting') or {}).get('destination') == {'X': 67, 'Y': 15})
    assert armed['targeting']['preview'] == [unit['Position'], {'X': 67, 'Y': 15}]
    capture = Path(str(output) + '.route.png')
    time.sleep(.25)
    subprocess.run(['import', '-window', str(window), str(capture)], check=True, timeout=10)
    assert subprocess.check_output(['identify', '-format', '%wx%h', str(capture)]).decode() == f'{width}x{height}'
    driver.key('Escape')
    unchanged()
    checks.append({'name': 'hold-preview-cancel', 'target': armed['targeting'], 'sha256': identity.sha(capture)})
    press(True)
    driver.button(1, 0)
    wait(lambda s: s.get('targeting'))
    driver.chord('Control_L', 'e')
    wait(lambda s: s.get('optionsOpen') and not s.get('targeting'))
    driver.key('Escape')
    wait(lambda s: not s.get('optionsOpen'))
    unchanged()
    checks.append({'name': 'modal-cancels-shift-target'})
    press(True)
    driver.button(1, 0)
    wait(lambda s: s.get('targeting'))
    press()
    driver.button(1, 0)
    result = wait(lambda s: not s.get('targeting') and (s.get('lastMovement') or {}).get('Status') == 3)
    order = result['lastMovement']
    assert [e['Name'] for e in order['Committed']].count('unit-orders.completed') == 1
    assert result['play']['Units'][0]['Unit']['Position'] == {'X': 67, 'Y': 15}
    assert not start['turnOptions']['Wait']
    advanced = wait(lambda s: (s.get('play') or {}).get('CanAct') and s['play']['CompletedRounds'] == 1)
    time.sleep(.45)
    settled = read()
    assert settled['lastMovement']['Correlation'] == order['Correlation']
    assert settled['command']['Correlation'] == advanced['command']['Correlation']
    assert settled['play']['Turn'] == start['play']['Turn'] + 1
    assert settled['play']['Units'][0]['Unit']['Position'] == {'X': 67, 'Y': 15}
    checks.append({'name': 'shift-goto', 'state': result, 'order': order})
    checks.append({'name': 'automatic-last-move', 'state': settled})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--overview-width', type=int, choices=[800, 1200])
    parser.add_argument('--editor-case', choices=['civilization', 'knowledge', 'ground', 'objects', 'king', 'parameters', 'folder', 'rules', 'citycheats'], help='Focus --cheat-review on one action family.')
    parser.add_argument('--edit-mnemonics', action='store_true', help='Use bundled Cheat and Editor access keys for the menu leg of --cheat-review.')
    parser.add_argument('--cheat-review', action='store_true', help='Exercise Cheat on a disposable generated game instead of targeting.')
    parser.add_argument('--civilopedia', action='store_true', help='Exercise all seven Civilopedia categories in the gesture run')
    parser.add_argument('--gesture-width', type=int, choices=[800, 1200])
    parser.add_argument('--content', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--modifier-upkeep', action='store_true', help='Verify authored Barracks upkeep in the loaded modifier pilot')
    parser.add_argument('--building-rejections', action='store_true', help='Exercise the authored building rejection in the city UI and command')
    parser.add_argument('--terrain-work', action='store_true', help='Exercise the authored terrain pilot menu, denial and queued completion instead of founding a city')
    parser.add_argument('--gameplay', type=Path, help='Explicit gameplay manifest')
    parser.add_argument('--topology', choices=['flat', 'cylindrical'], default='cylindrical')
    parser.add_argument('--resume', type=Path, help='Diagnose/continue a classic save; this is a resumed segment, not a complete new game')
    parser.add_argument('--rounds', type=int, help='Maximum human/AI rounds (default: 4, or 1000 with --until-end)')
    parser.add_argument('--until-end', action='store_true', help='Require a normal game outcome and retain every settled classic save')
    parser.add_argument('--record-replay', action='store_true', help='Use the optional launcher to record and replay this generated game')
    parser.add_argument('--record-storage-failure', action='store_true', help='Require a failed native save to invalidate recording export')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    parser.add_argument('--lua-human', action='store_true', help='Use the optional launcher for manual play with pure rule hooks')
    args = parser.parse_args()
    if args.edit_mnemonics and not args.cheat_review:
        parser.error('--edit-mnemonics requires --cheat-review')
    if args.editor_case and not args.cheat_review:
        parser.error('--editor-case requires --cheat-review')
    if args.cheat_review and not args.gesture_width:
        parser.error('--cheat-review requires --gesture-width')
    if args.civilopedia and not args.gesture_width:
        parser.error('--civilopedia requires --gesture-width')
    if args.overview_width and (args.gesture_width or args.resume or args.gameplay or args.terrain_work):
        parser.error('Overview checks use the stock seed-99 opening')
    if args.gesture_width and (args.resume or args.terrain_work or args.gameplay or args.topology != 'cylindrical'):
        parser.error('Targeting checks require the stock seed-99 cylindrical opening')
    if args.lua_human and args.record_replay: parser.error('--lua-human and --record-replay are separate launcher modes')
    args.rounds = args.rounds if args.rounds is not None else 1000 if args.until_end else 4
    if args.modifier_upkeep and (not args.gameplay or not args.resume or args.terrain_work or args.until_end):
        parser.error('--modifier-upkeep requires its --gameplay pilot and an authored --resume save')
    if args.building_rejections and (not args.gameplay or args.terrain_work or args.resume or args.until_end):
        parser.error('--building-rejections requires its --gameplay pilot and a new bounded city game')
    if args.terrain_work and (not args.gameplay or args.resume or args.until_end or args.rounds < 4):
        parser.error('--terrain-work requires its --gameplay pilot, at least four rounds, and a new bounded game')
    if args.rounds < 1: parser.error('--rounds must be positive')
    if args.record_storage_failure and not args.record_replay: parser.error('--record-storage-failure requires --record-replay')
    args.output.parent.mkdir(parents=True, exist_ok=True)
    saves = Path(str(args.output) + '.saves')
    if args.until_end: saves.mkdir(exist_ok=False)
    # Only these selected data files are eligible inputs; never enumerate/capture executables.
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    if args.cheat_review and not args.edit_mnemonics:
        leaves.add('menu.txt')
    if args.editor_case == 'rules':
        leaves.update({'debug.txt', 'editorpt.gif', 'icons.gif', 'terrain1.gif', 'terrain2.gif', 'cities.gif', 'units.gif', 'improve.gif'})
    if args.civilopedia:
        leaves.update({'credits.txt', 'mpcredits.txt', 'fcredits.txt', 'scredits.txt'})
        leaves.update({'describe.txt', 'pedia.txt', 'menu.txt', 'units.gif', 'icons.gif', 'improve.gif', 'terrain1.gif', 'terrain2.gif'})
    def selected_content():
        return {str(path.resolve()): identity.sha(path) for path in args.content.iterdir()
                if path.is_file() and path.name.lower() in leaves}
    content = selected_content()
    save_inputs = {str(args.resume.resolve()): identity.sha(args.resume)} if args.resume else {}
    artifacts = {str(path.resolve()): identity.sha(path) for path in Path(args.adapter[-1]).resolve().parent.rglob('*')
                 if path.is_file() and path.suffix != '.pdb'}
    reporting = {str(path.relative_to(identity.ROOT)): identity.sha(path) for path in
                 (identity.ROOT / 'tools/dotnet').glob('*.py')}
    checks = []; decisions = []; ended = False
    with tempfile.TemporaryDirectory(prefix='oc2-generated_input-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); snapshot = root / 'state.json'
        capsule = root / 'game.oc2replay'
        selected_rules, rule_inputs = snapshot_bundle(args.gameplay, root / 'rules') if args.gameplay else (None, {})
        selected_save = root / ('selected' + args.resume.suffix) if args.resume else None
        if selected_save: selected_save.write_bytes(args.resume.read_bytes())
        content_directory = args.content.resolve()
        if args.record_replay or args.edit_mnemonics or args.editor_case in ('folder', 'rules'):
            content_directory = root / 'content'; content_directory.mkdir()
            for source in args.content.iterdir():
                if source.is_file() and source.name.lower() in leaves:
                    (content_directory / source.name).write_bytes(source.read_bytes())
        if args.editor_case in ('folder', 'rules'):
            parent = content_directory / 'SCENARIO'
            parent.mkdir()
            (parent / 'TAKEN').write_bytes(b'preserve')
        if args.record_replay:
            (root / 'storage').mkdir()
            # Authored opaque existing saves exercise actual F04 backup rotation/case lookup.
            for name, value in [('re_auto.sav', b'previous current save'), ('Re_Auto2.SAV', b'previous backup save')]:
                (root / 'storage' / name).write_bytes(value)
        recording = ['--script', str(identity.ROOT / 'examples/automation/next-production.lua'), '--record', str(capsule)] if args.record_replay else []
        command = [*args.adapter, *(['--human'] if args.lua_human else []), *recording, *(['--game', 'new'] if args.resume else ['--game', 'generated', '--classic-content', str(content_directory),
                   '--seed', '99', '--world-size', '0', '--opponents', '2', '--barbarians', '0', '--topology', args.topology, *(['--leader', 'Replay'] if args.record_replay else [])]),
                   *(['--gameplay', str(selected_rules)] if selected_rules and not args.resume else []),
                   '--storage-directory', str(root / 'storage'), '--observe', str(snapshot), '--renderer-settings', str(root / 'renderer.json')]
        save_path = root / 'storage' / ('Loaded.SAV' if args.resume else 'Generated.SAV')
        process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT)
        driver = X11(); window = None
        try:
            def read():
                try: return json.loads(snapshot.read_text())
                except (FileNotFoundError, json.JSONDecodeError): return {}

            def wait(test, seconds=45):
                deadline = time.monotonic() + seconds
                while time.monotonic() < deadline:
                    if process.poll() is not None: raise RuntimeError('Desktop exited: ' + str(process.returncode))
                    state = read()
                    if test(state): return state
                    time.sleep(.03)
                raise RuntimeError('Generated desktop timeout: ' + json.dumps(read()))

            state = wait(lambda s: s.get('kind') == 'new-game-setup' if args.resume
                         else (s.get('play') or {}).get('CanAct') and s.get('mapDrawn'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned desktop window')
            driver.wait_placement(window)
            subprocess.run(['import', '-window', str(window), str(args.output) + '.map.png'], check=True, timeout=10)

            def click(name, group='controls'):
                if group == 'controls' and driver.play_surface(window, read, wait, name): return
                previous = None; since = time.monotonic()
                def stable(state):
                    nonlocal previous, since
                    box = state.get(group, {}).get(name)
                    if box != previous: previous = box; since = time.monotonic()
                    return box and box.get('enabled') and box['height'] > 0 and time.monotonic() - since > .12
                state = wait(stable)
                driver.click(window, state[group][name])

            def type_text(text):
                for char in text:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char == ':': driver.chord('Shift_L', 'semicolon')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '=': 'equal', '-': 'minus', '/': 'slash'}.get(char, char))

            def enter(box, value):
                driver.click(window, box); driver.chord('Control_L', 'a'); type_text(value)

            def command_id(state): return ((state.get('command') or {}).get('Correlation') or {}).get('Command')

            def send(text):
                state = read(); previous = command_id(state)
                if not state.get('controls', {}).get('input'):
                    if not state.get('controls', {}).get('console'):
                        click('tools')
                        state = wait(lambda s: s.get('controls',{}).get('console'))
                    if not state.get('controls', {}).get('input'): click('console')
                    state = wait(lambda s: s.get('controls', {}).get('input'))
                click('input')  # Wait for the expanded tools panel to finish layout.
                driver.chord('Control_L', 'a'); type_text(text); driver.key('Return')
                return wait(lambda s: command_id(s) != previous)

            def spec(state): return ((state.get('command') or {}).get('Interaction') or {}).get('Spec')

            def reply(state, value=None):
                prompt = spec(state)
                if prompt is None: raise RuntimeError('Missing decision')
                selected = value if value is not None else prompt.get('DefaultChoice')
                if selected is None: selected = prompt['Choices'][0]
                interaction = state['command']['Interaction']['Id']
                current = wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') == interaction
                               and (s.get('choices', {}).get(str(selected)) or {}).get('height', 0) > 0)
                decisions.append({'turn': state['play']['Turn'], 'interaction': interaction, 'spec': prompt, 'reply': selected})
                if args.until_end and prompt['Prompt'].startswith(('Scheduled retirement', 'Civilization score', 'Hall of Fame')):
                    capture = Path(str(args.output) + f'.ending-{len(decisions):03d}.png')
                    time.sleep(.15)
                    subprocess.run(['import', '-window', str(window), str(capture)], check=True, timeout=10)
                    decisions[-1]['capture'] = {'path': str(capture), 'sha256': identity.sha(capture)}

                driver.click(window, current['choices'][str(selected)])
                wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != interaction)

            if args.gesture_width:
                height = resize_play(driver, window, args.gesture_width)
                if args.cheat_review:
                    from desktop_cheat import check_mode
                    check_mode(driver, window, wait, read, args, checks, process.pid, root)
                    if args.editor_case in ('folder', 'rules'):
                        assert (parent / 'TAKEN').read_bytes() == b'preserve'
                        scn = parent / 'DESKTOP' / 'DESKTOP.SCN'
                        assert scn.stat().st_size > 1000
                        checks.append(dict(name='saved-scenario', mode=read()['editMode'], scn=identity.sha(scn)))
                if args.civilopedia:
                    check_book(driver, window, wait, read, args, checks)
                    from desktop_credits import check_credits

                    def credit_capture(name):
                        time.sleep(0.25)
                        path = Path(str(args.output) + "." + name + ".png")
                        subprocess.run(["import", "-window", str(window), str(path)], check=True, timeout=10)
                        checks.append(dict(name=name, sha256=identity.sha(path)))

                    checks.append(dict(name="about", pages=check_credits(driver, window, wait, credit_capture, installed=True)))
                if not args.cheat_review:
                    check_targeting(driver, window, wait, read, args.gesture_width, height, args.output, checks)
                state = read()
            elif args.resume:
                driver.advanced_setup(wait, click)
                for name, value in [('directory', str(content_directory)), ('load-path', str(selected_save)), ('seed', '99'),
                                    *([('gameplay-path', str(selected_rules))] if selected_rules else [])]:
                    enter(read()['controls'][name], value)
                click('load')
                state = wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mapDrawn'))
                checks.append({'name': 'resumed-human-entry', 'state': state})
                click('console'); wait(lambda s: s.get('controls', {}).get('input') is not None)
            else:
                if not state['play']['Civilization'] or not state['play']['RulerTitle']:
                    raise RuntimeError('Installed civilization names were not resolved')
                checks.append({'name': 'generated-human-entry', 'state': state})
                if args.overview_width:
                    check_overview(driver, window, wait, read, args, checks)
                click('console')
                state = wait(lambda s: s.get('controls', {}).get('input') is not None)
                settler = next(unit['Unit'] for unit in state['play']['Units'] if unit['Unit']['Type']['Value'] == 0)
                if args.terrain_work:
                    work_options = {option['Id']: option for option in state['terrainWork']['Options']}
                    assert work_options[4]['Rejection'] is None
                    expected_gate = 'airbase-gate' if selected_rules and json.loads(selected_rules.read_bytes()).get('hooks') else 'advance.refrigeration'
                    assert work_options[10]['Rejection']['RuleIdentity'] == expected_gate
                    send(f"unit.work unit={settler['Slot']['Value']}:{settler['Token']['Value']} job=10")
                    state = wait(lambda s: (s.get('command') or {}).get('Status') == 5)
                    assert state['message'] == work_options[10]['Message']
                    checks.append({'name': 'configured-terrain-denial', 'state': state})
                    driver.click(window, {**state['controls']['console'], 'height': 44})
                    wait(lambda s: s['controls']['console']['height'] < 80)
                    state = driver.play_command(window, wait, 'work.4', open_only=True)
                    assert state['commandState']['work.4']['enabled'] and not state['commandState']['work.10']['enabled']
                    subprocess.run(['import', '-window', str(window), str(args.output) + '.work-menu.png'], check=True, timeout=10)
                    click('work.4')
                    state = wait(lambda s: (s.get('command') or {}).get('Status') == 3 and s['play']['Units'][0]['Unit']['Orders'] == 4)
                    checks.append({'name': 'custom-terrain-menu-command', 'state': state})
                    click('console')
                    wait(lambda s: s.get('controls', {}).get('input') is not None)
                else:
                    send(f"city.found unit={settler['Slot']['Value']}:{settler['Token']['Value']}")
                    state = wait(lambda s: spec(s) and spec(s).get('TextInput')
                                 and (s.get('textInput') or {}).get('width', 0) > 0)
                    enter(state['textInput'], 'Native City')
                    reply(state, spec(state)['TextInput']['SubmitChoice'])
                    state = wait(lambda s: spec(s) and spec(s).get('CityReport')
                                 and (s.get('choices', {}).get('0') or {}).get('width', 0) > 0)
                    if spec(state)['CityReport']['Name'] != 'Native City': raise RuntimeError('Founding name was not retained')
                    checks.append({'name': 'retained-city-information', 'state': state})
                    subprocess.run(['import', '-window', str(window), str(args.output) + '.png'], check=True, timeout=10)
                    reply(state, 0)
                    # F04 may exhaust the last settler and open the next research decision.
                    state = wait(lambda s: (s.get('play') or {}).get('CanAct') or spec(s))
                    if spec(state):
                        assert state['play']['CompletedRounds']==1 and state['prompt'].startswith('Choose the next advance')
                        reply(state)
                        state = wait(lambda s: (s.get('play') or {}).get('CanAct'))
            custom = state['rules']['custom'] or bool(args.resume and args.resume.suffix.lower() == '.oc2save')
            extension = '.oc2save' if custom else '.SAV'
            save_path = root / 'storage' / (('Single-' if custom else '') + ('Loaded' if args.resume else 'Generated') + extension)
            if selected_rules:
                expected = json.loads(selected_rules.read_bytes())
                if state['rules']['id'] != expected['id'] or state['rules']['custom'] != (expected['mode'] == 'custom'):
                    raise RuntimeError('Desktop did not install the selected rule identity')
            checks.append({'name': 'selected-rule-identity', 'rules': state['rules']})
            if args.lua_human:
                assert state['automation'] is None
                checks.append({'name': 'manual-play-without-player-script'})
            # City cheats already prepare and open a city through the map before disbanding it.
            if state["cities"]["Records"] and args.editor_case != "citycheats":
                city = state['cities']['Records'][0]
                send(f"city.prepare city={city['Slot']['Value']}:{city['Token']['Value']}")
                state = wait(lambda s: s.get('city') and (s.get('play') or {}).get('CanAct'))
                checks.append({'name': 'explicit-city-preparation', 'state': state})
            if args.modifier_upkeep:
                report = state['city']['City']
                barracks = next(facility for facility in report['Facilities'] if facility['Item'] == 2)
                assert barracks['Upkeep'] == 6, barracks
                checks.append({'name': 'configured-barracks-upkeep', 'state': state})
                click('city.manage')
                wait(lambda s: s.get('cityOpen') and (s.get('cityControls', {}).get('production-tab') or {}).get('height', 0) > 0)
                click('production-tab', 'cityControls')
                subprocess.run(['import', '-window', str(window), str(args.output) + '.modifier-upkeep.png'], check=True, timeout=10)
                click('close', 'cityControls')
                wait(lambda s: not s.get('cityOpen'))
            if args.building_rejections:
                rejected = next(option for option in state['productionChoices']['Unavailable'] if option['Id'] == -2)
                assert rejected['Rejection']['RuleIdentity'] == 'advance.radio'
                send(f"city.production city={city['Slot']['Value']}:{city['Token']['Value']} type=-2")
                state = wait(lambda s: (s.get('command') or {}).get('Status') == 5)
                assert state['message'] == rejected['Message']
                checks.append({'name': 'configured-building-command-denial', 'state': state})
                click('city.manage')
                wait(lambda s: s.get('cityOpen') and (s.get('cityControls', {}).get('production-tab') or {}).get('height', 0) > 0)
                click('production-tab', 'cityControls')
                click('unavailable', 'cityControls')
                wait(lambda s: s['cityControls']['unavailable']['height'] > 100)
                subprocess.run(['import', '-window', str(window), str(args.output) + '.building-rejections.png'], check=True, timeout=10)
                checks.append({'name': 'configured-building-menu-reasons', 'state': read()})
                click('close', 'cityControls')
                wait(lambda s: not s.get('cityOpen'))
            def save_turn(label):
                click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                path = save_path
                target = saves / (label + extension); target.write_bytes(path.read_bytes())
                return {'path': str(target), 'sha256': identity.sha(target), 'bytes': target.stat().st_size}

            if args.until_end:
                checks.append({'name': 'initial-settled-save', **save_turn('initial')})
                if read().get('controls', {}).get('desk.close'): click('desk.close')
            for turn in range(args.rounds):
                before = read()['play']['CompletedRounds']
                if args.editor_case in ("objects", "citycheats"):
                    # Skip the surviving settlers after founding and city edits.
                    if read()["mode"] == "View":
                        driver.key("v")
                        wait(lambda s: s["mode"] != "View")
                    if read()["controls"].get("desk.close"):
                        click("desk.close")
                        wait(lambda s: not s["controls"].get("desk.close"))
                    for _ in range(2 if args.editor_case == "objects" else 1):
                        settled = wait(lambda s: s["play"]["CanAct"] and s["play"]["ActiveUnit"])
                        driver.key("space")
                        wait(lambda s: s["play"]["ActiveUnit"] != settled["play"]["ActiveUnit"])
                    if (read()["controls"].get("end") or {}).get("enabled"):
                        click("end")
                elif args.cheat_review:
                    click("end")
                elif args.gesture_width and turn == 0:
                    # F04 has already finished the first round after the accepted final move.
                    assert before == 1
                    before = 0
                elif args.until_end:
                    previous = command_id(read()); click('end')
                    wait(lambda s: command_id(s) != previous)
                else: send('turn.end')
                deadline = time.monotonic() + 120
                while time.monotonic() < deadline:
                    if process.poll() is not None: raise RuntimeError('Desktop exited during round')
                    state = read()
                    if (state.get('command') or {}).get('Status') == 5:
                        raise RuntimeError('Generated game command failed: ' + str(state.get('message')))
                    if state['play']['Stopped']:
                        handled = any(e['Name'] == 'game.outcome.handled' for e in state['command'].get('Committed', []))
                        if not args.until_end or not handled: raise RuntimeError('Game stopped without a handled normal outcome')
                        ended = True; break
                    if state['play']['CanAct'] and state['play']['CompletedRounds'] > before: break
                    if spec(state): reply(state)
                    time.sleep(.03)
                else: raise RuntimeError('Generated round did not complete')
                check = {'name': f'human-ai-round-{turn + 1}', 'state': state}
                if args.until_end: check['save'] = save_turn(f'round-{turn + 1:04d}')
                checks.append(check)
                if args.until_end:
                    Path(str(args.output) + '.progress.json').write_text(json.dumps({'checks': checks, 'decisions': decisions}, indent=2) + '\n')
                    if (turn + 1) % 25 == 0 or ended:
                        print(f"Completed {turn + 1} human/AI rounds; year {state['play']['Year']}; ended={ended}", flush=True)
                if ended: break
            if args.terrain_work:
                option = next(row for row in state['terrainWork']['Options'] if row['Id'] == 4)
                assert option['Rejection']['Code'] == 'cannot_improve'
                assert state['play']['Units'][0]['Unit']['Orders'] == -1 and not state['cities']['Records']
                checks.append({'name': 'queued-fortress-completed', 'state': state})
            if args.until_end and not ended: raise RuntimeError('Round limit reached before a supported outcome')
            if args.until_end and not args.resume:
                headings = [d['spec']['Prompt'].split('\n')[0] for d in decisions]
                for required in ('Power history', 'Civilization score', 'Civilization rating', 'Hall of Fame'):
                    if required not in headings: raise RuntimeError('Missing ending report: ' + required)
                hall = root / 'storage' / 'HALLFAME.DAT'
                retained_hall = Path(str(args.output) + '.HALLFAME.DAT'); retained_hall.write_bytes(hall.read_bytes())
                checks.append({'name': 'normal-ending-reports', 'headings': headings[-6:], 'hallSha256': identity.sha(retained_hall), 'state': read()})

            click('save')
            state = wait(lambda s: s.get('message', '').startswith('Saved to '))
            saved = save_path
            if not saved.is_file() or saved.stat().st_size < 1000: raise RuntimeError('No actual settled save')
            if custom:
                saved_rules = continuation_identity(saved.read_bytes())
                if selected_rules and json.loads(selected_rules.read_bytes()).get('hooks'):
                    assert saved_rules['Format'] == 'openciv2-game-rules/2' and saved_rules['HookBindingsSha256'] and saved_rules['HookProviderSha256']
                if saved_rules['GameplaySha256'] != state['rules']['gameplay'] or saved_rules['BehaviorSha256'] != state['rules']['behavior']:
                    raise RuntimeError('Saved rule identity differs from the active owner')
            checks.append({'name': 'settled-rule-save' if custom else 'settled-classic-save', 'sha256': identity.sha(saved), 'bytes': saved.stat().st_size})
            Path(str(args.output) + extension).write_bytes(saved.read_bytes())
            build = json.loads(Path(str(snapshot) + '.identity.json').read_text())
            compiled = validate(build, desktop_automation=args.record_replay or args.lua_human)
            if args.record_storage_failure:
                saved.unlink(); saved.mkdir()
                click('save'); wait(lambda s: s.get('message') == 'Could not save the game.')
                checks.append({'name': 'native-save-failure-retained'})
            driver.close_window(window)
            exit_code = process.wait(timeout=10)
            if exit_code != (2 if args.record_storage_failure else 0): raise RuntimeError('Unexpected desktop exit: ' + str(exit_code))
            checks.append({'name': 'native-close', 'exitCode': exit_code})
            if args.record_storage_failure:
                if capsule.exists(): raise RuntimeError('Storage failure produced a successful recording')
                if 'Storage changed, failed or exceeded replay limits' not in Path(str(args.output) + '.log').read_text():
                    raise RuntimeError('Missing storage recording failure diagnostic')
                checks.append({'name': 'failed-storage-invalidates-export'})
            elif args.record_replay:
                expected = Path(str(args.output) + extension).read_bytes()
                retained = Path(str(args.output) + '.oc2replay'); retained.write_bytes(capsule.read_bytes())
                # Both original input roots become unavailable. Replay may not recreate them.
                (root / 'storage').rename(root / 'original-storage')
                content_directory.rename(root / 'original-content')
                if selected_rules: selected_rules.parent.rename(root / 'original-rules')
                if selected_save: selected_save.rename(root / 'original-save')
                replayed = root / ('replayed' + extension)
                subprocess.run([*args.adapter, '--replay', str(retained), '--output', str(replayed)], check=True, stdout=log, stderr=subprocess.STDOUT, timeout=120)
                if replayed.read_bytes() != expected: raise RuntimeError('Replayed save differs from native manual save')
                if (root / 'storage').exists() or content_directory.exists(): raise RuntimeError('Replay touched an original input path')
                if selected_rules and selected_rules.exists() or selected_save and selected_save.exists(): raise RuntimeError('Replay accessed original rule/save paths')
                Path(str(args.output) + '.replayed' + extension).write_bytes(replayed.read_bytes())
                checks.append({'name': 'native-record-replay-save-equality', 'capsuleSha256': identity.sha(retained), 'saveSha256': identity.sha(replayed)})

            if selected_content() != content or any(identity.sha(Path(p)) != h for p, h in {**save_inputs, **rule_inputs}.items()):
                raise RuntimeError('Selected content changed during run')
            if any(identity.sha(Path(path)) != digest for path, digest in artifacts.items()) or any(
                    identity.sha(identity.ROOT / path) != digest for path, digest in reporting.items()):
                raise RuntimeError('Invoked artifacts or reporting sources changed during run')
            report = {'format': 'openciv2-generated-desktop/1', 'topology': args.topology, 'checks': checks, 'recordReplay': args.record_replay,
                      'identity': build, 'compiledSources': compiled, 'contentInputs': content,
                      'saveInputs': save_inputs, 'ruleInputs': rule_inputs, 'scope': 'resumed-segment' if args.resume else 'new-game', 'maximumRounds': args.rounds, 'requireOutcome': args.until_end, 'ended': ended, 'decisions': decisions,
                      'selectedContentLeaves': sorted(leaves), 'command': command,
                      'reportingSources': reporting, 'invokedArtifacts': artifacts}
            args.output.write_text(json.dumps(report, indent=2) + '\n')
            print(f'{len(checks)} generated desktop input checks passed ({args.topology}).')
        except BaseException:
            Path(str(args.output) + '.failure.json').write_text(json.dumps({'state': read(), 'checks': checks, 'decisions': decisions,
                'identity': json.loads(Path(str(snapshot) + '.identity.json').read_text()) if Path(str(snapshot) + '.identity.json').exists() else None,
                'contentInputs': content, 'saveInputs': save_inputs, 'command': command, 'reportingSources': reporting, 'invokedArtifacts': artifacts}, indent=2) + '\n')
            if process.poll() is None and window is not None:
                subprocess.run(['import', '-window', str(window), str(args.output) + '.failure.png'], timeout=10)
            raise
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
