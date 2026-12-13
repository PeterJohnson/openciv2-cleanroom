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

        def capture(name):
            time.sleep(.6)
            path = root / f'{phase}-{name}.png'
            subprocess.run(['import', '-window', str(window), str(path)], check=True)
            size = subprocess.check_output(['identify', '-format', '%wx%h', str(path)]).decode()
            assert size == f'{width}x{height}', size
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
        finally:
            if process.poll() is None: process.terminate()
            process.wait(timeout=15)

    launch('preview', 800, 600)
    launch('small', 800, 600)
    launch('normal', 1200, 850)
    config.write_text(json.dumps([str((root / 'moved').resolve()), str(args.fonts.resolve())]))
    launch('recovery', 800, 600)
    (root / 'captures.json').write_text(json.dumps(captures, indent=2) + '\n')


if __name__ == '__main__':
    main()
