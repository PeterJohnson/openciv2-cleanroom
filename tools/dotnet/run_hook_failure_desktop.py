#!/usr/bin/env python3
"""Exercise safe hook failures through an isolated native desktop and real inputs.

Run under run_xvfb.py. The selected text data and authored save are integration
inputs; these tests make no independent original-game compatibility claim.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile
import time

from run_application_native import X11
from run_application import validate
from rule_inputs import create_pilot
import write_identity as identity


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--content', type=Path, required=True)
    parser.add_argument('--save', type=Path, required=True)
    parser.add_argument('--probe', type=Path, required=True)
    parser.add_argument('--mode', choices=['query', 'city'], required=True)
    parser.add_argument('--fault', choices=['script', 'growth'], default='script')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--adapter', nargs=argparse.REMAINDER, required=True)
    args = parser.parse_args()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    leaves = {'rules.txt', 'labels.txt', 'city.txt', 'citypref.txt', 'game.txt'}
    inputs = {str(p.resolve()): identity.sha(p) for p in args.content.iterdir() if p.is_file() and p.name.lower() in leaves}
    inputs[str(args.save.resolve())] = identity.sha(args.save)
    artifacts = {str(p.resolve()): identity.sha(p) for folder in [args.probe.resolve().parent, Path(args.adapter[-1]).resolve().parent]
                 for p in folder.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p.relative_to(identity.ROOT)): identity.sha(p) for p in (identity.ROOT / 'tools/dotnet').glob('*.py')}
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-hook-failure-') as directory, open(str(args.output) + '.log', 'w') as log:
        root = Path(directory); observation = root / 'state.json'; fixture = root / 'authored.SAV'
        fixture_command = ['dotnet', str(args.probe), '--desktop-hook-failures', str(args.save), str(fixture)]
        subprocess.run(fixture_command, check=True, stdout=log, stderr=subprocess.STDOUT, timeout=30)
        fixture_hash = identity.sha(fixture)
        manifest = create_pilot(root / 'rules', hooks=True); document = json.loads(manifest.read_bytes())
        query = args.mode == 'query'
        hook = document['hooks'][0 if query else 3]
        hook['id'] = 'fortress-fault' if query else 'temple-fault'
        hook['site'] = 'terrain.fortress.technology' if query else 'building.temple.mysticism-content'
        hook['inputs'] = [{'name': 'allowed', 'fact': {'knowsAdvance': 'advance.radio'} if query else {'hasBuilding': 'building.library'}}]
        failure = "error('PRIVATE FACT')" if args.fault == 'script' else (
            "local t={}; t[1]=1; local n=8; for i=1,30 do t[n+1]=1; n=n*2 end")
        failure_code = 'script_error' if args.fault == 'script' else 'table_index_budget'
        code = (f"return {{gate=function(ctx) if ctx.allowed then {failure} end return false end, "
                f"content=function(ctx) if not ctx.allowed then {failure} end return 0 end}}").encode()
        hook['sha256'] = hashlib.sha256(code).hexdigest(); document['hooks'] = [hook]
        (manifest.parent / 'rules.lua').write_bytes(code); manifest.write_text(json.dumps(document))
        authored = {str(p.relative_to(root)): identity.sha(p) for p in (root / 'rules').rglob('*') if p.is_file()}
        command = [*args.adapter, '--human', '--game', 'loaded', '--classic-content', str(args.content.resolve()),
                   '--load-save', str(fixture), '--gameplay', str(manifest), '--seed', '99',
                   '--storage-directory', str(root / 'storage'), '--observe', str(observation), '--renderer-settings', str(root / 'renderer.json')]
        process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT); driver = X11(); window = None
        try:
            def read():
                try: return json.loads(observation.read_bytes())
                except (FileNotFoundError, json.JSONDecodeError): return {}
            def wait(test, seconds=45):
                deadline = time.monotonic() + seconds
                while time.monotonic() < deadline:
                    if process.poll() is not None: raise RuntimeError('Desktop exited: ' + str(process.returncode))
                    state = read()
                    if test(state): return state
                    time.sleep(.03)
                raise RuntimeError('Hook failure desktop timeout: ' + json.dumps(read()))
            def click(name, group='controls'):
                if group == 'controls' and driver.play_surface(window, read, wait, name): return
                previous = None; since = time.monotonic()
                def stable(state):
                    nonlocal previous, since
                    box = state.get(group, {}).get(name)
                    if box != previous: previous = box; since = time.monotonic()
                    return box and box['enabled'] and box['height'] > 0 and time.monotonic() - since > .12
                state = wait(stable); driver.click(window, state[group][name])
            def send(text):
                click('input'); driver.chord('Control_L', 'a')
                for char in text:
                    if char == ':': driver.chord('Shift_L', 'semicolon')
                    else: driver.key({' ': 'space', '.': 'period', '=': 'equal', '-': 'minus'}.get(char, char))
                driver.key('Return')
            state = wait(lambda s: (s.get('play') or {}).get('CanAct') and s.get('mapDrawn'))
            window = driver.window_for(process.pid)
            if window is None: raise RuntimeError('No owned native window')
            driver.wait_placement(window)
            assert state['automation'] is None
            expected = f"Rule hook '{hook['id']}' at '{hook['site']}': {failure_code}"
            if query:
                state = wait(lambda s: s.get('message') == expected)
                state = driver.play_command(window, wait, 'work.4', open_only=True)
                assert state['terrainWork'] is None and not state['commandState']['work.4']['enabled']
                checks.append({'name': 'safe-pure-query-failure', 'state': state})
                driver.key('Escape')
                unit = next(u['Unit'] for u in state['play']['Units'] if u['Unit']['Type']['Value'] == 0)
                click('console'); send(f"unit.work unit={unit['Slot']['Value']}:{unit['Token']['Value']} job=4")
            else:
                city = state['cities']['Records'][0]; treasury = state['play']['Gold']
                click('console'); send(f"city.prepare city={city['Slot']['Value']}:{city['Token']['Value']}")
                wait(lambda s: s.get('city') and (s.get('play') or {}).get('CanAct'))
                click('city.manage'); wait(lambda s: s.get('cityOpen'))
                click('production-tab', 'cityControls'); click('sell.6', 'cityControls')
                wait(lambda s: ((s.get('command') or {}).get('Interaction') or {}).get('Spec'))
                click('1', 'choices')
            state = wait(lambda s: (s.get('command') or {}).get('Code') == 'rule_hook_' + failure_code and s.get('message') == expected)
            assert state['command']['Status'] == 5 and not state['play']['Stopped'] and not state['play']['CommandPending']
            assert 'PRIVATE FACT' not in json.dumps(state)
            if query:
                assert state['command']['Committed'] == []
            else:
                assert not state['cityOpen'] and state['play']['Gold'] > treasury
                assert [effect['Name'] for effect in state['command']['Committed']] == ['city.transaction_sound']
                assert any(option['Id'] == -6 for option in state['productionChoices']['Options'])
            checks.append({'name': 'safe-command-failure-preserves-prefix', 'state': state})
            correlation = state['command']['Correlation']; gold = state['play']['Gold']
            time.sleep(1)
            stable = read()
            assert stable['command']['Correlation'] == correlation and stable['play']['Gold'] == gold and not stable['cityOpen']
            checks.append({'name': 'failed-calculation-not-retried', 'state': stable})
            subprocess.run(['import', '-window', str(window), str(args.output) + '.png'], check=True, timeout=10)
            build = json.loads(Path(str(observation) + '.identity.json').read_bytes()); compiled = validate(build, desktop_automation=True)
            driver.close_window(window); assert process.wait(timeout=10) == 0
            assert all(identity.sha(Path(p)) == h for p, h in {**inputs, **artifacts}.items())
            assert all(identity.sha(identity.ROOT / p) == h for p, h in reporting.items())
            report = {'format': 'openciv2-hook-failure-desktop/1', 'mode': args.mode, 'fault': args.fault, 'checks': checks, 'identity': build,
                      'compiledSources': compiled, 'contentInputs': inputs, 'authoredRules': authored, 'fixtureCommand': fixture_command,
                      'fixtureSha256': fixture_hash, 'command': command, 'invokedArtifacts': artifacts, 'reportingSources': reporting}
            args.output.write_text(json.dumps(report, indent=2) + '\n')
            print(f'{len(checks)} native {args.mode} hook failure checks passed.')
        except BaseException:
            Path(str(args.output) + '.failure.json').write_text(json.dumps(read(), indent=2))
            if process.poll() is None and window is not None:
                subprocess.run(['import', '-window', str(window), str(args.output) + '.failure.png'], timeout=10)
            raise
        finally:
            if process.poll() is None: process.terminate(); process.wait(timeout=10)
            driver.close()


if __name__ == '__main__': main()
