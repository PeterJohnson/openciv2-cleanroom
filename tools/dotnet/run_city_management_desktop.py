#!/usr/bin/env python3
"""Exercise P06 owned-city controls through isolated X11 input and full-session loading.

The input save and enlarged city fixture are authored integration inputs, not
independent original-game evidence. Run only under run_xvfb.py.
"""
import argparse
import ctypes
import os
import json
from pathlib import Path
import subprocess
import tempfile
import time

from run_application_native import X11
from run_application import validate
import write_identity as identity


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--content', type=Path, required=True)
    parser.add_argument('--save', type=Path, required=True)
    parser.add_argument('--probe', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--assets', type=Path)
    parser.add_argument('--fonts', type=Path)
    parser.add_argument('--previews', action='store_true')
    parser.add_argument('--domestic',action='store_true')
    parser.add_argument('--revolution', action='store_true')
    parser.add_argument('--rates', action='store_true')
    parser.add_argument('--reports', action='store_true')
    parser.add_argument('--council', action='store_true')
    parser.add_argument('--scale', type=float, choices=[1, 1.5], default=1)
    parser.add_argument('--width', type=int, choices=[800, 1200], default=1200)
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    inputs = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    inputs[str(args.save.resolve())] = identity.sha(args.save)
    artifacts = {str(p.resolve()): identity.sha(p) for parent in [Path(args.adapter[-1]).resolve().parent, args.probe.resolve().parent]
                 for p in parent.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p.relative_to(identity.ROOT)): identity.sha(p) for p in (identity.ROOT / 'tools/dotnet').glob('*.py')}
    if bool(args.assets) != bool(args.fonts): parser.error('Specify both --assets and --fonts')
    if args.assets:
        for path in [args.assets / 'package.json', args.assets / 'data/atlas-hd.pack',
                     args.fonts / 'LICENSE', *(args.fonts / 'ttf').glob('*.ttf')]:
            inputs[str(path.resolve())] = identity.sha(path)
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-city-input-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); observation = root / 'state.json'; fixture = root / 'city.SAV'
        fixture_command = ['dotnet', str(args.probe), '--desktop-city-management', str(args.save), str(fixture)]
        subprocess.run(fixture_command, check=True, stdout=log, stderr=subprocess.STDOUT)
        fixture_hash = identity.sha(fixture)
        command = [*args.adapter, '--observe', str(observation), '--storage-directory', str(root / 'storage'),
                   '--renderer-settings', str(root / 'renderer.json')]
        if args.assets: command.extend(['--assets', str(args.assets), '--fonts', str(args.fonts), '--map-renderer', 'cpu'])
        environment = dict(os.environ, AVALONIA_GLOBAL_SCALE_FACTOR=str(args.scale))
        process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT, env=environment)
        driver = X11()
        try:
            def read():
                try: return json.loads(observation.read_text())
                except (FileNotFoundError, json.JSONDecodeError): return {}

            def wait(test, seconds=45):
                deadline = time.monotonic() + seconds
                while time.monotonic() < deadline:
                    if process.poll() is not None: raise RuntimeError('Desktop exited: ' + str(process.returncode))
                    state = read()
                    if test(state): return state
                    time.sleep(.03)
                raise RuntimeError('City desktop timeout; see failure.json')

            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned desktop window')
            driver.wait_placement(window)
            height = 600 if args.width == 800 else 850
            driver.x.XResizeWindow.argtypes = [ctypes.c_void_p, ctypes.c_ulong, ctypes.c_uint, ctypes.c_uint]
            pixels = round(args.width * args.scale), round(height * args.scale)
            driver.x.XResizeWindow(driver.display, window, *pixels)
            driver.x.XFlush(driver.display)
            time.sleep(.7)

            def capture(label):
                time.sleep(.35)
                path = Path(f'{args.output}.{label}.png')
                subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
                size = subprocess.check_output(['identify', '-format', '%wx%h', str(path)]).decode()
                assert size == f'{pixels[0]}x{pixels[1]}'
                checks.append({'name': label, 'size': size, 'scale': args.scale, 'sha256': identity.sha(path)})

            def click(name, group='controls'):
                previous = None; since = time.monotonic()
                def stable(state):
                    nonlocal previous, since
                    box = ((state.get('savePicker') or {}).get('controls') or {}).get(name) if group == 'save' else state.get(group, {}).get(name)
                    if box != previous: previous = box; since = time.monotonic()
                    return box and box.get('enabled') and box['height'] > 0 and time.monotonic() - since > .12
                state = wait(stable)
                box = dict(state['savePicker']['controls'][name] if group == 'save' else state[group][name])
                for key in ('x', 'y', 'width', 'height'): box[key] *= args.scale
                driver.click(window, box)

            def enter(name, value, group='controls'):
                if name in ('directory', 'seed', 'load-path', 'gameplay-path'): driver.advanced_setup(wait, click)
                click(name, group); driver.chord('Control_L', 'a')
                for char in value:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

            def report(state): return (state.get('city') or {}).get('City') or {}
            def ready(state):
                return state.get('cityOpen') and (state.get('play') or {}).get('CanAct') and (state.get('cityControls', {}).get('refresh') or {}).get('enabled') and (state.get('cityControls', {}).get('refresh') or {}).get('height', 0) > 0
            def spec(state): return ((state.get('command') or {}).get('Interaction') or {}).get('Spec')
            def reply(value): click(str(value), 'choices')
            def city_click(name):
                previous = (read().get('command') or {}).get('Correlation')
                click(name, 'cityControls')
                if name not in {'close', 'workers', 'production-tab', 'information'}:
                    wait(lambda s: (s.get('command') or {}).get('Correlation') != previous)

            def checked(name, predicate):
                state = wait(lambda s: ready(s) and predicate(s)); checks.append({'name': name, 'state': state}); return state

            if args.scale != 1: capture('title')
            enter('directory', str(args.content.resolve())); enter('load-path', str(fixture.resolve())); click('load')
            state = wait(lambda s: s.get('ready') and (s.get('play') or {}).get('CanAct'))
            state = wait(lambda s: s.get('mapDrawn') and (s.get('worldMap') or {}).get('width',0) > 0)
            surface = state['worldMap']
            assert surface['width'] > args.width * .64 and surface['height'] > height * .78
            assert not {'move.0', 'city.manage', 'city.found', 'save', 'work-menu'} & state['controls'].keys()
            capture('map')
            checks.append({'name': 'map-dominates-turn-screen', 'map': surface})
            if args.revolution:
                path=next(p for p in state['menu'] if p.endswith('/220'))
                for route in ('menu','shortcut'):
                    if route=='menu':
                        driver.play_command(window,wait,path,args.scale)
                    else:
                        driver.chord('Shift_L','r')
                    offered=wait(lambda s:s.get('governmentDecision'))
                    capture('revolution-'+route)
                    assert offered['governmentDecision']['Keep']==1
                    assert offered['governmentDecision']['Current']==state['play']['Government']['Name']
                    driver.key('Escape' if route=='menu' else 'Return')
                    resumed=wait(lambda s:not s.get('prompt') and s['play']['CanAct'])
                    assert resumed['play']['Government']==state['play']['Government']
                    checks.append(dict(name='revolution-'+route+'-kept',government=resumed['play']['Government']))
            if args.rates:
                def rate(menu, name):
                    item=wait(lambda s:(s.get('rateDraft') or {}).get('Menu')==menu)
                    capture(name)
                    item=read()
                    for box in item['choices'].values():
                        assert box['height'] and box['y']>=0 and box['y']+box['height']<=height,(name,box)
                    draft=item['rateDraft']['Draft']
                    assert sum(draft['Selected'].values())==10
                    assert max(draft['Selected'].values())<=draft['Cap']
                    checks.append(dict(name=name,draft=item['rateDraft']))
                    return draft

                original=state['play']['Rates']
                driver.chord('Shift_L','t')
                initial=rate(0,'rates')
                assert dict(initial['Selected'],Maximum=initial['Cap'])==original
                for i,held in enumerate(('Tax','Science','Luxury')):
                    reply(5)
                    rate(5,'hold-'+held)
                    reply(i+1)
                    fixed=rate(0,'locked-'+held)
                    assert fixed['Holds'][held]==1
                    adjust=2+(i+1)%3
                    reply(adjust)
                    rate(adjust,'options-'+held)
                    assert list(map(int,read()['choices']))==list(range(fixed['Cap']+1))
                    reply(fixed['Cap'])
                    changed=rate(0,'balanced-'+held)
                    assert changed['Selected'][held]==fixed['Selected'][held]
                driver.key('Escape')
                cancelled=wait(lambda s:not s.get('prompt') and s['play']['CanAct'])
                assert cancelled['play']['Rates']==original and cancelled['play']['Gold']==state['play']['Gold']
                path=next(p for p in cancelled['menu'] if p.endswith('/201'))
                driver.play_command(window,wait,path,args.scale)
                rate(0,'reopened')
                reply(5)
                wait(lambda s:(s.get('rateDraft') or {}).get('Menu')==5)
                reply(0)
                wait(lambda s:(s.get('rateDraft') or {}).get('Menu')==0)
                reply(2)
                rate(2,'tax-percent')
                reply(initial['Cap'] if original['Tax']!=initial['Cap'] else 0)
                final=rate(0,'preview')
                forecast=read()['rateDraft']['Report']['Preview']
                reply(1)
                applied=wait(lambda s:not s.get('prompt') and s['play']['CanAct'])
                assert applied['play']['Rates']==dict(final['Selected'],Maximum=final['Cap'])!=original
                assert sum(e['Name']=='civilization.rates' for e in applied['command']['Committed'])==1
                driver.key('F5')
                trade=wait(lambda s:s.get('treasury'))['treasury']
                capture('fiscal-report')
                # V02 previews the stored trade in the loaded fixture. Accepting a change
                # recalculates the city under C03 before F5 reads the updated fields.
                assert forecast==dict(Tax=1,Science=1,Upkeep=2),forecast
                assert trade==dict(Tax=2,Science=3,Upkeep=2),trade
                checks.append(dict(name='applied',values=applied['play']['Rates'],report=trade))
                driver.key('Escape')
                wait(lambda s:not s.get('advisorsOpen'))
                driver.chord('Alt_L','k')
                wait(lambda s:s['menu'][path][0]['open'])
                driver.key('t')
                assert rate(0,'recalculated')['Selected']==final['Selected']
                assert read()['rateDraft']['Report']['Preview']==trade
                driver.key('Escape')
                wait(lambda s:not s.get('prompt'))
            if args.previews:
                def menu(command,shift=True):
                    path = next(name for name in read()['menu'] if name.endswith('/'+command))
                    state = driver.play_command(window,wait,path,args.scale,open_only=True)
                    box = state['menu'][path][-1]['bounds']
                    assert box['enabled'],path
                    driver.move(window,args.scale*(box['x']+box['width']/2),args.scale*(box['y']+box['height']/2))
                    key = driver.x.XKeysymToKeycode(driver.display,driver.x.XStringToKeysym(b'Shift_L'))
                    if shift:
                        driver.input.XTestFakeKeyEvent(driver.display,key,1,0)
                        driver.x.XFlush(driver.display)
                        time.sleep(.12)
                    try:
                        driver.button(1,1)
                        driver.button(1,0)
                    finally:
                        if shift:
                            time.sleep(.15)
                            driver.input.XTestFakeKeyEvent(driver.display,key,0,0)
                            driver.x.XFlush(driver.display)

                def back():
                    wait(lambda s: not s.get('prompt') and not s.get('editorOpen') and not s.get('optionsOpen')
                         and not s.get('wonderContinue') and (s.get('play') or {}).get('CanAct'))
                menu('602')
                wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==2)
                capture('ordinary')
                driver.key('Escape')
                wait(lambda s:not s.get('advisorsOpen') and (s.get('play') or {}).get('CanAct'))
                menu('701',False)
                click('confirm','editorControls')
                wait(lambda s:not (s.get('editorControls',{}).get('confirm') or {}).get('height'))
                click('close','editorControls')
                back()
                baseline=read()['play']
                for command,kind in [('602',0),('603',3),('605',2),('606',1)]:
                    menu(command)
                    step=wait(lambda s:spec(s) and spec(s).get('Ending') is not None)
                    assert spec(step)['Ending']==kind and step['play']['Turn']==state['play']['Turn']
                    if command in ('605','606'):
                        assert ('Japanese spaceship' if command=='605' else 'Roman spaceship') in step['prompt']
                    if command=='603':
                        assert 'No recorded conquests' in step['prompt']
                    capture('preview-'+command)
                    checks.append(dict(name='selector-'+command,ending=kind,prompt=step['prompt'][:180]))
                    reply(0)
                    back()
                menu('601')
                wait(lambda s:(s.get('wonderChoice') or {}).get('height'))
                capture('chooser')
                driver.key('Escape')
                back()
                menu('601')
                wait(lambda s:(s.get('wonderChoice') or {}).get('height'))
                driver.click(window,read()['wonderChoice'])
                wait(lambda s:s.get('wonderPlaying')==0)
                capture('movie')
                driver.click(window,read()['wonderContinue'])
                back()
                after=read()['play']
                for field in ['Turn','ActiveUnit','Units','Gold']:
                    assert baseline[field]==after[field],field
                checks.append(dict(name='unchanged-turn-units-gold'))
                menu('500')
                meeting=wait(lambda s:(s.get('prompt') or '').startswith('High Council'))
                capture('shift-council')
                assert 'council.preview.show' in (read().get('councilControls') or {})
                click('council.preview.show','councilControls')
                capture('opinion-preview')
                assert read()['command']==meeting['command']
                click('council.preview.reset','councilControls')
                reply(5 if len(meeting['choices'])==6 else 0)
                back()
            if args.reports:
                for key,kind,name in [('F7',7,'wonders'),('F8',2,'rankings'),('F11',8,'demographics')]:
                    driver.key(key)
                    shown = wait(lambda s: s.get('advisorPrepared') and s.get('advisorKind')==kind)
                    rows = shown['advisorRows']
                    if kind==2:
                        assert 1<=len(rows)<=5 and [r['Rank'] for r in rows]==list(range(1,len(rows)+1))
                    if kind==8:
                        assert len(rows)==13 and len({r['Key'] for r in rows})==13
                    checks.append(dict(name=key,rows=rows))
                    capture(name)
                    driver.key('Escape')
                    wait(lambda s: not s.get('advisorsOpen') and not s.get('advisorRows') and (s.get('play') or {}).get('CanAct'))
                capture('reports-closed')
            if args.council:
                driver.chord('Alt_L', 'a')
                wait(lambda s: s['menu']['single-player.menu/classic.ADVISORS/500'][0]['open'])
                driver.key('h')
                meeting = wait(lambda s: (s.get('prompt') or '').startswith('High Council'))
                capture('council-mnemonic')
                reply(5 if len(meeting['choices']) == 6 else 0)
                wait(lambda s: not s.get('prompt') and (s.get('play') or {}).get('CanAct'))
                driver.play_command(window, wait, 'single-player.menu/classic.ADVISORS/500', args.scale)
                meeting = wait(lambda s: (s.get('prompt') or '').startswith('High Council'))
                capture('council')
                continued = False
                if len(meeting['choices']) == 6:
                    for i in (1, 2, 3, 4, 0):
                        previous = meeting['command']['Interaction']['Id']
                        reply(i)
                        meeting = wait(lambda s: (s.get('prompt') or '').startswith('High Council') and
                                       s['command']['Interaction']['Id'] != previous)
                        capture('speaker-' + str(i))
                        meeting = read()
                        if not continued and 'council.next' in (meeting.get('councilControls') or {}):
                            initial = meeting['councilPage']
                            click('council.next', 'councilControls')
                            advanced = wait(lambda s: (s.get('councilPage') or {}).get('Chapter') == 1)
                            assert advanced['command'] == meeting['command']
                            capture('next-speaker')
                            click('council.replay', 'councilControls')
                            replayed = wait(lambda s: s.get('councilPage') == initial)
                            assert replayed['command'] == meeting['command']
                            checks.append(dict(name='preview-replay', initial=initial, next=advanced['councilPage']))
                            continued = True
                    assert continued
                    reply(5)
                else:
                    reply(0)
                back = wait(lambda s: not s.get('prompt') and (s.get('play') or {}).get('CanAct'))
                assert back['play']['Turn'] == state['play']['Turn']
                checks.append(dict(name='council-return', state=back))
                shift = driver.x.XKeysymToKeycode(driver.display, driver.x.XStringToKeysym(b'Shift_L'))
                driver.input.XTestFakeKeyEvent(driver.display, shift, 1, 0)
                try:
                    driver.chord('Control_L', 't')
                finally:
                    driver.input.XTestFakeKeyEvent(driver.display, shift, 0, 0)
                    driver.x.XFlush(driver.display)
                reopened = wait(lambda s: (s.get('prompt') or '').startswith('High Council'))
                reply(5 if len(reopened['choices']) == 6 else 0)
                wait(lambda s: not s.get('prompt') and (s.get('play') or {}).get('CanAct'))
                checks.append({'name': 'ordinary-ctrl-shift-t'})
                driver.chord('Shift_L', 'h')
                wait(lambda s: s.get('throneOpen'))
                capture('throne')
                driver.key('Escape')
                wait(lambda s: not s.get('throneOpen'))
                checks.append({'name': 'throne-shift-h-return'})
                for route in ('menu', 'mnemonic'):
                    if route == 'menu':
                        driver.play_command(window, wait, 'single-player.menu/classic.KINGDOM/205', args.scale)
                    else:
                        driver.chord('Alt_L','k'); time.sleep(.3); driver.key('h')
                    room = wait(lambda s: s.get('throneOpen'))['throneRoom']
                    capture('throne-' + route)
                    driver.key('Escape')
                    wait(lambda s: not s.get('throneOpen'))
                    checks.append(dict(name='throne-' + route, room=room))
            driver.chord('Control_L', 'e')
            wait(lambda s: s.get('optionsOpen'))
            capture('report-options')
            driver.key('Escape')
            wait(lambda s: not s.get('optionsOpen'))
            driver.play_command(window, wait, 'options.game', args.scale)
            wait(lambda s: s.get('optionsOpen'))
            driver.key('Escape')
            wait(lambda s: not s.get('optionsOpen'))
            checks.append({'name': 'city-report-key-and-game-menu-return'})
            # Right-click an owned city to inspect, move the cursor and return to it.
            # The starting city is centered in the authored, stationary fixture.
            driver.move(window, (surface['x'] + surface['width']/2)*args.scale,
                        (surface['y'] + surface['height']/2)*args.scale)
            driver.button(3,1)
            driver.button(3,0)
            state = wait(lambda s: s.get('mode') == 'View' and s.get('play',{}).get('CanAct') and not s.get('cityOpen'))
            cursor = state['cursor']
            previous = state['play']['Observation']['Revision']
            driver.key('Right')
            wait(lambda s: s['cursor'] != cursor)
            driver.key('Left')
            state = wait(lambda s: s['cursor'] == cursor)
            assert state['play']['Observation']['Revision'] == previous
            checks.append({'name': 'view-directions-without-move', 'revision': previous, 'cursor': cursor})
            if state['turnOptions']['EndOfTurn']:
                driver.key('Return')
                cleared = wait(lambda s: not s['turnOptions']['EndOfTurn'])
                assert not cleared['cityOpen'] and cleared['play']['Turn'] == state['play']['Turn']
                checks.append({'name': 'view-enter-clears-wait'})
            driver.key('Return')
            state = checked('owned-city-open', lambda s: report(s).get('Size') == 5)
            tribe = state['play']['Civilization']
            assert tribe and state['cityHeading'].split('·')[2].strip() == tribe
            checks.append({'name': 'city-heading-uses-owner-name', 'owner': tribe})
            capture('overview')
            tiles = [box for name, box in state['cityControls'].items() if name.startswith('tile.') and box]
            assert len(tiles) == 21 and all(box['width'] > 0 and box['height'] > 0 for box in tiles)
            # The top-left corner of the bounding rectangle is outside every W01 diamond.
            corner = {'x': (min(t['x'] for t in tiles) + 4) * args.scale,
                      'y': (min(t['y'] for t in tiles) + 4) * args.scale,
                      'width': 1, 'height': 1, 'enabled': True}
            driver.click(window, corner)
            time.sleep(.4)
            assert state['command']['Correlation'] == read()['command']['Correlation']
            checks.append({'name': 'outside-radius-ignored', 'tiles': len(tiles)})
            target = report(state)['City']; initial_name = report(state)['Name']
            # The illustration is read-only and closes back to the same prepared report.
            before = state['play']['Observation']['Revision']
            assert len(state['cityDetails']['Mood']) == 5 and state['cityDetails']['Mood'][0]['Display']
            for panel in ['happiness', 'support-map', 'units']:
                click(panel, 'cityControls')
                state = wait(lambda s: ready(s) and s.get('cityDetail') == panel)
                assert report(state)['City'] == target and state['play']['Observation']['Revision'] == before
                capture(panel)
            click('view', 'cityControls')
            wait(lambda s: s.get('cityOpen') and not s.get('cityControls', {}).get('close'))
            driver.key('Right')
            capture('illustration')
            driver.key('Escape')
            state = wait(ready)
            assert report(state)['City'] == target and state['play']['Observation']['Revision'] == before
            checks.append({'name': 'illustration-close-preserves-city', 'revision': before})
            enter('name', 'Discarded Draft', 'cityControls'); city_click('close')
            wait(lambda s: not s.get('cityOpen')); driver.key('Return')
            wait(ready); city_click('rename')
            checked('close-discards-draft', lambda s: report(s).get('Name') == initial_name)
            enter('name', 'Managed City', 'cityControls'); city_click('rename')
            checked('rename-publishes-fresh-report', lambda s: report(s).get('Name') == 'Managed City' and report(s)['City'] == target)
            def visit(key,kind,name):
                city_click('close')
                if key!='F4':
                    wait(lambda s:s.get('advisorPrepared'))
                    driver.key('Escape')
                wait(lambda s:not s.get('advisorsOpen') and not s.get('cityOpen'))
                driver.key(key)
                first=wait(lambda s:s.get('advisorPrepared') and s.get('advisorKind')==kind and s.get('advisorCities'))
                capture(name)
                row=next(r for r in first['advisorRows'] if r['Name']=='Managed City')
                click('advisors.city.'+row['Key'],'advisorCities')
                wait(lambda s:ready(s) and report(s)['City']==target)
                def return_to_row():
                    city_click('close')
                    second=wait(lambda s:s.get('advisorPrepared') and s.get('advisorKind')==kind and s.get('advisorCities'))
                    restored=next(r for r in second['advisorRows'] if r['Key']==row['Key'])
                    assert first['command']['Correlation']!=second['command']['Correlation']
                    checks.append(dict(name=name+'-return',before=row,after=restored))
                    capture(name+'-return')
                    click('advisors.city.'+row['Key'],'advisorCities')
                    wait(lambda s:ready(s) and report(s)['City']==target)
                    return restored
                return return_to_row
            if args.domestic: attitudes=visit('F4',1,'attitudes')
            city_click('tile.20')
            state = wait(ready); time.sleep(.2); state = read()
            tile = next(t for t in report(state)['Tiles'] if t['Index'] != 20 and t['Worked'])
            specialists = len(report(state)['Citizens']['Specialists'])
            city_click('tile.' + str(tile['Index']))
            state = checked('worker-becomes-specialist', lambda s: len(report(s)['Citizens']['Specialists']) == specialists + 1)
            capture('specialist')
            # The republished overview must keep the tile focused. Toggle it again from the keyboard.
            driver.key('space')
            checked('keyboard-return-to-labor', lambda s: report(s)['Tiles'][tile['Index']]['Worked'])
            time.sleep(.3)
            driver.key('space')
            state = checked('keyboard-remove-worker', lambda s: not report(s)['Tiles'][tile['Index']]['Worked'])
            citizen = 5 - len(report(state)['Citizens']['Specialists'])
            city_click('citizen.' + str(citizen))
            checked('entertainer-to-tax-collector', lambda s: report(s)['Citizens']['Specialists'][0] == 2)
            city_click('citizen.' + str(citizen))
            checked('tax-collector-to-scientist', lambda s: report(s)['Citizens']['Specialists'][0] == 3)
            city_click('citizen.' + str(citizen))
            checked('scientist-to-entertainer', lambda s: report(s)['Citizens']['Specialists'][0] == 1)
            if args.domestic:
                assert 'entertainers' in attitudes()['Detail']
            city_click('tile.' + str(tile['Index']))
            checked('specialist-returns-to-tile', lambda s: len(report(s)['Citizens']['Specialists']) == specialists)
            if args.domestic:
                overview=visit('F1',0,'city-status')
            city_click('production-tab')
            for mode, key in [(1, 'UnitsOnly'), (2, 'ImprovementsOnly'), (0, None)]:
                city_click('automate.' + str(mode))
                checked('production-automation-' + str(mode), lambda s: report(s)['Production']['Automated'] and
                        (report(s)['Production'][key] if key else not report(s)['Production']['UnitsOnly'] and not report(s)['Production']['ImprovementsOnly']))
            stored = report(read())['Production']['Stock']
            city_click('production')
            wait(lambda s: spec(s) and 'Choose production' in spec(s)['Prompt'])
            production = read()
            assert all(o.get('Illustration') for o in spec(production)['Options'])
            amount = '1 shield' if stored == 1 else f'{stored} shields'
            assert production['dialogCaption'].endswith(' · ' + amount), production['dialogCaption']
            capture('production-options')
            reply(0)
            # The real production operation may ask for a category-change confirmation.
            state = wait(lambda s: ready(s) or spec(s) and spec(s)['Prompt'].startswith('Change '))
            if spec(state): reply(1)
            checked('manual-production-choice', lambda s: report(s)['Production']['Item'] == 0 and not report(s)['Production']['Automated'])
            if args.domestic:
                product=report(read())['Production']['Name']
                assert product in overview()['Detail']
                trade=visit('F5',5,'trade')
                trade()
                city_click('production-tab')
            gold = read()['play']['Gold']
            city_click('sell.4'); wait(lambda s: spec(s) and spec(s)['Prompt'].startswith('Sell ')); reply(0)
            checked('sale-decline-preserves-improvement', lambda s: s['play']['Gold'] == gold and any(f['Item'] == 4 for f in report(s)['Facilities']))
            city_click('sell.4'); wait(lambda s: spec(s) and spec(s)['Prompt'].startswith('Sell ')); reply(1)
            state = checked('sale-confirm-and-per-turn-limit', lambda s: s['play']['Gold'] > gold and report(s)['ImprovementSold'] and
                            not any(f['Item'] == 4 for f in report(s)['Facilities']) and s['cityControls'].get('sell.6') is not None and not s['cityControls']['sell.6']['enabled'])
            # Purchases use the retained real quote and treasury, with both cancel and accept.
            gold = state['play']['Gold']; stock = report(state)['Production']['Stock']
            city_click('buy'); wait(lambda s: spec(s) and '0' in s.get('choices', {})); reply(0)
            checked('purchase-decline-preserves-funds-and-stock', lambda s: s['play']['Gold'] == gold and report(s)['Production']['Stock'] == stock)
            city_click('buy'); wait(lambda s: spec(s) and 1 in spec(s)['Choices']); reply(1)
            checked('purchase-confirm-uses-real-treasury-and-stock', lambda s: s['play']['Gold'] < gold and report(s)['Production']['Stock'] > stock)
            city_click('information'); wait(ready); time.sleep(.2)
            subprocess.run(['import', '-window', str(window), str(args.output) + '.png'], check=True, timeout=10)
            before = read()['play']['Observation']['Revision']; time.sleep(.4)
            assert read()['play']['Observation']['Revision'] == before, 'Painting unexpectedly scheduled a command'
            checks.append({'name': 'idle-report-is-pure', 'revision': before})
            city_click('close'); wait(lambda s: not s.get('cityOpen'))
            if args.domestic:
                wait(lambda s:s.get('advisorPrepared') and s['advisorKind']==5)
                driver.key('Escape')
                before=wait(lambda s:not s['advisorsOpen'])['play']['Observation']['Revision']
            driver.chord('Shift_L', 'c')
            wait(lambda s: s.get('findResults'))
            enter('find.search', 'zzzz')
            empty = wait(lambda s: s.get('findResults') == [])
            assert not any(empty['controls'][key]['enabled'] for key in ('find.open', 'find.center'))
            capture('find-empty')
            driver.key('Escape')
            cancelled = wait(lambda s: s.get('findResults') is None)
            assert cancelled['play']['Observation']['Revision'] == before
            driver.chord('Alt_L','k'); time.sleep(.3); driver.key('c')
            wait(lambda s: s.get('findResults'))
            capture('find-mnemonic')
            driver.key('Escape')
            cancelled = wait(lambda s:s.get('findResults') is None)
            assert cancelled['play']['Observation']['Revision'] == before
            path = next(key for key in cancelled['menu'] if key.endswith('/210'))
            driver.play_command(window, wait, path, args.scale)
            wait(lambda s: s.get('findResults'))
            enter('find.search', 'aged ci')
            match = wait(lambda s: len(s.get('findResults') or []) == 1 and s['findResults'][0].startswith('Managed City ('))
            assert match['controls']['find.open']['enabled']
            capture('find-city')
            click('find.center')
            wait(lambda s: s.get('findResults') is None and not s.get('cityOpen'))
            driver.chord('Shift_L', 'c')
            wait(lambda s: s.get('findResults'))
            enter('find.search', 'managed')
            wait(lambda s: len(s.get('findResults') or []) == 1)
            if args.width == 800: driver.chord('Control_L', 'Return')
            else: click('find.open')
            checked('find-and-open-renamed-city', lambda s: report(s).get('Name') == 'Managed City')
            city_click('close')
            wait(lambda s: not s.get('cityOpen'))
            driver.chord('Control_L','s')
            wait(lambda s: (s.get('savePicker') or {}).get('controls'))
            capture('save-formats')
            enter('path', 'Loaded.SAV', 'save')
            click('save','save')
            wait(lambda s: s.get('message', '').startswith('Saved to '))
            saved = root / 'storage' / 'Loaded.SAV'; Path(str(args.output) + '.SAV').write_bytes(saved.read_bytes())
            checks.append({'name': 'settled-classic-save', 'sha256': identity.sha(saved)})
            original = saved.read_bytes()
            alternate = root / 'storage' / 'Single-Loaded.oc2save'
            assert not alternate.exists()
            before = read()['play']['Observation']
            driver.play_command(window, wait, 'save-native', args.scale)
            returned = wait(lambda s: s.get('message', '').endswith(alternate.name) and alternate.is_file())
            assert returned['play']['Observation'] == before and not returned.get('savePicker')
            assert saved.read_bytes() == original and alternate.read_bytes().startswith(b'OC2DSP01')
            alternate_hash = identity.sha(alternate)
            capture('alternate-native')
            checks.append({'name': 'native-menu-preserves-classic', 'sha256': alternate_hash})
            driver.chord('Control_L', 's')
            click('format', 'save')
            driver.key('End')
            driver.key('Return')
            capture('save-native')
            enter('path', 'second.oc2save', 'save')
            click('save', 'save')
            native = root / 'storage' / 'second.oc2save'
            wait(lambda s: s.get('message', '').endswith('second.oc2save') and native.is_file())
            assert native.read_bytes().startswith(b'OC2DSP01') and saved.read_bytes() == original
            assert identity.sha(alternate) == alternate_hash
            checks.append({'name': 'native-after-classic', 'sha256': identity.sha(native)})
            build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build)
            driver.close_window(window); assert process.wait(timeout=10) == 0
            checks.append({'name': 'native-close', 'exitCode': 0})
            if any(identity.sha(Path(p)) != h for p, h in {**inputs, **artifacts}.items()) or any(identity.sha(identity.ROOT / p) != h for p, h in reporting.items()):
                raise RuntimeError('Inputs changed during run')
            args.output.write_text(json.dumps({'format': 'openciv2-city-management-desktop/1', 'checks': checks, 'identity': build,
                'compiledSources': compiled, 'inputs': inputs, 'fixtureCommand': fixture_command, 'fixtureSha256': fixture_hash,
                'command': command, 'reportingSources': reporting, 'invokedArtifacts': artifacts}, indent=2) + '\n')
            print(f'{len(checks)} city management desktop checks passed.')
        except BaseException:
            Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
            if process.poll() is None:
                subprocess.run(['import', '-window', str(window), str(args.output) + '.failure.png'], timeout=10)
            raise
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
