#!/usr/bin/env python3
"""Exercise P06 owned-city controls through isolated X11 input and full-session loading.

The input save and enlarged city fixture are authored integration inputs, not
independent original-game evidence. Run only under run_xvfb.py.
"""
import argparse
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
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    inputs = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    inputs[str(args.save.resolve())] = identity.sha(args.save)
    artifacts = {str(p.resolve()): identity.sha(p) for parent in [Path(args.adapter[-1]).resolve().parent, args.probe.resolve().parent]
                 for p in parent.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p.relative_to(identity.ROOT)): identity.sha(p) for p in (identity.ROOT / 'tools/dotnet').glob('*.py')}
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-city-input-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); observation = root / 'state.json'; fixture = root / 'city.SAV'
        fixture_command = ['dotnet', str(args.probe), '--desktop-city-management', str(args.save), str(fixture)]
        subprocess.run(fixture_command, check=True, stdout=log, stderr=subprocess.STDOUT)
        fixture_hash = identity.sha(fixture)
        command = [*args.adapter, '--observe', str(observation), '--storage-directory', str(root / 'storage'),
                   '--renderer-settings', str(root / 'renderer.json')]
        process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT); driver = X11()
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

            def click(name, group='controls'):
                previous = None; since = time.monotonic()
                def stable(state):
                    nonlocal previous, since
                    box = state.get(group, {}).get(name)
                    if box != previous: previous = box; since = time.monotonic()
                    return box and box.get('enabled') and box['height'] > 0 and time.monotonic() - since > .12
                state = wait(stable); driver.click(window, state[group][name])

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

            enter('directory', str(args.content.resolve())); enter('load-path', str(fixture.resolve())); click('load')
            state = wait(lambda s: s.get('ready') and (s.get('play') or {}).get('CanAct'))
            # Select the first own city through the real combo box (the command console is unused).
            # Its bounds are part of the read-only native observation.
            click('cities'); driver.key('Down'); driver.key('Return')
            state = checked('owned-city-open', lambda s: report(s).get('Size') == 5)
            target = report(state)['City']; initial_name = report(state)['Name']
            enter('name', 'Discarded Draft', 'cityControls'); city_click('close')
            wait(lambda s: not s.get('cityOpen')); click('city.manage')
            wait(ready); city_click('rename')
            checked('close-discards-draft', lambda s: report(s).get('Name') == initial_name)
            enter('name', 'Managed City', 'cityControls'); city_click('rename')
            checked('rename-publishes-fresh-report', lambda s: report(s).get('Name') == 'Managed City' and report(s)['City'] == target)
            city_click('tile.20')
            state = wait(ready); time.sleep(.2); state = read()
            tile = next(t for t in report(state)['Tiles'] if t['Index'] != 20 and t['Worked'])
            specialists = len(report(state)['Citizens']['Specialists'])
            city_click('tile.' + str(tile['Index']))
            state = checked('worker-becomes-specialist', lambda s: len(report(s)['Citizens']['Specialists']) == specialists + 1)
            citizen = 5 - len(report(state)['Citizens']['Specialists'])
            city_click('citizen.' + str(citizen))
            checked('entertainer-to-tax-collector', lambda s: report(s)['Citizens']['Specialists'][0] == 2)
            city_click('citizen.' + str(citizen))
            checked('tax-collector-to-scientist', lambda s: report(s)['Citizens']['Specialists'][0] == 3)
            city_click('citizen.' + str(citizen))
            checked('scientist-to-entertainer', lambda s: report(s)['Citizens']['Specialists'][0] == 1)
            city_click('tile.' + str(tile['Index']))
            checked('specialist-returns-to-tile', lambda s: len(report(s)['Citizens']['Specialists']) == specialists)
            city_click('production-tab')
            for mode, key in [(1, 'UnitsOnly'), (2, 'ImprovementsOnly'), (0, None)]:
                city_click('automate.' + str(mode))
                checked('production-automation-' + str(mode), lambda s: report(s)['Production']['Automated'] and
                        (report(s)['Production'][key] if key else not report(s)['Production']['UnitsOnly'] and not report(s)['Production']['ImprovementsOnly']))
            city_click('production'); wait(lambda s: spec(s) and 'Choose production' in spec(s)['Prompt']); reply(0)
            # The real production operation may ask for a category-change confirmation.
            state = wait(lambda s: ready(s) or spec(s) and spec(s)['Prompt'].startswith('Change '))
            if spec(state): reply(1)
            checked('manual-production-choice', lambda s: report(s)['Production']['Item'] == 0 and not report(s)['Production']['Automated'])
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
            city_click('close'); click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
            saved = root / 'storage' / 'Loaded.SAV'; Path(str(args.output) + '.SAV').write_bytes(saved.read_bytes())
            checks.append({'name': 'settled-classic-save', 'sha256': identity.sha(saved)})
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
