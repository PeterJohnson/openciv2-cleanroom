#!/usr/bin/env python3
"""Exercise generated native play through X11 input and scoped read-only observations.

The selected installation supplies classic text data only. This is an implementation
integration check, not an independent observation of the original game's behavior.
Run under run_xvfb.py; never target the user's desktop.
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
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--topology', choices=['flat', 'cylindrical'], default='cylindrical')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    # Only these selected data files are eligible inputs; never enumerate/capture executables.
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    def selected_content():
        return {str(path.resolve()): identity.sha(path) for path in args.content.iterdir()
                if path.is_file() and path.name.lower() in leaves}
    content = selected_content()
    artifacts = {str(path.resolve()): identity.sha(path) for path in Path(args.adapter[-1]).resolve().parent.rglob('*')
                 if path.is_file() and path.suffix != '.pdb'}
    reporting = {str(path.relative_to(identity.ROOT)): identity.sha(path) for path in
                 (identity.ROOT / 'tools/dotnet').glob('*.py')}
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-generated-input-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); snapshot = root / 'state.json'
        command = [*args.adapter, '--game', 'generated', '--classic-content', str(args.content.resolve()),
                   '--seed', '99', '--world-size', '0', '--opponents', '2', '--barbarians', '0',
                   '--topology', args.topology, '--storage-directory', str(root / 'storage'),
                   '--observe', str(snapshot), '--renderer-settings', str(root / 'renderer.json')]
        process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT)
        driver = X11()
        try:
            def read(): return json.loads(snapshot.read_text()) if snapshot.exists() else {}

            def wait(test, seconds=45):
                deadline = time.monotonic() + seconds
                while time.monotonic() < deadline:
                    if process.poll() is not None: raise RuntimeError('Desktop exited: ' + str(process.returncode))
                    state = read()
                    if test(state): return state
                    time.sleep(.03)
                raise RuntimeError('Generated desktop timeout: ' + json.dumps(read()))

            state = wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mapDrawn'))
            if not state['play']['Civilization'] or not state['play']['RulerTitle']:
                raise RuntimeError('Installed civilization names were not resolved')
            checks.append({'name': 'generated-human-entry', 'state': state})
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned desktop window')
            driver.wait_placement(window)
            subprocess.run(['import', '-window', str(window), str(args.output) + '.map.png'], check=True, timeout=10)

            def click(name):
                state = wait(lambda s: (s.get('controls', {}).get(name) or {}).get('enabled'))
                driver.click(window, state['controls'][name])

            def type_text(text):
                for char in text:
                    if char == ':': driver.chord('Shift_L', 'semicolon')
                    elif char.isupper(): driver.chord('Shift_L', char.lower())
                    else: driver.key({' ': 'space', '.': 'period', '=': 'equal', '-': 'minus'}.get(char, char))

            def enter(box, value):
                driver.click(window, box); driver.chord('Control_L', 'a'); type_text(value)

            def command_id(state): return ((state.get('command') or {}).get('Correlation') or {}).get('Command')

            def send(text):
                state = read(); previous = command_id(state)
                enter(state['controls']['input'], text); driver.key('Return')
                return wait(lambda s: command_id(s) != previous)

            def spec(state): return ((state.get('command') or {}).get('Interaction') or {}).get('Spec')

            def reply(state, value=None):
                prompt = spec(state)
                if prompt is None: raise RuntimeError('Missing decision')
                selected = value if value is not None else prompt.get('DefaultChoice')
                if selected is None: selected = prompt['Choices'][0]
                driver.click(window, state['choices'][str(selected)])

            click('console')
            state = wait(lambda s: s.get('controls', {}).get('input') is not None)
            settler = next(unit['Unit'] for unit in state['play']['Units'] if unit['Unit']['Type']['Value'] == 0)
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
            state = wait(lambda s: (s.get('play') or {}).get('CanAct'))
            city = state['cities']['Records'][0]
            send(f"city.prepare city={city['Slot']['Value']}:{city['Token']['Value']}")
            state = wait(lambda s: s.get('city') and (s.get('play') or {}).get('CanAct'))
            checks.append({'name': 'explicit-city-preparation', 'state': state})
            for turn in range(4):
                before = read()['play']['CompletedRounds']
                send('turn.end')
                deadline = time.monotonic() + 60
                while time.monotonic() < deadline:
                    state = read()
                    if (state.get('command') or {}).get('Status') == 5 or state['play']['Stopped']:
                        raise RuntimeError('Generated game failed: ' + json.dumps(state))
                    if state['play']['CanAct'] and state['play']['CompletedRounds'] > before: break
                    if spec(state): reply(state)
                    time.sleep(.1)
                else: raise RuntimeError('Generated round did not complete')
                checks.append({'name': f'human-ai-round-{turn + 1}', 'state': state})
            click('save')
            state = wait(lambda s: s.get('message', '').startswith('Saved to '))
            saved = root / 'storage' / 'Generated.SAV'
            if not saved.is_file() or saved.stat().st_size < 1000: raise RuntimeError('No actual classic save')
            checks.append({'name': 'settled-classic-save', 'sha256': identity.sha(saved), 'bytes': saved.stat().st_size})
            Path(str(args.output) + '.SAV').write_bytes(saved.read_bytes())
            build = json.loads(Path(str(snapshot) + '.identity.json').read_text())
            compiled = validate(build)
            driver.close_window(window)
            if process.wait(timeout=10) != 0: raise RuntimeError('Desktop did not close cleanly')
            checks.append({'name': 'native-close', 'exitCode': 0})
            if selected_content() != content:
                raise RuntimeError('Selected content changed during run')
            if any(identity.sha(Path(path)) != digest for path, digest in artifacts.items()) or any(
                    identity.sha(identity.ROOT / path) != digest for path, digest in reporting.items()):
                raise RuntimeError('Invoked artifacts or reporting sources changed during run')
            report = {'format': 'openciv2-generated-desktop/1', 'topology': args.topology, 'checks': checks,
                      'identity': build, 'compiledSources': compiled, 'contentInputs': content,
                      'selectedContentLeaves': sorted(leaves), 'command': command,
                      'reportingSources': reporting, 'invokedArtifacts': artifacts}
            args.output.write_text(json.dumps(report, indent=2) + '\n')
            print(f'{len(checks)} generated desktop input checks passed ({args.topology}).')
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
