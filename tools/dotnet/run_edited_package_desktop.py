#!/usr/bin/env python3
"""Qualify an editor-exported package through real desktop task save, cold resume and replay.

Run on an isolated X11 display. Inputs are owned cleanroom fixtures, not original-game evidence.
The driver uses existing observed control bounds; it never injects game commands or state.
"""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import subprocess
import time

from run_application_native import X11
from run_application import validate, map_content_inputs
from run_native_scenario_desktop import grant_checkpoint_state, scenario_checkpoint
import write_identity as identity


def owner_components(image):
    image = scenario_checkpoint(image)
    for magic in (b'OC2DSK01', b'OC2TASK1'):
        assert image.startswith(magic) and hashlib.sha256(image[:-32]).digest() == image[-32:]
        size, = struct.unpack_from('<i', image, 8)
        image = image[12:12 + size]
    assert image.startswith(b'OC2OWN01') and hashlib.sha256(image[:-32]).digest() == image[-32:]
    offset = 8
    result = []
    for _ in range(6):
        size, = struct.unpack_from('<i', image, offset)
        assert 0 < size <= len(image) - offset - 36
        result.append(image[offset + 4:offset + 4 + size]); offset += 4 + size
    assert offset == len(image) - 32
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('probe', 'adapter', 'assets', 'fonts', 'output'):
        parser.add_argument('--' + name, type=Path, required=True)
    args = parser.parse_args()
    for name in ('probe', 'adapter', 'assets', 'fonts', 'output'):
        setattr(args, name, getattr(args, name).resolve())
    args.output.mkdir(parents=True, exist_ok=True)
    root = args.output
    artifacts = {str(p): identity.sha(p) for directory in (args.probe.parent, args.adapter.parent)
                 for p in directory.rglob('*') if p.is_file() and p.suffix != '.pdb'}
    reporting = {str(p.relative_to(identity.ROOT)): identity.sha(p) for p in
                 (identity.ROOT / 'tools/dotnet').glob('*.py')}
    content_inputs = {str(p): identity.sha(p) for p in map_content_inputs(args.assets, args.fonts)}
    fixture = root / 'editor'
    subprocess.run(['dotnet', str(args.probe), str(args.assets), str(args.fonts), str(fixture),
                    '--package-editor-step-checks'], check=True)
    package = fixture / 'Authored.oc2pack'
    expected = json.loads((fixture / 'expected.json').read_text())
    assert not (fixture / 'sources').exists()
    observation = root / 'state.json'
    storage = root / 'storage'; storage.mkdir(exist_ok=True)
    driver = X11(); process = None; window = None
    checks = []; builds = []
    def checked(name, condition, **values):
        assert condition, name
        checks.append({'name': name, **values})
        print('Passed:', name, flush=True)
    with (root / 'desktop.log').open('w') as log:
        def read():
            try: return json.loads(observation.read_text())
            except (FileNotFoundError, json.JSONDecodeError): return {}
        def wait(predicate, seconds=50):
            end = time.monotonic() + seconds
            while time.monotonic() < end:
                if process.poll() is not None: raise RuntimeError('Desktop exited: ' + str(process.returncode))
                state = read()
                if predicate(state): return state
                time.sleep(.03)
            raise RuntimeError('Desktop condition timed out: ' + json.dumps(read()))
        def click(name):
            if driver.play_surface(window, read, wait, name): return
            state = wait(lambda s: (s.get('controls', {}).get(name) or {}).get('enabled')
                         and s['controls'][name]['height'] > 0)
            box = state['controls'][name]; stable = time.monotonic()
            while time.monotonic() - stable < (.9 if name == 'save' else .25):
                time.sleep(.03)
                next_box = (read().get('controls', {}).get(name) or {})
                if next_box != box:
                    state = wait(lambda s: (s.get('controls', {}).get(name) or {}).get('enabled')
                                 and s['controls'][name]['height'] > 0)
                    box = state['controls'][name]; stable = time.monotonic()
            driver.click(window, box)
        def enter(name, value):
            if name in ('directory', 'seed', 'load-path', 'gameplay-path'): driver.advanced_setup(wait, click)
            click(name); driver.chord('Control_L', 'a')
            for char in value:
                if char == '_': driver.chord('Shift_L', 'minus')
                elif char.isupper(): driver.chord('Shift_L', char.lower())
                else: driver.key({' ': 'space', '.': 'period', '-': 'minus', '/': 'slash'}.get(char, char))
        def choose(state, value):
            index = next(i for i, row in enumerate(state['prompt']['Options']) if row['Id'] == value)
            driver.select_setup_option(click, state['prompt'], index)
            click('accept')
        def launch(name, saved=None):
            nonlocal process, window
            observation.unlink(missing_ok=True)
            replay = root / (name + '.replay')
            command = ['dotnet', str(args.adapter), '--human', '--record', str(replay), '--observe', str(observation),
                       '--storage-directory', str(storage), '--assets', str(args.assets), '--fonts', str(args.fonts),
                       '--renderer-settings', str(root / 'renderer.json')]
            if saved is not None: command += ['--game', 'loaded', '--load-save', str(saved), '--seed', '999']
            process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT)
            wait(lambda s: s.get('kind') == 'new-game-setup' and s.get('controls'))
            window = driver.window_for(process.pid)
            assert window is not None
            driver.wait_placement(window)
            return replay
        def close():
            build = json.loads(Path(str(observation) + '.identity.json').read_text())
            validate(build, desktop_automation=True); builds.append(build)
            driver.close_window(window); assert process.wait(timeout=15) == 0
        def interaction(state): return (state.get('command') or {}).get('Interaction')
        def task(state): return state.get('scenarioAutomation') or state.get('automation') or {}
        def branch():
            return wait(lambda s: (interaction(s) or {}).get('Spec', {}).get('Prompt') == 'Edited package branch'
                        and (s.get('choices', {}).get('0') or {}).get('enabled') and s['commandState']['save']['enabled'])
        def save(name, target):
            path = storage / name
            def stamp():
                try:
                    info = path.stat(); return info.st_ino, info.st_mtime_ns, info.st_size
                except FileNotFoundError: return None
            before = stamp(); click('save')
            wait(lambda s: s.get('message', '').startswith('Saved to ') and stamp() is not None and stamp() != before)
            data = path.read_bytes(); (root / target).write_bytes(data)
            return data
        def answer(choice=0):
            state = branch(); prompt_id = interaction(state)['Id']
            # The first restored observation can precede final dialog layout.
            time.sleep(.8)
            state = branch()
            assert interaction(state)['Id'] == prompt_id
            driver.click(window, state['choices'][str(choice)])
            wait(lambda s: (interaction(s) or {}).get('Id') != prompt_id)
        def completed():
            return wait(lambda s: task(s).get('Status') == 'Completed' and s['commandState']['save']['enabled'])
        def replay(trace, expected_world):
            result = Path(str(trace) + '.world')
            subprocess.run(['dotnet', str(args.adapter), '--replay', str(trace), '--output', str(result)],
                           check=True, stdout=log, stderr=subprocess.STDOUT, timeout=60)
            checked(trace.stem + '-replay', result.read_bytes() == expected_world,
                    replaySha256=identity.sha(trace), worldSha256=identity.sha(result))
        try:
            def start_package(enabled):
                enter('seed', '123'); enter('load-path', str(package)); click('native-scenario')
                consent = False
                for _ in range(25):
                    state = wait(lambda s: isinstance(s.get('prompt'), dict) or s.get('ready'))
                    prompt = state.get('prompt')
                    if not isinstance(prompt, dict): break
                    name = prompt['Id']
                    if name == 'native-scripts':
                        assert 'task.authored' in prompt['Description']; consent = True; choose(state, 0 if enabled else 1)
                    elif name == 'scenario-civilization': choose(state, 4)
                    elif name == 'scenario-difficulty': choose(state, 2)
                    elif name == 'scenario-leader': enter('leader', 'Editor Pilot'); click('accept')
                    else: click('accept')
                    wait(lambda s: not isinstance(s.get('prompt'), dict) or s['prompt']['Id'] != name)
                assert consent
            launch('recovery-reference')
            start_package(False)
            baseline = wait(lambda s: (s.get('play') or {}).get('CanAct') and s['commandState']['save']['enabled'])
            base_gold = baseline['play']['Gold']; close()
            first_trace = launch('uninterrupted')
            start_package(True)
            pending = branch()
            checked('explicit-script-enabling-and-selected-behavior', pending['rules']['behavior'] == expected['behavior'] and pending['play']['Gold'] == base_gold + 7)
            click('script.pause'); wait(lambda s: task(s).get('Paused'))
            image = save('Single-Scenario.oc2save', 'pending.oc2save')
            components = owner_components(image)
            checked('captured-package-and-script', expected['script'].encode() in components[3],
                    packageSha256=identity.sha(package), pendingSha256=identity.sha(root / 'pending.oc2save'))
            gold = pending['play']['Gold']; prompt = interaction(pending)
            subprocess.run(['import', '-window', str(window), str(root / 'pending.png')], check=True, timeout=10)
            click('new-game'); enter('load-path', str(root / 'pending.oc2save')); click('load')
            wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == 'resume-scenario-scripts')
            click('cancel-setup'); wait(lambda s: s.get('kind') == 'new-game-setup' and not s.get('busy'))
            click('return'); kept = branch()
            checked('cancelled-approval-retains-live-owner', interaction(kept) == prompt and kept['play']['Gold'] == gold
                    and task(kept).get('Paused'))
            kept_image = save('Single-Scenario.oc2save', 'cancelled-approval.oc2save')
            checked('cancelled-approval-retains-exact-state', grant_checkpoint_state(image, b'OC2OWN01') ==
                    grant_checkpoint_state(kept_image, b'OC2OWN01'))
            answer()
            wait(lambda s: interaction(s) is None and task(s).get('Paused'))
            accepted_image = save('Single-Scenario.oc2save', 'accepted.oc2save')
            checked('accepted-response-saved-before-reward', read()['play']['Gold'] == gold)
            click('script.pause'); done = completed()
            checked('uninterrupted-one-reward', done['play']['Gold'] == gold + 13)
            final = save('Single-Scenario.oc2save', 'uninterrupted.oc2save')
            close()
            # The archived package and every source manifest are unavailable to cold restore and replay.
            hidden = package.with_suffix('.removed'); package.rename(hidden)
            cold_trace = launch('cold', root / 'pending.oc2save')
            approval = wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == 'resume-scenario-scripts')
            checked('fresh-resume-approval', 'task.authored' in approval['prompt']['Description'])
            click('accept'); restored = branch()
            checked('cold-choice-and-prefix', interaction(restored) == prompt and restored['play']['Gold'] == gold
                    and restored['rules']['behavior'] == expected['behavior'] and task(restored).get('Paused'))
            restored_image = save('Single-Loaded.oc2save', 'restored-pending.oc2save')
            checked('cold-exact-state-except-sampled-clock', grant_checkpoint_state(image, b'OC2OWN01') ==
                    grant_checkpoint_state(restored_image, b'OC2OWN01'))
            subprocess.run(['import', '-window', str(window), str(root / 'restored.png')], check=True, timeout=10)
            answer(); click('script.pause'); resumed = completed()
            checked('cold-one-reward', resumed['play']['Gold'] == gold + 13)
            resumed_image = save('Single-Loaded.oc2save', 'cold-complete.oc2save')
            checked('completion-matches-uninterrupted', grant_checkpoint_state(final, b'OC2OWN01') ==
                    grant_checkpoint_state(resumed_image, b'OC2OWN01'))
            close()
            assert not package.exists() and not (fixture / 'sources').exists()
            replay(first_trace, owner_components(final)[0]); replay(cold_trace, owner_components(resumed_image)[0])
            accepted_trace = launch('accepted', root / 'accepted.oc2save')
            wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == 'resume-scenario-scripts')
            click('accept')
            accepted = wait(lambda s: s.get('ready') and task(s).get('Paused') and s['commandState']['save']['enabled'])
            checked('cold-accepted-response-not-reasked', interaction(accepted) is None and accepted['play']['Gold'] == gold)
            accepted_reload = save('Single-Loaded.oc2save', 'restored-accepted.oc2save')
            checked('cold-accepted-exact-state', grant_checkpoint_state(accepted_image, b'OC2OWN01') ==
                    grant_checkpoint_state(accepted_reload, b'OC2OWN01'))
            click('script.pause'); accepted_done = completed()
            checked('cold-accepted-one-reward', accepted_done['play']['Gold'] == gold + 13)
            accepted_final = save('Single-Loaded.oc2save', 'accepted-complete.oc2save')
            checked('accepted-completion-matches-uninterrupted', grant_checkpoint_state(final, b'OC2OWN01') ==
                    grant_checkpoint_state(accepted_final, b'OC2OWN01'))
            close(); replay(accepted_trace, owner_components(accepted_final)[0])
            # Stay subscribes at a settled command boundary. Compare a complete
            # uninterrupted turn against a second process with only the saved lease.
            def advance_subscription():
                current = wait(lambda s: task(s).get('Status') == 'Waiting for next turn')
                turn = current['play']['Turn']
                click('end')
                for _ in range(40):
                    state = wait(lambda s: interaction(s) or task(s).get('Status') == 'Completed')
                    if not interaction(state):
                        assert state['play']['Turn'] == turn + 1
                        return completed()
                    spec = interaction(state)['Spec']
                    choice = spec.get('DefaultChoice')
                    if choice is None: choice = spec['Choices'][0]
                    before = interaction(state)['Id']
                    time.sleep(.5)
                    state = wait(lambda s: (interaction(s) or {}).get('Id') == before and
                                 (s.get('choices', {}).get(str(choice)) or {}).get('height', 0) > 0)
                    driver.click(window, state['choices'][str(choice)])
                    wait(lambda s: (interaction(s) or {}).get('Id') != before)
                raise RuntimeError('Turn subscription did not settle')

            wait_trace = launch('turn-wait', root / 'pending.oc2save')
            wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == 'resume-scenario-scripts')
            click('accept'); branch(); answer(1); click('script.pause')
            waiting = wait(lambda s: task(s).get('Status') == 'Waiting for next turn' and s['commandState']['save']['enabled'])
            checked('stay-waits-without-reward', waiting['play']['Gold'] == gold)
            save('Single-Loaded.oc2save', 'turn-wait.oc2save')
            result = advance_subscription()
            first_turn = save('Single-Loaded.oc2save', 'turn-complete.oc2save')
            close(); replay(wait_trace, owner_components(first_turn)[0])
            next_trace = launch('turn-resume', root / 'turn-wait.oc2save')
            wait(lambda s: isinstance(s.get('prompt'), dict) and s['prompt']['Id'] == 'resume-scenario-scripts')
            click('accept')
            cold_wait = wait(lambda s: task(s).get('Status') == 'Waiting for next turn')
            checked('cold-wait-preserves-cursor', cold_wait['play']['Gold'] == gold and cold_wait['play']['Turn'] == waiting['play']['Turn'])
            after = advance_subscription()
            cold_turn = save('Single-Loaded.oc2save', 'turn-restored-complete.oc2save')
            checked('cold-turn-matches-uninterrupted', after['play']['Gold'] == result['play']['Gold'] and
                    grant_checkpoint_state(first_turn, b'OC2OWN01') == grant_checkpoint_state(cold_turn, b'OC2OWN01'))
            close(); replay(next_trace, owner_components(cold_turn)[0])
            for path, digest in {**artifacts, **content_inputs}.items(): assert identity.sha(Path(path)) == digest, path
            for path, digest in reporting.items(): assert identity.sha(identity.ROOT / path) == digest, path
            (root / 'result.json').write_text(json.dumps({'format': 'openciv2-edited-package-desktop/1', 'checks': checks,
                'passed': True, 'identities': builds, 'expected': expected, 'sourcePackageSha256': identity.sha(hidden),
                'invokedArtifacts': artifacts, 'contentInputs': content_inputs, 'reportingSources': reporting}, indent=2) + '\n')
            print(f'Edited package desktop passed: {len(checks)}', flush=True)
        except BaseException:
            (root / 'failure.json').write_text(json.dumps(read(), indent=2))
            (root / 'partial.json').write_text(json.dumps(checks, indent=2))
            raise
        finally:
            if process is not None and process.poll() is None:
                process.terminate(); process.wait(timeout=15)
            driver.close()


if __name__ == '__main__': main()
