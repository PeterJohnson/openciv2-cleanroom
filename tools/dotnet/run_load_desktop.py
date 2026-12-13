#!/usr/bin/env python3
"""Exercise general F06 desktop loading, private decisions and candidate replacement.

Run only on an isolated X11 display. The explicit source may be a cleanroom or
original-program save; its recorded hash must be joined to separate provenance.
The derived scenario fixture is authored input, not an original-game observation.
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
    content = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    artifacts = {str(p.resolve()): identity.sha(p) for parent in [Path(args.adapter[-1]).resolve().parent, args.probe.resolve().parent]
                 for p in parent.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p.relative_to(identity.ROOT)): identity.sha(p) for p in (identity.ROOT / 'tools/dotnet').glob('*.py')}
    inputs = {str(args.save.resolve()): identity.sha(args.save)}
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-load-input-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); observation = root / 'state.json'
        source = root / 'source.SAV'; source.write_bytes(args.save.read_bytes())
        scenario_dir = root / 'scenario'; scenario_dir.mkdir(); scenario = scenario_dir / 'scenario.SAV'
        fixture_command = ['dotnet', str(args.probe), '--desktop-load-scenario', str(source), str(scenario)]
        subprocess.run(fixture_command, check=True, stdout=log, stderr=subprocess.STDOUT)
        events = scenario_dir / 'EVENTS.TXT'
        events.write_text('@BEGINEVENTS\n@IF\nScenarioLoaded\n@THEN\nText\nLoaded desktop scenario\nENDTEXT\nJustOnce\n@ENDIF\n@ENDEVENTS\n')
        authored = {'scenario': identity.sha(scenario), 'events': events.read_text()}
        bad = root / 'bad.SAV'; bad.write_bytes(b'not a save')
        command = [*args.adapter, '--observe', str(observation), '--storage-directory', str(root / 'storage'),
                   '--renderer-settings', str(root / 'renderer.json')]
        process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT)
        driver = X11()
        try:
            def read():
                try: return json.loads(observation.read_text())
                except (FileNotFoundError, json.JSONDecodeError): return {}

            def wait(test, seconds=60):
                deadline = time.monotonic() + seconds
                while time.monotonic() < deadline:
                    if process.poll() is not None: raise RuntimeError('Desktop exited: ' + str(process.returncode))
                    state = read()
                    if test(state): return state
                    time.sleep(.03)
                Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
                raise RuntimeError('Load desktop timeout: ' + json.dumps(read()))

            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls', {}).get('start'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned desktop window')
            driver.wait_placement(window)

            def click(name):
                if driver.play_surface(window, read, wait, name): return
                state = wait(lambda s: (s.get('controls', {}).get(name) or {}).get('enabled') and s['controls'][name]['height'] > 0)
                driver.click(window, state['controls'][name])

            def enter(name, value):
                if name in ('directory', 'seed', 'load-path', 'gameplay-path'): driver.advanced_setup(wait, click)
                click(name); driver.chord('Control_L', 'a')
                for char in value:
                    if char == '_': driver.chord('Shift_L', 'minus')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))

            def load(path, content_directory=args.content):
                wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy'))
                enter('directory', str(content_directory.resolve())); enter('seed', '123')
                enter('load-path', str(path.resolve())); click('load')

            def playable():
                return wait(lambda s: s.get('ready') and (s.get('play') or {}).get('CanAct') and s.get('mapDrawn'))

            def semantic(state):
                play = state['play']
                return {key: play[key] for key in ('Turn', 'Year', 'Gold', 'Civilization', 'Ruler', 'RulerTitle', 'Research', 'Rates', 'Government')} | {
                    'units': [{key: row['Unit'][key] for key in ('Slot', 'Position', 'Type', 'MovesUsed', 'Damage', 'Orders', 'Home')}
                              for row in play['Units']],
                    'cities': [{key: row[key] for key in ('Slot', 'Name', 'Position', 'Size', 'FoodBox', 'ShieldBox', 'Production')}
                               for row in state['cities']['Records']]}

            def save():
                click('save'); wait(lambda s: s.get('message', '').startswith('Saved to '))
                return (root / 'storage' / 'Loaded.SAV').read_bytes()

            load(source, root / 'missing')
            wait(lambda s: s.get('kind') == 'new-game-setup' and 'Could not start' in s.get('message', ''))
            checks.append({'name': 'missing-content-retry', 'state': read()})
            load(source); first = playable(); initial = save(); baseline = semantic(first)
            Path(str(args.output) + '.initial.SAV').write_bytes(initial)
            subprocess.run(['import', '-window', str(window), str(args.output) + '.initial.png'], check=True, timeout=10)
            checks.append({'name': 'saved-game-entry', 'state': first})
            old_identity = first['play']['Observation']['Runtime']

            click('new-game'); load(bad)
            wait(lambda s: s.get('kind') == 'new-game-setup' and 'Could not start' in s.get('message', ''))
            click('return'); returned = playable()
            assert returned['play']['Observation']['Runtime'] == old_identity and save() == initial
            checks.append({'name': 'malformed-candidate-preserves-game', 'state': returned})

            def scenario_prompt():
                return wait(lambda s: s.get('prompt') == 'Loaded desktop scenario'
                            and (s.get('choices', {}).get('0') or {}).get('height', 0) > 0)

            click('new-game'); load(scenario); pending = scenario_prompt()
            assert not pending['ready'] and not pending['commandState']['save']['enabled']
            assert len(pending['play']['Units']) == len(first['play']['Units']) + 1
            subprocess.run(['import', '-window', str(window), str(args.output) + '.pending.png'], check=True, timeout=10)
            click('cancel-load'); wait(lambda s: s.get('kind') == 'new-game-setup')
            click('return'); returned = playable()
            assert returned['play']['Observation']['Runtime'] == old_identity and save() == initial
            checks.append({'name': 'private-load-cancellation-preserves-game', 'pending': pending, 'state': returned})

            click('new-game'); load(scenario); pending = scenario_prompt()
            driver.click(window, pending['choices']['0']); loaded = playable()
            assert loaded['play']['Observation']['Runtime'] != old_identity
            # F06 restores scenario tribe text from the file, independently of normal-game name markers.
            expected = baseline | {'Civilization': 'Loaded People'}
            if semantic(loaded) != expected:
                Path(str(args.output) + '.difference.json').write_text(json.dumps({'expected': expected, 'loaded': semantic(loaded)}, indent=2))
                raise AssertionError('Loaded state differs; see difference.json')
            checks.append({'name': 'private-load-reply-cleanup-and-resume', 'state': loaded})
            if not loaded['play']['Units']:
                assert loaded['cursor'] == loaded['cities']['Records'][0]['Position']
                checks.append({'name': 'city-only-load-map-center', 'cursor': loaded['cursor']})
            subprocess.run(['import', '-window', str(window), str(args.output) + '.loaded.png'], check=True, timeout=10)
            completed = save(); consumed = root / 'consumed.SAV'; consumed.write_bytes(completed)
            Path(str(args.output) + '.SAV').write_bytes(completed)
            click('new-game'); load(consumed); reloaded = playable()
            assert semantic(reloaded) == expected
            checks.append({'name': 'consumed-event-survives-save-reload', 'state': reloaded})
            click('end')
            continued = wait(lambda s: s.get('ready') and (s.get('play') or {}).get('CanAct')
                             and s['play']['Turn'] > reloaded['play']['Turn'])
            checks.append({'name': 'loaded-game-continues-human-ai-round', 'state': continued})
            build = json.loads(Path(str(observation) + '.identity.json').read_text()); compiled = validate(build)
            driver.close_window(window); assert process.wait(timeout=10) == 0
            checks.append({'name': 'native-close', 'exitCode': 0})
            if any(identity.sha(Path(path)) != digest for path, digest in {**artifacts, **content, **inputs}.items()) or any(
                    identity.sha(identity.ROOT / path) != digest for path, digest in reporting.items()):
                raise RuntimeError('Inputs changed during native run')
            args.output.write_text(json.dumps({'format': 'openciv2-load-desktop/1', 'checks': checks, 'identity': build,
                'compiledSources': compiled, 'contentInputs': content, 'saveInputs': inputs,
                'initialSaveSha256': identity.sha(Path(str(args.output) + '.initial.SAV')), 'authoredFixture': authored,
                'fixtureCommand': fixture_command, 'command': command, 'reportingSources': reporting, 'invokedArtifacts': artifacts}, indent=2) + '\n')
            print(f'{len(checks)} general-load desktop checks passed.')
        except BaseException:
            Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
            Path(str(args.output) + '.partial.json').write_text(json.dumps(checks, indent=2))
            # Root-window XGetImage is unavailable on some virtual Xwayland
            # displays. Keep the original failure even if capture also fails.
            if 'window' in locals() and window is not None:
                try:
                    subprocess.run(['import', '-window', str(window), str(args.output) + '.failure.png'], check=True, timeout=10)
                except (OSError, subprocess.SubprocessError):
                    pass
            raise
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
