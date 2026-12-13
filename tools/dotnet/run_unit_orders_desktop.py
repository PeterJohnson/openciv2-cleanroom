#!/usr/bin/env python3
"""Private unit selection from an authored, two-settler desktop save under isolated X11."""
import argparse
import ctypes
import json
from pathlib import Path
import subprocess
import time

from run_application import validate, map_content_inputs
from run_application_native import X11
import write_identity as identity


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('assets', 'fonts', 'probe', 'output'):
        parser.add_argument('--' + name, required=True, type=Path)
    parser.add_argument('--width', required=True, type=int, choices=(800, 1200))
    parser.add_argument('--adapter', required=True, nargs=argparse.REMAINDER)
    args = parser.parse_args()
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=True)
    source = root / 'stack.oc2save'
    snapshot = root / 'state.json'
    snapshot.unlink(missing_ok=True)
    (root / 'receipt.json').unlink(missing_ok=True)
    subprocess.run(['dotnet', str(args.probe), '--desktop-stack-fixture', str(source)], check=True)
    cmd = [*args.adapter, '--assets', str(args.assets.resolve()), '--fonts', str(args.fonts.resolve()),
           '--game', 'loaded', '--load-save', str(source), '--observe', str(snapshot),
           '--storage-directory', str(root), '--renderer-settings', str(root / 'renderer.json')]
    driver = X11()
    checks = []
    with (root / 'desktop.log').open('w') as log:
        process = subprocess.Popen(cmd, stdout=log, stderr=subprocess.STDOUT)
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
            start = wait(lambda s: s.get('ready') and s.get('mapDrawn') and s.get('mode') == 'MoveUnits')
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('Missing owned window')
            driver.wait_placement(window)
            height = 600 if args.width == 800 else 850
            driver.x.XResizeWindow.argtypes = [ctypes.c_void_p, ctypes.c_ulong, ctypes.c_uint, ctypes.c_uint]
            driver.x.XResizeWindow(driver.display, window, args.width, height)
            driver.x.XFlush(driver.display)
            time.sleep(.6)

            def capture(name):
                time.sleep(.35)
                path = root / (name + '.png')
                subprocess.run(['import', '-window', str(window), str(path)], check=True, timeout=10)
                size = subprocess.check_output(['identify', '-format', '%wx%h', str(path)]).decode()
                assert size == f'{args.width}x{height}'
                checks.append(dict(name=name, sha256=identity.sha(path), size=size))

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
            driver.play_command(window, wait, 'unit.select')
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
            driver.play_command(window, wait, 'goto')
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
