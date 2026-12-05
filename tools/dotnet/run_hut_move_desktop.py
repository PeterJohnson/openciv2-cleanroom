#!/usr/bin/env python3
"""Actual desktop arrival-choice save/cold-restart regression on isolated Xvfb.

Authored cleanroom fixture; no original-game compatibility claim. Uses production
Move, Save and choice controls. The probe compares complete world/RNG and pending-command state.
"""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import time

from run_application_native import X11
from run_application import map_content_inputs
import write_identity as identity


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--assets', type=Path, required=True)
    parser.add_argument('--fonts', type=Path, required=True)
    parser.add_argument('--probe', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--flow', choices=['hut', 'capture'], default='hut')
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=True)
    (root / 'receipt.json').unlink(missing_ok=True)
    source = root / 'initial.oc2save'
    subprocess.run(['dotnet', str(args.probe), f'--{args.flow}-move-fixture', str(source)], check=True)
    heading, answer = ('Begin a revolution', '1') if args.flow == 'hut' else ('City: ', '0')
    driver = X11()
    checks = []
    processes = []
    with (root / 'desktop.log').open('w') as log:
        def run(name, save, move, finish):
            folder = root / name
            folder.mkdir(exist_ok=True)
            observed = folder / 'state.json'
            observed.unlink(missing_ok=True)
            command = [*args.adapter, '--assets', str(args.assets.resolve()), '--fonts', str(args.fonts.resolve()),
                       '--game', 'loaded', '--load-save', str(save), '--observe', str(observed),
                       '--storage-directory', str(folder), '--renderer-settings', str(folder / 'renderer.json')]
            process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT)
            processes.append(process.pid)
            def read():
                try:
                    return json.loads(observed.read_text())
                except (FileNotFoundError, json.JSONDecodeError):
                    return {}
            def wait(test):
                deadline = time.monotonic() + 45
                while time.monotonic() < deadline:
                    if process.poll() is not None:
                        raise RuntimeError(f'{name}: desktop exited {process.returncode}')
                    state = read()
                    if test(state):
                        return state
                    time.sleep(.03)
                raise RuntimeError(f'{name}: timeout: {read()}')
            try:
                wait(lambda s: s.get('ready') and s.get('mapDrawn'))
                window = driver.window_for(process.pid)
                if window is None:
                    raise RuntimeError('Missing owned application window')
                driver.wait_placement(window)
                def click(control):
                    state = wait(lambda s: (s.get('controls', {}).get(control) or {}).get('enabled'))
                    driver.click(window, state['controls'][control])
                def save_as(destination):
                    target = folder / 'Loaded.oc2save'
                    target.unlink(missing_ok=True)
                    click('save')
                    wait(lambda s: s.get('message', '').startswith('Saved to ') and target.exists())
                    shutil.copyfile(target, destination)
                if move:
                    click('move.1')
                    if args.flow == 'capture':
                        warning = wait(lambda s: (s.get('prompt') or '').startswith(('Attack the ', heading))
                                       and (s.get('choices', {}).get('1') or s.get('choices', {}).get(answer) or {}).get('height', 0) > 0)
                        if warning['prompt'].startswith('Attack the '):
                            driver.click(window, warning['choices']['1'])
                pending = wait(lambda s: (s.get('prompt') or '').startswith(heading)
                               and (s.get('choices', {}).get(answer) or {}).get('height', 0) > 0)
                assert pending['controls']['save']['enabled']
                save_as(folder / 'pending.oc2save')
                subprocess.run(['import', '-window', str(window), str(folder / 'pending.png')], check=True, timeout=10)
                checks.append({'name': name, 'pid': process.pid, 'pending': pending})
                if finish:
                    driver.click(window, pending['choices'][answer])
                    final = wait(lambda s: not s.get('prompt') and (s.get('play') or {}).get('CanAct'))
                    save_as(folder / 'completed.oc2save')
                    checks[-1]['completed'] = final
                return folder
            finally:
                process.terminate()
                process.wait(timeout=10)

        baseline = run('uninterrupted', source, True, True)
        stopped = run('stopped', source, True, False)
        resumed = run('restarted', stopped / 'pending.oc2save', False, True)
        for left, right in [(baseline / 'pending.oc2save', stopped / 'pending.oc2save'),
                            (stopped / 'pending.oc2save', resumed / 'pending.oc2save'),
                            (baseline / 'completed.oc2save', resumed / 'completed.oc2save')]:
            subprocess.run(['dotnet', str(args.probe), '--hut-move-compare', str(left), str(right)],
                           check=True, stdout=log, stderr=subprocess.STDOUT)
    assert len(set(processes)) == 3
    assert len({check['pending']['prompt'] for check in checks}) == 1
    compiled = json.loads(Path(str(source) + '.identity.json').read_text())
    compiled_sources = {}
    for assembly in compiled['build']:
        expected = identity.expected_inputs(identity.ROOT, assembly['Assembly'])
        if assembly['Sources'] != expected:
            raise RuntimeError('Stale compiled inputs: ' + assembly['Assembly'])
        compiled_sources.update(expected)
    artifacts = {str(p.resolve()): identity.sha(p) for parent in [Path(args.adapter[-1]).resolve().parent, args.probe.resolve().parent]
                 for p in parent.glob('*.dll')}
    scope = ('single-player land move / hut scroll / Monarchy government choice' if args.flow == 'hut'
             else 'single-player land move / surviving city capture / required city report')
    receipt = {'passed': True, 'scope': scope,
               'freshProcesses': processes, 'worldAndRandomStateEqual': True, 'checks': checks,
               'artifacts': artifacts, 'driver': identity.sha(Path(__file__)),
               'reportingSources': {str(p.relative_to(identity.ROOT)): identity.sha(p)
                                    for p in (identity.ROOT / 'tools/dotnet').glob('*.py')},
               'compiledIdentity': compiled, 'compiledSources': compiled_sources,
               'contentInputs': {str(p.resolve()): identity.sha(p) for p in map_content_inputs(args.assets, args.fonts)},
               'saves': {str(p.relative_to(root)): identity.sha(p) for p in root.rglob('*.oc2save')}}
    (root / 'receipt.json').write_text(json.dumps(receipt, indent=2))
    print(f'Desktop {args.flow} save/cold restart passed.')


if __name__ == '__main__':
    main()
