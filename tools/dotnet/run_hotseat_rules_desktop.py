#!/usr/bin/env python3
"""Actual desktop custom hotseat setup, rule autosaves and exact native resume.

Uses original text data and an explicitly authored rule fixture. Results are
implementation regressions, not independent original-game observations.
"""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import time

from rule_inputs import create_pilot
from run_application_native import X11
from run_application import validate
import write_identity as identity


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--content', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--hooks', action='store_true', help='Use the pure Lua rule fixture with the automation-capable launcher')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    content = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    entrypoint = next(Path(arg).resolve() for arg in args.adapter if arg.endswith('.dll') and Path(arg).is_file())
    artifacts = {str(p.resolve()): identity.sha(p) for p in entrypoint.parent.rglob('*')
                 if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p): identity.sha(p) for p in [Path(__file__).resolve(),
        *[identity.ROOT / 'tools/dotnet' / name for name in ('rule_inputs.py', 'run_application_native.py',
          'run_application.py', 'write_identity.py', 'run_xwayland_virtual.py')]]}
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-hotseat-rules-') as temporary, open(str(args.output) + '.log', 'w') as log:
        root = Path(temporary); data = root / 'content'; data.mkdir(); storage = root / 'storage'
        for path in content: shutil.copy2(path, data / Path(path).name)
        rules = create_pilot(root / 'rules', terrain=True, hooks=args.hooks)
        rule_sources = {str(p.relative_to(rules.parent)): p.read_text() for p in rules.parent.rglob('*') if p.is_file()}
        observation = root / 'state.json'
        command = [*args.adapter, *(['--human'] if args.hooks and '--human' not in args.adapter else []),
                   '--observe', str(observation), '--storage-directory', str(storage),
                   '--renderer-settings', str(root / 'renderer.json')]
        process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT)
        driver = X11(); window = None
        try:
            def read():
                try: return json.loads(observation.read_text())
                except (FileNotFoundError, json.JSONDecodeError): return {}

            def wait(test, seconds=60):
                until = time.monotonic() + seconds
                while time.monotonic() < until:
                    if process.poll() is not None: raise RuntimeError('Desktop exited: ' + str(process.returncode))
                    state = read()
                    if test(state): return state
                    time.sleep(.03)
                raise RuntimeError('Custom hotseat UI timeout')

            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned native window')
            driver.wait_placement(window)

            def click(name, group='controls'):
                if group == 'controls' and driver.play_surface(window, read, wait, name): return
                last = None; since = time.monotonic()
                def stable(s):
                    nonlocal last, since
                    box = s.get(group, {}).get(name)
                    if box != last: last = box; since = time.monotonic()
                    return box and box['enabled'] and box['height'] > 0 and time.monotonic() - since >= .12
                driver.click(window, wait(stable)[group][name])

            def enter(name, value):
                if name in ('directory', 'seed', 'load-path', 'gameplay-path'): driver.advanced_setup(wait, click)
                click(name); driver.chord('Control_L', 'a')
                if not value: driver.key('BackSpace')
                for char in value:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

            def question(name):
                return wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == name
                            and (s.get('controls', {}).get('accept') or {}).get('height', 0) > 0)

            def choose(name, value):
                state = question(name)
                index = next(i for i, row in enumerate(state['prompt']['Options']) if row['Id'] == value)
                driver.select_setup_option(click, state['prompt'], index)
                click('accept')

            def playable(name):
                for _ in range(50):
                    state = wait(lambda s: s.get('kind') == 'hotseat' and (
                        (s.get('handoff') and ((s.get('handoffControls') or {}).get('continue') or 'ended' in s['handoff']))
                        or (s.get('play') or {}).get('CanAct') or s.get('choices')))
                    if state.get('handoff'):
                        assert state['play'] is None and state['cities'] is None and not state['mapDrawn']
                        if 'ended' in state['handoff']: raise RuntimeError(state['handoffText'])
                        old = (state['handoff'], state['handoffText']); click('continue', 'handoffControls')
                        wait(lambda s: (s.get('handoff'), s.get('handoffText')) != old)
                    elif (state.get('play') or {}).get('CanAct'):
                        assert state['play']['Ruler'] == name
                        return state
                    else:
                        interaction = state['command']['Interaction']; spec = interaction['Spec']
                        choice = spec['DefaultChoice'] if spec['DefaultChoice'] is not None else spec['Choices'][0]
                        click(str(choice), 'choices')
                        wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Id') != interaction['Id'])
                raise RuntimeError('Custom hotseat startup exceeded its decision budget')

            def load(path, directory, seed='123', selected=''):
                click('new-game'); wait(lambda s: s.get('kind') == 'new-game-setup')
                enter('directory', directory); enter('seed', seed); enter('gameplay-path', selected)
                enter('load-path', str(path)); click('hotseat'); click('load')

            enter('directory', str(data)); enter('seed', '99'); enter('gameplay-path', str(rules))
            click('hotseat'); click('start'); choose('size', 0); choose('difficulty', 2); choose('opponents', 4)
            choose('barbarians', 0); choose('rules', 0); question('hotseat-options'); click('movement'); click('accept')
            choose('hotseat-timer', 0); state = question('hotseat-count')
            choose('hotseat-count', next(row['Id'] for row in state['prompt']['Options'] if row['Label'] == '2'))
            for name in ('Custom One', 'Custom Two'):
                choose('gender', 0); state = question('hotseat-tribe'); choose('hotseat-tribe', state['prompt']['Options'][0]['Id'])
                question('names'); enter('leader', name); click('accept'); choose('style', 0)
            first = playable('Custom One'); expected_rules = first['rules']
            assert expected_rules['custom'] and expected_rules['id'] == ('m4a-hook-desktop-pilot' if args.hooks else 'm4a-terrain-pilot')
            auto = root / 'auto.oc2save'; auto.write_bytes((storage / 'Hotseat-Cu_Auto.oc2save').read_bytes())
            assert auto.read_bytes().startswith(b'OC2RULE1')
            checks.append({'name': 'generated-custom-hotseat-and-autosave', 'rules': expected_rules})
            click('save'); native = storage / 'Hotseat-Generated.oc2save'
            wait(lambda s: s.get('message') == 'Saved to ' + str(native)); assert native.read_bytes().startswith(b'OC2DHT01')
            checks.append({'name': 'custom-primary-save-is-native'})

            for directory, seed in [('', '123'), (str(data), 'invalid')]:
                load(auto, directory, seed)
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'] and 'valid whole-number seed' in s.get('message', ''))
                click('return'); playable('Custom One')
                checks.append({'name': 'autosave-requires-content' if not directory else 'autosave-requires-seed'})
            shutil.rmtree(rules.parent)
            load(auto, str(data)); resumed = playable('Custom One')
            assert resumed['rules'] == expected_rules and resumed['play']['Turn'] == first['play']['Turn']
            checks.append({'name': 'rule-autosave-resumes-from-captured-rules'})
            click('save'); native = storage / 'Hotseat-Loaded.oc2save'
            wait(lambda s: s.get('message') == 'Saved to ' + str(native)); assert native.read_bytes().startswith(b'OC2DHT01')
            click('end'); second = playable('Custom Two'); assert second['rules'] == expected_rules
            assert (storage / 'Hotseat-Cu_Auto.oc2save').read_bytes().startswith(b'OC2RULE1')
            checks.append({'name': 'rule-autosave-next-seat-and-autosave'})
            click('save'); wait(lambda s: s.get('message') == 'Saved to ' + str(native))
            Path(str(args.output) + '.native.oc2save').write_bytes(native.read_bytes())
            mismatch = create_pilot(root / 'different', buildings=True)
            load(native, '', selected=str(mismatch))
            wait(lambda s: s.get('kind') == 'new-game-setup' and not s['busy'] and 'selected rules differ' in s.get('message', ''))
            click('return'); playable('Custom Two'); checks.append({'name': 'mismatched-selected-rules-preserve-owner'})
            shutil.rmtree(data)
            load(native, '', seed='invalid'); restored = playable('Custom Two')
            restored = wait(lambda s: s.get('kind') == 'hotseat' and s.get('ready') and s.get('mapDrawn') and s.get('play'))
            assert restored['rules'] == expected_rules and restored['play'] == second['play']
            subprocess.run(['import', '-window', str(window), str(args.output) + '.restored.png'], check=True, timeout=10)
            checks.append({'name': 'custom-native-resume-without-content-or-seed'})
            click('end'); returned = playable('Custom One'); assert returned['rules'] == expected_rules
            checks.append({'name': 'custom-native-next-handoff'})
            build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build, desktop_automation=args.hooks)
            driver.close_window(window); assert process.wait(timeout=10) == 0
            for path, digest in {**content, **artifacts, **reporting}.items(): assert identity.sha(Path(path)) == digest, path
            args.output.write_text(json.dumps({'format': 'openciv2-hotseat-rules-desktop/1', 'passed': True,
                'checks': checks, 'identity': build, 'compiledSources': compiled, 'contentInputs': content,
                'authoredRuleSources': rule_sources, 'invokedArtifacts': artifacts, 'reportingInputs': reporting}, indent=2) + '\n')
            print(f'{len(checks)} graphical custom hotseat checks passed.')
        except Exception:
            Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
            if window is not None:
                subprocess.run(['import', '-window', str(window), str(args.output) + '.failure.png'], timeout=10)
            raise
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
