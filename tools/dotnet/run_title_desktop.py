#!/usr/bin/env python3
"""Exercise M5a title/setup on an isolated X11 display. Retain captures for visual review."""
import argparse
import ctypes
import hashlib
import json
import os
from pathlib import Path
import subprocess
import time

from run_application_native import X11


def exercise_view(driver, window, wait, capture, root, phase, start):
    path = 'single-player.menu/classic.VIEW/'
    events = []

    def check(command, route, condition):
        state = wait(condition)
        assert state['play']['Units'] == start['play']['Units']
        events.append(dict(command=command, route=route, camera=state['camera'], cursor=state['cursor'],
                           mode=state['mode'], terrain=state['terrainOnly'], grid=state['gridShown']))
        return state

    def centered(s):
        camera, tile, bounds = s['camera'], s['cursor'], s['worldMap']
        return abs(camera['X'] + 32*camera['Zoom']*tile['X'] - bounds['width']/2) <= 1 and (
            abs(camera['Y'] + 16*camera['Zoom']*tile['Y'] - bounds['height']/2) <= 1)

    assert start['mode'] == 'MoveUnits'
    for route in ('key', 'menu', 'mnemonic'):
        def issue(command, shortcut, mnemonic):
            if route == 'menu':
                driver.play_command(window, wait, path+command)
            elif route == 'mnemonic':
                driver.chord('Alt_L','v')
                wait(lambda s:s['menu'][path+command][0]['open'])
                driver.key(mnemonic)
            elif '+' in shortcut:
                driver.chord(*shortcut.split('+'))
            else:
                driver.key(shortcut)

        issue('302', 'v', 'v')
        view = check('302', route, lambda s:s.get('mode')=='View')
        driver.key('Right')
        wait(lambda s:s['cursor']!=view['cursor'])
        issue('340', 'c', 'c')
        check('340', route, centered)
        issue('301', 'v', 'm')
        move = check('301', route, lambda s:s.get('mode')=='MoveUnits' and centered(s))
        active = next(r['Unit'] for r in move['play']['Units'] if r['Unit']['Slot']==move['play']['ActiveUnit']['Slot'])
        assert move['cursor']==active['Position']
        box=move['worldMap']
        x,y=box['x']+box['width']/2,box['y']+box['height']/2
        driver.move(window,x,y)
        driver.button(1,1)
        driver.move(window,x+48,y)
        driver.button(1,0)
        wait(lambda s:not centered(s))
        issue('340','c','c')
        check('340',route,centered)
        for command, shortcut, mnemonic, zoom in [
                ('321','Shift_L+z','s',1), ('310','z','i',1.25), ('311','x','o',1),
                ('320','Control_L+z','x',3), ('322','Shift_L+x','e',.625),
                ('324','Control_L+x','n',.25), ('321','Shift_L+z','s',1)]:
            issue(command,shortcut,mnemonic)
            check(command,route,lambda s:abs(s['camera']['Zoom']-zoom)<.001 and (command!='321' or centered(s)))
            if route=='key' and command in ('320','322','324'):
                capture('zoom-'+command)
        for grid in (not start['gridShown'],start['gridShown']):
            issue('327','Control_L+g','g')
            check('327',route,lambda s:s['gridShown']==grid and s['menu'][path+'327'][-1]['marked']==grid)
            events[-1]['preferences'] = hashlib.sha256((root/'storage'/'CIV2.DAT').read_bytes()).hexdigest()
            if grid:
                capture('grid-'+route)
        assert events[-1]['preferences']!=events[-2]['preferences']
        issue('330','t','t')
        held=check('330',route,lambda s:s['terrainOnly'] and not s['worldMap']['enabled'])
        capture('terrain-'+route)
        driver.key('Right')
        driver.key('F1')
        time.sleep(.25)
        still=wait(lambda s:s['terrainOnly'])
        assert not still.get('advisorsOpen') and still['cursor']==held['cursor']
        if route=='menu':
            driver.click(window,still['controls']['terrain.close'])
        else:
            driver.key('Escape')
        ordinary=wait(lambda s:not s['terrainOnly'] and s['worldMap']['enabled'])
        assert ordinary['camera']==held['camera'] and ordinary['play']['Units']==start['play']['Units']
        capture('restored-'+route)
        if route!='key':
            driver.click(window,ordinary['controls']['tools'])
            wait(lambda s:s.get('log') is not None)
            issue('328',None,'a')
            check('328',route,lambda s:not s['menu'][path+'328'][0]['open'] and s.get('log') is None and centered(s))
    (root/f'{phase}-view.json').write_text(json.dumps(events,indent=2)+'\n')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--opening-scale', type=float, choices=(1, 1.5), default=1)
    parser.add_argument('--ministers', action='store_true', help='Compare Foreign Minister and Revolution routes in a new bundled game.')
    parser.add_argument('--credits', action='store_true', help='Review About and each credit roll in a separate report run.')
    parser.add_argument('--extended', action='store_true', help='Continue --tutorial for 30 rounds on a generated start with land for road work.')
    parser.add_argument('--tutorial', action='store_true', help='Follow the first move through founding and first production advice.')
    parser.add_argument('--view', action='store_true', help='Exercise map commands at the --reports size.')
    parser.add_argument('--reports', type=int, choices=(800, 1200), help='Run a focused bundled report and menu pass at the selected width.')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--assets', type=Path, required=True)
    parser.add_argument('--fonts', type=Path, required=True)
    parser.add_argument('desktop', nargs='+')
    parser.add_argument('--seat-save', type=Path, help='Hotseat-Loaded.oc2save from bundled-resume with the synthetic seat password.')
    parser.add_argument('--departure', choices=('exit', 'quit', 'retire', 'close', 'single'))
    parser.add_argument('--opening', choices=('key', 'click', 'finish', 'invalid', 'absent'))
    parser.add_argument('--world', choices=('selected', 'random'))
    args = parser.parse_args()
    if args.ministers and (not args.reports or args.departure or args.world or args.opening or args.view or args.tutorial or args.credits):
        parser.error('--ministers requires a separate --reports run')
    if args.credits and (not args.reports or args.departure or args.world or args.opening or args.view or args.tutorial):
        parser.error('--credits requires a separate --reports run')
    if args.extended and not args.tutorial:
        parser.error('--extended requires --tutorial')
    if args.tutorial and (not args.reports or args.departure or args.world or args.opening or args.view):
        parser.error('--tutorial requires a separate --reports run')
    if args.world and (not args.reports or args.departure or args.opening):
        parser.error('--world requires --reports and an independent launch')
    if args.opening and (not args.reports or args.departure):
        parser.error('--opening requires --reports and a separate run from --departure')
    if args.departure and not (args.reports and (args.departure == 'single' or args.seat_save)):
        parser.error('--departure needs --seat-save and --reports')
    root = args.output
    root.mkdir(parents=True, exist_ok=False)
    store = root / 'storage'
    config = store / 'settings/graphics.oc2data'
    if args.opening_scale != 1 and args.opening != 'absent':
        parser.error('--opening-scale requires --opening absent')
    driver = X11()
    driver.x.XResizeWindow.argtypes = [ctypes.c_void_p, ctypes.c_ulong, ctypes.c_uint, ctypes.c_uint]
    captures = {}

    def launch(phase, width, height):
        if args.opening_scale != 1:
            width, height = round(width * args.opening_scale), round(height * args.opening_scale)
        observation = root / (phase + '.json')
        extra = []
        if args.opening:
            installation = root / 'art'
            video = installation / 'Video' / 'Opening.Avi'
            video.parent.mkdir(parents=True)
            (installation / "RULES.TXT").write_text("@UNITS\n")
            if args.opening == 'invalid':
                video.write_bytes(b'bad AVI')
            elif args.opening != 'absent':
                # Independent moving test pattern with an embedded tone.
                subprocess.run(['ffmpeg', '-loglevel', 'error', '-f', 'lavfi', '-i',
                                'testsrc=size=320x200:rate=12', '-f', 'lavfi', '-i', 'sine=frequency=440',
                                '-t', '4', '-c:v', 'rawvideo', '-pix_fmt', 'bgr24', '-c:a', 'pcm_s16le',
                                str(video)], check=True)
            extra = ['--installation-art', str(installation), '--assets', str(args.assets), '--fonts', str(args.fonts)]
        process = subprocess.Popen([*args.desktop, *extra, '--storage-directory', str(store), '--game', 'new',
                                    '--map-renderer', 'cpu', '--observe', str(observation)],
                                   env=dict(os.environ, AVALONIA_GLOBAL_SCALE_FACTOR=str(args.opening_scale))
                                   if args.opening_scale != 1 else None)

        def wait(test):
            deadline = time.monotonic() + 90
            state = {}
            while time.monotonic() < deadline:
                if process.poll() is not None:
                    raise RuntimeError(f'Desktop exited with {process.returncode}')
                time.sleep(.08)
                try:
                    state = json.loads(observation.read_text())
                except (FileNotFoundError, json.JSONDecodeError):
                    continue
                if test(state): return state
            raise TimeoutError(str(state)[:300])

        def control(name):
            return wait(lambda s: (s.get('controls', {}).get(name) or {}).get('height', 0) > 0)['controls'][name]

        def click(name):
            control(name)
            time.sleep(.2)
            box = control(name)
            if args.opening_scale != 1:
                box = {**box, **{k: round(box[k] * args.opening_scale) for k in ('x', 'y', 'width', 'height')}}
            assert 0 <= box['x'] <= width - box['width'] and 0 <= box['y'] <= height - box['height'], (name, box)
            driver.click(window, box)

        def enter(name, text):
            click(name)
            driver.chord('Control_L', 'a')
            for char in text:
                if char == '_': driver.chord('Shift_L', 'minus')
                elif char.isupper(): driver.chord('Shift_L', char.lower())
                else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

        def capture(name, *, popup=False):
            time.sleep(.6)
            path = root / f'{phase}-{name}.png'
            target = driver.window_for(process.pid, excluding=window, visible=True) if popup else window
            assert target
            subprocess.run(['import', '-window', str(target), str(path)], check=True)
            size = subprocess.check_output(['identify', '-format', '%wx%h', str(path)]).decode()
            if not popup: assert size == f'{width}x{height}', size
            captures[path.name] = hashlib.sha256(path.read_bytes()).hexdigest()
            print(path.name, flush=True)

        def close_game(player):
            for cancel in (True, False):
                driver.request_close(window)
                dialog = wait(lambda s: s.get('prompt') == 'Quit this game?' and (s.get('choices') or {}).get('1'))
                capture('close-cancel' if cancel else 'close-accept')
                assert dialog['play']['Ruler'] == player
                if cancel:
                    driver.key('Return')
                    back = wait(lambda s: not s.get('prompt') and (s.get('play') or {}).get('CanAct'))
                    assert back['play']['Ruler'] == player
                    continue
                driver.click(window, dialog['choices']['1'])
                if args.departure == 'single':
                    wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'])
                    capture('back-to-title')
                else:
                    handoff = wait(lambda s: 'Hammurabi' in (s.get('handoff') or ''))
                    assert not handoff['play'] and not handoff['mapDrawn'] and not handoff['command']
                    capture('next-seat')
                    driver.request_close(window)
                    wait(lambda s: driver.exit_prompt(window))
                    capture('application-exit', popup=True)
                    driver.key('Escape')
                    wait(lambda s: not driver.exit_prompt(window) and s.get('handoff') == handoff['handoff'])
                driver.close_window(window)
                assert process.wait(timeout=10) == 0

        def question(name):
            return wait(lambda s: (s.get('prompt') or {}).get('Id') == name and
                        (s.get('controls', {}).get('accept') or {}).get('height', 0) > 0)

        try:
            if args.opening:
                wait(lambda s: s.get('kind') == 'new-game-setup')
            else:
                control('start')
            window = driver.window_for(process.pid)
            driver.wait_placement(window)
            driver.x.XResizeWindow(driver.display, window, width, height)
            driver.x.XFlush(driver.display)
            if args.opening:
                if args.opening == 'invalid':
                    wait(lambda s: s.get('openingResult') == 'unavailable')
                    capture('unavailable')
                    click('home')
                elif args.opening != 'absent':
                    wait(lambda s: s.get('openingFrames', 0) and s['opening'])
                    capture('movie')
                    if args.opening == 'key':
                        driver.key('Return')
                    elif args.opening == 'click':
                        driver.move(window, width // 2, height // 2)
                        driver.button(1, 1)
                        driver.button(1, 0)
                    result = wait(lambda s: not s.get('opening'))
                    assert result['openingResult'] == ('completed' if args.opening == 'finish' else 'skipped')
                    assert result['openingFrames'] == 48 if args.opening == 'finish' else 0 < result['openingFrames'] < 48
                capture('title')
                title = wait(lambda s: (s.get('controls') or {}).get('start'))
                assert not title['prompt'] and not title['busy'] and not title['opening']
                if args.opening == 'absent':
                    assert title['openingResult'] is None and title['openingFrames'] == 0
                capture('ready')
                driver.key('Return')
                question('size')
                click('cancel-setup')
                control('start')
                click('start')
                question('size')
                capture('reentered')
                click('cancel-setup')
                control('quit')
                click('quit')
                assert process.wait(timeout=10) == 0
                return
            capture('title')
            for key in ('start', 'custom', 'map', 'play-scenario', 'load-game', 'local', 'settings', 'tools', 'quit'):
                assert control(key)['enabled']
            click('local')
            for key in ('hotseat-new','hotseat-custom','hotseat-map','hotseat-scenario','hotseat-load','home'):
                assert control(key)['enabled']
            capture('multiplayer')
            if args.departure and args.departure != "single":
                save = root / 'resume.oc2save'
                save.write_bytes(args.seat_save.read_bytes())
                click('hotseat-load')
                enter('load-path', str(save.resolve()))
                click('load')

                def reveal_seat():
                    for _ in range(10):
                        state = wait(lambda s: s.get('kind') == 'hotseat' and (
                            (s.get('handoffControls') or {}).get('continue') or
                            (s.get('play') or {}).get('CanAct') or s.get('choices')))
                        if state.get('handoff'):
                            assert not state.get('play') and not state['mapDrawn']
                            controls = state['handoffControls']
                            if controls.get('password'):
                                driver.click(window, controls['password'])
                                secret = 'SecondFixture' if 'Hammurabi' in state['handoff'] else 'BundledFixture'
                                for char in secret:
                                    if char.isupper(): driver.chord('Shift_L', char.lower())
                                    else: driver.key(char)
                            driver.click(window, controls['continue'])
                            wait(lambda s: (s.get('handoff'), s.get('handoffText')) != (state['handoff'], state['handoffText']))
                        elif state.get('choices'):
                            assert list(state['choices']) == ['0'], state['prompt']
                            driver.click(window, state['choices']['0'])
                            wait(lambda s: s.get('prompt') != state['prompt'])
                        else:
                            return state
                    else:
                        raise RuntimeError('Could not reach the active seat')

                state = reveal_seat()
                player = state['play']['Ruler']
                if args.departure == 'exit':
                    path = 'single-player.menu/classic.KINGDOM/205'
                    assert not state['commandState']['throne']['enabled']
                    driver.chord('Shift_L', 'h')
                    time.sleep(.35)
                    assert not wait(lambda s: s.get('play')).get('throneOpen')
                    menu = driver.play_command(window, wait, path, open_only=True)
                    assert not menu['menu'][path][-1]['enabled']
                    capture('seat-no-throne', popup=True)
                    driver.key('Escape')
                    returned = wait(lambda s: not s['menu'][path][0]['open'])
                    assert not returned.get('throneOpen') and returned['play']['Ruler'] == player
                if args.departure == 'close':
                    close_game(player)
                    return
                key, code = {'exit': ('h', '1f2'), 'quit': ('q', '1f1'), 'retire': ('r', '1f0')}[args.departure]
                for route in ('shortcut', 'mnemonic', 'menu'):
                    if route == 'menu':
                        driver.play_command(window, wait, 'single-player.menu/classic.GAME/' + code)
                    elif route == 'mnemonic':
                        driver.chord('Alt_L', 'g')
                        time.sleep(.3)
                        driver.key(key)
                    else:
                        driver.chord('Control_L', key)
                    if key == 'h':
                        actions = wait(lambda s: (s.get('optionFields') or {}).get('hotseat.confirm'))['optionFields']
                        accept = actions['hotseat.confirm']['box']
                    else:
                        dialog = wait(lambda s: (s.get('choices') or {}).get('1'))
                        assert dialog['prompt'] == ('Quit this game?' if key == 'q' else 'Retire from this game?')
                        accept = dialog['choices']['1']
                    capture(args.departure + '-' + route)
                    if route != 'menu':
                        driver.key('Return' if route == 'shortcut' else 'Escape')
                        back = wait(lambda s: not s.get('prompt') and not s.get('optionsOpen') and (s.get('play') or {}).get('CanAct'))
                        unchanged = ('LocalPlayer', 'Turn', 'Units', 'Gold', 'Government', 'Research')
                        assert back['play']['Ruler'] == player and all(back['play'][k] == state['play'][k] for k in unchanged)
                        continue
                    driver.click(window, accept)
                    if key == 'h':
                        assert process.wait(timeout=10) == 0
                    else:
                        if key == 'r':
                            for title in ('Power history', 'Civilization score', 'Civilization rating', 'Hall of Fame'):
                                report = wait(lambda s: (s.get('prompt') or '').startswith(title) and (s.get('choices') or {}).get('0'))
                                capture(title.replace(' ', '-'))
                                driver.click(window, report['choices']['0'])
                        departed = wait(lambda s: s.get('handoff') and 'Hammurabi' in s['handoff'])
                        capture('after-departure')
                        assert not departed.get('play') and not departed.get('mapDrawn') and not departed.get('command')
                        assert player == 'Caesar'
                        if key == 'q':
                            last = reveal_seat()
                            assert last['play']['Ruler'] == 'Hammurabi'
                            driver.chord('Control_L', 'q')
                            confirm = wait(lambda s: s.get('prompt') == 'Quit this game?' and (s.get('choices') or {}).get('1'))
                            capture('last-player')
                            driver.click(window, confirm['choices']['1'])
                            wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'])
                            capture('last-left')
                return
            click('home')
            control('start')
            if phase == 'preview':
                click('settings')
                click('graphics')
                click('accept')
                capture('missing')
                assert not config.exists()
                enter('assets', str(args.assets))
                enter('fonts', str(args.fonts))
                click('accept')
                wait(lambda s: config.exists() and (s.get('controls', {}).get('accept') or {}).get('enabled'))
                capture('verified')
                click('home')
                click('home')
                driver.advanced_setup(wait, click)
                capture('advanced')
                enter('directory', str(root / 'missing'))
                click('start')
                wait(lambda s: 'Could not start' in s.get('message', ''))
                capture('failed')
                click('home')
                control('start')
                return
            if phase == 'recovery':
                click('settings')
                click('graphics')
                capture('unavailable')
                return

            # Keyboard-only entry, cancellation, then mouse entry.
            driver.key('Return')
            question('size')
            time.sleep(.4)
            driver.key('Escape')
            control('custom')
            click('custom')
            question('size')
            time.sleep(.4)
            driver.key('End')
            if args.world:
                capture('presets')
            click('accept')
            question('custom-size')
            enter('width', '19')
            click('accept')
            wait(lambda s: 'outside' in (s.get('prompt') or {}).get('Description', ''))
            capture('invalid-size')
            if args.world:
                defaults = {f['Id']: f['Value'] for f in question('custom-size')['prompt']['Fields']}
                assert defaults == {'width': '50', 'height': '80'}
                enter('width', '45')
                enter('height', '60')
                capture('corrected-size')
                click('accept')
                summary = ['45 × 60']
                for part, label in [('LandMass', 'Land mass'), ('LandForm', 'Land form'),
                                    ('Climate', 'Climate'), ('Temperature', 'Temperature'), ('Age', 'Age')]:
                    screen = question('parameter.' + part)
                    assert 'back' not in screen['controls']
                    prompt = screen['prompt']
                    assert all(value in prompt['Description'] for value in summary)
                    old = prompt['Selected']
                    index = (old + 1) % 3 if args.world == 'selected' else 3
                    assert prompt['Options'][3]['Label'] == 'Random'
                    driver.select_setup_option(click, prompt, index)
                    wait(lambda s: s.get('selectedRow') == index)
                    if part == 'Climate':
                        driver.key('Home' if index else 'End')
                        wait(lambda s: s.get('selectedRow') != index)
                        driver.select_setup_option(click, prompt, index)
                        wait(lambda s: s.get('selectedRow') == index)
                    capture(part)
                    summary.append(label + ' — ' + prompt['Options'][index]['Label'])
                    click('accept')
                difficulty = question('difficulty')['prompt']
                assert all(value in difficulty['Description'] for value in summary)
                capture('world-summary')
                for name, index in [('difficulty', 1), ('opponents', 4), ('barbarians', 0), ('rules', 0),
                                    ('gender', 0), ('tribe', 0), ('names', None), ('style', 1), ('introduction', None)]:
                    prompt = question(name)['prompt']
                    if index is not None:
                        driver.select_setup_option(click, prompt, index)
                        wait(lambda s: s.get('selectedRow') == index)
                    click('accept')
                settled = wait(lambda s: s.get('ready') and s.get('mapDrawn') and s.get('overview'))
                overview = settled['overview']
                assert (overview['Width'], overview['Height']) == (90, 60)
                capture('generated')
                (root / (phase + '-world.json')).write_text(json.dumps(dict(summary=summary, overview=overview), indent=2) + '\n')
                driver.close_window(window)
                assert process.wait(timeout=10) == 0
                return
            click('back')
            for name in ('size', 'parameter.LandMass', 'parameter.LandForm', 'parameter.Climate',
                         'parameter.Temperature', 'parameter.Age', 'difficulty', 'opponents',
                         'barbarians', 'rules', 'gender', 'tribe', 'names', 'style', 'introduction'):
                state = question(name)
                if name in ('style', 'parameter.Age'):
                    driver.select_setup_option(click, state['prompt'], 2)
                if name == 'tribe': driver.key('Down')
                if name in ('size', 'parameter.Climate', 'parameter.Age', 'tribe', 'style', 'introduction'):
                    capture(name)
                click('accept')
            wait(lambda s: s.get('ready') and s.get('mapDrawn'))
            capture('first-turn')
            if args.reports:
                # P05 expected IDs and P07 preparation kinds, independent of the emitted controls.
                destinations=[('501','F1',0,'s'),('502','F2',3,'d'),('504','F4',1,'a'),('505','F5',5,'t'),
                              ('506','F6',6,'v'),('508','Ctrl+D',9,'u'),('601','F7',7,'w'),('602','F8',2,'t'),('605','F11',8,'d')]
                visits=[]
                acknowledged=set()
                while True:
                    state=wait(lambda s:(s.get('play') or {}).get('CanAct') or
                        (s.get('choices',{}).get('0') or {}).get('height',0)>0 and s.get('prompt') not in acknowledged)
                    if state['play']['CanAct']: break
                    assert state['prompt'].startswith(('Select one of your units','Historian report')) and list(state['choices'])==['0']
                    acknowledged.add(state['prompt'])
                    capture('opening-'+str(len(acknowledged)))
                    if state['prompt'].startswith('Select one of your units'):
                        question = state['command']
                        driver.click(window, state['dialogHelp'])
                        guide = wait(lambda s: s.get('encyclopediaSelection'))
                        page = guide['encyclopediaSelection']
                        assert page['Kind'] == 3 and page['RuleSlot'] == 0
                        capture('first-move-help')
                        driver.key('Escape')
                        state = wait(lambda s: not s.get('encyclopediaOpen') and s.get('focusedReply') == 0)
                        assert state['command'] == question
                        capture('first-move-return')
                    driver.click(window,state['choices']['0'])
                assert not state.get('prompt')
                if args.ministers:
                    routes = []
                    for group, heading, code, letter in (("KINGDOM", "k", "220", "r"), ("ADVISORS", "a", "503", "f")):
                        path = "single-player.menu/classic." + group + "/" + code
                        for route in ("pointer", "access", "direct"):
                            if route == "pointer":
                                driver.play_command(window, wait, path)
                            elif route == "access":
                                driver.chord("Alt_L", heading)
                                wait(lambda s: s["menu"][path][0]["open"])
                                driver.key(letter)
                            elif code == "220":
                                driver.chord("Shift_L", "r")
                            else:
                                driver.key("F3")
                            opened = wait(lambda s: s.get("prompt") and s.get("choices") and s.get("focusedReply") is not None)
                            capture(code + "-" + route)
                            if code == "220":
                                question = opened["governmentDecision"]
                                assert question["Keep"] == opened["focusedReply"] == 1
                                assert question["Current"] == state["play"]["Government"]["Name"]
                            else:
                                assert opened["foreignHelp"] and opened["focusedReply"] == 0
                                assert set(opened["choices"]) == {"0", "-1"}
                                assert "No known foreign civilizations" in opened["prompt"]
                            decision = dict(prompt=opened["prompt"], choices=sorted(opened["choices"]),
                                            focus=opened["focusedReply"], caption=opened["dialogCaption"])
                            if route != "pointer":
                                assert decision == routes[-1]["decision"]
                            driver.key("Escape")
                            resumed = wait(lambda s: not s.get("prompt") and s.get("mapFocused"))
                            assert resumed["play"]["ActiveUnit"] == state["play"]["ActiveUnit"]
                            assert resumed["play"]["Government"] == state["play"]["Government"]
                            assert resumed["play"]["Turn"] == state["play"]["Turn"]
                            routes.append(dict(code=code, route=route, decision=decision, actor=resumed["play"]["ActiveUnit"],
                                               government=resumed["play"]["Government"], turn=resumed["play"]["Turn"]))
                    (root / f"{phase}-ministers.json").write_text(json.dumps(routes, indent=2) + "\n")
                    return
                if args.credits:
                    from desktop_credits import check_credits
                    visits = []
                    for code, key, category in (("901", "a", 0), ("903", "i", 1), ("905", "w", 2),
                                                ("907", "u", 3), ("909", "g", 5), ("90b", "t", 4), ("90d", "c", 6)):
                        path = "single-player.menu/classic.PEDIA/" + code
                        for route in ("pointer", "access"):
                            if route == "pointer":
                                driver.play_command(window, wait, path)
                            else:
                                driver.chord("Alt_L", "p")
                                wait(lambda s: s["menu"][path][0]["open"])
                                driver.key(key)
                            book = wait(lambda s: s.get("encyclopediaOpen") and s.get("encyclopediaSelection"))
                            page = book["encyclopediaSelection"]
                            assert page["Kind"] == page["category"] == category and page["selected"] >= 0, page
                            if route == "access":
                                assert visits[-1]["page"] == page
                                capture("book-" + code)
                            visits.append(dict(code=code, key=key, route=route, page=page))
                            driver.key("Escape")
                            after = wait(lambda s: not s.get("encyclopediaOpen") and s.get("mapFocused"))
                            assert after["play"]["Observation"] == state["play"]["Observation"]
                            assert after.get("command") == state.get("command")
                    (root / f"{phase}-articles.json").write_text(json.dumps(visits, indent=2) + "\n")
                    pages = check_credits(driver, window, wait, capture, installed=False)
                    (root/f'{phase}-credits.json').write_text(json.dumps(pages, indent=2)+'\n')
                    return
                if args.tutorial:
                    def guide_visible(s):
                        return ((s.get('tutorialGuide') or {}).get('dismiss') or {}).get('height', 0) > 0

                    time.sleep(.3)
                    state = wait(lambda s: (s.get('play') or {}).get('CanAct'))
                    if guide_visible(state):
                        capture('settler')
                        driver.click(window, state['tutorialGuide']['dismiss'])
                        wait(lambda s: not s.get('tutorialGuide'))
                    driver.key('b')
                    question = wait(lambda s: s.get('textInput') and (s.get('choices', {}).get('0') or {}).get('height', 0) > 0)
                    capture('naming')
                    driver.click(window, question['choices']['0'])
                    review = wait(lambda s: not s.get('textInput') and (s.get('choices', {}).get('0') or {}).get('height', 0) > 0)
                    capture('founded')
                    driver.click(window, review['choices']['0'])
                    # A one-settler start can advance to research immediately.
                    settled = wait(lambda s: guide_visible(s) or s.get('researchGuide') and s.get('focusedReply') is not None)
                    if settled.get('researchGuide'):
                        capture('first-research')
                        advance = settled['focusedReply']
                        assert 0 <= advance < 100
                        driver.click(window, settled['choices'][str(advance)])
                        settled = wait(guide_visible)
                    tip = settled['tutorialGuide']
                    assert tip['subject']['Kind'] == 2 and tip['subject']['Slot'] == 3, tip
                    capture('production-tip')
                    driver.click(window, tip['help'])
                    article = wait(lambda s: s.get('encyclopediaSelection'))
                    page = article['encyclopediaSelection']
                    assert page['Kind'] == 1 and page['RuleSlot'] == 3
                    capture('production-granary')
                    driver.key('Escape')
                    restored = wait(lambda s: not s.get('encyclopediaOpen') and guide_visible(s))
                    assert restored['play'] == settled['play'] and restored['tutorialGuide']['Sequence'] == tip['Sequence']
                    driver.click(window, restored['tutorialGuide']['dismiss'])
                    wait(lambda s: (s.get('tutorialGuide') or {}).get('Sequence') != tip['Sequence'] and s['play']['CanAct'])
                    capture('production-return')
                    if args.extended:
                        from desktop_opening import exercise
                        exercise(driver, window, wait, capture, root, phase)
                    return
                if args.departure == 'single':
                    close_game(state['play']['Ruler'])
                    return
                chat='single-player.menu/classic.ADVISORS/507'
                assert not state['menu'][chat][-1]['enabled']
                blocked=driver.play_command(window,wait,chat,open_only=True)
                box=blocked['menu'][chat][-1]['bounds']
                assert not box['enabled']
                capture('chat-menu',popup=True)
                driver.move(window,box['x']+box['width']/2,box['y']+box['height']/2)
                driver.button(1,1)
                driver.button(1,0)
                wait(lambda s:s['menu'][chat][0]['open'] and not s.get('prompt'))
                driver.key('Escape')
                wait(lambda s:not s['menu'][chat][0]['open'])
                driver.chord('Alt_L','a')
                wait(lambda s:s['menu'][chat][0]['open'])
                driver.key('c')
                time.sleep(.35)
                denied = wait(lambda s:s.get("menu"))
                assert not denied.get('prompt') and denied.get('command') == state.get('command')
                assert not denied['menu'][chat][-1]['enabled']
                assert denied['menu'][chat][0]['open']
                capture('chat-access-denied',popup=True)
                driver.key('Escape')
                wait(lambda s:not s['menu'][chat][0]['open'] and s.get('mapFocused'))
                driver.chord('Control_L','c')
                capture('chat-denied')
                checked=wait(lambda s:(s.get('play') or {}).get('CanAct'))
                assert not checked.get('prompt') and checked.get('command')==state.get('command')
                assert checked['play']['Observation']==state['play']['Observation']
                graphics='single-player.menu/classic.GAME/102'
                def settings():
                    return wait(lambda s:len(s.get('optionFields') or {})>=8)['optionFields']
                def values():
                    options=settings()
                    return [options['options.field.'+str(i)]['value'] for i in range(6)]
                def change():
                    for i in range(6):
                        key='options.field.'+str(i)
                        field=settings()[key]
                        driver.click(window,field['box'])
                        wait(lambda s:s['optionFields'][key]['value']!=field['value'])
                def dismiss(button):
                    driver.click(window,settings()['options.'+button]['box'])
                    wait(lambda s:not s.get('optionsOpen') and s['play']['CanAct'])
                driver.chord('Control_L','p')
                original=values()
                capture('graphics')
                change()
                dismiss('cancel')
                driver.play_command(window,wait,graphics)
                assert values()==original
                change()
                capture('changed')
                dismiss('apply')
                driver.chord('Alt_L','g')
                wait(lambda s:s['menu'][graphics][0]['open'])
                driver.key('g')
                assert values()==[not flag for flag in original]
                change()
                dismiss('apply')
                driver.chord('Control_L','p')
                assert values()==original
                dismiss('cancel')
                if args.view:
                    exercise_view(driver, window, wait, capture, root, phase, state)
                    return
                for group, item in [('GAME','101'),('KINGDOM','201'),('VIEW','310'),('ORDERS','490'),
                                    ('ADVISORS','501'),('WORLD','601'),('CHEAT','701'),('EDITOR','801'),('PEDIA','901')]:
                    path=f'single-player.menu/classic.{group}/{item}'
                    opened=driver.play_command(window,wait,path,open_only=True)
                    capture('menu-'+group.lower(),popup=True)
                    driver.click(window,opened['menu'][path][0]['bounds'])
                    state=wait(lambda s:not s['menu'][path][0]['open'])
                    assert state['play']['CanAct']
                driver.chord('Alt_L','g')
                wait(lambda s:s['menu']['single-player.menu/classic.GAME/106'][0]['open'])
                driver.key('u')
                wait(lambda s:s.get('playlist'))
                capture('music-mnemonic')
                driver.key('Escape')
                wait(lambda s:not s.get('optionsOpen') and (s.get('play') or {}).get('CanAct'))
                driver.play_command(window,wait,'single-player.menu/classic.GAME/106')
                music = wait(lambda s:s.get('playlist'))['playlist']
                assert len(music['tracks']) > 1
                revision = state['play']['Observation']['Revision']
                wait(lambda s:(s.get('playlist') or {}).get('focus') in ('ListBox','ListBoxItem'))
                capture('music-initial')
                driver.key('End')
                capture('music-last')
                driver.key('Return')
                chosen = wait(lambda s:(s.get('playlist') or {}).get('selected') == music['tracks'][-1])
                capture('music')
                driver.key('Tab')
                driver.key('Tab')
                driver.key('space')
                wait(lambda s:(s.get('playlist') or {}).get('enabled') is False)
                capture('music-stop')
                driver.key('space')
                wait(lambda s:(s.get('playlist') or {}).get('enabled') is True)
                driver.key('Escape')
                state=wait(lambda s:not s.get('optionsOpen') and (s.get('play') or {}).get('CanAct'))
                assert not state.get('playlist') and state['play']['Observation']['Revision']==revision
                (root/f'{phase}-music.json').write_text(json.dumps(dict(initial=music,chosen=chosen['playlist'],stopped=True,resumed=True,revision=revision),indent=2)+'\n')
                for command,key,kind,mnemonic in destinations:
                    section='ADVISORS' if command[0]=='5' else 'WORLD'
                    path=f'single-player.menu/classic.{section}/{command}'
                    for route in ('menu','key','mnemonic'):
                        before=(state.get('command') or {}).get('Correlation')
                        if route=='menu':
                            driver.play_command(window,wait,path)
                        elif route=='mnemonic':
                            driver.chord('Alt_L','a' if section=='ADVISORS' else 'w')
                            wait(lambda s:((s.get('menu') or {}).get(path) or [{}])[0].get('open'))
                            driver.key(mnemonic)
                        elif key=='Ctrl+D':
                            driver.chord('Control_L','d')
                        else:
                            driver.key(key)
                        report=wait(lambda s:s.get('advisorPrepared'))
                        assert report['advisorKind']==kind and report['command']['Correlation']!=before
                        if route=='menu':
                            capture('report-'+command)
                        visits.append(dict(command=command,route=route,key=key,mnemonic=mnemonic,kind=kind,rows=len(report['advisorRows'])))
                        driver.key('Escape')
                        state=wait(lambda s:not s.get('advisorsOpen') and (s.get('play') or {}).get('CanAct'))
                        assert not state['advisorRows']
                (root/f'{phase}-routes.json').write_text(json.dumps(visits,indent=2)+'\n')
        except Exception:
            if process.poll() is None and 'window' in locals():
                capture('failure')
            raise
        finally:
            if process.poll() is None: process.terminate()
            process.wait(timeout=15)

    if args.reports:
        config.parent.mkdir(parents=True)
        config.write_text(json.dumps([str(args.assets.resolve()), str(args.fonts.resolve())]))
        if args.reports == 800:
            launch('small', 800, 600)
        else:
            launch('normal', 1200, 850)
    else:
        launch('preview', 800, 600)
        launch('small', 800, 600)
        launch('normal', 1200, 850)
        config.write_text(json.dumps([str((root / 'moved').resolve()), str(args.fonts.resolve())]))
        launch('recovery', 800, 600)
    (root / 'captures.json').write_text(json.dumps(captures, indent=2) + '\n')


if __name__ == '__main__':
    main()
