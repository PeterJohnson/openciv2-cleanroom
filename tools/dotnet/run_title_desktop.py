#!/usr/bin/env python3
"""Exercise M5a title/setup on an isolated X11 display. Retain captures for visual review."""
import argparse
import ctypes
import hashlib
import json
from pathlib import Path
import subprocess
import time

from run_application_native import X11


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--reports', type=int, choices=(800, 1200), help='Run a focused bundled report and menu pass at the selected width.')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--assets', type=Path, required=True)
    parser.add_argument('--fonts', type=Path, required=True)
    parser.add_argument('desktop', nargs='+')
    args = parser.parse_args()
    root = args.output
    root.mkdir(parents=True, exist_ok=False)
    store = root / 'storage'
    config = store / 'settings/graphics.oc2data'
    driver = X11()
    driver.x.XResizeWindow.argtypes = [ctypes.c_void_p, ctypes.c_ulong, ctypes.c_uint, ctypes.c_uint]
    captures = {}

    def launch(phase, width, height):
        observation = root / (phase + '.json')
        process = subprocess.Popen([*args.desktop, '--storage-directory', str(store), '--game', 'new',
                                    '--map-renderer', 'cpu', '--observe', str(observation)])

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

        def question(name):
            return wait(lambda s: (s.get('prompt') or {}).get('Id') == name and
                        (s.get('controls', {}).get('accept') or {}).get('height', 0) > 0)

        try:
            control('start')
            window = driver.window_for(process.pid)
            driver.wait_placement(window)
            driver.x.XResizeWindow(driver.display, window, width, height)
            driver.x.XFlush(driver.display)
            capture('title')
            for key in ('start', 'custom', 'map', 'play-scenario', 'load-game', 'local', 'settings', 'tools', 'quit'):
                assert control(key)['enabled']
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
            click('accept')
            question('custom-size')
            enter('width', '19')
            click('accept')
            wait(lambda s: 'outside' in (s.get('prompt') or {}).get('Description', ''))
            capture('invalid-size')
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
                state=wait(lambda s:(s.get('play') or {}).get('CanAct') or (s.get('choices',{}).get('0') or {}).get('height',0)>0)
                if not state['play']['CanAct']:
                    assert state['prompt'].startswith('Select one of your units') and list(state['choices'])==['0']
                    driver.click(window,state['choices']['0'])
                    state=wait(lambda s:s['play']['CanAct'])
                assert not state.get('prompt')
                for group, item in [('GAME','101'),('KINGDOM','201'),('VIEW','310'),('ORDERS','490'),
                                    ('ADVISORS','501'),('WORLD','601'),('CHEAT','701'),('EDITOR','801'),('PEDIA','901')]:
                    path=f'single-player.menu/classic.{group}/{item}'
                    opened=driver.play_command(window,wait,path,open_only=True)
                    capture('menu-'+group.lower(),popup=True)
                    driver.click(window,opened['menu'][path][0]['bounds'])
                    state=wait(lambda s:not s['menu'][path][0]['open'])
                    assert state['play']['CanAct']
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
